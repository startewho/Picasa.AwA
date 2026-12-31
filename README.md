# Picasa.AwA

一个 **AwAUI 纯 C# 代码优先**的看图软件（`AwAUIUseMarkup=false`，全部 UI 通过重写 `Component.Build()` 构建；浏览器端仅保留最小 WebAssembly 启动壳）。交互参考 Google Picasa：**图库缩略图网格 + 查看器舞台 + 底部缩略图胶片带 + 信息面板**，使用 AwA.Arc 主题与组件库。

- 在线体验（Browser WebAssembly / GitHub Pages）：<https://startewho.github.io/Picasa.AwA/>
- 桌面平台：Windows x64 / ARM64、Linux x64 / ARM64（CoreCLR NativeAOT）
- 移动平台：Android arm64 / x64（NativeAOT，按 ABI 分开打包）
- 浏览器：WebAssembly，本地解码，不上传图片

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

| 浏览器 WASM · 图库（`/Picasa.AwA/`） | 浏览器 WASM · HEIC 信息面板 |
|---|---|
| ![wasm library](./docs/screenshots/wasm-library.png) | ![wasm heic info](./docs/screenshots/wasm-heic-info.png) |

浏览器 WASM 移动端查看器（390×844 @2x）：

![wasm mobile viewer](./docs/screenshots/wasm-mobile-viewer.png)

真实桌面窗口（自定义标题栏；右侧为亮暗切换、选择文件与最小化/最大化/关闭）：

![desktop custom titlebar](./docs/screenshots/desktop-custom-titlebar.png)

设置窗口设计稿：[文件关联](./docs/design/settings-window/file-associations.png) · [外部程序](./docs/design/settings-window/external-apps.png) · [添加程序弹窗](./docs/design/settings-window/add-app-dialog.png)

## 功能

### 图库
- 左侧栏：最近查看、收藏、当前文件夹、常用位置（图片 / 桌面 / 下载）；窄屏变为抽屉。
- 扫描当前文件夹（设置 → 浏览可开启“查看子文件夹”）；后台多线程读取图片头信息；损坏文件保留为“损坏”条目。
- **默认文件名顺序与资源管理器一致**：缩略图网格、底部胶片带及查看器上一张/下一张默认按文件名升序自然排列（数字按数值比较，`photo2.jpg` 在 `photo10.jpg` 前；Windows 下直接使用资源管理器同款 `StrCmpLogicalW` 逻辑排序，忽略大小写）；可切换日期（日期分组）、名称、大小、格式排序，支持文件名实时搜索与缩略图大小切换。
- **单击/轻点缩略图直接进入查看器**；打开文件夹并确认后自动浏览第一张图片。
- **桌面打开文件**：双击关联文件、命令行传文件或拖入单张图片时，目标图片先立即显示，再在后台按文件名顺序分批补全所在文件夹（包含子文件夹时按设置）的其余可查看图片并保持打开的那一张选中，无需等待整目录遍历完成即可查看和前后翻动。
- **缩略图与内存控制**：缩略图内存 LRU 按字节限制（桌面 32 MB / 移动 16 MB / 浏览器 8 MB）并配合磁盘缓存、嵌入预览优先、解码并发受控；网格可见单元与胶片带使用安全引用计数，滚出视野的缩略图会释放并在缓存淘汰时立即 `Dispose`；进入查看器时立即清空网格缩略图缓存，稳定态只保留胶片带附近少量缩略图。磁盘缓存直接流式读入 `Bitmap`，不再整文件读成 `byte[]`。
- **快速预览与稳定态内存优化**：主图解码串行化，快速切换到下一张时取消前一张任务；高 DPI 首屏先提升到视口预览档，只有继续放大时才解码 24 MP 完整细节；清晰度升级后释放旧预览。显示金字塔改为**深度缩小时按需后台构建**（适应窗口 / 100% 常规浏览只保留底图，缩小超过 2× 才构建密集层级），并收紧 AwAUI 渲染器缓存预算（GPU 图片 24 MB / 图层 8 MB、软件 mip 16 MB / 字形 4 MB）。
- **冷启动**：内嵌预渲染窗口图标；设置加载与首次目录枚举/单图首帧解码在窗口创建期间并行启动，并在首帧前应用已完成结果；语言/文化数据在后台预热，避免文化初始化阻塞首帧。
- **多语言**：基于 AwAUI 官方本地化管线（`AwAUI.Localization` + `AwAUI.Localization.Json` 嵌入 JSON 资源）支持简体中文与 English；设置 → 通用 → 界面语言可即时切换全部界面、菜单、提示与信息面板，并持久化到 `settings.ini` 的 `[General] language`。

