# 找谱、连打与失误练习

[返回项目地图](../../MAP.md) · [选曲](song-select.md) · [游玩与 HUD](play.md) · [回放](replays.md) · [演奏分析](studio.md)

## 7K 映射练习

从首页或选曲打开设置，进入快捷键分类（Ctrl+4），或搜索「映射」，打开[7K 映射练习](../../game/pages/settings/mapping/practice.tscn)。按白线上方最亮的一排，上面两排预告后续题目。初学可以看键名，熟悉后点「隐藏键名」。按 Esc 或点「完成」退出。

- [练习会话](../../src/Runtime/Play/SevenKeyPractice.cs)将七列单键及中键搭配其他六键分别打乱三轮。外侧键练含第一或第七列的 11 种双押。双押、三押各覆盖全部 21、35 种组合。
- 不限时，目标键需要同时按住，全部松开才换题。红叉标出多按的键或同押时缺少的键，按错留在原题。每组统计首次按对和连续按对的题数，结束可单独重练去重后的错题。切组、重新练习或退出时清空本组进度，不写入成绩。
- [输入桥](../../game/bridge/MappingBridge.cs)使用 Godot 键盘和触控事件，沿用已保存的 7K 键位及中键双绑。练习不测延迟，不需要选曲。失焦清除按住状态，保留当前题目。
- Windows 增量构建后，用临时 APPDATA 运行 Godot .NET 加 `--headless --path game --audio-driver Dummy --script ../tests/Home/mapping.gd`。已在 Windows 2560×1440 通过[模拟输入短测](../../tests/Home/mapping.gd)，覆盖全部题型、改键、盲按、触控、漏按和多按、错题重练、失焦与返回。实体键盘和移动真机待验。

## 选曲与长条

- 选定难度后打开谱面选项 **F3 → 按键型筛选**。也可从选曲头像 → 个人记录 → 键型表现点行末的找谱按钮。保留其他搜索条件，个人页按所看分组切换 4K 或 7K。
- [解析器](../../src/Library/Selection/SongTerm.cs)把完整的[键型名和别名](../../src/Library/Selection/PatternTags.cs)作为筛选条件，忽略大小写。`stream` 等同于 `pattern=Stream`，匹配主、副键型，不含仅标为 Jumpstream 的难度。可组合 `js bpm>=160`、`jack ln`，也支持 `skill:Technical`、`键型=长条`、`pattern!=LN`。LN 门槛为 50%。4K 的 Jumpstream / Handstream 对应 7K 的 Chordstream / Bracketing。带引号的 `"stream"` 搜普通文字，`title=stream` 只搜歌名，谱师填写的标签仍用 `tag=`。
- [查询](../../src/Library/Selection/RatedSongQuery.cs)先限定曲库、收藏夹、元数据、星级和 SV，再按需分析候选。[键型缓存](../../src/Library/Selection/PatternTags.cs)随当前索引、Mod、星数算法和转盘设置复用。首次查询可能需要后台读谱，切换条件会取消旧查询。无法读取的谱也不计入反选。常规键型分析面向 4K / 7K。
- 至少 128 个候选待分析时，普通键型搜索先返回已命中的谱面，随后分批刷新。恒定倍率且无叠键时，[起键行](../../src/Core/Play/PatternRows.cs)直接合并有序轨道。全库按曲名排序时，[最近一次单键型结果](../../src/Library/Selection/PatternView.cs)可在相同的全部、4K 或 7K 视图复用。
- Windows x64 大库无 Mod 搜索会按需读写[键型快照](../../src/Library/Selection/PatternArchive.cs)。只保存 MinaCalc 实测的主副键型和 LN 标记，最多 125000 项，按内容摘要、难度编号、格式和转盘设置匹配。带 Mod 和无原生评分的估算仅在内存中复用。
- 点底栏的倍速 → [目标 BPM](../../game/pages/song_select/target_bpm.gd)，输入后按 Enter 或点应用。以元数据主 BPM 为基准，缺少时采用起始 BPM。[固定倍速](../../src/Runtime/Play/ModSelection.cs)使用目标除以基准，不吸附到滑杆刻度。170 → 180 为 18/17 倍，显示 1.0588×。换歌保留倍率。动态变速或缺少 BPM 时禁用，范围为 0.1× 到 3×。
- 在滚动预览标题点「全谱」，或在有成绩的谱面用 **F3 → 全谱概览**。分栏从左到右，每栏时间从下往上。点击或触摸定位试听，拖选打开原有区间练习面板。方向键在栏间或按秒移动，Enter 或空格试听。无可用试听时仍可读图。
- [全谱数据](../../src/Runtime/Play/ChartOverview.cs)按谱面时间压到 4 至 16 栏，每栏 768 行。停速和反向不会折叠时间。关闭面板会取消[后台请求](../../game/bridge/OverviewBridge.cs)并释放[图集](../../game/pages/song_select/overview/StripTexture.cs)。同格的多个音符可能合并，精确时间以判定器为准。

