# 4K / 7K 谱面游玩

[返回项目地图](../../MAP.md) · [Windows 音频](audio.md) · [曲库](library.md) · [轨道皮肤与投皮](skins.md) · [UI 预览](ui.md)

## Windows 开局

双击 [启动游戏.bat](../../启动游戏.bat) 或在仓库根目录执行 `./scripts/preview.ps1 -NativeAudio`，从首页选择 PLAY。首次构建环境见[音频地图](audio.md)。独立首页和 UI 实验室保留试听预览。

- **内置曲目**提供 Blue Signal、Waterfall 的 4K 和 7K 难度。**打开谱面或图包**可选 [osu!mania、Malody Key、Quaver、Etterna、BMS 单谱和曲包](charts.md)。**打开曲库**选择谱面目录、stable 安装目录、Songs 或含 client.realm 的 lazer 数据目录。也可[批量拖入文件或目录](library.md#拖拽导入)。
- [BMS 转盘](charts.md#bms)默认手动，单盘按 **Z**，双盘按 **A** 和 **单引号**。支持键盘、触摸、滚轮和控制器轴。
- osu!mania 可自动加载[故事板和背景视频](storyboard.md)，也可拖入 `.osb` 选择同目录的难度。右上角显示菜单可切换画面，**影院** Mod 可隐藏轨道观看。
- [选曲页](song-select.md)按 **/** 搜索，点击键数切换全部、4K、7K。**Tab** 进入[图包](song-select.md#图包)，点 **OPEN** 展开，Esc 返回。上下键或滚轮切歌，左右键切难度。按 Enter、双击选中难度或点右下角 **PLAY** 开局。
- 4K 默认为 **D F J K**，7K 默认为 **S D F 空格 J K L**。可在[快捷键设置](ui.md#快捷键)改绑或从 osu! 同步。按物理键位映射，也可在轨道内按下并保持触点。按 Esc 暂停，失焦自动暂停。触屏可点右下角暂停按钮，使用 [aerial](skins.md#bms-与-bmson) 时点右上角分数。继续时在倒数结束前重新按住尚未结束的长条。R 重试，暂停页和结算页均可返回选曲。
- 选曲页沿用首页音量和音频输出。外部曲目可按需加载封面和试听。开局前先停止试听。本地成绩按谱面内容和原始难度编号区分，同一 SM / SSC 的不同难度各自记录。[导入外部回放](replays.md)自动匹配难度和本局判定，不写入个人成绩。

在选曲页按 **F1** 或点击 **MODS** 可调整速度、难度、谱面和挑战。组合、持久化、暂停限制和计分见 [Mod 地图](mods.md)。

点顶栏的游玩设置或按 **F5** 调整[帧率与输入](pacing.md)、偏移、判定线、轨宽、独立音量和练习区间。点头像看本机数据。结算页可打开误差分布、历史对比和本地回放。操作和限制见[练习与校准](studio.md)。

选曲页按 **F6** 调整[判定规则与智能转换](judgement.md)。切换判定保留谱面和键数，底栏显示匹配后的档位。

选曲或单人游玩按 **F7** 打开[偏移调节](studio.md#偏移调节)。游玩中先正常暂停，也可从暂停页底部进入。保存后继续或重试使用新偏移。回放和联机对局不显示此按钮。

## 暂停与准备时间

按 Esc 或点右下角打开[暂停页](../../game/pages/play/pause/pause.tscn)。当前曲绘铺满背景，左侧显示[暂停标记](../../game/pages/play/pause/catnap.svg)、曲名、难度、键数与冻结的谱面位置，右侧从上到下是继续、重试、切换皮肤和返回选曲。手动游玩暂停时若有长条需要续按，菜单下方会提示在倒数时按住对应键。

底栏左侧可调[流速](#流速)，右侧可点按、拖动分段条或用加减按钮调整继续前的准备时间。范围 0.5–5 秒，每格 0.5 秒，默认 1.5 秒。[游玩设置](../../game/app/play_tuning.gd)将毫秒值保存到 `user://play-tuning.cfg`，4K 和 7K 共用。

按 Enter 或 Esc 继续，倒数结束前重新按住未结束的长条。4K / 7K 游玩时可[切换皮肤](skins.md#暂停时切换皮肤)，回放可调整播放速度。区间练习从选曲页 F5 进入。[PlayBridge](../../game/bridge/PlayBridge.cs)把准备时间传给 [PlaySession](../../src/Runtime/Play/PlaySession.cs)，恢复时按音频时钟倒数，实际等待时间不随倍速变化。开局、重试和练习循环仍使用原有前导。

Windows [独占输出](audio.md#打歌优先独占)在开局时失焦会取消本次开流。游玩期间 WASAPI 设备失效时，[判定线程](../../src/Runtime/Play/RoundDriver.cs)停止读取输入并保留最后一次有效判定。暂停不消耗 Mod 次数，重新连接后按继续，建立新时钟并在准备时间内续按。恢复仍打不开设备时保留暂停页，首次开流尚未成功时从原开局或练习起点开始。解码和谱面错误仍走错误页。

[试听失焦测试](../../tests/SongSelect/exclusive_focus.gd)使用替身验证正在播放、加载中和后台切歌。[开局取消测试](../../tests/SongSelect/exclusive_cancel.gd)使用真实 Windows 桥接和不存在的端点，需隔离用户目录并设置 `NEKO_ISOLATED_ROUND=1`。

在 Godot .NET 中构建后打开[独立预览](../../game/dev/pause_preview.tscn)按 F6，可用示例数据检查布局和调节控件，不写入设置。仓库根目录运行 `godot --headless --path game --script ../tests/SongSelect/pause.gd` 检查[控件交互](../../tests/SongSelect/pause.gd)，用 `dotnet run --project tests/Play -- --studio` 检查准备时间、长条续按和回放变速。Windows 2560×1440 已验证内置谱静音暂停、参数保存、继续、重试和返回选曲。新版暂停页尚未在移动端实测。

## 流速

[选曲面板](../../game/pages/song_select/speed_panel.tscn)顶部可直接点 Mania 或 Etterna，[暂停页的流速控件](../../game/pages/play/scroll_speed.tscn)从下拉框切换。两处都能拖动滑条，或直接输入数值并按 Enter 确认。Etterna 支持输入 `C600` 或 `600`。选曲、暂停和游玩时按 **F3 / F4** 或点 **− / +** 调节。按住 **Shift** 再按 F3 / F4 可临时微调，也可点亮「微调」持续使用小步长。

| 单位 | 显示范围 | 常规步长 | 微调步长 |
| --- | --- | --- | --- |
| Mania | 1.00–40.00 | 1 | 0.01 |
| Etterna CMod | C33–C1313 | 10 | 1 |

4K 和 7K 共用[本地偏好](../../game/app/play_speed.gd)，初始为 Mania 8。选曲、暂停和局内控件通过 [ScrollSpeedBridge](../../game/bridge/ScrollSpeedBridge.cs) 共用当前流速。收起面板后用快捷键调节时，选曲底栏会短暂显示新值。流速和所选单位保存到 `user://mania-scroll.cfg`，切换单位只改变显示，保留未舍入的实际速度。微调开关仅在当前游玩页面有效。

[显示换算](../../src/Core/Play/ManiaScroll.cs)按 [Etterna 恒速公式](https://github.com/etternagame/etterna/blob/master/src/Etterna/Actor/Gameplay/ArrowEffects.cpp) 和[默认主题参数](https://github.com/etternagame/etterna/blob/master/Themes/_fallback/metrics.ini)采用 480 高度、64 间距、100% 缩放。其他主题的缩放可能影响对照效果。上下限仍按 Mania 1 到 40 限制。只改变普通音符和长条的显示，不影响音频播放、输入或计分。

## osu!mania 变速与叠键

打开 4K / 7K 的 `.osu`、`.osz` 或曲库中的 mania 难度。关闭 **CS（恒速）** 可跟随谱面变速，F3 / F4 修改基础流速。开启 CS 后小节线和音符一起按恒速移动。改变滚动速度不会移动判定时间。

- [OsuTiming](../../src/Import/OsuTiming.cs) 把红线的节拍、拍号与绿线的继承倍率及采样分开处理。同一连续时间块采用第一条红线和最后一条绿线。新红线重置倍率，首段倍率同时用于前导。按持续时间选取主拍长，继承倍率限制在 0.01–10，再乘主拍长与当前拍长之比。小节线保留上一段恰好落在下一条红线上的末线，跳过标记隐藏的首线。
- [PlayChart](../../src/Core/Play/PlayChart.cs) 保留同轨、同刻的全部物件与文件顺序。结束时间早于或等于头部的长条保留为单音。同刻共用一次按下，重叠长条连续按到最晚的尾，每个物件单独计分。头部恰好落在整组最后一个尾点时需重新按下。每组最多 4,096 个普通物件。
- [StackedLane](../../src/Core/Play/StackedLane.cs) 只在有叠键的轨道预留尾点队列。提前松键或暂停后未续按时只结算已经开始的物件，后续音符仍可打。自动演奏和镜像共用同一判定路径。[PlaySession](../../src/Runtime/Play/PlaySession.cs) 同轨同刻的相同键音只触发一次，保留不同的采样层和长条中途到达的音符。主音轨结束后仍能暂停和续打。
- [变速和叠键短测](../../tests/Play/OsuScrollChecks.cs) 随 `dotnet run --project tests/Play` 运行，不依赖外部谱库。覆盖乱序和同刻红绿线、极端拍长、密集小节线、跨帧叠键、提前松开、暂停续按和分层键音。

2026-12-22 抽测本地 4K、7K 各 120 张。以本机 osu!lazer 解码器、Mania 转换器、小节线生成器及[滚动算法](https://github.com/ppy/osu/blob/master/osu.Game/Rulesets/UI/Scrolling/Algorithms/SequentialScrollAlgorithm.cs)作对照。1,215,607 个物件的轨道与起止时间、主 BPM、分段位移及末物件前去重的小节线均吻合。每谱各跑自动演奏、自动演奏加镜像、自动演奏加 CS 与 DT，共 720 局离线全 Perfect。判定窗和分数采用本项目规则。

2560×1440、Mania 8 下比较 2,283,655 个投影，距判定线 1,600 像素内的最大差为 0.01413 像素。4 处屏外投影超过严格误差阈值，最大差 0.06641 像素，可用 lazer 的分段单精度舍入复现。本项目保留双精度累计。Windows Debug 静音跳段检查 10 张，覆盖 `Tentacle VIP` 同轨同刻 195 个物件、连续重叠 1,037 个物件的尾段及主音轨结束后的暂停恢复。未验证真实听感、移动端或完整客户端逐帧画面。

## Quaver 变速

在 PLAY 的[选曲页](../../game/pages/song_select/song_select.gd)打开或拖入单张 `.qua` 或一个 `.qp` 曲包，选择有 MP3、OGG 或 WAV 音轨的 4K / 7K 无转盘难度。默认按谱面变速。要还原谱师编排，关闭 MODS 中的 **CS（恒速）**。F3 / F4 仍可改变基础流速。SV 和 SSF 只改变显示，判定和音频继续使用谱面时间。

- [QuaverTiming](../../src/Import/QuaverTiming.cs) 按 [Quaver.API](https://github.com/Quaver/Quaver.API/blob/master/Quaver.API/Maps/Qua.cs) 的规则处理旧谱。按持续时间取主 BPM，算到最后一个长条尾或单音。变拍时重置倍率，同刻 SV 由最后一个变拍点接收。`BPMDoesNotAffectScrollVelocity` 为真时直接使用初始流速和 SV。
- [ScrollTrack](../../src/Core/Play/ScrollTrack.cs) 分段累积带符号的 SV。SSF 按关键帧线性插值，以判定线为中心缩放当前组，允许同刻跳变、零值和负值。音符可指定独立组，缺省或未知组回到 `$Default`。`$Global` 的事件合并到每个组，同刻排在本地事件之后。小节线使用默认组，遵循拍号和隐藏标记。参见 [Quaver 滚动组](https://github.com/Quaver/Quaver/blob/develop/Quaver.Shared/Screens/Gameplay/Rulesets/Keys/HitObjects/ScrollGroupControllerKeys.cs)。
- [ScrollView](../../src/Core/Play/ScrollView.cs) 在转谱后按轨道和组建立[可见区索引](../../src/Core/Play/ScrollIndex.cs)。即使头尾都在屏外，穿过可见区的折返长条仍须绘制。按住后只计算剩余区间，`LegacyLNRendering` 仅使用两端。默认轨道和皮肤共用投影。CS 跳过全部滚动组和缩放。
- [QuaverDocument](../../src/Import/QuaverDocument.cs) 允许 SV / SSF 通过 YAML 别名复用已读取的事件。时间为 `.nan` 的节拍点仅保留在主 BPM 统计中。超短高速段按累计位移检查溢出。投影前用 64 位整数相减，保留大幅跳变后的细小间距。SSF 选中区间后用单精度时间插值。
- [变速短测](../../tests/Play/QuaverScrollChecks.cs) 随 `dotnet run --project tests/Play` 运行，无需下载曲包。覆盖停速、反向、分组、折返、跨组别名、极端跳变、相邻及正负极值 SSF 关键帧、重试、变速 Mod 和压缩包释放。

2026-12-22 用 [All Ranked](https://quavergame.com/playlists/1297) 的 60 个曲包抽测 98 张 4K 和 38 张 7K，其中 103 张含显式 SV。基于 [Quaver.API 的归一化结果](https://github.com/Quaver/Quaver.API/blob/da97eba4b4ab566a4234b6c81aa2d39613dc1d6d/Quaver.API/Maps/Qua.cs) 独立计算滚动位置、方向、缩放、小节线及长条范围，采样无差异。每谱分别跑自动演奏、自动演奏加镜像、自动演奏加恒速与 DT，共 408 局离线通过。原曲包不随项目分发。

Windows Debug 在 2560×1440 下用默认轨道静音跳段检查了 7 张实谱，包括 `blank` 约 251 秒的长条、`Dream Odyssey` 约 138 秒的多组叠键和 `Violence` 约 199 秒的 7K 段落。另用 7K 短谱检查了默认轨道和上落式皮肤。跨过 0.015625 毫秒、1.28 × 10¹⁸ 倍瞬移段的长条在尾点远离屏幕时仍能显示屏内部分。未与 Quaver 客户端逐帧对照，未验证移动端。

## 工作路径

1. [Windows 装配](../../game/app/windows.gd)连接首页和[游玩页](../../game/pages/play/play.tscn)。[SongCatalog](../../game/bridge/SongCatalog.cs)接收后台扫描结果，取消过期扫描。列出可玩难度，包括使用分层伴奏或纯键音的 [BMS](charts.md#bms)。
2. [PlayFiles](../../src/Library/PlayFiles.cs)核验谱面内容，[ChartReader](../../src/Import/ChartReader.cs)读取选定难度。普通文件直接播放，压缩包或 lazer 的所选主音轨临时文件上限 256 MiB。各格式的时间换算、特殊音符、采样和限制见[格式地图](charts.md)。
3. [PlayBridge](../../game/bridge/PlayBridge.cs)串行处理资源准备、开局和停止。[RoundDriver](../../src/Runtime/Play/RoundDriver.cs)在播放期间独占推进[单局会话](../../src/Runtime/Play/PlaySession.cs)。[Windows 音频引擎](../../platform/windows/Audio/NativeAudioEngine.cs)在 PCM 生产端添加默认 1.5 秒的前导静音，开局可由负时间音符、`AudioLeadIn` 或[故事板开场与采样](storyboard.md#资源与时钟)延长，播放时钟从负值推进。暂停释放输出，恢复时从冻结位置重建流，重试重置判定。固定或动态变速使用设备时钟映射。轨道默认应用 BPM 和 SV，CS 可关闭这些视觉变化。[练习与调校](../../game/app/play_tuning.gd)可按需启用 stable 偏移。
4. [PlayField](../../game/gameplay/PlayField.cs)按触点 ID 和物理键处理 Godot 输入，读取[本帧快照](../../src/Runtime/Play/PlayFrame.cs)集中绘制。单调滚动按时间截断，其余按位置查询可见音符并排除已结算项。Windows 前台键盘独立采集与判定、同轨触点合并、暂停及量测边界见[帧率与输入](pacing.md)。
5. [Judgement](../../src/Core/Play/Judgement.cs) 按输入时间与跨轨截止时间处理判定。默认 Neko，其他预设、长条计数、换算和重置见[判定地图](judgement.md)。结算显示本局规则、各档数量、分数、准确率和最大连击。

## 快速验证

- `dotnet run --project tests/Play` 运行[短测](../../tests/Play/Program.cs)，覆盖四张内置谱的多帧率输入回放、边界、长条、超时顺序、暂停恢复、重试、stable 摘要校验和 OSZ 文件释放。无需打开音频设备。
- Windows x64 Debug 已验证增量构建、Godot 选曲和 7K 画面、共享 WASAPI 静音开局、暂停恢复、重试、本机 lazer 曲库筛选及单谱启动。另用单音符短谱注入键盘事件，验证满分结算和返回首页。另在静音短局用三个模拟触点检查同轨叠按、取消和切后台恢复。Android ARM64 调试包已在模拟器触控选曲、开局并暂停恢复。未验证实体键盘端到端延迟、真机多指和整首外部谱面人工游玩。
