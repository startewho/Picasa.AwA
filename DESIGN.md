# Picasa.AwA 看图软件设计稿 v0.3

> 状态：设计已落地为可运行 MVP（Windows/Linux 桌面 NativeAOT + Android NativeAOT + 浏览器 WebAssembly + GitHub Pages + CI + 响应式布局 + 自定义标题栏 + 亮/暗主题 + 低内存解码）；macOS/iOS 发布已移除（源码与兼容代码保留），大图瓦片金字塔、可选原生扩展 Provider 等列入后续里程碑。  
> 技术约束：AwAUI 纯 C# 代码优先（`AwAUIUseMarkup=false`，重写 `Component.Build()`，产品 UI 不使用 `.awaui` / XAML / HTML，Browser 头仅保留最小 WASM 启动壳）；UI 组件使用 AwA.Arc；解码以 Sdcb.SimdCodecs 为主，并保留格式扩展位；**NativeAOT 为硬性要求（桌面与 Android 均是）**；**Android 必须支持**；**布局必须响应式**。  
> 交互与视觉参考：Google Picasa 的“图库 → 查看器 + 底部胶片带”浏览方式，用 AwA.Arc 的设计语言重新表达，不复制其素材与商标。

---

## 0. v0.3 更新：Android NativeAOT、自定义标题栏、亮色主题、低内存解码

> 本节晚于 0.1–0.5 完成，覆盖其中关于 Android AOT 与内存路径的描述。

### 0.6 Android NativeAOT（.NET 11）

- **结论**：Android 端已改为真正的 CoreCLR NativeAOT，而不是 `0.1` 中记录的 Mono/LLVM AOT。
- **工程配置**（`src/Picasa.AwA.Android/Picasa.AwA.Android.csproj`）：
  - `TargetFramework=net11.0-android`（Android API 37，`Microsoft.Android.Runtime.NativeAOT.37.android-arm64/x64` 运行时包）；
  - `PublishAot=true`、`UseMonoRuntime=false`；
  - 移除 `RunAOTCompilation` / `AndroidEnableProfiledAot`；
  - 共享 `Core` / `Imaging` / `App` 仍为 `net10.0` + `IsAotCompatible=true`，被 Android NativeAOT 直接静态编译。
- **ABI 分开打包（v0.4）**：不再生成同时包含两个 ABI 的“胖 APK”，改用 `-r android-arm64` 与 `-r android-x64` 分别发布：
  - `artifacts/publish/android-arm64/Picasa.AwA-android-arm64-nativeaot.apk`（约 8.8 MB）：仅 `lib/arm64-v8a/libPicasa.AwA.Android.so`，`aapt2` 报 `native-code: 'arm64-v8a'`；
  - `artifacts/publish/android-x64/Picasa.AwA-android-x64-nativeaot.apk`（约 9.3 MB）：仅 `lib/x86_64/libPicasa.AwA.Android.so`，`aapt2` 报 `native-code: 'x86_64'`；
  - 两者均通过 `AndroidManifest.xml` 的 `android:icon="@mipmap/ic_launcher"` 引用 `Resources/mipmap-xxxhdpi/ic_launcher.png`，`aapt2 dump badging` 显示 `application-icon-640: res/mipmap-xxxhdpi-v4/ic_launcher.png`；同时 `<ApplicationIcon>` 指向 `assets/app.ico` 以满足编译期 Win32 资源格式要求。
- **验证证据**：
  - `dotnet build -f net11.0-android`（Debug）成功；
  - 两个 RID 的 `dotnet publish -c Release -f net11.0-android -r <rid> -p:AndroidPackageFormat=apk` 均成功，发布日志出现 ILC 的 `Generating native code`；
  - 解包两个 APK 后各自只有一个原生 `.so`（约 19.7–19.8 MB），**没有** `libmonosgen` / `libmonodroid` / 托管程序集目录；`classes.dex` 仅承载 Java Activity 壳。
  - 仍需在 Android 真机/模拟器验证启动、画面、SAF 选择器、软键盘与生命周期。
- 说明：.NET 11 对 Android NativeAOT 标注为实验性运行时支持，发布时仍有 Java SDK 注册表路径警告（SDK 自动回退到有效 JDK，不影响构建）。

### 0.7 自定义标题栏

- 桌面 `ConfigureMainWindow`：`Decorations=WindowDecorations.ExtendClientArea`、`MinWidth=360`、`MinHeight=480`、`CornerPreference=Round`、`Theme` 随应用主题切换。
- 顶栏即标题栏（`LibraryTopBar` / `ViewerTopBar` 的 `.topbar`）：
  - 根元素 `data-window-region="caption"`：拖动、双击最大化/还原、右键系统菜单、Win11 Snap Layouts 由 AwAUI 原生命中桥接处理；
  - 交互子元素（带 `OnClick` 的按钮/图标、输入框）自动解析为 `Client`，搜索框显式标记 `data-window-region="client"`；
  - 新增 `WindowControls` 组件（仅桌面非 macOS 渲染）：最小化 `minimize`、最大化/还原 `maximize`、关闭 `close`，监听 `HostWindow.StateChanged` 切换最大化/还原图标；
  - `ExtendClientArea` 保留原生圆角、阴影、边缘缩放与系统菜单，没有原生标题栏。
- Android/iOS 不渲染窗口三键；顶栏继续作为应用栏并配合安全区留白。

### 0.8 亮色 / 暗色主题（工具栏切换）

- **状态与持久化**：`AppStore.IsLightTheme`（`State<bool>`）；偏好以 `[General] theme=light|dark` 写入应用数据 `settings.ini`（v0.23 起），启动时恢复；`PicasaApplication.ForceLightTheme` 仅作无头预览/测试注入。
- **切换入口**：图库顶栏与查看器顶栏均有太阳/月亮图标按钮（`data-label` 为“切换到亮色主题/切换到暗色主题”），点击 `AppStore.ToggleTheme()`，桌面端保留到窗口关闭。
- **三层同步**：
  1. **Arc**：`ArcTheme.Apply(t => (light ? t.Light() : t.Dark()).Accent(ArcAccentPreset.Blue))`，Badge、Tooltip 等 Arc 控件跟随；
  2. **应用 CSS**：`AppStyles` 全部颜色改为 `--app-*` 变量，根容器切换 `.theme-light` 覆盖整套浅色变量（背景/表面/文字/边框/悬停/选中/徽标/遮罩/错误卡片等）；
  3. **自绘表面与原生窗口**：`StageController.SetStageTheme` 切换舞台背景 `#0E1013 ↔ #E6E9EF` 与阴影；`Filmstrip` 按 `_lightTheme` 切换背景/单元/占位图/选中框配色并在重建时强制重绘；`PicasaShell` 通过 `UseEffect` 同步 `HostWindow.Theme = WindowTheme.Light/Dark`。

### 0.9 打开图片内存优化

**优化前问题**：打开 24 MP JPEG 时一次性解码至最多 4800 万像素预算，产生 `IDecodedImage` + 转换 byte[] + `Bitmap` 三份整帧像素，并叠加解码器工作缓冲；旧 `Bitmap` 依赖终结器释放；缩略图网格 512px、胶片带 256px 且缓存条目多；缩略图并发不受限。

**优化措施**：

| 措施 | 实现 |
|---|---|
| 两级解码预算 | `AppLimits.PreviewPixels`（桌面 8 MP / 移动 3 MP）用于打开；`AppLimits.DisplayPixels`（桌面 24 MP / 移动 8 MP）用于提升；图像大于预览级时提示“预览分辨率 …（放大时自动提升清晰度）” |
| 按需提升清晰度 | `StageController` 在缩放/平移/适应变化后计算 `物理放大率 = scale × dpr / (decodedWidth / sourceWidth)`；>1.15 且 `canUpgradeDetail` 时触发 `DetailRequested`，`AppStore.UpgradeResolutionAsync` 重新解码并 `preserveView` 替换，保持缩放/平移；多页当前页同样支持 |
| 零中间拷贝直写 Bitmap | `ImageCodecService.DecodeFrameToBitmapAsync` 通过 `options.GetOutputSize(frame.Info)` 计算输出尺寸，分配 `AwAUI.Graphics.Bitmap` 后用 `frame.CopyPixels(PixelFormat.Bgra32Premultiplied, span, stride, options)` 直接写入非托管像素；`Imaging` 仅因此新增对 `AwAUI.Graphics` 的依赖（`AllowUnsafeBlocks` 用于构造像素 Span）。HDR/浮点/尺寸不匹配（尾随 EXIF 方向的流）时才回退 `frame.Decode` + `ConvertToBgra` 并复制 |
| 旧 Bitmap 安全释放 | `StageController` 维护 `_ownsBitmap`；替换已解码位图或动画帧时，通过 UI 时钟延迟 80ms 对旧位图调用 `Dispose()`（此时新 DisplayList 已录制、不再引用旧位图）；共享缩略图占位永不释放；`Detach` 同样退役当前自有位图 |
| 缩略图直出与减负 | 新增 `DecodeThumbnailToBitmapAsync`：嵌入预览走小图转换，主路径直接 `CopyPixels` 到临时 Bitmap 再用 `PixelOps.ResizeBitmap` 区域平均缩到目标（无整帧 byte[]）；胶片带 256→192px、网格 512→384px；内存 LRU 条目桌面 420→220 / 移动 160→80；`ThumbnailService` 内 `SemaphoreSlim` 限制解码并发（桌面 2 / 移动 1） |
| 动画帧 | `PlayAnimationAsync` 每帧直接解码为独立 `Bitmap` 并通过回调转移所有权；预算桌面 4 MP / 移动 1.5 MP；被取消或陈旧帧在 UI 回调中立刻 `Dispose`，正常播放的旧帧按 80ms 延迟释放 |

**实测（无头预览工具，`big-24mp.jpg` 6000×4000 / 1.06 MB，查看器 1200×800，120 帧）**：

| 指标 | 优化前 | 优化后 | 降幅 |
|---|---|---|---|
| 峰值工作集（Working Set） | 343.9 MB | **134.2 MB** | **-61.0%** |
| 峰值私有内存（Private Bytes） | 303.6 MB | **91.4 MB** | **-69.9%** |

> 以上为整个预览进程峰值（含 .NET 运行时、无头软件渲染与 UI）。新增自动化测试 `Direct_bitmap_decode_uses_budget_tiers_and_returns_bgra_bitmap`、`Large_image_loads_preview_tier_and_upgrades_detail_at_100_percent`、`Direct_thumbnail_decode_is_small_and_bounded` 覆盖预算分级、直接 BGRA 输出、预览→100% 自动提升与缩略图尺寸。

### 0.10 UI 细节修正与程序图标

| 反馈 | 修正 |
|---|---|
| 主界面右下方“打开文件夹”与“选择图片文件”没有左对齐 | `.sidebar-open-btn` 改为 `justify-content:flex-start; padding: 0 12px; gap: 8px;`；新增 `.sidebar-file-btn` 使用相同的左内边距、图标尺寸（16px）、间距（8px）与字号（13px），两行图标与文字起点完全对齐 |
| 打开文件的图标需要修改 | 所有“选择图片/选择图片文件”的入口（侧栏底部、空状态主/次按钮、顶栏桌面文件按钮、移动端主按钮）由 `ArcIcons.FilePlus` 改为 `ArcIcons.FileImage`（图片文件语义） |
| 生成程序没有图标 | 新增 `AppIcon.CreateBitmap(size)` 程序化渲染品牌图标（蓝紫渐变圆角底 + 白色照片框/太阳/山峰，3×3 超采样）；`tools/Picasa.AwA.Preview --gen-icons` 生成 16–256 多尺寸 PNG 与多分辨率 PNG-ICO：`assets/app.ico`、`assets/app-icon.png`、`assets/app-icon-64.png`。Desktop 设置 `<ApplicationIcon>..\..\assets\app.ico</ApplicationIcon>` 并在 `WindowOptions.Icon` 设置 256px 位图；Android 设置 `<ApplicationIcon>..\..\assets\app.ico</ApplicationIcon>`；已验证发布后的 `Picasa.AwA.exe` 可通过 `Icon.ExtractAssociatedIcon` 提取到 32×32 品牌图标，真实窗口标题栏与任务栏图标一致 |
| 查看界面底部预览列表开关图标是左右结构 | 查看器顶栏的胶片带开关由 `ArcIcons.PanelRight`（右侧栏、左右结构）改为 `ArcIcons.Rows2`（上下两行、上下结构），语义与底部预览带一致 |

### 0.11 GitHub 发布工作流（多架构矩阵）

- 新增 `.github/workflows/release.yml`：
  - 触发：`push` 标签 `v*`；`workflow_dispatch`（`version` 输入 + `publish_release` 开关，默认只产出 workflow artifacts，不创建 Release）。
  - `desktop-nativeaot` 矩阵：`win-x64` 与 `win-arm64`（windows-latest）。
    - `win-x64`：.NET 10+11 → 运行 43 个测试 → `dotnet publish -c Release -r win-x64 -p:NativeAot=true` → `Picasa.AwA-<version>-win-x64-nativeaot.zip`。
    - `win-arm64`：检测 `Microsoft.VisualStudio.Component.VC.Tools.ARM64`，缺失时调用 Visual Studio Installer 静默补装，再 `dotnet publish -c Release -r win-arm64 -p:NativeAot=true` → `Picasa.AwA-<version>-win-arm64-nativeaot.zip`。
  - `android-nativeaot` 矩阵：`android-arm64` 与 `android-x64`（windows-latest，独立并行）。.NET 10+11 + Temurin JDK 21 + `dotnet workload install android` → `dotnet publish -c Release -f net11.0-android -r <rid> -p:AndroidPackageFormat=apk`；支持通过 `ANDROID_KEYSTORE_BASE64` / `ANDROID_KEYSTORE_PASSWORD` / `ANDROID_KEY_ALIAS` / `ANDROID_KEY_PASSWORD` 注入发布签名，否则默认调试签名；分别生成 `Picasa.AwA-<version>-android-arm64-nativeaot.apk` 与 `Picasa.AwA-<version>-android-x64-nativeaot.apk`。
  - `release`（ubuntu-latest，`contents: write`）：下载全部 artifact，生成 `SHA256SUMS.txt`，`softprops/action-gh-release@v2` 创建 Release（`tag_name` 统一规范为 `v<version>`），Release 说明列出 4 个架构包与签名/HEVC 提示。
- **Windows ARM64 支持（v0.4）**：Desktop 工程为纯托管 + `win-arm64` NativeAOT 构建图；本机 `dotnet publish -r win-arm64 -p:NativeAot=true` 因缺少 `Microsoft.VisualStudio.Component.VC.Tools.ARM64` 在原生链接阶段失败，工作流会自动补装该组件。桌面代码不依赖架构相关逻辑，窗口图标由 `AppIcon.CreateBitmap` 生成，SimdCodecs 自带 ARM64 矢量路径。
- 本地产物：`artifacts/publish/win-x64-nativeaot/Picasa.AwA.exe`、`artifacts/publish/android-arm64/Picasa.AwA-android-arm64-nativeaot.apk`、`artifacts/publish/android-x64/Picasa.AwA-android-x64-nativeaot.apk`；图标源文件位于 `assets/`，Android 启动图标位于 `src/Picasa.AwA.Android/Resources/mipmap-xxxhdpi/ic_launcher.png`。

### 0.12 浏览器 WebAssembly 版本与 GitHub Pages（v0.5）

- **工程**：新增 `src/Picasa.AwA.Browser/Picasa.AwA.Browser.csproj`（`Microsoft.NET.Sdk.WebAssembly`、`net10.0-browser`、`AwAUI.Browser.App 0.3.16`、`AwAUI.DevTools` 仅 Debug、`AllowUnsafeBlocks=true` 供 `JSImport` 源生成器使用），引用共享 `Picasa.AwA.App`；加入 `Picasa.AwA.slnx`。`Program.cs` 先注册 `BrowserFileBridge.PickFolderAsync = BrowserFolderPicker.PickAsync`，再用 `BrowserAppBuilder.Create().UseFallbackFont("fonts/NotoSansSC-Regular.otf").RunApplicationAsync(new PicasaApplication(), args)`，与桌面/Android 共用同一 `PicasaApplication` / `PicasaShell` / `AppStore` / 解码管线。Release 不启用 `RunAOTCompilation`（与 AwAUI 官方 Browser 模板一致，避免依赖 `wasm-tools-net10` 工作负载；构建日志的无优化警告属预期）。
- **静态壳与资源**：`wwwroot/index.html` 仅作启动壳（内联 ES module 调用 `createAwAuiRuntime` → `runMain`，加载遮罩在挂载完成后移除，页面 UI 全部由 AwAUI 在 `<canvas id="app">` 绘制）；`wwwroot/picasa-browser.js` 是文件夹选择 JS 模块（`pickFolder` / `readFile`，经 `JSHost.ImportAsync("picasa-browser", "../picasa-browser.js")` 加载）；`favicon.png` 复用 `assets/app-icon-64.png`；`.nojekyll` 防止 `_framework` / `_content` 被 GitHub Pages Jekyll 忽略。中文字体使用 `fontTools` 从 Noto Sans CJK SC 裁剪的 GB2312 常用字 + 界面文字子集（2.8 MB OTF，`AwAUI.Browser.App` 在首次缺字时按需下载，`wwwroot/fonts/OFL.txt` 附带 SIL OFL 1.1 许可；启动时先用内嵌 Noto Sans 拉丁字体绘制首帧）。
- **浏览器文件夹上传（`BrowserFolderPicker` + `BrowserFileBridge`）**：
  - 浏览器无法暴露真实目录路径，AwAUI `BrowserStorageProvider.OpenFolderAsync` 也始终返回 `null`。浏览器头通过 `<input type="file" webkitdirectory multiple>` 打开浏览器的“文件夹上传”选择器，递归枚举所选目录及子文件夹（读取 `webkitRelativePath`），不发起任何网络上传；JS 将每个 `File` 对象保存在模块内 `Map<id, File>`，返回 `id / name / relativePath / size / lastModified` 元数据记录（`\u001f` / `\n` 分隔 + `encodeURIComponent`，避免 JSON 反射）。
  - C# 侧 `BrowserFolderPicker` 使用 `JSImport("pickFolder", "picasa-browser")` 与 `JSImport("readFile", "picasa-browser")`；`OpenReadAsync` 分配 `byte[]`、`GCHandle` 固定后让 JS `file.arrayBuffer()` 复制到 WASM 线性内存，再返回 `MemoryStream`，单文件上限 256 MB，与 AwAUI `BrowserStorageFile` 策略一致。
  - 共享 App 定义 `BrowserFileBridge`（`PickFolderAsync` 钩子与 `SupportsFolderPick`）和 `BrowserPickedFile` / `BrowserFolderPick` 模型；`AppStore.CanPickFolder` 在 Browser 返回 `SupportsFolderPick`，`OpenFolderPickerAsync` 在 Browser 走 `OpenBrowserFolderAsync`：按 `FormatCatalog` 过滤非图片扩展名，映射 `MediaItem`（`Id = folder:<title>/<relativePath>`，`Location = relativePath`，`ModifiedUtc` 取文件 `lastModified`，`FilePath = null`，`OpenReadAsync` 按需读取），以 `LibrarySource.Folder`、文件夹名为标题加载到图库（`FolderPath` 为空，侧栏“当前文件夹”仍可查看/计数）；未注册钩子或浏览器不支持 `webkitdirectory` 时自动降级为普通多选文件选择。
- **共享 App 的浏览器适配**（均以 `OperatingSystem.IsBrowser()` 判断，不引入单独 UI 分支）：
  - 内存档位归入移动端：预览 3 MP / 完整 8 MP / 动画 1.5 MP，缩略图 LRU 64 条、并发 1；
  - 顶栏/空状态/侧栏/`Ctrl+O` 通过 `CanPickFolder` 统一展示“打开文件夹”和“选择图片文件”；
  - `LoadInitialAsync` 跳过自动扫描本地“图片”目录；`GetQuickFolders` 返回空；`ConfigureStorage` 跳过磁盘缩略图缓存与 `settings.ini`（关闭页面后最近/收藏/主题不持久化，侧栏提示），`Platform.Paths` 异常时仍回退应用主题；`AppStore.StorageKeyOf` 对无 `FilePath` 的浏览器图片使用临时 item id（文件夹图片为相对路径稳定 id），`_sessionItems` 让收藏/最近查看在当前页面会话内可用；`WindowControls` 在 Browser 返回空 `Fragment`；
  - 单文件选择经 `BrowserStorageFile.OpenReadAsync`（AwAUI 内部 `<input type=file>` + Emscripten 堆拷贝，单文件上限 256 MB）转为内存流；文件夹文件经 `BrowserFolderPicker.OpenReadAsync`；两者最终都通过 `MediaItem.OpenReadAsync` 交给共享 `ImageCodecService`；`ThumbnailService` 与解码预算自动按移动端档位工作。
- **验证（Edge headless + Playwright，发布产物托管在 `/Picasa.AwA/` 项目子路径）**：
  - 本地启动约 2.4 s；空状态/侧栏底部/顶栏正确显示“打开文件夹”与“选择图片文件”；
  - 多选 14 个样本全部完成扫描与缩略图：JPEG、PNG、WebP、TIFF（单页 + 3 页）、QOI、BMP、Netpbm PGM、GIF 动图、HEIC、24 MP JPEG（3 MP 预览档降采样并提示）、损坏 JPEG 错误卡片；信息面板、胶片带、键盘 `←/→`/`Esc`、亮/暗主题切换均正常；
  - **文件夹上传**：Playwright 将 `album` 目录传给 `webkitdirectory` 文件选择器，加载 `01-sunset.jpg`、`07-lagoon.jpg`、`sub/03-forest.png`、`sub/10-broken.jpg`、`sub/13-mangrove.heic` 共 5 张，忽略 `readme.txt`；文件夹标题为 `album`，子目录 HEIC 打开成功且信息面板显示位置 `album/sub/13-mangrove.heic`，控制台 0 错误；
  - 390×844 @2x 移动视口响应式正常；`?renderer=software` 软件渲染回退正常；控制台 0 错误（补齐 `favicon.png` 后消除唯一 404）。验证脚本仅本地使用，未引入仓库依赖。
