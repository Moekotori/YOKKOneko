# 判定规则与智能转换

[项目地图](../../MAP.md) · [选曲](song-select.md) · [游玩](play.md) · [Mod](mods.md) · [谱面导入](charts.md) · [回放](replays.md)

## 选曲与设置

选曲页按 **F6** 或点底栏「判定规则」，也可在设置中搜索「判定」「长条」或「炸弹」。点「应用」后保存。Esc、关闭和取消会还原打开时的选择。快捷键可在[快捷键设置](ui.md#快捷键)中改绑。

- **游戏判定**默认 osu!mania lazer。可切换 Neko、BMS、osu!mania、Malody、Etterna、Quaver、[EZ2AC FNEX](#ez2ac-fnex)、[O2Jam](#o2jam) 及其内置版本。BMS 5KEY、7KEY 只切换判定表，谱面键数不变。PgUp / PgDn 切换游戏。
- **长条尾判定（LN）**默认开启，按所选游戏的原生规则处理松键。关闭后，普通长条按到尾部自动完成，只保留头判，不额外计尾分。过早松开仍可能断条。Etterna 续按、滚条、抬键音符和 HCN 持续血量沿用各自规则。
- **炸弹**默认开启。首页没有选定谱面时可设置偏好。选曲时只在已确认含炸弹的难度上可操作。关闭后炸弹不绘制、不触发音效、不参与判定和计数。切换到无炸弹谱面保留偏好，成绩指纹不受这个开关影响。
- 判定表只能查看。时间尺和「实际生效」显示应用 Mod 后的谱面毫秒。滑动、点按或按左右键试判，Shift 微调 0.1 ms，Home 回到零点。试判不产生真实输入或成绩。
- 默认按谱面 OD 或 RANK 匹配。独立的倍速面板可用「判定 OD」选择标准档位（0–10，每格 0.1）。osu!mania 使用该 OD，EZ2AC 使用固定窗、O2Jam 跟随 BPM，两者都禁用 OD 调节，其余规则匹配最接近的预设。点数值旁的回转箭头恢复跟谱。

## 转换依据

[JudgementConversion](../../src/Core/Play/JudgementConversion.cs) 只使用谱面判定信息。每次从原始难度计算，连续换档不会累积舍入误差。优先使用 DA 明确指定的 OD，其次为 osu!mania 的 OverallDifficulty 或 [BMS](../../src/Import/BmsReader.cs) 有效的 `#RANK` 0–4。经典 BMS 的 `#DEFEXRANK` 和 `#RANK` 取文件中最后一条生效的声明。扩展值按 NORMAL 的百分比保留，游玩时将百分比乘以 0.75 后向下取整，再匹配最接近的 25%、50%、75%、100% 或 125% 档位。星数、PLAYLEVEL 和谱面密度不参与转换。没有可用依据时使用目标版本的标准档。

以 osu!mania 的 300 / 200 或 BMS 的 GREAT / GOOD 为两个参考窗。对每个候选的两档窗口，分别计算与参考窗的相对差，将两项平方后相加并取最小值。比较的是未叠加速度、EZ 和 HR 的时间。osu!mania 读取原始 OD 时直接跟随，BMS 读取同一键型原生 RANK 时直接采用。其余跨规则结果用 **≈** 标示，表示时间接近。不同规则的连击、长条和准确率不能等价换算。

| 目标规则 | 比较窗口 | OD9 的匹配结果 |
| --- | --- | --- |
| osu!mania stable / lazer | 300 / 200 | OD9，37.5 / 70.5 ms |
| BMS 7KEY / 5KEY | GREAT / GOOD | R1 / R2 |
| Malody 4 PC / V / V Pro | BEST / COOL | C / D / C |
| Etterna | PERFECT / GREAT | J5，37.8 / 75.6 ms |
| Neko / Quaver | PERFECT / GREAT | 均为 90% |

## 判定与计分

[JudgementProfile](../../src/Core/Play/JudgementProfile.cs) 表示单局配置。[JudgementRules](../../src/Core/Play/JudgementRules.cs) 编译早晚窗口、超时点和长条规则。[Judgement](../../src/Core/Play/Judgement.cs) 按有序输入与跨轨截止时间推进，边界本身算命中。[Result](../../src/Core/Play/Result.cs) 计算各档数量、连击与准确率。基础满分为 1,000,000，按项目的 Mod 倍率结算。osu!mania 和 EZ2AC 血量归零时失败，NF 允许继续游玩。下表列出两个开关都开启时的规则。

| 规则 | 预设与权重 | 长条和特殊判定 |
| --- | --- | --- |
| Neko | 100% 档为 40 / 85 / 135 ms，权重为 100% / 70% / 30% | 每条计一次，按至尾部保留头判，提前松开取较低档 |
| [BMS](https://github.com/exch-bms2/beatoraja/blob/master/src/bms/player/beatoraja/play/JudgeProperty.java) | R0–R4。PGREAT / GREAT 给 2 / 1 EX，其余零分。7KEY 的 BAD 早晚宽度不同。盘轨预设在 RANK 缩放前两侧各放宽 10 毫秒 | 独立尾窗。LNMODE 2 / 3 头尾分别计分，HCN 持续影响血量。BAD 与 POOR 断连，空按 MISS 不消耗下一颗音符，5KEY 空按断连 |
| [osu!mania stable](https://osu.ppy.sh/wiki/en/Gameplay/Judgement/osu%21mania) | OD 0–10，步长 0.1。MAX 和 300 同为 300，其余为 200 / 100 / 50 / 0。单点只能早侧得 50 | ScoreV1 头尾偏差合并计一次，长条按住期间另计连击 |
| [osu!mania lazer](https://github.com/ppy/osu/blob/master/osu.Game.Rulesets.Mania/Scoring/ManiaHitWindows.cs) | MAX 按 305 计算。两侧均可得 50 | 长条头尾各计一次，默认尾窗为头窗的 1.5 倍。早断后续按会限制尾判 |
| Malody Key | A–E。BEST / COOL / GOOD / MISS 给 100% / 75% / 25% / 0%。C 档下 4 PC 和 V Pro 为 36 / 76 / 110 ms，V 为 45 / 85 / 130 ms | 尾窗内松开保留头判。采用[社区整理的判定数据](https://github.com/LeoBlackMT/osumania_map_analyser/blob/main/docs/features/malody-od.md)和 [V 版参考表](https://github.com/LeoBlackMT/osumania_map_analyser/blob/main/tools/malody-v-od-check/verify.py)，未获官方客户端逐项验证 |
| [Etterna](https://github.com/etternagame/etterna/blob/master/src/Etterna/Singletons/GameState.h) | J4–J9（Justice），前四窗按等级缩放，默认第五窗 180 ms。[Wife3](https://github.com/etternagame/etterna/blob/master/src/RageUtil/Utils/RageUtil.h) 按偏差连续计分 | [非叠键轨道](../../src/Core/Play/EtternaLane.cs)优先命中最近的未判音符，等距取较晚者。默认松键后 250 ms 可续按，滚条 500 ms，地雷 75 ms。DROP 和 MINE 单列扣分，不增加准确率分母 |
| Quaver | Standard 预设，五档命中与 MISS | 长条分头尾，默认尾窗为头窗的 1.5 倍 |
| [EZ2AC FNEX](#ez2ac-fnex) | KOOL / COOL / GOOD / MISS / FAIL，固定窗 | 头判一次，按住时每个十六分音符加连击，尾部无判定 |
| [O2Jam](#o2jam) | COOL / GOOD / BAD / MISS，判定窗跟随 BPM | 默认头尾分判，松键沿用按下时的判定窗 |

- 固定倍速下，Malody 4 PC 保留谱面毫秒，其余预设按倍速缩放谱面窗口。osu!mania 的 DT / HT 在换算到谱面时间后取整。动态变速保持谱面窗。EZ / HR 放宽或收紧有效窗口。CL 作用于 Neko 和 osu!mania 的原生窗口。NR 在允许的尾窗内免除松键降档。
- [lazer 同轨顺序](../../src/Core/Play/LazerNoteLock.cs)会在命中下一颗后补判前面的漏键。未抓住的长条不能继承旧按键。提前松手可直接判尾部 MISS，过早断条后补按最多得 50，同一根长条的中段只断连一次。参考 [OrderedHitPolicy](https://github.com/ppy/osu/blob/master/osu.Game.Rulesets.Mania/UI/OrderedHitPolicy.cs) 和 [长条尾判](https://github.com/ppy/osu/blob/master/osu.Game.Rulesets.Mania/Objects/Drawables/DrawableHoldNoteTail.cs)。
- [stable 长条](../../src/Core/Play/StableHolds.cs)单独处理续按、断条和超时。提前命中时，同轨锁定至该音符的起点。长条每满 [100 ms](https://osu.ppy.sh/wiki/en/Help_centre/Upgrading_to_lazer) 可加连击，计数点不影响判定数量。回放按[原采样帧](../../src/Core/Play/StableFrameClock.cs)确认按住，晚侧 100 档边界先处理超时。验证见 [ManiaReplayChecks](../../tests/Play/ManiaReplayChecks.cs) 和[实库对照](replays.md#原成绩与复算)。
- [BMS HCN 血量](../../src/Core/Play/BmsChargeGauge.cs)参照 [beatoraja 的 JudgeManager](https://github.com/exch-bms2/beatoraja/blob/master/src/bms/player/beatoraja/play/JudgeManager.java)。按住和松开的谱面时间相互抵消，每积累 200 毫秒按本局血条 GREAT 回血量或 Miss 扣血量的一半结算，不额外增加 EX 或连击。短测见 [BmsChecks](../../tests/Play/BmsChecks.cs)。
- 同轨叠键按[项目的共按规则](play.md#osumania-变速与叠键)处理。多个重叠尾点只要求最后一次物理松键。保留项目自己的血条和失败挑战，未逐帧复现各客户端全部计分、回放及转盘行为。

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

选曲 **F6 → O2Jam**，默认 Normal。Easy / Normal / Hard 切换[血量变化表](../../src/Core/Mods/ManiaHealthState.cs)，三个档位共用判定窗。面板按选曲提供的 BPM 预览，缺省为 120。

- [实时和回放](../../src/Core/Play/O2JamState.cs)按按键所在时刻的 BPM 计算，最低取 75。原速 COOL、GOOD、BAD 的双侧上限分别为 7500、22500、31250 除以 BPM 毫秒，恰好落在边界算命中。BPM 变化可提前关闭或延长尚未过期的窗口，SV 不改变判定。长条中途变速不改变已取得的尾窗。
- 参照 Ez2Lazer 的[判定与分值](https://github.com/SK-la/Ez2Lazer/blob/5783f9ae32bcce2716e673238d6b94225d507fac/osu.Game.Rulesets.Mania/EzMania/Helper/HitModeHelper.cs)、[药丸](https://github.com/SK-la/Ez2Lazer/blob/5783f9ae32bcce2716e673238d6b94225d507fac/osu.Game.Rulesets.Mania/EzMania/ReplayJudge/Mappings/O2HitModeJudgement.cs)和[血量](https://github.com/SK-la/Ez2Lazer/blob/5783f9ae32bcce2716e673238d6b94225d507fac/osu.Game.Rulesets.Mania/EzMania/Helper/HealthModeHelper.cs)。[计分](../../src/Core/Play/Result.cs)按 300 / 150 / 0 / 0 折合百万分，未救回的 BAD 和 MISS 都计失误、断连。
- 连续 15 个 COOL 得 1 颗药丸，至多 5 颗。按下或有效松键打出 BAD 时自动消耗 1 颗改为 COOL，不能救回断条或 MISS。选用其他血条 Mod 时停用药丸。[局内显示](../../game/gameplay/hud/O2Pills.cs)跟随血条显隐。
- Windows 已用 [O2JamChecks](../../tests/Play/O2JamChecks.cs) 检查跨 BPM、血量、药丸和回放，还验证了四语面板与 4K 静音短局。命令见[结算短测](studio.md#短测)。未与原版客户端逐帧比对。

## 数据流与短测

1. [选曲条目](../../game/bridge/SongCatalog.cs)传递 OD、BMS RANK 和来源键数，复用[后台读谱](../../src/Library/Selection/SongStars.cs)取得当前难度和盘轨布局下的炸弹标记。[面板](../../game/pages/play/judgement/judgement.tscn)通过 [JudgementBridge](../../game/bridge/JudgementBridge.cs) 调用 [JudgementSelection](../../src/Runtime/Play/JudgementSelection.cs)。偏好写入 `user://judgement.cfg`，v1 配置只沿用游戏和版本，v2 的旧六组或七组配置还会保留各版本参考 OD、尾判和炸弹偏好。独立预览不写入。
2. [PlayBridge](../../game/bridge/PlayBridge.cs) 在开局前捕获选择，读谱后按实际难度和炸弹音符确定本局配置。关闭炸弹时，[PlayChart.ForJudgement](../../src/Core/Play/PlayChart.cs)在准备阶段过滤炸弹，保留原谱时间轴。[PlaySession](../../src/Runtime/Play/PlaySession.cs) 的重试、自动输入和判定使用同一份配置。[回放](replays.md)优先采用已记录的规则，保留个人偏好。[本地成绩](../../src/Library/Selection/SongHistory.cs)附带配置、显示名和生效窗口指纹。
3. 增量构建后运行 `dotnet run --project tests/Play --no-restore -- --judgement` 检查[边界、转换与短回放](../../tests/Play/JudgementChecks.cs)，含 [FNEX 计分、续按、YNR 读写和分差](../../tests/Play/Ez2AcChecks.cs)。用 Godot 4.6.3 .NET 执行 `--headless --path game --audio-driver Dummy --script ../tests/SongSelect/judgement.gd` 检查[只读窗口、切换游戏、两个开关、取消与配置恢复](../../tests/SongSelect/judgement.gd)。

Windows Debug 已检查 2560×1440 中文和 1280×720 英文界面、设置恢复与短回放。FNEX 另查了 2560×1440 中英日韩面板、4K 静音自动演奏和模拟结算，未做街机实机对照。用 `dotnet run --project tests/Play --no-restore -- --stars` 检查 Quaver 炸弹标记和缓存。移动端真机与在线联机待验证。
