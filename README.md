# Picasa.AwA

一个 **AwAUI 纯 C# 代码优先**（`AwAUIUseMarkup=false`，重写 `Component.Build()`，产品 UI 不使用 `.awaui` / XAML / HTML；Browser 头仅保留最小 WebAssembly 启动壳 `wwwroot/index.html`）的看图软件。交互与视觉参考 Google Picasa：**图库缩略图网格 + 查看器深色/浅色舞台 + 底部缩略图预览带（filmstrip）+ 可折叠信息面板**，使用 AwA.Arc 主题、图标、Tooltip、Badge 与样式。

- **在线体验（浏览器 WebAssembly）**：<https://startewho.github.io/Picasa.AwA/>（GitHub Pages 项目主页）。新增 `src/Picasa.AwA.Browser`（`net10.0-browser` + `AwAUI.Browser.App`），与桌面/Android 共用同一套 `Picasa.AwA.App` UI 与解码器；图片完全在浏览器本地解码，不会上传到服务器。
- **NativeAOT 全覆盖（桌面与 Android）**：桌面（`net11.0`，**Windows x64/ARM64、Linux x64/ARM64、macOS arm64/x64**）与 Android（`net11.0-android`）均使用 CoreCLR NativeAOT；Windows 原生 exe 约 20 MB；Android 按 ABI 分开打包为 `android-arm64`（仅 `arm64-v8a`，约 8.8 MB）与 `android-x64`（仅 `x86_64`，约 9.3 MB），APK 内只含对应的原生 `libPicasa.AwA.Android.so`。
- **iOS**：新增 `src/Picasa.AwA.iOS`（`net10.0-ios26.0` + `AwAUI.iOS.App`，Metal GPU 渲染），使用 .NET iOS Release AOT；CI 同时验证模拟器 `.app` 与设备 `.app` 并打包未签名 `.ipa`。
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

| 浏览器 WASM · 图库（GitHub Pages `/Picasa.AwA/` 子路径） | 浏览器 WASM · HEIC 信息面板 |
|---|---|
| ![wasm library](./docs/screenshots/wasm-library.png) | ![wasm heic info](./docs/screenshots/wasm-heic-info.png) |

浏览器 WASM 移动端查看器（390×844 @2x）：

![wasm mobile viewer](./docs/screenshots/wasm-mobile-viewer.png)

真实桌面窗口（无系统标题栏；顶部即自定义标题栏，右侧为亮暗切换、选择文件、最小化、最大化、关闭）：

![desktop custom titlebar](./docs/screenshots/desktop-custom-titlebar.png)

> 前六张截图由 `tools/Picasa.AwA.Preview` 在 `AwAUI.Headless` + 软件渲染后端中确定性渲染生成（无头环境没有 `HostWindow`，因此不含窗口三键）；最后一张为实际运行中的 Windows 桌面窗口。三张浏览器截图由 Edge headless 打开发布产物在 `/Picasa.AwA/` 子路径实测生成。

## 功能

### 图库
- 左侧栏：最近查看、收藏、当前文件夹、常用位置（图片 / 桌面 / 下载）；窄屏变为抽屉。
- 扫描当前文件夹（跳过隐藏/系统文件、最多 20,000 项），后台 4 并发读头；损坏文件保留为“损坏”条目。
- 虚拟化缩略图网格：按日期分组（今天 / 昨天 / 具体日期 / 更早），只实例化可见行；支持按日期、名称、大小、格式排序。
- 搜索文件名实时过滤；缩略图大小切换；点击选择 + 底部“查看”条，或双击直接进入查看器。
- 缩略图：内存 LRU（桌面 220 / 移动 80）+ 磁盘缓存（`Platform.Paths.Cache/thumbs`）；网格 384px / 胶片带 192px；优先嵌入预览，其次按 2 的幂缩放直接解码到 Bitmap，解码并发受控（桌面 2 / 移动 1）。

