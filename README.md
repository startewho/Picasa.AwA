# Picasa.AwA

一个 **AwAUI 纯 C# 代码优先**（`AwAUIUseMarkup=false`，重写 `Component.Build()`，无 `.awaui` / XAML / HTML）的本地看图软件。交互与视觉参考 Google Picasa：**图库缩略图网格 + 查看器深色/浅色舞台 + 底部缩略图预览带（filmstrip）+ 可折叠信息面板**，使用 AwA.Arc 主题、图标、Tooltip、Badge 与样式。

- **NativeAOT 全覆盖**：Windows 桌面（`net11.0`，**x64 与 ARM64**）与 Android（`net11.0-android`）均使用 CoreCLR NativeAOT；Windows 原生 exe 约 20 MB；Android 按 ABI 分开打包为 `android-arm64`（仅 `arm64-v8a`，约 8.8 MB）与 `android-x64`（仅 `x86_64`，约 9.3 MB），APK 内只含对应的原生 `libPicasa.AwA.Android.so`。
- **自定义标题栏**：桌面去掉系统标题栏，使用顶部工具栏作为 caption 区域，内置最小化/最大化(还原)/关闭按钮；通过 AwAUI `WindowDecorations.ExtendClientArea` + `data-window-region` 保留原生圆角、阴影、拖拽、边缘缩放、系统菜单与 Win11 Snap Layouts。
- **亮色 / 暗色主题**：工具栏太阳/月亮按钮一键切换，Arc 主题 token、全部应用 CSS 变量、舞台绘制、胶片带绘制与窗口主题同步切换，选择会持久化。
- **低内存看图**：预览级按窗口适配解码（桌面 8 MP / 移动 3 MP），放大时才提升到完整级别（桌面 24 MP / 移动 8 MP）；8 位主路径直接解码进 `AwAUI.Graphics.Bitmap` 的非托管像素，无中间整帧拷贝；旧位图延迟安全释放；缩略图直接生成 Bitmap、限制并发并缩小缓存。24 MP JPEG 在 1200×800 查看器中的无头峰值工作集从 **343.9 MB 降到 134.2 MB**，私有内存从 **303.6 MB 降到 91.4 MB**。
- **格式**：JPEG、PNG/APNG、WebP、GIF、TIFF（多页/BigTIFF/浮点）、BMP、ICO/CUR、QOI、Netpbm、JPEG 2000、JBIG2，以及默认启用的 HEIC/HEIF（基于 `Sdcb.SimdCodecs.Heif`）。
- **响应式**：桌面 / 平板 / 手机断点；窄屏侧栏与信息面板变为覆盖抽屉，网格按实测宽度自动算列，舞台随视口/DPR 重新适应，支持安全区 `env(safe-area-inset-*)`。

详细设计与实现记录见 [DESIGN.md](./DESIGN.md)。

## 截图

| 图库 · 暗色（1440×900） | 查看器 · 暗色（Picasa 式舞台 + 预览带） |
|---|---|
| ![library](./docs/screenshots/library.png) | ![viewer](./docs/screenshots/viewer.png) |

| 图库 · 亮色 | 查看器 · 亮色 |
|---|---|
| ![library light](./docs/screenshots/library-light.png) | ![viewer light](./docs/screenshots/viewer-light.png) |

| 信息面板 + HEIC | 移动端查看器（420×860 @2x） |
|---|---|
| ![heic info](./docs/screenshots/viewer-heic-info.png) | ![mobile viewer](./docs/screenshots/mobile-viewer.png) |

真实桌面窗口（无系统标题栏；顶部即自定义标题栏，右侧为亮暗切换、选择文件、最小化、最大化、关闭）：

![desktop custom titlebar](./docs/screenshots/desktop-custom-titlebar.png)

> 前六张截图由 `tools/Picasa.AwA.Preview` 在 `AwAUI.Headless` + 软件渲染后端中确定性渲染生成（无头环境没有 `HostWindow`，因此不含窗口三键）；最后一张为实际运行中的 Windows 桌面窗口。

## 功能