- **CI / 部署**：
  - `.github/workflows/release.yml` 新增 `browser-wasm` job（`ubuntu-latest`，.NET 10+11，`dotnet publish src/Picasa.AwA.Browser -c Release` + `zip`）产出 `Picasa.AwA-<version>-web-wasm.zip`；`release` job `needs` 加入该 job；`SHA256SUMS.txt` 改为 `find ... ! -name SHA256SUMS.txt` 避免把校验文件自身计入。
  - 新增 `.github/workflows/pages.yml`：push 到 `master` / `main` 或手动触发 → Release 发布 Browser → 校验 `wwwroot` 关键文件 → `actions/configure-pages@v5` → `actions/upload-pages-artifact@v3` → `actions/deploy-pages@v4`；权限 `contents: read` / `pages: write` / `id-token: write`，concurrency `pages`。访问地址 <https://startewho.github.io/Picasa.AwA/>。首次需在仓库 Settings → Pages 将 Source 设为 **GitHub Actions**（当前 `has_pages=false`，`configure-pages` 自动启用需要额外 PAT，默认 `GITHUB_TOKEN` 无权限）。
  - 本地产物：`artifacts/publish/browser-wasm/wwwroot`（约 28 MB，含 `.br`/`.gz` 预压缩）；文档截图新增 `docs/screenshots/wasm-library.png`、`wasm-heic-info.png`、`wasm-mobile-viewer.png`。
- **已知限制**：浏览器不能访问任意本地路径或持久目录句柄，文件夹通过 `webkitdirectory` 上传式选择器一次性读取（递归包含子目录，无法自动恢复上次目录/监听磁盘变化）；最近/收藏/主题不跨刷新持久化（会话内可用）；单文件 ≤ 256 MB 且每次解码整文件读入内存；默认非 AOT 解释执行 WASM；Firefox/Safari/移动真机与 WASM AOT 尚未验证。

### 0.13 滚轮缩放流畅度优化（v0.6）

- **问题定位**：用 24MP JPEG（6MP 预览位图 3000×2000）在 1200×800 无头软件渲染查看器中逐帧发送滚轮事件实测：普通帧约 2.5–6ms，但缩放跨过 AwAUI `ImagePlan` 的 mip 层级阈值时，会在 UI 线程同步执行 `ImagePlan.BuildLevel` 扫描整张 6MP 位图并重建纹理，单帧 `raster` 达 **36–37ms**（每跨一个层级掉 2–3 帧）；同时每个滚轮格一次应用约 1.24× 的离散跳变，视觉上也呈现“掉帧/跳帧”感。另发现原 `RequestDetailIfNeeded` 公式多除了一次 `decodedFraction`、且 `SetImage` 清晰度提升时保留位图缩放系数，导致细节切换时画面尺寸与 100% 读数发生跳变。
- **优化措施**：
  1. **显示位图金字塔**：`Picasa.AwA.Imaging.BitmapPyramid` 在解码后台任务中用快速 2×2 盒式滤波（预乘 BGRA，奇数边按实际像素数平均）从当前位图逐级降到 64px，随 `BitmapDecodeResult.Levels` 返回；`StageController.SelectDisplayBitmap` 按 `displayWidth × dpr × 1.36`（安全低于 AwAUI 的 √2 mip 阈值）选择最大可用层级直接以 level-0 绘制，使 UI 线程不再触发 `BuildLevel`。
  2. **清晰度切换复用层级**：`UpgradeResolutionAsync` 传入 `reusePreviousAsLevels: true`，`StageController.SetImage` 将旧预览位图及旧金字塔按尺寸降序复用为新细节位图的低层级（不再释放重建）；细节位图仅在显示尺寸真正接近其原始像素时才被选用。
  3. **缩放手感/语义修正**：缩放百分比改为源像素相对值 `Scale × dpr × decodedFraction × 100`；适应窗口按源图尺寸（含 100% 上限）计算位图缩放；`ActualSize` 以源像素 1:1 为目标缩放；`preserveView` 切换预览/细节或不同分辨率页面时按 `oldFraction / newFraction` 补偿 `_transform.Scale` 与动画目标，保持屏幕画面矩形和百分比读数不变。`RequestDetailIfNeeded` 改为位图物理放大率 `Scale × dpr > 1.15`（即预览位图真正被放大显示时才提升），避免过早加载完整大图。
  4. **滚轮平滑动画**：`StageController.WheelAt` 将滚轮因子累积到 `_zoomTarget`，通过 `UIClock.ScheduleFrame` 在每帧开始（与 VSync 对齐）以 60ms 时间常数做对数缩放 + 平移指数缓动，接近目标（log 差 < 0.0015 且平移 < 0.35px）后吸附停止；拖拽/重置/按钮操作取消动画。缩放读数 `ZoomChanged` 在动画期间最多每 45ms 通知一次，减少 `ZoomIndicator` 组件重建与顶栏文字重排，动画结束 `force` 更新精确值。
- **验证**：同一 24MP 查看器逐帧滚轮基准（24 帧）：
  - 优化前：平均总帧耗时 6.87ms，最大 37.03ms（两次 36.7–37.0ms mip 构架尖峰）；
  - 优化后：平均 4.32ms，最大 13.71ms（仅首帧 13.7ms，其余 ≤ 11.5ms；无 >14ms 尖峰），缩放百分比随帧平滑变化；
  - 向放大方向连续滚轮（24 帧）平均 8.99ms、最大 12.03ms，无细节切换卡顿或画面跳变（旧方案在 6MP 预览 → 24MP 细节切换时还需构建大位图 mip）。
  - UI 测试 `Viewer_wheel_zoom_changes_zoom_indicator_without_errors` 与 `Large_image_loads_preview_tier_and_upgrades_detail_at_100_percent` 通过（24/24），后者新增断言：细节加载完成后缩放读数仍保持 `100%`。
- **内存权衡**：预构建显示层级约占位图内存 1/3（6MP 预览约 +8 MB）；细节提升时直接复用旧预览位图及其层级作为低层级，不再为细节位图另外构建一套降采样位图。相比 AwAUI 在缩放过程中临时生成并缓存 mip 的内存占用基本相当，同时避免了 UI 线程卡顿与内存尖峰。

### 0.14 Linux / macOS 桌面、iOS 与全平台 CI（v0.7，macOS/iOS 发布已于 v0.8 移除）

> 说明：v0.8 起已移除 macOS 与 iOS 的发布配置、打包脚本及 Release/CI 发布 job；以下保留当时的实现记录，当前发布目标见第 14 节。

- **Desktop 跨平台**（`src/Picasa.AwA.Desktop`）：
  - `<ApplicationIcon>` 改为仅在 Windows 主机生效（`Condition="'$(OS)' == 'Windows_NT'"`），避免 Linux/macOS 构建处理 `.ico`；`OutputType=WinExe` 与 AwAUI 跨平台模板一致，在非 Windows 上按普通可执行文件输出。
  - `Program.cs` 调用 `AwAppBuilder.Create().UseClientSideWindowDecorations()`：Linux（尤其 GNOME/Wayland 无装饰协议）使用应用自绘标题栏作为 CSD；新增 `--smoke-test` 参数，经 `PicasaApplication.SmokeTestExitDelayMs` 在 `PicasaShell.OnMount` 中用 UI 时钟约 1.2 秒后关闭窗口，供 CI 启动冒烟。
  - macOS `ExtendClientArea` 保留原生红绿灯；新增 `TitleBarInset` 组件监听 `Window.TitleBarInsetsChanged`，在 `LibraryTopBar` / `ViewerTopBar` 左侧留出原生标题栏安全区；`WindowControls` 在 macOS 不渲染，Linux/Windows 渲染自绘三键。
  - `AppIcon.CreateBitmap` 上限提升至 1024px；`--gen-icons` 新增生成 `assets/app-icon-1024.png` 与 `app-icon-512.png`，供 macOS `.icns`、Linux `.desktop` 图标与 iOS AppIcon 资源使用。
  - NativeAOT 发布 RID 扩展到 `win-x64` / `win-arm64` / `linux-x64` / `linux-arm64` / `osx-arm64` / `osx-x64`；Linux 需要 clang + zlib1g-dev，macOS 需要 Xcode CLT。
  - 打包脚本：`tools/ci/package-linux.sh` 产出含可执行文件、README、LICENSE、`.desktop`、图标的 `*.tar.gz`；`tools/ci/package-macos.sh` 生成 `Picasa.AwA.app/Contents/{MacOS,Resources,Info.plist}`、由 1024px PNG 经 `sips`/`iconutil` 生成 `.icns`、ad-hoc `codesign --force --deep --sign - --timestamp=none` 后用 `ditto` 打包 `*.zip`。
- **iOS**（`src/Picasa.AwA.iOS`）：
  - `net10.0-ios26.0`（匹配 `AwAUI.iOS.App 0.3.16` 的 `net10.0-ios26.0` 资产）、`OutputType=Exe`、`SupportedOSPlatformVersion=15.0`、`ApplicationId=com.picasaawa.viewer`、`ApplicationTitle=Picasa.AwA`；共享 `PicasaApplication` 通过 `IosAppBuilder.Create().ConfigurePlatform(...).RunApplication(_ => new PicasaApplication(), args)` 启动，Metal GPU 渲染（`AwAUI.Rhi.Metal`），Debug 才引用 DevTools。
  - `Info.plist` 配置 `CFBundleDisplayName`、Bundle ID、`LSRequiresIPhoneOS`、`UIDeviceFamily`（iPhone/iPad）、`UIApplicationSceneManifest` 的 `AwAUISceneDelegate`、横竖屏、`UIRequiredDeviceCapabilities=arm64` 与 `XSAppIconAssets=Assets.xcassets/AppIcon.appiconset`。
  - `Assets.xcassets/AppIcon.appiconset` 由 `assets/app-icon-1024.png` 缩放生成 20/29/40/58/60/76/80/87/120/152/167/180/1024 多尺寸 PNG 与 `Contents.json`；图标扁平化到品牌渐变底色上避免透明圆角。
  - Release 使用 `.NET iOS` 官方 Release AOT（Mono full AOT，iOS 平台本身的 AOT 路径；并非 CoreCLR NativeAOT）。CI 用 `EnableCodeSigning=false` 构建 `iossimulator-arm64` `.app` 做编译/资源验证，并发布未签名 `ios-arm64` 设备 `.app`；`tools/ci/package-ios.sh` 用 `ditto` 生成 `Payload/*.app` 后 `zip` 为 `Picasa.AwA-<version>-ios-arm64-unsigned.ipa`。未包含 Apple 证书/描述文件，真机安装需自行签名或侧载。
- **Release 工作流**（`.github/workflows/release.yml`，当前状态）：仅保留 `desktop-nativeaot`（Windows win-x64/win-arm64）、`desktop-nativeaot-linux`（linux-x64/linux-arm64）、`android-nativeaot`（android-arm64/android-x64）、`browser-wasm`；`desktop-nativeaot-macos` 与 `ios` job 已移除，`release` job 依赖这 4 个构建 job。Windows/Linux 桌面作业运行 `--smoke-test` 启动冒烟。
- **CI 工作流**（`.github/workflows/ci.yml`，当前状态）：push `master`/`main`、PR、手动触发；`tests` 矩阵在 Windows/Ubuntu（安装字体）/macOS 运行全部 43 个 xUnit 测试（macOS 仅运行测试，不产出发布物）；发布相关 job 为 `desktop-windows`（win-x64/win-arm64）、`desktop-linux`（linux-x64/linux-arm64，Xvfb 冒烟 + 打包脚本）、`android`（一次装 workload 依次构建两个 ABI APK）、`browser-wasm`（发布 + `tools/browser-smoke.mjs` 使用 Playwright-core 与系统 Chrome headless 打开子路径页面、文件夹上传 `album` 并验证图库条目与控制台 0 错误）；`desktop-macos` 与 `ios` job 已移除，`tools/ci/package-macos.sh` / `package-ios.sh` 已删除。
- **本机验证范围**：Windows 上验证了 Desktop `--software --smoke-test` 退出码 0、`tools/browser-smoke.mjs`（Edge headless）通过；Linux NativeAOT 链接与运行由 CI runner 验证；macOS/iOS 不再作为发布目标。

---

## 0. v0.2 变更：NativeAOT、Android 与响应式（已实现）

### 0.1 新增硬性约束与落地方式

| 约束 | 设计决策 | 当前实现状态 |
|---|---|---|
| **必须 NativeAOT** | `Core` / `Imaging` / `App` 全部 `IsAotCompatible=true`；无反射、无 `Type.GetType`、无反射 JSON 序列化、无运行时程序集扫描；编解码器与主题均显式静态注册；持久化使用纯文本行；Debug 才引用 DevTools | 已验证 `dotnet publish ... -c Release -r win-x64 -p:NativeAot=true` 产出可运行的原生 exe（约 20 MB）；桌面工程当前为 `net11.0` |
| **Android 支持** | 新增 `Picasa.AwA.Android` 头项目（`AwAUI.Android.App` / `AwAUIActivity`）；共享 `PicasaApplication` 不变；SAF 选择图片/文件夹；Content URI 通过 `OpenReadAsync` 解码；移动端更小的解码与缩略图内存预算 | 已在 .NET 11 上改为**真正的 Android NativeAOT**（`net11.0-android` + `PublishAot=true` + `UseMonoRuntime=false`），详见 0.6；真机尚未验证（无设备/模拟器） |
| **响应式布局** | CSS 媒体查询 + 实测尺寸驱动虚拟化 + 自绘表面 `OnContentBoxChanged` + 舞台按视口/DPR 重算适应缩放；桌面/平板/手机三档；侧栏在窄屏变为抽屉，信息面板在窄屏变为覆盖抽屉 | 已用 1440×900、1200×780、420×860@2x 无头截图及 UI 测试验证；旋转/分屏时由相同机制自动重排 |

> **Android 与 NativeAOT 的最终结论**：初版曾使用 .NET 10 的 Mono/LLVM AOT；v0.3 已改用 .NET 11 Android NativeAOT 运行时包（`Microsoft.Android.Runtime.NativeAOT.37.*`），APK 内只包含原生 `libPicasa.AwA.Android.so`，不再包含 Mono 运行时或托管程序集。详细配置与证据见 0.6。

### 0.2 响应式断点（与 `AppStyles.cs` 一致）

| 断点 | 图库视图 | 查看视图 |
|---|---|---|
| `> 900` 逻辑像素 | 左侧 238 DIP 常驻侧栏 + 虚拟化日期分组网格（列数按可用宽度动态计算） | 328 DIP 信息面板停靠右侧；底部胶片带 126 DIP；缩放 `− / 读数 / +`、Fit、1:1 全部显示 |
| `721–900` | 搜索框收窄、副标题隐藏 | 信息面板改为右侧覆盖抽屉（带阴影）；胶片带 108 DIP |
| `≤ 720` | 顶栏 52 DIP；侧栏变为左侧覆盖抽屉（`translateX` 滑入 + 遮罩），通过菜单按钮打开；网格自动变为 2 列；隐藏“打开文件夹”桌面临时按钮 | 隐藏缩放 `±` 步进与 Fit/1:1 文本（保留缩放读数 chip，点按在适应/100% 间切换，仍支持双击与拖拽平移）；左右导航热区缩小；胶片带 92 DIP、单元 68×76 DIP；信息面板覆盖抽屉 |
| `≤ 480` | 侧栏宽 262 DIP；排序/缩略图 chip 只显示图标；网格外边距与间距收紧 | 文件副标题隐藏；状态栏隐藏次要元数据；提示左侧保留当前文件名 |

动态响应点：

- **图库网格**：`LibraryGrid` 订阅 `ScrollController.Scrolled` 只按 140px 桶更新可见范围；订阅 `UIRoot.LayoutCompleted` 读取滚动视口实际矩形，宽度变化时重算列数、单元尺寸与全部绝对定位坐标；仅实例化可见行。
- **舞台**：`StageController.OnPaint` 每次读取 `ctx.ContentBox` 与 `ctx.Scale`；尺寸/DPR 变化时重新计算 `fitScale / minScale / maxScale`，处于适应模式则重新适应，否则约束当前平移，不丢用户缩放位置。
- **胶片带**：`OnContentBoxChanged` 根据实际宽高切换紧凑度量（单元、间距、内边距），重新居中当前项并只补载可见 ±4 项缩略图。
- **安全区**：根容器通过 `env(safe-area-inset-*, 0px)` 为刘海/圆角/手势条留白；Android 边到边窗口与软键盘由 AwAUI 宿主处理。
- **触控目标**：手机布局按钮保持 36 DIP 图标热区，主要操作（选择图片、打开、重试）为 36–38 DIP 高；后续可进一步提升到 44–48 DIP。

### 0.3 实际交付与路线图对照

| 模块 | 已实现（本仓库） | 后续（Roadmap） |
|---|---|---|
| 核心/解码 | SimdCodecs 2.1.0 门面 + `HeifImageDecoder.Registration`；JPEG/PNG/APNG/WebP/GIF/TIFF/BMP/ICO/CUR/QOI/Netpbm/JP2/JBIG2 + HEIC；`ImageDecoder.Open(path)` 只读头扫描；`ApplyOrientation`；按像素预算选择 2 的幂缩放降采样；HDR/浮点/HEIF 10-bit 走 `ToFloats` 色调映射回退；缩略图优先嵌入预览 | 512px 瓦片金字塔、超大图窗口区域解码（`DecodeOptions.Region`）、完整 ICC 色彩管理、可调 HDR 曝光/映射、AVIF 升级、WIC/Magick 可选 Provider 程序集 |
| 缩略图/胶片带 | 内存 LRU（桌面 420 / 移动 160 条）+ 磁盘缓存（`Platform.Paths.Cache/thumbs`，键含路径/大小/mtime/规格）；`Strip=256 / Grid=512` 两档；胶片带完全自绘，支持滚轮横滚、拖拽滚动、点击切换、当前项居中、状态点（动图蓝/多页橙/HDR 紫/损坏红） | 胶片带悬停 Tooltip、惯性/弹簧居中、缩略图尺寸快捷滑杆、LOD 预取 |
| 查看舞台 | 深色舞台 + 自绘 `DrawingSurface`；滚轮锚点缩放、拖拽平移、双击/点按读数切换适应↔100%、Fit/1:1/±、键盘快捷键、左右导航、页码/尺寸分页器、动画播放/暂停、加载与错误卡片 | 双指捏合、平移惯性、查看模式旋转、复制/回收站/在文件夹中显示、幻灯片 |
| 信息面板 | Arc Badge + 文件/图像/色彩/EXIF 分区；HEIC、EXIF 方向、DPI、动画/页数、ICC 名称、HDR 标记；明确提示 ICC 尚未应用 | 点击复制字段、原始 Exif/XMP 折叠浏览、直方图 |
| 图库 | 扫描（4 并发读头）、文件名搜索、按日期/名称/大小/格式排序、日期分组虚拟化网格、单击/轻点直接打开、收藏/最近（应用数据文本持久化）、常用位置（图片/桌面/下载）、空状态与损坏条目、右键菜单、拖放打开 | 多选与范围选择、递归/跨文件夹连续浏览、缩略图大小滑杆 |
| 宿主 | Desktop（WinExe + `AwAppBuilder`，支持 CLI 文件/文件夹参数与 `--software`）；Android（`AwAUIActivity`，SAF 多选/目录选择，Release AOT）；Browser（`AwAUI.Browser.App`，WebAssembly + GitHub Pages，详见 0.12）；无头预览工具；xUnit 测试 | iOS / HarmonyOS 头（按需） |

### 0.4 实际工程结构

```text
Picasa.AwA.slnx
├─ src/Picasa.AwA.Core       领域模型、格式目录、ViewportMath、显示格式化（零 UI/解码依赖）
├─ src/Picasa.AwA.Imaging    ImageCodecService、CodecBootstrapper、PixelOps（SimdCodecs 适配）
├─ src/Picasa.AwA.App        纯 C# 组件、AppStore、StageController、Filmstrip、样式、ThumbnailService
├─ src/Picasa.AwA.Desktop    AwAUI.Desktop.App 入口，可 NativeAOT 发布
├─ src/Picasa.AwA.Android    AwAUI.Android.App 入口（MainActivity : AwAUIActivity）
├─ src/Picasa.AwA.Browser    AwAUI.Browser.App 入口（net10.0-browser）+ wwwroot 静态壳/字体
├─ tests/Picasa.AwA.Tests    xUnit：Core / Imaging / 无头 UI 集成（43 个测试）
└─ tools/Picasa.AwA.Preview  无头软件渲染截图 + 测试素材生成工具
```

### 0.5 NativeAOT 约束下的实现约定

- 不引入 `System.Text.Json` 反射序列化：收藏/最近用 `FAV\tpath` / `REC\tpath` 行文本；缩略图缓存的键摘要使用静态 `SHA256.HashData`，磁盘格式为带 `PTH1` 魔数的原始预乘 BGRA。
- 所有组件由父组件显式 `new` 出来，通过 `Provide<AppStore>()` / `Use<AppStore>()` 共享状态；`GridCell` 手写 `PropsEqual/AdoptProps`，不使用反射式绑定。
- 图标来自 `ArcIcons` 静态属性（编译期 SVG 文档），不动态加载程序集资源；字号/颜色/主题全部走 Arc 静态样式与 CSS token。
- 可选扩展（HEIF 默认随包）通过 MSBuild 属性 `EnableHeif=false` 可裁掉包与注册代码；WIC/Magick Provider 进入路线图时同样以显式 `PackageReference` + 组合根注册的方式接入，不使用 `Assembly.Load`。

---

## 1. 目标与范围

### 1.1 一句话定位

一个快、稳、格式覆盖广的本地图片查看器：左侧按文件夹浏览，中间大图查看，底部始终有可横向滚动的缩略图预览带（Picasa 式 filmstrip），看图时不被编辑功能干扰。

### 1.2 核心目标

1. **格式尽可能多**：内建支持 SimdCodecs 的全部栅格格式族，并保留可选扩展包接入 HEIC、AVIF、JXL、PSD、EXR、相机 RAW 等格式。
2. **看图体验优先**：打开即看、平滑缩放/平移、动画与多页可看、EXIF/ICC/HDR 信息透明、出错有明确反馈。
3. **Picasa 式信息架构**：
   - 图库视图：左侧文件夹/收藏/最近，右侧缩略图网格（按日期分组）。
   - 查看视图：深色舞台 + 顶部精简工具栏 + 底部缩略图预览带 + 可折叠信息面板。
4. **大目录可用**：万级文件目录不一次性解码；网格与胶片带都虚拟化，缩略图按需加载、可取消、有磁盘缓存。
5. **纯 C# 代码优先、跨平台、NativeAOT 友好**：共享 UI 不依赖任何平台后端；平台能力走 `Platform` 抽象。

### 1.3 明确不做（v1 非目标）

- 不做图片编辑：裁剪、调色、修复、文字、拼图、视频、上传分享均不在范围内。
- 不写回原图：不修改 EXIF 方向、不覆盖保存；收藏/最近等只写入应用数据。
- 不做 Picasa 的人脸识别、人物/地点聚类、相册同步、云图库。
- 不做 PDF、视频、3D 模型查看器。
- 不做完整资产管理系统；图库就是“浏览过的文件夹 + 最近 + 收藏”。

