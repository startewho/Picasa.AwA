# Picasa.AwA

一个 **AwAUI 纯 C# 代码优先**（`AwAUIUseMarkup=false`，重写 `Component.Build()`，无 `.awaui` / XAML / HTML）的本地看图软件。交互与视觉参考 Google Picasa：**图库缩略图网格 + 查看器深色舞台 + 底部缩略图预览带（filmstrip）+ 可折叠信息面板**，使用 AwA.Arc 主题、按钮、图标、Tooltip、Badge 与 Tailwind 工具类。

- **桌面 NativeAOT**：`Picasa.AwA.Desktop` 以 `PublishAot=true` 发布为原生可执行文件（win-x64 约 20 MB）。
- **Android**：`Picasa.AwA.Android` 使用 `AwAUI.Android.App`，支持 SAF 多选图片/选择文件夹；Release 使用 .NET for Android AOT 编译。
- **响应式**：桌面、平板、手机断点自动调整；窄屏侧栏和信息面板变为覆盖抽屉，网格按实测宽度动态算列，舞台随视口/DPR 重新适应。
- **格式**：JPEG、PNG/APNG、WebP、GIF、TIFF（多页/BigTIFF/浮点）、BMP、ICO/CUR、QOI、Netpbm、JPEG 2000、JBIG2，以及可选包提供的 HEIC/HEIF（默认启用，基于 `Sdcb.SimdCodecs.Heif`）。

详细设计与 NativeAOT/Android/响应式落地说明见 [DESIGN.md](./DESIGN.md)。

## 截图

| 图库（1440×900） | 查看器（Picasa 式舞台 + 预览带） |
|---|---|
| ![library](./docs/screenshots/library.png) | ![viewer](./docs/screenshots/viewer.png) |

| 信息面板 + HEIC | 移动端查看器（420×860 @2x） |
|---|---|
| ![heic info](./docs/screenshots/viewer-heic-info.png) | ![mobile viewer](./docs/screenshots/mobile-viewer.png) |

> 截图由 `tools/Picasa.AwA.Preview` 在 `AwAUI.Headless` + 软件渲染后端中确定性渲染生成。

## 功能

### 图库
- 左侧栏：最近查看、收藏、当前文件夹、常用位置（图片 / 桌面 / 下载）；窄屏变为抽屉。
- 扫描当前文件夹（自动跳过隐藏/系统文件、最多 20,000 项），后台 4 并发读头；损坏文件保留为“损坏”条目而不是静默消失。
- 虚拟化缩略图网格：按日期分组（今天 / 昨天 / 具体日期 / 更早），只实例化可见行；支持按日期、名称、大小、格式排序。
- 搜索文件名实时过滤；缩略图大小切换；点击选择 + 底部“查看”条，或双击直接进入查看器。
- 缩略图：内存 LRU（桌面 420 / 移动 160）+ 磁盘缓存（`Platform.Paths.Cache/thumbs`），优先使用嵌入缩略图，其次按 2 的幂缩放解码。

### 查看器
- 深色舞台 + 自绘 `DrawingSurface`：滚轮以光标为锚点缩放、左键/中键拖拽平移、双击切换适应/100%、缩放读数 chip 点按切换适应/100%、Fit/1:1/± 按钮。
- 底部预览带（胶片带）：完全自绘 + 虚拟化，滚轮横向滚动、拖拽滚动（>5px 视为拖动，不触发误选）、点击切换当前图片；当前项自动居中；状态点区分动图 / 多页 / HDR / 损坏。
- 顶部栏：返回图库、文件名/位置/序号、缩放工具、收藏 ♥、信息面板、胶片带开关、动图播放/暂停。
- 信息面板：Arc Badge + 文件、图像（尺寸/位深/通道/透明/DPI/帧或页数）、色彩（原色/传递函数/HDR/ICC）、EXIF 拍摄信息（相机、镜头、曝光、ISO、焦距、GPS、软件、作者、版权）。
- 动画：GIF、APNG、动画 WebP 自动播放，按帧时长顺序解码，`Space` 或按钮暂停/继续；画面尺寸按移动/桌面预算降采样。
- 多页/多尺寸：TIFF / JBIG2 分页、ICO / CUR 多尺寸，舞台底部显示分页器并可切页。
- 错误处理：损坏或超限时显示错误卡片与“重试 / 下一张”，不崩溃。
- 桌面快捷键：`←/→` 上一张/下一张，`Home/End` 首尾，`Esc` 返回，`0` 适应，`1` 实际像素，`+/-` 缩放，`Space` 播放/暂停动画，`F` 胶片带，`I` 信息面板，`Ctrl+O` 打开文件夹。
- 手机：点按缩放读数 chip 切换适应/100%；侧栏与信息面板为覆盖抽屉；安全区 `env(safe-area-inset-*)` 留白。

