# YOKKO 曲库、搜索与同步

[返回项目地图](../../MAP.md) · [平台与换机](platforms.md)

## 正式选曲

从选曲顶部「段位」右侧的「曲库」、首页 B 或选曲来源菜单进入[曲库管理](../../game/pages/library/library.tscn)。保留[选曲顶栏](../../game/pages/song_select/header.tscn)，只在顶栏下方[原位过渡](../../game/components/transitions/page_turn.gd)。再次点「曲库」或点左下角「返回」回到选曲。下载、重扫和添加目录在右下角。Windows 2K 已短测顶栏位置、音量弹窗和快速往返。

打开时显示[全部曲库](../../game/pages/library/overview.gd)，默认不选中任何一行。「进入选曲」合并浏览，点具体来源后才切换到该库详情并提供移除操作。双击来源可直接单独浏览，点「浏览全部」恢复合并浏览。汇总优先用合并索引，只有各来源统计时标明未跨库去重。重扫针对正在使用的曲库，移除需确认且保留原文件。Esc 依次关闭顶栏弹窗、取消移除确认、返回选曲。

[来源控制器](../../game/pages/song_select/sources.gd)将已保存来源与发现但尚未挂载的 osu! 安装分开。[统计桥接](../../game/bridge/LibraryInventory.cs)后台逐一读取[来源摘要](../../src/Library/Selection/SourceSummary.cs)，优先使用完整挂载快照，其余使用上次完整索引。关闭页面取消读取。歌曲和可玩谱面按来源独立去重，混合目录显示多种格式。离线来源的缓存可能已过期，缺少完整索引时显示破折号。Windows 2K 已检查四个来源的索引副本和[临时库短测](../../tests/SongSelect/library.gd)。[独立选曲预览](../../预览选曲.bat)使用[示例来源](../../game/dev/library_preview.gd)，不修改本机曲库。移动端管理页待验证。

[LibrarySources](../../src/Library/Selection/LibrarySources.cs)在 `user://song-select/sources.json` 保存最多 32 个本机来源、当前来源和最后一个难度标识。从首页进入选曲或重启后默认合并全部已挂载来源，保留上次难度。没有挂载时使用内置曲目。本次选曲中切到内置曲目后可返回先前浏览的来源和难度。旧配置没有记录返回来源或原挂载已被移除时，返回全部剩余挂载。Windows 已用[临时曲库](../../tests/SongSelect/drop.gd)验证单谱和合并曲库往返。移动设备只能挂载应用有权访问的路径。

### 自动发现本机曲库

Windows 打开管理页即[后台查找](../../src/Library/Discovery/LocalLibraries.cs)，也可点「扫描本机」。[搜索范围](../../src/Library/Discovery/ClientInstallations.cs)含固定盘根目录、Games、Game、音游、BMS、常用用户目录、程序目录、Steam 库和已挂载来源附近。按客户端名筛选，独立 BMS 文件夹只做有限抽查。可发现 Quaver、Etterna、StepMania、OutFox、Malody、O2Jam 和 DJMAX 的常用谱面目录。未识别的便携版可点「定位客户端」指定安装目录，识别后在 `user://song-select/client-folders.json` 记住最多 32 个安装位置。已有谱面文件夹也能直接用「添加目录」挂载。