---

## 2. 技术基线（调研结论）

当前 NuGet 基线（v0.26 更新）：

| 依赖 | 版本 | 用途与说明 |
|---|---|---|
| `AwAUI.Desktop.App` | 0.4.0 | 桌面入口、Fluent 基础、AwAUI 运行时；共享 UI 不引用它 |
| `AwAUI` / `AwAUI.Imaging` / `AwAUI.Localization` / `AwAUI.Localization.Json` | 0.4.0 | 核心运行时、图像基础、官方本地化与 JSON 译文解析 |
| `AwAUI.Browser.App` / `AwAUI.Android.App` | 0.4.0 | 浏览器 WASM / Android NativeAOT 宿主 |
| `AwAUI.Arc` | 0.4.0 | Arc 控件、主题、Tailwind 工具类、弹簧/手势物理；已与 AwAUI 0.4.0 组合验证 |
| `Sdcb.SimdCodecs` | 2.1.0 | 内建解码门面；纯托管、SIMD、NativeAOT 兼容 |
| `Sdcb.SimdCodecs.Heif` | 2.1.0（可选） | HEIC 解码，需显式注册；HEVC 专利需产品侧决策 |
| `ZXing.Net` | 0.16.11 | 纯托管二维码识别 |
| `AwAUI.DevTools` | 0.4.0（仅 Debug） | 性能与重建诊断 |

### 2.1 必须尊重的 AwAUI / Arc 事实

- 只有 7 种内建元素；本项目的视觉树全部是 C# `Node` 对象与 Arc 组件，`Build()` 保持纯函数。
- Arc 主题注册方式（已从 Arc Gallery 源码确认）：
  - `Application.Initialize()` 中调用 `ArcControls.Register()`、`ArcTheme.Register()`。
  - 根组件 `OnMount()` 中调用 `ArcTheme.Attach(Root)`，再 `ArcTheme.Apply(t => t.Dark()...)`。
- `AwAUI.Graphics.Bitmap` 是 8 位/通道、**预乘 alpha**、非托管内存位图；后端按 `(Bitmap, Version)` 缓存 GPU 纹理。适合承载解码后的瓦片，但不适合每帧反复分配。
- `DrawingContext.DrawImage(Bitmap, srcRect, dstRect, sampling, opacity)` 走 GPU texture quad / 软件图像采样；`DrawingSurface` 可在不重建组件的情况下用 `InvalidatePaint()` 重绘，适合自绘舞台。
- **性能红线**：`OnPointerMove`、滚轮、16ms 定时器内不得写 `State<T>`；连续缩放/平移由控制器结构体 + `DrawingSurfaceElement.InvalidatePaint()` 驱动，只在离散事件（切换图片、手势结束、面板开关）写响应式状态。
- Arc 的 `LightboxGallery` / `PhotoGrid` 是展示型组件，图片以已解码 `Bitmap` 传入，不做万级目录虚拟化；它们的手势、居中、弹簧交互可作为参考，但生产查看器使用自研 `ViewerStage` 与 `Filmstrip`。
- Arc 可复用的现成组件：`Button`、`Tooltip`、`DropdownMenu` / `ContextMenu`、`Slider`、`ResizablePanels`、`ScrollArea`、`Select`、`Switch`、`Badge`、`Toast`、`Dialog`、`Breadcrumb`、`Tabs`、`VirtualizingUniformWrapPanel`；弹簧与惯性使用 Arc Core 的 `Springs` / `MotionValue` / `RubberBand` / `MomentumProjector`。

### 2.2 必须尊重的 SimdCodecs 事实

- `ImageDecoder.Open(string path)` 可对文件做内存映射并只读文件头；会话对象 `ImageDecoder` 不是线程安全的，每个解码任务独占一个会话并负责释放。
- 帧语义：静态图 1 帧；GIF / WebP / APNG / AVIF 等动画帧是**已合成的完整画布**；TIFF / JBIG2 等文档帧是页；ICO / CUR 是各个尺寸条目。`IImageFrameReader` 也不是线程安全的。
- 方向：`DecodeOptions.ApplyOrientation` 默认关闭；显示管线统一开启它，EXIF 方向只用于展示，不重复旋转。
- 缩放：`DecodeOptions.ScaleDenominator` 接受任意 2 的幂，但原生支持因格式而异（JPEG 2/4/8，JPEG 2000 为 2 的幂，PNG/WebP 有损静态/HEIF 边解边缩，其余先全解再 box 缩小）。`TryGetClosestSize` 只报告原生尺寸。
- 区域：`DecodeOptions.Region` 语义统一，但只有 HEIF、AVIF、TIFF、JPEG、PNG（非隔行）、WebP 有损静态是真正按需读取；其余是整幅解码后裁剪。JPEG 区域解码仍会熵解码整个码流，耗时可接近全幅。
- 体积上限：整幅输出受单个数组 2 GB 上限限制；浮点图像没有自动 8 位投影；HDR（PQ/HLG、增益图、浮点 TIFF/PFM）必须由查看器执行色调映射。
- 元数据：`ImageMetadata` 只透传原始 Exif / XMP / ICC；Exif 用 `ExifReader` 解析。`IccProfiles` 只提供描述、原色识别与 `WithCicp`，**没有完整 ICC 色彩管理/变换**，色彩转换需要本项目实现或接扩展。
- 多帧不会自动全部解码；帧数 × 画布大小就是内存。动画播放必须自己按 `Duration` 调度、顺序解码、限制预取。
- HEIC：需安装并注册 `Sdcb.SimdCodecs.Heif`；只支持 HEVC 静态图（8/10-bit、grid、irot/imir 等），不支持 alpha 辅助图、序列、HDR 增益图；PQ/HLG 不能走 8 位 `TryDecodeInto`。
- AVIF：调研时 SimdCodecs `main` 已有 `Sdcb.SimdCodecs.Avif` 并被门面引用（静态/动画、alpha、HDR、gain map、区域解码），但已发布 2.1.0 门面包不含它，NuGet 也没有独立 `Sdcb.SimdCodecs.Avif` 包。因此 AVIF 按“升级/插件能力”处理，不写成 2.1.0 的既有能力。

---

## 3. 产品与交互设计

### 3.1 两种主视图

```text
图库视图（Library）
┌──────────────────────────────────────────────────────────────────────────────┐
│ Picasa.AwA  [打开文件夹]  [搜索…]             排序▾  缩略图 ──●──  ♥  ⚙       │
├───────────────┬──────────────────────────────────────────────────────────────┤
│ 图库           │  2026年12月23日 · 128 张                                     │
│  最近         │  ┌──────┐ ┌──────┐ ┌──────┐ ┌──────┐ ┌──────┐               │
│  收藏         │  │ thumb│ │ thumb│ │[GIF] │ │ thumb│ │ thumb│               │
│ 文件夹        │  └──────┘ └──────┘ └──────┘ └──────┘ └──────┘               │
│  ▾ 图片       │  IMG_0001.jpg ...                                            │
│    ▸ 旅行     │  2026年12月20日 · 64 张                                       │
│    ▸ 相机导入 │  ...                                                         │
├───────────────┴──────────────────────────────────────────────────────────────┤
│ 已选择 2 项 · 42.1 MB                        [在查看器中打开] [清空选择]     │
└──────────────────────────────────────────────────────────────────────────────┘
```

```text
查看视图（Viewer，Picasa 式核心体验）
┌──────────────────────────────────────────────────────────────────────────────┐
│ ← 图库  旅行 / 2026-12 / IMG_2048.HEIC      12 / 318    − ──●── +  适应 1:1 │
│                                                     ♥  ⓘ  ▣  ▶放映  ⛶全屏    │
├──────────────────────────────────────────────────────────────────────────────┤
│                                                                              │
│   ‹                        ┌──────────────────────┐                        ›  │
│                            │                      │                           │
│                            │    主图 · 深灰舞台    │            ┌──────────┐   │
│                            │  (DrawingSurface)    │            │ 信息抽屉  │   │
│                            │                      │            │ 可折叠    │   │
│                            └──────────────────────┘            └──────────┘   │
│                                                                              │
├──────────────────────────────────────────────────────────────────────────────┤
│ ◀  [t1] [t2] [t3] [t4] [t5 当前] [t6] [t7] [t8] [t9] [t10] [t11] [t12]  ▶   │
├──────────────────────────────────────────────────────────────────────────────┤
│ IMG_2048.HEIC · HEIC · 4032×3024 · 6.2 MB · 色彩已转换至 sRGB · 100%        │
└──────────────────────────────────────────────────────────────────────────────┘
```

设计要点：

- **图库**的左侧是“最近 / 收藏 / 文件夹树”；右侧是按日期分组的缩略图网格。进入查看视图时左侧栏隐藏，回到图库时恢复原滚动位置、选中项和焦点。
- **查看视图**默认没有左栏，只有顶部命令栏、大图舞台、底部预览带、可折叠右侧信息面板。这正是 Picasa 最易识别的结构。
- 预览带（filmstrip）是查看视图的一等公民，默认显示；可隐藏/恢复。窗口较窄时只收紧内边距，不隐藏预览带。

### 3.2 图库视图

- **侧栏**
  - 最近：按最近查看时间排序，去重路径，最多保留 200 条（应用数据）。
  - 收藏：路径 + 备注（v1 仅路径与添加时间），数据存应用数据目录，不改文件。
  - 文件夹：懒加载目录树；点击节点加载该文件夹直接子文件（不递归），递归扫描放到“包含子文件夹”开关（P1）。
  - 不显示系统隐藏/受保护目录；无法访问的目录显示为禁用节点，不抛异常。
- **缩略图网格**
  - 行窗口虚拟化；固定单元格框（约 200 DIP，可 120–320 调整），图片按比例 contain，不因加载完成改变布局。
  - 按拍摄日期/修改日期分组（可切换排序：名称、修改时间、大小、格式、日期）；组头在滚动时吸顶（P1，可先不吸顶）。
  - 单元格角标：动画（GIF/WebP/APNG）、多页（TIFF/JBIG2）、多尺寸图标（ICO/CUR）、HDR、加载失败；悬停显示文件名、尺寸、格式、大小。
  - 选择：单击选择，Ctrl/Cmd 增减，Shift 连选，Ctrl+A 全选；底部栏显示数量和总大小；双击或 Enter 进入查看视图并定位到该项。
  - 右键菜单：打开、收藏、在文件管理器中显示（`Platform.Launcher.RevealAsync`）、复制路径、复制图片、移到回收站（见 3.5）。
  - 拖放文件/文件夹到窗口打开（P2，需平台拖放事件支持）。
- **空状态与加载**
  - 首次启动显示“打开文件夹”主按钮 + 最近列表（若有）；支持命令行传入文件或目录（桌面宿主）。
  - 目录扫描显示轻量进度/不确定进度条；扫描可取消；错误文件仍保留为“损坏”条目而不是静默消失。

### 3.3 查看视图

**顶部栏**

- 左：`← 图库`、面包屑（文件夹路径可点击回到图库对应位置）、当前文件名；长文件名中间省略。
- 中/右：`当前 / 总数`、缩放控制组（`−`、滑块、`+`、`适应`、`1:1`）、收藏、信息面板、胶片带开关、放映、全屏、更多菜单（复制、在文件夹中显示、移到回收站、打开方式等）。
- 顶部栏的图标按钮使用 Arc `Button`（ghost/icon 变体）+ `Tooltip` 显示名称与快捷键；工具栏不因缩放手势逐帧重建。

**舞台（核心）**

- 深灰中性背景（默认 `#0F1114`，可选纯黑 / 炭灰 / 浅灰），可切换透明棋盘格；不加模糊/滤镜，避免离屏层。
- 图片默认以适应窗口（Fit）方式打开；若小于视口，居中显示且不放大超过 100%（Fit 上限 100%），除非用户主动放大。
- 鼠标滚轮：以光标为锚点缩放（1.1–1.2 倍一轮）；`Ctrl+滚轮`（或设置项切换）也可改为切换上一张/下一张；水平滚动/触控板横滑切换相邻图片。
- 拖拽平移：超过 50% 视口尺寸或放大后才有可平移空间；边缘使用 Arc `RubberBand` 回弹，松手有轻微惯性（Arc `MomentumProjector`），系统“减弱动态效果”时关闭惯性。
- 双击：Fit ↔ 100%（以点击位置为锚点）；`0` 适应，`1` 实际像素，`+`/`-` 以视口中心或光标缩放。
- 导航：舞台左右边缘出现半透明 `‹` / `›` 热区与按钮；到达首/尾时回弹，不跨文件夹（P1 可加“跨文件夹连续浏览”开关）。
- 实际像素定义：100% = 图片 1 像素对应屏幕 1 **物理**像素（`zoom = 1 / dpiScale` 逻辑像素）；在 2× DPI 屏上查看 4000×3000 图片时 100% 只显示其一半逻辑尺寸。根据 `DrawingSurfacePaintContext.Scale` 与控制器变换矩阵换算。
- 缩放范围：以 100% 为基准约 1%–3200%；下限取 `min(适应缩放, 100% 缩放 / 100)`，保证超大图也能先完整适应窗口，且不会缩成不可见小点。
- 小图初始先显示已缓存的胶片带缩略图（快速模糊占位或直接拉伸），随后替换为清晰图；快速连续切换时取消前一任务，不产生“旧图后到覆盖新图”。
- 图片信息角标：大图阶段可显示分辨率、格式、HDR/色彩提示的轻量悬浮 chip（不遮挡图片主体）。
- 加载 / 错误态：舞台中心显示不确定进度与文件名；失败时显示错误卡片（原因、格式、文件路径）与“重试 / 下一个 / 在文件夹中显示”。

**底部预览带（Filmstrip，必做）**

- 横向排列当前文件夹的全部可浏览条目；固定缩略图框（默认 96×72 DIP，可 72–144 调整），等比 contain，不因图片比例不同改变节奏。
- 当前项：Arc 强调色 2px 边框 + 轻微抬升/缩放；自动滚动到视口中央（Arc 弹簧，减弱动态时直达）；用户手动拖动/滚动后暂停自动居中约 2 秒或直到下一次导航。
- 单击立即切换图片；拖动（超过阈值）只滚动带，不触发误选；滚轮横向滚动；`Ctrl+滚轮` 调整缩略图大小；左右按钮翻页；两端回弹。
- 角标：动画（▶/帧数）、多页（页数）、错误（警告）；HDR 可选小点，避免角标过多。
- 悬停 Tooltip：文件名、像素尺寸、格式、文件大小；加载中显示骨架占位；失败显示占位图标但保留位置。
- 虚拟化：只实现视口 ± 6 个单元格；缩略图加载状态保存在单元格本地状态里，不导致整个胶片带重建。
- 键盘 Home/End 第一张/最后一张；PageUp/PageDown 跳约一屏；选中即跟随切换主图。
- 右上角小按钮可收起预览带，舞台扩展并保持当前图片和 Fit 状态（`F` 键切换）。

**右侧信息面板（可折叠抽屉/停靠栏，默认关闭；宽屏可停靠）**

- 文件：文件名、完整路径（可复制）、格式、大小、修改时间。
- 图像：显示尺寸（已应用方向）、位深/采样类型、通道与 alpha、帧数/页数、DPI、动画时长与循环次数。
- 色彩：色彩原色（sRGB / Display P3 / BT.2020 等）、传递函数（SDR / PQ / HLG）、是否 HDR/增益图、ICC 名称、是否已转换/是否回退为 sRGB。
- 拍摄（若 EXIF 存在）：相机、镜头、焦距、光圈、快门、ISO、拍摄时间、GPS（默认只显示“含位置信息”及坐标复制，不主动展示地图）、方向。
- 原始元数据：可折叠显示 Exif/XMP 条目摘要；不直接倾倒大段字节。
- 多页/多尺寸文档：页面/尺寸切换器（上一页/下一页、页码、缩略拼图可选），与动画控制区分。

**动画与多帧播放**

- 格式：GIF、APNG、动画 WebP；AVIF 动画在对应解码器可用后自动启用。TIFF/JBIG2/ICO 按“页/尺寸”处理，不自动播放。
- 进入查看视图默认自动播放（可设置）；`Space` 播放/暂停；暂停时 `,` / `.` 逐帧（P1）。
- 使用 `IImageFrameReader` 顺序解码到固定数量的 `Bitmap` 缓冲（双缓冲或三缓冲），按帧 `Duration` 累加计时，不以固定 16ms 递增帧号；时长缺失时用合理默认（如 100ms），时长过短钳制到 ≥ 20ms。
- 画面不可见（应用最小化、预览带滚动走、切换文档）时暂停解码与计时；恢复时按原时间线继续。
- 动画尺寸超过显示预算时先降采样到视口需要的大小再播放，禁止为动画保留整段全分辨率帧。
- 状态栏/舞台角标显示 `▶ 12/48` 或暂停状态。

### 3.4 视觉与动效

- 默认 Arc 深色主题：`ArcTheme.Apply(t => t.Dark().Accent(ArcAccentPreset.Blue))`；强调色使用 Arc token，不在组件里散落硬编码颜色。
- 查看器背景、缩略图底色、选中态等用少量 `--picasa-*` CSS 变量在全局样式表中定义，并映射到 Arc 语义 token，便于后续支持 Arc 强调色切换。
- 字体：Arc Fonts（Geist / Geist Mono），中文回退系统 CJK 字体；数字与快捷键提示使用等宽字体。
- 动效：只用 Arc 弹簧/Tailwind 过渡做面板展开、胶片带居中、选中态、Fit↔100% 的短过渡；连续缩放/平移不加平滑延迟（直接跟手）；`ArcMotionLevel.Reduced/Off` 与系统“减弱动态效果”必须生效。
- 避免性能雷区：不大面积 `backdrop-filter`、不做整块容器小角度旋转、不在高频路径使用 `box-shadow` 大模糊。

### 3.5 命令与快捷键

统一 `CommandRegistry`：工具栏、按钮、右键菜单、快捷键都调用同一个命令；文本输入聚焦时屏蔽单字母快捷键。

| 上下文 | 键位 | 命令 |
|---|---|---|
| 全局 | `Ctrl+O` / `Ctrl+Shift+O` | 打开文件夹 / 打开文件 |
| 全局 | `Esc` | 关闭弹层；查看视图回到图库；全屏时退出全屏 |
| 图库 | 方向键、`Enter`、`Ctrl+A`、`Ctrl+C`、`Del` | 网格导航、打开、全选、复制图片、移到回收站 |
| 查看 | `←` / `→`、`Home` / `End` | 上一张 / 下一张、第一张 / 最后一张 |
| 查看 | 滚轮、`+` / `-`、`0`、`1`、双击 | 光标锚定缩放、放大/缩小、适应、100%、切换适应/100% |
| 查看 | `Space` | 动画播放/暂停；静态图不响应 |
| 查看 | `F`、`I`、`F11`、`F5` | 切换预览带、切换信息面板、全屏、幻灯片放映（P1） |
| 查看 | `Ctrl+C`、`Ctrl+Shift+C` | 复制图片到剪贴板、复制文件路径 |
| 查看 | `Del` | 移到回收站（先确认；经平台文件操作服务） |
| 胶片带 | `Home` / `End`、`PageUp` / `PageDown`、`Ctrl+滚轮` | 跳转首尾、翻页、调整缩略图大小 |

- 复制图片优先用 `Platform.Clipboard`（`SetImageAsync` 或 `SetDataAsync` 带格式字节）；不支持时复制路径并给出 Toast。
- 删除：默认调用宿主实现的 `IFileOperationsService.MoveToTrashAsync`（若平台支持），否则 `Platform.Dialogs.ConfirmAsync` 后删除；绝不在 UI 组件内直接 `File.Delete`。

---

## 4. 图片格式支持策略

### 4.1 分层模型

```text
CodecRegistry（显式注册，无反射）
 ├─ SimdCodecsProvider            内建主力：JPEG/PNG/WebP/TIFF/GIF/BMP/ICO/QOI/PNM/JP2/JBIG2
 ├─ HeifCodecProvider             可选程序集：注册 Sdcb.SimdCodecs.Heif
 ├─ AvifCodecProvider             跟随 SimdCodecs 版本 / 可选插件
 ├─ WicCodecProvider (Windows)    可选：系统已装解码器（JXL/HEIF/AVIF/JXR/RAW/DDS…）
 ├─ MagickCodecProvider           可选：PSD/EXR/HDR/TGA/PCX/XCF/…（重依赖，不进核心包）
 └─ 其他第三方 ICodecProvider     社区/自研扩展
```

- **内容嗅探优先**：文件扩展名只用于目录初筛与图标，真正能否解码以文件头/解码器探测为准。
- 每个 Provider 声明：`Id`、`DisplayName`、`Extensions`、`Probe`、`TryOpenAsync`、`CanEncode`（若未来加导出）。
- 不使用 `Type.GetType`/反射扫描；Provider 在组合根（Desktop 或测试）显式注册，NativeAOT 安全。
- 打开文件时依次尝试已注册 Provider；格式可被多个 Provider 支持时按优先级（内建优先）。解码失败不会静默返回错误像素，而是给出统一错误。

### 4.2 内建支持矩阵（SimdCodecs 2.1.0，随包提供）

| 格式族 | 常见扩展名 | 解码能力要点 | 查看器处理 |
|---|---|---|---|
| JPEG | `.jpg` `.jpeg` `.jpe` `.jfif` | Baseline/Progressive/无损 SOF3、CMYK/YCCK、1/2–1/8 缩放、EXIF 方向、Ultra HDR 增益图 | 常规静态；增益图/浮点走 HDR→SDR 路径 |
| PNG / APNG | `.png` `.apng` | 1–16 位、alpha、调色板、APNG、cICP/mDCV/cLLI 标记 | 静态/动画；HDR 标记显示与色调映射 |
| WebP | `.webp` | 有损/无损、alpha、动画、原生缩放 | 静态/动画 |
| GIF | `.gif` | 动画、1 位 alpha、循环次数 | 动画 |
| TIFF | `.tif` `.tiff` | 多页、BigTIFF、8/16/32 位整数与浮点、条带/瓦片、JPEG/Deflate/LZW/PackBits/CCITT | 多页分页；浮点走 HDR→SDR |
| BMP | `.bmp` `.dib` | Windows/OS2 各变体、RLE、位域、内嵌 PNG | 静态 |
| ICO / CUR | `.ico` `.cur` | 多尺寸条目、PNG/DIB、热点 | 多尺寸切换器 |
| QOI | `.qoi` | RGB/RGBA | 静态 |
| Netpbm | `.pbm` `.pgm` `.ppm` `.pnm` `.pam` `.pfm` | 明文/RAW、最高 16 位、PAM、PFM 浮点 | PFM 走浮点显示路径 |
| JPEG 2000 | `.jp2` `.j2k` `.j2c` 等 | Part 1、JP2 alpha、分辨率缩减、瓦片并行 | 静态/多分量；大图按区域解码 |
| JBIG2 | `.jb2` `.jbig2` | 独立文件（`Jbig2Decoder.DecodeFile`），可跨页 | 双值/多页；不承诺 PDF 内嵌流 |