## 工程结构

```text
Picasa.AwA.slnx
├─ src/Picasa.AwA.Core        领域模型、格式目录、ViewportMath、格式化（无 UI / 解码依赖）
├─ src/Picasa.AwA.Imaging     SimdCodecs 适配：检查、帧解码、缩略图、动画、元数据、HDR 回退
├─ src/Picasa.AwA.App         纯 C# 组件、AppStore、StageController、Filmstrip、样式、ThumbnailService
├─ src/Picasa.AwA.Desktop     AwAUI.Desktop.App 入口，NativeAOT 发布目标
├─ src/Picasa.AwA.Android     AwAUI.Android.App 入口（MainActivity : AwAUIActivity）
├─ tests/Picasa.AwA.Tests     xUnit：Core / Imaging / 无头 UI 集成
└─ tools/Picasa.AwA.Preview   无头截图与测试素材生成工具
```

版本基线：AwAUI `0.3.10`、AwA.Arc `0.3.4`、Sdcb.SimdCodecs `2.1.0`（含 `Exif` / `Color.Icc` / `Heif`）、xUnit + `AwAUI.Headless`。

## 运行与发布

### 桌面（普通运行）
```powershell
dotnet run --project src/Picasa.AwA.Desktop/Picasa.AwA.Desktop.csproj -- "D:\Photos"
# 强制软件渲染
dotnet run --project src/Picasa.AwA.Desktop/Picasa.AwA.Desktop.csproj -- --software "D:\Photos"
```
不传参数时默认尝试打开系统“图片”文件夹；没有图片时显示空状态与快捷入口。

### 桌面 NativeAOT 发布（已验证）
```powershell
dotnet publish src/Picasa.AwA.Desktop/Picasa.AwA.Desktop.csproj -c Release -r win-x64 -p:NativeAot=true -o artifacts/publish/win-x64
./artifacts/publish/win-x64/Picasa.AwA.exe "D:\Photos"
```
当前产物约 20.2 MB。项目避免运行时反射、反射 JSON 序列化与程序集扫描；DevTools 仅在 Debug 引用。

### Android
```powershell
# 调试构建
dotnet build src/Picasa.AwA.Android/Picasa.AwA.Android.csproj -f net10.0-android

# Release + AOT 发布 APK
dotnet publish src/Picasa.AwA.Android/Picasa.AwA.Android.csproj -c Release -f net10.0-android -p:AndroidPackageFormat=apk -o artifacts/publish/android
# 输出：artifacts/publish/android/com.picasaawa.viewer-Signed.apk
```
需要 .NET Android workload 与 Android SDK/NDK。App 通过系统文件选择器（SAF）多选图片或选择文件夹，Content URI 经 `OpenReadAsync` 解码，无需存储权限。

> **NativeAOT 说明**：桌面端是真正的 CoreCLR NativeAOT。Android 端由 `AwAUI.Android.App` 承载在 .NET for Android 上，Release 启用 Mono/LLVM AOT（`RunAOTCompilation=true`，发布日志显示 78 个程序集编译为 `.so`），不是 NativeAOT；共享层（Core/Imaging/App）已按 NativeAOT 约束编写。若“Android 也必须 NativeAOT”是硬性验收条件，需要平台层另行提供 Android NativeAOT 宿主，当前 AwAUI 仅桌面与 HarmonyOS 提供 NativeAOT。

