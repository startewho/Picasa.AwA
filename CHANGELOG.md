# 更新记录

本文件记录 Picasa.AwA 的功能更新、修复与历史发布说明；详细设计与实现见 [DESIGN.md](./DESIGN.md)。

## v0.28 稳定态内存进一步优化

- **显示金字塔按需化**：不再在 `LoadActive` 中自动克隆并构建整套显示金字塔；`StageController` 新增 `PyramidRequested` 事件，仅在用户把图片缩小到底图宽度超过物理显示宽度 **2×** 以上时，才在 UI 线程克隆当前底图并在后台构建显示层级（后台仍响应取消）。适应窗口与 100% 常规浏览稳定态只保留当前底图（高 DPI 6 MP 预览档约省 23 MB，1× 预览档约省 6 MB），1.4–2× 的轻度降采样交给 AwAUI 有界 mip 缓存。
- **清晰度升级不再常驻旧预览**：`UpgradeResolutionAsync` 调用 `Stage.SetImage(..., reusePreviousAsLevels: false)`，升级到视口预览档或完整细节后及时释放旧预览位图与旧层级；需要缩小时再按需构建。
- **缩略图缓存进一步收紧**：字节预算由桌面 48 MB / 移动 24 MB / 浏览器 16 MB 下调为 **32 MB / 16 MB / 8 MB**；`EnterViewer` 进入查看器时立即 `ThumbnailService.ClearMemory()` 释放网格缩略图（仍被可见单元引用的位图在卸载时通过 retired-pin 路径释放），查看器稳定态仅保留胶片带附近少量缩略图。
- **渲染器缓存预算**：新增 `AppRenderTuning`（`RenderCacheOptions`），桌面 `AwAppBuilder`、浏览器 `BrowserAppBuilder`、Android `AndroidAppBuilder` 均调用 `UseRenderCacheOptions(...)`：GPU 图片纹理缓存 `48 → 24 MiB`、GPU 图层缓存 `32 → 8 MiB`、软件光栅 mip 缓存 `64 → 16 MiB`、字形缓存 `8 → 4 MiB`，减少预览后渲染后端驻留内存。
- **验证**：新增 `Deep_zoom_out_builds_display_levels_lazily`（初始 0 层级、深度缩小后按需构建），全量 **75 个 xUnit 测试通过**；Preview 截图诊断错误为 0；桌面 NativeAOT `0.28.0` 冒烟与 Browser Release 构建/发布通过。实际桌面进程 100% 缩放下：空文件夹基线约 105 MB Working Set / 90 MB Private；打开 24 MP 图片并快速切换 30 张后稳定约 119 MB Working Set / 105 MB Private（应用自身相对空窗口仅增加约 15 MB Private）。

## v0.27 快速预览内存优化

- **缩略图缓存按字节限额 + 显式释放**：`ThumbnailService` 新增 `maxBytes` 字节预算（桌面 48 MB / 移动 24 MB / 浏览器 16 MB）与 `CachedBytes` 统计；LRU 同时受条数与字节限制，淘汰条目在无引用时立即 `Dispose`，不再依赖不确定的 GC 终结器。新增 `TryAcquireCached` / `AcquireAsync` + `Release` 引用计数：`GridCell` 卸载/替换时释放，`Filmstrip` 滚动出视野时释放（保留可见范围 ±6 项并在重置/卸载时全部释放），被淘汰但仍被界面引用的位图延迟到最后一个引用释放后安全销毁；磁盘缓存改为在解码并发闸门内用 `FileStream.ReadExactly` 按行直接读入 `Bitmap`，移除 `File.ReadAllBytes` 的整图临时副本。
- **快速切图内存峰值控制**：主图解码加入 `_docDecodeGate` 串行化（预览、分页切换、放大升级共用），避免快速切换时多个解码缓冲叠加；显示金字塔延迟 160ms 构建且仅在图像保持显示时于 UI 线程安全克隆快照，切换立即取消（`BitmapPyramid.BuildLevels`、`PixelOps.ResizeBitmap`、`ImageCodecService.BuildDisplayLevels` 支持 `CancellationToken` 并在行循环中响应取消），被跳过的图片不再分配金字塔和克隆内存。
- **高 DPI 首屏不再直接升到 24 MP**：修复启动时布局前预览预算较低，而 150%/200% 缩放下适配窗口立即触发 `DetailRequested` 并直接解码完整 24 MP（96 MB 位图）的问题。`UpgradeResolutionAsync` 现在先按当前视口 `PreviewDecodeBudget` 解码到中间预览档，保留 `CanUpgrade` 供继续放大时再升级完整细节，并修正 `BuildDecodeNote` 对中间预览档的提示。
- **验证**：新增 `Display_pyramid_build_observes_cancellation`、`Thumbnail_cache_respects_byte_budget_and_pins`、`High_dpi_fit_upgrade_uses_viewport_preview_before_full_detail` 三个回归测试，全量 74 个 xUnit 测试通过；无头快速预览基准（36 张 6000×4000 JPEG，约 55ms 切一张）在 2× 缩放下峰值 Working Set 约 540 MB → 334 MB、稳定后约 461 MB → 283 MB，1× 缩放下峰值约 213 MB → 171 MB；Preview 截图诊断错误为 0；桌面 NativeAOT `0.27.0` 冒烟与 Browser Release 构建/发布通过。