> 扩展名仅列出主要形式；最终以 Provider 的嗅探结果为准。ICO/CUR 的多尺寸、TIFF 的页、JBIG2 的页都按“文档帧”而非动画处理。

### 4.3 可选/扩展格式

| 格式 | 来源 | 设计处理 |
|---|---|---|
| HEIC / HEIF | `Sdcb.SimdCodecs.Heif` 2.1.0 | 独立可选包；启动时 `ImageCodecs.Register(HeifImageDecoder.Registration)`；仅 HEVC 静态图；无 alpha 辅助图/序列/HDR 增益图；构建开关与产品许可说明 |
| AVIF | SimdCodecs main 已有源码；已发布 2.1.0 未含 | M0 验证新版本；升级后通过门面自动支持；否则走 WIC/插件。不要为 AVIF 单独分叉解码逻辑 |
| JPEG XL / JPEG XR / camera RAW / DDS 等 | Windows WIC（需系统扩展/编解码器）或 Magick.NET | 独立可选 Provider 程序集，由宿主注册；不可用/未安装时格式列表与错误提示明确说明 |
| PSD / OpenEXR / Radiance HDR / TGA / PCX / XCF 等 | Magick.NET 可选 Provider（重依赖，可能不兼容 NativeAOT/WASM） | 不进核心包；仅桌面版按需分发；按实际打包的委托库能力验证，不预先承诺 |
| SVG | AwAUI.Svg | 作为矢量文档，不混入栅格瓦片管线；P2 可做独立矢量查看视图或按视口光栅化 Provider |

### 4.4 对用户可见的“格式不足”反馈

- 扩展名认识但解码器未启用：`HEIC 文件需要启用 HEIC 解码组件`（并给出启用说明）。
- 扩展名不认识但文件头像图片：`未能识别的图片格式`。
- 解码器存在但文件损坏：`图片数据损坏：<解码器原因摘要>`。
- 支持但超出内存预算：`图片过大，当前仅显示缩放预览` / `已启用按区域解码`，不崩溃。

---

## 5. 总体架构

### 5.1 分层与项目

```text
Picasa.AwA.Desktop (WinExe, AwAUI.Desktop.App)
   └─ 组合根：注册 Arc、Codec Provider、Platform 服务、打开参数
        ↓
Picasa.AwA.App (纯 C# 代码优先 UI，共享、平台无关)
   ├─ Shell / 图库视图 / 查看视图 / 信息面板 / 胶片带 / 舞台
   ├─ Stores、命令、平台服务适配
   └─ 只引用 AwAUI 基础 + AwAUI.Arc + Core + Imaging
        ↓                         ↓
Picasa.AwA.Imaging            Picasa.AwA.Core
   ├─ Codec Provider 适配       ├─ 领域模型（MediaItem / ImageDocument / Frame…）
   ├─ 解码规划与瓦片/缩略图      ├─ 视口变换与 Fit/缩放/分块数学（纯函数）
   ├─ EXIF / 色彩 / HDR 转换    ├─ 排序、分组、选择、导航规则
   └─ 缓存与解码调度            └─ 无 UI、无 SimdCodecs、无 AwAUI 依赖
```

- `Picasa.AwA.App` 不引用 `AwAUI.Desktop.*` / `AwAUI.Win32` 等平台后端；平台能力通过 `Platform` 与自定义服务接口。
- `Picasa.AwA.Browser` 是极薄的 WebAssembly 宿主（`AwAUI.Browser.App` + `wwwroot` 启动壳/字体），复用 `PicasaApplication` 与整个共享 UI；浏览器差异通过 `OperatingSystem.IsBrowser()` 与 `Platform` 能力探测收敛在 App 内。
- 目标框架跟随 AwAUI/Arc 的 `net10.0`（可使用 net11.0 SDK 构建）；启用可空引用、NativeAOT 分析。
- 所有 UI 项目在 `Directory.Build.props` 中统一 `<AwAUIUseMarkup>false</AwAUIUseMarkup>`，不引用 `AwAUI.Markup`，仓库中不出现 `.awaui`。

### 5.2 关键领域模型（概念）

```csharp
// Core：无框架依赖
sealed record MediaItem(MediaId Id, string FullPath, string FileName, long SizeBytes, DateTime ModifiedUtc);
sealed record FrameDescriptor(int Index, int Width, int Height, TimeSpan? Duration, FrameKind Kind);
enum FrameKind { Still, AnimationFrame, Page, IconSize }

sealed record ImageHeader(
    FormatId Format, int StoredWidth, int StoredHeight, int DisplayWidth, int DisplayHeight,
    int BitDepth, SampleKind SampleKind, bool HasAlpha, int FrameCount, Orientation Orientation,
    ColorInfo Color, bool HasHdr, bool HasEmbeddedThumbnail, double? DpiX, double? DpiY);

sealed record ImageDocument(MediaId Id, ImageHeader Header, FrameLayout Frames, MetadataBundle Metadata);

// Imaging：每个打开的文档对应一个可释放的会话
interface IImageSession : IAsyncDisposable
{
    ImageHeader Header { get; }
    ValueTask<DecodedFrame> DecodeAsync(DecodeRequest request, CancellationToken ct);
    ValueTask<byte[]?> DecodeEmbeddedThumbnailAsync(int maxEdge, CancellationToken ct);
    ValueTask<FrameDescriptor> GetFrameAsync(int index, CancellationToken ct);
}
sealed record DecodeRequest(int FrameIndex, PixelRect? Region, int ScaleDenominator, bool ApplyOrientation, OutputIntent Intent);
```

实际实现时按接口隔离，不让 Core 依赖 Imaging，也不让 Imaging 依赖 AwAUI 控件类型。

### 5.3 状态划分（避免大重建）

| 归属 | 内容 | 更新频率 |
|---|---|---|
| `LibraryStore` | 当前节点、条目数组、排序、选择集合、扫描状态 | 低（目录切换、选择） |
| `ViewerStore` | 当前条目索引、当前文档、帧/页索引、播放开关、面板开关、胶片带可见性 | 低（切换、离散命令） |
| `ViewportController`（非响应式） | scale、tx、ty、速度、锚点、DPR、活动指针会话、当前需要的清晰级别 | 高（每帧/每次指针移动），不写 `State` |
| `FilmstripController` | 滚动偏移、惯性、目标居中索引、缩略图尺寸 | 高（滚动），不写 `State` |
| 缩略图单元本地状态 | 该格的 `Bitmap?`、加载/失败状态 | 每格独立，加载完成只重建该格 |
| `AnimationController` | 当前帧、计时、缓冲 Bitmap、播放状态（离散部分进 Store） | 帧级；只通过 `InvalidatePaint`/位图替换更新舞台 |
| 全局 `AppState` | 主题、偏好（背景、自动播放、胶片带大小）、Toast | 低 |

规则：

- `Build()` 纯净；集合整体替换（`State<T>.Update(...)`），循环组件带稳定 `Key`（媒体用规范化路径/ID）。
- 子组件通过 `Provide/Use` 或子 Store 获取所需状态；父组件不订阅高频值。
- 大量条目只在视图窗口内实例化；不把 `IReadOnlyList<MediaItem>` 的每个条目直接映射成常驻组件。
- 所有订阅、计时器、指针捕获、动画循环在 `OnUnmount` 释放。

### 5.4 组合根与启动

```csharp
// Program.cs（Desktop，示意）
return AwAppBuilder.Create().Run<PicasaApplication>(args);

// PicasaApplication.Initialize()
ArcControls.Register();
ArcTheme.Register();
CodecBootstrapper.RegisterBuiltins(enableHeif: BuildFeatures.HeifEnabled);
// 可选：Host 注入 WIC 等 Provider

// 根组件 OnMount()
ArcTheme.Attach(Root);
ArcTheme.Apply(t => t.Dark().Accent(ArcAccentPreset.Blue));
```

- 窗口：`ConfigureMainWindow` 设置标题 `Picasa.AwA`、初始尺寸约 1440×900；最小尺寸与平台细节在实现时按 `WindowOptions` 实际支持属性设置。
- `CodecBootstrapper` 只执行一次幂等注册；HEIF 开关为编译期/启动参数特性，关闭时仍能识别格式并给出提示。
- 传入命令行文件/目录：桌面宿主解析路径并交给 `LibraryStore`/`ViewerStore` 初始打开。

---

## 6. 图像管线

### 6.1 打开与扫描流程

```text
选择文件夹
 → 枚举文件（跳过隐藏/无权限项，按扩展名白名单预筛）
 → 每文件后台打开 ImageDecoder(session) 读 Header（内存映射 / 仅读文件头）
 → 生成 MediaItem + 轻量 Header（尺寸、格式、帧数、HDR、动画）
 → 排序/分组 → 发布到 LibraryStore（分批增量更新，避免一次大数组重建）
 → 可见缩略图请求 ThumbnailService
```

- 扫描在后台线程，使用 `CancellationToken`；一次只允许一个活动扫描，切换目录即取消旧扫描。
- 目录项上限保护（例如 50,000 项）与超时提示；扫描大目录时先显示前 N 项，再增量补齐。
- 扩展名白名单由已注册 Provider 动态合并；另提供“也尝试未知扩展名”选项（只嗅探文件头，P2）。
- 文件变化：v1 打开/切回窗口时检测 mtime/size 不一致并重新加载；文件系统监听 P2。

### 6.2 解码规划（最关键的性能设计）

SimdCodecs 的能力不均匀，所以**不能简单地“每个 256px 瓦片调用一次 Region 解码”**。按图像规模走三条路径：

| 路径 | 触发条件（可配置） | 做法 |
|---|---|---|
| **A. 单张位图** | 方向校正后像素数 ≤ `SingleBitmapBudget`（桌面默认约 24 MP，且单边 ≤ 8192，RGBA 预算约 96 MB） | 后台解码一次（应用方向；能原生 1/2 缩放且只需预览时可用 `ScaleDenominator`；最终仍保证 100% 像素需要时重解或全解），归一化为 BGRA 预乘 `Bitmap`，舞台用 `DrawImage` 直接缩放绘制 |
| **B. 瓦片金字塔** | 超过 A 但 ≤ `FullDecodeBudget`（默认约 64 MP / 约 256 MB RGBA，随设备内存调整） | 全幅解码一次（临时全幅缓冲）→ 生成 512px 第 0 级瓦片 + 逐级 1/2 box 降采样金字塔 → 立即释放全幅缓冲；视口按显示密度选取级别，只上传/保留可见瓦片 |
| **C. 窗口区域解码** | 超过 `FullDecodeBudget` 或单幅分配超限 | 先用 `ScaleDenominator` 解出适配屏幕的预览（不支持时用嵌入缩略图）→ 仅对可见区域 + 边距按 `Region` 解码（对齐到 512/1024 像素网格，避免 256px 小区域反复解）；按瓦片缓存；对无原生区域支持的格式合并为更大区域（1024–2048px）并串行/低并发，UI 明确提示“按区域解码” |

补充规则：

- **选择级别**：根据 `物理像素显示缩放 = dpr * zoom` 选择瓦片分辨率级别，若相邻两级都可用，选择 ≥ 目标且不超过 2× 的级别；禁止过度解码到远超屏幕需求的分辨率（除非 100% 查看）。
- **锚定缩放**：缩放/平移时先用已有瓦片（允许短暂上采样模糊）并异步换入清晰瓦片；防抖约 80–120ms 后再为最终视口请求新级别/新区域；快速手势中不为中间态反复解码。
- **方向**：所有用于显示的 `DecodeOptions` 都 `ApplyOrientation = true`，宽高、区域、瓦片索引统一使用方向校正后的坐标；元数据里的 EXIF Orientation 显示为已归一化。
- **EXIF 嵌入缩略图**：可用时立即作为占位预览；不作为最终显示（质量与裁剪可能不可靠）。
- **颜色/预乘**：优先让 SimdCodecs 解码为 BGRA 预乘（与 AwAUI `Bitmap` 的内存布局一致）；若某些路径不支持，则在 `PixelNormalizer` 中完成转置 + 颜色转换 + 预乘。`Bitmap` 的创建/像素写入/释放必须在 UI 线程或通过 UI 线程交接，且需 `Invalidate()`/新 `Bitmap` 让渲染器刷新纹理。
- **解码线程模型**：
  - 前台解码通道（当前文档的预览/全幅/瓦片，1–2 并发）；缩略图通道（2–4 并发）；预取通道（1 并发，空闲时工作）。
  - 优先级：当前视口 > 胶片带可见缩略图 > 网格可见缩略图 > 邻居预取 > 后台缩略图补全。
  - HEIF/JPEG 2000 等解码器内部可能自行并行，限制外部并发数避免 CPU/内存峰值叠加。
  - 每个任务独立打开 `ImageDecoder` 会话（或按文档持有的专用工作线程），用完即释放；`ImageDecoder`/帧读取器绝不跨线程共享。
- **失败与安全**：
  - 解码前用 Header 计算像素数与字节预算；超过上限时拒绝整幅解码，转 C 路径或直接报“过大/内存不足”。
  - 捕获 `InvalidDataException`、`NotSupportedException`、`OutOfMemoryException`、`IOException` 并转成用户可读错误；异常输入不得让进程崩溃。
  - SimdCodecs 单数组 2 GB 上限意味着规划器必须远早于 2 GB 就切到缩放/区域路径。
- **缓存**：
  - 每个文档的瓦片缓存有硬上限（默认 256 MB 或预算内），跨文档总缓存 LRU；切换文档时保留上一张的低级预览以加速返回。
  - `Bitmap` 释放只发生在它不再被当前帧 DisplayList 引用之后（切换后下一帧/显式失效后再释放），避免渲染器读到已释放内存。

### 6.3 缩略图管线与预览列表数据

- 两个尺寸桶：`Strip`（最长边约 192 物理像素）与 `Grid`（最长边约 512 物理像素）；按 `dpr` 取整但不无限增长；未来可加 `Fit` 预览桶。
- 步骤：内存缓存 → 磁盘缓存 → 解码器嵌入缩略图（若可用且够大）→ `ScaleDenominator` 优先的降采样解码 → 精确 box 缩略 → 写回内存/磁盘缓存。
- 磁盘缓存：
  - 位置通过 `Platform.Paths` 的应用缓存目录；文件按哈希分片；键含规范化路径、文件大小、mtime ticks、桶大小、缓存算法版本。
  - 载荷保存为带小头部的编码图像（不透明用有损 WebP/JPEG，含 alpha 用无损 WebP/PNG），或直接 Deflate 压缩的预乘 BGRA；原子写入（临时文件 + rename）。
  - 总容量上限（默认 1 GB，可配置）；后台按 LRU 清理；损坏缓存条目自动丢弃并重试一次。
- 内存缓存：按字节计 LRU（默认 128 MB）；胶片带当前窗口 ± 6 与网格可见行优先；快速滚动离开的单元格请求立即取消，不占队列。
- 负缓存：失败结果记录原因（带文件戳），本次会话不无限重试；用户点“重试”可强制刷新。
- 预览带当前项切换时：先用 `Strip` 缓存或 `Grid` 缓存占位，再发当前文档请求；当前图稳定后预取前后各 1 张的头信息与 `Grid` 缩略图（受预算限制）。

### 6.4 色彩、位深与 HDR

- **SDR 8 位**：显示主路径。解码为 8 位直通/预乘；显示目标是 sRGB。
- **ICC / 宽色域**：
  - 读取 `ImageInfo.ColorEncoding` 与原始 ICC；`IccProfiles.Describe/TryGetPrimaries` 用于信息面板与快速判断。
  - v1 优先实现常见矩阵-曲线型 RGB 配置（sRGB、Display P3、Adobe RGB 等原色 + TRC）到 sRGB 的 CPU 转换；查表型/不支持配置回退“按 sRGB 显示”并在信息面板与状态栏明确标注“色彩配置文件未应用”。
  - 色彩转换在缩略图/瓦片归一化阶段完成（若先转换再降采样，线性光处理更正确；实现时保证同一文档各路径一致）。
- **16 位整数**：SDR 可降为 8 位（可加有序抖动）；HDR 标记或浮点源走 HDR 路径。
- **HDR / 浮点**（Ultra HDR JPEG 增益图、AVIF/HEIF PQ/HLG、16 位 JP2、浮点 TIFF/PFM、带 cICP HDR 的 PNG/AVIF）：
  - v1 统一**色调映射到 SDR sRGB** 后显示，不声称支持 HDR 交换链输出；信息面板显示 HDR 类型/传递函数/曝光提示。
  - 解码器给出 `IDecodedImage`（可能 16 位/浮点）时，用其浮点/16 位视图做曝光归一 + 简单色调映射（如线性拉伸/Reinhard 类，后续可提供“曝光”滑块与多种映射）；直接使用 `StretchToRgba8` 只作最简回退。
  - 对于 SimdCodecs 门面 8 位 `TryDecodeInto` 会失败的 HDR 源（如 HEIF PQ/HLG），必须走 `Decode` 拿到 `IDecodedImage` 再转换，不可只调用 8 位路径。
- **透明**：舞台棋盘格只作为渲染背景；位图保留预乘 alpha；缩略图在统一深色底上合成显示，避免透明图看不清。

### 6.5 动画 / 多页

- 当前文档打开时读取 `FrameCount`、`LoopCount` 与各帧 `Duration`；页面型文档（TIFF/JBIG2）与尺寸型（ICO）不发自动播放定时器。
- 动画播放器由 `AnimationController` 独占一个解码工作线程：顺序 `TryDecodeFrameInto` 到 2–3 个复用缓冲（按需要的缩放尺寸；若无法缩放到目标尺寸，则先解全帧再降采样，超预算拒绝并提示），UI 线程只做“缓冲交换 + 失效舞台”。
- 采用单调时钟与 `Duration` 累加；避免 `.NET Timer` 累积漂移；页面不可见/窗口失活时暂停；`LoopCount == 0` 为无限循环，有限次数播完停在最后一帧并显示重播按钮。
- 暂停/继续只控制调度，不重置帧号；切换文档时取消并释放所有帧缓冲。
- 多页控件与胶片带分离：胶片带始终是“文件列表”，信息面板与查看器底部状态提供“第 3 / 12 页”及上/下页按钮。

---

## 7. 舞台渲染与交互细节

### 7.1 变换与坐标

- 坐标约定：图片坐标（方向校正后，原点左上）、视口逻辑坐标、设备物理像素。变换保存 `scale`（1 图片像素 = `scale` 逻辑像素）与平移 `(tx, ty)`，即 `屏幕逻辑坐标 = 图片坐标 * scale + (tx, ty)`。
- DPI 与百分比：设舞台逻辑尺寸为 `vw × vh`，`dpr = DrawingSurfacePaintContext.Scale`（每逻辑像素的设备像素数）。`100%` 对应 `s100 = 1 / dpr`（图片 1 像素 = 屏幕 1 物理像素）；UI 显示百分比 `p = scale / s100 * 100%`。
- Fit：`sFit = min(vw / iw, vh / ih, s100)`——按逻辑像素完整装入舞台，且小图不会被放大超过 100%；初始缩放取 `sFit`。缩放范围：`scaleMin = min(sFit, s100 / 100)`，`scaleMax = s100 * 32`（即约 1%–3200%，但超大图的 Fit 始终可用）。
- 光标锚定缩放：`p = (cursor - t) / s`，`s' = clamp(s * k)`，`t' = cursor - p * s'`；平移边界按图片与视口关系夹紧，超出部分用于橡皮筋回弹。
- 稳定缩放的指数：`k = exp(-deltaY * sensitivity)`，不同平台滚轮步长统一；触控板捏合走手势缩放事件（P1）。
- 变换推理由 `ViewportMath` 纯函数负责并单测；舞台控制器只做事件接线与帧失效。

### 7.2 自绘舞台（零重建）

- `ViewerStage` 组件持有一个持久 `Ref<Element>` 指向 `DrawingSurfaceElement` 与一个 `ViewerSurfaceController`。
- `Build()` 只在文档/帧/背景/切换时返回 `DrawingSurface`（固定 `Draw` 委托、`PaintVersion` 由离散状态驱动）；手势期间直接改控制器字段并调用 `surfaceElement.InvalidatePaint()`。
- `Draw` 回调（每帧）：
  1. 裁剪到舞台内容盒；绘制深灰背景或棋盘格（预生成/缓存棋盘格图案）。
  2. 计算可见图片区域与当前应显示的源（单张 `Bitmap` 或瓦片列表，按级别排序）。
  3. 对每个可见瓦片调用 `dc.DrawImage(bitmap, srcRect, dstRect, sampling, opacity)`；图片外区域不绘制。
  4. 绘制轻量覆盖层：左右边缘导航热区、缩放百分比/加载提示（用缓存的文本布局或仅在离散变化时更新；不在每帧排布大量文本）。
- 采样：缩小/普通缩放用线性采样（后续可加 mip 或高质量重采样）；放大到 ≥ 400% 可切换最近邻（像素查看模式，工具栏/设置开关）。
- 手势：`PointerDragSession` 管理单指针捕获；`OnPointerDown/Move/Up/Cancel` 与 `OnUnmount` 正确释放捕获；双指捏合与触摸板支持按 AwAUI 手势事件逐步补齐。
- `InvalidatePaint()` 与瓦片到达：后台解码结果通过 UI 线程交给控制器写入缓存，替换目标 `Bitmap` 后对相关矩形或整面 `InvalidatePaint`；不写全局 `State`，因而 60/120fps 手势期间零组件重建。
- 组件卸载/切换文档：释放捕获、取消订阅、释放自己拥有的位图（已被替换且不再引用的）；`DrawingSurface` 被移除后不保留渲染引用。

### 7.3 性能预算（中端桌面目标）

- 平移/缩放：稳定 60fps，手势帧不做文件 I/O、不分配大缓冲、不解码；UI 线程单帧托管分配尽量接近 0。
- 缩略图：可见单元格首张目标 < 50–100ms（小图/缓存命中更快），加载不阻塞当前大图解码（独立通道/优先级）。
- 打开普通 12–24MP JPEG：先显示缩略图占位，预览/全幅尽快呈现（具体耗时以目标硬件实测为准，不写死承诺）。
- 内存：缩略图内存缓存 + 瓦片缓存 + 当前解码工作缓冲均有硬上限；切换图片后旧文档缓冲在一个往返内回收。
- 连续快速下一张/上一张 20 次后，不残留未取消的解码任务与旧文档大缓冲。