### 图库
- 左侧栏：最近查看、收藏、当前文件夹、常用位置（图片 / 桌面 / 下载）；窄屏变为抽屉。
- 扫描当前文件夹（跳过隐藏/系统文件、最多 20,000 项），后台 4 并发读头；损坏文件保留为“损坏”条目。
- 虚拟化缩略图网格：按日期分组（今天 / 昨天 / 具体日期 / 更早），只实例化可见行；支持按日期、名称、大小、格式排序。
- 搜索文件名实时过滤；缩略图大小切换；点击选择 + 底部“查看”条，或双击直接进入查看器。
- 缩略图：内存 LRU（桌面 220 / 移动 80）+ 磁盘缓存（`Platform.Paths.Cache/thumbs`）；网格 384px / 胶片带 192px；优先嵌入预览，其次按 2 的幂缩放直接解码到 Bitmap，解码并发受控（桌面 2 / 移动 1）。

### 查看器
- 深色/浅色自绘 `DrawingSurface` 舞台：滚轮锚点缩放、拖拽平移、双击或缩放读数 chip 点击切换适应/100%、Fit/1:1/± 按钮。
- **自适应清晰度**：打开大图时先加载预览分辨率并提示“放大时自动提升清晰度”；放大到超过预览位图物理分辨率 1.15 倍时，后台自动提升到完整级别（受 24 MP / 8 MP 预算约束），保持当前缩放与平移不跳动。
- 底部预览带：完全自绘 + 虚拟化，滚轮横向滚动、拖拽滚动（>5px 视为拖动，不误选）、点击切换当前图片；当前项自动居中；状态点区分动图 / 多页 / HDR / 损坏；颜色随主题切换。
- 顶部栏：返回图库、文件名/位置/序号、缩放工具、收藏、信息面板、胶片带开关、动图播放/暂停、亮暗主题切换；桌面端右侧为自定义最小化/最大化(还原)/关闭按钮。
- 信息面板：Arc Badge + 文件、图像（尺寸/位深/通道/透明/DPI/帧或页数）、色彩（原色/传递函数/HDR/ICC）、EXIF 拍摄信息。
- 动画：GIF、APNG、动画 WebP 自动播放，`Space` 或按钮暂停/继续；每帧直接解码为独立 Bitmap，旧帧在 80ms 后安全释放，预算桌面 4 MP / 移动 1.5 MP。
- 多页/多尺寸：TIFF / JBIG2 分页、ICO / CUR 多尺寸；舞台底部分页器可切页，页也会按需提升清晰度。
- 错误处理：损坏或超限时显示错误卡片与“重试 / 下一张”，不崩溃。
- 桌面快捷键：`←/→` 上一张/下一张，`Home/End` 首尾，`Esc` 返回，`0` 适应，`1` 实际像素，`+/-` 缩放，`Space` 播放/暂停动画，`F` 胶片带，`I` 信息面板，`Ctrl+O` 打开文件夹。
- 手机：点按缩放读数 chip 切换适应/100%；侧栏与信息面板为覆盖抽屉；安全区留白。

### 自定义标题栏与主题
- `WindowOptions.Decorations = WindowDecorations.ExtendClientArea`，`MinWidth=360`、`MinHeight=480`、圆角 Round。
- 顶栏根元素 `data-window-region="caption"` 负责拖动、双击最大化/还原、右键系统菜单和贴边；搜索框显式 `client`；交互控件自动解析为 client；三键分别标记 `minimize` / `maximize` / `close`，最大化状态监听 `StateChanged` 切换图标。
- 主题偏好写入应用数据 `lists.txt`（`THEME\tlight|dark`）；启动时恢复并同步 `ArcTheme`、根 CSS 类 `theme-light`、舞台背景与窗口 `Theme`。
- 程序图标：`AppIcon` 程序化绘制蓝紫圆角照片图标；`tools/Picasa.AwA.Preview --gen-icons <dir>` 生成多尺寸 PNG 与 `app.ico`，Desktop/Android 均通过 `ApplicationIcon` 嵌入，桌面窗口同时设置 `WindowOptions.Icon`。
- 界面细节：侧栏底部“打开文件夹 / 选择图片文件”左对齐；打开文件入口统一使用 `FileImage` 图标；查看器底部预览带开关使用 `Rows2`（上下结构）图标。

## 工程结构

