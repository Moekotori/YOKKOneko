# 曲库扫描与同步

[返回项目地图](../../MAP.md) · [平台与换机](platforms.md)

## 正式选曲

从首页曲库或选曲来源菜单打开[来源管理](../../game/pages/song_select/sources.gd)。[LibrarySources](../../src/Library/Selection/LibrarySources.cs)在 `user://song-select/sources.json` 保存最多 32 个本机来源、当前来源和最后一个难度标识。支持单独浏览、合并浏览、重新扫描和移除引用，移除不会删除原文件。首次使用内置曲目。移动设备只能挂载应用有权访问的路径。

[MountedSongs](../../src/Library/Selection/MountedSongs.cs)按活动来源创建挂载，重叠目录按难度去重。监听变更时只递增版本，等选曲空闲后再接收整份索引。进入游戏、弹窗或图包内部时不替换正在使用的索引，退出页面释放监听。手动刷新可用于不支持监听的设备和目录。

本地及压缩包摘要缓存在 `user://song-select/index`，每来源最多 10 万行、96 MiB。命中缓存仍核对路径、大小、修改时间并重新解析资源引用。损坏或版本不符时重建。stable 数据库摘要和 lazer Realm 每次重新读取。相关短测见 [LibraryChecks](../../tests/Play/LibraryChecks.cs)。

## 调用入口