### 查看器
- 深色/浅色自绘 `DrawingSurface` 舞台：滚轮锚点缩放、拖拽平移、**双指捏合缩放（两指同时平移）**、**松手惯性平移**、双击或缩放读数 chip 点击切换适应/100%、Fit/1:1/± 按钮。
- **右键菜单**：图库缩略图、底部预览带、查看器舞台/背景与空状态均支持右键菜单（`Esc` 或点击空白关闭），菜单随指针定位并自动钳制在窗口内；动作包括查看、幻灯片播放、复制图片、复制文件/路径、收藏、移到回收站/从列表移除与打开文件夹等。
- **剪贴板**：`复制图片` 将解码后的 RGBA 位图经 `Platform.Clipboard.SetImageAsync` 写入系统剪贴板（键盘 `Ctrl+C`）；桌面端 `复制文件` 写入文件列表，平台不支持文件格式时回退复制路径。
- **删除 / 回收站**：桌面端 `Delete` 或菜单将真实文件移入系统回收站——Windows 调用 `SHFileOperationW(FOF_ALLOWUNDO)`，macOS 移入 `~/.Trash`，Linux 按 freedesktop Trash 规范写入 `Trash/files` 与 `.trashinfo`；Android/iOS/浏览器没有可回收集的文件时仅从当前列表移除并提示，绝不删除源文件。删除当前图片后自动切到下一张/上一张或返回图库，并从收藏/最近查看中清理记录。
- **幻灯片播放**：查看器顶栏、图库选择条、右键菜单或 `F5` 开始；播放时隐藏常规工具栏/胶片带/信息栏，底部悬浮控制条提供上一张、暂停/继续、下一张、2/3/5/10 秒间隔切换与退出；`Esc` 退出、`Space` 暂停；到末尾自动循环，图片加载期间自动等待。
- **拖放打开**：向窗口拖入图片文件或文件夹时显示全屏虚线投放提示；单张图片直接进入查看器、多张图片与文件夹进入图库。桌面端支持文件列表/`file://` URI/路径文本；浏览器端除普通文件拖放外，通过 `wwwroot/picasa-browser.js` 的 window capture `drop` 监听与 `webkitGetAsEntry` 递归读取拖入目录并复用 `BrowserFolderPicker` 句柄管线（`BrowserFileBridge.TakeDroppedAsync`）。
- **流畅滚轮缩放**：解码时后台预构建 2× 盒式降采样的显示位图金字塔，缩放时按屏幕设备尺寸选择最接近的层级并以 level-0 双线性绘制，避免 AwAUI 在 UI 线程跨 mip 层级时扫描整张位图造成的卡顿；滚轮输入累积到目标变换并随帧以 60 ms 指数缓动平滑过渡（高刷新率滚轮/触控板自动合并）。
- **自适应清晰度**：打开大图时先加载预览分辨率并提示“放大时自动提升清晰度”；放大到超过当前位图物理分辨率 1.15 倍时，后台自动提升到完整级别（受 24 MP / 8 MP 预算约束），并复用预览位图金字塔作为低层级、按解码比例补偿变换，保持当前缩放、百分比读数与屏幕画面大小不跳动。缩放百分比按原图源像素计算（预览与完整位图一致）。
- 底部预览带：完全自绘 + 虚拟化，滚轮横向滚动、拖拽滚动（>5px 视为拖动，不误选）、点击切换当前图片；当前项自动居中；状态点区分动图 / 多页 / HDR / 损坏；颜色随主题切换。
- 顶部栏：返回图库、文件名/位置/序号、缩放工具、收藏、信息面板、胶片带开关、动图播放/暂停、亮暗主题切换；桌面端右侧为自定义最小化/最大化(还原)/关闭按钮。
- 信息面板：Arc Badge + 文件、图像（尺寸/位深/通道/透明/DPI/帧或页数）、色彩（原色/传递函数/HDR/ICC）、EXIF 拍摄信息。
- 动画：GIF、APNG、动画 WebP 自动播放，`Space` 或按钮暂停/继续；每帧直接解码为独立 Bitmap，旧帧在 80ms 后安全释放，预算桌面 4 MP / 移动 1.5 MP。
- 多页/多尺寸：TIFF / JBIG2 分页、ICO / CUR 多尺寸；舞台底部分页器可切页，页也会按需提升清晰度。
- 错误处理：损坏或超限时显示错误卡片与“重试 / 下一张”，不崩溃。
- 桌面快捷键：`←/→` 上一张/下一张，`Home/End` 首尾，`Esc` 关闭菜单/退出幻灯片/返回，`0` 适应，`1` 实际像素，`+/-` 缩放，`Space` 播放/暂停动画或幻灯片，`F` 胶片带，`I` 信息面板，`F5` 开始/退出幻灯片，`Ctrl+C` 复制图片，`Delete` 移到回收站/从列表移除，`Ctrl+O` 打开文件夹。
- 手机/触控：双指捏合缩放，单指拖拽与松手惯性平移；桌面右键菜单提供复制、收藏、删除与幻灯片入口，手机可从查看器顶栏/图库选择条启动幻灯片；点按缩放读数 chip 切换适应/100%；侧栏与信息面板为覆盖抽屉；安全区留白。