```text
Picasa.AwA.slnx
├─ src/Picasa.AwA.Core        领域模型、格式目录、ViewportMath、格式化（无 UI / 解码依赖）
├─ src/Picasa.AwA.Imaging     SimdCodecs 适配、直接 Bitmap 解码、缩略图、动画、元数据、HDR 回退
├─ src/Picasa.AwA.App         纯 C# 组件、AppStore、StageController、Filmstrip、WindowControls、主题、缩略图服务
├─ src/Picasa.AwA.Desktop     AwAUI.Desktop.App 入口（net11.0），NativeAOT 发布目标
├─ src/Picasa.AwA.Android     AwAUI.Android.App 入口（net11.0-android），NativeAOT 发布目标
├─ tests/Picasa.AwA.Tests     xUnit：Core / Imaging / 无头 UI 集成（24 个测试）
├─ tools/Picasa.AwA.Preview   无头截图（`--light` 亮色）、素材与图标生成工具
└─ assets/                    app.ico、app-icon.png、app-icon-64.png（由 --gen-icons 生成）
```

版本基线：AwAUI `0.3.10`、AwA.Arc `0.3.4`、Sdcb.SimdCodecs `2.1.0`（含 `Exif` / `Color.Icc` / `Heif`）、.NET SDK `11.0.101`。

## 运行与发布

### 桌面
```powershell
dotnet run --project src/Picasa.AwA.Desktop/Picasa.AwA.Desktop.csproj -- "D:\Photos"
# 强制软件渲染
dotnet run --project src/Picasa.AwA.Desktop/Picasa.AwA.Desktop.csproj -- --software "D:\Photos"
```
不传参数时默认打开系统“图片”文件夹；没有图片时显示空状态与快捷入口。

**NativeAOT 发布（Windows x64 与 ARM64）**
```powershell
# Windows x64（本机已验证，产物约 19.4 MB）
dotnet publish src/Picasa.AwA.Desktop/Picasa.AwA.Desktop.csproj -c Release -r win-x64 -p:NativeAot=true -o artifacts/publish/win-x64-nativeaot
./artifacts/publish/win-x64-nativeaot/Picasa.AwA.exe "D:\Photos"

# Windows ARM64（交叉发布；需要 MSVC ARM64 build tools，GitHub Release 工作流会自动检查并安装）
dotnet publish src/Picasa.AwA.Desktop/Picasa.AwA.Desktop.csproj -c Release -r win-arm64 -p:NativeAot=true -o artifacts/publish/win-arm64-nativeaot
```
> 本机已验证 `win-arm64` 的托管编译与 NativeAOT 构建图，但本机 Visual Studio 未安装 `Microsoft.VisualStudio.Component.VC.Tools.ARM64`，无法在本机完成原生链接；`.github/workflows/release.yml` 在 `windows-latest` 上会检测并自动安装该组件后发布 `win-arm64` zip。

### Android（NativeAOT，arm64 与 x64 分开打包）
```powershell
# android-arm64：APK 仅包含 lib/arm64-v8a/libPicasa.AwA.Android.so
dotnet publish src/Picasa.AwA.Android/Picasa.AwA.Android.csproj -c Release -f net11.0-android -r android-arm64 `
  -p:AndroidPackageFormat=apk -o artifacts/publish/android-arm64
# 输出：artifacts/publish/android-arm64/Picasa.AwA-android-arm64-nativeaot.apk（约 8.8 MB）

# android-x64：APK 仅包含 lib/x86_64/libPicasa.AwA.Android.so
dotnet publish src/Picasa.AwA.Android/Picasa.AwA.Android.csproj -c Release -f net11.0-android -r android-x64 `
  -p:AndroidPackageFormat=apk -o artifacts/publish/android-x64
# 输出：artifacts/publish/android-x64/Picasa.AwA-android-x64-nativeaot.apk（约 9.3 MB）
```
- 需要 .NET 11 SDK、Android workload（`Microsoft.Android.Runtime.NativeAOT.37.android-arm64` / `.android-x64` 运行时包）与 Android SDK/NDK。
- 工程设置 `<TargetFramework>net11.0-android</TargetFramework>`、`<PublishAot>true</PublishAot>`、`<UseMonoRuntime>false</UseMonoRuntime>`；发布日志包含 `Generating native code`（ILC）。
- 已用 `aapt2 dump badging` 验证：`android-arm64` 的 `native-code` 只有 `arm64-v8a`，`android-x64` 只有 `x86_64`；两个 APK 均带 `mipmap-xxxhdpi/ic_launcher` 品牌图标，且不含 Mono 运行时或托管程序集。
- App 通过系统文件选择器（SAF）多选图片或选择文件夹，Content URI 经 `OpenReadAsync` 解码，无需存储权限。**尚未在真机/模拟器实测。**