## v0.26 更新 AwAUI / AwA.Arc 到 0.4.0

- **依赖更新**：`Directory.Build.props` 将 `AwAuiVersion` 由 `0.3.32` 更新至最新稳定版 `0.4.0`，`ArcVersion` 由 `0.3.11` 更新至 `0.4.0`；覆盖 `AwAUI`、`AwAUI.Imaging`、`AwAUI.Graphics`、`AwAUI.Localization`、`AwAUI.Localization.Json`、`AwAUI.Headless`、`AwAUI.Desktop.App`、`AwAUI.Browser.App`、`AwAUI.Android.App`、`AwAUI.DevTools` 与 `AwAUI.Arc` 全套依赖；`Sdcb.SimdCodecs 2.1.0`、`ZXing.Net 0.16.11` 保持不变。
- **兼容适配**：AwAUI 0.4.0 移除了旧的元素测量扩展 `GetBoundingRect()`，测试代码中 28 处旧调用统一迁移为 `Element.GetBoundingClientRect()`（与主程序现有用法一致）；产品源码无需修改，桌面/WASM/Android 共用组件全部直接兼容 0.4.0。
- **验证**：全量 71 个 xUnit 测试通过；Preview 截图生成诊断错误为 0；Windows NativeAOT `0.26.0` 发布与冒烟通过；Browser Release 发布与 WASM 打包通过；Android `net11.0-android` Release 构建通过。

## v0.25 默认文件名顺序与资源管理器一致

- **默认排序**：`AppStore.Sort` 默认由 `FolderSort.DateNewest` 改为 `FolderSort.Name`；打开文件夹、桌面双击/命令行单文件载入同目录或拖放文件夹后，图库网格、底部胶片带与查看器上一张/下一张统一按文件名升序排列；排序按钮仍可切换按日期（日期分组）、大小、格式。
- **自然文件名比较**：新增 `NaturalFileNameComparer`（`Picasa.AwA.Core`）。Windows 下调用 `shlwapi.dll` 的 `StrCmpLogicalW`，与资源管理器默认逻辑排序完全一致（`photo2` 在 `photo10` 前、忽略大小写、前导零更多的名称在前）；Linux/Android/浏览器 WASM 使用纯托管回退（连续数字按数值比较、同值时长前导零在前、数字在字母前、忽略大小写），不引入平台依赖。
- **次级排序**：`AppStore.SortEntries` 在按名称、大小、格式、日期的同值比较中统一使用自然文件名比较，再以完整路径自然排序作为稳定兜底；日期排序仍按修改时间倒序分组。
- **单文件打开速度**：打开单个文件（包括位于目录中间的文件）时仍然先立即显示目标图片，目录遍历与兄弟文件补全在后台首帧解码完成后进行，不等待全部文件遍历；后台补全改为**已排序列表 + 新批次增量归并**（避免此前每个 64 项批次都对全量列表重新自然排序的 O(n²) 开销），同时把单文件兄弟补全的 UI 批次调大为 512 项 / 250ms，减少胶片带重置与界面重建造成的卡顿。2 万文件场景下后台排序归并耗时由约 7s 降至约 0.12s。
- **测试与验证**：新增 `Natural_file_name_comparer_sorts_numbers_numerically_and_case_insensitively`、`Default_library_order_matches_explorer_natural_file_name_order` 与 `Opening_middle_file_stays_selected_after_incremental_folder_fill`（600 个文件跨批次补全后仍选中中间打开的文件且顺序正确），并更新幻灯片、胶片带、手势、打开文件与右键菜单等依赖旧日期默认顺序的测试断言；全量 71 个 xUnit 测试通过；Preview 生成样本目录默认按 `01…12` 顺序显示；桌面 NativeAOT `0.25.1` 冒烟与 Browser Release 构建/发布通过。

## v0.24 提取二维码

- **二维码识别引擎**：新增 `Picasa.AwA.Imaging.QrCodeScanner`，引入纯托管 `ZXing.Net 0.16.11`（`Directory.Build.props` 新增 `ZXingNetVersion`）；将解码后的预乘 BGRA 像素按白底合成透明通道并转 8 位灰度，识别正向/反色、单张/多张二维码并去重，支持 UTF-8 负载与任意角度；不使用平台图像绑定，桌面/Android/浏览器 WASM 共用，无反射序列化，兼容 NativeAOT。
- **提取流程**：`AppStore.QrExtraction`（`QrExtractionState` / `QrExtractionPhase`）管理扫描中 / 已找到 / 未找到 / 错误状态；按预览分辨率解码，若未命中且源图被缩小则自动以显示完整分辨率重试；查看器按当前多页/图标尺寸帧提取；切换图片或关闭窗口会取消后台任务。结果支持复制到剪贴板，http/https 链接通过 `PlatformServices.Launcher` 打开（拒绝 `javascript:` / `file:` 等非安全协议）。
- **入口与界面**：查看器顶栏新增扫码按钮、图片右键菜单新增“提取二维码”、快捷键 `Ctrl+Shift+Q`；新增模态 `QrOverlay`（`QrExtraction` 状态驱动），显示扫描动画、未找到/读取失败提示、结果列表（`二维码 N`、打开链接、复制）与关闭按钮；使用 AwA.Arc `Card` / `Button` 与现有主题变量，支持暗/亮主题与移动端窄屏，Esc、Android 返回键、鼠标 X1 均可关闭，关闭后焦点回到主界面。
- **本地化**：`Locales/zh-CN.json` 与 `Locales/en.json` 各新增 19 个键（共 372 键，键集合一致），覆盖入口、结果、空状态、错误、复制与链接提示。
- **预览与冒烟**：`PicasaApplication.AutoExtractQr`、Preview 工具 `--qr` 与桌面 `--smoke-qr` 可在启动后自动触发当前图片二维码提取，用于截图与 NativeAOT 冒烟。
- **验证**：新增 3 个成像测试（Unicode 负载、多张/反色、透明背景）与 3 个界面/状态测试（查看器按钮识别并复制、右键菜单无码提示与快捷键、链接协议校验），完整 68 个 xUnit 测试通过；Preview `--qr` 截图无诊断错误；桌面 NativeAOT `0.24.0 --software --smoke-test --smoke-qr` 冒烟通过；Browser Release 构建与发布通过。

