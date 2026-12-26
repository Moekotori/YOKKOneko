# 4K / 7K Mania Mods

[返回项目地图](../../MAP.md) · [游玩](play.md) · [音频](audio.md)

## 使用

Windows 双击[预览 MODS](../../预览MODS.bat) 或运行 `./scripts/preview.ps1 -Mods` 打开[独立预览](../../game/dev/mods_preview.tscn)。使用[选曲预览](../../game/dev/song_select_preview.tscn)的样例曲库和静音驱动，不扫描曲库，不读写正式 Mod 配置。首次缺少 Godot 托管程序集时会构建 Debug。**F11** 切换全屏，关闭弹窗即退出预览。

正式选曲和[预览选曲](../../预览选曲.bat)中，按 **F1**（默认）或点底栏的调节图标打开 [Mod 弹窗](../../game/pages/play/mods/mods.tscn)。选曲保持可见，暂停接收输入。选曲预览只记住本次窗口内的组合。

- 顶部四组各有两行、每行四个图标。点击图标开关 Mod，互斥项自动替换。方向键移动焦点，**Page Up / Page Down** 切组，焦点保留在同一个位置。
- 左下显示当前图标说明。右侧曲绘下方显示分数倍率和可调参数，手输数值会对齐滑杆刻度，在输入框内按 **F1** 也会先提交再关闭。底栏的已选图标可以跳回对应分组和参数。
- [固定速度](../../src/Runtime/Play/ModSelection.cs)与选曲底栏共用 0.1×–3.0×、每格 0.1× 的滑杆，回到 1.0× 取消固定变速。保留 HT / DC 的默认 0.75× 和旧配置、回放里的两位小数。低于 0.5× 时，减速这一项的分数倍率最低为 0.1。选择没有参数的 Mod 时，右侧仍可调当前速度。
- 渐快、渐慢和自适应速度仍用 0.50×–2.00×、每格 0.01×。启用这些 Mod 时，底栏倍速只读，流速和 OD 仍可调节。

「清空」取消当前组合，保留各项参数记忆。点击「完成」、关闭图标、弹窗外侧或按 **Esc / F1** 都会保存当前配置并返回原曲目，选曲页 BPM 按初始速度显示。

| 分组 | 可用项 | 行为 |
| --- | --- | --- |
| 速度与声音 | HT、DC、DT、NC、WU、WD、AS、MU | HT / DT 可选跟随变调，DC / NC 固定音高比例。渐变速度在谱面 75% 处达到终值。AS 根据最近八次判定调速。MU 根据连击淡化音乐，可选反向、按键音和节拍器。 |
| 判定与血条 | EZ、HR、DA、CL、NF、IG、LG、BG | EZ 额外两条命。DA 可单独覆盖 HP 和 OD。CL 使用经典窗口。三种 Hard 血条互斥，NF 允许零血继续。 |
| 谱面与演奏 | RD、MR、HO、IN、NR、CS、AD、CN | 随机换轨后镜像。HO 去长条。IN 按同轨相邻起点与节拍生成长条，整张谱都没有可用间隔时保留原音符。NR 在尾窗内松键不降档。CS 忽略 BPM 和 SV 的显示变化。AD 自动演奏，CN 额外隐藏舞台与 HUD。 |
| 视野与挑战 | FI、HD、CO、FL、SD、PF、AC、NP | 视野遮罩互斥。SD 漏击失败，PF 默认接受 Great 及以上，可只接受 Perfect。AC 比较当前或最高可达准确率，达到门槛即通过该次检查。预估最高准确率时先剔除全部地雷。避雷不增加可得分数，触雷按所选规则扣分。NP 用尽手动暂停次数后仍可退出，失焦保护不消耗次数。 |

## 状态和调用