---

## 8. UI 组件拆分（纯 C# 代码优先）

```text
PicasaApplication : Application
└─ AppShell : Component                       (Provide stores/services)
   ├─ AppCommandBar : Component               (图库/查看共用顶部栏或由两个视图各自组合)
   ├─ LibraryView : Component
   │  ├─ LibrarySidebar : Component           (最近/收藏/文件夹树)
   │  ├─ LibraryToolbar : Component           (搜索/排序/缩略图大小)
   │  ├─ ThumbnailGridView : Component        (自研行虚拟化分组网格)
   │  │  └─ ThumbnailCell : Component         (本地缩略图状态)
   │  └─ SelectionBar : Component
   ├─ ViewerView : Component
   │  ├─ ViewerTopBar : Component
   │  ├─ ViewerStageHost : Component          (挂接 ViewerStage)
   │  │  └─ ViewerStage : Component           (DrawingSurface + Controller)
   │  ├─ Filmstrip : Component                (自研横向虚拟化列表 + Controller)
   │  │  └─ FilmstripCell : Component
   │  ├─ InfoPanel : Component                (EXIF/ICC/动画/多页)
   │  └─ ViewerStatusBar : Component
   ├─ SlideshowOverlay : Component            (P1)
   └─ Toast层 / 全局确认对话框
```

- 通用小组件：`IconButton`、`SectionHeader`、`PropertyRow`、`FormatBadge`、`LoadingPlaceholder`、`ErrorCard`、`EmptyState`、`ThumbnailBadge`。这些用 `Build()` 组合 Arc 组件与 `Div`/`Text`。
- 组件 props 少而稳定；可重排/过滤的列表项一律稳定 `Key`；避免在循环里捕获循环变量的 lambda 作为子组件 props；不把新 `ToList()`/非 record 对象作为高频 props。
- 组件样式：app 级 token 与基础 class 放在根组件 `GlobalStyleSheet`；复杂局部装饰使用 Arc 工具类/独立少量 CSS class；禁止动态拼接 `style` 做高频布局（仅位置/尺寸等真正动态值走覆盖 API）。
- 可访问性：图标按钮带可读标签；胶片带/网格支持键盘焦点与可见焦点环；缩略图有可读名称；动效尊重减少动态；颜色对比满足暗色主题可读性。

### 8.1 目录结构（建议）

```text
Picasa.AwA/
├─ Picasa.AwA.slnx
├─ Directory.Build.props            (AwAUIUseMarkup=false 等)
├─ DESIGN.md
├─ src/
│  ├─ Picasa.AwA.Core/              (模型 + ViewportMath + 排序/导航)
│  ├─ Picasa.AwA.Imaging/           (Codec 适配、解码规划、缩略图、元数据、色彩/HDR)
│  ├─ Picasa.AwA.App/               (Application + Components + Stores + Styles)
│  └─ Picasa.AwA.Desktop/           (Program.cs 组合根)
└─ tests/
   ├─ Picasa.AwA.Core.Tests/
   ├─ Picasa.AwA.Imaging.Tests/
   └─ Picasa.AwA.App.Tests/         (AwAUI.Headless)
```

后续可选项目：`Picasa.AwA.Codecs.Heif`（若想与核心解码包解耦）、`Picasa.AwA.Codecs.WindowsWic`、`Picasa.AwA.Codecs.Magick`。核心 `Imaging` 通过 MSBuild 属性或组合根开关决定是否引用 Heif 包。

### 8.2 服务接口（概念）

```csharp
interface ILibraryService { Task<FolderSnapshot> LoadFolderAsync(string path, FolderQuery query, CancellationToken ct); }
interface IDocumentService { Task<ImageDocument> OpenAsync(MediaItem item, CancellationToken ct); ValueTask ReleaseAsync(ImageDocument doc); }
interface IThumbnailService { ValueTask<ThumbnailHandle> GetAsync(MediaItem item, ThumbnailBucket bucket, CancellationToken ct); }
interface IFileOperationsService { Task<bool> MoveToTrashAsync(string path, CancellationToken ct); }
interface IAppPreferences { ... } // 包装 Platform.Preferences
```

UI 不直接打开 `ImageDecoder` 或读写文件；Imaging 不引用 UI。平台服务用接口包装以便 Headless 测试替换。

---

## 9. 可靠性与安全

- **不可信输入**：所有图片文件视为不可信。解码前检查头部尺寸与像素预算；限制单文件大小（可配置，默认如 2 GB 仅内存映射，不整文件读入）与目录项数；捕获所有解码异常。
- **资源耗尽**：内存缓存、磁盘缩略图缓存、动画缓冲、解码并发全部有上限；大批量扫描/解码可取消；窗口失活/最小化时降低后台预取。
- **路径与隐私**：最近/收藏只存路径与时间；不改原文件；复制/删除等操作明确反馈；EXIF GPS 默认不显示坐标（可展开/复制）；缩略图缓存不包含原图完整元数据。
- **并发正确性**：文档代际编号（generation）防旧结果覆盖新选择；`ImageDecoder` 会话/帧读取器单线程所有权；UI 状态只在 UI 线程写；位图交接遵循 AwAUI 版本/失效规则。
- **NativeAOT/裁剪**：Core/Imaging/App 不用反射；Provider 显式注册；仅 Debug 引用 DevTools；可选 Magick/WIC Provider 单独评估 AOT 兼容性；发布时至少保证内建 SimdCodecs 路径可 AOT 发布。
- **跨平台**：共享 UI/Imaging 只用 `System.IO`、`Platform` 抽象与纯托管 SimdCodecs；路径比较使用平台规则（Windows 不区分大小写、Unix 区分）；文件选择/回收站/Reveal 由宿主服务实现。

---

## 10. 测试策略

| 层 | 内容 | 工具/方式 |
|---|---|---|
| Core 单元测试 | Fit/100% 转换、锚定缩放、平移夹紧、档位/级别选择、排序分组、导航边界、选择模型、缓存键 | xUnit，不依赖 UI/文件 |
| Imaging 单元/集成 | 每种内建格式的最小样本 + 特性样本（APNG/动画 WebP/GIF 时长、多页 TIFF、ICO 多尺寸、ICC 标签、16 位/浮点/HDR 增益图、透明、损坏文件、极大头部）；方向；缩略图缓存命中/失效；取消与并发；预算拒绝 | 本地小型测试素材（含生成素材）；可选 HEIF 样本单独标记 |
| Headless UI | 挂载 App；脚本化文件夹选择；图库选择/多选/打开；查看器上一张/下一张、胶片带点击与键盘、信息面板、错误态、删除确认；快捷键在文本输入时不误触 | `AwAUI.Headless` + 脚本文档/存储服务 |
| 性能回归 | 手势期间 0 次组件重建、画布只 `InvalidatePaint`、纯合成帧命中（按 AwAUI 测试模式）；缩略图可见窗口数量上限；20 次快速切换后任务/缓冲清理；2× DPI | Headless 帧推进 + 计时/计数；DevTools 人工复核 |
| 截图快照 | 1440×900 深色图库/查看器（固定素材、禁用动效） | Headless 位图 |
| 真实桌面验证 | GPU 与 `--software` 一致；2× DPI；窗口缩放；文件锁/只读文件/损坏文件；长路径/中文路径；大目录实测 | Windows 优先，macOS/Linux 跟进 |

---

## 11. 里程碑与实施顺序

### M0 技术验证（半天–1 天）

- AwAUI 0.3.16 + AwA.Arc 0.3.6 + SimdCodecs 2.1.0 实际还原、启动一个纯 C# Arc 深色窗口。
- 验证 SimdCodecs 解码结果写入 `AwAUI.Graphics.Bitmap`（BGRA 预乘、颜色通道、alpha）并正确显示；确认直接解码到非托管缓冲的可行性与安全释放方式。
- 验证 `DrawingSurface` 指针拖拽/滚轮缩放只重绘不重建；2× DPI 下 5000 万像素样本的帧耗时。
- 测 `ImageDecoder.Open(path)` 扫描 1 万文件的耗时与内存；验证 HEIF 注册；确认目标 SimdCodecs 版本是否已带 AVIF，决定升级/插件策略。

### M1 可运行骨架

- 解决方案/项目骨架、`Directory.Build.props`、Provider 抽象 + SimdCodecs 适配。
- Application/根组件/Arc 主题、AppShell、图库与查看视图切换、命令注册、空状态。
- 最小图库：目录选择、扫描、排序、缩略图网格 + 缩略图服务（单尺寸桶）、点击进入查看视图。

### M2 核心看图体验

- 舞台：整图路径、Fit/100%、锚定缩放、平移/回弹、双击、键盘、导航、加载/错误态。
- 底部预览带：虚拟化、当前项居中、点击切换、键盘、缩略图角标。
- 内建格式全量适配与测试；动画播放、多页/多尺寸；EXIF/ICC 信息面板；最近/收藏；删除确认。
- 此时达到“可作为日常默认看图软件”的 MVP。

### M3 大图与质量完善

- 瓦片金字塔路径 + 窗口区域解码、级别选择、预取/取消、内存/磁盘缓存上限。
- HDR/浮点色调映射与色彩转换完善、信息提示；背景色/棋盘格/像素查看模式；减少动态。
- 性能回归测试与优化；2× DPI、长路径、异常文件加固。

### M4 扩展与打磨

- HEIC 可选组件正式化（构建开关 + 许可说明）；AVIF 跟随 SimdCodecs 升级或可选 Provider。
- 可选 WIC / Magick Provider；全屏与幻灯片；拖放打开；跨文件夹连续浏览；其他平台宿主验证。
- 只有在核心稳定后再考虑导出/转换、只读旋转、SVG 矢量视图等 P2 功能。

---

## 12. 主要风险与待确认事项

### 风险

1. **SimdCodecs 迭代快**：AVIF 尚未进入已发布门面、HEIF 单独发包、API 可能随 2.x 变化 → 固定版本、薄适配层、M0 先验证。
2. **AwAUI 0.3.16 与 Arc 0.3.6 的版本差**：Arc 0.3.6 基于 AwAUI 0.3.8 构建 → M0 首日做真实组合验证，若冲突则固定到共同兼容版本。
3. **大图区域解码成本**：非原生区域格式仍是全解后裁剪，JPEG 区域解码也不省主要计算 → 用全幅预算、瓦片网格合并、去抖和清晰级别策略兜底。
4. **色彩管理范围**：SimdCodecs 不提供 ICC 完整变换；v1 必须诚实标注“未应用配置文件”，不要把未转换颜色当准确颜色展示。
5. **HDR 输出**：AwAUI 当前显示管线以 8 位 *sRGB 位图为主；v1 定位为 HDR→SDR 色调映射显示，不承诺 HDR 显示器直通。
6. **产品范围膨胀**：Picasa 的编辑、人脸、相册、上传等功能容易把项目拉成 DAM；v1 严格守住“查看 + 预览带”。

### 需要拍板的决策（附推荐）

1. **HEIC 是否默认随桌面版分发？** 推荐：默认启用但做成显式可选组件/构建开关，并在 README 与关于页写明 HEVC 专利责任；如果发布主体不接受，则默认关闭。
2. **首个交付平台？** 推荐：共享代码跨平台，先以 Windows 桌面验收；macOS/Linux 走同一 Desktop 入口，后续验证。
3. **图库范围？** 推荐：v1 只做“文件夹 + 最近 + 收藏”，不配置数据库和递归媒体库；如果希望真正 Picasa 式全盘图库，需要另立索引/缩略图持久化里程碑。
4. **是否允许可选原生存码扩展？** 推荐：核心只依赖纯托管 SimdCodecs；把 WIC/Magick 放在独立可选 Provider 中，不污染核心包和 NativeAOT 路径。

---

## 13. v0.7 图片操作与播放增强实现记录

- **右键菜单（`ContextMenuOverlay`）**：`AppStore.ContextMenu` 保存 `ContextMenuRequest(Kind, Item, X, Y, Token)`；图库缩略图（`GridCell`）、卡片/空状态背景（`LibraryGrid`/`EmptyLibraryState`）、查看器舞台与导航覆盖层（`ViewerStage` 根 `.stage`）、胶片带（`Filmstrip` 命中项或背景）均在右键 `pointerdown` 打开。浮层由固定定位菜单 + 全屏透明 backdrop 组成，按 `HostWindow.ClientSize` 钳制位置；菜单项为 `Role.MenuItem` 支持点击与 `Enter`/`Space`，关闭时把焦点还给 `.picasa-app` 根节点保证后续快捷键可用；`Esc`/空白点击关闭。动作复用 `AppStore`：查看、幻灯片播放/退出、复制图片、复制文件/路径、收藏、移到回收站/从列表移除、打开文件夹/选择图片、上一张/下一张。
- **剪贴板**：`AppStore.CopyImageAsync` 在查看器当前图已就绪时同步复制舞台位图快照（保证浏览器用户手势有效并避免延迟释放竞态），否则后台 `DecodeFrameToBitmapAsync` 解码首帧后 `Post` 回 UI 线程调用 `Platform.Clipboard.SetImageAsync`；所有 `Clipboard` 调用都保证在 UI 线程执行，完成/清理/Toast 也经 `Post` 回到 UI。不支持 `ClipboardFormats.Image` 时回退 `SetTextAsync(FilePath)`。`CopyFileAsync` 优先 `SetFilesAsync`（`TryGetFileFromPathAsync` 失败或平台不支持 Files 时回退路径文本）。
- **删除 / 回收站（`RecycleBin`）**：仅对桌面真实路径执行文件系统移动：Windows `SHFileOperationW`（`FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI`，手动分配双 NUL UTF-16 缓冲区避免 NativeAOT 字符串编组依赖）；macOS `~/.Trash` 唯一命名移动；Linux XDG Trash 规范（`$XDG_DATA_HOME/Trash/files` + `info/<name>.trashinfo`，跨卷复制后删除并清理失败残留）。无路径/移动平台（Android/iOS/浏览器）只从 `Entries` 移除并清理会话收藏/最近记录，不删除源文件；查看器删除当前项自动重载下一张/前一张，删空则返回图库。
- **幻灯片（`SlideshowOverlay` + `TickSlideshow`）**：`AppStore.IsSlideshowActive/IsSlideshowPaused/SlideshowIntervalSeconds`；`PicasaShell` 的 8ms 时钟泵在 UI 线程调用 `TickSlideshow(clock.Now)`，图片 `Loading` 时暂停计时、就绪后按间隔循环推进；支持 2/3/5/10 秒循环切换、暂停/继续、上一张/下一张（手动切换重置计时）。播放时 `ViewerTopBar`/`ViewerStatusBar`/`InfoPanel`/`Filmstrip` 隐藏（`ViewerStage` 保持挂载避免重新解码），底部悬浮控制条提供全部操作；`Esc` 退出、`Space` 暂停。
- **拖放打开**：`.picasa-app` 根节点注册 `OnDragEnter/Over/Leave/Drop`，`CanAcceptDrop` 兼容桌面文件列表、`file://` URI、路径文本与浏览器格式-only 事件；`DragDropOverlay` 显示投放提示。`HandleDropCore` 同步解析本地路径（文件夹→`LoadFolderAsync`，文件→`LoadItemsAsync(..., enterFirst 单张)`），无路径 `StorageFile` 走 `CreatePickedItemAsync`；浏览器目录拖放由 `picasa-browser.js` window capture 监听 `webkitGetAsEntry` 递归遍历，`BrowserFileBridge.TakeDroppedAsync` 取回文件记录（`\u0001` 表示空目录，文件夹加载后自动打开第一张图片；普通图片文件仍由 AwAUI 拖放管线处理，单张进入查看器）。
- **双指捏合与惯性平移（`ViewerStage` + `StageController`）**：`DrawingSurface` 挂载 `PinchGestureRecognizer` 并处理 `OnPinch`/`OnSmartMagnify`；触摸双指或平台触控板捏合（macOS/iOS/Wayland/Browser ctrl+wheel）统一进入 `StageController.Pinch`，按累计 `PinchEvent.Scale` 计算相对上一帧的倍率（AwAUI 的 `DeltaScale` 是累计缩放的加性差，多步捏合必须用累计值比例才能精确）以焦点为锚缩放，并用双指焦点位移做双指平移；多指针时取消单指拖拽会话。单指/鼠标拖拽记录 120ms 样本窗口并平滑估算速度，松手超过 140 px/s 启动帧循环惯性（时间常数 280ms、24 px/s 停止阈值、边界处对应轴速度归零、最大 6000 px/s）；新的指针/滚轮/适应/缩放/切图都会取消惯性。`SmartMagnify` 在焦点切换适应/100%。
- **测试**：新增 `FeatureTests` 19 项（图库右键菜单 + 复制图片 + `Esc`；查看器右键复制图片/文件；非磁盘项删除推进；幻灯片推进/暂停/退出；拖放覆盖层 + 文件/文件夹加载；平台捏合 + 拖拽惯性；双指触摸识别器多步累计捏合；图库 `F5` 启动幻灯片；触摸左右滑动切换上一张/下一张；单击缩略图直接浏览与文件夹自动打开首图；胶片带触摸惯性滑动；切图动画滑入淡出与旧图释放；打开图片不闪现缩略图占位；桌面鼠标后退键返回图库；查看器左右两侧竖向区域点击切换；设置页 Windows 文件关联开关；设置页添加外部程序并从右键菜单打开；外部程序配置持久化与参数模板引号处理；Unix 回收站）。总计 43 项全部通过（Windows 回收站额外手动探针验证 `SHFileOperationW` 成功）。

---

## 14. 发布范围调整（v0.8）：移除 macOS 与 iOS 发布

- **GitHub Release**（`.github/workflows/release.yml`）：删除 `desktop-nativeaot-macos` 与 `ios` job；`release.needs` 收窄为 `[desktop-nativeaot, desktop-nativeaot-linux, android-nativeaot, browser-wasm]`；发布说明移除 macOS/iOS 下载项与提示，`files` 移除 `dist/*.ipa`。
- **CI**（`.github/workflows/ci.yml`）：删除 `desktop-macos` 与 `ios` job；保留 Windows/Linux 桌面 NativeAOT、Android、Browser WASM 构建与冒烟，以及 Windows/Ubuntu/macOS 的共享测试矩阵（macOS 仅测试、不产出发布物）。
- **打包脚本**：删除 `tools/ci/package-macos.sh`、`tools/ci/package-ios.sh`；保留 `tools/ci/package-linux.sh`。
- **源码保留**：`src/Picasa.AwA.iOS` 工程与共享代码中的 macOS 兼容分支（`RecycleBin`、`TitleBarInset`、`WindowControls` 等）保留在仓库中，仅不再作为受支持的发布目标；后续如需彻底移除平台代码可再单独清理。

---

## 15. v0.9 Android 稳定性、返回键与触摸手势

- **返回键 / 右侧滑动**：`PicasaShell` 订阅 `IBackButtonService.BackRequested`，按优先级关闭右键菜单/退出幻灯片/关闭信息面板/从查看器返回图库/关闭侧栏；在主图库界面调用 `AndroidHostBridge.MinimizeRequested`（Android `MainActivity` 注册为 `MoveTaskToBack(true)`）最小化任务。`MainActivity` 使用 `LaunchMode.SingleTask`，重复从桌面打开会恢复现有任务而不是创建新的 Activity。这样右侧系统返回手势不会反复销毁/重建 Activity，且查看器返回会先回到上一级界面。
- **Activity 资源释放**：`ThumbnailService.Dispose()` 释放内存 LRU 中全部非托管缩略图位图；`StageController.DetachImmediate()` 同步释放当前自有位图、金字塔层级和待退役位图队列，避免 Android Activity 销毁时帧时钟停止导致 `Marshal.AllocHGlobal` 像素内存累积；`AppStore.Shutdown()` 在根组件卸载时调用以上清理并清空会话缓存。`PicasaShell` 卸载时清理 `ActiveStore` 引用。
- **触摸手势**：`ViewerStage` 在保留双指捏合/双指平移/单指拖拽惯性/双击切换的基础上，新增触摸横向滑动切换图片（仅在图片未超出视口、单指、滑动距离 ≥64px 且横向主导时触发；多指捏合或缩放后平移不会误触发）。胶片带（Filmstrip）新增 120ms 速度采样与松手惯性 fling（时间常数 280ms、20 px/s 停止、边界速度归零，使用 UI 帧时钟驱动），改善 Android 手指滑动缩略图列表的流畅度。Android 返回键、资源释放与手势均补充了无头测试覆盖。
- **快速浏览流程（v0.10）**：打开文件夹/浏览器选择文件夹/SAF “使用此文件夹”/快捷位置/拖入文件夹后自动进入查看器打开第一张图片；图库缩略图改为单击/轻点直接打开，移除底部“已选择 + 查看”选择条；浏览器冒烟脚本相应验证自动进入首图并返回图库网格。

---

## 16. v0.11 交互动画

- **图片切换动画（`StageController` + `AppStore.SelectIndexAsync`）**：`BeginSwitch(direction)` 在切换前把当前位图与金字塔层级转移为 outgoing 层（不提前释放），新图解码期间 `OnPaint` 继续静态显示旧图，避免闪黑或缩略图占位闪烁；`SetImage` 到达后启动 260ms 帧时钟动画（三次缓出）。`LoadActive` 不再向舞台传入缩略图占位图（此前的缩略图占位会在切图时按上一张图的旧变换绘制，出现“左上角小图一闪再放大到适应屏幕”）；`OnPaint` 对 `_needsFit` 在视口未变化时也会立即应用适应变换，并在首次视口测量前不提前上报旧的缩放百分比。方向 `+1`（下一张）旧图向左滑出并淡出、新图从右侧滑入并淡入；`-1`（上一张）反向；`0`（进入查看器/打开首图）无位移淡入并从 98.5% 轻微缩放落位。滑出/滑入位移为视口宽度的 30%，旧图淡出系数 1.3、新图淡入系数 2.1；动画结束后立即退役 outgoing 位图与层级。加载中再次切换会保留旧的 outgoing 画面，连续快速切图不闪黑；滚轮/捏合/拖拽/适应/实际像素等直接操作会立即结束过渡并接管新图。`Direction`、`TransitionProgress`、`HasOutgoingFrame` 供无头测试断言。
- **胶片带居中动效（`Filmstrip`）**：当前图片变化触发的居中改为 190ms 三次缓出帧动画（`CancelCenter` 在拖拽、滚轮、惯性 fling、尺寸变化、列表重置与卸载时取消），用户手势优先且不会和惯性叠加。
- **界面 CSS 动画（`AppStyles`）**：`@keyframes` 定义 `app-fade-in` / `app-pop-in` / `app-menu-in` / `app-slide-up` / `app-info-in` / `app-sidebar-in`，应用于图库/查看器主体切换淡入、右键菜单与遮罩弹出、信息面板滑入、移动侧栏抽屉与遮罩、Toast、拖放提示、幻灯片控制条、舞台加载条与错误卡片；网格缩略图加载完成淡入。所有动画时长 120–220ms、缓出，运行在 AwAUI CSS 动画帧时钟上，不改变布局阻塞点击。

