# 练习、成绩分析和编辑器

[返回项目地图](../../MAP.md) · [选曲](song-select.md) · [判定](judgement.md) · [本地回放](replays.md)

## 偏移调节

- 选曲时点顶栏的偏移值，或按 **F7** 打开[偏移面板](../../game/pages/play/offset/offset.tscn)。默认调整「本曲」，按当前难度独立保存。切换难度后，顶栏显示当前难度实际使用的判定偏移。在曲包列表或首页 **O → 音频 → 判定 / 画面偏移** 可调全局和画面偏移。首页还原只清零这两项。
- 经常按早，向左调负值。经常按晚，向右调正值。「本曲」「全局」「视觉」分别占一行，拖动任意一行的[刻度](../../game/pages/play/offset/ruler.gd)或点右侧数字输入整数毫秒。滚轮调整指针所在的行，黄色标记当前行。默认放大 200 ms 区间，可切换完整范围。[微调按钮](../../game/pages/play/offset/editor.gd)支持长按。左右键或滚轮每次 1 ms，按住 Shift 每次 10 ms。PageUp / PageDown 切换项目，归零和还原只改当前项。点应用或按 Enter 保存，Esc 或点面板外取消。
- [单局参数](../../src/Runtime/Play/RoundPlan.cs)以谱面毫秒计算。音频时钟减去全局偏移（±500 ms）、本曲偏移（±1000 ms）和可选的 osu!stable 本地与在线偏移之和（合计限 ±1500 ms），得到判定时间。正值让判定点推迟。视觉偏移（±500 ms）只影响显示，正值推迟画面。[面板合计](../../game/bridge/OffsetPreview.cs)复用同一公式。偏移面板使用[本机偏好](../../game/app/play_tuning.gd)，写入 `user://play-tuning.cfg`。「本曲」使用内容标识和难度编号，重命名文件不影响记录。
- 单人游玩按 **F7** 先执行正常暂停，受 Mod 暂停次数限制。也可点暂停页左下角的「设置 → 偏移调节」。应用后留在暂停页，[继续或重试](../../game/app/play_offsets.gd)时生效。回放中不开放此入口。[会话](../../src/Runtime/Play/PlaySession.cs)在输入与音频停止后更新偏移，继续时从冻结的谱面时间反推音频位置，保留已判定的输入和长条续按状态。
- 手动游玩至少有 12 个有效按键且中位误差非零时，暂停和结算分析可按「本局使用的难度偏移 + 中位误差」给出建议。需手动确认，结算保存后重试也会生效。中途改过实际判定偏移且已有命中时，保留统计，暂停和结算不再用混合样本建议校准。仅改画面不影响判定样本。

## 跟拍测量

