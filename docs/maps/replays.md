# 本地记录与外部回放

[项目地图](../../MAP.md) · [选曲](song-select.md) · [游玩](play.md) · [谱面格式](charts.md)

## 本地记录

手动通过后，点结算分析中的观看按钮，或点左侧带回放的本机成绩，在详情里选择观看。观看中可随时[暂停、定位和调速](#回放操作)。观看、练习、自动演奏和失败不新增成绩。回放依赖原谱与音轨。

- 点选曲成绩行打开[成绩详情](../../game/pages/song_select/score_report.gd)，复用[结算页](../../game/pages/play/results/overlay.tscn)。先显示原始记录，再由[读取桥](../../game/bridge/ScoreReviewBridge.cs)在后台[按回放复算](../../src/Library/Selection/ScoreReview.cs)判定和误差分布。原记录有分数和连击时优先保留这些值。缺少回放时仅显示已保存的数据。底部「观看回放」播放该条记录，Esc 返回原难度。
- 在[更多操作](../../game/pages/song_select/score_details.gd)点 **套用这局模组** 恢复组合、倍率和参数。外部回放只能使用读取器能还原的模组。按 **F3 → 只看当前模组成绩** 按完整配置指纹筛选本机成绩，再点 **显示全部成绩** 取消。外部回放与缺少指纹的旧记录不参与精确筛选。
- 失败后进入 **结算分析 → 保存失败回放**。同一局只保存一次，可立即观看或导出。YNR 的可选 `StoppedAtMs` 记录判定停止时刻，和弦中途失败也立即停判。未通关的回放不参与对手竞赛和个人最佳。
- 在结算分析或选曲成绩详情的「更多操作」点 **导出回放**，保存至系统文档目录的 `YOKKO/Replays`。本机格式为 `.ynr`，导入记录按[归档副本](../../src/Library/Replays/ArchiveTransfer.cs)原样导出，重名另存。文件不含谱面和音频。Windows 已短测[失败后观看](../../tests/SongSelect/health_failure.gd)和[导出读回](../../tests/Play/ReplayTransferChecks.cs)，移动端目录权限待验。
- [录制缓存](../../src/Runtime/Play/RoundPlan.cs)在开局前分配，最多 200 万条输入。记录按下、松开和暂停续按掩码。溢出时提示本局无法保存回放，仍可保存成绩。
- [ReplayStore](../../src/Library/Selection/ReplayStore.cs)在 `user://song-select/replays` 下写入带完整性校验的 YNR 文件，再用唯一编号关联本机成绩。回读核对谱面内容和难度、键数、时间顺序和判定配置。校验用于检测损坏。
- 7 轨及以下保留 YNR1。更宽的 [BMS 布局](charts.md#bms)使用 YNR2，支持 16 轨和完整续按掩码。手动盘和自动盘成绩按实际轨数分开，旧自动盘回放按原布局打开。
- 本地记录存的是已映射的判定时间，观看时恢复原来的有效偏移。倍速改变播放速度，保持输入在同一谱面时刻生效。测试见 [StudioChecks](../../tests/Play/StudioChecks.cs)。

## 自动导入与匹配

选曲左侧的[排名](../../game/pages/song_select/scores.gd)显示当前难度的本机成绩和匹配到的回放。每屏最多八条，滚轮或拖动翻看，F3 切换按分数或时间排序。点[卡片](../../game/pages/song_select/score_row.gd)看[成绩详情](#本地记录)，点播放键直接观看。外部记录按原始分排序，显示来源，缺失的分数或连击显示为横线。各游戏计分规则不同，个人最佳、评级和统计仍只取本机成绩。

来源菜单（再次点击已选中的 **ALL** 或按 **Alt+O**）→ **导入回放** 打开[导入设置](../../game/pages/song_select/replays/import_options.tscn)。仅未匹配的文件在这里显示，可按曲名、难度、玩家、游戏、Mod、判定、文件名或谱面标识搜索。打开合适的曲库后，匹配成功的记录自动回到相应难度的排名。

- **自动导入**默认开启。[选曲同步](../../game/pages/song_select/replays/sync.gd)在曲库准备好、返回选曲时延迟 1.5 秒启动。连续切歌、切难度会推迟尚未开始的自动发现，每轮最多等 8 秒。手动导入和首次打开导入设置不用等这个计时器。选曲重新获得焦点时，若距上次发现超过 15 秒且无任务则再次检查。局中不扫描。关闭后仍可查看已有记录、手动导入和点「扫描本机游戏」。
- **导入文件**支持多选，**导入文件夹**只检查这一次。[拖入](library.md#拖拽导入)原谱和多份回放时，先等选曲完成核对。单独拖入匹配成功的回放可直接开播，批量拖入后更新排名。如果部分文件缺谱或被跳过，[状态栏](../../game/pages/song_select/selection_status.gd)会短暂提示。打开导入设置点「查看原因」可查看前五项错误。
- **扫描目录**可添加最多 32 个常用文件夹，开关和位置由[本机偏好](../../game/app/replay_preferences.gd)保存在 `user://replay-library.cfg`。移除位置保留已导入的副本。
- [自动发现](../../src/Library/Replays/ReplayLocations.cs)检查已挂载来源附近的回放目录。Windows 另查本机常见游戏位置，包含 osu! stable 的 `Data/r` 与 `Replays`、[lazer 只读成绩文件](../../src/Library/Replays/LazerReplays.cs)与 `exports`、Malody、Quaver、Etterna 的 `Save/InputData`、[beatoraja 玩家目录](https://github.com/exch-bms2/beatoraja/blob/master/src/bms/player/beatoraja/PlayDataAccessor.java)的 `replay` 与 `replaylog`、旧 YOKKO 的 `Replays`。[客户端目录](../../src/Library/Replays/ReplayClientFolders.cs)还读取常见 Steam 位置的 `libraryfolders.vdf` 和 [Quaver 配置](https://github.com/Quaver/Quaver/blob/develop/Quaver.Shared/Config/ConfigManager.cs)的 `ReplayDirectory`。未发现的便携版、改名目录请添加其回放文件夹。
- [匹配索引](../../src/Library/Replays/ReplayMatches.cs)只在当前打开的曲库里按原谱内容标识、难度与布局查找，不受选曲搜索和分组影响。缺谱时保留副本。打开对应版本的原谱与音轨后自动重试。重名歌曲不会互相代替。需要跨来源匹配时使用[浏览全部](library.md)。可播放表示已匹配兼容难度，开局还会重新读取文件和谱面。

## 回放对手

**设置 → 显示 → 显示个人最佳、上次成绩和回放对手的排名与分差** 默认开启。点选曲排名中已匹配且完成的导入记录，点「更多操作 → 设为对手」。每张谱保留一名，选另一个会替换，再点已选按钮可取消。选择随[本机曲库偏好](../../src/Library/Selection/SongHistory.cs)保存。

- [Score Race](../../game/bridge/ScoreRace.cs)仅在正式手打时准备。取同谱、同布局、同 Mod 和判定指纹的[个人最佳与上次成绩](../../src/Library/Selection/PersonalBest.cs)。同一回放合并为一行。分别读取本地回放并核对复算终分，缺失或不一致时只跳过该行。
- [指定对手](../../src/Library/Selection/RaceEntries.cs)开局时重新匹配谱面，要求相同键数、列位排列、长条转换和固定倍率。在后台按本局规则[重算输入](../../src/Runtime/Play/ReplayStudy.cs)，不沿用外部文件显示的分数。复算未能通关或配置不兼容时有提示，其他人仍可比较。
- [HUD](../../game/gameplay/ScoreDifference.cs)按当前判定时间查[分数时间轴](../../src/Runtime/Play/ScoreTimeline.cs)。自己显示当前得分，其他行显示自己减去对手的分差，正数领先。[同分同名次](../../src/Runtime/Play/RivalBoard.cs)，最多四人。局中重试沿用对手，结算重开更新。
- Windows 静音短谱已验证同分并列和三份回放同屏。[自动检查](../../tests/Play/RivalChecks.cs)见[短测](studio.md#短测)，[选曲回放短测](../../tests/SongSelect/replays.gd)覆盖批量导入、待匹配诊断、排名卡片、设为对手和取消、播放及返回。移动端与大批量回放性能待验。

## 支持范围

| 录制来源 | 谱面与判定 | 支持与限制 |
| --- | --- | --- |
| [osu!mania .osr](../../src/Import/Replays/OsuReplay.cs) | .osu MD5，4K / 7K。stable、ScoreV2、lazer。CL 选 stable，V2 标记优先选 ScoreV2 | 固定变速、镜像、OD、带种子的 lazer RD 等。缺种子的随机、转键、双打、动态变速不支持。可手选 `client.realm` 或 `client_*.realm`，lazer 文件按成绩关联查找 |
| [Malody Key .mr](../../src/Import/Replays/MalodyReplay.cs) | .mc 原文件 MD5，Malody PC A–E | 4.x 布局。支持 Flip、Dash、Rush、Slow，Luck 暂不支持 |
| [Quaver .qr](../../src/Import/Replays/QuaverReplay.cs) | .qua 或 .osu MD5、Etterna ChartKey，4K / 7K，Quaver Standard | [带版本头的 None 至 0.0.3](https://github.com/Quaver/Quaver.API/blob/master/Quaver.API/Replays/Replay.cs)。支持固定变速、镜像、带种子的随机、去长条和去雷。按[原客户端的换轨顺序](https://github.com/Quaver/Quaver/blob/develop/Quaver.Shared/Screens/Loading/MapLoadingScreen.cs)应用镜像和随机。没有自定义判定窗 |
| [Etterna InputData](../../src/Import/Replays/EtternaReplay.cs) | 按[难度 ChartKey](https://github.com/etternagame/etterna/blob/master/src/Etterna/Models/StepsAndStyles/Steps.cpp)匹配 SM / SSC，默认 J4 | [v3 原始输入](https://github.com/etternagame/etterna/blob/master/src/Etterna/Models/HighScore/Replay.cpp)。文件名 S 加 40 位十六进制数，可带 z 后缀，也支持 .gz 或 .ettr。支持镜像、去雷、变速和录制偏移。旧 Replays / ReplaysV2 仅有命中偏差，无法还原完整按键。特殊行或变拍舍入可能影响匹配 |
| [beatoraja .brd](../../src/Import/Replays/BeatorajaReplay.cs) | BMS / BMSON 原文件 SHA-256，按谱面键数与 RANK 选择 BMS 判定 | [单曲 keylog 或压缩 keyinput](https://github.com/exch-bms2/beatoraja/blob/master/src/bms/player/beatoraja/ReplayData.java)。支持单打、双打、转盘换向、镜像及[完整轨道表](../../src/Import/Replays/BeatorajaLanes.cs)可还原的随机和旋转。课程、随机分支、转键和逐音符换轨不支持 |
| [旧 YOKKO .ykr](../../src/Import/Replays/YokkoReplay.cs) | 4K / 7K，需原谱 `sourceHash` 和可还原的规则 | v1 / v2 按键和 v3 掩码。只有旧模型指纹、同文件多个难度无法区分、自动演奏和转键时不猜测 |
| [YOKKO .ynr](../../src/Import/Replays/NekoReplay.cs) | 原谱内容与难度编号，使用录制时的判定、Mod、偏移和布局 | YNR1 / YNR2。可直接导入其他设备的回放文件。旧文件缺少的原始分和连击留空 |

## 回放操作

选曲时按 **Ctrl+Enter** 或按住 Ctrl 点击开局，只为本局开启自动演奏。也可选择 [AD 自动演奏或 CN 影院](mods.md)。三种入口和本地、导入回放共用以下播放操作。长前奏中空格仍然是暂停，自动演奏可以点右下角跳过前奏。

自动演奏使用本局谱面生成的按键。重试从头演奏，保留观看倍速。回到选曲再开局时观看倍速重置为 1×，选曲的 Mod 和谱速保持不变。观看不受 NP 手动暂停次数限制，不写成绩或录像。影院默认隐藏控制条，点击或轻触画面、按 Ctrl+H 或暂停可显示，继续播放后收起。

普通观看默认关闭按键轨迹与音符偏差，失误片段复盘默认开启。观看时可在左下角控制条分别开关[按键轨迹和音符偏差](training.md#回放与失误练习)。暂停可读带正负号的谱面毫秒数。蓝色偏早，粉色偏晚，空心点表示长条尾判。自动演奏和没有实判输入的录像不显示偏差开关。结算「演奏分析」点失误红段可提前 3 秒回看，此时控制条额外显示「练习片段」。

观看时点左下角的倍速，展开[控制条](../../game/pages/play/replay_controls.tscn)。暂停时自动展开，轨道和按键停在当前帧。拖动进度条先预览目标时间，松开后定位一次，保留原来的播放或暂停状态。继续时直接播放，不倒数。

| 默认操作 | 效果 |
| --- | --- |
| 空格、鼠标中键、播放按钮或绑定的外设暂停键 | 原地暂停或继续 |
| ← / → | 后退或前进 5 秒，距离随观看倍速变化。0.5× 时移动 2.5 秒 |
| −10s、−1s、+1s、+10s | 按固定谱面秒数移动 |
| 逗号 / 句号、上一帧 / 下一帧 | 暂停并定位到相邻的录制帧或自动按键时刻 |
| 按住 Shift | 临时将观看倍速翻倍，最高 2×。松开或失焦恢复 |
| ↓ / ↑、− / + 按钮 | 每次降低或提高 0.05×。拖动倍速条可按 0.01× 调节，点倍速数字还原 1× |
| Ctrl+H | 隐藏或显示控制条。右上角的折叠按钮返回小条 |
| Esc 或鼠标后退键 | 在轨道画面直接返回选曲，包括暂停和跳转中 |

点控制条上的调节图标或轨道外的分数，仍可打开[完整暂停页](play.md#暂停与准备时间)。在[回放控制面板](../../game/pages/play/replay_seek.tscn)查看按键密度，拖动时间条或前后移动 10 秒，点「从这里播放」或选一个预设倍速。重试从头播放。

- [播放控制](../../src/Runtime/Play/ReplayTransport.cs)合并连续跳转，观看速度为 0.10×–2.00×。与原谱 Mod 合成后的音频速度受引擎 0.1×–4× 限制。支持动态变速的输出直接调速，其他输出从当前位置重开。观看倍速不写入选曲设置。
- [逐帧定位](../../src/Core/Play/ReplayTimeline.cs)优先使用 stable 的采样时刻，其他来源按不同的输入时间移动，同一时刻的和弦一起处理。方向键与秒数按钮限定在零到最后一个音符之间，逐帧还可以查看零点前的采样和收尾时的松键。失败片段截至实际停止位置。
- [会话](../../src/Runtime/Play/PlaySession.cs)复用开局时按最终轨道布局[生成的输入](../../src/Core/Mods/ManiaBeatmapModTransformer.cs)或原回放，定位时静默重放截至目标时刻的输入，恢复长条、连击和判定。自动输入已在谱面时间轴上，不再应用外部回放的时间原点。暂停定位不启动音频。

## 观看与存储

- [导入任务](../../src/Library/Replays/ReplayLibrary.cs)串行更新[本地归档](../../src/Library/Replays/ReplayArchive.cs)。外部文件以 SHA-256 去重，副本和可重建的 `index-v1.jsonl` 存在 `user://song-select/imported-replays/`。本机成绩文件只引用原件。取消保留写完的副本，后续刷新可恢复。文件总数上限 5 万，外部副本共 1 GiB。[解析器](../../src/Import/Replays/ReplayReader.cs)限制单文件和解压流各 32 MiB，外部格式最多 100 万个输入事件，YNR 最多 200 万个。遇到错误按文件跳过。
- [回放桥](../../game/bridge/ReplayBridge.cs)接收后台生成的[只读索引](../../src/Library/Replays/ReplayShelf.cs)。[合并排名](../../src/Library/Replays/ChartRecordings.cs)只读取当前难度，已有成绩的本机录像不单列。按当前 Mod 精确筛选时，缺少可核对配置的导入记录不参与。自动扫描先显示已归档的记录，分批更新期间可以点播。切换曲库后丢弃旧索引。[点播](../../src/Library/ReplayFiles.cs)后由 [PlayBridge](../../game/bridge/PlayBridge.cs)按匹配难度和录制配置开局。回到选曲后沿用原先的 Mod 和判定偏好。
- [输入游标](../../src/Runtime/Play/ReplayCursor.cs)按音频时钟推进，与手动输入共用[判定](../../src/Core/Play/Judgement.cs)。按来源对齐 osu! v5 前的 24 ms 和 Etterna 谱面偏移。Quaver、旧 YOKKO 和本机回放已经使用对应的谱面时间。部分血条、挑战和视觉 Mod 有差异。观看可在血条清空后继续，手动局失败逻辑不变。

## 原成绩与复算

- 观看 osu!mania 后点「演奏分析」。[逐项对照](../../game/pages/play/review/replay_comparison.tscn)显示文件头与本机复算的准度、最高连击和六档判定，高亮差异。stable 另列 [lazer 准度](https://github.com/ppy/osu/blob/master/osu.Game.Rulesets.Mania/Scoring/ManiaScoreProcessor.cs)，使用同一组判定按 MAX 305 计算。原成绩只作展示，判定器没有读取它的入口。
- [解析](../../src/Import/Replays/ReplayReader.cs)保留 stable ScoreV1 采样时刻，包括按键未变的帧。按键变化仍是唯一输入。播放、重试、跳转和[离线试算](../../src/Runtime/Play/ReplayStudy.cs)让采样时刻与按键使用同一偏移。没有采样帧的本机录制用连续谱面时间。
- 仓库根目录运行 `dotnet run --project tests/Play -- --lazer-parity "<client.realm 路径>" "<输出 JSON 路径>"`。[核对程序](../../tests/Play/LazerParityChecks.cs)从[只读成绩库](../../tests/Play/LazerScoreReference.cs)按回放内容哈希配对，在临时目录导入并核对文件头、实际播放和零偏移试算。全量取当前库的 mania 回放，缺项或数值不一致返回非零。准度按成绩库口径，另列原客户端值。旧成绩缺少结尾连击，保留最高连击对照。
- [lazer 保存按键](https://github.com/ppy/osu/blob/master/osu.Game/Scoring/Legacy/LegacyScoreEncoder.cs)时取整到毫秒，[长条尾窗](https://github.com/ppy/osu/blob/master/osu.Game.Rulesets.Mania/Objects/Drawables/DrawableHoldNoteTail.cs)可落在四分之一毫秒。[边界检查](../../tests/Play/LazerTimingBounds.cs)让同一时刻的输入整体移动 0.375 ms，分别验证可能升降的相邻档数量和连击。原始成绩不参与选取时刻，落在范围内的差异仍计为不一致。
- Windows 实库 98 份共 185,924 个判定。最高连击、MISS 数和文件头统计逐份吻合。77 份准度与六档全部一致，含 3 份 stable。其余 21 份 lazer 的差异均在整数毫秒的尾判变化范围内，最大准度差 0.068175 个百分点。95 份原生 lazer 的结尾连击全部吻合。

## 快速验证

- Windows 2K [自动演奏短测](../../tests/SongSelect/autoplay.gd)用隔离的 `APPDATA` 和 `NEKO_ISOLATED_ROUND=1`，运行 `godot --path game --audio-driver Dummy --script ../tests/SongSelect/autoplay.gd`。7K 静音短谱覆盖长前奏、逐帧和弦、长条回退、变速、结算重试、影院和跳转中退出。[手打与自动演奏切换](../../tests/SongSelect/round.gd)另测 Ctrl+Enter、NP 和失焦。未验证移动端真机和实际听感。
- 仓库根目录执行 `dotnet run --project tests/Play -- --replay` 检查[格式与时间轴](../../tests/Play/ReplayChecks.cs)、[单打双打和转盘](../../tests/Play/BeatorajaReplayChecks.cs)、[导入与重启](../../tests/Play/ReplayLibraryChecks.cs)。可追加本地回放路径，或追加 `--library "<曲库路径>"` 在临时配置中发现和复算，最多取前 100 局。`dotnet run --project tests/Play -- --studio` 检查本机录制、暂停、长条和跳转前后判定一致性。
- `--studio` 中的[播放控制短测](../../tests/Play/ReplayTransportChecks.cs)覆盖长条回退、逐帧边界、合并跳转和临时倍速恢复。按[选曲验证](song-select.md#快速验证)设置临时用户目录，执行 `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/replays.gd`。此[静音短局](../../tests/SongSelect/replays.gd)覆盖混合拖入、文件夹导入、待匹配、重复和损坏项、点播、原地暂停、拖动定位、失焦还原、跳转中退出、结算与成绩隔离。
- Windows x64 2K 已用七份 Malody 测试回放检查同一难度的排名、选对手、直接播放、跳转和返回。此前用五份 osu!mania stable 回放静音抽查开场与跳转后画面。将上述脚本换为 [replay_comparison.gd](../../tests/SongSelect/replay_comparison.gd) 检查四种语言下的宽窄布局与差异高亮。选曲页已验证自动发现、扫描途中浏览、去重和重开恢复。另抽读 24 份 stable、1 份旧 YOKKO 和 1 份本机 YNR。其他来源主要用构造样例验证。未逐客户端核对总分与实机音画同步，移动端未验证。