- [面板](../../game/pages/play/mods/mods.gd)复用[选曲主题](../../game/pages/song_select/theme.tres)、[选曲按钮](../../game/pages/song_select/action.gd)和设置滑条，[图标按钮](../../game/pages/play/mods/tile.tscn)和[已选入口](../../game/pages/play/mods/active_tag.gd)共享[四张图集](../../game/pages/play/mods/art/)。[固定速度](../../game/pages/play/mods/rate.tscn)与[其他参数](../../game/pages/play/mods/options.gd)通过 [ModBridge](../../game/bridge/ModBridge.cs) 调用 [ModSelection](../../src/Runtime/Play/ModSelection.cs)。关闭面板时将 [版本化配置](../../src/Core/Mods/ManiaModConfigurationEnvelope.cs) 保存到 `user://mania-mods.cfg`。沿用旧版活动项记忆范围，AD、CN、SD、PF、AC 仅在本次选曲会话有效。关闭再开启固定变速会回到该项默认值，RD 可指定有符号 32 位种子或重新随机。
- [互斥规则](../../src/Core/Mods/ManiaModCompatibility.cs)同时用于配置校验和切换。载入冲突配置时拒绝组合，主动开启新项时移除冲突旧项。[文本格式](../../src/Core/Mods/ManiaModText.cs)生成配置指纹和显示标签。
- [PlayBridge](../../game/bridge/PlayBridge.cs) 提交后台开局前固定 [ManiaModSet](../../src/Core/Mods/ManiaModSet.cs)。[PlaySession](../../src/Runtime/Play/PlaySession.cs) 只在准备时执行[转谱和自动输入生成](../../src/Core/Mods/ManiaBeatmapModTransformer.cs)，重试保留谱面、种子和参数，重置判定、速度和暂停次数。自动输入与手动输入共用 [Judgement](../../src/Core/Play/Judgement.cs)。 通过后在成绩和本地回放中保存完整配置，历史最佳按配置与判定指纹分组。
- 设备时钟统一返回谱面毫秒。不同预设对固定变速、动态变速和难度调整的处理见[判定规则](judgement.md#判定与计分)。[MutedTrack](../../src/Runtime/Play/MutedTrack.cs) 相对用户音量混音，停流后恢复。[ChartTiming](../../src/Core/Play/ChartTiming.cs) 提供各组滚动位置和缩放，CS 在 [ScrollView](../../src/Core/Play/ScrollView.cs) 中跳过谱面变速，包括 [Quaver 的 SV 和 SSF](play.md#quaver-变速)。[PlayField](../../game/gameplay/PlayField.cs) 负责绘制、[遮罩](../../src/Core/Mods/ManiaVisibilityPolicy.cs) 和 HUD。
- 默认 Neko 判定为四档，每条长条一次计分。DA 自定义 OD 以 5 为基准，每级调整 3 ms。CL 将经典前三档映射到 Perfect、Great、Good。F6 可切换其他[判定预设](judgement.md)，重试保留已解析的规则。仅在启用难度或血条规则时检查[血量失败](../../src/Core/Mods/ManiaHealthState.cs)，无 Mod 可打完整首。回复按单音符计算，未做旧版逐谱回复系数拟合。先取整基础分再应用倍率，结算保留本局配置指纹。

## 验证和范围

- `dotnet run --project tests/Play -- --mods` 单独运行 [Mod 短测](../../tests/Play/ModChecks.cs)。两种键数的特殊音符短谱分别覆盖 32 个 Mod 与 10 套判定预设的交叉组合，以及默认判定下 443 对可共存的 Mod。另测互斥、混音、变速、血条、遮罩、暂停、IN 稀疏谱、AC 临界值及 AD / CN 处理相邻抬键和连续地雷。运行 `dotnet run --project tests/Play` 还会对 4K、7K 各两张内置谱逐项开局、结算和重试，共 128 局。
- `godot --headless --path game --script ../tests/SongSelect/modes.gd` 运行[键数与 Mod 交互短测](../../tests/SongSelect/modes.gd)。在 2560×1440 下分别选择 4K 和 7K，逐项点击全部图标，检查应用、清空、参数提交及开局谱面。换用 [page.gd](../../tests/SongSelect/page.gd) 可测快捷键、跨组返回、HP 覆盖和变速边界。
- Windows Debug 已检查中英文弹窗和组合静音短局。4K、7K 分别以模拟按键和自动演奏各跑一局，核对结算倍率、CN 隐藏和[本机成绩](song-select.md)只记录手动通过的两局。

只开放原生 4K / 7K Mania。依赖 standard 转谱的 DS 和 1K–10K 以及导入标记 SV2 不在选择器中。未验证所有组合、实际变速听感、移动端或导出包。