### 查看器
- 自绘 `DrawingSurface` 舞台：滚轮锚点平滑缩放、拖拽平移、双指捏合缩放与平移、松手惯性平移、双击或点击缩放读数切换“适应 / 100%”，支持 Fit / 1:1 / ± 按钮。
- **切换图片动画**：上一张/下一张时旧图滑出淡出、新图反向滑入淡入（260ms 缓出）；解码期间保持旧图显示不闪黑；打开首图淡入并轻微缩放落位。
- **滑动切换**：图片处于适应模式时，单指左右滑动切换上一张/下一张；左右导航按钮与整条竖向边缘区域均可点击切换。
- **桌面鼠标**：鼠标后退键（X1）按层级返回（关闭菜单/退出幻灯片/查看器返回图库）；经典滚动条统一为细滑块与透明轨道。
- **设置窗口（桌面）**：独立、非模态、单实例窗口，归属主窗口；全部用 AwA.Arc 组件实现：
  - **文件关联（Windows）**：按格式（14 组、35 个扩展名）开关关联，支持全部关联/取消全部、打开系统默认应用设置；写入当前用户注册表，无需管理员权限。
  - **用其他软件打开**：维护多个外部程序（添加/编辑/删除、浏览程序路径、参数模板 `{file}`）；图片右键菜单显示“用 <名称> 打开”。
  - **浏览**：“查看子文件夹”开关，桌面/Android SAF/浏览器读取文件夹与拖放时统一生效，持久化到应用设置；**预览分辨率上限**可选自动（桌面 8 MP / 移动 6 MP）或 4/8/12/16/24 MP，持久化到 `settings.ini`。
  - **通用**：**界面语言**（中文 / English）即时切换并持久化到 `settings.ini`。
  - **INI 配置**：应用数据目录下使用 `settings.ini`（`[General]` / `[Favorites]` / `[Recent]` / `[ExternalApps]`），旧版 `lists.txt` 首次启动自动迁移并转为 INI；解析器纯手写且不依赖反射，兼容 NativeAOT。
- **底部胶片带**：完全自绘 + 虚拟化，滚轮横向滚动、拖拽滚动、松手惯性滑动、点击切换；当前项居中平滑滚动；状态点区分动图 / 多页 / HDR / 损坏。鼠标位于底部预览带时，垂直滚轮切换上一张/下一张（向下下一张、向上一张），横向滚轮/触控板仍平移预览带。
- **幻灯片播放**：`F5` 或按钮启动，支持上一张/下一张、暂停、2/3/5/10 秒间隔循环；播放时隐藏常规工具栏与胶片带。
- **图片操作**：右键菜单（查看、复制图片、提取二维码、复制文件/路径、收藏、删除、幻灯片等）、剪贴板复制、桌面移到回收站/Android/浏览器安全移除、收藏与最近查看（桌面持久化）。
- **提取二维码**：查看器顶栏扫码按钮、图片右键菜单“提取二维码”或 `Ctrl+Shift+Q` 可从当前/选中图片中提取二维码内容；自动识别正向/反色与单张/多张二维码，小码在预览分辨率未命中时自动以完整分辨率重试；结果面板显示全部内容，可一键复制或打开 http/https 链接；透明背景二维码按白底合成读取（基于 `ZXing.Net` 纯托管实现，桌面 NativeAOT / Android / 浏览器 WASM 共用）。
- **信息面板**：文件、图像（尺寸/位深/通道/透明/DPI/帧或页数）、色彩（原色/传递函数/HDR/ICC）、EXIF 信息。
- **动画与多页**：GIF / APNG / 动画 WebP 自动播放与暂停；TIFF / JBIG2 分页、ICO / CUR 多尺寸切换。
- **流畅缩放**：深度缩小时按需后台构建显示位图金字塔（适应窗口与 100% 只保留底图），滚轮/触控板缩放按帧缓动；大图先加载预览，放大超过物理分辨率后按“视口预览档 → 完整细节”分级提升清晰度并保持当前缩放与画面位置。
- **错误处理**：损坏或超限图片显示错误卡片与“重试 / 下一张”。
- **手机/触控**：返回键逐级返回，主图库界面最小化后台任务；安全区适配；覆盖式侧栏与信息面板。
- **亮/暗主题**：图库、查看器、设置窗口与 Arc 主题同步切换并持久化；桌面使用自定义标题栏（`data-window-region` 支持拖动、双击最大化、系统菜单与 Win11 Snap Layouts）。