[LR2 与 beatoraja 目录解析](../../src/Library/Discovery/BmsFolders.cs)检查 LR2 的 `LR2files/Config/config.xml`、beatoraja 的 [config_sys.json 或 config.json 中的 bmsroot](https://github.com/exch-bms2/beatoraja/blob/master/src/bms/player/beatoraja/Config.java)。无可用配置时通过 [Windows 自带 SQLite](../../platform/windows/Library/BmsDatabase.cs)只读查询 `LR2files/Database/song.db` 或 `songdata.db` 中的路径。嵌套歌包归入其父目录，两个客户端共用的相同目录只挂载一次。离线目录、非标准配置和未写回主数据库的更改可能无法识别。

点「挂载」或「全部挂载」才加入曲库。使用中的目录由[文件监听](../../src/Library/LibraryWatcher.cs)同步增删改，管理页刷新统计，选曲页在空闲时接收合并索引。原客户端增设或迁移根目录后重新扫描并选择挂载，旧来源不会自动删除。同步仅针对本机谱面与关联资源，不修改第三方数据库、成绩和设置。

[随机选曲绘](../../src/Library/Selection/SourceArtwork.cs)按歌曲取样，已知封面与待解析的 stable 谱面各最多保留 8 个候选。[全部曲库](../../game/bridge/LibraryInventory.cs)每次打开时随机安排来源读取顺序，列表顺序保持不变。[曲绘加载](../../game/bridge/LibraryJackets.cs)逐张尝试候选，成功后保留该图，选中单库后只显示该来源的曲绘。切换和关闭时取消旧请求，加载中或无可用曲绘时显示唱片。Windows 2K 示例预览和双库单封面短测已通过。Windows 2K 已检查实库索引副本切换。运行 `dotnet run --project tests/Scan -- --client-libraries` 验证临时配置、SQLite 样例、共用目录去重、曲绘和新增 BMS 同步。实际 LR2、beatoraja 客户端同时运行的情况待验证，移动端未接入此自动发现功能。

### 只读挂载 osu!

Windows 上打开曲库管理时，[发现节点](../../game/bridge/LibraryLocations.cs)在后台探测 osu! 的[常用安装位置](../../src/Library/OsuInstallations.cs)，只检查已保存来源、用户目录、固定盘根目录及其 Games 下的已知目录名。发现后可单独「挂载」或「全部挂载」，也可手动选择自定义位置。关闭页面取消本轮探测。[来源识别](../../src/Library/OsuLibraryLocations.cs)按解析后的目标去重，保留第一次选择的入口以跟踪配置中的路径变化。

- 选「浏览全部」时，[MountedSongs](../../src/Library/Selection/MountedSongs.cs)对每个来源建立独立的[只读挂载](../../src/Library/Selection/MountedSource.cs)，单独浏览时只监听当前来源。同步方向为本机 osu! → YOKKO。歌曲仍由原客户端管理，YOKKO 的索引、收藏、最近游玩、分数和回放保存在自己的用户目录。
- 单库与多库的[选曲索引](../../src/Library/Selection/CombinedSongs.cs)按[物理位置](../../src/Library/Selection/SongLocation.cs)和 osu! MD5 去重。双方都有 SHA-256 时还需一致。[可玩副本](../../src/Library/OsuCopies.cs)优先选已连接的来源，再优先选择能找到主音轨的副本。同等条件下按散谱、lazer、压缩包的顺序选择。全部缺音频时，osu!mania 仍能使用[虚拟音轨](charts.md#osumania-虚拟音轨)进入选曲和回放。音频和采样跟随所选文件。选曲时可合用 stable 的偏移、lazer 的日期和排名信息，原始索引各自独立。不同版本保留各自难度。stable 与 lazer 的在线谱集 ID、艺人和标题一致时，分开保存的 4K、7K 也能合为一首。
- 各来源的文件夹和谱集索引保留自身成员。[收藏夹](../../src/Library/Selection/SongPacks.cs)缺少的难度可按 MD5 从其他来源补齐，按原顺序分组。新版索引额外记录缺失成员的位置，旧版索引在后台核对后补全位置。[本地收藏和最近游玩](../../src/Library/Selection/SongShelves.cs)在收藏或开局时记住整首歌的难度校验值。切换来源后可据此识别同一首歌。难度选择和成绩继续使用[内容标识](../../src/Library/Selection/SongHistory.cs)。

### 打开和更新

- 首次打开时，[最多两个来源并行](../../src/Library/Selection/SourceOpening.cs)，一旦有可玩数据即可浏览。每个来源扫描超过 150 ms 且批次中累计找到至少 16 张可玩谱时，[首批列表](../../src/Library/OpeningScan.cs)先提供最多 256 张可玩谱。首批只保留在内存。150 ms 是开始检查的门槛，实际时间还取决于磁盘、数据库和批次大小。
- 重开先显示上次完整索引，再核对目录、资源、stable 数据库或 lazer Realm。核对期间显示的歌曲可能过期。完全一致时复用原列表。来源断开时保留上次完整索引并提示错误，实际开局仍需要原文件。监听时客户端写入无关记录且核对结果相同，选曲页不会重置。
- 所有来源都有可用索引时，[重开核对](../../src/Library/Selection/CachedVerification.cs)等切歌或切难度停下 1 秒再启动，最多等 6 秒。启动后的前 3 秒，[打开每个来源前](../../src/Library/Selection/SourceOpening.cs)和后台批次之间都等连续输入停下 400 ms 再继续。两个读取线程共用这 3 秒，等待可取消。首次建库、缺少索引的来源和手动重扫立即开始。stable 重新读取数据库后，只有路径、修改时间、MD5 和全部元数据一致才共享已有摘要，星级或偏移变化仍会生效。
- Windows 从首页缓存恢复完整列表时，[SongCatalog](../../game/bridge/SongCatalog.cs)在谱面至少 10,000 张、上次回收后第 1 代至少 16 MiB 且运行时处于交互模式时，在列表可操作前请求一次可选的年轻代回收。运行时可以跳过请求，也可能在加载时暂停。切歌和切难度不会发起此请求。
- [桥接](../../game/bridge/SongCatalog.cs)把版本变更和准备完成通知送回主线程。选曲空闲时用 `PrepareUpdate()` 在后台准备新索引，再用 `Read(focus)` 接收。同步时丢弃旧索引的待处理请求，[试听](../../game/bridge/SongPreview.cs)在音源和播放参数相同时继续播放。游戏进行中、弹窗或收藏夹内部不替换正在使用的索引。释放页面时取消任务并释放监听。重新扫描、下载后打开和从回放启动会等待核对完成。
- Windows 首页首次随机选歌时[共用缓存读取](../../src/Library/Selection/CachedSelection.cs)，只在来源完全匹配、索引完整且不超过 5 万张谱时复用。进入选曲先显示缓存，稍后再核对磁盘。返回首页时取消列表、详情和封面请求，最多保留一份可用的完整曲库及监听 45 秒。快速返回时沿用该曲库和核对进度，切换来源、超时或退出时释放。移动端不预读或保留曲库。

## 拖拽导入

Windows 正式入口的[首页](../../game/app/windows.gd)、[选曲页](../../game/pages/song_select/song_select.gd)和[段位页](dans.md#拖入段位)接收窗口的 `files_dropped` 信号。拖入或用文件选择器打开单个[谱面或曲包](charts.md)时，选曲会定位到导入的难度，并与其他已保存来源合并浏览。重开后保留合并列表和选中的难度。要只看某个来源，在曲库管理中双击该来源。单独拖入目录或客户端数据库仍直接浏览该库。多个有效来源一起拖入，或在曲库管理面板、段位页拖入，始终合并浏览。曲库记录原路径，原文件需留在原处。大量曲包可放进同一个文件夹再拖入，只占一个来源。

- RAR、7z、分卷及加密 ZIP 由 [SharpCompress 读取模块](../../src/Import/PackedCharts.cs)在后台按顺序解码，生成可随机访问的[临时缓存](../../src/Library/PackedChartCache.cs)。原文件名、大小、修改时间和内包位置用于复用，缓存文件名由程序生成，包内文件名只用于查找。单包展开上限 8 GiB，最多保留 48 个缓存，总量目标 8 GiB。缓存淘汰或退出后由系统关闭并释放，转换期间和正在播放时可能额外占用临时空间。全组各卷的大小或修改时间变化时会重新读取。
- [拖放桥](../../game/bridge/FileDrop.cs)在后台[识别文件](../../src/Library/DroppedFiles.cs)，新请求会取消尚未完成的识别。目录、ZIP 与 SMZIP 按谱面和皮肤文件名区分。OSK、Quaver QS、[Malody MSZ / MSP](skins.md#导出与互转) 和单独的 skin.ini、skin.yml、metrics.ini、NoteSkin.lua 进入皮肤导入。单独拖入[皮肤](skins.md)打开皮肤面板，与谱面混拖时优先打开谱面并统计跳过项。皮肤面板和快捷键编辑器保留各自的导入入口。
- [OpenDropAsync](../../src/Library/Selection/MountedSongs.cs)复用扫描和挂载，按拖入顺序接收可玩来源，同一路径不重复添加。没有可用来源时保留原曲库。可附带多份回放或混合目录，[选曲请求](../../game/pages/song_select/catalog_browser.gd)等曲库核对和筛选完成后将整批交给[回放导入](replays.md)。单拖回放目录保留当前曲库。游玩、暂停和结算中不换库。
- 先按[选曲短测](song-select.md#快速验证)设置临时用户目录，再运行 `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/drop.gd`。[窗口信号短测](../../tests/SongSelect/drop.gd)覆盖中文路径、混合拖入、无效曲包、合并去重、皮肤和重开。Windows x64 Debug 已通过，未验证资源管理器手动拖放和移动端。

## 分卷与加密包

- [分卷识别](../../src/Library/ArchiveVolumes.cs)按同一目录、前缀和编号归组。支持 `.part1.rar`、`.part01.rar`、`.rar + .r00`、`.z01 + .zip`、`.7z.001`、`.zip.001`、`.rar.001` 和原生 ZIP 曲包的数字分卷。可拖其中一卷或多卷，整组只登记一次。分卷需位于文件系统同一目录，最多扫描 4096 个编号，缺卷时请补齐后再拖入。
- 曲库扫描通过[密码请求](../../src/Library/ArchivePasswordScope.cs)和[窗口桥接](../../game/bridge/ArchivePrompt.cs)唤起[输入框](../../game/pages/song_select/archive_password.gd)。后台等候期间不占用解包锁。可重试或跳过当前包，密码不写入配置或索引。解锁后的内容以明文临时文件供试听和游玩，缓存释放后可能需要重新导入。磁盘索引排除已解锁曲包中的谱面，重启后需再次输入密码。

## 索引与查询

[选曲分组](../../src/Library/Selection/SongGrouping.cs)在后台按难度构建视图。lazer 有对应字段时读取添加日期、上榜日期、排名状态和上次游玩。缺少添加时间的来源使用文件修改时间，缺少排名信息时归入未知。游玩记录合并曲库时间与本机成绩。用户创建的收藏夹随 `shelves.json` 保存难度标识，未挂载的成员仍然保留。

[磁盘索引](../../src/Library/Index/SongIndexCache.cs)保存在 `user://song-select/index/*.ynlib`。按来源独立写临时文件，再原子替换。[快照](../../src/Library/Index/IndexSnapshot.cs)保存[难度摘要](../../src/Library/Index/IndexChart.cs)、资源位置、谱集、收藏夹引用和诊断，重复文本使用[文件内字符串表](../../src/Library/Index/IndexStream.cs)。只保存扫描完整的结果。每来源上限 192 MiB、50 万张谱、10 万个收藏夹和 200 万条收藏关联。超过上限或用户目录不可写时仍可使用内存曲库。不兼容版本、长度或校验和不符时重建。v8 兼容 v3 至 v7 旧索引，首次核对普通 ZIP 时[重新枚举成员](../../src/Library/ArchiveSeed.cs)，复用已知谱面并补入内嵌的 RAR、7z 和原先未识别的 [PMS](charts.md#pms)、[DJMAX](charts.md#djmax) 和 [O2Jam](charts.md#o2jam)。[混合曲包短测](../../tests/Downloads/PmsIndexChecks.cs)检查首次补入与再次复用。旧索引中的 SSC 在首次核对时按[版本对应的跳拍规则](charts.md#跨格式变速)重新读取，保留同包其他格式的摘要。新版摘要带有版本标记，后续同步可以[直接复用](../../tests/Play/SimfileScrollIndexChecks.cs)。旧版 JSONL 摘要首次使用时重新生成，来源设置、收藏和成绩独立保留。

挂载中的本地来源使用 v8 且至少有 512 张谱面时，小批更新通过[基准索引](../../src/Library/Index/IndexBasis.cs)复用未变的难度和谱集。每个来源只保留一份累计的 `.ynlib.delta`，原子替换，和主文件摘要绑定。新增或移除的记录累计超过基准的八分之一或 512 张时重写主文件。增量损坏或不匹配时先显示主文件，随后后台核对。未完成的扫描不写入缓存。

[检索](../../src/Library/Selection/SongSearch.cs)以可玩难度为单位。少于 512 张直接匹配。较大曲库用[位图](../../src/Library/Selection/SongPostings.cs)按字符、相邻字符和在线 ID 缩小范围，[每页最多 2048 张](../../src/Library/Selection/PostingPage.cs)，只存非零的 64 位块。[键数、格式和转盘](../../src/Library/Selection/SongFacets.cs)用独立位图。组合查询中一至两个英文字母的普通词可以直接命中。普通词如 `mani`、`7k` 可由格式名或键数确认，其他候选继续按[查询条件](../../src/Library/Selection/SongTerm.cs)核对[原字段](../../src/Library/Selection/SongText.cs)。多个条件须在同一难度成立，包名可单独满足文本条件。

[搜索分页](../../src/Library/Selection/PostingLayout.cs)复用未变化的连续文本与在线 ID 位图。曲目插入导致整页位置偏移时，查询按当前行号对齐位图。合并副本、键数统计、曲包成员和当前筛选结果仍按最新列表计算。[短测](../../tests/Scan/SearchChecks.cs)将连续插入、删除和原位修改后的检索结果与完整重建对照。

BPM、时长、来源星级、CS、AR、OD、HP 的[连续数值列](../../src/Library/Selection/SongNumbers.cs)按需建立。首次比较时若候选不超过全库的 1/32，直接读取候选的元数据。

全库复用 3 种键数 × 5 种排序的浏览视图和单难度行。大范围筛选时，若各曲组首个可见难度未变，可沿用[原有排序](../../src/Library/Selection/SongOrdering.cs)。[构建分组](../../src/Library/Selection/SongBuckets.cs)时按曲目依次归入对应组别。每份索引另保留最近一种可复用分组的完整成员，搜索时从完整成员筛选。收藏夹随成员变更失效，依赖当前时间、游玩记录、喜爱状态或星级的分组每次重新计算。输入过的关键词和对应结果不会累积。

[选曲格式菜单](song-select.md#打开与操作)通过 `format=` 精确匹配[谱面格式名](../../src/Library/ScanResult.cs)，忽略大小写。例如 `format=BMS`、`format=BMSON` 与 `format=PMS` 分开筛选，曲名、包名中的同名文字不会命中。可用 `format!=Quaver` 排除指定格式。

正式选曲在原始元数据检索之上使用[本机星数](stars.md)筛选和排序。原始索引的星级列继续保留 stable 或 lazer 提供的数值。

## 调用入口

[LibraryMount](../../src/Library/LibraryMount.cs) 每个实例挂一个来源，默认自动同步。stable 和 lazer 可同时挂载，各自保留原有曲包和收藏夹。后台只读本机曲库，不登录、不改写源库。部分压缩包使用临时缓存。

```csharp
using var mount = await LibraryMount.MountAsync(path, cancellationToken: token);
var snapshot = mount.Snapshot;
var sets = snapshot.Sets;
var collections = snapshot.Collections;
if (sets.Count > 0)
{
    var difficulty = sets[0].Difficulties[0];
    var summary = difficulty.Metadata;
    var details = await difficulty.ReadDetailsAsync(token);
}
```

- 调用方在使用期间持有挂载，通过 `Refreshed` 接收刷新结果。回调在工作线程执行，场景操作需转到主线程。取消或目录、数据库读取不完整时保留旧快照。首次和后续结果都要检查 `IsComplete` 和 `Issues`。释放挂载时调用 `Dispose()`。
- `Watching` 和 `WatchError` 表示监听是否可用。传 `autoSync: false` 关闭监听。可随时调用 `RefreshAsync`，手动请求优先。只需一次扫描时调用 [ChartScanner.ScanAsync](../../src/Library/ChartScanner.cs)。选曲层的 `MountedSongs.OpenAsync` 默认使用 `LibraryOpenMode.Verify` 等待核对。交互页面使用 `Browse`，第一次调用 `Read` 后通过 `ShowingBatch` 和 `Validation` 区分首批展示与后台核对。
- [ScanResult](../../src/Library/ScanResult.cs) 中的 `Charts` 是平铺难度列表，保留来源、文件标识、音频、背景和试听资源。普通文件直接读 `LibraryFile.Path`。压缩成员由 `Entry` 定位，外层 ZIP 里另有一层曲包时用 `Container` 标识内包，避免同名歌曲、曲绘、采样和音轨串包。缺失资源为空值。绝对路径和本机分组键不用于跨设备存档。
- [分组索引](../../src/Library/Selection/SongPacks.cs)保留目录、压缩包、收藏夹和 lazer 谱集的成员关系。[选曲页](song-select.md#收藏夹)默认按歌曲展示，收藏夹列表只查询 `PackKind.Collection`。收藏夹只展示精确命中的难度，同一难度只列一次。
- [ChartMetadata](../../src/Core/ChartMetadata.cs) 直接提供曲名、艺人、多语言名称、谱师、难度、键数、物件和长条数、时间、BPM、预览位置、在线 ID。osu! 另有来源、标签、CS、OD、AR、HP 和可用的 stable 或 lazer 星级。需要原文件字段时再调用 [ReadMetadataAsync](../../src/Library/ChartDetails.cs)，只读指定难度并检查内容哈希，内容变更后需重新取快照。[游玩页](play.md)按需读取 1K–20K osu!mania 音符，尚未支持 standard 转谱。

## 曲包与自动同步

[索引记录](../../src/Library/Index/IndexChart.cs)的 BMS 扩展标记 4 包含新版分支、停拍、判定和日文 ZIP 的解析结果。旧标记 3 可先显示，后台校验时仅重读受影响的 BMS 难度及所属曲包，保留其他格式的条目。验证见 [BMS 索引迁移](../../tests/Scan/BmsIndexChecks.cs) 与 `dotnet run --project tests/Scan -- --index`。

[下载谱面](downloads.md)使用 `user://song-select/Downloads` 这个本地来源。[自动导入](../../src/Library/Selection/DownloadImport.cs)在每包通过校验后更新索引、登记来源并记住最后成功的难度，保留其他来源。首次导入前检查 32 个来源的上限，已有下载来源不再占用名额。移除来源保留文件，重新打开该包可在本地恢复挂载。

- [Sets](../../src/Library/BeatmapSet.cs) 对应谱集，按标题排序。lazer 使用本地谱集 GUID。挂有 stable 数据库的本地 osu! 谱面按实际曲包目录归组。BMS 按目录归组。SM / SSC 按目录、艺人和标题归组，同一首曲子的不同难度可以使用不同音轨。其余散谱和曲包按格式、所在目录及谱集 ID 区分，缺少 ID 时按艺人、标题和音频名分组。难度按模式、键数、已有星级、OD、级别和物件数排列。
- [Collections](../../src/Library/OsuCollection.cs) 从 stable 的 collection.db 或 lazer 的 BeatmapCollection 读取。按 osu! MD5 精确匹配难度，保留原顺序和缺失项校验值，优先绑定可玩副本。可直接选择安装目录下由 BeatmapDirectory 指定的一级子目录。跨盘或多级自定义目录请挂载安装目录或数据库，以便同时找到配置和收藏夹。
- [文件监听](../../src/Library/LibraryWatcher.cs)对本地来源在最后一次写入后等 40 ms，连续写入最多合并 150 ms，lazer 仍合并 150 ms。[目录增量](../../src/Library/FolderDelta.cs)仅访问变动的顶层曲包，重查资源，将新行排序后[合并](../../src/Library/ScanOrder.cs)到未变的有序列表。Songs 根目录的单个 OSZ 可单独增删。stable 缩略图变化按谱集 ID 回查对应曲包。溢出、路径变化或根目录散谱变化可触发完整核对。启动时路径不可用会重试挂载，间隔从 500 ms 逐步增长至 30 秒，恢复后重新核对一次。释放挂载时同时取消重试。
- lazer 监听数据库和 files，每 500 ms 额外检查 32 字节数据库头，覆盖只有内存映射提交的情况。变动后重读 Realm 的谱集、难度、元数据和资源引用。[增量检查](../../src/Library/LazerDelta.cs)在连续监听时复用未变的谱面与资源文件记录。遇目录事件、存储迁移或通知丢失时重新核对文件。监听间隔不含实际扫描耗时。
- 核对时按路径、大小和修改时间复用本地摘要，仍检查外部资源。上次完整读取且没有警告、跳过项或变动通知的[压缩包](../../src/Library/ArchiveSeed.cs)可整包复用，含嵌套成员。离线替换且大小和时间戳都保持不变时，普通核对无法识别所有变化。用「重新扫描」触发 `LibraryOpenMode.Rebuild`，重读本地谱面和压缩包，绕过 stable 摘要。lazer 仍从 Realm 读取。

## osu!lazer 目录与故事板

osu! 谱面没有背景事件时，本地谱和曲包会尝试同目录的[常用曲绘文件名](../../src/Library/OsuCover.cs)。stable 数据库摘要等读取详情时再查找。lazer 谱集没有可用的指定背景时，[文件映射](../../src/Library/LazerFiles.cs)最多检查前 128 个文件的根目录图片。标注来源为 BMS 且只含谱面、MP3 / OGG 和一张图片的简单转谱也可使用该图。Windows 已用 `dotnet run --project tests/Scan -- --osu` 验证[本地与 Realm 样例](../../tests/Scan/OsuCoverChecks.cs)，并用实库副本抽查。移动端待测。

可选数据目录、相邻的 `files`、`client.realm`、明确的 `client_*.realm` 或 `storage.ini`。自动定位优先主库，缺少主库时只选唯一的版本库。设置了本地绝对路径 `FullPath` 时跟随该目录，监听和手动刷新都会重新解析路径。目标失联时保留上一份可用快照。开局或[按故事板和视频筛选](storyboard.md#选曲筛选)时按需重读谱集文件表，按原文件名找[故事板、贴图、视频和采样](storyboard.md)。

## osu!stable 数据同步

- 可挂载安装目录、Songs、osu!.exe、osu!.db 或 collection.db。自定义曲库优先选择安装目录或数据库。监听曲包文件、配置、数据库、收藏夹和已存在的 Data/bt 缩略图目录。大目录最多四个后台任务并行，按曲包批次合并结果。
- [StableReader](../../src/Library/StableReader.cs) 按 [osu! 数据库格式](https://github.com/ppy/osu/wiki/Legacy-database-file-structure) 解析新旧星级字段。[StableDatabase](../../src/Library/StableDatabase.cs) 以磁盘文件为准，只有路径和修改时间匹配才直接使用摘要。实际编辑、时间不符或尚未入库的谱面单独解析，按 MD5 关联已知状态。初次加载遇到损坏的数据库可回退到文件扫描。
- 有完整缓存时，[后台核对](../../src/Library/StableCatchUp.cs)先比较 Songs 一级目录和数据库路径，优先检查新增、移除和摘要失效的曲包。涉及超过 256 个目录时直接走并行遍历。中间结果只供选曲，保留原缓存供失败回退。随后仍核对所有目录、压缩包和资源，完整结果才能写入索引。
- 单独更新 osu!.db 时，[目录增量](../../src/Library/FolderDelta.cs)按实际上次收录的文件核对数据库路径。即使路径早已登记、文件稍后才出现，也能在下次数据库更新时补收。摘要失效、音频引用或谱集 ID 变化时重新检查对应曲包。完整解析过的散谱与同时间戳的数据库记录校验值冲突时重读文件。见[临时库短测](../../tests/Scan/StableFixture.cs)。
- 并行遍历至少 256 个一级目录时，[扫描批次](../../src/Library/ScanBuilder.cs)共享本轮 Data/bt 缩略图文件名表，超过十万条或无法枚举时回退到按谱集查询。增量更新不沿用旧表。
- 缓存命中时 `Sha256` 为空，`OsuMd5` 来自 stable。每个工作批次按谱集复用 Data/bt 缩略图查询，[完整曲绘](../../game/bridge/SongCovers.cs)按需解析原谱背景。调用 `ReadDetailsAsync` 校验 MD5，返回包含 SHA-256、原始背景和时间信息的新记录。文件时间戳相同的离线替换仍须核对正文。数据库里的无 Mod 星级、排名状态、游玩标志、评级、音频偏移和下落速度见 `Metadata.Osu.Stable`，默认不应用偏移，可在[偏移面板](studio.md#偏移调节)中启用。
- `StableSync` 统计对应路径、缺失路径、无法索引的记录、额外散谱和直接使用数据库的数量。OSZ 单独计数。扩展名为 .osz 的 HTTP 错误响应在 `SkippedFiles` 中可查。空白草稿可浏览，不能当作有音符的可玩谱。

## 输入与边界

| 入口 | 输入和处理 |
| --- | --- |
| [路径解析](../../src/Library/LibraryPaths.cs) · [目录遍历](../../src/Library/FolderSource.cs) | 指定曲库目录、单个文件、osu!stable 安装目录或 Songs。安装目录优先读当前用户配置，其次读最近修改的 osu!.*.cfg 中的 BeatmapDirectory。递归时跳过重解析点和无关文件。 |
| [本地索引](../../src/Library/ChartIndexer.cs) · [压缩包](../../src/Library/ChartArchive.cs) | 复用缓冲区。单谱上限 16 MiB，外包与内包合计最多 10 万项、128 MiB 谱面。通用 ZIP、RAR、7z 允许一层内包，内包合计最多 2 GiB。大于 64 MiB 的内包通过临时文件读取。包内各谱面独立索引，不接受越界路径。 |
| [可玩格式与曲包](charts.md) · [统一入口](../../src/Import/ChartReader.cs) | BMS 家族（含 BMSON 和 PMS）、DJMAX、O2Jam、Malody Key、Etterna / StepMania、Quaver 与 osu!mania 共用索引。SM / SSC 和 OJN 同一文件按原始难度编号分别缓存、检索和开局。 |
| [Quaver YAML](../../src/Import/QuaverDocument.cs) · [转换](../../src/Import/QuaverReader.cs) | .qua 或 .qp 中的 4K / 7K 无转盘谱。扫描时读取音符摘要和主 BPM，选曲分析或开局时解析[分组变速与长条](play.md#quaver-变速)。用 `format=Quaver sv=yes` 筛选有 [SV 标记](song-select.md#sv-标记)的难度。 |
| [osu!](../../src/Import/OsuReader.cs) | osu!mania 从 CircleSize 取键数，osu!standard 单列且键数留空。太鼓和接水果按原模式收录。空白草稿标记 IsEmpty。记录初始 BPM 和最后物件时间，未推算 standard 滑条尾。 |
| [BMS 语法](../../src/Import/BmsDocument.cs) · [转换](../../src/Import/BmsReader.cs) | BMS 和 [PMS](charts.md#pms) 文本先读 UTF-8，失败后按 CP932。含 BMS 的 [ZIP](../../src/Library/ChartArchive.cs) 在成员名出现 UTF-8 解码替代字符时按 CP932 重新读取目录，扫描与开局共用路径。[BMSON](charts.md#bmson) 使用 UTF-8 JSON，索引归入 BMS 家族，选曲可单搜 `BMSON`。筛选、分组和收藏夹统计使用原谱 `Keys`，5K 与 7K 分开。`scratch=yes` 和 `scratch=no` 按 `HasScratch` 匹配 BMS 家族的带盘和无盘谱面。`LaneCount` 是手动盘总轨数，自动模式取 `Bms(true).Lanes`。索引记录转盘物件数和长盘数，供自动模式扣除。`AudioName` 仅指单个 BGM 候选，选曲不依赖该字段。开局和试听见 [BMS](charts.md#bms)。 |
| [lazer 数据库](../../src/Library/LazerLibrary.cs) · [摘要](../../src/Library/LazerMetadata.cs) · [资源](../../src/Library/LazerFiles.cs) | 传数据目录、client.realm 或相邻的 files 目录。每次只读遍历 Realm，跳过待删除谱集和隐藏难度。正常记录直接使用数据库摘要。MD5 无效、音频名为空或缺少关联对象时，单独读取该谱面正文并核对 SHA-256。跳过缺少文件引用的资源项。源库结构变化可能需要适配。 |

## 快速验证

仓库根目录执行，使用支持 net8.0 的 .NET SDK。首次还原由 [Library 工程](../../src/Library/YokkoNeko.Library.csproj) 引入 Realm 20.1.0，[Import 工程](../../src/Import/YokkoNeko.Import.csproj) 引入 YamlDotNet 18.1.2。无需旧工程、真实曲库或音频设备。

```powershell
dotnet build src/Library -c Release
dotnet run --project tests/Scan -c Release
dotnet run --project tests/Scan -c Release --no-build -- --index
dotnet run --project tests/Scan -c Release --no-build -- --osu
dotnet run --project tests/Scan -c Release --no-build -- --perf
```

[短测](../../tests/Scan/Program.cs)、[stable 同步样本](../../tests/Scan/SyncFixture.cs)、[stable 数据库样本](../../tests/Scan/StableFixture.cs) 和 [临时 Realm 样本](../../tests/Scan/LazerFixture.cs) 验证来源、详情、分组、收藏夹、增删改名、取消、断开和资源定位。追加 `-- --inspect <曲库路径>` 可只读检查指定库并抽读一张谱面。

`--osu` 运行[双库短测](../../tests/Scan/OsuMountChecks.cs)、[副本与缺失字段短测](../../tests/Scan/OsuCompatibilityChecks.cs)和 [stable 数据库样本](../../tests/Scan/StableFixture.cs)，检查只读、别名、同库和跨库去重、两库新增、跨库收藏、来源切换、音频缺失与恢复、独立采样及超长谱面。[独立写入进程](../../tests/Scan/LiveLazerChecks.cs)保持临时 Realm 打开，只向数据库提交一首歌，验证无需退出客户端即可同步。实际安装的只读首批验证见[选曲页面短测](song-select.md#快速验证)。

`--index` 单独运行[索引恢复](../../tests/Scan/IndexChecks.cs)、[检索对照](../../tests/Scan/SearchChecks.cs)和[筛选后排序、取消及失效检查](../../tests/Scan/SearchOrderChecks.cs)。[性能短测](../../tests/Scan/LibraryPerformance.cs)用临时用户目录。`--perf` 默认生成[5 万曲组、10 万难度](../../tests/Scan/LibrarySample.cs)，先测首次调用，再报告后续 9 次查询的中位数、最大值和调用线程分配量。传 `--perf <曲库路径>` 比较首次扫描、重开和后台核对，每次打开限时 10 秒。大库只测首批用 `--first <曲库路径>`，限时 5 秒。

以下为 Windows x64、Ryzen 9 9950X3D、.NET 8 Release 短测记录。合成库对照在两个独立进程中设置 `DOTNET_TieredCompilation=0`，减少不同查询预热程度的影响。时间只包含曲库调用，不含界面、试听或设备延迟。

| 场景 | 结果 |
| --- | --- |
| 合成库建内存索引 | 本轮前后分别为 63.8 和 66.0 ms，输入数据之外的托管内存为 10.9 和 10.8 MiB。未计后续按需创建的数值列和视图 |
| 合成库查询 | `m`、`ma` 和全库命中的 `format=osu!mania` 重复查询中位数均低于 0.01 ms。已按艺人排序后筛选 `bpm>=120` 匹配 37,480 首，中位数从 19.34 降至 0.93 ms |
| 合成库分组 | 首次按艺人分组从 51.3 降至 25.3 ms。按键数分组并筛选 `bpm>=120` 首次从 52.0 降至 16.4 ms，重复查询中位数 2.43 ms |
| 合成库星级范围 | 无 Mod 且都有 osu! 来源星级。4–7 星筛选均匹配 28,572 首，中位数从 22.33 降至 2.12 ms。全库按星级排序后筛选 4K、3–6 星，从 17.83 降至 1.41 ms |
| 合成库星级排序 | 首次全库排序从 50.2 降至 37.6 ms。重复排序复用完整顺序，中位数低于 0.01 ms，每次分配从 11,601,024 降至 344 B。未计入缺失评级的读谱与计算时间 |
| 三来源缓存副本，34,768 张可玩谱 | 首页预读和合并完成后，回收后存活的托管内存增量从 64.5 降至 60.9 MiB。首次载入星级缓存的累计分配从 32.8 降至 19.4 MiB。独立曲库进程测量，未启动 Godot 或重新扫描原库 |
| lazer 实库 3,156 首、7,554 张可玩谱 | 首批 185 ms，全量约 1.72 秒，重开 25 ms，含后台核对约 541 ms，索引约 3.44 MiB。首批切到完整列表后选中难度保留 |
| stable 实库首次打开 | 约 277 ms 列出首批 45 首、139 张可玩谱。本轮短测未等到大库全量完成 |
| stable 机械硬盘与旧缓存副本 | Windows x64 Release，7,911 个曲包目录。两次从打开到选曲索引可读为 282–385 ms，含 1 秒避让后 1.90–2.12 秒补入 5 张新谱。临时结果未写盘。未计 Godot 绘制，未等待全盘核对 |
| stable 临时库在线新增 | Windows x64，Godot 4.6.3 .NET Debug 无窗口，7,500 首、30,000 张谱，试听替身。从写完文件到选曲列表更新，单首 273–316 → 99–121 ms，已有歌曲加难度 282 → 97 ms，批量 10 首 263 → 104 ms。累计新增 14 张谱后主文件 9,000,453 字节未重写，增量 158,251 字节 |
| stable 数据库事件回放 | Windows x64 Release，用实库旧索引和新数据库补入 5 张，3 次从处理事件到选曲索引可读为 284–561 ms，含写缓存 8–20 ms。30,277 张可选谱中复用 28,672 张的文本索引。不含监听等待与界面绘制 |
| stable b20261228.1 客户端连续导入 | Windows x64，机械硬盘上的独立客户端副本，Godot 4.6.3 .NET Debug 无窗口选曲页，试听替身。另挂 3 万谱面的模拟库。间隔 464–518 ms 交给客户端 5 个 OSZ，合计 7 张 4K、7K 谱。从提交到列表更新 352–422 ms，从 Songs 出现 OSZ 到更新 167–198 ms。选中项保持，30,028 → 30,035 张。解包后 7 张 MD5、音频路径和读谱均通过，重开选曲页仍各出现一次。独立客户端数据库和磁盘均为 97 张 |

Windows x64 上另用 Godot 4.6.3 .NET Debug 无窗口运行选曲页，临时配置同时挂载本机三个来源。两次测量中发现耗时约 30 ms，点击「全部挂载」到第一首可选为 105–138 ms，约 1.27–1.55 秒时可选 3,199 首，仍在扫描。临时 stable 写入到页面更新约 185 ms。独立进程只提交 Realm 的 Release 短测约 0.66 秒进入曲库快照。

上述实库结果受存储、文件缓存、曲库内容和并发负载影响。连续导入只测了短批次，未验证真实客户端长时间并发写入、移动端授权、Realm 导出或 AOT。