### 浏览器版本（WASM）
- 通过 `AwAUI.Browser.App` 的 `BrowserAppBuilder` 启动，支持两种本地打开方式：
  - **打开文件夹**：`BrowserFolderPicker` 通过 `<input type="file" webkitdirectory multiple>` 做“文件夹上传”选择目录，递归取得子文件夹内全部文件（`webkitRelativePath`），在共享 `AppStore` 中按 `FormatCatalog` 过滤图片并映射为 `LibrarySource.Folder` 图库（文件夹名为标题，信息面板“位置”显示 `album/sub/xxx` 相对路径）。`<input webkitdirectory>` 在浏览器中只读取本地文件引用，不发起网络上传。
  - **选择图片文件**：使用浏览器 `Platform.Files`（`<input type=file>`）多选本地图片。
  - **拖放打开**：拖入普通图片文件由 AwAUI 浏览器拖放目标转为 `BrowserStorageFile`；拖入文件夹由 `picasa-browser.js` 捕获 `drop` 并用 `webkitGetAsEntry()` 递归读取全部文件，经 `takeDroppedFiles` 交回 `AppStore` 按文件夹加载。浏览器内的右键菜单、`Ctrl+C` 复制图片（`navigator.clipboard.write`）、幻灯片播放与触控板/触屏捏合缩放同样可用；浏览器没有本地路径，因此不显示“移到回收站/复制文件”。
  - 两种方式都没有真实本地路径，选中文件在 JS 侧保留 `File` 句柄，解码时经 `OpenReadAsync` 按需读入 WASM 内存并交给共享 `ImageCodecService`，格式支持与桌面一致。
- 已在 Edge headless 实测：
  - 14 个单文件样本（JPEG、PNG、WebP、TIFF 单页与 3 页、QOI、BMP、Netpbm PGM、GIF 动图、HEIC、24 MP JPEG、损坏 JPEG 错误卡片）；
  - **文件夹上传**：选择含子目录的 `album` 文件夹（`01-sunset.jpg`、`07-lagoon.jpg`、`sub/03-forest.png`、`sub/10-broken.jpg`、`sub/13-mangrove.heic` 及应被忽略的 `readme.txt`），正确加载 5 张图片、忽略非图片文件，子目录 HEIC 可打开并在信息面板显示 `album/sub/13-mangrove.heic`；
  - 亮/暗主题切换、信息面板、胶片带、键盘导航、会话内收藏/最近查看与 `?renderer=software` 软件渲染回退均正常，控制台 0 错误。