## v0.23 配置文件改为 INI（NativeAOT 兼容）

- **INI 配置**：应用数据目录配置文件由 `lists.txt` 改为 `settings.ini`，采用标准 INI 分节：`[General]`（`theme` / `language` / `includeSubfolders` / `previewMaxMegapixels`）、`[Favorites]`、`[Recent]`、`[ExternalApps]`；外部程序字段继续使用 Base64 编码以兼容任意路径/参数。
- **自动迁移**：启动时若 `settings.ini` 不存在而旧 `lists.txt` 存在，自动读取旧 `THEME` / `LANGUAGE` / `SUBFOLDERS` / `PREVIEW_MAX_MP` / `FAV` / `REC` / `EXTAPP` 数据并写入 `settings.ini`，成功后移除旧文件；旧格式内容即使被手动改名为 `settings.ini` 也可识别并转换为 INI。
- **NativeAOT**：新增 `IniConfig`（纯手写 section/key=value 解析，支持 `;`/`#` 注释与首尾空白，无 `System.Text.Json` 反射或序列化器），并保留 UTF-8 无 BOM 写入与临时文件原子替换，适配 NativeAOT 裁剪。
- **验证**：新增 `Settings_file_uses_ini_format_and_roundtrips`、`Legacy_lists_txt_is_migrated_to_settings_ini`，完整 62 个 xUnit 测试通过；桌面 NativeAOT `0.23.0` 冒烟与实际迁移验证通过。

## v0.22 多语言支持（中文 / English）与 AwAUI 最新依赖

- **官方本地化管线**：新增 `AwAUI.Localization` 与 `AwAUI.Localization.Json` 依赖，`AppLocalization` 用 `LocalizationManager` + 内嵌 `Locales/zh-CN.json`、`Locales/en.json` 的 `JsonLocalizationSource` 构建目录；主窗口与独立设置窗口通过官方 `LocalizationProvider` 提供管理器，组件使用 `this.T(...)` / `this.Plural(...)`，`AppStore` 的后台错误、Toast 与 `ImageCodecService` 错误/备注通过本地化管理器生成。
- **设置与持久化**：设置窗口新增“通用 → 界面语言”`SegmentedControl`（`settings-nav-general` / `settings-language`：中文、English），通过 `AppStore.SetLanguage` 即时更新 `LocalizationManager.CurrentCulture` 并触发界面响应式重建；写入 `lists.txt` `LANGUAGE\tzh-CN|en`，旧配置默认中文；设置窗口标题随语言同步更新。
- **日期与数字**：`DisplayFormatting.DateGroupTitle` / `FileSize` 增加语言参数，英文日期分组使用英文星期/月份与 `Today`/`Yesterday`/`Earlier`；英文复数使用官方 `Plural`（如 `1 photo` / `2 photos`）。
- **依赖更新**：AwAUI 系列 `0.3.16 → 0.3.32`（含 Imaging、Headless、Desktop/Browser/Android App、DevTools 等），AwAUI.Arc `0.3.6 → 0.3.11`，Sdcb.SimdCodecs 保持最新 `2.1.0`。为支持 CultureInfo 本地化，桌面/Android/浏览器取消 `InvariantGlobalization`，并在后台预热中文/英文文化数据。
- **浏览器启动页**：`wwwroot/index.html` 按浏览器语言显示中文或英文加载/错误文案；浏览器文件夹/拖放缺失名称时交由 App 本地化默认标题。
- **验证**：新增 `Localization_catalogs_support_chinese_and_english_and_culture_fallback`、`Language_switching_persists_and_updates_store_strings`、`Language_switch_reactively_updates_library_and_settings_ui` 测试，完整 60 个 xUnit 测试通过；Browser Release 构建通过。

## v0.21 冷启动速度优化