### 浏览器版本（WASM）
- **打开文件夹**：`<input webkitdirectory>` 读取所选目录及子目录图片，按相对路径展示在共享图库中；不上传服务器。
- **选择图片文件**：多选本地图片直接打开。
- **拖放打开**：拖入图片或文件夹（递归读取目录，`webkitGetAsEntry` 兼容浏览器与系统拖放）；窗口捕获阶段处理文件/目录并显示拖放覆盖层，支持右键菜单、幻灯片、`Ctrl+C` 复制图片与触控板/触屏缩放。
- 浏览器没有本地文件路径：不显示回收站/复制文件操作；关闭页面后最近/收藏/主题不持久化（页面会话内可用）。
- 单文件读取上限 256 MB；跨平台布局复用桌面/移动端响应式界面。

### 支持格式

| 格式 | 扩展名 | 说明 |
|---|---|---|
| JPEG / Ultra HDR | `.jpg` `.jpeg` `.jpe` `.jfif` | 8 位 SDR 直出；HDR 色调映射到 SDR |
| PNG / APNG | `.png` `.apng` | 1–16 位、alpha、动画 |
| WebP / GIF | `.webp` `.gif` | 有损/无损/alpha/动画、1 位 alpha |
| TIFF / BMP | `.tif` `.tiff` `.btf` `.bmp` `.dib` | 多页、BigTIFF、浮点、BMP RLE |
| ICO / CUR | `.ico` `.cur` | 多尺寸切换 |
| QOI / Netpbm | `.qoi` `.pbm` `.pgm` `.ppm` `.pnm` `.pam` `.pfm` | 静态 / 16 位 / PFM 浮点 |
| JPEG 2000 / JBIG2 | `.jp2` `.j2k` `.jpc` `.jpf` `.jb2` `.jbig2` | Part 1 / 多页 JBIG2 |
| HEIC / HEIF | `.heic` `.heif` `.hif` | 默认启用 `Sdcb.SimdCodecs.Heif`；仅 HEVC 静态图；可用 `-p:EnableHeif=false` 关闭 |

> 暂未启用 AVIF（NuGet 2.1.0 门面未包含）；尚未做完整 ICC 色彩管理，按解码后的 RGB 数值显示并在信息面板提示；超大图受两级内存预算限制（桌面 24 MP / 移动 16 MP 完整解码）。

## 运行

### 桌面
```powershell
dotnet run --project src/Picasa.AwA.Desktop/Picasa.AwA.Desktop.csproj -- "D:\Photos"
# 强制软件渲染
dotnet run --project src/Picasa.AwA.Desktop/Picasa.AwA.Desktop.csproj -- --software "D:\Photos"
```
不传参数时默认打开系统“图片”文件夹；没有图片时显示空状态与快捷入口。

### 浏览器（本地预览）
```powershell
dotnet publish src/Picasa.AwA.Browser/Picasa.AwA.Browser.csproj -c Release -o artifacts/publish/browser-wasm
# 任选静态文件服务器托管 artifacts/publish/browser-wasm/wwwroot
python -m http.server 8080 --directory artifacts/publish/browser-wasm/wwwroot
# 打开 http://localhost:8080/ （可加 ?renderer=software）
```

## 按平台打包

统一 PowerShell 7 入口：`tools/package.ps1`，自动完成测试（可跳过）、`dotnet publish`、桌面冒烟与平台归档，输出到 `artifacts/package`。

```powershell
# 单平台
pwsh tools/package.ps1 -Platform windows -Version 0.14.0
pwsh tools/package.ps1 -Platform linux   -Version 0.14.0   # 需在 Linux 主机发布（clang/zlib）
pwsh tools/package.ps1 -Platform android -Version 0.14.0   # 默认 android-arm64
pwsh tools/package.ps1 -Platform browser -Version 0.14.0

# 多架构 / 多平台
pwsh tools/package.ps1 -Platform windows -Arch all -Version 0.14.0
pwsh tools/package.ps1 -Platform android -Arch all -Version 0.14.0
pwsh tools/package.ps1 -Platform windows,browser -Version 0.14.0
pwsh tools/package.ps1 -Platform all -Version 0.14.0        # 当前主机支持的全部平台

# 只打包已有 artifacts/publish 输出（不重新发布、不跑冒烟）
pwsh tools/package.ps1 -Platform windows -Version 0.14.0 -SkipPublish
pwsh tools/package.ps1 -Platform android -Rid android-x64 -SkipPublish
```