### GitHub Releases（`.github/workflows/release.yml`）
- **自动触发**：推送形如 `v0.3.1` 的标签（`git tag v0.3.1 && git push origin v0.3.1`）时，自动测试并发布。
- **手动触发**：Actions → Release → Run workflow，可填写版本号；默认只生成 workflow artifacts，勾选 `publish_release` 才创建 `v<version>` 标签的 GitHub Release。
- **构建 Job（`windows-latest`，按架构矩阵并行）**：
  1. `Desktop NativeAOT (win-x64)` 与 `Desktop NativeAOT (win-arm64)`：安装 .NET 10 + 11；`win-x64` 运行 24 个测试；`win-arm64` 自动检测并安装 `Microsoft.VisualStudio.Component.VC.Tools.ARM64`；分别发布并打包 `Picasa.AwA-<version>-win-x64-nativeaot.zip`、`Picasa.AwA-<version>-win-arm64-nativeaot.zip`（含 exe、README、LICENSE）。
  2. `Android NativeAOT (android-arm64)` 与 `Android NativeAOT (android-x64)`：安装 .NET 10 + 11、Temurin JDK 17 与 Android workload，分别以 `-r android-arm64` / `-r android-x64` 发布 `Picasa.AwA-<version>-android-arm64-nativeaot.apk` 与 `Picasa.AwA-<version>-android-x64-nativeaot.apk`（每个 APK 只含一个 ABI）。
- **Release Job**：合并全部产物、生成 `SHA256SUMS.txt`，用 `softprops/action-gh-release` 创建 Release 并自动生成变更说明。
- **Android 发布签名（可选 secrets）**：`ANDROID_KEYSTORE_BASE64`、`ANDROID_KEYSTORE_PASSWORD`、`ANDROID_KEY_ALIAS`、`ANDROID_KEY_PASSWORD`。未配置时使用 .NET Android 默认调试签名，APK 文件名仍为 `-Signed.apk`；Release 说明会注明签名方式。
- 依赖 GitHub 托管 runner 上的 Android SDK/NDK；workflow 会打印 `ANDROID_HOME`、`JAVA_HOME`、已安装 NDK 列表，并显式传入 `AndroidSdkDirectory` / `JavaSdkDirectory`。

### 测试与无头预览
```powershell
dotnet test tests/Picasa.AwA.Tests/Picasa.AwA.Tests.csproj

# 生成测试素材并截图（可用 --light 切亮色、--viewer N 打开第 N 张、--info 打开信息面板、--gen-big 生成 24MP 测试图）
dotnet run --project tools/Picasa.AwA.Preview -- --gen C:\Temp\picasa-samples
dotnet run --project tools/Picasa.AwA.Preview -- --folder C:\Temp\picasa-samples --out artifacts/library-light.png --width 1440 --height 900 --light
```

## 内存优化说明

| 优化 | 说明 |
|---|---|
| 分级解码 | 打开时按预览预算（桌面 8 MP / 移动 3 MP）选择 2 的幂缩放，避免一开始就分配整幅 24–48 MP 像素；放大时再按完整预算（桌面 24 MP / 移动 8 MP）后台提升，并保留当前缩放/平移 |
| 零中间拷贝直写 Bitmap | `ImageCodecService.DecodeFrameToBitmapAsync` 使用 `ImageFrame.CopyPixels` 直接写入 `AwAUI.Graphics.Bitmap` 的非托管内存（BGRA 预乘），正常 8 位路径不再同时持有 `IDecodedImage` 与 `byte[]` 两份整帧；HDR/浮点/尺寸回退时才走 `IDecodedImage + ToFloats` 色调映射 |
| 旧图及时释放 | `StageController` 记录 Bitmap 所有权，被替换的已解码位图在下一帧替换 DisplayList 后（80ms 延迟）安全 `Dispose`，动画旧帧同理；共享缩略图不误释放 |
| 缩略图减负 | 直接解码到 Bitmap；网格 384px / 胶片带 192px；解码并发桌面 2 / 移动 1；内存 LRU 条目桌面 220 / 移动 80 |
| 动画预算 | 每帧直接解码成独立 Bitmap（桌面 4 MP / 移动 1.5 MP 上限），帧间延迟 20–30s 钳制，取消/陈旧帧立即 Dispose |