[LibraryMount](../../src/Library/LibraryMount.cs) 每个实例挂一个来源，默认自动同步。stable 和 lazer 可同时挂载，各自保留原有曲包和收藏夹。后台只读本机曲库，不登录、不复制曲包、不落盘解压、不改写源库。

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
- `Watching` 和 `WatchError` 表示监听是否可用。传 `autoSync: false` 关闭监听。可随时调用 `RefreshAsync`，手动请求优先。只需一次扫描时调用 [ChartScanner.ScanAsync](../../src/Library/ChartScanner.cs)。可传上次快照复用同路径、大小和修改时间未变的本地谱面摘要。[选曲来源](../../src/Library/Selection/LibrarySources.cs)可缓存本地与压缩包的可用摘要，lazer 重新读取数据库。
- [ScanResult](../../src/Library/ScanResult.cs) 中的 `Charts` 是平铺难度列表，保留来源、文件标识、音频、背景和试听资源。普通文件直接读 `LibraryFile.Path`。压缩成员由 `Entry` 定位，外层 ZIP 里另有一层曲包时用 `Container` 标识内包，避免同名歌曲、曲绘、采样和音轨串包。缺失资源为空值。绝对路径和本机分组键不用于跨设备存档。
- [选曲图包](../../src/Library/Selection/SongPacks.cs)从扫描快照生成目录、压缩包、收藏夹和 lazer 谱集视图，使用可玩难度的原索引。收藏夹只展示精确命中的难度，同一难度只列一次。分组与导航见[选曲页](song-select.md#图包)。
- [ChartMetadata](../../src/Core/ChartMetadata.cs) 直接提供曲名、艺人、多语言名称、谱师、难度、键数、物件和长条数、时间、BPM、预览位置、在线 ID。osu! 另有来源、标签、CS、OD、AR、HP 和可用的 stable 或 lazer 星级。需要原文件字段时再调用 [ReadMetadataAsync](../../src/Library/ChartDetails.cs)，只读指定难度并检查内容哈希，内容变更后需重新取快照。[游玩页](play.md)按需读取 4K / 7K 音符，尚未支持 standard 转谱。

## 曲包与自动同步

[下载谱面](downloads.md)使用独立的本地来源，共用目录扫描、图包索引与上次难度恢复。移除来源保留已下载的文件。

- [Sets](../../src/Library/BeatmapSet.cs) 对应谱集，按标题排序。lazer 使用本地谱集 GUID。挂有 stable 数据库的本地 osu! 谱面按实际曲包目录归组。BMS 按目录归组。SM / SSC 按目录、艺人和标题归组，同一首曲子的不同难度可以使用不同音轨。其余散谱和曲包按格式、所在目录及谱集 ID 区分，缺少 ID 时按艺人、标题和音频名分组。难度按模式、键数、已有星级、OD、级别和物件数排列。
- [Collections](../../src/Library/OsuCollection.cs) 从 stable 的 collection.db 或 lazer 的 BeatmapCollection 读取。按 osu! MD5 精确匹配难度，保留原顺序和缺失项校验值，重复副本优先使用已解包文件。自定义 Songs 目录应挂载 stable 安装目录，以便同时找到配置和收藏夹。
- [文件监听](../../src/Library/LibraryWatcher.cs) 合并约 150 ms 内的通知。[目录增量](../../src/Library/FolderDelta.cs) 仅访问变动的顶层曲包，重查资源，复用其余曲包。溢出、路径变化或根目录散谱变化可触发完整核对。lazer 监听数据库和 files，另每 2 秒检查一次数据库头以发现内存映射写入，变动后重读 Realm 索引。监听间隔不含实际扫描耗时。

## osu!lazer 目录与故事板

可选数据目录、相邻的 `files`、`client.realm`、明确的 `client_*.realm` 或 `storage.ini`。自动定位优先主库，缺少主库时只选唯一的版本库。设置了本地绝对路径 `FullPath` 时跟随该目录，监听和手动刷新都会重新解析路径。目标失联时保留上一份可用快照。谱集文件表只在开局时按所选谱集重读，按原文件名找[故事板、贴图、视频和采样](storyboard.md)。

## osu!stable 数据同步

- 可挂载安装目录、Songs、osu!.exe、osu!.db 或 collection.db。自定义曲库优先选择安装目录或数据库。监听曲包文件、配置、数据库、收藏夹和已存在的 Data/bt 缩略图目录。大目录最多四个后台任务并行，按曲包批次合并结果。
- [StableReader](../../src/Library/StableReader.cs) 按 [osu! 数据库格式](https://github.com/ppy/osu/wiki/Legacy-database-file-structure) 解析新旧星级字段。[StableDatabase](../../src/Library/StableDatabase.cs) 以磁盘文件为准，只有路径和修改时间匹配才直接使用摘要。实际编辑、时间不符或尚未入库的谱面单独解析，按 MD5 关联已知状态。初次加载遇到损坏的数据库可回退到文件扫描。
- 缓存命中时 `Sha256` 为空，`OsuMd5` 来自 stable。每个工作批次按谱集复用 Data/bt 缩略图查询，[完整曲绘](../../game/bridge/SongCovers.cs)按需解析原谱背景。调用 `ReadDetailsAsync` 校验 MD5，返回包含 SHA-256、原始背景和时间信息的新记录。文件时间戳相同的离线替换仍须核对正文。数据库里的无 Mod 星级、排名状态、游玩标志、评级、音频偏移和下落速度见 `Metadata.Osu.Stable`，默认不应用偏移，可在[开局调校](play.md)中启用。
- `StableSync` 统计对应路径、缺失路径、无法索引的记录、额外散谱和直接使用数据库的数量。OSZ 单独计数。扩展名为 .osz 的 HTTP 错误响应在 `SkippedFiles` 中可查。空白草稿可浏览，不能当作有音符的可玩谱。

## 输入与边界

| 入口 | 输入和处理 |
| --- | --- |
| [路径解析](../../src/Library/LibraryPaths.cs) · [目录遍历](../../src/Library/FolderSource.cs) | 指定曲库目录、单个文件、osu!stable 安装目录或 Songs。安装目录优先读当前用户配置，其次读最近修改的 osu!.*.cfg 中的 BeatmapDirectory。递归时跳过重解析点和无关文件。 |
| [本地索引](../../src/Library/ChartIndexer.cs) · [压缩包](../../src/Library/ChartArchive.cs) | 复用缓冲区。单谱上限 16 MiB，外包与内包合计最多 10 万项、128 MiB 谱面。通用 ZIP 允许一层内包，单个内包最多 64 MiB，内包合计最多 2 GiB。包内各谱面独立索引，不接受越界路径。 |
| [五种可玩格式与曲包](charts.md) · [统一入口](../../src/Import/ChartReader.cs) | BMS、Malody Key、Etterna / StepMania、Quaver 与 osu!mania 共用索引。SM / SSC 同一文件按原始难度编号分别缓存、检索和开局。 |
| [Quaver YAML](../../src/Import/QuaverDocument.cs) · [转换](../../src/Import/QuaverReader.cs) | .qua 或 .qp 中的 4K / 7K 无转盘谱。扫描时读取音符摘要和主 BPM，开局时解析[分组变速与长条](play.md#quaver-变速)。 |
| [osu!](../../src/Import/OsuReader.cs) | osu!mania 从 CircleSize 取键数，osu!standard 单列且键数留空。太鼓和接水果按原模式收录。空白草稿标记 IsEmpty。记录初始 BPM 和最后物件时间，未推算 standard 滑条尾。 |
| [BMS 语法](../../src/Import/BmsDocument.cs) · [转换](../../src/Import/BmsReader.cs) | UTF-8，失败后按 CP932。`Keys` 保留推断出的源键数，`PlayKeys` 指游戏布局。`HasScratch`、`BmsRank`、`HasBmsSamples` 记录转盘、判定等级和采样声明。`AudioName` 仅指单个 BGM 候选，选曲不依赖该字段。开局和试听见 [BMS](charts.md#bms)。 |
| [lazer 数据库](../../src/Library/LazerLibrary.cs) · [摘要](../../src/Library/LazerMetadata.cs) · [资源](../../src/Library/LazerFiles.cs) | 传数据目录、client.realm 或相邻的 files 目录。每次只读遍历 Realm，跳过待删除谱集和隐藏难度。使用数据库的 SHA-256、常用 BPM 和可玩时长，按谱集解析资源哈希，检查文件存在，不打开每个谱面正文。源库结构变化可能需要适配。 |

## 快速验证

仓库根目录执行，使用支持 net8.0 的 .NET SDK。首次还原由 [Library 工程](../../src/Library/YokkoNeko.Library.csproj) 引入 Realm 20.1.0，[Import 工程](../../src/Import/YokkoNeko.Import.csproj) 引入 YamlDotNet 18.1.2。无需旧工程、真实曲库或音频设备。

```powershell
dotnet build src/Library -c Release
dotnet run --project tests/Scan -c Release
```

[短测](../../tests/Scan/Program.cs)、[stable 同步样本](../../tests/Scan/SyncFixture.cs)、[stable 数据库样本](../../tests/Scan/StableFixture.cs) 和 [临时 Realm 样本](../../tests/Scan/LazerFixture.cs) 验证来源、详情、分组、收藏夹、增删改名、取消、断开和资源定位。追加 `-- --inspect <曲库路径>` 可只读检查指定库并抽读一张谱面。

Windows x64、Ryzen 9 9950X3D、Release，本机 stable 20261118 文件缓存预热后一次只读挂载约 3.08 秒。32,405 张中有 32,250 张与数据库路径匹配，122 张为额外散谱，33 张来自压缩包。四种模式各抽读一张原谱。另验证过本机 lazer 只读挂载。未验证真实客户端持续并发写入、移动端授权、Realm 导出或 AOT。