- **参数**：`-Platform windows|linux|android|browser|all`（可用逗号组合）、`-Arch auto|x64|arm64|all`、`-Rid`（显式 RID，如 `win-x64,android-arm64,browser-wasm`）、`-Version`（默认 `0.0.0-local`）、`-Configuration Release|Debug`、`-OutputDir`（默认 `artifacts/package`）、`-PublishRoot`（默认 `artifacts/publish`）、`-SkipPublish` / `-SkipSmokeTest` / `-SkipTests`。
- **Android 签名**：`-AndroidKeystore`（路径或 Base64）、`-AndroidKeystorePassword`、`-AndroidKeyAlias`、`-AndroidKeyPassword`，或环境变量 `ANDROID_KEYSTORE_BASE64` / `ANDROID_KEYSTORE_PASSWORD` / `ANDROID_KEY_ALIAS` / `ANDROID_KEY_PASSWORD`；未提供时使用默认调试签名。可用 `-AndroidSdkDirectory` / `-JavaSdkDirectory`（默认 `ANDROID_HOME` / `JAVA_HOME`）。
- **输出文件**：
  - Windows：`Picasa.AwA-<version>-<rid>-nativeaot.zip`
  - Linux：`Picasa.AwA-<version>-<rid>-nativeaot.tar.gz`
  - Android：`Picasa.AwA-<version>-<rid>-nativeaot.apk`（含 `mapping-<rid>.txt`）
  - Browser：`Picasa.AwA-<version>-web-wasm.zip`
- **独立脚本**：`tools/ci/package-windows.ps1`、`package-linux.ps1`、`package-android.ps1`、`package-browser.ps1`（参数：`-Version -Rid -PublishDir -OutDir`，Browser 无 `-Rid`）。
- **主机要求**：Windows 桌面 / Android 需 Windows 主机；Linux 桌面需 Linux 主机；浏览器任意平台。`-SkipPublish` 可跨平台打包已有产物。

## 测试与预览

```powershell
dotnet test tests/Picasa.AwA.Tests/Picasa.AwA.Tests.csproj

# 无头截图工具
dotnet run --project tools/Picasa.AwA.Preview -- --folder C:\Temp\samples --out artifacts/library-light.png --light
```

## 工程结构

```text
src/Picasa.AwA.Core       领域模型、格式目录、ViewportMath、显示格式化
src/Picasa.AwA.Imaging    图片解码、缩略图、动画、元数据、HDR 回退
src/Picasa.AwA.App        纯 C# 组件、AppStore、StageController、Filmstrip、设置窗口、主题
src/Picasa.AwA.Desktop    Windows/Linux 桌面前端（net11.0，NativeAOT）
src/Picasa.AwA.Android    Android 前端（net11.0-android，NativeAOT）
src/Picasa.AwA.Browser    浏览器前端（net10.0-browser，WebAssembly）
src/Picasa.AwA.iOS        iOS 工程源码（保留，不参与 CI/Release 发布）
tests/Picasa.AwA.Tests    xUnit 测试
tools/Picasa.AwA.Preview  无头截图与测试素材生成
tools/package.ps1         按平台打包入口
tools/ci/                 平台打包脚本（PowerShell + package-linux.sh）
tools/browser-smoke.mjs   浏览器冒烟脚本
```

版本基线：AwAUI `0.4.0`（含 `AwAUI.Localization` / `AwAUI.Localization.Json`）、AwA.Arc `0.4.0`、Sdcb.SimdCodecs `2.1.0`、ZXing.Net `0.16.11`、.NET SDK `11.0.101`。

## 文档

- 更新记录：[CHANGELOG.md](./CHANGELOG.md)
- 设计与实现：[DESIGN.md](./DESIGN.md)

## 许可与第三方提示

- AwAUI / AwA.Arc：MIT。
- Sdcb.SimdCodecs（含 HEIF/EXIF/ICC）：MIT；**HEVC/HEIC 编解码受专利约束**，MIT 不授予 HEVC 专利许可；分发含 HEIC 的构建前请评估相关义务，或使用 `-p:EnableHeif=false` 关闭。
- 浏览器中文字体子集基于 Noto Sans CJK SC（SIL OFL 1.1，见 `src/Picasa.AwA.Browser/wwwroot/fonts/OFL.txt`）。