- **窗口图标预渲染资源**：主窗口与设置窗口改用内嵌的 `assets/app-icon.png` / `assets/app-icon-64.png` 经 `AwAUI.Imaging.PngCodec` 解码（约 2ms），替代启动时程序化 3×3 超采样渲染（约 20–27ms）；资源不可用时仍回退 `AppIcon.CreateBitmap`，程序化实现继续用于 exe/Android 图标生成。
- **首帧前提前初始化**：`PicasaShell` 构造函数在 `CreateMainView` 阶段读取设置并启动 `LoadInitialAsync`（目录枚举/单文件首图解码与窗口、渲染管线创建并行）；`OnMount` 在首帧前调用 `DrainPosted()` 应用已完成的枚举/解码结果，主窗口 `WindowOptions.Theme` 使用已读取的明暗偏好。用户设置/首图在窗口显示前即可就绪，避免先渲染空状态再逐帧切换。
- **消除冷启动文化数据阻塞**：`PREVIEW_MAX_MP` 使用 `InvariantCulture` 解析；`DisplayFormatting.DateGroupTitle` 改用内置中文星期表（不再调用 `CultureInfo.GetCultureInfo("zh-CN")`）；桌面与 Android 启用 `InvariantGlobalization`（浏览器已启用），避免 ICU/文化数据初始化在首帧前阻塞约 10ms，同时保证各平台中文日期分组一致。
- **缩略图缓存延迟解析**：`ThumbnailService.EnableLazyDiskCache` 在首个后台缩略图请求时再解析 `paths.Cache` 并创建目录，避免启动时同步创建缓存目录；磁盘写入继续按需建目录。
- **后台结果即时唤醒 UI**：`AppStore.SetPostWake` + `PicasaShell` dispatcher 回调合并突发 `Post`，结果在消息循环/下一帧前即可 `DrainPosted()`，不再只依赖 8ms 时钟轮询；原时钟轮询保留为无 dispatcher 平台与幻灯片计时兜底。
- 新增 `Window_icon_assets_decode_at_runtime_sizes`、`Lazy_thumbnail_cache_provider_resolves_on_first_thumbnail_request`、`Date_group_title_uses_chinese_weekday_without_culture_data` 测试；`Filmstrip_mouse_wheel_switches_previous_and_next_image` 在注入滚轮前额外 `Pump` 等待画布 post-frame 布局回调完成。

## v0.20 预览分辨率上限可配置

- 设置窗口“浏览”分区新增 **预览分辨率上限** `SegmentedControl`：可选 `自动 / 4 MP / 8 MP / 12 MP / 16 MP / 24 MP`；自动为平台默认（桌面 8 MP、移动/浏览器 6 MP），也兼容 `lists.txt` 中自定义 `1–64` 的 `PREVIEW_MAX_MP` 值。
- 设置持久化到 `lists.txt` 的 `PREVIEW_MAX_MP\t<n>`；`AppStore.EffectivePreviewPixels` 返回生效值，`EffectiveDisplayPixels = max(平台完整细节上限, 生效预览上限)`，保证配置的预览上限不会被完整细节上限截断。
- `StageController.PreviewDecodeBudget(long maximumPixels)` 接受上限参数；`LoadActive`、多页 `ChangeFrame`、`UpgradeResolutionAsync`、`CopyImageAsync` 全部改为使用生效预算；查看器 Ready/Error 状态切换该设置时会立即按新预算重新解码当前图片。
- 新增 `Preview_cap_is_configurable_and_persists` 验证默认自动、12 MP 持久化、跨实例读取及 `PreviewDecodeBudget` 上下限行为。

## v0.19 手机照片清晰度优化（解码与显示重采样）

- **解码不再跨档降采样**：`DecodeFrameToBitmapAsync` / 首帧解码允许 `ChooseScale` 选择至多 2× 像素预算的 2 的幂缩放档位，再用 `PixelOps.ResizeBitmap` 高质量区域平均重采样到精确预算；例如 3000×2000 图片 1.1 MP 预算原先会直接落到 750×500，现在先解码 1500×1000 再缩到约 1284×856。
- **移动端预算提升**：`AppLimits.PreviewPixels` 移动/浏览器 3 MP → 6 MP，`DisplayPixels` 8 MP → 16 MP，覆盖主流 12–12.5 MP 手机照片在放大到 100% 时加载完整细节。
- **显示金字塔密级化**：`BitmapPyramid.BuildLevels` 由 1/2 阶梯改为约 1.4× 阶梯（区域平均缩小），`StageController.SelectDisplayBitmap` 改为选择“不低于设备目标宽度的最小可用位图”，不再选出半尺寸层级再放大显示，并保持在 AwAUI `sqrt(2)` mip 阈值内。

## v0.18 打开速度优化（P0–P2）

