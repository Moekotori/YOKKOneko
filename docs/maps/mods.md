# 4K / 7K Mania Mods

[返回项目地图](../../MAP.md) · [游玩](play.md) · [音频](audio.md)

## 使用

Windows 双击[预览 MODS](../../预览MODS.bat) 或运行 `./scripts/preview.ps1 -Mods` 打开[独立预览](../../game/dev/mods_preview.tscn)。使用[选曲预览](../../game/dev/song_select_preview.tscn)的样例曲库和静音驱动，不扫描曲库，不读写正式 Mod 配置。首次缺少 Godot 托管程序集时会构建 Debug。**F11** 切换全屏，关闭面板即退出预览。

正式选曲和[预览选曲](../../预览选曲.bat)中，按 **F1**（默认）或点底栏的「模组」打开 [MODS 面板](../../game/pages/play/mods/mods.tscn)。面板覆盖选曲页，背景虚化，选曲暂停接收输入。[面板](../../game/pages/play/mods/mods.gd)只对 32 个 Mod 的名称使用[英文词条](../../game/i18n/en.po)，包括[各列](../../game/pages/play/mods/group.tscn)中图标旁的名称、参数区标题和底栏悬停提示。分组、练习菜单、说明、参数和按钮均跟随游戏语言，曲名保留原文。选曲预览只记住本次窗口内的组合。

