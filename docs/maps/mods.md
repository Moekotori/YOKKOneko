# 4K / 7K Mania Mods

[返回项目地图](../../MAP.md) · [游玩](play.md) · [音频](audio.md)

## 使用

Windows 双击[预览 MODS](../../预览MODS.bat) 或运行 `./scripts/preview.ps1 -Mods` 打开[独立预览](../../game/dev/mods_preview.tscn)。使用[选曲预览](../../game/dev/song_select_preview.tscn)的样例曲库和静音驱动，不扫描曲库，不读写正式 Mod 配置。首次缺少 Godot 托管程序集时会构建 Debug。**F11** 切换全屏，关闭弹窗即退出预览。

选曲页按 **F1**（默认）或点击底栏的调节图标打开 [Mod 弹窗](../../game/pages/play/mods/mods.tscn)。选曲保持可见，暂停接收输入。四组 32 项同时显示，点整行开关 Mod，冲突项会自动替换。方向键移动焦点，**Page Up / Page Down** 可跨列。顶栏显示当前曲绘、曲名、初始速度与分数倍率。启用后下方展开说明和可用参数，点击底部已启用的缩写可切换编辑项。

「清空」取消当前组合，保留各项参数记忆。点击「完成」、关闭图标、弹窗外侧或按 **Esc / F1** 都会保存当前配置并返回原曲目，选曲页 BPM 按初始速度显示。

| 分组 | 可用项 | 行为 |
| --- | --- | --- |
| 速度与声音 | HT、DC、DT、NC、WU、WD、AS、MU | HT / DT 可选跟随变调，DC / NC 固定音高比例。渐变速度在谱面 75% 处达到终值。AS 根据最近八次判定调速。MU 根据连击淡化音乐，可选反向、按键音和节拍器。 |
| 判定与血条 | EZ、HR、DA、CL、NF、IG、LG、BG | EZ 额外两条命。DA 可单独覆盖 HP 和 OD。CL 使用经典窗口。三种 Hard 血条互斥，NF 允许零血继续。 |
| 谱面与演奏 | RD、MR、HO、IN、NR、CS、AD、CN | 随机换轨后镜像。HO 去长条，IN 按同轨相邻起点与节拍生成长条，NR 在尾窗内松键不降档。CS 忽略 BPM 和 SV 的显示变化。AD 自动演奏，CN 额外隐藏舞台与 HUD。 |
| 视野与挑战 | FI、HD、CO、FL、SD、PF、AC、NP | 视野遮罩互斥。SD 漏击失败，PF 默认接受 Great 及以上，可只接受 Perfect。AC 比较当前或最高可达准确率。NP 用尽手动暂停次数后仍可退出，失焦保护不消耗次数。 |

## 状态和调用

- [面板](../../game/pages/play/mods/mods.gd)复用[选曲主题](../../game/pages/song_select/theme.tres)、[选曲按钮](../../game/pages/song_select/action.gd)和设置滑条，[选项行](../../game/pages/play/mods/tile.tscn)和[参数控件](../../game/pages/play/mods/options.gd)保留在本模块，通过 [ModBridge](../../game/bridge/ModBridge.cs) 调用 [ModSelection](../../src/Runtime/Play/ModSelection.cs)。关闭面板时将 [版本化配置](../../src/Core/Mods/ManiaModConfigurationEnvelope.cs) 保存到 `user://mania-mods.cfg`。沿用旧版活动项记忆范围，AD、CN、SD、PF、AC 仅在本次选曲会话有效。关闭再开启固定变速会回到该项默认值，RD 可指定有符号 32 位种子或重新随机。
- [PlayBridge](../../game/bridge/PlayBridge.cs) 提交后台开局前固定 [ManiaModSet](../../src/Core/Mods/ManiaModSet.cs)。[PlaySession](../../src/Runtime/Play/PlaySession.cs) 只在准备时执行[转谱和自动输入生成](../../src/Core/Mods/ManiaBeatmapModTransformer.cs)，重试保留谱面、种子和参数，重置判定、速度和暂停次数。自动输入与手动输入共用 [Judgement](../../src/Core/Play/Judgement.cs)。
- 设备时钟统一返回谱面毫秒。固定速度等比缩放谱面判定窗，渐变及自适应速度保持谱面窗。[MutedTrack](../../src/Runtime/Play/MutedTrack.cs) 相对用户音量混音，停流后恢复。[ChartTiming](../../src/Core/Play/ChartTiming.cs) 提供各组滚动位置和缩放，CS 在 [ScrollView](../../src/Core/Play/ScrollView.cs) 中跳过谱面变速，包括 [Quaver 的 SV 和 SSF](play.md#quaver-变速)。[PlayField](../../game/gameplay/PlayField.cs) 负责绘制、[遮罩](../../src/Core/Mods/ManiaVisibilityPolicy.cs) 和 HUD。
- 保留 Neko 的四档判定和每条长条一次计分。DA 自定义 OD 以 5 为基准，每级调整 3 ms。CL 将经典前三档映射到 Perfect、Great、Good。仅在启用难度或血条规则时检查[血量失败](../../src/Core/Mods/ManiaHealthState.cs)，无 Mod 可打完整首。回复按单音符计算，未做旧版逐谱回复系数拟合。先取整基础分再应用倍率，结算保留本局配置指纹。

## 验证和范围

运行 `dotnet run --project tests/Play`，见 [Mod 短测](../../tests/Play/ModChecks.cs)。覆盖 32 项配置往返、两两切换、随机种子、时间点、判定与失败、自动输入、暂停恢复、重试、混音和变速。Windows Debug 已检查独立预览最大化和 3840×2160 全屏、1280×720 及 1920×1080 中英文弹窗、跨组编辑、数值提交、输入隔离和返回选曲。静音短局验证 HT + CO + MR + AD 满判倍率及 SD + FL + WU + MU + NP 首次漏击结算。

只开放原生 4K / 7K Mania。依赖 standard 转谱的 DS 和 1K–10K 以及导入标记 SV2 不在选择器中。未接入旧版回放文件、成绩存档或难度重算。未验证所有组合、实际变速听感、移动端或导出包。