- **P0 单文件先打开、后台补齐同目录**：`OpenSingleFileAsync` 立即以目标图片建立临时列表并进入查看器，目标图片不再等待整目录 `InspectAllAsync`；目录枚举与其他图片头信息检查转到后台任务，完成后按排序结果合并 `Entries`，并通过图片 ID/路径保持当前活动图片（目标图或用户当前项）选中，不重新解码当前图片。新增 `CancelFolderFill` 在切换内容/关闭时取消旧的后台补齐任务。
- **P1a 目标图片一次打开 + 元数据懒加载**：新增 `ImageCodecService.DecodeFirstFrameWithInfoAsync`，在同一个 `ImageDecoder` 会话内完成头信息构建与首帧解码；`LoadActive` 不再先 `InspectAsync(readMetadata:true)` 再 `DecodeFrameToBitmapAsync` 两次打开文件。EXIF/ICC/XMP 元数据改为在信息面板打开时（或解码完成后信息面板已打开时）由 `StartActiveMetadataLoad` 后台解析并更新 `ActiveHeader`/`ActiveExif`；`ToggleInfo`/`SetInfoOpen` 统一触发该懒加载。
- **P1b 视口自适应预览预算 + 后台构建显示金字塔**：`StageController.PreviewDecodeBudget()` 按当前舞台视口物理像素 × 1.75 计算初始解码预算（桌面范围 1.5 MP–8 MP，移动/浏览器 1 MP–3 MP），不再固定 8 MP/3 MP；`CanUpgrade` 改为比较实际解码像素与源像素（且源 ≤ `DisplayPixels`），放大时仍可从低预算预览升级到完整清晰度。`LoadActive` 首帧解码不构建金字塔，先 `Post` 提交首帧显示，再用 `CloneBitmapForDisplayLevels` 快照在后台构建 `BitmapPyramid`，通过 `StageController.AttachDisplayLevels` 在当前位图仍匹配时挂载，切换图片时自动丢弃过期层级。
- **P1c 主图优先：缩略图解码暂停与预加载收缩**：`ThumbnailService.SetForegroundBusy` 配合异步等待门在 `DocumentPhase.Loading` 期间暂停新的缩略图解码（内存/磁盘缓存命中不受影响），主图 `Ready`/`Error`/`Idle` 后恢复；`AppStore.SetPhase` 统一维护该状态；胶片带预加载范围从可见范围 ±4 缩为 ±2，减少同时排队解码的缩略图数量。
- **P2 渐进枚举 + 可见范围懒检查 + 自适应并发**：
  - `EnumerateFolderBatched` 按 64 张或 80ms 分批回调，`LoadFolderAsync` 通过 `AppendPendingFolderBatch` 逐步追加待处理条目，枚举完成即排序并可进入查看器，不再等待全目录头检查；`LoadItemsAsync` 直接以 `MediaEntry.Pending` 列表显示/打开。
  - 单文件后台补齐 `OpenSingleFileAsync` 使用相同的分批枚举，`MergeSiblingBatch` 每批增量合并到 `Entries` 并保持当前活动图片；`CompleteSingleFileFolderFill` 收尾释放后台任务。
  - 文件夹/列表不再全量 `InspectAllAsync`：只有可见的 `GridCell` 与 `Filmstrip`（跳过当前活动项）通过 `RequestInspect` 加入低优先级队列；`InspectWorkerAsync` 在 `Phase.Loading` 期间等待主图完成，之后按存储类型获取自适应并发门（本机固定盘按 CPU 2–4、网络/可移动/流式来源 2）；检查结果通过 `UpdateEntryInspection` 回填 `Entries`；`Filmstrip` 仅在条目 ID 顺序变化时重置缩略图缓存，头信息回填不会清空已加载缩略图。新增 `Lazy_inspection_populates_visible_entry_on_demand` 与 `Visible_grid_entries_are_lazily_inspected` 测试。

## v0.17 底部预览带滚轮切换图片

- **胶片带滚轮切图**：鼠标悬停在底部缩略图预览带时，垂直滚轮向下切换下一张、向上切换上一张；横向滚轮/触控板手势仍用于平移预览带。
- 滚轮增量累积（阈值 50 逻辑像素），支持高精度触控板平滑滚动；方向反转或停顿超过 450ms 清零；忽略系统惯性阶段（`MomentumPhase`）避免松手后连续跳图。
- 新增 xUnit `Filmstrip_mouse_wheel_switches_previous_and_next_image` 覆盖向下/向上切换与回退。

## v0.16 桌面拖放修复、文件所在文件夹浏览、子文件夹设置与浏览器拖放

- **桌面拖放修复**：`Picasa.AwA.Desktop` 入口补上 `[STAThread]`，使 Win32 OLE 拖放目标能够完成 `OleInitialize` / `RegisterDragDrop`；拖入文件夹与图片文件均可用，并保留拖放覆盖层。
- **打开单张图片载入所在文件夹**：桌面双击关联文件、命令行文件参数、文件选择器单选及拖入单张图片时，自动扫描所在文件夹全部可查看图片，并选中打开的那一张；可直接在查看器中前后翻动。多选文件仍只打开所选集合。
- **查看子文件夹设置**：设置窗口新增“浏览 → 查看子文件夹”开关（默认关闭），持久化到 `lists.txt` 的 `SUBFOLDERS` 项；桌面递归扫描（跳过隐藏/系统与重解析点，上限 20000 张）、Android SAF 递归目录、浏览器文件夹选择/拖放（记录显式 `SubfolderDepth`）统一生效。切换后当前文件夹列表自动刷新；查看器中切换会保留当前图片。
- **浏览器拖放增强**：`picasa-browser.js` 在 `window` 捕获阶段统一接管文件与目录拖放，快照 `DataTransfer` 后递归读取目录；`dragenter/dragover` 显式 `preventDefault` 并设置 `dropEffect=copy`，C# 端对 HTML5 `effectAllowed=none` 的合成拖放也接受文件拖放；修复拖放后页面跳转风险。浏览器冒烟脚本新增真实 `DataTransfer` 文件拖放验证。
- **验证**：xUnit 新增子文件夹持久化/刷新、启动文件载入同目录并选中目标、设置页子文件夹开关测试（46 个全部通过）；独立探测确认带 `[STAThread]` 时 `OleInitialize=0x00000000`（STA），缺少时 `apartment=MTA` 且 `OleInitialize=0x80010106`；桌面 Debug 构建通过；浏览器发布产物通过文件夹上传冒烟与文件/目录拖放（含真实 `DataTransfer`）验证。