- 在偏移面板左下角点「跟拍测量」。先听 4 拍倒数，再按 120 BPM 跟着声音敲 12 次，全程约 8 秒。空格、4K / 7K 轨道键、鼠标或触屏点按圆圈都可用。漏拍不用补，蓝色圆环倒数，随后黄色分段标记已记录的拍子，右下角显示实际记录数。Esc 停止或返回微调，结果页可按 R 重测。
- [结果页](../../game/pages/play/offset/measurement.tscn)按拍序显示毫秒偏差，粉色偏晚，蓝色偏早，黄虚线为建议值。灰色空心点为剔除的样本，超出刻度时用箭头标记并保留原值。漏拍显示短横线。「采用结果」仅替换全局偏移草稿，保留本曲、导入偏移与视觉设置。点「应用」才保存。重测以节拍声为基准，不叠加旧值。暂停期间也可测量，返回后仍停在暂停页。
- [测量会话](../../src/Runtime/Play/CalibrationSession.cs)以[节拍音轨](audio.md#跟拍校准)的播放时钟换算输入时间。采样期间若无法映射时间戳则中止，避免把延迟处理的按键记在当前帧。启用原始输入时会按绑定屏蔽重复的引擎键盘事件。[桥接节点](../../game/bridge/CalibrationBridge.cs)在失焦、设备中断或输入丢失时终止测量。游戏静音和独立界面预览不会打开校准音轨。
- [估计规则](../../src/Core/Play/OffsetMeasurement.cs)在最近节拍前后 210 ms 内每拍取一次，忽略 75 ms 内的连击。用误差中位数和绝对中位差（MAD）剔除离群值后，重新计算建议值与波动。至少保留 8 拍，筛选前后 MAD 均不超过 25 ms，多余敲击不超过 3 次。按有效拍之间的误差斜率中位数（Theil–Sen）估算首末有效拍间的漂移，绝对值超过 40 ms 时要求重测。跟拍包含个人习惯和当前设备延迟。大幅错拍可能被对齐到相邻拍，需结合手动调节确认。

## 区间练习

- **StartPos** 在选曲底栏或 Chart preview 的密度图上悬停，按 **F8** 标起点，再到另一处按 **F8** 标终点。离开密度图则取当前试听时间。可反向选段，同一点不会结束选段。第三次按键重选，Esc 清除标记。快捷键可在设置中修改。
- 点底栏「练习模式」或按 **F5**。只有起点时练到谱尾，选好两端时默认开启循环。普通开局不受影响。可在 [StartPos 栏](../../game/pages/song_select/start_pos.tscn)直接保存，也可以在练习面板精调后点「保存区间」。练习面板可填写区间名称。展开列表点[区间行](../../game/pages/song_select/start_pos_row.tscn)直接开始循环练习，点铅笔改名，回车或点勾确认，Esc 取消。留空时显示时间。点 × 后再点删除。按谱面摘要和难度序号在本地 [shelves.json](../../src/Library/Selection/SongShelves.cs) 保存名称和起止毫秒，相同区间只保留一份。
- Windows 2K [内置谱面短测](../../tests/SongSelect/start_pos.gd)使用独立临时目录，同时设置 APPDATA 和 NEKO_STARTPOS_TEST。已静音验证标记、区间试听、定位、循环、退出恢复、保存、改名、点击开练、删除与切换难度。移动端触控和实际听感待验证。

- [选曲进度条](../../game/pages/song_select/chart_rail.gd)单击或拖动试听，按住 Shift 拖动选择练习段。F5 面板内可直接用鼠标或手指来回拖选，起止点按时间排序。向上为按下密度，向下为长条尾和抬键密度。选曲底栏分别用粉色和青色，[练习面板](../../game/pages/song_select/practice/editor.tscn)分别用银白和薄荷绿。金色为 SV，反向区间改用橙色，停速与反向有标点。悬停查看每秒数量和速度区间。
- [ChartProgress](../../src/Runtime/Play/ChartProgress.cs)后台按转谱后的谱面生成最多 512 段数据。横轴为谱面时间，纵轴按播放速度折算，变速时取每段中点速度。跳过地雷，保留各滚动组的速度极值和缩放影响。恒速 Mod 或全程标准速度隐藏 SV。数据未到时可用两条滑杆选段。
- **休息段** 在 F5 时间轴上显示为紫色。点击紫色色带或[时间按钮](../../game/pages/song_select/practice/rest_picker.tscn)直接选中后面的演奏段，终点为下一处休息的起点，最后一段选到谱尾。起点包含休息段末尾最多 1 秒的谱面时间，试听、保存和循环都保留这段音乐。开练和循环沿用原有的 1.5 秒倒计时。手动拖选纯休息段时不能保存或开局，点「选中下一段」可切到同一演奏段。没有休息段时隐藏这一行。
- [休息段识别](../../src/Runtime/Play/PracticeRests.cs)复用密度分析时合并的各轨音符，等所有长条结束后才算空档。每处空档优先采用其中有效的谱师标记，否则取相隔至少 2 秒的相邻判定事件之间的空白，从上一事件后 1 毫秒到下一事件前。按谱面时间计算，排除前奏、尾奏，跳过地雷，最多返回前 512 段。Windows 已用[短谱](../../tests/Play/StudyChecks.cs)和[面板短测](../../tests/SongSelect/studio.gd)检查识别、点选、翻页及后续区间，用临时静音 osu!mania 谱面验证开练。移动真机待验。

- 选定难度后，按 **F5** 或从 **谱面选项（F3）→ 区间练习** 打开[练习面板](../../game/pages/song_select/practice.gd)。点击[时间轴](../../game/pages/song_select/practice/range_graph.gd)定位，再点[「设为起点」或「设为终点」](../../game/pages/song_select/practice/time_field.tscn)，按白色游标所在时间标记琥珀色 A 或薄荷绿 B。可单独拖动任一锚点，松开提交，失焦取消。短区间上下分开抓取 A、B，±0.1 秒按钮可微调。未标记时默认选中整首，直接按 Enter 开始。「整首」只还原起止点。
- [区间编辑器](../../game/pages/song_select/practice/editor.tscn)打开后暂时暂停选曲试听。点「预览区间」或按空格试听、暂停。边听边设 A 会继续播放，设 B 或拖选后暂停并回到起点。点选区外会暂停并定位，方便向外扩展区间。暂停时悬停看谱。自动循环同时作用于预览和开练。[预览控制](../../game/pages/song_select/practice/audition.gd)由[选曲播放器](../../game/pages/song_select/transport.gd)按音频时钟检查边界，退出时恢复原位置和播放状态。预览终点受音轨长度和播放器采样间隔限制，不参与判定。无音频的独立样例仍可编辑区间。
- 区间包括起点，不含终点。跨边界长条按区间截取，音符仍使用原谱时间轴。循环或重试从选定起点重开。空区间报错。自动演奏不提供失误练习。回放结算的[失误片段](training.md#回放与失误练习)允许结束观看，以原排列和原谱速切换到手动练习。练习不写成绩和回放。
- 练习范围只随本次开局传入。[设置抽屉](ui.md#设置抽屉)管理游玩偏好。点选曲顶栏的[星数](stars.md)切换算法。

## 结算和个人数据

- 演奏分析可打开[偏差散点图](training.md#偏差散点图)并按轨道、起按或松键选段统计。可评分的本机成绩另有[单局 SSR 和个人七维 Rating](training.md#七维能力)。下文的近期趋势和成功按键直方图仍沿用各自口径。

- [结算页](../../game/pages/play/result_card.tscn)读取[本局快照](../../game/bridge/RoundResults.cs)。标准结算和详细面板共用双栏尺寸、页头曲绘位置和底栏。标准结算左栏显示[谱面曲绘与难度](../../game/pages/play/results/chart.gd)、分数、[评级](../../game/pages/play/results/rank.gd)、准确率、连击与失误，右栏显示判定表和按键误差分布。点击分数或右栏都能进入分析。
- [结算层](../../game/pages/play/results/overlay.gd)按安全区和连打推荐栏调整布局。标准结算、详细面板、演奏分析和散点图都在[深灰面板](../../game/pages/play/results/detail.tres)外铺满[柔焦曲绘](../../game/pages/play/soft_cover.tscn)，翻页时保留同一份背景。[背景着色器](../../game/pages/play/results/backdrop.gdshader)压低亮部并渐暗四角、标题和操作栏。错误页仅保留背景色。
- 谱面信息包括曲名、艺术家、谱师、谱面格式、难度、实际键位、星级或 MSD、时长或练习区间、主 BPM（缺失时取初始 BPM）、物量和普通长条数。播放倍率、分数倍率与判定偏移单列。练习、自动演奏和观看回放会标明身份和计分状态。
- 简中标准结算的 Results 标题、成绩指标、个人最佳、判定统计和早晚分布使用英文短标签。操作按钮、规则说明和异常提示保留中文。结算词条与局内 HUD、详细面板和演奏分析分开维护。
- [判定表](../../game/pages/play/results/grades.gd)使用本局[判定器](judgement.md#判定与计分)的档名、按键判定窗和次数。判定窗以谱面毫秒显示，O2Jam 随 BPM 变化。占比分母是各档次数之和，长条拆判时含尾判。表下仅在有额外统计或特殊规则时显示说明，如 BMS 的 EX 与空按、Etterna 的断条与地雷、EZ2AC FNEX 的基础分与长条连击、O2Jam 的药丸救回。
- 演奏分析中，FAST、0 ms、LATE 按取整后的谱面毫秒区分，以全部成功采样为分母。±10 ms、±20 ms 为包含边界的累计占比。90% 命中范围取以零为中心、覆盖至少 90% 采样的最小整数半径。这些数值由 [RoundAnalysis](../../src/Core/Play/RoundAnalysis.cs) 在结算时从 1 ms 分桶计算。MEDIAN 为中位数。UR 沿用逐键口径，为未取整偏移的总体标准差乘 10，少于两次采样时 UR 和标准差显示横线。
- 标准结算和演奏分析共用[按键误差直方图](../../game/components/performance_plot.gd)。[结算页](../../game/pages/play/results/timing.tscn)在图上方显示早按次数、中位数和晚按次数，青色为 FAST，灰色为 LATE。
- 在 Godot 运行[结算预览](../../game/dev/results_preview.tscn)，用 ↑ / ↓ 切换预设。[样例](../../game/dev/ResultSample.cs)仅用于 Debug，离线模拟输入，不扫描曲库、打开音频设备或写成绩。[Windows 短测](../../tests/SongSelect/results.gd)覆盖 包括 osu!mania 三档在内的各组判定预设、四语布局和 2K / 720p 预览。移动端未实测。
- [连打与复盘](training.md)说明结算三选一、失误片段、按键轨迹，以及如何从个人页的键型表现直接找谱。

- 结算 → 演奏分析 → [模拟结算](../../game/pages/play/review/trial.tscn)。选择判定预设、切换长条尾判定或调整偏移增量，比较分数、准确率、连击、失误和分布图。[EZ2AC FNEX](judgement.md#ez2ac-fnex) 固定关闭尾判，另列基础分和长条额外连击。正偏移将判定推后，按谱面毫秒从已录入的事件时间中扣除。只使用本局实际记录的输入，提前失败后没有后续按键可补。区间练习、自动演奏和录制溢出时不开放模拟。
- [ReplayStudy](../../src/Runtime/Play/ReplayStudy.cs)复用已排列的谱面，保留回放时间原点和暂停恢复时的按键状态。每次试算创建独立判定器，[ReviewBridge](../../game/bridge/ReviewBridge.cs)取消过期任务，关闭时释放最近的结果。试算不写入成绩、偏移、判定配置或回放。
- [多回放同场](replays.md#回放对手)默认开启。正式手打时可与个人最佳、上次成绩和一份指定回放比排名和分差。
- 从头像 → 个人记录 → [键型表现](../../game/pages/profile/skills.gd)切换 4K / 7K。先展示总成绩和已有趋势，后台完成键型统计后开放入口。按当前星数算法和通关时的主键型分组，长条比例至少 50% 同时计入 LN。[每组](../../src/Library/Selection/SkillStats.cs)取最近十局星数乘准确率平方的均值，保留最近 20 个移动平均点。至少两组各有三局、两张谱才标出相对强弱。选谱难度会影响数值。无标签的旧成绩按键数各尝试最近 16 种可还原的谱面与 Mod 组合，[临时补算](../../src/Library/Selection/PatternHistory.cs)只用于展示。

- 在个人记录中[编辑昵称](../../game/pages/profile/name_editor.gd)，点保存或按回车。[本机昵称](../../game/app/player_name.gd)最多 24 个字符，保存在 `user://player-name.cfg`。未设置时显示「玩家」。[本地成绩](../../game/pages/song_select/scores.gd)统一使用当前昵称，不改写历史分数和判定规则。Windows [隔离测试](../../tests/SongSelect/avatar.gd)覆盖改名、成绩重排和重开恢复，移动端输入法待验。
- 点选曲左上角玩家名片 → [更换头像](../../game/pages/profile/avatar_picker.gd)，支持 PNG、JPEG、WebP 和 BMP。[本机头像](../../game/app/PlayerAvatar.cs)居中裁成方形，最长边 256 像素，另存到 `user://player-avatar.png`，同步更新选曲顶栏和本地成绩。选「恢复默认」只删除这份副本。Windows [隔离测试](../../tests/SongSelect/avatar.gd)已验证裁剪、移除原图后重开页面和恢复默认，移动端系统选图待验。
- [结算页](play.md#重试与结算)点击分数、判定统计或「演奏分析」进入[独立分析页](../../game/pages/play/review/report.tscn)，左侧查看演奏曲线和失误片段，右侧查看偏移中位数、UR、直方图和命中分布。曲线和选中片段各自提供回看与练习操作，底栏按本局可用功能显示图标和操作名，键盘焦点用细线标记。[偏差散点图](training.md#偏差散点图)是独立页面，与演奏分析共用曲绘和页头。SSR 和模拟结算仍用弹窗，返回后保留分析选点。按 Esc、鼠标后退键或点「返回」回到原结算视图。[统计器](../../src/Core/Play/RoundAnalysis.cs)采集成功按键的时间误差，排除自动超时、长条尾等事件。直方图按 5 ms 分箱，超出 ±100 ms 的值进入边缘分箱，同时记录[血量和准确率](#详细面板)。至少 12 个有效样本才提供单谱偏移建议，需点击确认。偏差可能包含个人操作习惯。
- [成绩](../../src/Library/Selection/SongHistory.cs)保存配置版本、变速参数、随机种子、判定参数和回放编号。取同一谱面、Mod 参数和判定指纹下历史最高分，与本局比较。旧记录可查看，不从缩写猜测缺失参数。追加前检查末行换行，读取时跳过损坏的行。结算等异步写入完毕，分开提示成绩和回放写入失败。
- 点选曲左上角玩家名片查看[本机统计](../../game/pages/profile/profile.gd)。[PlayerStats](../../src/Library/Selection/PlayerStats.cs)汇总已保存通关的分数、局数、游玩时间、平均准确率和最长连击。暂停、失败和练习时长不计入。4K / 7K 各自用最近十次有难度数据的通关计算「星级 × 准确率平方」的移动平均，展示最近 40 个点。旧记录没有的时长和星级不会补估。

## 本机备份与恢复

- [正式入口](../../game/app/windows.gd)进入或返回首页时在后台启动[本机备份](../../src/Library/Backup/PlayerBackup.cs)，离开首页取消未完成的复制。Windows 点击玩家名片进入个人数据，选 **备份并打开目录**，等待完成后再关闭面板。备份目录为 `user://backups/`，所有副本都在本机。
- `latest.zip` 是最近一次完成的档案快照，另保留最近三个有备份的 UTC 日期各自首份 `profile-YYYYMMDD.zip`。内容包括昵称、头像、键位、偏移、判定、Mod、界面和皮肤选择、收藏、练习区间、目标、失误热图及本机成绩。自录回放和 HUD 图片分别增量复制到备份目录的 `song-select/replays/` 和 `hud-pictures/`，同名文件只复制一次，原件删除后副本仍保留。曲库、皮肤安装包、外部回放和联网设置不随档案复制。
- **恢复档案**时先完全退出游戏，另存当前用户目录。将选定的 ZIP 解压到临时目录，确认日期和内容后，把需要恢复的文件按原相对路径复制到 `user://`（备份目录的上一级）。同时合并备份中的回放和 HUD 图片目录。换机时需另行挂载曲库并安装皮肤。
- [收藏存储](../../src/Library/Selection/ShelfStore.cs)每次保存后更新 `song-select/shelves.json.bak`。主文件缺失或损坏时优先读取此副本，下次保存时另存损坏内容到 `shelves.json.damaged`。读取被占用、两份都损坏或发现其他实例已改写时，保留磁盘原件，当前会话停止写入收藏与练习数据。解除占用或恢复存档后重启。成绩仍可独立追加。
- Windows 可运行 `dotnet run --project tests/Play -- --backup` 检查占用、冲突、损坏、轮换和解压回读。将 `APPDATA`、`LOCALAPPDATA` 和 `NEKO_ISOLATED_LIBRARY` 指向同一空临时目录，再用 Godot .NET 运行 `--headless --audio-driver Dummy --path game --script ../tests/Home/backup.gd` 检查[首页触发与个人页按钮](../../tests/Home/backup.gd)。短测不启动资源管理器，移动端未验证。

## 详细面板

结算 → **详细面板** → **编辑布局**。首次进入仍使用标准结算。分数、准确率、最高连击、判定分布、按键偏移、演奏曲线、逐键判定和长条分析是八个独立组件。[布局](../../game/pages/play/results/board/layout.gd)保存到 `user://result-layout.cfg`，包括是否默认打开详细面板。默认左栏为成绩、判定次数与占比、偏移和曲线，右栏为逐键与长条统计。编辑时或组件跨栏时背景合为一块，保留已有布局坐标。逐键平均偏移以零线标示早晚，统计说明收在标题旁的信息图标。

- [曲名旁](../../game/pages/play/results/board/heading.gd)显示 4K REFORM 或 7K Regular，有 LN 估算时并排显示。打开详细面板才按[本局或回放的整谱和 Mod](../../game/bridge/ResultDan.cs)异步估算，区间练习也使用整谱。算法和平台限制同[选曲](song-select.md#键型分析)，无结果时隐藏。
- [编辑](../../game/pages/play/results/board/handles.gd)支持触摸或鼠标拖动，拖右下角等比缩放。顶部可选组件、缩放、隐藏、重新显示和还原。方向键微调，Shift 加速，PgUp / PgDn 切换，Esc 撤销本次编辑，Ctrl+S 保存。至少保留一项可见。
- [逐键](../../src/Core/Play/LaneAnalysis.cs)按实际列位统计。平均偏移和 UR 只看成功触发的头部输入，共按只采一次。负值偏早，正值偏晚。UR 为偏移总体标准差的 10 倍，少于两次采样显示横线。最高判和失误率按已判次数算，包含启用拆判的尾部。
- [长条](../../src/Core/Play/HoldAnalysis.cs)分开统计按下与松键的偏移、UR、早晚次数，另列头尾失误、提前断条、重新抓取。同一条身只记一次断条，Etterna 在宽限期内抓回不算断条。续按状态恢复和自动尾判不产生松键偏移。普通单点只要严格落在任一[谱面长条区间](../../src/Core/Play/HoldSpans.cs)内就计入条中单点，重叠只计一次，漏按条头也不漏计单点。
- [演奏曲线](../../game/pages/play/results/board/history.gd)也可在「演奏分析」查看。[时间轴](../../src/Core/Play/PerformanceTimeline.cs)按 240 段保留最低血量和末值，另保留起点和最大连续掉血的实际时间，最多 482 点。回血结束一段连续掉血。点曲线、拖动或按左右键选点，Home 定位最大掉血。可双击回看，或用按钮回看及循环练习。
- [复盘](../../src/Runtime/Play/PlaySession.cs)沿用本局转好的谱和排列。最多提前 3 秒开始回看，循环练习截到选点后 2.5 秒。观看需要可用输入，区间练习和自动演奏不开放二次跳转。整谱[键型练习](mods.md#键型练习)可用本局临时输入。结果中的[统计快照](../../game/bridge/PerformanceBreakdown.cs)只在结算或模拟完成后生成。

## 编辑与导出

首页 **E** 用当前音轨开始，也可从选曲页 **谱面选项（F3）→ 编辑本谱** 编辑所选谱面的副本。[编辑器](../../game/pages/editor/editor.tscn)支持打开 WAV、MP3、OGG，切换空白草稿的 4K / 7K 布局，设置 BPM、起始时间和分拍。点击放置，拖动或指定格数放置长条。可擦除、翻小节、试听定位、撤销重做和保存。键盘可用 PageUp / PageDown、空格、Ctrl+Z、Ctrl+Y、Ctrl+S。

- [网格模型](../../src/Core/Editing/ChartDraft.cs)保留最多 256 步音符操作。网格参数变化不会把已有音符强制吸附到新位置。[项目文件](../../src/Library/Editing/DraftProject.cs)按音轨内容与键数或原谱身份保存到 `user://drafts`。再次打开相同来源可续编。离开前保存，应用切后台时写入当前快照。
- 导出会在所选文件夹创建新 OSZ，内含 `chart.osu` 和音频。使用[虚拟音轨](charts.md#osumania-虚拟音轨)的草稿只写入 `chart.osu`，并在谱内标记 `AudioFilename: virtual`。写包前回读谱面并核对物件数。可直接打开导出结果游玩，原谱保持原样。编辑器目前输出单 BPM、4/4 拍、单键和长条，不还原多时值变化、SV、特殊音符、故事板或原键音轨道。

## 短测

`dotnet run --project tests/Play --no-restore -- --advanced` 覆盖 [O2Jam](judgement.md#o2jam)、[逐键和长条采样](../../tests/Play/PerformanceChecks.cs)、[键型练习](mods.md#键型练习)与[多回放排名](replays.md#回放对手)。Windows 增量构建后，给 `APPDATA`、`NEKO_ISOLATED_LIBRARY` 和 `NEKO_ISOLATED_SETTINGS` 指向同一空临时目录，每次更换目录。用 Godot .NET 加 `--path game --audio-driver Dummy --script ../tests/SongSelect/advanced_results.gd` 检查[布局与曲线](../../tests/SongSelect/advanced_results.gd)，换为 [advanced_play.gd](../../tests/SongSelect/advanced_play.gd) 检查 F6、Mod、结算跳转和练习不写分。Windows 2K 窗口与 720p 结算已短测，使用模拟触点和静音谱，移动端真机待验。

`dotnet run --project tests/Play -- --study` 覆盖回放试算、PB、进度分段、历史分类、转谱复用和难度表。Windows 已验证 [F5 和个人记录](../../tests/SongSelect/studio.gd)、[回放结算试算](../../tests/SongSelect/replays.gd)和[连续两局个人最佳分差](../../tests/SongSelect/race.gd)。回放与分差用同一空临时目录设置 `APPDATA` 和 `NEKO_ISOLATED_LIBRARY`，每次运行换新目录。未做真人输入、长时间性能或手机验证。

`dotnet run --project tests/Play -- --studio` 中的[偏移短测](../../tests/Play/OffsetChecks.cs)覆盖 4K 长条、暂停定位、回放复算及 7K 建议。Godot [选曲调节](../../tests/SongSelect/offset.gd)、[暂停建议](../../tests/SongSelect/pause.gd)和[首页还原](../../tests/Home/settings.gd)使用内存配置。Windows 已检查 2560×1440 中文、1280×720 英文及静音重试和续打。未测移动端真机和端到端声学延迟。

同一命令运行[跟拍算法和会话短测](../../tests/Play/CalibrationChecks.cs)。Godot [跟拍交互](../../tests/SongSelect/calibration.gd)用模拟节拍检查键盘、鼠标、触摸、取消、重测和保存。Windows 正式场景还用静音级输出、16 个原生节拍和 12 次模拟点按检查了试听恢复，未做真人听感校准。

`dotnet run --project tests/Play` 覆盖[单局](../../tests/Play/StudioChecks.cs)、[存档](../../tests/Play/SelectionChecks.cs)和[草稿](../../tests/Play/DraftChecks.cs)。Windows 已用[结算布局短测](../../tests/SongSelect/advanced_results.gd)检查 2K 详细面板、独立分析页往返和 720p 详细布局，移动端待验。使用隔离的用户目录运行 Godot [区间练习和结算分析](../../tests/SongSelect/studio.gd)、[编辑页面](../../tests/SongSelect/editor.gd) 和[短局](../../tests/SongSelect/round.gd)。最后一项要求设置 `NEKO_ISOLATED_ROUND=1`，使用共享输出和静音播放。
