# 判定规则与智能转换

[项目地图](../../MAP.md) · [选曲](song-select.md) · [游玩](play.md) · [Mod](mods.md) · [谱面导入](charts.md) · [回放](replays.md)

## 选曲与重置

选曲页按 **F6** 或点底栏的「判定规则」。应用后，底栏会显示所选预设和当前难度。也可从首页设置搜「判定」或「OD」，在[快捷键设置](ui.md#快捷键)中改绑。首页没有选定的谱面，自动模式先显示默认档，进入选曲后按当前难度更新。

- 首次启动使用 Neko。Neko、BMS、osu!mania、Malody、Etterna 和 Quaver 的所有版本默认开启智能转换，选曲时立即生效，无需打开 F6。升级时，沿用旧默认值的 Neko 自动开启转换，已手动固定的档位和自定义窗口保留。
- 点选曲底栏倍速，拖动或输入「判定 OD」即可固定当前版本，范围 0–10，每格 0.1。osu!mania 直接设为对应 OD，其他规则按该 OD 匹配最接近的原生档位，F6 用 **≈** 标出结果。相邻 OD 可能对应同一档。手选的原生档位没有对应 OD 时显示短横线。点 OD 数值旁的回转箭头恢复跟谱，恢复后箭头收起。
- 所有可玩的 谱面都能切换判定规则。BMS 5KEY、7KEY 指判定表，切换时保留谱面键数。
- 手动选档、输入时间或调节松键宽容度会锁定当前版本。其他版本独立记忆。重新开启智能转换会暂时使用原生预设，关掉可取回手动设置。首次关闭时固定当前匹配结果。
- **重置本档** 清掉当前版本当前难度的自定义时间和松键调整。**全部重置** 清空各版本的修改，切回 Neko，为所有规则开启智能转换并立即匹配当前谱面。两者均须点「应用」才保存。Esc、关闭和取消均放弃这次编辑。
- 早、晚两列填写正的毫秒距离，允许 4 位小数，从最严到最宽严格递增，最大 500 ms。联动只同步本次修改的那一档。灰色横线表示该侧不存在。长条松键宽容度可调 50%–200%。
- 时间尺和「实际生效」显示应用 Mod 后的谱面毫秒。滑动、点按或按左右键试判，Shift 微调 0.1 ms，Home 回到零点。PgUp / PgDn 切换规则。试判不生成真实输入或成绩。

## 转换依据

[JudgementConversion](../../src/Core/Play/JudgementConversion.cs) 只使用谱面判定信息。每次从原始难度计算，连续换档不会累积舍入误差。优先使用 DA 明确指定的 OD，其次为 osu!mania 的 OverallDifficulty 或 [BMS](../../src/Import/BmsReader.cs) 有效的 `#RANK` 0–4。星数、PLAYLEVEL 和谱面密度不参与转换。没有可用依据时使用目标版本的标准档。

以 osu!mania 的 300 / 200 或 BMS 的 GREAT / GOOD 为两个参考窗。对每个候选的两档窗口，分别计算与参考窗的相对差，将两项平方后相加并取最小值。比较的是未叠加速度、EZ 和 HR 的时间。osu!mania 读取原始 OD 时直接跟随，BMS 读取同一键型原生 RANK 时直接采用。其余跨规则结果用 **≈** 标示，表示时间接近。不同规则的连击、长条和准确率不能等价换算。

| 目标规则 | 比较窗口 | OD9 的匹配结果 |
| --- | --- | --- |
| osu!mania stable / lazer | 300 / 200 | OD9，37.5 / 70.5 ms |
| BMS 7KEY / 5KEY | GREAT / GOOD | R1 / R2 |
| Malody 4 PC / V / V Pro | BEST / COOL | C / D / C |
| Etterna | PERFECT / GREAT | J5，37.8 / 75.6 ms |
| Neko / Quaver | PERFECT / GREAT | 均为 90% |

## 判定与计分

[JudgementProfile](../../src/Core/Play/JudgementProfile.cs) 表示单局配置。[JudgementRules](../../src/Core/Play/JudgementRules.cs) 编译早晚窗口、超时点和长条规则。[Judgement](../../src/Core/Play/Judgement.cs) 按有序输入与跨轨截止时间推进，边界本身算命中。[Result](../../src/Core/Play/Result.cs) 计算各档数量、连击与准确率。基础满分仍为 1,000,000，按项目的 Mod 倍率结算。

| 规则 | 预设与权重 | 长条和特殊判定 |
| --- | --- | --- |
| Neko | 100% 档为 40 / 85 / 135 ms，权重为 100% / 70% / 30% | 每条计一次，按至尾部保留头判，提前松开取较低档 |
| [BMS](https://github.com/exch-bms2/beatoraja/blob/master/src/bms/player/beatoraja/play/JudgeProperty.java) | R0–R4。PGREAT / GREAT 给 2 / 1 EX，其余零分。7KEY 的 BAD 早晚宽度不同。盘轨预设在 RANK 缩放前两侧各放宽 10 毫秒 | 独立尾窗。LNMODE 2 / 3 头尾分别计分，HCN 持续影响血量。BAD 与 POOR 断连，空按 MISS 不消耗下一颗音符，5KEY 空按断连 |
| [osu!mania stable](https://osu.ppy.sh/wiki/en/Gameplay/Judgement/osu%21mania) | OD 0–10，步长 0.1。MAX 和 300 同为 300，其余为 200 / 100 / 50 / 0。50 仅在早侧出现 | 头尾偏差组合成一次判定。超出规定尾窗会漏判 |
| [osu!mania lazer](https://github.com/ppy/osu/blob/master/osu.Game.Rulesets.Mania/Scoring/ManiaHitWindows.cs) | MAX 按 305 计算。两侧均可得 50 | 长条头尾各计一次，默认尾窗为头窗的 1.5 倍。早断后续按会限制尾判 |
| Malody Key | A–E。BEST / COOL / GOOD / MISS 给 100% / 75% / 25% / 0%。C 档下 4 PC 和 V Pro 为 36 / 76 / 110 ms，V 为 45 / 85 / 130 ms | 尾窗内松开保留头判。采用[社区整理的判定数据](https://github.com/LeoBlackMT/osumania_map_analyser/blob/main/docs/features/malody-od.md)和 [V 版参考表](https://github.com/LeoBlackMT/osumania_map_analyser/blob/main/tools/malody-v-od-check/verify.py)，未获官方客户端逐项验证 |
| [Etterna](https://github.com/etternagame/etterna/blob/master/src/Etterna/Singletons/GameState.h) | J4–J9（Justice），前四窗按等级缩放，默认第五窗 180 ms。[Wife3](https://github.com/etternagame/etterna/blob/master/src/RageUtil/Utils/RageUtil.h) 按偏差连续计分。手动改分档保留所选等级的曲线 | [非叠键轨道](../../src/Core/Play/EtternaLane.cs)优先命中最近的未判音符，等距取较晚者。默认松键后 250 ms 可续按，滚条 500 ms，地雷 75 ms。DROP 和 MINE 单列扣分，不增加准确率分母 |
| Quaver | Standard 预设，五档命中与 MISS | 长条分头尾，默认尾窗为头窗的 1.5 倍 |

- 固定倍速下，stable 和 Malody 4 PC 保留谱面毫秒，其余预设按倍速缩放谱面窗口。动态变速保持谱面窗。EZ / HR 放宽或收紧有效窗口。CL 作用于 Neko 和 osu!mania 的原生窗口。自定义毫秒数优先于预设，仍受速度、EZ 和 HR 影响。NR 在允许的尾窗内免除松键降档。
- [BMS HCN 血量](../../src/Core/Play/BmsChargeGauge.cs)参照 [beatoraja 的 JudgeManager](https://github.com/exch-bms2/beatoraja/blob/master/src/bms/player/beatoraja/play/JudgeManager.java)。按住和松开的谱面时间相互抵消，每积累 200 毫秒按本局血条 GREAT 回血量或 Miss 扣血量的一半结算，不额外增加 EX 或连击。短测见 [BmsChecks](../../tests/Play/BmsChecks.cs)。
- 同轨叠键按[项目的共按规则](play.md#osumania-变速与叠键)处理。多个重叠尾点只要求最后一次物理松键。保留项目自己的血条和失败挑战，未逐帧复现各客户端全部计分、回放及转盘行为。

## 数据流与短测

1. [选曲条目](../../game/bridge/SongCatalog.cs)传递所选难度的 OD、BMS RANK 和来源键数。[面板](../../game/pages/play/judgement/judgement.tscn)通过 [JudgementBridge](../../game/bridge/JudgementBridge.cs) 调用 [JudgementSelection](../../src/Runtime/Play/JudgementSelection.cs)。偏好写入 `user://judgement.cfg`，版本化配置整体校验后才替换，独立预览不写入。
2. [PlayBridge](../../game/bridge/PlayBridge.cs) 在开局前捕获选择，读谱后以实际 OD 解析为本局配置。[PlaySession](../../src/Runtime/Play/PlaySession.cs) 的重试、自动输入和判定使用同一份配置。[回放](replays.md)优先采用已记录的规则，保留个人偏好。[本地成绩](../../src/Library/Selection/SongHistory.cs)附带配置、显示名和生效窗口指纹。
3. 增量构建后运行 `dotnet run --project tests/Play --no-restore -- --judgement` 检查[边界、转换与短回放](../../tests/Play/JudgementChecks.cs)。用 Godot 4.6.3 .NET 执行 `--headless --path game --audio-driver Dummy --script ../tests/SongSelect/judgement.gd` 检查[鼠标、快捷键、取消、重置与配置恢复](../../tests/SongSelect/judgement.gd)。

Windows Debug 已检查 2560×1440 中文和 1280×720 英文界面，另用一张无声 4K OD9 短谱核对自动转换、局内显示和结算。移动端导出、真机触控和硬件端到端延迟待验证。