## v0.15 PowerShell 按平台打包脚本
- 新增统一入口 `tools/package.ps1`：支持 `-Platform windows|linux|android|browser|all`、`-Arch auto|x64|arm64|all`、`-Rid`、`-Version`、`-OutputDir`、`-PublishRoot`、`-SkipPublish` / `-SkipSmokeTest` / `-SkipTests`；自动执行测试、`dotnet publish`、桌面冒烟与打包。
- 新增独立打包脚本（PowerShell）：`tools/ci/package-windows.ps1`（zip）、`package-linux.ps1`（纯 .NET `TarWriter` tar.gz，0755 可执行权限 + `.desktop` + 图标）、`package-android.ps1`（签名 APK + mapping）、`package-browser.ps1`（`wwwroot` 内容平铺 zip）。
- Android 支持 `-AndroidKeystore`（路径/Base64）及对应密码、别名参数，或 `ANDROID_KEYSTORE_BASE64` / `ANDROID_KEYSTORE_PASSWORD` / `ANDROID_KEY_ALIAS` / `ANDROID_KEY_PASSWORD` 环境变量；未配置时使用默认调试签名。
- CI 与 Release 工作流统一调用上述打包脚本；原 `tools/ci/package-linux.sh` 保留。

## v0.14 独立设置窗口、Arc 组件 UI 与细滚动条
- 设置页改为**独立窗口**（`SettingsWindowService`，`WindowManager.OpenOrActivate`，归属主窗口、非模态、单实例、1060×748、可拖动标题栏与窗口三键），主窗口查看状态不丢失；不支持多窗口的宿主自动降级为嵌入层。
- 设置界面按设计稿重做（全部使用 AwA.Arc 组件：`Card`、`Button`、`ActionButton`、`Badge`、`Switch`、`ProgressRing`、`SegmentedControl`、`Input`、`Field`、`EmptyState`、`ScrollArea`）：
  - 左侧“文件关联 / 用其他软件打开”导航；右侧紧凑标题与内容，移除冗余说明文字。
  - 文件关联：`ProgressRing` + 已关联扩展名计数 + 全部关联/取消全部/默认应用设置；`SegmentedControl` 过滤（全部/已关联/未关联）；单列格式列表 + 开关（14 组格式、35 个扩展名）。
  - 外部程序：单列卡片列表（名称、路径、参数、编辑/删除）；添加/编辑使用窗口内 Arc 表单弹窗；支持 `UpdateExternalApp`。
  - 移除旧双列卡片网格、长说明与警告横幅。
- **细滚动条**：`--app-scroll-thumb` 暗/亮主题变量；`grid-scroll`、`info-scroll`、`sidebar`、`context-menu`、设置窗口导航与内容区统一 `scrollbar-width: thin; scrollbar-color: var(--app-scroll-thumb) transparent;`；Windows 经典滚动条缩为 8px 透明轨道 + 6px 圆角细滑块。
- 设计稿与截图归档于 `docs/design/settings-window/`。

## v0.13 Windows 设置页：文件关联与外部程序
- 新增 `SettingsOverlay` / `SettingsView`、顶部齿轮入口，支持 `Esc` / 返回 / 鼠标后退键关闭。
- **文件关联（Windows）**：`WindowsFileAssociations` 通过 Win32 P/Invoke 写入当前用户注册表（`HKCU\Software\Classes\PicasaAwA.Image`、`.ext` 默认 ProgID、`OpenWithProgids`、`Software\RegisteredApplications`、`Software\Picasa.AwA\Capabilities\FileAssociations`），`shell\open\command = "<exe>" "%1"`，调用 `SHChangeNotify(SHCNE_ASSOCCHANGED)`；提供单格式/全部关联/取消与“系统默认应用”（`ms-settings:defaultapps`）。
- **用其他软件打开**：`ExternalApp(Name, ExecutablePath, Arguments)` 配置持久化到 `lists.txt`（`EXTAPP` Base64 字段）；右键菜单为本地图片显示“用 <名称> 打开”，未配置时显示“用其他软件打开…”入口；`{file}` 替换为带引号的图片路径。
- 图片右键菜单、`ContextMenuOverlay` 支持多个外部程序；`ExternalAppBridge` 启动外部程序（桌面 `Process.Start`）。

## v0.12 桌面鼠标操作增强
- 支持鼠标后退键（X1）：依次关闭右键菜单/退出幻灯片/查看器返回图库/关闭移动侧栏。
- 查看器左右两侧整条竖向区域（宽 18%，72–240px，覆盖全高）单击切换上一张/下一张；侧边拖拽仍可平移，侧边双击不触发适应切换。