---

## 17. v0.12 桌面鼠标操作增强

- **鼠标后退键**：`PicasaShell` 根容器监听 `OnPointerDown`，识别 `PointerButtons.X1`（Windows WM_XBUTTON 映射，AwAUI.Win32 已解析 XBUTTON/X1/X2）并阻止默认/冒泡。按层级处理：右键菜单打开时关闭菜单；幻灯片播放时退出幻灯片；查看器中调用 `AppStore.GoLibrary()` 返回图库；图库中若有移动侧栏抽屉则关闭。不影响 X2 前进键与其他鼠标操作。
- **查看器侧边整条竖向点击区**：保留中央 `.stage-nav` 箭头按钮，同时在 `ViewerStage` 的 `DrawingSurface` 鼠标/笔输入中追踪按下位置与位移：仅当左键单击位移 ≤5px 且落点在舞台左右两侧区域（宽度 `clamp(视口宽 × 0.18, 72px, 240px)`、高度覆盖整个舞台）时调用 `Previous()`/`Next()`；半透明箭头覆盖层之外的整条左右区域都可点击。从侧边区域按下拖拽会照常平移，按住后移动不会误触发切换；侧边双击只切换图片、不同时切换适应/100%。触摸设备仍使用原有左右滑动与箭头按钮逻辑。

---

## 18. v0.13 Windows 设置页：文件关联与“用其他软件打开”

- **设置页入口与覆盖层**：`AppStore.SettingsOpen` / `OpenSettings` / `CloseSettings`；`SettingsOverlay` 作为根节点最后一个全窗口固定覆盖层（`z-index:95`），因此从查看器打开设置不会卸载 `ViewerBody` / 舞台位图或丢失当前图片与幻灯片状态。图库顶栏（桌面组）与查看器顶栏均增加齿轮 `ArcIcons.Settings` 按钮；`Esc`、返回按钮、平台返回键（Android）和鼠标后退键 X1 均先关闭设置页；关闭时 `PicasaShell` 重新聚焦根节点恢复快捷键。设置页采用左右结构并全部由 **AwA.Arc 组件**组合设计（纯 C# `Build()`，不改用 `.awaui`/标记）：左侧 `.settings-nav`（品牌标记；导航使用 Arc `Button` 的 `Secondary/Ghost` 变体、`ArcIcons` 图标、Arc `Badge` 数量徽标；底部 Arc Ghost 返回 `Button` 与提示），右侧 `.settings-main`（`settings-main-head` 作为可拖动标题区并保留 `WindowControls`，下方 Arc `ScrollArea` 显示当前分区内容）；通过本地 `State<string> _section` 在分区间切换。卡片、按钮、输入与提示均使用 Arc `Card/CardHeader/CardTitle/CardDescription/CardContent/CardFooter`、`ActionButton`、`Button`、`Badge`、`Switch`、`Input`、`Field`、`Alert`、`EmptyState`。
- **Windows 文件关联**：`WindowsFileAssociations` 直接以 Win32 P/Invoke（`advapi32.dll` 的 `RegCreateKeyExW` / `RegOpenKeyExW` / `RegSetValueExW` / `RegQueryValueExW` / `RegDeleteValueW` / `RegCloseKey` 与 `shell32.dll` 的 `SHChangeNotify`）写入当前用户 `HKCU`（无需管理员权限），不引入额外 NuGet 依赖：
  - `Software\Classes\PicasaAwA.Image`：默认描述、“Picasa.AwA 图片”、`DefaultIcon = "<exe>",0`、`shell\open\command = "<exe>" "%1"`；
  - 每个支持扩展名（来自 `FormatCatalog.AllExtensions`，共 35 个）：写入 `HKCU\Software\Classes\.ext` 默认值 `PicasaAwA.Image`、`.ext\OpenWithProgids\PicasaAwA.Image` 与 `Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.ext\OpenWithProgids`；
  - 注册应用能力：`Software\RegisteredApplications\Picasa.AwA = Software\Picasa.AwA\Capabilities`，`Capabilities\{ApplicationName,ApplicationDescription,ApplicationIcon}` 与 `Capabilities\FileAssociations\.ext = PicasaAwA.Image`；
  - 取消关联时仅在 `.ext` 默认值为本应用 ProgID 时删除默认值，并移除 `OpenWithProgids` 与 `FileAssociations` 条目；每次变更调用 `SHChangeNotify(SHCNE_ASSOCCHANGED)` 刷新资源管理器；
  - `FormatCatalog.Formats`（`FormatInfo(Id, Name, Extensions)`）为设置页提供按格式分组的元数据；右侧关联区为一个 Arc `Card`：`CardHeader/CardTitle/CardDescription` 说明，`CardContent` 内顶部为状态汇总条（Arc `Badge` 显示已关联扩展名计数 + Arc `ActionButton`（`Primary/Secondary/Ghost`）提供全部关联/取消全部/系统默认应用），下方为双列格式卡片网格（Arc `Card { Interactive = true }`，按 JPEG / PNG / WebP / GIF / TIFF / BMP / ICO / CUR / QOI / Netpbm / JPEG 2000 / JBIG2 / HEIC / AVIF 分组，显示格式名、扩展名列表、Arc `Badge` 状态（Accent/Warning/Outline）与 Arc `Switch`（由卡片统一点击切换，开关本身 `pointer-events:none` 防止双触发），点击卡片调用 `AppStore.ToggleFormatAssociation(formatName, extensions)` 整组切换；`.assoc-card.active` 高亮）。底部 Windows `UserChoice` 提示使用 Arc `Alert { Tone = AlertTone.Warning }`。非 Windows 平台使用 Arc `EmptyState` 显示降级提示；`FileAssociationBridge` 支持测试替换 `SupportedOverride/QueryOverride/SetOverride/OpenDefaultAppsOverride`，测试不触碰真实注册表。
- **外部程序配置与持久化**：`ExternalApp(Name, ExecutablePath, Arguments)` 列表保存在 `AppStore.ExternalApps`；`AddExternalApp` 校验路径、支持省略名称自动取文件名并 Toast 反馈；`RemoveExternalApp` 删除；均写入 `lists.txt` 的 `EXTAPP\t<base64 name>\t<base64 exe>\t<base64 args>` 行（`SaveLists` 同时保留 THEME/FAV/REC）。设置页表单使用 Arc `Field` + Arc `Input`（Outline，受控 `OnInput` + 本地 `State`，含字段辅助说明），Arc `Button` 提供“浏览…”调用 `Platform.Files.PickFilesAsync` 选择可执行文件（Windows 过滤 `*.exe/*.bat/*.cmd`），Arc `ActionButton` “添加外部程序”成功后清空表单；已配置列表用 Arc `Card` 行显示名称、路径+参数和 Arc Ghost 删除 `Button`；空列表用 Arc `EmptyState`，底部说明用 Arc `Alert { Tone = AlertTone.Neutral }`。
- **右键菜单“用 … 打开”**：`ContextMenuOverlay` 对含本地 `FilePath` 的图片项（图库缩略图、胶片带、查看器舞台/背景使用当前项）追加外部程序分组：每个已配置程序生成 `用 <Name> 打开` 菜单项（`data-action="open-with-i"`），点击调用 `AppStore.OpenWithExternalApp`；未配置任何程序时显示 `用其他软件打开…` 菜单项，点击直达设置页。无本地路径的项（浏览器/SAF 无路径项）不显示该分组。
- **安全启动外部程序**：`ExternalAppBridge.Launch`（测试可替换 `LaunchOverride`）仅在桌面平台调用 `Process.Start`（`UseShellExecute=true`），检查图片文件存在与程序路径；`BuildArguments` 将模板中的 `{file}`（大小写不敏感）替换为带引号图片路径，若占位符本身被双引号包裹则去掉外层引号避免双重引用；模板不含 `{file}` 时在末尾追加带引号路径；未配置参数时仅传入带引号图片路径；`%VAR%` 环境变量在启动前展开。`LaunchOverride` 及 `TempSettingsAppPaths` 使无头测试无需真实启动进程或读写真实配置目录。
- **测试**：新增 3 项（设置页文件关联单格式/全部/取消/打开默认应用设置桥接与 Esc 关闭；设置页表单添加外部程序、列表显示多个程序、右键菜单逐项点击并断言传入图片路径；外部程序配置在独立临时 `AppPaths` 下持久化/重载/删除及参数模板引号测试），总计 43 项通过。

---

## 19. v0.14 独立设置窗口、简洁列表式 UI 与细滚动条

- **独立窗口**：新增 `SettingsWindowService`，桌面生命周期（`DesktopApplicationLifetime` / `DesktopWindowManager`）下通过 `WindowManager.OpenOrActivate("picasa-awa-settings", factory, mainWindow)` 打开归属主窗口的非模态单实例 `Window`（`Decorations=ExtendClientArea`、`CornerPreference=Round`、`ShowInTaskbar=false`、默认 1060×748、最小 760×560、同步主题与 `AppIcon`）；再次点击齿轮会激活并前置已打开窗口，关闭设置窗口时通过 `Window.Closed`/`SettingsWindowRoot.OnUnmount` 调用 `AppStore.NotifySettingsClosed()`。`SettingsWindowRoot` 覆盖 `GlobalStyleSheet = AppStyles.Css`、调用 `ArcTheme.Attach` 并在 `Provide(_store, ...)` 下挂载 `SettingsTitleBar`（自定义可拖动标题栏 + `WindowControls`）与 `SettingsView`。`AppStore.OpenSettings` 优先走独立窗口，`SettingsInSeparateWindow` 标记避免主窗口渲染嵌入层；不支持多窗口的宿主（单视图无头/浏览器）才降级到 `SettingsOverlay` + `SettingsView { Embedded = true }`（测试沿用此路径）。新增 `--smoke-settings` 桌面参数用于验证独立窗口创建（`SettingsWindowService` 在本机 smoke 中已确认 `opened=true shown=true host=true`）。
- **UI 从头重做（Arc 组件）**：删除旧的双列圆角卡片网格与长说明文案，按审核设计稿重做：
  - 左侧 `.settings-nav`：小标题“偏好设置” + 两个 Arc `Button` 导航项（`Secondary/Ghost` 变体、图标、Arc `Badge` 计数）；不再显示含义重复的说明与页脚版本信息。
  - 右侧 `.settings-main`：单行标题（文件关联 / 用其他软件打开）+ 右上角 Arc `ActionButton`（默认应用设置 / 添加程序）；内容区 Arc `ScrollArea`。
  - 文件关联：Arc `ProgressRing`（`Value=已关联扩展名数`, `Maximum=35`, 百分比格式化）汇总卡 + “取消全部/全部关联” Arc `ActionButton`；Arc `SegmentedControl`（全部/已关联/未关联）调用本地 `_filter`；单一 Arc `Card` 列表内每行格式色块、格式名、扩展名与 Arc `Switch`（受控 `Checked`，`OnCheckedChange` 调用新的 `AppStore.SetFormatAssociation(formatName, extensions, associate)`；不再显示行内“已关联/未关联”文字）；移除 Windows 警告横幅与页脚统计，仅保留标题右侧“默认应用设置”入口与 Arc `EmptyState` 降级提示。
  - 外部程序：单列 Arc `Card` 列表（彩色图标块、名称、路径、参数 chip、编辑/删除图标 `Button`）；空列表用 Arc `EmptyState`；添加/编辑使用窗口内 `Card` 弹窗（Arc `Field` + `Input` + “浏览…” `Button` + `ActionButton` 保存，`AppStore.UpdateExternalApp` 更新现有配置），取消/保存后关闭弹窗。
- **细滚动条**：`AppStyles` 新增 `--app-scroll-thumb`（暗色 `rgba(255,255,255,.18)`，亮色 `rgba(15,23,42,.22)`），对 `.grid-scroll`、`.info-scroll`、`.sidebar`、`.context-menu`、`.settings-nav`、`.settings-scroll-area` 统一设置 `scrollbar-width: thin; scrollbar-color: var(--app-scroll-thumb) transparent;`，将 Windows 经典滚动条从默认 12px 灰色轨道缩为 8px 透明轨道 + 6px 圆角细滑块；设计稿同步显示 3px 细滚动指示。
- **验证**：43 个 xUnit 测试通过；Desktop Debug 与 Windows NativeAOT 独立设置窗口 `--software --smoke-test --smoke-settings` 退出码 0（`opened=true shown=true host=true`）；Browser WASM 发布 + `browser-smoke.mjs` 通过；Android Debug 构建通过。

---

## 20. v0.15 PowerShell 按平台打包脚本

- **统一入口 `tools/package.ps1`**（PowerShell 7，`#requires -Version 7.0`）：支持 `-Platform windows|linux|android|browser|all`（可逗号组合）、`-Arch auto|x64|arm64|all`、`-Rid`（显式 RID 覆盖，支持 `win-x64/win-arm64/linux-x64/linux-arm64/android-arm64/android-x64/browser-wasm`）、`-Version`（默认 `0.0.0-local`，去前导 `v` 并校验文件名非法字符）、`-Configuration`、`-OutputDir`（默认 `artifacts/package`）、`-PublishRoot`（默认 `artifacts/publish`）、`-SkipPublish` / `-SkipSmokeTest` / `-SkipTests`。
- **平台与架构解析**：`auto` 时 Windows/Linux 取主机架构（只构建一个 RID），Android 默认 `android-arm64`；`all` 展开当前主机可发布平台（Windows 主机 → windows,android,browser；Linux 主机 → linux,android,browser；其他 → browser）；`-Rid` 优先并按 RID 反推平台，过滤未请求平台后若无目标报错。发布主机在发布前校验：Windows Desktop NativeAOT 需 Windows 主机、Linux Desktop NativeAOT 需 Linux 主机、Android 需 Windows/Linux；`-SkipPublish` 可跨主机仅打包预构建目录。
- **流程**：默认先运行全部 xUnit 测试（`-SkipTests` 跳过），逐个目标 `dotnet publish` 到 `artifacts/publish/<rid>-nativeaot`（Android 为 `artifacts/publish/<rid>`，Browser 为 `artifacts/publish/browser-wasm`）；Windows/本机同架构 Linux 目标执行冒烟（Windows 使用 `--software --smoke-test --smoke-settings`，Linux 使用 `xvfb-run`/`timeout`），最后由独立打包脚本生成归档并打印路径、大小与 SHA-256 摘要。
- **Android 参数**：`-AndroidSdkDirectory` / `-JavaSdkDirectory`（默认回退 `ANDROID_HOME`、`ANDROID_SDK_ROOT`、`JAVA_HOME`）；`-AndroidKeystore` 支持文件路径或 Base64，未指定时回退 `ANDROID_KEYSTORE` / `ANDROID_KEYSTORE_BASE64`，配套 `-AndroidKeystorePassword/-AndroidKeyAlias/-AndroidKeyPassword`（或同名环境变量）；提供 keystore 时写入临时文件并在发布后删除，传 `-p:AndroidKeyStore=true` 及签名属性；未提供则使用默认调试签名。Android 打包不执行冒烟。
- **独立打包脚本**（全部 PowerShell，路径参数为 `-Version -Rid -PublishDir -OutDir`，Browser 无 `-Rid`）：
  - `tools/ci/package-windows.ps1`：校验 `Picasa.AwA.exe`，暂存 `Picasa.AwA.exe + README.md + LICENSE`，使用 `System.IO.Compression.ZipFile` 生成扁平 zip（`Compress-Archive` 之外保留隐藏文件、跨平台一致），完成后清理暂存目录。
  - `tools/ci/package-linux.ps1`：校验 `Picasa.AwA`，纯 .NET `System.Formats.Tar.PaxTarEntry` + `GZipStream` 写 tar.gz（顶层目录 `Picasa.AwA-<version>-<rid>-nativeaot/`；可执行文件权限 0755、其他 0644；含 `picasa-awa.desktop` 与 `assets/app-icon-512.png` → `picasa-awa.png`），不依赖 bash/zip。
  - `tools/ci/package-android.ps1`：取 `PublishDir` 中最新 `*-Signed.apk` 复制为 `Picasa.AwA-<version>-<rid>-nativeaot.apk`，存在 `mapping.txt` 时复制为 `mapping-<rid>.txt`。
  - `tools/ci/package-browser.ps1`：校验 `wwwroot` 的 `index.html` / `picasa-browser.js` / `.nojekyll` / `_framework` / `_content`，用 `ZipFile` 将 `wwwroot` 内容平铺到 `Picasa.AwA-<version>-web-wasm.zip` 根目录（含隐藏文件 `.nojekyll`）。
  - 原 `tools/ci/package-linux.sh` 保留供 shell 直接使用。
- **CI/Release 复用**：`.github/workflows/ci.yml` 的 Windows/Linux 桌面作业新增/替换为 `package-windows.ps1` / `package-linux.ps1`，Android 与 Browser 作业调用 `package-android.ps1` / `package-browser.ps1` 验证脚本；`.github/workflows/release.yml` 四个平台打包步骤全部改为调用对应 PowerShell 打包脚本，产物路径保持与原 Release 命名一致。
- **本机验证**：`tools/package.ps1 -Platform windows -Version 0.14.0-e2e -SkipTests` 完整执行 publish + `--smoke-settings` 冒烟 + zip 打包（8.89 MB，zip 内含 `Picasa.AwA.exe`/`README.md`/`LICENSE`）；`-Platform android -Arch arm64` 完整执行 publish + APK 打包（9.43 MB + mapping）；`-Platform browser` 完整执行 publish + zip（50.42 MB，563 个条目，`index.html`/`picasa-browser.js`/`.nojekyll` 位于 zip 根）；Linux 打包器使用临时预构建输入生成 tar.gz 并以 `tar -tzvf` 验证 0755 可执行位与完整 `.desktop`/图标/README/LICENSE；`-SkipPublish` 对 windows/android/browser 均验证可复用现有 `artifacts/publish` 输出。

---

## 21. v0.16 桌面拖放修复、打开文件载入所在文件夹、子文件夹开关与浏览器拖放

- **桌面拖放修复**：根因是 `Picasa.AwA.Desktop/Program.Main` 缺少 `[STAThread]`。Win32 主线程未进入 COM STA 时，AwAUI `Win32Platform.EnsureOleInitialized()` 内的 `OleInitialize` 失败，`Win32Window.TryRegisterDropTarget` 跳过 `RegisterDragDrop`，导致资源管理器拖入文件/文件夹没有任何事件。补上 `[STAThread]` 后 OLE DropTarget 能正常注册，`PicasaShell` 根节点的事件与 `DragDropOverlay` 继续复用 AwAUI 的 `DataTransfer` 通道。独立探测：带 `[STAThread]` 时 `apartment=STA`、`OleInitialize=0x00000000`；不带时 `apartment=MTA`、`OleInitialize=0x80010106`（`RPC_E_CHANGED_MODE`）。
- **打开单张文件自动载入所在文件夹**：`AppStore.OpenSingleFileAsync` 先用 `EnumerateFolder(所在目录, IncludeSubfolders)` 扫描；若目标文件未被普通扫描收录（隐藏属性或大小写等）仍补入列表。随后 `LoadItemsAsync(..., openFilePath: fullPath)` 在完成检查与排序后按 `FilePath` 定位目标并 `EnterViewer(targetIndex)`，确保选中项就是打开的那一张。`LoadFolderAsync` 也新增 `focusFilePath` 参数用于重载时保持当前图片。桌面命令行/Windows 文件关联启动、文件选择器单选与拖入单张文件都走此路径；多选文件仍保持所选集合。
- **查看子文件夹**：`AppStore.IncludeSubfolders` 默认 `false`，`SetIncludeSubfolders` 持久化到 `lists.txt` 的 `SUBFOLDERS\t1/0`，读取兼容 `true/false`。`EnumerateFolder` 改为显式栈递归：跳过隐藏/系统/重解析点目录与隐藏/系统文件，总量上限 20000。`LoadFolderAsync` 在开始时读取当前设置；切换开关时若当前为真实文件夹，Library 状态自动刷新列表，Viewer 状态带 `focusFilePath` 重载并恢复同一张图片。Android SAF 目录通过 `CollectStorageFolderAsync` 递归 `GetFoldersAsync`（深度上限 32、20000 张）；浏览器文件夹/拖放在 `BrowserPickedFile.SubfolderDepth` 记录相对所选/拖入目录的子文件夹深度（`picasa-browser.js` 目录遍历与 `webkitRelativePath` 计算，C# `ParsePayload` 第 7 字段解析），`BuildBrowserItems` 在开关关闭时过滤 `SubfolderDepth > 0`。设置窗口新增“浏览”分区（`settings-nav-browsing`）和 `Switch`（`settings-subfolders-switch`），独立窗口与嵌入设置页共用 `SettingsView`。
- **浏览器拖放增强**：`picasa-browser.js` 原来仅对含目录的 drop 在 window capture 预处理；现在：
  - `dragenter` / `dragover` 捕获阶段识别文件拖拽（`types`/`items`/`files`），显式 `preventDefault()` 并设置 `dropEffect='copy'`，避免浏览器默认打开文件。
  - `drop` 捕获阶段同步快照 `DataTransferItem`（`webkitGetAsEntry` 取得目录/文件入口，回退 `getAsFile`/`dt.files`），目录继续经 `walkEntry` 递归收集，散落文件直接编码，统一写入 `pendingDrop` Promise；AwAUI 画布监听仍触发 C# `AppStore.HandleDrop`，通过 `BrowserFileBridge.TakeDroppedAsync` 取回记录并 `OpenBrowserDroppedPick` 打开。
  - `PicasaShell.PickDropEffect` 在浏览器对 `AppStore.CanAcceptDrop(data)` 的文件类数据把 `effectAllowed=none` 的合成拖放视为 Copy，保证测试与受限浏览器也能通过 C# 接受拖放。
  - `tools/browser-smoke.mjs` 在原有文件夹上传冒烟后新增真实 `DataTransfer` 文件拖放验证。