- 浏览器端通过 `BrowserFileBridge`（共享 App 定义的静态钩子）注册 JS 文件夹选择器；`wwwroot/picasa-browser.js` 导出 `pickFolder` / `readFile`，C# 侧 `BrowserFolderPicker` 用 `JSImport` 调用（需 `AllowUnsafeBlocks=true`，单文件上限 256 MB）。不支持 `webkitdirectory` 的浏览器会自动降级为普通多选文件（相对路径回退为文件名）。浏览器不渲染桌面窗口三键，自定义标题栏退化为普通顶栏。
- 浏览器端跳过磁盘缩略图缓存与 `lists.txt` 持久化（关闭页面后最近/收藏/主题记录不保留，侧栏有提示）；收藏与最近查看在当前页面会话内按临时 item id 正常工作（文件夹图片使用 `folder:<folder>/<relativePath>` 稳定 id，会话内重新选择同一文件夹仍可命中收藏）；缩略图 LRU 64 条、单并发解码，打开图片沿用移动端 3 MP 预览 / 8 MP 完整预算。
- `wwwroot/index.html` 内联启动脚本只负责加载 WebAssembly 运行时并在启动完成后移除加载遮罩；全部 UI 仍由 AwAUI 在 `<canvas id="app">` 上绘制。内嵌 Noto Sans 拉丁字体，中文字形在首次缺字时按需加载 `fonts/NotoSansSC-Regular.otf`（GB2312 常用字 + UI 用字子集，OFL 许可，见 `fonts/OFL.txt`）。
- 所有静态资源使用相对路径，可直接部署到 GitHub Pages 项目子路径 `/Picasa.AwA/`；`wwwroot/.nojekyll` 防止下划线目录（`_framework` / `_content`）被 Jekyll 忽略。

### 自定义标题栏与主题
- `WindowOptions.Decorations = WindowDecorations.ExtendClientArea`，`MinWidth=360`、`MinHeight=480`、圆角 Round。
- 顶栏根元素 `data-window-region="caption"` 负责拖动、双击最大化/还原、右键系统菜单和贴边；搜索框显式 `client`；交互控件自动解析为 client；三键分别标记 `minimize` / `maximize` / `close`，最大化状态监听 `StateChanged` 切换图标。
- 主题偏好写入应用数据 `lists.txt`（`THEME\tlight|dark`）；启动时恢复并同步 `ArcTheme`、根 CSS 类 `theme-light`、舞台背景与窗口 `Theme`。
- 程序图标：`AppIcon` 程序化绘制蓝紫圆角照片图标（最大 1024px）；`tools/Picasa.AwA.Preview --gen-icons <dir>` 生成 16–1024 多尺寸 PNG 与 `app.ico`。Windows 桌面通过 `ApplicationIcon` 嵌入（条件限定 Windows），Android 使用 `mipmap-xxxhdpi` 启动图标，iOS 使用 `Assets.xcassets/AppIcon.appiconset`，macOS 由发布脚本从 `assets/app-icon-1024.png` 生成 `.icns`。
- 跨平台窗口细节：Linux 启用 `UseClientSideWindowDecorations()`，让自定义顶栏作为 CSD；macOS `ExtendClientArea` 保留原生红绿灯，`TitleBarInset` 监听 `Window.TitleBarInsets` 为品牌区域留出左侧安全间距；窗口三键在 Windows/Linux 渲染，macOS 使用系统原生按钮。
- 界面细节：侧栏底部“打开文件夹 / 选择图片文件”左对齐；打开文件入口统一使用 `FileImage` 图标；查看器底部预览带开关使用 `Rows2`（上下结构）图标。
- 平台文件操作降级：回收站仅对桌面真实路径生效（`RecycleBin`，使用手动 `Marshal` 缓冲区调用 Win32 `SHFileOperationW`，NativeAOT 安全）；SAF/content URI 与浏览器文件只移除列表记录；复制图片在平台不支持 `ClipboardFormats.Image` 时回退复制路径文本并 Toast 提示。

## 工程结构