## v0.11 交互动画与占位图修复
- 切换图片动画：旧图按方向滑出淡出、新图反向滑入淡入（260ms 三次缓出）；加载期间保留旧图不闪黑；打开首图淡入并轻微缩放落位。
- 修复“打开/切换图片先闪现缩略图占位、左上角小图再放大”的问题：移除 `LoadActive` 占位图传入，修正视口未变时的 `_needsFit` 应用与首帧缩放读数。
- 界面 CSS 微动画：右键菜单、信息面板、移动侧栏、Toast、拖放提示、幻灯片条、错误卡片、缩略图淡入等。
- 胶片带切换图片时当前项 190ms 缓出平滑居中。

## v0.10 快速浏览流程
- 通过文件选择/文件夹选择/SAF“使用此文件夹”/快捷位置/拖放文件夹加载后，自动进入查看器打开第一张图片。
- 图库缩略图单击/轻点直接打开查看器，移除底部“已选择 + 查看”选择条。
- 浏览器冒烟脚本验证文件夹选择后自动进入首图并返回网格。

## v0.9 Android 稳定性、返回键与触摸手势
- Android 返回键逐级返回（关闭菜单/退出幻灯片/关闭信息面板/查看器返回图库/关闭侧栏），主图库界面调用 `MoveTaskToBack(true)` 最小化后台任务；`MainActivity` 使用 `SingleTask` 避免重复创建 Activity。
- Activity 销毁时释放缩略图 LRU、舞台位图/金字塔层级及待退役位图。
- 查看器新增触摸左右滑动切换（仅在适应状态、单指、距离 ≥64px 且横向主导时）；胶片带新增 120ms 速度采样与松手惯性 fling。

## v0.8 发布范围调整
- 移除 macOS 与 iOS 的发布配置、打包脚本与 Release/CI 发布产物；相关源码与兼容分支保留在仓库中，不作发布目标。

## v0.7 图片操作与播放增强
- 右键菜单、剪贴板复制图片/文件、删除与系统回收站（Windows `SHFileOperationW` / macOS `~/.Trash` / Linux XDG Trash；其他平台仅移除列表）、幻灯片播放（2/3/5/10 秒循环、暂停/继续、上一张/下一张、`Esc` 退出）、拖放打开、双指捏合与单指惯性平移。

## v0.6 滚轮缩放流畅度优化
- 后台构建显示位图金字塔，缩放时选择最接近层级 level-0 绘制，避免 UI 线程临时生成 mip 造成卡顿；滚轮缩放 60ms 指数缓动；缩放百分比改为源像素语义；清晰度提升时按比例补偿保持画面与读数稳定。

## v0.5 浏览器 WebAssembly 与 GitHub Pages
- 新增 `Picasa.AwA.Browser`（`AwAUI.Browser.App`），共享全部 App UI 与解码器；浏览器文件夹上传（`webkitdirectory`）、多选文件、拖放目录读取；相对路径资源，可部署到 `/Picasa.AwA/` 子路径；中文字体按需加载。

## v0.4 Windows ARM64 / Android ABI 分开打包
- Android 按 `android-arm64` / `android-x64` 分别发布单 ABI APK；Windows 配置 `win-arm64` NativeAOT 构建矩阵。

## v0.3 Android NativeAOT、自定义标题栏、亮暗主题、低内存解码
- Android 使用 .NET 11 Android NativeAOT 运行时；桌面使用 `ExtendClientArea` 自定义标题栏（保留圆角、阴影、Snap Layouts 与系统菜单）；亮/暗主题切换与持久化；预览/完整两级解码预算、直接写入 `Bitmap`、缩略图直出与缓存、旧位图延迟安全释放。

## v0.2 NativeAOT 与响应式
- Core / Imaging / App 全部 `IsAotCompatible=true`；桌面/平板/手机断点，窄屏抽屉侧栏与信息面板、自适应网格与舞台；安全区适配。

## v0.1 初始版本
- 图库扫描、虚拟化缩略图网格、查看器舞台、缩放/平移、底部胶片带、信息面板与基础格式支持。

---

## 历史发布与 CI 说明

### 本地手动发布（直接使用 dotnet publish）
```powershell
# Windows x64 / ARM64
dotnet publish src/Picasa.AwA.Desktop/Picasa.AwA.Desktop.csproj -c Release -r win-x64 -p:NativeAot=true -o artifacts/publish/win-x64-nativeaot
dotnet publish src/Picasa.AwA.Desktop/Picasa.AwA.Desktop.csproj -c Release -r win-arm64 -p:NativeAot=true -o artifacts/publish/win-arm64-nativeaot

# Android arm64 / x64（需 Android workload、JDK、Android SDK/NDK）
dotnet publish src/Picasa.AwA.Android/Picasa.AwA.Android.csproj -c Release -f net11.0-android -r android-arm64 -p:AndroidPackageFormat=apk -o artifacts/publish/android-arm64
dotnet publish src/Picasa.AwA.Android/Picasa.AwA.Android.csproj -c Release -f net11.0-android -r android-x64 -p:AndroidPackageFormat=apk -o artifacts/publish/android-x64

# 浏览器 WebAssembly
dotnet publish src/Picasa.AwA.Browser/Picasa.AwA.Browser.csproj -c Release -o artifacts/publish/browser-wasm
```
- Linux NativeAOT 需在 Linux 主机上执行（clang、zlib）；`bash tools/ci/package-linux.sh <version> <rid> <publish_dir> <out_dir>` 与 `pwsh tools/ci/package-linux.ps1` 均可打包。
- 桌面端 `--smoke-test` 启动约 1.2 秒后自动关闭并返回 0；`--smoke-settings` 额外打开独立设置窗口用于冒烟。
- Windows ARM64 NativeAOT 原生链接需要 `Microsoft.VisualStudio.Component.VC.Tools.ARM64`（GitHub Release 工作流会自动检查并安装）。

