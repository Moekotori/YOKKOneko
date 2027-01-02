# 各游戏判定对照

[判定地图](judgement.md) · [F6 换档](../../src/Core/Play/JudgementConversion.cs) · [同轨选音](../../src/Core/Play/HeadPriority.cs) · [长条与超时](../../src/Core/Play/Judgement.cs) · [计分](../../src/Core/Play/Result.cs)

检查的是 YOKKO 当前 F6 新局。原版侧按公开源码或官方文档推导，YOKKO 侧用短输入实际复算。没有启动外部客户端。osu!stable 以官方 Wiki 为准。O2Jam、EZ2AC 和 Malody 缺少足够的原版证据，下面单列参考实现和未确认项。YOKKO 自有预设没有外部原版。

## 先固定档位

相同的游戏名不保证每张谱都有相同的判定窗。F6 自动档会用源谱 OD 或 BMS RANK 选择接近的档位。下表为无 Mod、未手动固定档位的 osu!mania 谱面，用 [Match](../../src/Core/Play/JudgementConversion.cs) 实测。

| OD | Quaver | Malody 4 PC / V / V Pro | Etterna | BMS 5KEY / 7KEY |
| --- | --- | --- | --- | --- |
| 5.5 | 110% | B / C / B | J4 | R2 / R1 |
| 7 | 100% | B / C / B | J5 | R2 / R1 |
| 8.5 | 90% | C / D / C | J5 | R2 / R1 |

例如 Quaver 的首档由 19.8 ms 变为 16.2 ms。对照 Standard 时应固定 100%。O2Jam 跟 BPM，EZ2AC 固定，两者不参与 OD 匹配。上一轮 6 份 4K 回放对照的是选音前后的变化，无法证明与各客户端等价。

## 能核对原版源码或官方说明的差异

所有时间单位为毫秒。除标明 NR 外，均为 1×、无 Mod、尾判开启。长条示例统一为 1000–2000，按下时间默认为 1000。

### Quaver Standard