- **验证**：xUnit `FeatureTests` 新增 3 个用例（子文件夹扫描/自动刷新/持久化、启动文件载入同目录并选中目标且可翻页、设置页开关），全部 46 个测试通过；浏览器 Release 发布后 `tools/browser-smoke.mjs` 通过文件夹上传 + 真实 `DataTransfer` 文件拖放；旧式文件/目录合成拖放测试同时通过。

---

## 22. v0.17 底部预览带滚轮切换图片

- **`Filmstrip.OnWheel`**：垂直滚轮不再横向滚动胶片带，改为在预览带内切换活动图片：`WheelEvent.DeltaY > 0`（向下）调用 `_store.Next()`，`< 0`（向上）调用 `_store.Previous()`；活动项更新后仍由既有 `UseEffect(_activeIndex)` 触发平滑居中与缩略图加载。`e.PreventDefault()` 阻止页面/外层默认滚动。
- **增量化与触控板友好**：累积 `_wheelAccum`，达到 `WheelSwitchThreshold = 50` 逻辑像素触发一次切换并清零；方向反转或与上次事件间隔超过 450ms 清零；忽略 `MomentumPhase != None` 的惯性阶段，避免触控板松手后连续跳图。横向手势（`|DeltaX| > |DeltaY|`）保留原有 `ScrollTo` 平移预览带能力。重置条目列表、指针按下时同步清零累积量。
- **验证**：新增 `Filmstrip_mouse_wheel_switches_previous_and_next_image`（Headless 平台 `HeadlessWindow.WheelNotches` 向下/向上各一格），确认下一张与回退到原图。

---

## 23. v0.18 打开速度优化（P0–P2）

### P0 单文件目标先显示，同目录后台补齐

- `OpenSingleFileAsync` 不再 `await` 全目录 `EnumerateFolder` + `InspectAllAsync` 后才打开查看器：
  - 立即用 `MediaItem.FromPath(fullPath)` 建立单位置 `Entries`，设置 `LibrarySource.Folder` / `FolderPath` / 标题并 `EnterViewer(0)`，目标图片尽快开始 `LoadActive` 解码；
  - `CancelFolderFill` 使用独立 `_folderFillCts` + `_folderFillGen`，不与 `EnterViewer` 会调用的 `CancelScan` 冲突；`LoadFolderAsync`、`LoadItemsAsync`、新的单文件打开和 `Shutdown` 都会取消旧的后台补齐任务；
  - 后台 `Task.Run` 完成目录枚举（继承“查看子文件夹”设置快照），确保目标文件在列表中（即使扩展名/属性被扫描过滤也补入），调用现有 `InspectAllAsync`，通过 `Post` 回到 UI 线程执行 `ApplySingleFileFolderEntries`；
  - 合并时先记录当前活动项的 ID/路径，再用当前 `Sort` 排序并更新 `Entries`，在查看器状态下把 `ActiveIndex`/`SelectedId` 映射到新索引，保持当前图片不重新加载；如果后台完成时已返回图库（`ActiveIndex=-1`）则只更新列表不强制进入查看器；`_folderFillGen` 不匹配或取消时丢弃过期结果。
- 测试 `Opening_file_loads_siblings_and_opens_selected_image` 改为先等待目标标题显示，再等待同目录数量补齐为 2，覆盖渐进加载路径。

### P1a 单会话首帧解码与元数据懒加载

- `ImageCodecService` 新增 `DecodedFirstFrame` / `DecodeFirstFrameWithInfoAsync`：一次 `OpenLeaseAsync` 取得 decoder/frame 0，`BuildHeader`（`readMetadata:false`）与 `DecodeFrameToBitmapCore` 共用同一会话；`DecodeFrameToBitmapAsync` 抽出 `DecodeFrameToBitmapCore` 复用。动画由 header 的 `FrameKind` 自动跳过显示金字塔构建。
- `AppStore.LoadActive` 改用 `DecodeFirstFrameWithInfoAsync(item, PreviewPixels, readMetadata:false)`，移除关键路径上的 `InspectAsync(readMetadata:true)`；`ActiveHeader`/`ActiveExif` 先设置基础值，解码完成后若 `InfoOpen` 为 true 则调用 `StartActiveMetadataLoad`。
- 元数据懒加载：`_metaCts`/`_metadataItemId` 配合 `StopDocumentWork` 取消旧请求；`ToggleInfo` / `SetInfoOpen`（工具栏、快捷键 `I`、信息面板关闭按钮）在打开面板且当前 `DocumentPhase.Ready` 时按需后台 `InspectAsync(readMetadata:true)` 并更新 `ActiveHeader`（含 ICC 描述）与 `ActiveExif`。`EnterViewer` 的 `AutoOpenInfo` 会在首帧 Ready 时自动触发。
- 新增 `ImagingTests.Decode_first_frame_returns_header_and_bitmap_in_one_open` 验证静态图头/位图一次返回、动画不构建金字塔。

### P1b 视口自适应预览预算与首帧后构建金字塔

- `StageController.PreviewDecodeBudget()`：视口未测量时按 1600×1000 估算；按 `width × height × dpr² × 1.75` 计算，桌面 clamp 到 1.5 MP–`AppLimits.PreviewPixels`(8 MP)，移动/浏览器 clamp 到 1 MP–3 MP。`LoadActive` 在 UI 线程取预算后传入 `DecodeFirstFrameWithInfoAsync`。
- `CanUpgrade` 不再比较固定 `AppLimits.PreviewPixels`，改为 `WasDownscaled && decodedPixels < sourcePixels && sourcePixels <= AppLimits.DisplayPixels`，确保预算降低后所有可完整解码的降采样预览在放大到 100% 时仍触发 `UpgradeResolutionAsync`。
- 首帧关键路径不再同步构建 `BitmapPyramid`：`DecodeFirstFrameWithInfoAsync` 增加 `buildDisplayLevels` 可选参数（默认 true 保持直接调用兼容），`LoadActive` 传 false；提交显示 Post 前只复制一份 `CloneBitmapForDisplayLevels` 快照（避免切换图片时被 `Stage` 回收产生竞态），提交首帧后在同一后台任务中用 `ImageCodecService.BuildDisplayLevels` 构建层级，完成后通过 `StageController.AttachDisplayLevels(owner, levels)` 在当前 owned bitmap 仍匹配时安装，过期则直接释放。`Decode_first_frame_returns_header_and_bitmap_in_one_open` 增加无层级 + 快照后台构建断言。

### P1c 缩略图让位于主图解码

- `ThumbnailService` 新增 `SetForegroundBusy(bool)`：内部 `_foregroundBusy` + `TaskCompletionSource` 信号；`WaitForForegroundAsync` 在进入 `_decodeGate` 前等待，并在拿到 gate 后再次确认非忙碌（否则释放 gate 重新等待），避免主图 Loading 期间启动新的缩略图解码；内存/磁盘缓存命中在等待前直接返回，不受暂停影响；`Dispose` 释放所有等待者。
- `AppStore.SetPhase(phase)` 统一设置 `Phase.Value` 并调用 `_thumbnails.SetForegroundBusy(phase == DocumentPhase.Loading)`，覆盖 `ResetForLibrary`、`LoadActive`、多页切换 `ChangeFrame` 等所有 Phase 变更点。
- `Filmstrip.LoadVisible` 预加载范围由 `GetRange(4)` 调整为 `GetRange(2)`，减少底部预览带一次性排队的缩略图数量。
- 新增 `ImagingTests.Thumbnail_decodes_pause_while_foreground_image_is_loading` 验证暂停期间加载不完成、恢复后正常返回。

### P2 渐进枚举、懒检查与自适应低优先级并发

- **批量枚举**：`EnumerateFolderBatched` 保留既有隐藏/系统/重解析点过滤与 20000 上限，每累计 64 张或超过 80ms 就回调一批副本；`LoadFolderAsync` 在后台线程枚举并 `Post(AppendPendingFolderBatch)` 逐步追加待处理条目，枚举完成后一次性按当前排序更新并进入查看器（`focusFilePath` / `AutoOpenIndex` / `enterFirst`），不再等待全目录 `InspectAsync`。`LoadItemsAsync` 直接生成待处理列表并排序，按 `openFilePath`/`enterFirst` 立即进入查看器。
- **单文件后台补齐增量合并**：`OpenSingleFileAsync` 的后台任务改用 `EnumerateFolderBatched`，每批通过 `MergeSiblingBatch` 与当前 `Entries` 合并（按 `MediaItem.Id` 去重、保持活动项映射，处理图库/查看器两种状态）；枚举完成调用 `CompleteSingleFileFolderFill` 释放 `_folderFillCts`。
- **可见范围懒检查**：`ResetLazyInspection` / `CancelLazyInspection` 管理 `_inspectQueue`、`_inspectRequested`、`_inspectEpoch` 与 `_inspectCts`；`RequestInspect` 仅由可见 `GridCell`（`StartLoad`）与非活动 `Filmstrip.LoadVisible` 条目调用。`InspectWorkerAsync` 最多 4 个工作协程，处理前等待 `Phase != Loading`，按 `IsSlowStoragePath` 选择自适应并发门（固定盘 `Clamp(ProcessorCount,2,4)`、移动端 2；网络/可移动/光驱/无路径流式来源使用 2 并发慢门）；检查完成的 `MediaEntry` 通过 `UpdateEntryInspection` 回填（懒检查仅在原条目未检查时覆盖）。`LoadActive` 解码完成/失败也把活动项 Header/错误写回 `Entries`。
- **Filmstrip 结构感知**：记录 `_entryIds`，`Entries` 变化时仅比较 ID 顺序；仅 header/error 回填（ID 顺序不变）时只 `InvalidateStrip()`，不清空缩略图位图缓存；新增/删除/重排才 `ResetForEntries()`。
- **验证**：新增 `FeatureTests.Lazy_inspection_populates_visible_entry_on_demand`（直接队列懒检查得到 PNG 320px Header）与 `Visible_grid_entries_are_lazily_inspected`（图库可见 GridCell 请求并回填 JPEG Header），全部测试通过。

---

## 24. v0.19 手机照片清晰度优化

- **根因**：
  1. `ChooseScale` 只按 2 的幂选择缩放分母并严格要求解码后像素 ≤ 预算，预算落在 0.75–3 MP 之间时（如 12 MP 手机照片在 2.5 MP 视口预算下）会从 sd=2 的 3 MP 直接跳到 sd=4 的 0.75 MP（1000×750），预览本身分辨率不足；
  2. `StageController.SelectDisplayBitmap` 旧逻辑以 `displayWidth × dpr × 1.36` 为上限选“最大不超过阈值的预建层级”，而旧金字塔只有 1/2 层级，常常选出比实际设备宽度更小的半尺寸位图再被线性放大（例如 1400 设备像素选到 1000 宽层级），进一步变软；
  3. 移动/浏览器 `DisplayPixels` 仅 8 MP，12 MP 手机照片放大时无法升级到完整清晰度。
- **解码修复**：`BitmapDecoding.DecodeFrameToBitmapCore` 使用 `ChooseScale(..., budgetOvershoot: 2.0)` 允许解码至多 2× 预算，再按精确像素预算比例用 `PixelOps.ResizeBitmap` 做面积平均重采样（用 `Math.Floor` 保证不超过预算），避免 2 的幂档位断崖；`DecodeFrameAsync` / 缩略图 / 动画保持原参数。新增 `Direct_bitmap_decode_uses_exact_area_resample_instead_of_coarse_power_of_two_drop` 断言 1.1 MP 预算下宽度 ≥1200 且不超过预算。
- **金字塔与选层修复**：`BitmapPyramid.BuildLevels` 改为 `LevelDivisor = 1.4` 的密级金字塔（`PixelOps.ResizeBitmap` 面积平均缩小，最大 24 层），保证相邻层级宽度比 <1.414；`StageController.SelectDisplayBitmap` 在 base + levels 中选择宽度 `>= displayLogicalWidth × dpr` 的最小位图，若目标超过 base 宽度则返回 base；这样始终由高分辨率层向下双线性缩小，不会把半尺寸层放大，同时目标/位图比 < `sqrt(2)`，AwAUI `ImagePlan` 保持 level 0 不做额外半尺寸 mip。新增 `Display_pyramid_is_dense_and_stage_never_selects_an_upscaled_half_level` 验证层级间距与选层。首帧后台构建密级金字塔的快照机制不变，预览最大预算仍受 `PreviewPixels`（桌面 8 MP / 移动 6 MP）约束。
- **预算调整**：`AppLimits.PreviewPixels` 移动/浏览器 3 MP → 6 MP，`DisplayPixels` 8 MP → 16 MP，使 12–12.5 MP 手机照片在高分屏适配模式和 100% 放大时可升级到完整细节；桌面仍为 8 MP / 24 MP。`README.md` 预算说明同步更新。

---

## 25. v0.20 预览分辨率上限可配置

- **设置模型**：`AppStore.PreviewMaxMegapixels`（0=自动，否则 1–64 MP）持久化到 `lists.txt` `PREVIEW_MAX_MP\t<n>`；`EffectivePreviewPixels` 返回设置值或平台默认 `AppLimits.PreviewPixels`；`EffectiveDisplayPixels = Math.Max(AppLimits.DisplayPixels, EffectivePreviewPixels)`。`SetPreviewMaxMegapixels` 保存后在查看器 `Ready/Error` 且非幻灯片状态下调用 `LoadActive()` 立即按新预算重载当前图片。
- **预算接入**：`StageController.PreviewDecodeBudget(long maximumPixels)` 替换固定上限；`LoadActive` 使用 `Stage.PreviewDecodeBudget(EffectivePreviewPixels)`；`ChangeFrame` 使用 `EffectivePreviewPixels`；`UpgradeResolutionAsync`、`CopyImageAsync` 使用 `EffectiveDisplayPixels`；`CanUpgrade` / `BuildDecodeNote` 改为实例方法基于 `EffectiveDisplayPixels` 判断可升级性。
- **设置 UI**：`SettingsView.BuildBrowsingSection` 添加第二张 `Card`（`.browse-preview-card`）与 `SegmentedControl`（`settings-preview-cap`），选项为 `自动 / 4 MP / 8 MP / 12 MP / 16 MP / 24 MP`；若 `lists.txt` 中存在非预设值则动态加入当前值；副标题显示自动默认 MP。样式增加纵向布局 `.browse-preview-card` / `.browse-preview-head` / `.settings-preview-cap`。
- **验证**：新增 `Preview_cap_is_configurable_and_persists`（默认 auto、12 MP 持久化、跨实例读取、切回 auto、`PreviewDecodeBudget` 2 MP 上限/1.5 MP 下限/12 MP 时视口默认 2.8 MP）；设置页测试断言 `settings-preview-cap` 存在。

---

## 26. v0.21 冷启动速度优化

- **窗口图标资源化**：`Picasa.AwA.App.csproj` 将 `assets/app-icon.png`（256）与 `assets/app-icon-64.png`（64）嵌入为逻辑资源，新增 `AwAUI.Imaging` 包引用；`AppIcon.CreateWindowBitmap(size)` 仅在 64/256 尺寸解码内嵌 PNG，校验尺寸失败或异常时回退 `AppIcon.CreateBitmap(size)`。`PicasaApplication.ConfigureMainWindow` 与 `SettingsWindowService.CreateWindow` 改用该入口；`AppIcon.CreateBitmap` 保留供 exe/Android 图标生成工具使用。
- **创建阶段提前初始化**：`PicasaShell` 新增构造函数，在 `Application.Current.Platform.Paths` 可用时调用 `_store.ConfigureStorage` 并执行 `StartInitialLoad()`（`LoadInitialAsync` 已在 `LoadInitial` 内部按参数选择目录枚举或 `OpenSingleFileAsync`）。失败时保留 `_storageConfigured=false` 交给 `OnMount` 走原回退；`OnMount` 负责安装 `SetPostWake`、在首帧前 `DrainPosted()` 一次收割已完成的枚举/解码 `Post`，然后才启动 `SchedulePostDrain`。`PicasaApplication` 保存 `_shell` 引用，`ConfigureMainWindow` 使用 `_shell?.Store.IsLightTheme.Peek() ?? ForceLightTheme ?? false` 设置原生窗口明暗主题。
- **文化数据初始化优化**：`AppStore.LoadLists` 解析 `PREVIEW_MAX_MP` 使用 `NumberStyles.Integer + CultureInfo.InvariantCulture`；`DisplayFormatting.DateGroupTitle` 用静态中文星期表按 `DateTime.DayOfWeek` 拼接，不再访问 `zh-CN` CultureInfo；`Picasa.AwA.Desktop.csproj` 与 `Picasa.AwA.Android.csproj` 增加 `<InvariantGlobalization>true</InvariantGlobalization>`（Browser 已有）。本地 `--software` 冒烟追踪：单文件约 186ms → 约 92ms 首帧显示图片，文件夹约 170ms → 约 87–104ms 首帧显示网格（含软件光栅化）。
- **缩略图缓存延迟解析**：`ThumbnailService` 新增 `EnableLazyDiskCache(Func<string?>)`，`ResolveCacheDirectory()` 在 `LoadCoreAsync` 后台线程首次请求时执行 provider 并通过 `_gate` 保护一次性解析；构造函数与 `EnableDiskCache(string?)` 不再同步创建目录，`WriteDisk` 仍创建父目录。`AppStore.ConfigureStorage` 传入 `() => Path.Combine(paths.Cache, "thumbs")`，避免 UI 线程在启动时访问 `paths.Cache` 触发 `AppPaths.Ensure` 目录创建。
- **Post 即时唤醒**：`AppStore` 新增 `_postWake`、`_postWakePending` 与 `SetPostWake(Action?)`；`Post` 入队后用 `Interlocked.CompareExchange` 合并唤醒，`DrainPosted` 清 pending 标志、处理最多 64 项，若队列仍有剩余则重新唤醒。`PicasaShell.OnMount` 用 `root.Host.Dispatcher.Post` 安装回调（`_mounted` 守卫），`OnUnmount` 清除；原 `SchedulePostDrain` 8ms 时钟保留作为无线程 dispatcher 平台、幻灯片计时与保险轮询。
- **测试与验证**：新增 `Window_icon_assets_decode_at_runtime_sizes`、`Lazy_thumbnail_cache_provider_resolves_on_first_thumbnail_request`、`Date_group_title_uses_chinese_weekday_without_culture_data`；全量 57 个 xUnit 测试通过；桌面 NativeAOT `--software --smoke-test --smoke-settings` 退出码 0，Browser Release 构建通过。

---

## 27. v0.22 多语言支持与 AwAUI 最新依赖

- **依赖**：`Directory.Build.props` 更新 `AwAuiVersion=0.3.32`、`ArcVersion=0.3.11`、`SimdCodecsVersion=2.1.0`；`Picasa.AwA.App.csproj` 增加 `AwAUI.Localization` 与 `AwAUI.Localization.Json`，并将 `Locales\*.json` 以 `WithCulture=false`、行为 `Picasa.AwA.App.Locales.<culture>.json` 嵌入资源。
- **本地化核心**：`AppLocalization` 定义 `zh-CN`/`en`、`NormalizeLanguage`、`CreateManager`；`CreateManager` 创建官方 `LocalizationManager(culture, en)` 并 `AddSource(JsonLocalizationSource.FromEmbeddedResources(...))`，`MissingKeyBehavior=ReturnKey`。`AppStore` 持有懒加载 `LocalizationManager Localization` 与 `State<string> Language`，`LoadSettings/SaveSettings` 读写 `[General] language=...`（v0.23 起为 `settings.ini`）；`SetLanguage` 同步 `Localization.SetCulture`、更新来源标题/清空瞬时状态并保存。`AppStore` 构造时后台预热 `CultureInfo` 的 `zh-CN`/`en` 日期数据，重叠窗口创建。
- **响应式 UI**：`PicasaShell.Build` 与 `SettingsWindowRoot.Build` 用官方 `LocalizationProvider { Manager = store.Localization }` 包裹子树；所有界面/菜单/设置/信息面板组件通过 `this.T(...)` / `this.Plural(...)` 获取文本，依赖管理器文化变更自动重建；`AppStore` Toast/错误通过 `Tr(...)`，`ImageCodecService` 接受 `Func<string, object?[], string>` 翻译委托（默认英文回退），`RecycleBin`/`ExternalAppBridge`/`FileAssociationBridge` 接受可选 `LocalizationManager`。
- **设置界面**：新增“通用”（`settings-nav-general`）分区与语言 `SegmentedControl`（`settings-language`：`中文`/`English`）；独立设置窗口标题通过 `UseEffect` 跟随语言更新；`AppStyles` 复用 `.browse-preview-card` 纵向布局并添加 `.settings-language`。
- **格式化与资源**：`DisplayFormatting.DateGroupTitle(local, language)`/`FileSize(bytes, language)` 支持中英；英文日期分组使用内建星期/月份表；复数消息使用官方 `Plural` 的 `one/other` 分支（`library.photoCountSize`、`library.grid.photoCount`、`library.openedCount` 等）。`Locales/zh-CN.json` 与 `Locales/en.json` 各 353 个键且键集合一致，覆盖图库、查看器、信息面板、菜单、设置、Toast、错误与回收站/外部程序/注册表提示。
- **平台**：为使用 `CultureInfo` 本地化，桌面/Android/浏览器 `<InvariantGlobalization>false</InvariantGlobalization>`（浏览器加载 ICU 数据以支持切换）；`wwwroot/index.html` 按 `navigator.language` 切换加载/错误文案。
- **测试**：新增本地化目录/复数/回退、语言持久化与 `AppStore` 字符串、Headless UI 响应式切换与设置语言控件测试，更新 `Date_group_title_uses_chinese_weekday_without_culture_data` 英文断言；60 个 xUnit 测试通过。

---

## 28. v0.23 配置文件改为 INI（NativeAOT 兼容）

- **文件与格式**：`_settingsPath = Path.Combine(appData, "settings.ini")`，替换原 `lists.txt`。`SaveSettings` 输出 UTF-8 无 BOM 的分节 INI：
  - `[General]`：`theme=light|dark`、`language=zh-CN|en`、`includeSubfolders=true|false`、`previewMaxMegapixels=<0..64>`
  - `[Favorites]` / `[Recent]`：`1=<path>`、`2=<path>` …（保持顺序，路径原样作为值，首个 `=` 之后全部保留）
  - `[ExternalApps]`：`1=<base64 name>|<base64 exe>|<base64 args>`（`|` 不在 Base64 字母表内，任意参数安全）
  - 写入仍使用 `.tmp` 临时文件后 `File.Move(..., overwrite: true)` 原子替换。