### 测试与无头预览
```powershell
dotnet test tests/Picasa.AwA.Tests/Picasa.AwA.Tests.csproj

# 生成测试素材并截图（可自定义 --width/--height/--scale/--viewer/--info）
dotnet run --project tools/Picasa.AwA.Preview -- --gen C:\Temp\picasa-samples
dotnet run --project tools/Picasa.AwA.Preview -- --folder C:\Temp\picasa-samples --out artifacts/library.png --width 1440 --height 900
dotnet run --project tools/Picasa.AwA.Preview -- --folder C:\Temp\picasa-samples --out artifacts/mobile.png --width 420 --height 860 --scale 2 --viewer 10
```

## 格式支持与限制

| 格式族 | 扩展名示例 | 说明 |
|---|---|---|
| JPEG / Ultra HDR 增益图 | `.jpg` `.jpeg` `.jpe` `.jfif` | 8 位 SDR 直出；浮点/HDR 走 `ToFloats` 色调映射回退 |
| PNG / APNG | `.png` `.apng` | 1–16 位、alpha、动画、HDR 标记 |
| WebP | `.webp` | 有损/无损/alpha/动画 |
| GIF | `.gif` | 动画、1 位 alpha |
| TIFF | `.tif` `.tiff` | 多页、BigTIFF、多种压缩、浮点回退 |
| BMP | `.bmp` `.dib` | Windows / OS2 变体、RLE、内嵌 PNG |
| ICO / CUR | `.ico` `.cur` | 多尺寸切换 |
| QOI | `.qoi` | 静态 |
| Netpbm | `.pbm` `.pgm` `.ppm` `.pnm` `.pam` `.pfm` | 明文/RAW、16 位、PFM 浮点 |
| JPEG 2000 | `.jp2` `.j2k` `.j2c` 等 | Part 1、JPEG 2000 解码 |
| JBIG2 | `.jb2` `.jbig2` | 独立 `.jb2` 文件（多页） |
| HEIC / HEIF | `.heic` `.heif` | 默认启用 `Sdcb.SimdCodecs.Heif`；仅 HEVC 静态图；无 alpha 辅助图/序列/HDR 增益图；HEVC 存在专利许可问题，分发前请自行评估；可用 `-p:EnableHeif=false` 关闭 |

已知限制：
- **AVIF**：SimdCodecs 源码主干已有解码器，但当前 NuGet `2.1.0` 门面尚未包含，本版本未启用；文件会被识别为不支持。
- **色彩/HDR**：尚未执行完整 ICC 色彩管理，按解码后的 RGB 数值显示并在信息面板提示；HDR 统一做 SDR 色调映射，不支持 HDR 输出。
- **超大图**：当前采用“整幅解码一次 + 按像素预算 2 的幂降采样”路径（桌面 4800 万像素 / 移动 1200 万像素上限），尚未实现 512px 瓦片金字塔与窗口区域按需解码。
- 尚未实现：复制图片到剪贴板、移到回收站、在文件夹中显示、幻灯片、拖放打开、双指捏合、可选 WIC/Magick 扩展 Provider、图库多选。
- Android 仅完成构建/发布验证，**尚未在真机或模拟器上实测** GPU 渲染、SAF 选择器、旋转与后台生命周期。

## 第三方与许可提示

- AwAUI / AwA.Arc：MIT。
- Sdcb.SimdCodecs（含 HEIF/EXIF/ICC）：MIT；**HEVC/HEIC 编解码受专利约束**，MIT 许可不授予 HEVC 专利许可；若分发含 HEIC 的构建，请先评估专利义务或使用 `-p:EnableHeif=false`。
- 截图中的示例图片由 `tools/Picasa.AwA.Preview/SampleImages.cs` 程序化生成；HEIC 测试图来自 Sdcb.SimdCodecs 公开测试素材（CC0），未随仓库分发。