### GitHub Releases（`.github/workflows/release.yml`）
- 推送 `v*` 标签或手动 Run workflow 触发；默认只生成 workflow artifacts，勾选 `publish_release` 才创建 GitHub Release。
- Jobs：`desktop-nativeaot`（Windows win-x64/win-arm64）、`desktop-nativeaot-linux`（linux-x64/linux-arm64）、`android-nativeaot`（android-arm64/android-x64）、`browser-wasm`；`release` 合并产物、生成 `SHA256SUMS.txt` 并创建 Release（不再包含 macOS/iOS 产物）。
- Android 可选签名 secrets：`ANDROID_KEYSTORE_BASE64`、`ANDROID_KEYSTORE_PASSWORD`、`ANDROID_KEY_ALIAS`、`ANDROID_KEY_PASSWORD`；未配置时使用默认调试签名。

### CI（`.github/workflows/ci.yml`）
- push `master`/`main`、PR、手动触发；`tests` 矩阵覆盖 Windows / Ubuntu / macOS 运行全部 xUnit 测试（macOS 仅测试）。
- 构建并验证 Windows（win-x64/win-arm64）、Linux（linux-x64/linux-arm64，Xvfb 冒烟 + 打包）、Android（两 ABI APK）、Browser WASM（Playwright + `tools/browser-smoke.mjs`：子路径、文件夹上传、自动首图、返回网格、控制台 0 错误）。
- 依赖 GitHub 托管 runner 的 Android SDK/NDK、字体与浏览器环境。

### GitHub Pages（`.github/workflows/pages.yml`）
- push `master`/`main` 或手动触发：发布 Browser WASM → 校验 `wwwroot` 关键文件 → `upload-pages-artifact` → `deploy-pages`；部署路径 `/Picasa.AwA/`。仓库 Settings → Pages → Source 需选择 **GitHub Actions**。

### 内存优化记录
| 优化 | 说明 |
|---|---|
| 分级解码 | 打开按预览预算（桌面 8 MP / 移动 3 MP），放大时按完整预算（桌面 24 MP / 移动 8 MP）后台提升并保持缩放/平移 |
| 零中间拷贝直写 Bitmap | `ImageCodecService.DecodeFrameToBitmapAsync` 使用 `ImageFrame.CopyPixels` 直接写入 `AwAUI.Graphics.Bitmap` 非托管内存；HDR/浮点/尺寸回退才走 `IDecodedImage + ToFloats` |
| 旧图及时释放 | 旧位图及金字塔层级在下一帧后 80ms 延迟 `Dispose`；共享缩略图不误释放；清晰度提升时旧预览位图复用为低层级 |
| 显示位图金字塔 | 后台 2×2 盒式滤波构建到 64px 的层级（约占位图内存 1/3），缩放时直接选层绘制 |
| 缩略图减负 | 网格 384px / 胶片带 192px；并发桌面 2 / 移动与浏览器 1；内存 LRU 桌面 220 / 移动 80 / 浏览器 64 |
| 动画预算 | 每帧直接解码为独立 Bitmap（桌面 4 MP / 移动 1.5 MP），取消/陈旧帧立即 Dispose |

实测（`big-24mp.jpg` 6000×4000，1.06 MB，1200×800 查看器，无头软件渲染，120 帧）：峰值工作集 343.9 MB → **134.2 MB（-61%）**；峰值私有内存 303.6 MB → **91.4 MB（-70%）**（含 .NET 运行时、无头渲染与 UI 的整进程峰值）。

### 已知限制
- **AVIF**：NuGet `2.1.0` 门面未包含解码器；**色彩/HDR**：未执行完整 ICC 色彩管理，HDR 统一色调映射到 SDR；**超大图**：尚无 512px 瓦片金字塔/区域解码，超预算图片在 100% 时仍会降采样。
- **浏览器**：不能访问任意本地路径，文件夹通过 `<input webkitdirectory>` 一次性读取，无法自动恢复上次目录/监听磁盘变化；单文件上限 256 MB，解码读入 WASM 内存；关闭页面后最近/收藏/主题不持久化；首次加载与中文字体按需下载需联网或自托管；Firefox/Safari/移动真机与 WASM AOT 仍待验证。
- **Android**：已完成 arm64/x64 NativeAOT 构建与资源释放/返回键/触摸手势修复，仍建议在目标真机复测连续返回手势与双指捏合。
- **Linux / Windows ARM64**：原生产物由 GitHub Actions 对应 runner 验证；macOS/iOS 仅保留源码，不参与发布。
- 尚未实现：多选/范围选择、WIC/Magick 可选扩展 Provider、100 MP 级磁盘瓦片缓存。