实测（`big-24mp.jpg`，6000×4000，1.06 MB，1200×800 查看器，无头软件渲染，120 帧）：

| 指标 | 优化前 | 优化后 | 变化 |
|---|---|---|---|
| 峰值工作集 | 343.9 MB | **134.2 MB** | **-61%** |
| 峰值私有内存 | 303.6 MB | **91.4 MB** | **-70%** |

> 数字为整个预览进程（含 .NET 运行时、无头软件渲染与 UI）的峰值；真实桌面 NativeAOT 应用的绝对值会不同，但主要整帧拷贝已消除。

## 格式支持与限制

| 格式族 | 扩展名示例 | 说明 |
|---|---|---|
| JPEG / Ultra HDR 增益图 | `.jpg` `.jpeg` `.jpe` `.jfif` | 8 位 SDR 直出；浮点/HDR 走色调映射回退 |
| PNG / APNG | `.png` `.apng` | 1–16 位、alpha、动画、HDR 标记 |
| WebP | `.webp` | 有损/无损/alpha/动画 |
| GIF | `.gif` | 动画、1 位 alpha |
| TIFF / BMP | `.tif` `.tiff` `.bmp` `.dib` | 多页、BigTIFF、多种压缩；BMP RLE/变体 |
| ICO / CUR | `.ico` `.cur` | 多尺寸切换 |
| QOI / Netpbm | `.qoi` `.pbm` `.pgm` `.ppm` `.pnm` `.pam` `.pfm` | 静态 / 16 位 / PFM 浮点 |
| JPEG 2000 / JBIG2 | `.jp2` `.j2k` `.jb2` `.jbig2` | Part 1 / 独立 `.jb2` 多页 |
| HEIC / HEIF | `.heic` `.heif` | 默认启用 `Sdcb.SimdCodecs.Heif`；仅 HEVC 静态图；无 alpha 辅助图/序列/HDR 增益图；HEVC 存在专利许可问题，可用 `-p:EnableHeif=false` 关闭 |

已知限制：
- **AVIF**：SimdCodecs 源码主干已有解码器，但 NuGet `2.1.0` 门面尚未包含，本版本未启用。
- **色彩/HDR**：尚未执行完整 ICC 色彩管理，按解码后的 RGB 数值显示并在信息面板提示；HDR 统一做 SDR 色调映射，不支持 HDR 输出。
- **超大图**：当前采用“预览/完整两级预算 + 2 的幂缩放 + 整幅解码”策略，尚未实现 512px 瓦片金字塔与窗口区域按需解码；超过完整预算（桌面 24 MP / 移动 8 MP）的图片在 100% 时仍会被降采样。
- 尚未实现：多选/范围选择、右键菜单、复制到剪贴板、回收站、幻灯片、拖放打开、双指捏合、WIC/Magick 可选扩展 Provider、面向 100 MP 级超大图的磁盘瓦片缓存。
- Android 完成了 NativeAOT 构建/发布验证（arm64 与 x64 分开打包，APK 仅含对应 ABI 的原生 `.so` 与启动图标），但 **尚未在真机或模拟器上运行验证**。
- Windows ARM64 已配置 NativeAOT 发布命令与 GitHub Actions 构建（自动补齐 MSVC ARM64 工具），本机因未安装 ARM64 工具链未产出本地 ARM64 exe。

## 第三方与许可提示

- AwAUI / AwA.Arc：MIT。
- Sdcb.SimdCodecs（含 HEIF/EXIF/ICC）：MIT；**HEVC/HEIC 编解码受专利约束**，MIT 不授予 HEVC 专利许可；若分发含 HEIC 的构建，请先评估专利义务或使用 `-p:EnableHeif=false`。
- 截图示例图由 `tools/Picasa.AwA.Preview/SampleImages.cs` 程序化生成；HEIC 测试图来自 Sdcb.SimdCodecs 公开测试素材（CC0），未随仓库分发。
