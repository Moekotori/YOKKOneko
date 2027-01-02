# 判定规则与智能转换

[项目地图](../../MAP.md) · [选曲](song-select.md) · [游玩](play.md) · [Mod](mods.md) · [谱面导入](charts.md) · [回放](replays.md)

[各游戏原版与参考实现对照](judgement-parity.md)列出具体输入、判定差异和待实机确认的行为。

## 选曲与设置

选曲页按 **F6** 或点底栏「判定规则」，也可在设置中搜索「判定」「长条」或「炸弹」。点「应用」后保存。Esc、关闭和取消会还原打开时的选择。快捷键可在[快捷键设置](ui.md#快捷键)中改绑。

- **游戏判定**在 BMS / BMSON 上默认使用 [beatoraja AUTO](#bms-beatoraja)，[OJN](charts.md#o2jam) 默认 O2Jam Normal，其他谱面默认 osu!mania lazer。选 **osu!mania** 后可切换 **stable / ScoreV2 / lazer**，三档各自记住手动 OD。也可切换 YOKKO、BMS、Malody、Etterna、StepMania、Quaver、[EZ2AC FNEX](#ez2ac-fnex)、[O2Jam](#o2jam) 及其内置版本。BMS 5KEY、7KEY 只切换判定表，谱面键数不变。点击[顶部标签](../../game/pages/play/judgement/rule_tabs.gd)或用 PgUp / PgDn 切换游戏。规则立即生效，文字和下划线平滑过渡。关闭界面动效后直接切换。
- **尾判**默认开启，按所选游戏的原生规则处理松键。关闭后，普通长条按到尾部自动完成，只保留头判，不额外计尾分。过早松开仍可能断条。Etterna 续按、滚条、抬键音符和 HCN 持续血量沿用各自规则。
- **炸弹**默认开启。首页设置和选曲 F6 仅在 BMS、Etterna、StepMania、Quaver 判定下显示整行开关。按模式显示，不依赖当前谱面是否含炸弹。所有普通游玩仍共用该偏好。开启后，按实际读入的谱面显示并判定炸弹，无需等待曲库分析。关闭后炸弹不绘制、不触发音效、不参与判定和计数。切换到无炸弹谱面保留偏好，成绩指纹不受这个开关影响。
- **No Pause** 所有判定模式都可设置，只有 Etterna 和 StepMania 默认开启。每个模式独立保存，同模式下各版本共用。手动游玩时单按 Esc 直接退回当前选曲，点按分数区域仍需长按确认退出。关闭后恢复正常暂停。独立于 F1 的 NP 模组，不改变成绩指纹、回放、自动演奏、段位和系统挂起行为。[Windows 隔离短局](../../tests/SongSelect/no_pause.gd)验证了开关两种状态。
- **判定档位**在 F6 面板上调节。osu!mania 用 OD 0–10 滑杆，步长 0.1。Etterna 选 J4–J9，StepMania 选 J1–J9，BMS 选 R0–R4，Malody 选 A–E，YOKKO 和 Quaver 选 75%、90%、100%、110% 或 125%。EZ2AC 固定，O2Jam 跟随 BPM。`Judge / Fast / Late` 表格只读，行内色条与[时间尺](../../game/pages/play/judgement/ruler.gd)共用刻度，展示模组生效后的窗口。滑动时间尺时会高亮对应判定行。
- 各版本分别记住手动档位。BMS AUTO 手动指定 RANK 后仍按谱面键数选表。倍速面板的 OD 换算和手动档位以最后一次选择为准。点「还原判定」恢复当前版本的自动匹配，保留其他版本、尾判和炸弹设置。点「应用」后在[选曲栏](song-select.md#谱面参数)显示实际档位。
- [判定表](../../game/pages/play/judgement/window_row.gd)的 Fast 和 Late 列显示原始窗口，时间尺和最右侧 Window 列显示应用 Mod 后的谱面毫秒。滑动、点按或按左右键试判，Shift 微调 0.1 ms，Home 回到零点。时间尺显示试判结果，表格同步高亮对应行。试判不产生真实输入或成绩。
- 默认按谱面 OD 或 RANK 匹配。独立的倍速面板可用「判定 OD」选择标准档位（0–10，每格 0.1）。osu!mania 使用该 OD，EZ2AC 使用固定窗、O2Jam 跟随 BPM，两者都禁用 OD 调节，其余规则匹配最接近的预设。点数值旁的回转箭头恢复跟谱。

## 转换依据

[JudgementConversion](../../src/Core/Play/JudgementConversion.cs) 只使用谱面判定信息。每次从原始难度计算，连续换档不会累积舍入误差。优先使用 DA 明确指定的 OD，其次为 osu!mania 的 OverallDifficulty 或 [BMS](../../src/Import/BmsReader.cs) 有效的 `#RANK` 0–4。经典 BMS 的 `#DEFEXRANK` 和 `#RANK` 取文件中最后一条生效的声明。[扩展倍率](#bms-beatoraja)用于预览、游玩、段位和回放。星数、PLAYLEVEL 和谱面密度不参与转换。没有可用依据时使用目标版本的标准档。

以 osu!mania 的 300 / 200 或 BMS 的 GREAT / GOOD 为两个参考窗。对每个候选的两档窗口，分别计算与参考窗的相对差，将两项平方后相加并取最小值。比较的是未叠加速度、EZ 和 HR 的时间。osu!mania 读取原始 OD 时直接跟随，BMS 读取同一键型原生 RANK 时直接采用。其余跨规则结果用 **≈** 标示，表示时间接近。不同规则的连击、长条和准确率不能等价换算。

| 目标规则 | 比较窗口 | OD9 的匹配结果 |
| --- | --- | --- |
| osu!mania stable / ScoreV2 / lazer | 300 / 200 | OD9，37.5 / 70.5 ms |
| BMS 7KEY / 5KEY | GREAT / GOOD | R1 / R2 |
| Malody 4 PC / V / V Pro | BEST / COOL | C / D / C |
| Etterna、StepMania | PERFECT / GREAT | J5，37.8 / 75.6 ms |
| YOKKO / Quaver | PERFECT / GREAT | 均为 90% |

## 判定与计分

[JudgementProfile](../../src/Core/Play/JudgementProfile.cs) 表示单局配置。[JudgementRules](../../src/Core/Play/JudgementRules.cs) 编译早晚窗口、超时点和长条规则。[Judgement](../../src/Core/Play/Judgement.cs) 按有序输入与跨轨截止时间推进，边界本身算命中。[Result](../../src/Core/Play/Result.cs) 计算各档数量、连击与准确率。基础满分为 1,000,000，按项目的 Mod 倍率结算。osu!mania、StepMania 和 EZ2AC 血量归零时失败，NF 允许继续游玩。下表列出两个开关都开启时的规则。

| 规则 | 预设与权重 | 长条和特殊判定 |
| --- | --- | --- |
| YOKKO | 100% 档为 40 / 85 / 135 ms，权重为 100% / 70% / 30% | 每条计一次，按至尾部保留头判，提前松开取较低档 |
| [BMS](https://github.com/exch-bms2/beatoraja/blob/master/src/bms/player/beatoraja/play/JudgeProperty.java) | R0–R4。PGREAT / GREAT 给 2 / 1 EX，其余零分。7KEY 的 BAD 早晚宽度不同。盘轨预设在 RANK 缩放前两侧各放宽 10 毫秒 | 独立尾窗。LNMODE 2 / 3 头尾分别计分，HCN 持续影响血量。BAD 与 POOR 断连，空按 MISS 不消耗下一颗音符，5KEY 空按断连 |
| [osu!mania stable](https://osu.ppy.sh/wiki/en/Gameplay/Judgement/osu%21mania) | OD 0–10，步长 0.1。MAX 和 300 同为 300，其余为 200 / 100 / 50 / 0。单点只能早侧得 50 | ScoreV1 头尾偏差合并计一次，长条按住期间另计连击 |
| [osu!mania ScoreV2](https://osu.ppy.sh/wiki/en/Gameplay/Judgement/osu%21mania#scorev2) | MAX 窗随 OD 变化，准确率按 MAX 305、300 计。按下与松开均无晚侧 50 | [头尾分判](https://osu.ppy.sh/wiki/en/Gameplay/Hit_object/Hold_note#scorev2)，尾窗放宽至 1.5 倍，断条续按尾判最高 50，条身不加连击 |
| [osu!mania lazer](https://github.com/ppy/osu/blob/master/osu.Game.Rulesets.Mania/Scoring/ManiaHitWindows.cs) | MAX 按 305 计算。两侧均可得 50 | 长条头尾各计一次，默认尾窗为头窗的 1.5 倍。早断后续按会限制尾判 |
| Malody Key | A–E。BEST / COOL / GOOD / MISS 给 100% / 75% / 25% / 0%。C 档下 4 PC 和 V Pro 为 36 / 76 / 110 ms，V 为 45 / 85 / 130 ms | 尾窗内松开保留头判。采用[社区整理的判定数据](https://github.com/LeoBlackMT/osumania_map_analyser/blob/main/docs/features/malody-od.md)和 [V 版参考表](https://github.com/LeoBlackMT/osumania_map_analyser/blob/main/tools/malody-v-od-check/verify.py)，未获官方客户端逐项验证 |
| [Etterna](https://github.com/etternagame/etterna/blob/master/src/Etterna/Singletons/GameState.h) | J4–J9（Justice），前四窗按等级缩放，默认第五窗 180 ms。[Wife3](https://github.com/etternagame/etterna/blob/master/src/RageUtil/Utils/RageUtil.h) 按偏差连续计分 | [非叠键轨道](../../src/Core/Play/EtternaLane.cs)优先命中最近的未判音符，等距取较晚者。默认松键后 250 ms 可续按，滚条 500 ms，地雷 75 ms。DROP 和 MINE 单列扣分，不增加准确率分母 |
| [StepMania 5.1](https://github.com/stepmania/stepmania/blob/5_1-new/src/Player.cpp#L104-L132) | [J1–J9](https://github.com/stepmania/stepmania/blob/5_1-new/src/ScreenOptionsMasterPrefs.cpp#L466-L474) 缩放五档和特殊窗口。J4 为 ±22.5 / 45 / 90 / 135 / 180 ms。按 [Dance Points](https://github.com/stepmania/stepmania/blob/5_1-new/Themes/_fallback/metrics.ini#L1340-L1351) 逐音符给 3 / 2 / 1 / 0 / 0 分并折合百万分 | J4 续按 250 ms，滚条 500 ms，炸弹 ±90 ms，触雷扣 2 分。开启尾判时长条和滚条完成另得 3 分。使用 YOKKO 逐键连击和叠键规则。已做[合成谱短测](../../tests/Play/StepManiaChecks.cs)，未与原客户端逐谱对照 |
| Quaver | Standard 预设，五档命中与 MISS | 长条分头尾，默认尾窗为头窗的 1.5 倍 |
| [EZ2AC FNEX](#ez2ac-fnex) | KOOL / COOL / GOOD / MISS / FAIL，固定窗 | 头判一次，按住时每个十六分音符加连击，尾部无判定 |
| [O2Jam](#o2jam) | COOL / GOOD / BAD / MISS，判定窗跟随 BPM | 默认头尾分判。OJN 按各自的节拍位置判定，其他格式沿用按下时的窗口 |

- 固定倍速下，Malody 4 PC 保留谱面毫秒，其余预设按倍速缩放谱面窗口。osu!mania 的 DT / HT 在换算到谱面时间后取整。动态变速保持谱面窗。EZ / HR 放宽或收紧有效窗口。CL 作用于 YOKKO 和 osu!mania 的原生窗口。NR 在允许的尾窗内免除松键降档。
- [同轨连打选音](../../src/Core/Play/HeadPriority.cs)在 YOKKO、O2Jam、Malody 和 Quaver 下优先取第一颗可得最高档的音符。只跳过已过最高档晚窗的单点，跳过的单点先记 MISS。没有最高档候选时保留原顺序。选音不消耗药丸。EZ2AC 仅在下一颗到达起点后才跳过前面的单点，保留叠键和条身规则。
- O2Jam、Quaver、osu!mania stable 和 ScoreV2 下，长条已断且已到尾点时，下一颗落入最高档的按键可直接命中新头，断条按漏判结算。尾点前仍可按各预设续按。stable 关闭尾判或启用 NR 时仍保留提前命中的同轨锁定。
- F6 新局和换规则试算由 [JudgementConversion](../../src/Core/Play/JudgementConversion.cs) 选择对应策略。回放按需记录 `PreferPerfectHead` 和 `IndependentHeadLock`，成绩指纹分别追加 `perfect-head` 和 `head-lock`。缺少标记的旧回放保持原顺序。[短测](../../tests/Play/HeadPriorityChecks.cs)随 `--judgement` 运行。Windows 已用六份 4K 回放交叉复算 15 个预设，并用合成谱检查跨 BPM、连打、断条和帧步长。未与原客户端实机比对。
- [lazer 同轨顺序](../../src/Core/Play/LazerNoteLock.cs)会在命中下一颗后补判前面的漏键。未抓住的长条不能继承旧按键。提前松手可直接判尾部 MISS，过早断条后补按最多得 50，同一根长条的中段只断连一次。参考 [OrderedHitPolicy](https://github.com/ppy/osu/blob/master/osu.Game.Rulesets.Mania/UI/OrderedHitPolicy.cs) 和 [长条尾判](https://github.com/ppy/osu/blob/master/osu.Game.Rulesets.Mania/Objects/Drawables/DrawableHoldNoteTail.cs)。
- [stable 长条](../../src/Core/Play/StableHolds.cs)单独处理续按、断条和超时。提前命中时，同轨锁定至该音符的起点。长条每满 [100 ms](https://osu.ppy.sh/wiki/en/Help_centre/Upgrading_to_lazer) 可加连击，计数点不影响判定数量。回放按[原采样帧](../../src/Core/Play/StableFrameClock.cs)确认按住，晚侧 100 档边界先处理超时。验证见 [ManiaReplayChecks](../../tests/Play/ManiaReplayChecks.cs) 和[实库对照](replays.md#原成绩与复算)。
- [BMS HCN 血量](../../src/Core/Play/BmsChargeGauge.cs)参照 [beatoraja 的 JudgeManager](https://github.com/exch-bms2/beatoraja/blob/master/src/bms/player/beatoraja/play/JudgeManager.java)。按住和松开的谱面时间相互抵消，每积累 200 毫秒按本局血条 GREAT 回血量或 Miss 扣血量的一半结算，不额外增加 EX 或连击。短测见 [BmsChecks](../../tests/Play/BmsChecks.cs)。
- 同轨叠键按[项目的共按规则](play.md#osumania-变速与叠键)处理。多个重叠尾点只要求最后一次物理松键。保留项目自己的血条和失败挑战，未逐帧复现各客户端全部计分、回放及转盘行为。

## BMS beatoraja

BMS / BME / BML 和 BMSON 默认使用 **F6 → BMS → AUTO**，按原始键数选表。5K / 10K 用 5KEY，7K / 14K 用 7KEY，盘轨和自动盘不改变选表。经典 BMS 缺少有效 RANK 时仍使用 beatoraja 标准档。9 键 PMS 和 popn-9k 沿用普通谱面设置。可在 F6 手动固定表或切换到其他判定。

[BmsTiming](../../src/Core/Play/BmsTiming.cs) 对照 [JudgeProperty](https://github.com/exch-bms2/beatoraja/blob/master/src/bms/player/beatoraja/play/JudgeProperty.java) 和 [BMSPlayerRule](https://github.com/exch-bms2/beatoraja/blob/master/src/bms/player/beatoraja/play/BMSPlayerRule.java)。R0–R4 对应 25%、50%、75%、100%、125%。`#DEFEXRANK` 乘以 0.75 后向下取整，BMSON 的 `judge_rank` 百分比直接向下取整，省略为 100%，旧值 0–4 按档位处理。有效倍率限制为 1%–1000%。例如 `#DEFEXRANK 120` 与 BMSON 的 90% 使用相同的窗口。

| NORMAL（R2），原速无 Mod | PGREAT | GREAT | GOOD | BAD（早 / 晚） |
| --- | ---: | ---: | ---: | ---: |
| 7KEY 键盘 | ±15 ms | ±45 ms | ±112.5 ms | 165 / 210 ms |
| 7KEY 盘 | ±22.5 ms | ±52.5 ms | ±120 ms | 172.5 / 217.5 ms |
| 5KEY 键盘 | ±15 ms | ±37.5 ms | ±75 ms | 112.5 / 112.5 ms |
| 5KEY 盘 | ±22.5 ms | ±45 ms | ±82.5 ms | 120 / 120 ms |

- [BeatorajaLane](../../src/Core/Play/BeatorajaLane.cs) 按默认 [Combo](https://github.com/exch-bms2/beatoraja/blob/master/src/bms/player/beatoraja/play/JudgeAlgorithm.java) 选音。前一颗还在 GOOD 内就优先打前一颗。超过晚 GOOD 后可以打后面的音符，跳过的音符在自己的晚 BAD 窗内仍可补打，超时才给 POOR。
- [长条与地雷](https://github.com/exch-bms2/beatoraja/blob/master/src/bms/player/beatoraja/play/JudgeManager.java)在默认尾判开启时，普通 LN 只结算一次。提前松开取头尾较低档，最差 BAD。提前松出 GOOD 或更好时等到尾点结算，其间重按可取消这次松手。CN / HCN 漏头时头尾各给 POOR，提前断尾立即结算，HCN 后续按住仍可回血。炸弹按通过时的键态扣血，不占 EX 分母，不断连。
- Windows 已用 `dotnet run --project tests/Play --no-restore -- --bms` 做[边界和短回放](../../tests/Play/BeatorajaJudgementChecks.cs)及 F6 无界面交互验证。YOKKO 沿用整数毫秒谱面时间、项目血条和叠键规则。含叠键、滚条或抬键的轨道沿用共用选音路径。盘尾以单轨松键代替双向反转，BMSON 混合长条仍按整谱模式处理。未对照原客户端逐帧实测，实体转盘和移动端待测。旧 BMS 回放按更新后的逻辑复算，成绩窗口指纹另加 `bms2`。

### 击键反馈

- [键音](../../src/Runtime/Play/BmsKeySound.cs)参照 [JudgeManager](https://github.com/exch-bms2/beatoraja/blob/master/src/bms/player/beatoraja/play/JudgeManager.java)。使用 BMS 判定游玩 BMS / BMSON 时，空按 MISS 播放对应音符的键音。判定窗外按同轨最近的普通键音或隐形换音发声，首音之前可以试按。补按不重放长条音，地雷不会作为普通键音。空按不占用 BMSON 正式命中所需的切片。
- [内置盘面反馈](../../game/gameplay/skins/StageKey.cs)将按键灯和命中闪光分开。[按键状态](../../src/Runtime/Play/LaneFeedback.cs)跟随实际按放，松开后快速衰减。命中闪光按 [PlaySkin 默认触发档位](https://github.com/exch-bms2/beatoraja/blob/master/src/bms/player/beatoraja/play/PlaySkin.java)只在 PGREAT / GREAT 结算时触发。普通 LN 起点亮键、终点按结算闪光，CN / HCN 头尾独立。动画用播放毫秒，视觉偏移不移动反馈起点，时长和亮度由 YOKKO 调校。
- [判定文字与连击](../../game/gameplay/skins/BmsFeedback.cs)按播放毫秒从命中时刻计算，首帧显示判定，32 ms 达到峰值，158 ms 回稳。和弦共用一次回弹，密集连打从当前大小接续并降低幅度。普通判定在 164–322 ms 淡出，BAD、POOR 和空按 MISS 延至 282–440 ms。ORBIT 和 aerial 固定字号，GenericTheme 的 PGREAT 图集连续混色。布局编辑器保留静态基准大小，不改变判定窗口与成绩。
- [反馈短测](../../tests/Play/BeatorajaFeedbackChecks.cs)随 `--bms` 检查模拟采样、同轨换音、和弦切片、1.5 倍回放、密集判定接续、淡出和回退。Windows 已用 [7K+1S 静音短局](../../tests/Skins/bms_stages.gd)检查 ORBIT、aerial 和 GenericTheme。尚未测量实际按键至扬声器延迟。

## EZ2AC FNEX

选曲用 **F6 → EZ2AC → 应用**，或在[模拟结算](studio.md)中用同一份按键试算。按 Ez2Lazer 的 [FNEX 判定窗与分值](https://github.com/SK-la/Ez2Lazer/blob/5783f9ae32bcce2716e673238d6b94225d507fac/osu.Game.Rulesets.Mania/EzMania/Helper/HitModeHelper.cs) 和[长条规则](https://github.com/SK-la/Ez2Lazer/blob/5783f9ae32bcce2716e673238d6b94225d507fac/osu.Game.Rulesets.Mania/EzMania/ReplayJudge/Mappings/Ez2AcHitModeJudgement.cs)实现。适用于 YOKKO 已支持的谱面和现有键位。本项不导入街机资源，也不改变轨道布局。

| 判定 | 单点误差绝对值（1×，无 Mod） | 基础分 | 默认血量 | 连击 |
| --- | --- | ---: | ---: | --- |
| KOOL | ≤ 16.67 ms | 300 | +0.4% | +1 |
| COOL | ≤ 33.33 ms | 150 | +0.3% | +1 |
| GOOD | ≤ 83.33 ms | 41 | +0.1% | +1 |
| MISS | ≤ 100 ms | 0 | −3% | +1 |
| FAIL | 早按超过 100 ms 至 116.67 ms，或迟于 100 ms | 0 | −5% | 归零 |

- 从最高档向下匹配。早于 −116.67 ms 的按键不消耗音符。MISS 和 FAIL 都纳入失误片段。默认[血量](../../src/Core/Mods/ManiaHealthState.cs)归零即失败，NF 可继续，另选血条 Mod 时以该血条为准。
- [长条](../../src/Core/Play/Ez2AcLane.cs)只在头部计一次，COOL 升为 KOOL，其他档不变。按[头部拍长的四分之一](https://github.com/SK-la/Ez2Lazer/blob/5783f9ae32bcce2716e673238d6b94225d507fac/osu.Game.Rulesets.Mania/Objects/HoldNote.cs)计算加连点，尾前 0.5 ms 截止。没有加连点的短条在尾前 0.5 ms 给一次机会。按住时每点加一次连击，恰好在该点松开或重新按下都跳过该点。中途松手、漏点和尾部不计分、不扣血、不断连。即使条头 FAIL，重新按住仍可获得后续连击。
- 基础分上限为每个计分音符 300 分。准确率用已判音符作分母，百万分用全谱作分母，再应用本局 Mod 倍率。结算和试算另列基础分、上限和长条额外连击。例子为五档各一次，基础分 491 / 1500，得 327333 分。
- OD、RANK 和尾判开关均不影响此预设。回到其他规则后保留原有选择。按键误差条、回放重算和个人最佳分差使用同一套判定，长条加连点不产生新的按键误差或分差。

## O2Jam

[OJN](charts.md#o2jam) 的 EX、NX、HX 都默认使用 Normal。选曲 **F6 → O2Jam** 可以切换档位，其他格式也可手动选用。Easy / Normal / Hard 切换[血量变化表](../../src/Core/Mods/ManiaHealthState.cs)，三个档位共用判定窗。面板按选曲提供的 BPM 预览，缺省为 120。

- OJN 新局使用[节拍窗口](../../src/Core/Play/O2JamGrid.cs)，参考 [CXO2 的 PC 判定实现](https://github.com/SirusDoma/CXO2/blob/74faa6664191f384c53b342ef0790524071a8f83/src/CXO2/Core/Judgements/RenderPositionJudgementStrategy.cpp)。每四拍 192 格，COOL、GOOD、BAD 分别为双侧 6、18、25 格，松键 BAD 为 24 格，含边界。头尾各自按原谱小数毫秒定位，跨 BPM 分段累加拍数，SV 不影响判定。回放保存 `O2JamGrid`，成绩规则指纹带 `ojn192`。
- 其他格式手选 O2Jam 和未记录该标记的旧回放沿用[原有窗口](../../src/Core/Play/O2JamState.cs)。按键时 BPM 最低取 75，原速双侧上限为 7500、22500、31250 除以 BPM 毫秒，松键沿用按下窗口。
- 参照 Ez2Lazer 的[判定与分值](https://github.com/SK-la/Ez2Lazer/blob/5783f9ae32bcce2716e673238d6b94225d507fac/osu.Game.Rulesets.Mania/EzMania/Helper/HitModeHelper.cs)、[药丸](https://github.com/SK-la/Ez2Lazer/blob/5783f9ae32bcce2716e673238d6b94225d507fac/osu.Game.Rulesets.Mania/EzMania/ReplayJudge/Mappings/O2HitModeJudgement.cs)和[血量](https://github.com/SK-la/Ez2Lazer/blob/5783f9ae32bcce2716e673238d6b94225d507fac/osu.Game.Rulesets.Mania/EzMania/Helper/HealthModeHelper.cs)。[计分](../../src/Core/Play/Result.cs)按 300 / 150 / 0 / 0 折合百万分，未救回的 BAD 和 MISS 都计失误、断连。
- 连续 15 个 COOL 得 1 颗药丸，至多 5 颗。按下或有效松键打出 BAD 时自动消耗 1 颗改为 COOL，不能救回断条或 MISS。选用其他血条 Mod 时停用药丸。[局内显示](../../game/gameplay/hud/O2Pills.cs)跟随血条显隐。
- [JAM 槽](../../src/Core/Play/O2JamState.cs)按[早期国服玩法资料](https://game.zol.com.cn/42/420239.html)累计，COOL 加 200，GOOD 加 100，达到 5000 清槽并增加一级 JAM。按药丸救回后的判定计入，未救回的 BAD、MISS 和断条清空槽与当前 JAM。局内显示当前 JAM，结算显示 MAX JAM。血条 Mod 不停用 JAM。
- [经典 PC 计分资料](https://moegirl.uk/index.php?title=O2Jam&variant=zh-cn)给出 COOL 加 200 + 10 × JAM，GOOD 加 100 + 5 × JAM，BAD 加 4，MISS 扣 10。按药丸修正后的最终判定结算，最低 0 分，先用当前 JAM 计分再更新槽，顺序参考 [open2jam](https://github.com/open2jamorg/open2jam/blob/11384b3ca957828ae66a72c9e28edd42c97952d5/src/org/open2jam/render/Render.java)。局内和结算主分显示经典分，本地成绩和回放摘要单独保存，榜单与联机仍使用 YOKKO 百万分。
- Windows 已用 [O2JamChecks](../../tests/Play/O2JamChecks.cs) 检查跨 BPM、血量、药丸和回放，还验证了四语面板与 4K 静音短局。命令见[结算短测](studio.md#短测)。[实谱对照](charts.md#o2jam)使用自动输入和公开参考规则，未与原版客户端逐帧比对。

## 数据流与短测

1. [选曲条目](../../game/bridge/SongCatalog.cs)传递格式、OD、BMS RANK 和来源键数，炸弹开关不依赖后台读谱的结果。[面板](../../game/pages/play/judgement/judgement.tscn)通过 [JudgementBridge](../../game/bridge/JudgementBridge.cs) 调用 [JudgementSelection](../../src/Runtime/Play/JudgementSelection.cs)。[偏好](../../src/Runtime/Play/JudgementPreferences.cs)写入 `user://judgement.cfg`。v3 分开保存 BMS、OJN 与其他谱面的游戏、版本、手动 OD 和各版本的原生档位，尾判和炸弹开关共用。旧配置缺少 OJN 时从 O2Jam Normal 开始。升级时 BMS 从 AUTO 开始，其他谱面沿用 v1 游戏和版本或 v2 的完整设置。独立预览不写入。
2. [PlayBridge](../../game/bridge/PlayBridge.cs) 在开局前捕获选择，读谱后按实际难度和炸弹音符确定本局配置。关闭炸弹时，[PlayChart.ForJudgement](../../src/Core/Play/PlayChart.cs)在准备阶段过滤炸弹，保留原谱时间轴。[PlaySession](../../src/Runtime/Play/PlaySession.cs) 的重试、自动输入和判定使用同一份配置。[回放](replays.md)优先采用已记录的规则，保留个人偏好。[本地成绩](../../src/Library/Selection/SongHistory.cs)附带配置、显示名和生效窗口指纹。
3. 增量构建后运行 `dotnet run --project tests/Play --no-restore -- --judgement` 检查[边界、转换与短回放](../../tests/Play/JudgementChecks.cs)，含 [FNEX 计分、续按、YNR 读写和分差](../../tests/Play/Ez2AcChecks.cs)。用 Godot 4.6.3 .NET 执行 `--headless --path game --audio-driver Dummy --script ../tests/SongSelect/judgement.gd` 检查[OD 滑杆、J 档、选曲栏、还原、切换游戏、炸弹与 No Pause 显隐、取消与配置恢复](../../tests/SongSelect/judgement.gd)。

Windows Debug 已检查 2560×1440 中文和 1280×720 英文界面、设置恢复与短回放。FNEX 另查了 2560×1440 中英日韩面板、4K 静音自动演奏和模拟结算，未做街机实机对照。用 `dotnet run --project tests/Play --no-restore -- --stars` 检查 Quaver 炸弹标记和缓存。Windows 2K 已用同一张 Quaver 4K 静音测试谱核对炸弹开关两种状态的局内显示。移动端真机与在线联机待验证。