```text
Picasa.AwA.slnx
├─ src/Picasa.AwA.Core        领域模型、格式目录、ViewportMath、格式化（无 UI / 解码依赖）
├─ src/Picasa.AwA.Imaging     SimdCodecs 适配、直接 Bitmap 解码、缩略图、动画、元数据、HDR 回退
├─ src/Picasa.AwA.App         纯 C# 组件、AppStore、StageController、Filmstrip、WindowControls、主题、缩略图服务
├─ src/Picasa.AwA.Desktop     AwAUI.Desktop.App 入口（net11.0），NativeAOT 发布目标
├─ src/Picasa.AwA.Android     AwAUI.Android.App 入口（net11.0-android），NativeAOT 发布目标
├─ src/Picasa.AwA.Browser     AwAUI.Browser.App 入口（net10.0-browser）+ wwwroot 启动壳/字体，GitHub Pages 静态站点
├─ src/Picasa.AwA.iOS         AwAUI.iOS.App 入口（net10.0-ios26.0）+ Info.plist + AppIcon 资源目录
├─ tests/Picasa.AwA.Tests     xUnit：Core / Imaging / 无头 UI 集成（33 个测试，含菜单/剪贴板/删除/幻灯片/拖放/捏合/惯性）
├─ tools/Picasa.AwA.Preview   无头截图（`--light` 亮色）、素材与图标生成工具
├─ tools/ci/                  Linux/macOS/iOS 发布打包脚本（供 Release 与 CI 共用）
├─ tools/browser-smoke.mjs    Browser WASM 文件夹上传与图库冒烟测试（CI 使用）
└─ assets/                    app.ico、app-icon.png、app-icon-1024.png 等（由 --gen-icons 生成）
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

**Linux / macOS NativeAOT 发布**
```bash
# Linux（需 clang、zlib 开发包；产物为 Picasa.AwA 可执行文件）
dotnet publish src/Picasa.AwA.Desktop/Picasa.AwA.Desktop.csproj -c Release -r linux-x64 -p:NativeAot=true -o out/desktop
dotnet publish src/Picasa.AwA.Desktop/Picasa.AwA.Desktop.csproj -c Release -r linux-arm64 -p:NativeAot=true -o out/desktop
bash tools/ci/package-linux.sh 0.0.0-dev linux-x64 out/desktop out

# macOS（需 Xcode Command Line Tools；生成 .app 应用包并 ad-hoc 签名）
dotnet publish src/Picasa.AwA.Desktop/Picasa.AwA.Desktop.csproj -c Release -r osx-arm64 -p:NativeAot=true -o out/desktop
dotnet publish src/Picasa.AwA.Desktop/Picasa.AwA.Desktop.csproj -c Release -r osx-x64 -p:NativeAot=true -o out/desktop
bash tools/ci/package-macos.sh 0.0.0-dev osx-arm64 out/desktop out
```
- Linux 产物打包为 `Picasa.AwA-<version>-<rid>-nativeaot.tar.gz`，包含可执行文件、README、LICENSE、`.desktop` 文件与图标；需要 X11/Wayland 桌面环境，无显示环境可用 `--software` 或配合 Xvfb。
- macOS 产物打包为 `Picasa.AwA-<version>-<rid>-nativeaot.zip`，包含 `Picasa.AwA.app`、README、LICENSE；`.app` 使用 `assets/app-icon-1024.png` 生成 `.icns`，Info.plist 写入版本与 `NSHighResolutionCapable`，并执行 ad-hoc `codesign`（未公证）。
- 桌面端新增 `--smoke-test` 参数：启动后约 1.2 秒自动关闭窗口并返回 0，用于 CI 冒烟验证（Windows 与 Linux/Xvfb 已配置，macOS 通过测试矩阵覆盖无头 UI 测试）。

### iOS（.NET iOS，未签名 IPA）
```bash
# 在 macOS + Xcode 上执行；需要 dotnet workload install ios
# 1) 验证模拟器构建（无需签名）
dotnet build src/Picasa.AwA.iOS/Picasa.AwA.iOS.csproj -c Release -f net10.0-ios26.0 -r iossimulator-arm64 -p:EnableCodeSigning=false