[官方说明](https://wiki.quavergame.com/docs/gameplay)与[默认窗口](https://github.com/Quaver/Quaver.API/blob/da97eba4b4ab566a4234b6c81aa2d39613dc1d6d/Quaver.API/Maps/Processors/Scoring/JudgementWindows.cs#L24-L43)给出相同的主要规则。YOKKO 100% 的五档头窗 18 / 43 / 76 / 106 / 127 和尾窗 1.5 倍相符，差异集中在选音和结算。

| 输入 | Quaver | YOKKO |
| --- | --- | --- |
| 同轨 1000、1100，只在 1095 按 | [取队首](https://github.com/Quaver/Quaver/blob/05ff59aefe0446efcefc6c20b1c6060b26a2589a/Quaver.Shared/Screens/Gameplay/Rulesets/Keys/HitObjects/HitObjectManagerKeys.cs#L498)，前一颗晚 95，Good | 前一颗 MISS，后一颗早 5，MARVELOUS |
| 长条一直按住 | [超时给 Good](https://github.com/Quaver/Quaver/blob/05ff59aefe0446efcefc6c20b1c6060b26a2589a/Quaver.Shared/Screens/Gameplay/Rulesets/Keys/HitObjects/HitObjectManagerKeys.cs#L666-L695)，保连 | MISS，断连 |
| 2170 松开 | [尾部 Okay 区间改判 Good](https://github.com/Quaver/Quaver.API/blob/da97eba4b4ab566a4234b6c81aa2d39613dc1d6d/Quaver.API/Maps/Processors/Scoring/ScoreProcessorKeys.cs#L215-L241) | OKAY。仅这一根长条时，准确率由原版公式的 62.5% 变为 0% |
| 漏头，1550 补按，2000 松开 | [漏头记两次 Miss](https://github.com/Quaver/Quaver/blob/05ff59aefe0446efcefc6c20b1c6060b26a2589a/Quaver.Shared/Screens/Gameplay/Rulesets/Keys/HitObjects/HitObjectManagerKeys.cs#L601-L655)，长条结束 | MISS + OKAY |
| 1400 松开，1900 补按，2000 再松 | [过早松手即判尾 Miss](https://github.com/Quaver/Quaver/blob/05ff59aefe0446efcefc6c20b1c6060b26a2589a/Quaver.Shared/Screens/Gameplay/Rulesets/Input/InputManagerKeys.cs#L402-L425) | 首次松手断连，补按后尾判 OKAY |

[原版队列](https://github.com/Quaver/Quaver/blob/05ff59aefe0446efcefc6c20b1c6060b26a2589a/Quaver.Shared/Screens/Gameplay/Rulesets/Keys/HitObjects/HitObjectManagerKeys.cs#L601-L622)在超过 127 后清掉漏头，164 用于早侧 Miss。[YOKKO](../../src/Core/Play/JudgementRules.cs) 把晚侧超时也延至 164。单颗 1000，1140 按下，此时还没结算，最后仍是 MISS。上一轮加入的最高档优先改变了 Quaver 队首顺序。若目标是原版兼容，需一起恢复队列顺序与截止时间。

### osu!mania stable、ScoreV2、lazer

- **stable** 的 [官方判定表](https://osu.ppy.sh/wiki/en/Gameplay/Judgement/osu%21mania#hold-notes)限制断条后最高为 MEH（50）。[StableHolds](../../src/Core/Play/StableHolds.cs) 将上限设为 200，补按会重记头偏差。实测 1020 松、1040 补、2000 松得 200，改为 1250 松、1800 补则得 50。前一种与官方文字有出入，需用 stable 原客户端复核，尤其是极早续按。
- **ScoreV2** 的 [MAX 公式、头尾分判和 1.5 倍尾窗](https://osu.ppy.sh/wiki/en/Gameplay/Judgement/osu%21mania#scorev2)、断条后尾判最高 50、[MAX 权重 305](https://osu.ppy.sh/wiki/en/Gameplay/Accuracy#osu%21mania) 与当前实现相符。stable 和 ScoreV2 新增的「断条过尾后可命中紧随的最高档音符」没有查到官方等价规则，暂列兼容性待验。
- **lazer** 的[窗口](https://github.com/ppy/osu/blob/69de74737e882551a822b7ee3f3115977b8cb65c/osu.Game.Rulesets.Mania/Scoring/ManiaHitWindows.cs#L150-L159)、[下一颗起点前仍优先旧音符](https://github.com/ppy/osu/blob/69de74737e882551a822b7ee3f3115977b8cb65c/osu.Game.Rulesets.Mania/UI/OrderedHitPolicy.cs#L28-L36)和[断条后尾判封顶](https://github.com/ppy/osu/blob/69de74737e882551a822b7ee3f3115977b8cb65c/osu.Game.Rulesets.Mania/Objects/Drawables/DrawableHoldNoteTail.cs#L57-L71)有直接依据。前次复算的 14 次同轨重叠都在下一颗起点之前，不能据此判为错误。
- **lazer NR** 有可复现差异。[原版 NR](https://github.com/ppy/osu/blob/69de74737e882551a822b7ee3f3115977b8cb65c/osu.Game.Rulesets.Mania/Mods/ManiaModNoRelease.cs#L60-L74) 在按到尾点时自动给封顶后的最高档，提前松开仍走常规尾窗。OD5 提前 100 松，按源码推算是 200，YOKKO 给 MAX。1200 断、1600 补并按过尾点，[原版测试](https://github.com/ppy/osu/blob/69de74737e882551a822b7ee3f3115977b8cb65c/osu.Game.Rulesets.Mania.Tests/Mods/TestSceneManiaModNoRelease.cs#L209-L223)期望 50，YOKKO 在 1200 已结算尾 MISS。NR 与 F6 关闭尾判要分开比较。
- **分数** 也有差异。[stable ScoreV1](https://osu.ppy.sh/wiki/en/Gameplay/Score/ScoreV1/osu%21mania)包含奖励分，[lazer](https://github.com/ppy/osu/blob/69de74737e882551a822b7ee3f3115977b8cb65c/osu.Game.Rulesets.Mania/Scoring/ManiaScoreProcessor.cs#L28-L47)结合连击与非线性准确率。YOKKO 的常规百万分以判定权重归一化，准确率一致时总分仍可能不同。

### Etterna

[J4–J9 系数](https://github.com/etternagame/etterna/blob/cba44efd2af89c0d44396fee0799be2d57f11091/src/Etterna/Singletons/GameState.h#L213-L214)、[最近音符及等距取后](https://github.com/etternagame/etterna/blob/cba44efd2af89c0d44396fee0799be2d57f11091/src/Etterna/Actor/Gameplay/Player.cpp#L1616-L1666)、[时间常量](https://github.com/etternagame/etterna/blob/cba44efd2af89c0d44396fee0799be2d57f11091/src/Etterna/Models/Misc/GameConstantsAndTypes.h#L30-L45)和 [Wife3](https://github.com/etternagame/etterna/blob/cba44efd2af89c0d44396fee0799be2d57f11091/src/RageUtil/Utils/RageUtil.h#L122-L155)与项目默认路径基本相符。Wife3 在 YOKKO 内按一半分值归一化。

- 原版[基础主题](https://github.com/etternagame/etterna/blob/cba44efd2af89c0d44396fee0799be2d57f11091/Themes/_fallback/metrics.ini#L701-L705)关闭了[掉条立即断连](https://github.com/etternagame/etterna/blob/cba44efd2af89c0d44396fee0799be2d57f11091/src/Etterna/Actor/Gameplay/Player.cpp#L1336-L1345)。YOKKO 在 DROP 时固定清连。实测 1200 松手且不补按，DROP 1、MISS 0、连击 0。具体客户端主题可覆盖该设置。
- [原版](https://github.com/etternagame/etterna/blob/cba44efd2af89c0d44396fee0799be2d57f11091/src/Etterna/Actor/Gameplay/Player.cpp#L1901-L1925)还有强制松手选项。YOKKO 普通条按 250 ms 宽限处理，没有这个分支。含叠键的整条轨道也不会进入 [EtternaLane](../../src/Core/Play/EtternaLane.cs) 的最近音符路径。

### BMS 5KEY / 7KEY

对照的是 beatoraja，BMS 格式本身没有唯一客户端判定。常规键盘的 [RANK 与早晚表](https://github.com/exch-bms2/beatoraja/blob/8223d81755b929438257edcc008d662747d85fbe/src/bms/player/beatoraja/play/JudgeProperty.java#L12-L35)和默认 [Combo 选音](https://github.com/exch-bms2/beatoraja/blob/8223d81755b929438257edcc008d662747d85fbe/src/bms/player/beatoraja/play/JudgeAlgorithm.java#L15-L33)基本相符。前一颗仍在 GOOD 窗时，即便后一颗更近也可能打到前一颗。

- 原版还可选 Duration、Lowest 等算法，YOKKO 固定 Combo。含叠键、滚条、抬键的轨道会退回共用选音。
- [原版长盘](https://github.com/exch-bms2/beatoraja/blob/8223d81755b929438257edcc008d662747d85fbe/src/bms/player/beatoraja/play/JudgeManager.java#L308-L327)可由反向输入收尾，YOKKO 用单轨松手。原版[逐条区分 LN、CN、HCN](https://github.com/exch-bms2/beatoraja/blob/8223d81755b929438257edcc008d662747d85fbe/src/bms/player/beatoraja/play/JudgeManager.java#L646-L670)，YOKKO 的 [PlayChart](../../src/Core/Play/PlayChart.cs) 按整谱设置模式，混合长条存在差异。另有微秒与整数毫秒目标的精度差。

## 原版证据有限的游戏

### O2Jam Easy / Normal / Hard

三档在 YOKKO 共用窗口，仅默认血量变化不同。实际存在两套时间基准。

- **OJN** 按[节拍格](../../src/Core/Play/O2JamGrid.cs)积分，头尾各自定位。与 [CXO2 的节拍参考](https://github.com/SirusDoma/CXO2/blob/74faa6664191f384c53b342ef0790524071a8f83/src/CXO2/Core/Judgements/RenderPositionJudgementStrategy.cpp)一样，COOL / GOOD / BAD 为 6 / 18 / 25 格，尾 BAD 为 24 格。
- **其他格式手选 O2** 走 [O2JamState](../../src/Core/Play/O2JamState.cs)，最低 BPM 75，松键沿用按下时的窗。与 [Ez2Lazer 的按下窗口](https://github.com/SK-la/Ez2Lazer/blob/5783f9ae32bcce2716e673238d6b94225d507fac/osu.Game.Rulesets.Mania/Objects/EzCurrentHitObject/O2HitModeExtension.cs#L18-L25)同源。120 BPM 时，OJN 尾 BAD 到 250，手选到 260.417。实测晚松 255，前者 MISS、后者 BAD。BPM 跨段变化时，即便同一根条头尾也可能差得更远。
- [CXO2](https://github.com/SirusDoma/CXO2/blob/74faa6664191f384c53b342ef0790524071a8f83/src/CXO2/Core/ChartRenderer.cpp#L307-L357)判每轨队首，无药丸的 BAD 长条头立即令尾部 MISS，漏头也[一次结算两次 MISS](https://github.com/SirusDoma/CXO2/blob/74faa6664191f384c53b342ef0790524071a8f83/src/CXO2/Core/ChartRenderer.cpp#L211-L221)。YOKKO 会优先后方 COOL，并允许 BAD 头继续持有。实测 120 BPM、1210 按、2000 松得 BAD + COOL。早断时 YOKKO 先清连，尾 MISS 可能延迟到之后才结算。
- [CXO2 计分](https://github.com/SirusDoma/CXO2/blob/74faa6664191f384c53b342ef0790524071a8f83/src/CXO2/Core/ScoreTracker.cpp#L134-L146)按累计 JAM 和总判定数重新计算。YOKKO 按每次结算前的当前 JAM 逐次累加。CXO2、Ez2Lazer 都是参考实现，以上不能直接认定为原版 PC 客户端行为。

### Malody 4 PC / V / V Pro

[社区整理的判定表](https://github.com/LeoBlackMT/osumania_map_analyser/blob/main/docs/features/malody-od.md)支持 C 档 PC / V Pro 的 36、76、110 和 V 的 45、85、130，自动 MISS 为 160 / 170 / 160。原版同轨优先级、提前松手及 V 的 Turbo 独立调速缺乏官方实测依据。

YOKKO 会跳过前面的迟按单点，优先后面的 BEST。普通长条推迟到尾部结算，1200 松手实测 MISS。[Ez2Lazer 参考](https://github.com/SK-la/Ez2Lazer/blob/5783f9ae32bcce2716e673238d6b94225d507fac/osu.Game.Rulesets.Mania/EzMania/ReplayJudge/Mappings/MalodyHitModeJudgement.cs#L55-L75)单独处理头判，尾部忽略，不将松手当作断条。两者不能视为同一套规则。

### EZ2AC FNEX

[Ez2Lazer 参考表](https://github.com/SK-la/Ez2Lazer/blob/5783f9ae32bcce2716e673238d6b94225d507fac/osu.Game.Rulesets.Mania/EzMania/Helper/HitModeHelper.cs#L147-L154)与 YOKKO 的 16.67 / 33.33 / 83.33 / 100、早 FAIL 到 116.67 一致。长条头 COOL 升 KOOL，条身加连，尾部不计分。尚无街机逐帧数据。

[默认按起点切换候选](https://github.com/SK-la/Ez2Lazer/blob/5783f9ae32bcce2716e673238d6b94225d507fac/osu.Game.Rulesets.Mania/EzMania/ReplayJudge/ManiaLanePressSelector.cs#L22-L40)与上一轮调整方向一致，但[参考实现允许仍在判定窗的旧头暂不强制漏判](https://github.com/SK-la/Ez2Lazer/blob/5783f9ae32bcce2716e673238d6b94225d507fac/osu.Game.Rulesets.Mania/EzMania/ReplayJudge/ManiaReplaySessionSimulator.cs#L568-L589)。YOKKO 在 1000、1080 两颗单点上只按 1080，会立即结算前一颗 FAIL 和后一颗 KOOL，1090 再按也不能补前一颗。

## 建议复核顺序

1. 优先处理 Quaver 的队列、晚侧截止、漏头双 MISS 和尾部 Good。这几项有公开源码和明确复现输入。
2. 对照 lazer NR 的早松与断条续按测试，再核查 Etterna 的断连配置和 stable 的 200 上限。
3. O2Jam 先分别验证 OJN 与手动切换路径，再决定是否统一。涉及旧回放的改动应继续按录制时的规则复算。