- **INI 解析器**：新增 `IniConfig`（纯手写、零反射、NativeAOT 安全）：逐行跳过空行与 `;`/`#` 注释，解析 `[Section]` 与首个 `=` 的 `key=value`，按出现顺序保存条目并提供大小写不敏感的 `Get(section,key)` / `GetValues(section)`。`AppStore.LoadSettings` 对布尔值兼容 `true/false/1/0/yes/no/on/off`，对 `language` 走 `AppLocalization.NormalizeLanguage`，对 `previewMaxMegapixels` 使用 `InvariantCulture` 并 clamp `0` 或 `1..64`。
- **兼容迁移**：`LoadSettings` 优先读取 `settings.ini`；若不存在则尝试旧 `lists.txt`。`LooksLikeLegacyLists` 通过 `THEME\t`/`LANGUAGE\t`/`SUBFOLDERS\t`/`PREVIEW_MAX_MP\t`/`FAV\t`/`REC\t`/`EXTAPP\t` 前缀识别旧格式（也覆盖手动改名为 `settings.ini` 的旧文件），先按旧解析器加载到状态，随后立即 `SaveSettings()` 写成 INI；成功写入后删除旧 `lists.txt`。
- **验证**：新增 `Settings_file_uses_ini_format_and_roundtrips`（INI 各分节写读、主题/语言/子文件夹/预览上限/收藏/外部程序往返）与 `Legacy_lists_txt_is_migrated_to_settings_ini`（旧行格式迁移、旧文件移除、新实例从 INI 读取）；全量 62 个 xUnit 测试通过；桌面 NativeAOT `0.23.0` 发布与中英文冒烟测试通过。

---

## 29. v0.24 提取二维码

- **依赖与定位**：`Directory.Build.props` 新增 `ZXingNetVersion=0.16.11`，`Picasa.AwA.Imaging.csproj` 引用 `ZXing.Net`；解码器位于 `Picasa.AwA.Imaging.QrCodeScanner`，仅依赖托管 ZXing 核心与 `DecodeFrameAsync` 输出的 BGRA 预乘字节，不新增任何平台图像库绑定，桌面 NativeAOT、Android 与浏览器 WASM 行为一致。
- **像素预处理**：`QrCodeScanner.ScanBgra(byte[] bgra, int width, int height, int stride)` 校验 ragged 边界后逐像素把预乘 BGRA 按 `r/g/b + (255 - alpha)` 合成到白底（透明背景二维码保持可读），再以 Rec.601 整数权重 `(r*77 + g*150 + b*29) >> 8` 转为 8 位灰度。`ScanLuminance` 使用 `RGBLuminanceSource(Gray8)` + `HybridBinarizer`（`TRY_HARDER`、`POSSIBLE_FORMATS=[QR_CODE]`、`CHARACTER_SET="UTF-8"`）。
- **正向/反色与多码**：先以 `QRCodeMultiReader.decodeMultiple` 扫描标准黑码白底并收集结果；随后对 `BinaryBitmap.BlackMatrix` 执行 `flip()` 再扫一遍（`QRCodeMultiReader` 不处理 `ALSO_INVERTED`），合并去重，以同时支持反色二维码和正反混合的多码图片；两遍均无结果时再以单码 `QRCodeReader` 在反色/正常矩阵上兜底。所有结果按 `StringComparer.Ordinal` 去重保序；任何 ZXing 异常被局部捕获并返回空结果，不使调用方崩溃。
- **AppStore 流程**：新增 `QrExtractionPhase { Scanning, Found, NotFound, Error }`、`QrExtractionState(Token, Phase, FileName, Values, Error)` 与 `State<QrExtractionState?> QrExtraction`。`ExtractQrCode(MediaItem?)` 对查看器当前项或图库选中项启动后台任务：使用 `EffectivePreviewPixels` 解码目标帧（多页/多图标尺寸使用 `CurrentFrameIndex`，动画取首帧）；若未命中、结果 `WasDownscaled` 且 `EffectiveDisplayPixels > EffectivePreviewPixels`，以显示预算重新解码一次以识别小二维码。`CancelQrExtraction` 以 `_qrCts` + `_qrGen` 取消并屏蔽过期回调；`CloseQrExtraction`、`ResetForLibrary` 与 `Shutdown` 均清理任务。
- **结果操作**：`CopyQrText` 走现有 `StartTextClipboardCopy` 并在成功/失败时 Toast；`TryGetQrLink` 仅接受绝对 `http`/`https` URI（拒绝 `javascript:`、`file:` 等），`OpenQrLink` 通过 `PlatformServices.Launcher.CanLaunchUri` / `LaunchUriAsync` 打开，失败时 Toast。
- **界面**：`ViewerTopBar` 在信息按钮前新增 `Ui.IconButton(ArcIcons.ScanText, ..., extraClass: "extract-qr-btn")`；`ContextMenuOverlay` 图片菜单在复制图片后增加 `data-action="extract-qr"`；`PicasaShell.OnRootKeyDown` 在 `HasPrimaryModifier` 分支处理 `Shift + PhysicalKey.KeyQ`；其余状态由新增 `QrOverlay` 呈现：头部（图标、标题、文件名、关闭按钮）、正文（扫描中 / 未找到 / 错误 / `qr-result` 列表）、底部（找到数量复数文案与关闭按钮）。结果项含 `qr-result-text`、`qr-copy-btn`，可打开链接时额外显示 `qr-open-btn`。`QrOverlay` 置于主界面覆盖层顶层（`z-index: 210`），`PicasaShell` 的返回键/鼠标 X1 优先关闭它，Esc 关闭后通过 `UseEffect` 恢复根节点焦点；`AppStyles` 新增 `.qr-*` 样式、`app-spin` 动画与窄屏适配，滚动区纳入细滚动条规则。
- **本地化与入口**：中英文目录各 372 个键，新增 `viewer.extractQr`、`viewer.extractQrTooltip`、`context.extractQr`、`qr.*`（标题/扫描/空/错误/复制/打开链接/计数/空内容）与 `toast.qr*`。
- **预览与冒烟**：`PicasaApplication.AutoExtractQr` 在 `PicasaShell.OnMount` 中延迟 300ms 调用 `ExtractQrCode()`；Preview 工具支持 `--qr` 输出结果弹窗截图；桌面 `--smoke-qr` 设置自动提取并将退出延迟延长至 2600ms。
- **验证**：成像测试 `Qr_scanner_extracts_unicode_payload_from_decoded_image`、`Qr_scanner_detects_multiple_normal_and_inverted_codes`、`Qr_scanner_composites_transparent_background_over_white`；界面/状态测试 `Viewer_extract_qr_button_shows_payload_and_copies_it`、`Context_menu_extract_qr_reports_when_image_has_no_code`、`Qr_link_detection_only_allows_http_and_https`；全量 68 个 xUnit 测试通过。Preview `--qr` 生成 1440×900 截图（`errors=0`）；桌面 NativeAOT `0.24.0` 发布与 `--software --smoke-test --smoke-qr` 冒烟通过；Browser Release 构建与发布通过。

---

## 30. v0.25 默认文件名顺序与资源管理器一致

- **默认排序变更**：`AppStore.Sort` 初始值由 `FolderSort.DateNewest` 改为 `FolderSort.Name`。由于图库网格、底部胶片带和查看器导航都直接读取同一个 `Entries` 序列，文件夹扫描、`OpenSingleFileAsync` 后台合并同目录、拖放打开与 `LoadItemsAsync` 均自动采用该顺序；用户仍可通过 `CycleSort` 切换 `Name → SizeLargest → Type → DateNewest`。
- **Windows 精确匹配**：新增 `Picasa.AwA.Core.NaturalFileNameComparer`（实现 `IComparer<string?>` 单例）。`Compare` 在 `OperatingSystem.IsWindows()` 分支直接调用 `[DllImport("shlwapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] StrCmpLogicalW`，因此与资源管理器默认“名称”列使用同一排序例程（包括数字自然顺序、大小写不敏感、前导零、标点权重与本地化字符顺序）。
- **跨平台托管回退**：非 Windows 走 `CompareManaged`：逐段扫描 ASCII 数字串，去掉前导零后先比较有效数字长度再逐位比较；数值相同时前导零更多者在前（与 `StrCmpLogicalW` 观察行为一致）；数字相对字母优先；其余字符按 `char.ToUpperInvariant` 比较并跳过大小写差异；纯数字串不转 `long`，超长文件名不会溢出。浏览器 WASM/Android 不调用 `shlwapi.dll`，Windows P/Invoke 仅在 Windows 运行时分支访问。
- **次级排序**：`AppStore.SortEntries` 用 `Array.Sort` + `EntrySortComparer` 实现，对 `Name` 按 `Item.Name` 自然顺序、`Item.Location` 自然顺序、`Item.Id` OrdinalIgnoreCase 兜底；`SizeLargest` / `Type` / `DateNewest` 的同值次级排序也改用自然文件名比较，保证不同排序模式下同尺寸/同格式/同日期文件的顺序稳定且符合资源管理器习惯。`CompareEntries` / `EntrySortComparer` 统一各排序模式的比较语义，供完整排序与增量归并共用。
- **打开中间文件不等待全目录遍历**：`OpenSingleFileAsync` 先设置 `Entries = [target]` 并 `EnterViewer(0)` 启动目标图解码，后台补全任务在 `Phase != Loading` 后才开始 `EnumerateFolderBatched`，所以目标图片的首帧解码不被目录遍历阻塞。发现旧实现每个 64 项批次在 UI 线程调用 `SortEntries(combined)` 对全部已发现文件重新排序（2 万文件约 312 次全量排序，自然比较下约 7s），且每批次都触发 `Filmstrip.ResetForEntries` 清空缩略图缓存。现改为：`MergeSiblingBatch` 对已有 `MediaEntry[]` 只排序新批次（`SortEntries`）并用 `MergeSortedEntries` 做 O(n + b) 二路归并；`EnumerateFolderBatched` 增加可选 `batchSize` / `batchIntervalMs` 参数，普通目录扫描仍为 64 项 / 80ms，单文件兄弟补全使用 `SiblingFillBatchSize=512` / `SiblingFillIntervalMs=250`，减少 8 倍 UI 更新和胶片带重置；合并后仍重新映射 `ActiveIndex`/`SelectedId` 以保持中间打开的目标文件选中。新增测试模拟 600 个文件跨 512 批次阈值验证目标始终选中、顺序正确。
- **验证**：Core 新增 `Natural_file_name_comparer_sorts_numbers_numerically_and_case_insensitively`（`photo1 < photo02 < photo2 < PHOTO3 < photo10`、`IMG_2.JPG < img_10.jpg`、大小写相同返回 0）；Feature 新增 `Default_library_order_matches_explorer_natural_file_name_order`（临时目录 `photo10/photo2/photo1/photo3/photo02` → `photo1, photo02, photo2, photo3, photo10`，并断言默认 `FolderSort.Name` 与中文标签“按名称”）与 `Opening_middle_file_stays_selected_after_incremental_folder_fill`；更新受默认顺序影响的图库子栏/幻灯片/侧栏手势/胶片带/动画/打开文件等测试；全量 71 个 xUnit 测试通过。Preview 生成样本目录默认按 `01-sunset` … `12-pages` 展示；桌面 NativeAOT `0.25.1` 冒烟与 Browser Release 构建/发布通过。

---

## 31. v0.26 更新 AwAUI / AwA.Arc 到 0.4.0

- **版本基线**：`Directory.Build.props` 中 `AwAuiVersion=0.4.0`、`ArcVersion=0.4.0`（均从 0.3.32 / 0.3.11 升级，NuGet 当前最新稳定版）。所有 `AwAUI.*` 引用均通过 `$(AwAuiVersion)` 统一升级，`AwAUI.Arc` 通过 `$(ArcVersion)` 升级；`SimdCodecsVersion=2.1.0`、`ZXingNetVersion=0.16.11` 保持当前最新。项目文件无需逐项改版本号。
- **迁移适配**：AwAUI 0.4.0 移除了 `Element` 上的旧 `GetBoundingRect()` 扩展/实例入口，统一保留 `GetBoundingClientRect()`。主程序 `ViewerStage`、`SettingsOverlay` 等原本已使用 `GetBoundingClientRect()`，因此产品代码零改动；`tests/Picasa.AwA.Tests/FeatureTests.cs` 中 28 处旧 `GetBoundingRect()` 调用批量替换为 `GetBoundingClientRect()`（与 `UiTests` 一致）。其余 `Component.Build()`、`State<T>`、Arc 控件、本地化、Headless、Launcher 等 API 均保持兼容。
- **恢复与构建验证**：`dotnet test` 全量恢复并锁定 `AwAUI` / `AwAUI.Arc` 等为 0.4.0；`dotnet list package` 检查 App/Imaging/Desktop/Browser/Test 项目均为 0.4.0。全量 71 个 xUnit 测试通过；Preview 使用 0.4.0 生成 1440×900 截图 `errors=0`；`dotnet publish` Windows x64 NativeAOT `0.26.0` 成功并冒烟通过；Browser Release 发布（生成 `wwwroot` 与 0.26.0 WASM 包）通过；Android `net11.0-android` Release 构建通过（仅编译验证，未连接设备）。

---

## 32. v0.27 快速预览内存优化

- **问题定位**：无头快速预览基准（36 张 6000×4000 24MP JPEG，1440×900、2× 缩放、约 55ms 切图）显示：
  1. 启动时 `PicasaShell` 构造阶段 `Stage` 尚无视口，首帧按回退预算解码出 1500×1000（1.5 MP）；布局后适配窗口的物理放大率在 150%/200% DPI 下超过 `1.15`，`StageController.RequestDetailIfNeeded` 立即触发 `UpgradeResolutionAsync`，原实现直接以 `EffectiveDisplayPixels`（24 MP）解码，导致常规高分屏“适配窗口”就长期持有 6000×4000 96 MB 位图 + 金字塔；快速预览时每张图反复触发，峰值超过 500 MB。
  2. `ThumbnailService` 只按条数（桌面 220）限制且淘汰时**不 Dispose**（注释依赖 `Bitmap` 终结器），快速滚动网格/胶片带时大量未托管位图等待 GC；`Filmstrip._bitmaps` 只增不减，`ResetForEntries` 仅清空字典而不释放；同时多路磁盘缓存读取在并发闸门外并调用 `File.ReadAllBytes`，产生额外临时缓冲区。
  3. `LoadActive` 对每张打开的图片都立即克隆快照并构建 1.4× 密级金字塔（级别总面积约等于底图，即约 2× 底图内存）；无取消检查，快速切图时多个后台任务可能同时分配解码/克隆/层级，峰值叠加。
- **缩略图缓存生命周期**：`ThumbnailService` 新增 `_maxBytes`（桌面 `48 MiB`、移动 `24 MiB`、浏览器 `16 MiB`，默认 48 MiB，最小 1 MiB）与 `_cachedBytes`，`CacheEntry.Bytes = width*height*4`；`AddEntryLocked` 在超出条数或字节预算时淘汰 LRU 尾部，未被引用的位图立即加入待释放列表并在锁外 `Dispose`；仍被引用的移入 `_retiredPinned`，待 `Release` 把引用计数降为 0 时再 `Dispose`。新增 `TryAcquireCached` / `AcquireAsync`（返回前在锁内 pin）与 `Release(Bitmap?)`，`CachedBytes` / `CachedEntryCount` 提供测试诊断；`LoadAsync` 保留非 pin 的共享语义用于测试/工具。`GridCell` 保存 `_heldBitmap`，缓存命中走 `TryAcquireCached`、异步走 `AcquireAsync`，卸载/替换/取消后必 `Release`；`Filmstrip` 异步加载改用 `AcquireAsync`，`TrimBitmaps` 只保留可见范围 ±6 项（总数 >16 时）释放其余，`ResetForEntries` / `OnUnmount` 通过 `ReleaseAllBitmaps` 释放全部。
- **磁盘缓存与并发**：`LoadCoreAsync` 将磁盘缓存读取移动到 `_decodeGate` 内（仍有 `WaitForForegroundAsync`，主图加载时缩略图暂停），桌面并发 2 / 移动 1；`TryReadDisk` 改用 `FileStream` 顺序读取 12 字节头后逐行 `ReadExactly(bmp.GetRow(y))` 写入位图，消除整图 `byte[]`；`WriteDisk` 仍逐行写入临时文件后原子 `File.Move`。重复键加载在缓存已存在时丢弃多余位图并返回已有缓存项。
- **主图解码串行化与金字塔延迟/取消**：`AppStore` 新增 `_docDecodeGate = new SemaphoreSlim(1,1)`，`LoadActive`、`UpgradeResolutionAsync`、`ChangeFrame` 在解码期间持有该闸门（取消等待会立即退出），防止快速切换时多个解码缓冲叠加。`BitmapPyramid.BuildLevels` / `PixelOps.ResizeBitmap` / `ImageCodecService.BuildDisplayLevels` 增加 `CancellationToken ct = default`，`ResizeBitmap` 每行检查取消。`LoadActive` 首帧提交后通过 `TaskCompletionSource` 等待 UI 确认，再 `Task.Delay(160ms, ct)`；若图片保持显示，则在 UI 线程通过 `Post` 克隆快照（检查 `ReferenceEquals(Stage.Bitmap, displayedBitmap)`、代次与取消，取消时释放克隆），后台 `BuildDisplayLevels(pyramidSource, ct)` 构建并在挂载前再次校验代次/取消；快速预览直接取消，跳过克隆与金字塔分配。`Stage.SetImage` 保留 `CanUpgrade(upgraded)` 作为后续升级条件。
- **高 DPI 分级升级**：`UpgradeResolutionAsync` 计算 `fullBudget = EffectiveDisplayPixels`、`previewBudget = Stage.PreviewDecodeBudget(EffectivePreviewPixels)`、`currentPixels = Stage.ImageWidth*Stage.ImageHeight`。若当前尚未进行过预览档升级（`_previewTierUpgraded=false`，在 `LoadActive`/`ChangeFrame` 重置）且 `currentPixels < previewBudget < fullBudget`，先按 `previewBudget` 解码中间预览档并标记 `_previewTierUpgraded=true`；否则按完整显示预算解码。升级后 `canUpgradeDetail = CanUpgrade(upgraded)`，若中间档仍被放大则 `SetImage` 再次触发下一次完整细节升级；`BuildDecodeNote` 优先在 `CanUpgrade(result)` 为真时显示 `note.preview`，中间档不会被误标为“完整清晰度已加载”。
- **基准与验证**：新增 `Display_pyramid_build_observes_cancellation`、`Thumbnail_cache_respects_byte_budget_and_pins`、`High_dpi_fit_upgrade_uses_viewport_preview_before_full_detail`；全量 74 个 xUnit 测试通过。同一无头基准下（36 张 24MP JPEG，约 55ms 切图）：2× 缩放初始 Working Set 311→200 MB、峰值 540→334 MB、稳定后 461→283 MB；1× 缩放峰值 213→171 MB、稳定后 190→140 MB。Preview 截图 `errors=0`；桌面 NativeAOT `0.27.0` 冒烟与 Browser Release 构建/发布通过。

---

## 33. v0.28 稳定态内存进一步优化

- **显示金字塔按需触发**：v0.27 仍在首帧后延迟 160ms 自动构建整套 1.4× 密级金字塔（级别总面积约等于底图，相当于约 2× 底图内存）。v0.28 从 `AppStore.LoadActive` 中移除自动克隆/建层流程，改为：
  - `StageController` 新增 `_levelsRequested` 与 `PyramidRequested` 事件，`NotifyZoom` 中调用 `RequestDisplayLevelsIfNeeded()`；仅当 `_ownsBitmap && _levels.Count == 0 && _bitmap.Width > 显示物理宽度 × 2.0`（深度缩小超过 2×）时触发一次事件。适应窗口/100% 放大时 `scale × dpr` 通常接近 1（或放大 >1），不会请求层级；1.4–2× 的轻度缩小交由 AwAUI 渲染器的有界 mip 缓存处理（缓存预算见下）。
  - `AppStore.OnPyramidRequested()` 在 UI 线程克隆当前 `Stage.Bitmap` 快照（保证不会与切换时的位图退役竞争），后台 `ImageCodecService.BuildDisplayLevels(snapshot, _docCts.Token)` 构建后 `Post` 回 UI 线程，通过代次/令牌/`Stage.AttachDisplayLevels(owner, levels)` 的所有者校验挂载；取消或过期时销毁克隆与层级。
- **清晰度升级不保留旧预览**：`UpgradeResolutionAsync` 的 `Stage.SetImage(...)` 由 `reusePreviousAsLevels: true` 改为 `false`。升级到视口预览档或 24 MP 完整细节后旧预览和旧层级在 80ms 退役窗口后释放，不再作为低层级永久驻留；用户确实缩小超过 2× 时由按需金字塔重新构建。
- **缩略图缓存进一步收紧 + 进入查看器清空**：`AppStore` 构造 `ThumbnailService` 的字节预算从桌面 48 MB / 移动 24 MB / 浏览器 16 MB 调整为 **32 MB / 16 MB / 8 MB**。`EnterViewer(index)` 在切换屏幕前调用 `_thumbnails.ClearMemory()`：未被引用的网格缩略图立即 `Dispose`，仍被当前可见 `GridCell` pin 的位图进入 `_retiredPinned`，待 `GridCell.OnUnmount` 释放最后一个引用后销毁；查看器稳定态只保留 `Filmstrip` 可见范围 ±6 项的 strip 缩略图。
- **渲染器缓存预算**：新增 `Picasa.AwA.App.AppRenderTuning.CreateCacheOptions()` 返回 `RenderCacheOptions`：`MaxGpuImageCacheBytes = 24 MiB`、`MaxGpuLayerCacheBytes = 8 MiB`、`MaxRasterImageCacheBytes = 16 MiB`、`MaxGlyphCacheBytes = 4 MiB`（AwAUI 默认 48 / 32 / 64 / 8 MiB）。桌面 `Program`、浏览器 `Program`、Android `MainActivity.Configure` 均通过 `UseRenderCacheOptions(AppRenderTuning.CreateCacheOptions())` 应用，限制快速预览后渲染后端驻留的纹理/mip/图层缓存。
- **测试与实测**：新增 `Deep_zoom_out_builds_display_levels_lazily`（初始 `Stage.DisplayLevelCount == 0`，`ZoomBy(0.35)` 后层级 >0）；全量 75 个 xUnit 测试通过。实际桌面 NativeAOT 进程（100% 缩放）：空文件夹基线约 104.8 MB Working Set / 90.0 MB Private；打开 24 MP 图片并键盘快速切换 30 张后稳定约 118.9 MB Working Set / 104.7 MB Private，应用自身相对空窗口的稳定增量约 15 MB Private。Preview 截图 `errors=0`；Browser Release 发布/打包与 Windows NativeAOT `0.28.0` 冒烟通过。
