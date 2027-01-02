# 星数

[返回项目地图](../../MAP.md) · [选曲](song-select.md) · [练习和成绩](studio.md) · [曲库](library.md)

## 使用

- 本地选曲默认使用 **osu!mania**。无 Mod 且有来源星数时沿用导入值。其余由[本地计算器](../../src/Core/Play/ManiaStars.cs)按列和整体应变、长条重叠、每 400 ms 的峰值计算。点顶栏的星形图标或算法名，在[下拉菜单](../../game/pages/song_select/popovers.tscn)选 osu!mania、Sunny（Star Rating Rebirth）或 [Etterna MSD](#etterna-msd)，选择后立即刷新。[设置](../../game/app/play_tuning.gd)保存在 `user://play-tuning.cfg`。旧版选了 Neko 时自动使用 osu!mania。
- 难度卡、详情和顶栏悬停提示显示当前 Mod 下的两位小数。难度排序和 `stars`、`star`、`sr` 查询按提交筛选时的倍率计算。例子为 `keys=4 sr>=3.5 sr<5`。按难度排序时，每个难度单独占一行，所有歌曲一起按星数从低到高排列。提示里保留可用的来源星级、OD 或 LV。[在线下载](downloads.md)仍按远端提供的难度筛选。
- 选曲[星级滑杆](../../game/pages/song_select/star_range.gd)每格 0.1 星，最低 0.0，最高 10.0 或 ∞。两端至少相隔一格，拖过另一端时会推动它。设定有限上限后，拖动中间彩条可在 0.0 到 10.0 星内等宽平移。[导航](../../game/pages/song_select/navigation.gd)在各列表和收藏夹之间共用区间，切换曲库或星数算法时清除。区间组合为 `sr>=` 和 `sr<=` 条件，与搜索框内容取交集。无上下限时保留未评级谱面。
- 切换算法会保留键数和搜索词。按曲名浏览时，旧滑杆范围不会触发批量分析，只按需更新当前和可见难度。手输的 `sr` 条件、难度排序和星级分组仍需补齐候选谱面的评级。只改倍速或其他 Mod 时保留滑杆范围。
- 单独调倍速时保留当前选曲、结果和顺序，只更新当前谱和可见卡片的评级。此时卡片数值可能超出原区间。返回选曲时沿用原筛选倍率，修改搜索词、星级区间、键数、列表、排序或分组后按新倍率查询。
- 拖动时结果数和列表一起刷新。[曲库请求](../../game/pages/song_select/catalog_browser.gd)用 30 ms 定时器合并连续移动。如果上一档还没返回首批结果，保留最新范围，等首批显示后再查。松手、抬指和重置时立即提交尚未查询的范围。
- [单局](../../src/Runtime/Play/PlaySession.cs)按完整谱面计算，练习截取不改变星数。结算和本机成绩保存实际算法和数值。[个人趋势](../../src/Library/Selection/PlayerStats.cs)按当前算法分开计算。旧成绩的已有星数归 Neko，原始成绩和总局数不变。

## Etterna MSD

[精确筛选](training.md#精确筛选)使用各倍率的谱面难度。个人数据中的 [SSR 与 Rating](training.md#七维能力)单独读取已保存成绩，不受星数算法切换影响。

- Windows x64 的 4K / 7K 谱面可选 **Etterna MSD**，包括 SM、SSC 和其他来源的谱面。按当前转谱与倍速使用 [MinaCalc v515](../../native/minacalc/README.md) 的 Overall，和[键型雷达](song-select.md#键型分析)共用结果。SM / SSC 的 METER 仍显示原谱标注。
- 选中后，排序、分组、`sr` 和滑杆使用原始 MSD。滑杆每格 0.5，范围 0–50 或 ∞。每 5 MSD 对应一格难度刻度，配色与下载页一致。使用其他算法也能查 `keys=4 msd>=18 msd<22`，可叠加 `sr` 和 `pattern` 条件。
- 7K 使用 YOKKO 的[中键分配](../../native/minacalc/README.md#7k-中键)，纯中键谱也可评级。按当前播放速度，间隔不超过 230 ms 的中键纵连由同一只手承担。每个起键只计一次。起键不足八行、缺原生库或无有效结果时显示「—」。未评级谱排在末尾，不参与 MSD 数值筛选和个人趋势。移动端隐藏此算法。7K 无 Mod 缓存单独更新版号，4K 沿用原缓存。

## 难度颜色

[共用色标](../../game/themes/difficulty_colors.gd)采用 osu!lazer 的星级色阶。选曲徽章和谱集色条从蓝、青、绿、黄逐渐过渡到红、紫和深蓝。6.50 星起徽章改用金字，9 星起用黑底，文字随星数从黄变到紫。等待计算和无评级时显示灰色。深色背景上的数字和刻度会适当提亮。

选曲详情、难度行和下载详情共用[星级徽章](../../game/components/difficulty/badge.gd)。当前难度使用[实色底](../../game/components/difficulty/badge.svg)，其他难度只显示彩色星号和数字。[选中行](../../game/pages/song_select/level_card.gd)用小三角和[浅色底纹](../../game/pages/song_select/level_surface.gdshader)标记。[难度刻度](../../game/pages/song_select/level_meter.gdshader)每格一星，末格按小数填充，超过十星看徽章数值。

[下载筛选条](../../game/pages/downloads/rating_range.gd)按实际量程放置色标。[下载页](../../game/pages/downloads/style.gd)直接使用 osu! 星数，BMS 等级乘 0.55、Quaver DR 和 Etterna MSD 乘 0.2 后取色。换算只影响颜色，保留原始数值和筛选条件。

## 计算和缓存

- [批量读谱](../../src/Library/Selection/PlayableCache.cs)保留文件校验，按索引物量预留最多 32768 个音符的初始空间，实际数量仍由解析器确定。[osu!mania](../../src/Import/OsuReader.cs)保留音符、长条和变速时序，跳过键音绑定、节拍配色和故事板读取。精简谱面不写入试听缓存。无叠键时星级和键型分析共用[逐行归并](../../src/Core/Play/NoteRows.cs)，按时间和列号读取已排序的轨道，叠键沿用原排序。
- [批量分析](../../src/Library/Selection/RatingBatch.cs)在 Windows 有至少 16 张待处理谱时使用最多一半逻辑处理器，通常上限 4 个低优先级线程，Sunny 上限 2 个。媒体检查、移动端、小批次和只有一个可用工作线程时顺序执行。每个曲库同时只运行一批。切歌或切难度后 220 ms 暂停领取新谱，已开始的读取和计算可完成。前台预览和开局独立于批量队列，后台读谱不淘汰预览缓存。
- [选曲页](../../game/pages/song_select/song_select.gd)离开时通过 [CancelFilter](../../game/bridge/SongCatalog.cs) 取消批量任务，不在主线程等待读盘或原生计算返回。已进入的同步调用返回后检查取消标记。无 Mod 大库单独筛选或排序星级时优先恢复缓存，进度只统计剩余任务。批量评级每 32 项合并追加，结束或取消时写完余项。
- [算法缓存](../../src/Library/Selection/StarProjections.cs)为 osu!mania、Sunny、Etterna MSD 各按需保留一份评级。切回时立即复用已完成的难度，中断的批次只补缺项。手输 `msd` 和切换到 Etterna MSD 共用结果。更换曲库快照、Mod（含倍速和随机种子）、自动盘或计算器时新建一组缓存。
- [选曲评级](../../src/Library/Selection/SongRatingSelection.cs)区分当前显示和上次筛选使用的评级。连续调速最多额外保留上一份筛选缓存，已有筛选任务按原倍率继续。改动其他 Mod、算法、自动盘或计算器时重新筛选，切换曲库快照或退回首页时解除对旧筛选缓存的引用。
- ALL 下按曲名或难度浏览全部键数、4K 或 7K 时，每种算法最多保留一个[已完成的星级区间](../../src/Library/Selection/StarRangeView.cs)。仅调整滑杆时跳过已完成的待算检查。有完整难度顺序时用二分查找定位区间，从全键顺序中最多缓存最近一种键数的子集。读取详情导致来源评级失效时同时清除区间和排序。
- [待算列表](../../src/Library/Selection/PendingRatings.cs)使用数组池，收藏夹内按难度编号去重。大库拖动滑杆时，同一算法会记住预查缓存未命中的难度，后台真正读谱前仍会核对后来写入的评级。
- 大范围无 Mod 的 osu!mania 查询按需建立来源星级列。每种算法各保留一份完整的[星级排序](../../src/Library/Selection/StarOrder.cs)，筛选可复用其中的单难度行。收藏夹和最近游玩保留各自的同分顺序。已知星级不匹配时跳过该难度的 SV、视频和键型读取。按星级排序还有至少 128 张谱待计算时，先发布临时列表，未评级项靠后。临时顺序不进入缓存。
- [可见星级](../../src/Library/Selection/SongStars.cs)等待 85 ms 后优先处理当前难度。替换未完成的请求时，仍按时读取已有缓存，未命中则再等 225 ms 才读谱计算。周围未缓存的难度在当前难度之后再等 240 ms，替换请求时改为 400 ms。新选择会取消上一批。
- 同一组算法共享键型标签和[转谱缓存](../../src/Library/Selection/PlayableCache.cs)。选曲预览和可见星级共享已排列的列，按最近使用顺序保留最多 6 张、合计 80,000 个音符。首个预览计算星级时也复用同一份起键行。
- [开局](../../game/bridge/PlayBridge.cs)仍经 [PlayFiles](../../src/Library/PlayFiles.cs)校验文件内容并读取完整资源，复用列时绑定本次故事板与采样。播放外部或本地回放时使用录制的排列与 Mod。大谱、缓存未命中和自动演奏参数不匹配时按原流程转谱。缓存不写入磁盘。

- [ChartDifficulty](../../src/Core/Play/ChartDifficulty.cs)接收转谱后的谱面。[SunnyStars](../../src/Core/Play/SunnyStars.cs)把轨道、起键、长条尾和 OD 传给 [StarRatingRebirth 0.1.1](https://github.com/zzzzv/StarRatingRebirth)，对应 [sunnyxxy 的 2025-04-15 算法](https://github.com/sunnyxxy/Star-Rating-Rebirth)。[Core 工程](../../src/Core/YokkoNeko.Core.csproj)从 NuGet 还原纯托管依赖，并带上[第三方声明](../../src/Core/StarRatingRebirth.NOTICE.txt)。运行时无需 Python 或其他游戏的安装目录。
- 固定倍速对头尾分别除以播放倍率并向下取整，渐变速按头尾间隔换算，自适应速度取初速。使用谱面 OD 或 DA 指定的 OD。地雷跳过，滚条按长条、抬键按单点估算。判定预设、显示流速和画面偏移不参与星数计算。
- 谱面超过 10 轨、超出 Sunny 计算预算（非地雷音符数与普通长条数之和乘轨数超过 240000）或 Sunny 无法给出有效结果时，该谱面改用本地 osu!mania 计算，并按实际算法显示和保存。[星数缓存](../../src/Library/Selection/StarCache.cs)会跳过旧版的 Neko 估算，保留其余有效结果。文件读失败显示短横线，星数筛选跳过该难度。
- [SongStars](../../src/Library/Selection/SongStars.cs)在 osu!mania 无 Mod 时直接读取索引中有效的来源星数，供筛选、排序、分组和卡片共用。SV、密度等详情继续按需计算。[RatedSongQuery](../../src/Library/Selection/RatedSongQuery.cs)先按文本、键数等缩小候选，星级筛选先显示已有评级的匹配项。缺少评级时在后台补算，计算期间显示进度，结果数可能继续增加。新查询替换旧查询时丢弃旧任务结果，离开选曲停止后续计算。
- [缓存](../../src/Library/Selection/StarCache.cs)仅将无 Mod 结果写入 `user://song-select/stars-v2.jsonl`，按算法、格式、自动盘、内容摘要和难度编号区分，最多 125000 项。v2 保存[自动识别的 SV 标记](song-select.md#sv-标记)，缺少该字段的 v1 缓存按需重算。当前分类版本为 `SvRevision = 3`。[读取时](../../src/Library/Selection/StarCacheReader.cs)跳过旧版自动标为 SV 的记录，按需重算并写入 `SvRevision`，旧版非 SV 记录继续复用。转谱规则或算法变化时需更新缓存版本。带 Mod 的结果只保留在当前选曲快照。

- [星级缓存读取](../../src/Library/Selection/StarCacheReader.cs)按 64 KiB 分块处理 UTF-8。快速切歌取消后，文件长度和修改时间不变时从未完成的行继续。选曲缓存到期后释放字典，下一次按需重读。[星级筛选](../../src/Library/Selection/RatedGroups.cs)复用整组命中的难度列表，部分命中时只复制匹配项。

## 快速验证

Windows x64、Ryzen 9 9950X3D、Release，4K 和 7K 各 192 张本地 osu!mania 实谱，共 888631 个音符。以 1.1 倍速用 osu!mania 算法执行 `sr>=0` 和难度排序，4 个工作线程，每次新建评级，文件预热后三次中位耗时从 184.3 ms 降到 88.7 ms，累计托管分配中位数从 271.4 MiB 降到 181.6 MiB。384 份评级与排序逐项相同。此项不含界面、冷盘、整库和移动端。读谱对照见[星级短测](../../tests/Play/StarChecks.cs)。

Windows x64、Ryzen 9 9950X3D、Release，运行[曲库短测](library.md#快速验证)的 `--perf`，5 万曲组、10 万合成难度，连续移动两端 9 次。按曲名浏览全部键数的查询中位数从 8.49 ms 降至 2.37 ms，已有完整顺序时按难度浏览 4K 从 6.01 ms 降至 0.043 ms。两组各累计返回 207146 行，与改动前一致。空评级缓存下，5 万张待计算的 4K 谱面在首批结果返回时取消，第二次改变范围时查询线程分配从 13327624 B 降至 2856 B。此项不含读谱、算星、界面绘制或真实曲库磁盘耗时。[排序对照](../../tests/Scan/SearchOrderChecks.cs)覆盖小数舍入、切换键数、空区间和来源评级失效。

下方原生测试包含[批量分析短测](../../tests/Play/RatingBatchChecks.cs)，覆盖并行、后台繁忙时准备另一张谱、取消、顺序和缓存重开。Windows x64、Ryzen 9 9950X3D、Release，用 4K / 7K 各 64 张实谱预热文件、清空临时评级缓存。逐张读取并按次装卸 DLL、单项追加约 717 ms，复用 DLL 后逐张处理约 400 ms，四线程 MSD 筛选两次分别为 122 和 97 ms。总分与七轴逐项相同。未测整库冷盘、实机游玩帧时间和移动端。

Windows x64 用 17,857 条评级的缓存副本做中断续读，结果与完整读取逐条一致。[曲库性能短测](library.md#快速验证)包含大库星级滑杆使用的范围查询。

Windows x64 构建 [MinaCalc](../../scripts/build-minacalc.ps1) 后运行 `dotnet run --project tests/Play -- --patterns --native`。已用 [4K SM 和 7K SSC 样例](../../tests/Play/EtternaRatingChecks.cs)验证原生评分。[7K 中键对照](../../tests/Play/SevenKeyThumbChecks.cs)覆盖纯中键、镜像、多押、纵连、旧缓存和历史成绩补算。下方选曲短测已验证 Windows 2560×1440 内置谱的 MSD 切换、保存和滑杆。未逐谱对照外部客户端。

运行 `dotnet run --project tests/Play -- --stars` 检查[算法切回、部分评级复用、转谱、排序、图包和历史](../../tests/Play/StarChecks.cs)，以及[缓存跨块、异常行、末行和释放后重读](../../tests/Play/StarCacheChecks.cs)。构建游戏后，在临时 PowerShell 7 窗口设置 `$env:APPDATA = [System.IO.Directory]::CreateTempSubdirectory().FullName` 和 `$env:NEKO_ISOLATED_ROUND = '1'`，运行 `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/stars.gd` 做[页面短测](../../tests/SongSelect/stars.gd)。Windows 内置谱已验证切回 Sunny 后可复用已有评级，4K 星级筛选下加减速不启动新批次，模拟返回选曲保留原结果，改动区间按新倍率筛选。

将页面短测脚本换为 [catalog_browser.gd](../../tests/SongSelect/catalog_browser.gd) 检查慢查询期间连续拖动，换为 [filters.gd](../../tests/SongSelect/filters.gd) 检查滑块、区间平移和重置。Windows 2K 无窗口模式已用 34,768 张谱面的索引副本验证松手前多次刷新、结果数和列表同步，以及反向拖动后松手落在 2.4–8.6 星。触摸仅用模拟输入。

运行 `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/difficulty_colors.gd` 检查[色阶边界和下载筛选条](../../tests/SongSelect/difficulty_colors.gd)。

Windows 2560×1440 已验证旧设置回退、三项菜单、切换、保存及重置。尚未逐谱对照外部客户端。Sunny 已对照四张内置谱及两张混合长条、和弦样例的原速、DT 和 HT，另已验证快速切歌。难度配色已检查 Windows 2560×1440 选曲和离线下载界面。大库完整耗时、移动端和导出包待验证。