- [四列列表](../../game/pages/play/mods/board.gd)每次打开都显示全部 32 个 Mod。速度与声音、判定与血条、谱面与演奏、视野与挑战各八项，同屏可选。
- [每一行](../../game/pages/play/mods/tile.tscn)常显[图标和缩写](../art/song-select.md)、英文名和简短效果。悬停或键盘聚焦时顶部显示完整说明。与当前组合[互斥](../../src/Core/Mods/ManiaModCompatibility.cs)的行变暗，聚焦时会列出将被替换的缩写。点击整行切换，启用时键帽滑动，整行按分组着色并显示勾号。左右方向键或 **Page Up / Page Down** 在各列相同的可见行之间循环。
- 在顶部[搜索框](../../game/pages/play/mods/mod_search.gd)输入缩写、英文名或当前游戏语言的名称，例如中文环境下的 `DT`、`Double Time` 和「倍速」均可搜到 Double Time。搜索只保留匹配行及其所在的列，清空搜索恢复全部 32 项并保留组合。Enter 切换描边标出的匹配项并选中搜索文字，空查询时 Enter 关闭。Tab 切换搜索焦点，离开输入框后 Backspace 清空 Mod。Ctrl+↑ / ↓ 每次调速 0.05×。
- 底栏显示已启用项、分数倍率、播放速度和当前 BPM。点击右上角「自定义」或底栏速度展开[参数区](../../game/pages/play/mods/editor.tscn)，可滚动调整多个已启用项。选中 DA 时自动展开。**Tab** 进入参数控件，手输数值会对齐滑杆刻度。
- 点击[已启用栏](../../game/pages/play/mods/active_strip.gd)中的图标可以退出筛选并回到对应参数。顶部的[键型练习](../../game/pages/play/mods/drills.gd)可用 Shift+Tab 聚焦，启用后点底栏的键盘图标可重新展开练习选项。
- [固定速度](../../src/Runtime/Play/ModSelection.cs)与选曲底栏共用 0.1×–3.0×、每格 0.05× 的滑杆，回到 1.0× 取消固定变速。保留 HT / DC 的默认 0.75× 和旧配置、回放里的两位小数。低于 0.5× 时，减速这一项的分数倍率最低为 0.1。选择没有参数的 Mod 后仍可从底栏调速。[调速区](../../game/pages/play/mods/rate.gd)显示当前谱面的原始 BPM 与变速后的 BPM，原速只显示一个数值，缺少 BPM 时隐藏该行。
- 选曲底栏可[直接填写目标 BPM](training.md#选曲与长条)。使用精确比值，允许距 1× 不足 0.01 的变速。拖动滑杆仍按原步长吸附。
- 渐快、渐慢和自适应速度仍用 0.50×–2.00×、每格 0.01×。启用这些 Mod 时，底栏倍速只读，流速和 OD 仍可调节。

「清空」取消当前组合，保留各项参数记忆。展开参数区时，点击列表遮罩或按 **Esc** 先收起参数区，键盘焦点回到当前行。点击「完成」、关闭图标、面板空白处或按 **Esc** 返回原曲目。**F1** 可直接提交输入并关闭整个面板。退出时保存当前配置，选曲页 BPM 按初始速度显示。

| 分组 | 可用项 | 行为 |
| --- | --- | --- |
| 速度与声音 | HT、DC、DT、NC、WU、WD、AS、MU | HT / DT 可选跟随变调，DC / NC 固定音高比例。渐变速度在谱面 75% 处达到终值。AS 根据最近八次判定调速。MU 根据连击淡化音乐，可选反向、按键音和节拍器。 |
| 判定与血条 | EZ、HR、DA、CL、NF、IG、LG、BG | EZ 额外两条命。DA 可单独覆盖 HP 和 OD。CL 使用经典窗口。三种 Hard 血条互斥，NF 允许零血继续。 |
| 谱面与演奏 | RD、MR、HO、IN、NR、CS、AD、CN | 随机换轨后镜像。HO 去长条。IN 按同轨相邻起点与节拍生成长条，整张谱都没有可用间隔时保留原音符。NR 在尾窗内松键不降档。CS 忽略 BPM 和 SV 的显示变化，普通游玩中屏蔽变速按 [NSV 练习](song-select.md#sv-标记)处理。[AD 自动演奏与 CN 影院](replays.md#回放操作)均可暂停、跳转和调速。CN 额外隐藏舞台与 HUD。 |
| 视野与挑战 | FI、HD、CO、FL、SD、PF、AC、NP | 视野遮罩互斥。SD 漏击失败，PF 默认接受 Great 及以上，可只接受 Perfect。AC 比较当前或最高可达准确率，达到门槛即通过该次检查。预估最高准确率时先剔除全部地雷。避雷不增加可得分数，触雷按所选规则扣分。NP 只限制手动游玩，次数用尽后仍可退出，[失焦时自动暂停](play.md#失焦与后台运行)不消耗次数。 |

## 模组预设

按 **F1 → 模组预设**，输入名称保存当前组合。点击名称切换，重复名称覆盖和删除都需确认。允许保存无模组组合。[面板](../../game/pages/play/mods/presets.gd)使用独立的 `user://mania-presets.cfg`，预览只在内存中保存。

[显式快照](../../src/Runtime/Play/ModSelection.cs)包含当前生效的模组参数、精确倍率、RD 种子、键型练习和挑战。临时 NSV 在快照里按 CS 保存。应用时先完整校验，再替换组合。判定预设、流速和皮肤不随之切换。重启自动恢复仍使用原有的普通偏好，挑战和练习需要手动选取。

## 键型练习

F1 顶部的[键型练习](../../game/pages/play/mods/drills.gd)一次选一种，可随时切回关闭。仅在本次选曲会话生效。与去长条 HO、反转 IN 互斥，能叠加镜像或随机。

- [转换器](../../src/Core/Mods/PracticePatterns.cs)以同刻为一组，保留原有起拍、时间轴与采样触发。JK 纵连每六组或遇长间隔换列。CH 和弦将单点补为双押，新增音符静音。SW 切换左右手交替起拍，每四组换主指。LN 长条按拍长和下个同键起点限制尾部，留出松键间隔。
- 仅转换普通 4K / 7K 音符。BMS 特殊布局、地雷、抬键音符、滚条等不适用。转换后超过 25 万物件、同刻音符多于列数，或 LN 无法生成任何可按长条时会提示换谱。
- [谱面准备](../../src/Core/Mods/ManiaBeatmapModTransformer.cs)先转换，再排列列位。原谱和已有成绩不变。整谱手打练习保留本局输入供[结算复盘](studio.md#详细面板)，不存正式成绩、回放或参与排名。短测见 [PracticePatternChecks](../../tests/Play/PracticePatternChecks.cs) 与[跨页面短局](../../tests/SongSelect/advanced_play.gd)。

## 状态和调用

- [面板](../../game/pages/play/mods/mods.gd)复用[选曲主题](../../game/pages/song_select/theme.tres)、[选曲按钮](../../game/pages/song_select/action.gd)和设置滑条，[图标按钮](../../game/pages/play/mods/tile.tscn)和[已选入口](../../game/pages/play/mods/active_tag.gd)共享[四张图集](../../game/pages/play/mods/art/)。[固定速度](../../game/pages/play/mods/rate.tscn)与[其他参数](../../game/pages/play/mods/options.gd)通过 [ModBridge](../../game/bridge/ModBridge.cs) 调用 [ModSelection](../../src/Runtime/Play/ModSelection.cs)。关闭面板时将 [版本化配置](../../src/Core/Mods/ManiaModConfigurationEnvelope.cs) 保存到 `user://mania-mods.cfg`。沿用旧版活动项记忆范围，AD、CN、SD、PF、AC 仅在本次选曲会话有效。关闭再开启固定变速会回到该项默认值，RD 可指定有符号 32 位种子或重新随机。
- [互斥规则](../../src/Core/Mods/ManiaModCompatibility.cs)同时用于配置校验和切换。载入冲突配置时拒绝组合，主动开启新项时移除冲突旧项。[文本格式](../../src/Core/Mods/ManiaModText.cs)生成配置指纹和显示标签。
- [PlayBridge](../../game/bridge/PlayBridge.cs) 提交后台开局前固定 [ManiaModSet](../../src/Core/Mods/ManiaModSet.cs)。[PlaySession](../../src/Runtime/Play/PlaySession.cs) 只在准备时执行[转谱和自动输入生成](../../src/Core/Mods/ManiaBeatmapModTransformer.cs)，重试保留谱面、种子和参数，重置判定、速度和暂停次数。自动输入与手动输入共用 [Judgement](../../src/Core/Play/Judgement.cs)。正式手打通过后在成绩和本地回放中保存完整配置，历史最佳按配置与判定指纹分组。
- 设备时钟统一返回谱面毫秒。不同预设对固定变速、动态变速和难度调整的处理见[判定规则](judgement.md#判定与计分)。[MutedTrack](../../src/Runtime/Play/MutedTrack.cs) 相对用户音量混音，停流后恢复。[ChartTiming](../../src/Core/Play/ChartTiming.cs) 提供各组滚动位置和缩放，CS 在 [ScrollView](../../src/Core/Play/ScrollView.cs) 中跳过谱面变速，包括 [Quaver 的 SV 和 SSF](play.md#quaver-变速)。[PlayField](../../game/gameplay/PlayField.cs) 负责绘制、[遮罩](../../src/Core/Mods/ManiaVisibilityPolicy.cs) 和 HUD。
- 默认 osu!mania lazer，长条头尾分开计分。可选的 YOKKO 判定为四档，每条长条一次计分。DA 自定义 OD 以 5 为基准，每级调整 3 ms。CL 将经典前三档映射到 Perfect、Great、Good。F6 可切换其他[判定预设](judgement.md)，重试保留已解析的规则。osu!mania、EZ2AC 和 O2Jam 默认检查[血量失败](../../src/Core/Mods/ManiaHealthState.cs)，其他判定沿用难度或血条 Mod 的开关。回复按单音符计算，未做旧版逐谱回复系数拟合。先取整基础分再应用倍率，结算保留本局配置指纹。

## 验证和范围

- `dotnet run --project tests/Play -- --mods` 单独运行 [Mod 短测](../../tests/Play/ModChecks.cs)。两种键数的特殊音符短谱分别覆盖 32 个 Mod 与 各套判定预设的交叉组合，以及默认判定下 443 对可共存的 Mod。另测互斥、混音、变速、血条、遮罩、暂停、IN 稀疏谱、AC 临界值及 AD / CN 处理相邻抬键和连续地雷。运行 `dotnet run --project tests/Play` 还会对 4K、7K 各两张内置谱逐项开局、结算和重试，共 128 局。
- `godot --headless --path game --script ../tests/SongSelect/modes.gd` 运行[键数与 Mod 交互短测](../../tests/SongSelect/modes.gd)。在 2560×1440 下分别选择 4K 和 7K，打开后逐项点击 32 个 Mod，覆盖图标和缩写、选中着色、清空搜索恢复完整列表、底栏找回已选项、过滤空列、跨列循环、互斥提示与替换、参数区焦点、变速预设、BPM 更新、应用、清空、参数提交及开局谱面。换用 [page.gd](../../tests/SongSelect/page.gd) 可测快捷键、已选项返回、HP 覆盖和变速边界。
- Windows 已检查 2560×1440 和 1280×720 面板，以及无曲绘、长曲名和练习入口。[语言短测](../../tests/I18n/mods.gd)覆盖中、英、日、韩四种游戏语言下的英文 Mod 名称、本地化控件、搜索和选中状态。规则另有 4K、7K 组合静音短局验证，覆盖结算倍率、CN 隐藏和[本机成绩](song-select.md)记录。

只开放原生 4K / 7K Mania。依赖 standard 转谱的 DS 和 1K–10K 以及导入标记 SV2 不在选择器中。未验证所有组合、实际变速听感、移动端或导出包。