### 长条统计

[长条分析](../../src/Core/Play/HoldProfile.cs)从应用谱面 Mod 后的音符计算。跳过转盘、地雷和抬键，滚条不计入普通长条。无长条时图表自动收起。所有时间和密度以谱面时间计。

| 读数 | 口径 |
| --- | --- |
| 长条占比、重叠率 | 普通长条数占起按数的比例。至少两轨同时按住的时间占至少一轨按住时间的比例 |
| 同时按住、同时松键 | 同一时刻按住或结束长条的最大不同轨数。相邻首尾不算重叠 |
| 松键密度、条长 P90 | 任意一秒内的松键峰值，以及按长度排序后的第 90 百分位。雷达分别以 16 次/秒和 2 秒封顶，数字保留实际值 |
| 左右交替 | 一秒内从单侧起按切换至另一侧的最多次数。忽略中央键，左右同时起按会打断连续交替。只表示谱面分布，不推断实际指法 |

## 精确筛选

打开 **F3 → 按键型筛选**。在[数值面板](../../game/pages/song_select/skill_ranges.tscn)输入上下限，点「应用范围」或按 Enter。直接点上方的键型按钮也会带上已填范围。点「清除数值范围」保留曲名、BPM 和主副键型。零结果时 F3 可重新编辑。面板和搜索框通过[同一组字段](../../src/Library/Selection/SkillRanges.cs)双向更新。

| 搜索示例 | 结果 |
| --- | --- |
| `jack>=18 jack<=21 cj<16 stamina<=20` | 同时满足三个轴的 MSD，纵连不必是主键型。可再加 `pattern=Jack` |
| `msd>=16 stream<=18 rate>=0.9 rate<=1.3 acc>=90 acc<98` | 在同一倍率下满足总 MSD、单键流和本机最佳准确率。点击曲名下方的匹配速度应用该倍率 |
| `keys=7 chordstream>=12 bracketing<=17 rate=1.175` | 七键、固定 1.175 倍，独立指定两项难度 |

- 七项字段为 `stream`、`jumpstream`、`handstream`、`stamina`、`jack`、`chordjack`、`technical`。支持 `js`、`hs`、`jackspeed`、`cj`、`tech`、7K 名称及 `msd.jack` 等写法。数值以两位小数的 MSD 比较。无可用 MSD 时不以结构估算代替。非 Windows 界面隐藏 MSD 输入框。
- [查询](../../src/Library/Selection/SkillQuery.cs)默认使用当前速度。指定倍率时覆盖 0.1×–3× 内每 0.05× 的刻度，并检查精确边界与当前倍率，优先返回离当前速度最近的一档。匹配倍率不会自动更改 Mod。星级滑杆、`sr` 和元数据仍按原选曲条件筛选。
- `acc`（也可写 `pb`、`accuracy`）单位为百分数，按同谱面、同轨道数、同固定倍率的本机通关记录取最高准确率，跨判定和其他 Mod。先检查实际打过的倍率，包含目标 BPM 换算的非刻度值。没有记录或无法还原旧倍率时排除。动态变速不匹配 `rate` 或 `acc`。
- [倍率分析](../../src/Library/Selection/SkillProjection.cs)在后台复用转谱与起键行，同一选曲配置最多缓存 8192 个谱面与速度组合。大曲库建议先用键数、BPM 或收藏夹缩小范围。

## 七维能力