# 2) 发布设备 .app（未签名）并打包 .ipa
dotnet publish src/Picasa.AwA.iOS/Picasa.AwA.iOS.csproj -c Release -f net10.0-ios26.0 -r ios-arm64 \
  -p:EnableCodeSigning=false -p:ArchiveOnBuild=false -o out/ios
bash tools/ci/package-ios.sh 0.0.0-dev out/ios/Picasa.AwA.iOS.app out
```
- 工程：`net10.0-ios26.0`（匹配 `AwAUI.iOS.App 0.3.10` 资产）、`SupportedOSPlatformVersion=15.0`、Bundle ID `com.picasaawa.viewer`，`Info.plist` 配置 `AwAUISceneDelegate`、横竖屏与 iPad 支持，`Assets.xcassets/AppIcon.appiconset` 提供完整 iPhone/iPad 图标集。
- 使用 `.NET iOS Release AOT`（Mono full AOT），并非 CoreCLR NativeAOT；未包含 Apple 签名证书，发布产物为 `Picasa.AwA-<version>-ios-arm64-unsigned.ipa`，需自行签名或通过 AltStore/Sideloadly 等侧载。尚未在真机/模拟器上实际运行验证。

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

### 浏览器（WebAssembly，GitHub Pages）
```powershell
# 发布 Release WebAssembly 静态站点（产物 Web 根目录：artifacts/publish/browser-wasm/wwwroot）
dotnet publish src/Picasa.AwA.Browser/Picasa.AwA.Browser.csproj -c Release -o artifacts/publish/browser-wasm

# 本地用任意静态文件服务器托管 wwwroot；例如：
# python -m http.server 8080 --directory artifacts/publish/browser-wasm/wwwroot
# 打开 http://localhost:8080/ （可加 ?renderer=software 强制软件渲染）
```
- 产物 `wwwroot` 约 28 MB（包含 `.br` / `.gz` 预压缩文件；去除预压缩文件后约 15 MB，其中中文字体子集约 2.8 MB），包含 `index.html`、`picasa-browser.js`、`favicon.png`、`.nojekyll`、`_framework/`、`_content/`、`fonts/`。
- 相对路径设计支持部署到任意子路径；GitHub Pages 项目主页地址为 <https://startewho.github.io/Picasa.AwA/>。
- 默认不启用 WASM AOT（与 AwAUI 官方 Browser 模板一致，避免依赖 `wasm-tools-net10` 工作负载）；Release 发布输出无优化警告属预期。

### GitHub Releases（`.github/workflows/release.yml`）
- **自动触发**：推送形如 `v0.3.1` 的标签（`git tag v0.3.1 && git push origin v0.3.1`）时，自动测试并发布。
- **手动触发**：Actions → Release → Run workflow，可填写版本号；默认只生成 workflow artifacts，勾选 `publish_release` 才创建 `v<version>` 标签的 GitHub Release。
- **构建 Job**：
  1. `Desktop NativeAOT (win-x64 / win-arm64)`（`windows-latest`）：安装 .NET 10 + 11；`win-x64` 运行 33 个测试并执行 `--smoke-test`；`win-arm64` 自动检测并安装 `Microsoft.VisualStudio.Component.VC.Tools.ARM64`；产出 `Picasa.AwA-<version>-win-x64-nativeaot.zip`、`Picasa.AwA-<version>-win-arm64-nativeaot.zip`。
  2. `Desktop NativeAOT (Linux linux-x64 / linux-arm64)`（`ubuntu-latest` / `ubuntu-24.04-arm`）：安装 clang、zlib 与 Xvfb 依赖，发布后以 Xvfb + `--software --smoke-test` 做启动冒烟，再由 `tools/ci/package-linux.sh` 打包 `Picasa.AwA-<version>-linux-<rid>-nativeaot.tar.gz`。
  3. `Desktop NativeAOT (macOS osx-arm64 / osx-x64)`（`macos-15` / `macos-15-intel`）：发布 NativeAOT，由 `tools/ci/package-macos.sh` 生成 `.icns`、`Info.plist`、ad-hoc 签名并打包 `Picasa.AwA-<version>-osx-<rid>-nativeaot.zip`。
  4. `Android NativeAOT (android-arm64 / android-x64)`（`windows-latest`）：安装 .NET 10 + 11、Temurin JDK 21 与 Android workload，分别发布 `Picasa.AwA-<version>-android-<rid>-nativeaot.apk`（每个 APK 只含一个 ABI）。
  5. `iOS`（`macos-26`）：安装 .NET iOS workload，构建 `iossimulator-arm64` 验证模拟器 `.app`，发布未签名 `ios-arm64` 设备 `.app`，由 `tools/ci/package-ios.sh` 打包 `Picasa.AwA-<version>-ios-arm64-unsigned.ipa`。
  6. `Browser WebAssembly`（`ubuntu-latest`）：发布并打包 `Picasa.AwA-<version>-web-wasm.zip`。
- **Release Job**：合并全部产物、生成 `SHA256SUMS.txt`，用 `softprops/action-gh-release` 创建 Release 并自动生成变更说明（Windows、Linux、macOS、Android、iOS、Web WASM 包与在线地址）。

### CI（`.github/workflows/ci.yml`）
- 触发：push 到 `master` / `main`、Pull Request、手动 `workflow_dispatch`；concurrency 按分支取消旧运行。
- `Tests` 矩阵：`windows-latest`、`ubuntu-latest`（安装 DejaVu + 文泉驿微米黑字体）、`macos-15` 上执行 24 个 xUnit 测试（覆盖 Core / Imaging / 无头 UI 集成）。
- `Desktop build (Windows/Linux/macOS)` 矩阵：6 个 RID 全部构建 NativeAOT；Windows `win-x64` 与 Linux 两个架构运行 `--smoke-test`，Linux/macOS 同时验证打包脚本与产物结构。
- `Android build`：一次安装 Android workload 后依次发布 `android-arm64` 与 `android-x64` 并校验 `*-Signed.apk`。
- `iOS build`：在 `macos-26` 上构建模拟器 `.app`、发布未签名设备 `.app` 并生成 `.ipa` 校验产物。
- `Browser WebAssembly + smoke`：发布 WASM 后通过 `tools/browser-smoke.mjs` 在真实 Chromium headless 中打开 `/Picasa.AwA/` 子路径、点击“打开文件夹”上传目录并断言图库出现 `album` 与图片条目，同时检查控制台 0 错误。
- **Android 发布签名（可选 secrets）**：`ANDROID_KEYSTORE_BASE64`、`ANDROID_KEYSTORE_PASSWORD`、`ANDROID_KEY_ALIAS`、`ANDROID_KEY_PASSWORD`。未配置时使用 .NET Android 默认调试签名，APK 文件名仍为 `-Signed.apk`；Release 说明会注明签名方式。
- 依赖 GitHub 托管 runner 上的 Android SDK/NDK；workflow 会打印 `ANDROID_HOME`、`JAVA_HOME`、已安装 NDK 列表，并显式传入 `AndroidSdkDirectory` / `JavaSdkDirectory`。

### GitHub Pages（`.github/workflows/pages.yml`）
- 触发：推送到 `master` / `main` 分支，或手动 Actions → GitHub Pages → Run workflow。
- 流程：`dotnet publish src/Picasa.AwA.Browser -c Release -o out/browser` → 校验 `wwwroot` 关键文件 → `actions/configure-pages@v5` → `actions/upload-pages-artifact@v3`（`out/browser/wwwroot`）→ `actions/deploy-pages@v4`；权限为 `contents: read`、`pages: write`、`id-token: write`。
- 仓库需在 **Settings → Pages → Build and deployment → Source** 选择 **GitHub Actions**（`configure-pages` 的自动启用 `enablement` 需要额外 PAT，默认 `GITHUB_TOKEN` 无权限）。访问 <https://startewho.github.io/Picasa.AwA/>，部署在 `/Picasa.AwA/` 子路径。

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
| 旧图及时释放 | `StageController` 记录 Bitmap 所有权，被替换的已解码位图及其显示金字塔层级在下一帧替换 DisplayList 后（80ms 延迟）安全 `Dispose`，动画旧帧同理；共享缩略图不误释放；清晰度提升时旧预览位图直接复用为新位图的低层级而不重复构建 |
| 显示位图金字塔 | 解码后台线程用快速 2×2 盒式滤波构建到 64px 的降采样层级（约占位图内存 1/3），缩放时直接选层绘制避免 UI 线程临时 mip 生成；同时修正缩放百分比的源像素语义与细节切换时的画面跳动 |
| 缩略图减负 | 直接解码到 Bitmap；网格 384px / 胶片带 192px；解码并发桌面 2 / 移动与浏览器 1；内存 LRU 条目桌面 220 / 移动 80 / 浏览器 64 |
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
- **浏览器版本限制**：浏览器不能访问任意本地磁盘路径；文件夹浏览通过浏览器安全的“文件夹上传”选择器（`<input webkitdirectory>`）一次性读取所选目录及其子目录，无法像桌面那样记住/自动恢复上次文件夹、监听磁盘变化或直接打开任意路径（File System Access API 目录句柄未接入）。受 AwAUI 浏览器存储与自定义读取上限限制，单个文件上限 256 MB，且每次读取/解码会完整读入浏览器内存（WASM 32 位地址空间）；关闭页面后收藏/最近/主题不持久化（会话内收藏与最近查看正常）；WebDAV/本地文件 URL 等未支持。首次加载与中文字体按需下载需联网（或自托管 `wwwroot`）；真实 Firefox/Safari/移动端真机与 WASM AOT 仍待进一步验证（本机用 Edge headless 验证了 Chromium 内核、文件夹上传、子路径部署与软件渲染 fallback）。
- 尚未实现：多选/范围选择、右键菜单、复制到剪贴板、回收站、幻灯片、拖放打开、双指捏合、WIC/Magick 可选扩展 Provider、面向 100 MP 级超大图的磁盘瓦片缓存。
- Android 完成了 NativeAOT 构建/发布验证（arm64 与 x64 分开打包，APK 仅含对应 ABI 的原生 `.so` 与启动图标），但 **尚未在真机或模拟器上运行验证**。
- Windows ARM64 已配置 NativeAOT 发布命令与 GitHub Actions 构建（自动补齐 MSVC ARM64 工具），本机因未安装 ARM64 工具链未产出本地 ARM64 exe。
- **Linux / macOS / iOS**：已配置 NativeAOT（iOS 为 .NET iOS Release AOT）发布、打包脚本与 CI 全平台构建/测试；本机为 Windows，Linux/macOS 原生链接与运行、iOS 模拟器/设备构建均交由 GitHub Actions CI 在对应 runner 上验证。macOS `.app` 为 ad-hoc 签名且未公证，需右键打开或移除 quarantine；iOS `.ipa` 未签名且尚未真机验证。

## 第三方与许可提示

- AwAUI / AwA.Arc：MIT。
- Sdcb.SimdCodecs（含 HEIF/EXIF/ICC）：MIT；**HEVC/HEIC 编解码受专利约束**，MIT 不授予 HEVC 专利许可；若分发含 HEIC 的构建，请先评估专利义务或使用 `-p:EnableHeif=false`。
- 浏览器版本中文字体子集基于 Noto Sans CJK SC（SIL Open Font License 1.1），许可文件位于 `src/Picasa.AwA.Browser/wwwroot/fonts/OFL.txt`；字体由 `fontTools` 按 GB2312 常用字与界面文字裁剪。
- 截图示例图由 `tools/Picasa.AwA.Preview/SampleImages.cs` 程序化生成；HEIC 测试图来自 Sdcb.SimdCodecs 公开测试素材（CC0），未随仓库分发。