- Windows x64 在正常手打通关后，进入 **结算 → 演奏分析 → SSR** 查看本局。用[本局谱面与准确率](../../src/Library/Selection/PatternHistory.cs)调用 [MinaCalc v515](../../native/minacalc/README.md) 的分数计算，将总分与七项 SSR 随[本机成绩](../../src/Library/Selection/SongHistory.cs)保存。固定倍速只应用一次，渐变速按已有时间轴积分。练习、自动演奏、失败、回放、模拟结算不写入。自适应速度、准确率为零或原生计算不可用时不生成 SSR。
- **头像 → 个人记录 → 4K / 7K Rating** 分开统计。[每项](../../src/Library/Selection/PlayerRating.cs)对同一张谱保留最高贡献，跨倍率和星数算法去重，再用原生聚合函数汇总。总体为七项算术平均。[能力面板](../../game/components/difficulty/rating_sheet.gd)列出各项最高 SSR、对应曲目和找谱按钮。原「键型表现」保留近期趋势和 LN 分组。
- 使用本机判定下的准确率，结果不可直接当作 Etterna 在线排名。7K 的[中键分配](../../native/minacalc/README.md#7k-中键)和选曲一致。旧版 7K SSR 不直接计入新版 Rating。每个键数最多临时恢复最近 16 组缺失或过期、原谱与 Mod 配置可核对的成绩，每组取准确率最高的一局。历史原始成绩和磁盘文件保持不变。

## 为你推荐

在 4K 或 7K 难度按 **F3 → 为你推荐**。[列表](../../game/pages/song_select/suggestions.tscn)从当前筛选范围挑选同键数和同转盘模式的至多六张谱。点倍率选曲并应用固定速度，改变倍率时按个人目标的选曲路径重置筛选。动态变速需先关闭。

- [本机推荐](../../src/Library/Selection/SongSuggestions.cs)复用当前星级体系最近十次有效通关的准确率加权趋势，按 96% 估计目标难度。沿用个人记录的弱项门槛，再核对推荐速度下的主副键型和 LN 占比。没有足够数据时提供探索候选。
- 已打过的谱参考最近一次可还原的固定倍率通关，准确率达到 98% 建议提高 0.05×，低于 93% 建议降低 0.05×。新谱根据目标和当前难度之比调速，先限制在当前速度的 85% 至 115%，再对齐 0.05×。均为估算。
- [后台请求](../../game/bridge/SuggestionBridge.cs)从已知难度、历史和随机样本取至多 32 张候选分析。换一批降低上次出现的优先级，候选有限时可以重复。关闭面板取消请求。

## 分段难度

- 选中 4K 或 7K 难度，按 **Ctrl+J** 或 **F3 → 分段难度**。点[图表](../../game/pages/song_select/sections/sections.tscn)试听，拖动框选。方向键移动，Shift 扩选，Enter 试听。点击一侧数值跳到该侧峰值，「跳至峰值」使用刚操作的指标。选「练习选段」会带入起止时间并预选循环，开始前可修改。
- [后台分析](../../game/bridge/SectionBridge.cs)复用当前排列，关闭时取消。上图展示 [MinaCalc 分段负荷](../../native/minacalc/README.md#分段负荷)，只用于比较同谱难点。7K 中键沿用共享拇指规则，每次只归入一只手。暂不支持某个键型时禁用相应菜单项。
- [轨道统计](../../src/Core/Play/SectionStudy.cs)按物理列计数。7K 分为左三键、中键、右三键，4K 左右各两键。同押按参与的键计，纵连按同列相邻起键间隔不超过 230 ms 计。长条按同列占用时间并集求平均占用键数，松键含条尾和 Lift。地雷不计入起键。
- 每格默认 0.5 秒播放时间，时间轴使用谱面时钟，超长谱压到最多 4096 格。动态变速时只显示原速轨道统计。原生双手负荷限 Windows x64，短谱、超限或缺 DLL 时保留轨道图。
- 红线标出[最近本机回放](../../src/Library/Selection/SectionHistory.cs)的失误。只检查同谱、同键数、同 Mod 配置且关联录像的最近一局，按其原判定复算并核对成绩。点击「上次失误」依次定位，选区两端留出练习余量。缺失或不匹配时不叠加。

### 失败与重试热力图

**Ctrl+J** 下方的[热力图](../../game/pages/song_select/sections/heat.gd)上排红色为失败，下排橙色为中途重试。悬停查看次数，点击色块直接循环练习该位置前后各约三秒。键盘聚焦后左右切换，Enter 开练。普通分段图仍支持拖选后编辑练习范围。

[单局](../../src/Runtime/Play/PlaySession.cs)按判定时间记录首键之后的普通 4K / 7K 手打。排除段位挑战、区间练习、键型练习、NSV、自动演奏、回放和结算页重新开始。[本机统计](../../src/Library/Selection/AttemptHeat.cs)按谱面、难度和实际键数区分，合并各倍率和模组，每 500 谱面毫秒累计次数，后台写入 `user://song-select/attempts/`。旧成绩没有失败或重试位置，不回填。

Windows 2K 隔离静音 7K 短谱验证了模组预设保存恢复、推荐选曲、失败和中途重试记录及点击进入练习。`dotnet run --project tests/Play --no-restore -- --suggestions` 检查[模组快照、历史统计、键数隔离、弱项和倍率](../../tests/Play/SuggestionChecks.cs)。大曲库推荐质量和移动端真机待验。

## 个人目标

- **Ctrl+G** 或 **F3 → 个人目标** 打开[目标列表](../../game/pages/song_select/goals/goals.tscn)。按当前难度添加固定倍率、目标准确率及 P1–P5 优先级，P1 最高。允许不同门槛，可编辑、筛选、排序和确认删除。搜索无结果时仍可查看已有目标。「去选曲」按谱面身份查找并恢复精确倍率，使用动态变速时需先关闭。
- [目标](../../src/Library/Selection/TrainingGoals.cs)保存在本机 `song-select/shelves.json`。个人最佳和首次达标日期从同谱、同实际键数、同固定倍率的本机通关成绩计算，包含建目标之前的成绩，允许判定和其他 Mod 不同。未知倍率不猜测。练习和观看不写成绩。一次跨过多道门槛，结算提示最高新达成值，列表同步标记所有已达成目标。

## 偏差散点图

**结算 → 演奏分析 → 偏差散点图**。散点图独立占满分析区。点「返回分析」、按 Esc 或鼠标后退键返回，保留原来的曲线选点和失误片段。底部图例按 FAST、0 ms、LATE、MISS 区分实际输入。横轴为谱面目标时刻，纵轴为实际输入减目标时刻，单位为谱面毫秒。拖动框选时间段，点按查看前后半秒，点中散点可读出轨道、时刻和偏差。左右键以半秒为步长，Shift 调整范围，Home 恢复整段。可选单轨、起按与抬键音符、有尾判的长条松键。

- [判定记录](../../src/Core/Play/HitTimings.cs)将局内判定条的输入同步写入开局预分配的[整局样本](../../src/Core/Play/OffsetSeries.cs)，独立于最近 64 次的 HUD 缓冲。包括有实际输入的 Miss，排除未按到的音符、自动收尾、地雷及滚条补按。没有有效输入时不显示入口。成功按键直方图和偏移建议不受此统计影响。
- [图表数据](../../game/bridge/OffsetPlotData.cs)在打开分析时才投影。[视图](../../game/pages/play/review/offset_plot.tscn)按含两端的音符时刻统计样本、偏早、偏晚、均值、总体标准差和 UR（标准差乘 10）。零偏差不计早晚，无样本时统计值显示为横线。

## 连续选曲

**F3 → 开始连续选曲** 从当前谱开始。结算点候选或按 **1 / 2 / 3** 开始下一首。重试沿用原曲，退出时恢复进场前的选曲位置与筛选条件。

[候选池](../../src/Library/Selection/SongRotation.cs)以开局时筛好的难度为范围，限定相同源键数和手动转盘状态，按谱面身份去重。只排除已开始的难度，未选的候选保留。后台使用已有信息，结算不批量解析新谱。

- 弱项沿用[个人表现](../../src/Library/Selection/SkillStats.cs)的样本要求，从已知键型或历史记录中匹配。至少两个可比键型，每种至少 3 次、2 张不同谱，且显示的能力有差异才会标注弱项。
- 相近难度优先参考已算星数，否则比较同格式、同单位的源难度。相对差距不超过 20%。新曲目参考本地成绩和导入的游玩标记。
- 类别缺失时用随机候选补齐，整个列表不足三张就少给。没有候选时仍可重试或返回。普通单曲结算保持原布局。

## 回放与失误练习

- 局内 MAX 默认隐藏。可在[布局编辑器](play.md#游玩界面布局)的「分数与判定 → 最高可达准确率」开启。它表示剩余音符全打出最高判定时的最终准确率，低于[当前目标](live.md#训练-hud)或失格时变色，未设置目标时沿用 98% 提示线。沿用[准确率挑战](../../src/Core/Mods/ManiaHealthState.cs)的分母，排除地雷，不额外触发失败。
- 结算 → 演奏分析 → [失误片段](../../game/pages/play/review/misses.tscn)。[失误索引](../../src/Core/Play/MissMap.cs)在一局中使用 1024 个时间桶。普通 Miss 记目标时刻，断条记掉条时刻。间隔不超过 1.5 秒且总跨度不超过 6 秒的相邻桶合并。默认选择失误最多的一段。[片段列表](../../game/pages/play/review/miss_rows.gd)同时显示最多三段，点行或用左右按钮换段，选中行可回看或练习。点时间轴红段回看前 3 秒。
- 展开回放左下角的控制条可切换「显示按键轨迹」。白端为按下，青条为按住，粉端为松开。[按键区间](../../src/Runtime/Play/ReplayPresses.cs)保留小数时间和恢复按键，按轨二分查询，借用[音符投影](../../src/Core/Play/ScrollView.cs)处理变速。轨迹不参与判定。
- 「音符偏差」独立开关。载入回放时沿用[原判定](../../src/Runtime/Play/ReplayStudy.cs)预计算实际输入，结算回看复用当局记录。[按轨索引](../../src/Runtime/Play/ReplayOffsets.cs)按目标时刻查找，[绘制](../../game/gameplay/ReplayOffsetInk.cs)按音符所属滚动组投影可见的音符头尾，再相对该位置投影实测偏差。分数拍上的[瞬移](charts.md#跨格式变速)保留绘制精度，零偏差标记与音符重合。白线为目标，蓝早、粉晚、金色对齐，空心点为尾判，红圈为有实际输入的 Miss。自动超时不虚构输入。暂停时有空间再显示偏差毫秒数。
- 「练习片段」可在报告或红段回放里直接点。[一局会话](../../src/Runtime/Play/PlaySession.cs)先停止回放，再用原排列、原歌曲倍率和当前玩家偏移开始循环。选段从首个失误前 3 秒到末个失误后 2.5 秒，两端截在谱面范围。回放观看倍率不带入，练习不写正式成绩或回放。失败局的临时回放只到实际失败处。

## 短测和范围

- `dotnet run --project tests/Scan -c Release -- --pattern-search` 检查[关键词、取消、缓存恢复与失效](../../tests/Scan/PatternSearchChecks.cs)。Windows x64、Ryzen 9 9950X3D、Release 下，[10 万难度模拟短测](../../tests/Scan/LibraryPerformance.cs)预填标签后首次查询 `stream` 用时 2.98 ms，重复 9 次中位数 0.001 ms，每次约 1 KiB 托管分配。重新加载快照并完成查询用时 39.56 ms。未计入首次读谱、原生评分或 UI 绘制。

- [分段图和目标面板](../../tests/SongSelect/study_tools.gd)使用隔离的 7K 临时谱，附加 `-- --native` 可要求原生曲线。覆盖快捷键、快速关闭、目标增删改和倍率恢复、窄面板、反向触控选段及循环开关。[完整选曲短测](../../tests/SongSelect/training.gd)还验证结算首达、完成日期、回放标记与上次失误。将 APPDATA、LOCALAPPDATA、NEKO_ISOLATED_LIBRARY、NEKO_ISOLATED_SETTINGS 设为相同的新临时目录。
- `--patterns --native` 包含[分段与镜像](../../tests/Play/SectionChecks.cs)，`--training` 包含[目标恢复和首次达成](../../tests/Play/GoalChecks.cs)及逐轨回放偏差。

- Windows x64 执行 `./scripts/build-minacalc.ps1` 后运行 `dotnet run --project tests/Play --no-restore -- --patterns --native`，覆盖[实际 SSR、单谱去重、旧成绩和跨倍率条件](../../tests/Play/SkillRatingChecks.cs)。`--input` 覆盖[选段、长条与 HUD 回绕](../../tests/Play/HitTimingChecks.cs)。
- [训练数据界面短测](../../tests/SongSelect/skill_study.gd)沿用下文隔离环境，脚本换为 `../tests/SongSelect/skill_study.gd`。默认 4K，追加 `-- --seven` 可验证中键占一半、含中键长条的 7K 短谱。Windows 2K、Dummy 音频、模拟触控和鼠标已验证，移动真机和大型曲库首次搜索耗时待验。

- `dotnet run --project tests/Play --no-restore -- --training` 覆盖[轨迹、失误、上限、倍速和长条](../../tests/Play/TrainingChecks.cs)以及[筛选和连打](../../tests/Play/RotationChecks.cs)。
- Windows 在隔离的临时 APPDATA 下设置同路径的 NEKO_ISOLATED_LIBRARY 和 NEKO_ISOLATED_SETTINGS，用 Godot .NET 打开 game，指定 `--audio-driver Dummy --script ../tests/SongSelect/training.gd`。可加 `-- --capture` 将 2K 截图写到隔离的 user 目录。
- [界面短测](../../tests/SongSelect/training.gd)使用 5 张临时 4K 静音谱，检查个人页找谱、全谱拖选、目标 BPM、两局连续选曲、失误回看、冻结时开关按键、直接练习和原列表恢复。尚未验证移动真机、真实声卡试听、转盘设备或大型曲库首轮耗时。
