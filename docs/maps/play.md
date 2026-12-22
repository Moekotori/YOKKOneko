# 4K / 7K 谱面游玩

[返回项目地图](../../MAP.md) · [Windows 音频](audio.md) · [曲库](library.md) · [轨道皮肤与投皮](skins.md) · [UI 预览](ui.md)

## Windows 开局

双击 [启动游戏.bat](../../启动游戏.bat) 或在仓库根目录执行 `./scripts/preview.ps1 -NativeAudio`，从首页选择 PLAY。首次构建环境见[音频地图](audio.md)。独立首页和 UI 实验室保留试听预览。

- **内置曲目**提供 Blue Signal、Waterfall 的 4K 和 7K 难度。**打开谱面**可选 [osu!mania、Malody Key、Quaver、Etterna 单谱和曲包](charts.md)。**打开曲库**选择谱面目录、stable 安装目录、Songs 或含 client.realm 的 lazer 数据目录。也可拖入单个文件或目录。
- [选曲页](song-select.md)按 **/** 搜索，点击键数切换全部、4K、7K。上下键或滚轮切歌，左右键切难度。也可以直接点击歌曲和难度。按 Enter 或点右下角 **PLAY** 开局。
- 4K 默认为 **D F J K**，7K 默认为 **S D F 空格 J K L**。可在[快捷键设置](ui.md#快捷键)改绑或从 osu! 同步。按物理键位映射，也可在轨道内按下并保持触点。Esc 或右下角按钮暂停，失焦自动暂停。继续时在倒数结束前重新按住尚未结束的长条。R 重试，暂停页和结算页均可返回选曲。
- 选曲页沿用首页音量和音频输出。外部曲目可按需加载封面和试听。开局前先停止试听。本地成绩按谱面内容和原始难度编号区分，同一 SM / SSC 的不同难度各自记录。回放文件尚未接入。

在选曲页按 **F1** 或点击 **MODS** 可调整速度、难度、谱面和挑战。组合、持久化、暂停限制和计分见 [Mod 地图](mods.md)。

## 流速

选曲和暂停页可在[流速控件](../../game/pages/play/scroll_speed.tscn)切换 Mania 或 Etterna，拖动滑条，或直接输入数值并按 Enter 确认。Etterna 支持输入 `C600` 或 `600`。选曲、暂停和游玩时按 **F3 / F4** 或点 **− / +** 调节。按住 **Shift** 再按 F3 / F4 可临时微调，也可点亮「微调」持续使用小步长。

| 单位 | 显示范围 | 常规步长 | 微调步长 |
| --- | --- | --- | --- |
| Mania | 1.00–40.00 | 1 | 0.01 |
| Etterna CMod | C33–C1313 | 10 | 1 |

4K 和 7K 共用[本地偏好](../../game/app/play_speed.gd)，初始为 Mania 8。流速和所选单位保存到 `user://mania-scroll.cfg`，切换单位只改变显示，保留未舍入的实际速度。微调开关仅在当前游玩页面有效。

[显示换算](../../src/Core/Play/ManiaScroll.cs)按 [Etterna 恒速公式](https://github.com/etternagame/etterna/blob/master/src/Etterna/Actor/Gameplay/ArrowEffects.cpp) 和[默认主题参数](https://github.com/etternagame/etterna/blob/master/Themes/_fallback/metrics.ini)采用 480 高度、64 间距、100% 缩放。其他主题的缩放可能影响对照效果。上下限仍按 Mania 1 到 40 限制。只改变普通音符和长条的显示，不影响音频播放、输入或计分。

## Quaver 变速

在 PLAY 的[选曲页](../../game/pages/song_select/song_select.gd)打开或拖入单张 `.qua` 或一个 `.qp` 曲包，选择有 MP3、OGG 或 WAV 音轨的 4K / 7K 无转盘难度。默认按谱面变速。要还原谱师编排，关闭 MODS 中的 **CS（恒速）**。F3 / F4 仍可改变基础流速。SV 和 SSF 只改变显示，判定和音频继续使用谱面时间。

- [QuaverTiming](../../src/Import/QuaverTiming.cs) 按 [Quaver.API](https://github.com/Quaver/Quaver.API/blob/master/Quaver.API/Maps/Qua.cs) 的规则处理旧谱。按持续时间取主 BPM，算到最后一个长条尾或单音。变拍时重置倍率，同刻 SV 由最后一个变拍点接收。`BPMDoesNotAffectScrollVelocity` 为真时直接使用初始流速和 SV。
- [ScrollTrack](../../src/Core/Play/ScrollTrack.cs) 分段累积带符号的 SV。SSF 按关键帧线性插值，以判定线为中心缩放当前组，允许同刻跳变、零值和负值。音符可指定独立组，缺省或未知组回到 `$Default`。`$Global` 的事件合并到每个组，同刻排在本地事件之后。小节线使用默认组，遵循拍号和隐藏标记。参见 [Quaver 滚动组](https://github.com/Quaver/Quaver/blob/develop/Quaver.Shared/Screens/Gameplay/Rulesets/Keys/HitObjects/ScrollGroupControllerKeys.cs)。
- [ScrollView](../../src/Core/Play/ScrollView.cs) 在转谱后按轨道和组建立[可见区索引](../../src/Core/Play/ScrollIndex.cs)。即使头尾都在屏外，穿过可见区的折返长条仍须绘制。按住后只计算剩余区间，`LegacyLNRendering` 仅使用两端。默认轨道和皮肤共用投影。CS 跳过全部滚动组和缩放。
- [QuaverDocument](../../src/Import/QuaverDocument.cs) 允许 SV / SSF 通过 YAML 别名复用已读取的事件。时间为 `.nan` 的节拍点仅保留在主 BPM 统计中。超短高速段按累计位移检查溢出。投影前用 64 位整数相减，保留大幅跳变后的细小间距。SSF 选中区间后用单精度时间插值。
- [变速短测](../../tests/Play/QuaverScrollChecks.cs) 随 `dotnet run --project tests/Play` 运行，无需下载曲包。覆盖停速、反向、分组、折返、别名、极端跳变、相邻 SSF 关键帧、重试、变速 Mod 和压缩包释放。

2026-12-22 用 [All Ranked](https://quavergame.com/playlists/1297) 的 60 个曲包抽测 98 张 4K 和 38 张 7K，其中 103 张含显式 SV。基于 [Quaver.API 的归一化结果](https://github.com/Quaver/Quaver.API/blob/da97eba4b4ab566a4234b6c81aa2d39613dc1d6d/Quaver.API/Maps/Qua.cs) 独立计算滚动位置、方向、缩放、小节线及长条范围，采样无差异。每谱分别跑自动演奏、自动演奏加镜像、自动演奏加恒速与 DT，共 408 局离线通过。原曲包不随项目分发。

Windows Debug 在 2560×1440 下用默认轨道静音跳段检查了 7 张实谱，包括 `blank` 约 251 秒的长条、`Dream Odyssey` 约 138 秒的多组叠键和 `Violence` 约 199 秒的 7K 段落。另用 7K 短谱检查了默认轨道和上落式皮肤。未与 Quaver 客户端逐帧对照，未验证移动端。

## 工作路径

1. [Windows 装配](../../game/app/windows.gd)连接首页和[游玩页](../../game/pages/play/play.tscn)。[SongCatalog](../../game/bridge/SongCatalog.cs)接收后台扫描结果，取消过期扫描。仅列出有 MP3、OGG 或 WAV 音频的 4K / 7K 可玩难度。
2. [PlayFiles](../../src/Library/PlayFiles.cs)核验谱面内容，[ChartReader](../../src/Import/ChartReader.cs)读取选定难度。普通文件直接播放，压缩包或 lazer 的所选主音轨临时文件上限 256 MiB。各格式的时间换算、特殊音符、采样和限制见[格式地图](charts.md)。BMS 仍只收录摘要。
3. [PlayBridge](../../game/bridge/PlayBridge.cs)串行处理资源准备、开局和停止，主线程推进[单局会话](../../src/Runtime/Play/PlaySession.cs)。[Windows 音频引擎](../../platform/windows/Audio/NativeAudioEngine.cs)在 PCM 生产端添加 1.5 秒前导静音，播放时钟从负值推进。暂停释放输出，恢复时从冻结位置重建流，重试重置判定。固定或动态变速使用设备时钟映射。轨道默认应用 BPM 和 SV，CS 可关闭这些视觉变化。尚未应用 stable 偏移。
4. [PlayField](../../game/gameplay/PlayField.cs)在 Godot 收到事件时读取单调时钟，按触点 ID 和键盘聚合同轨输入。使用设备时钟相关值映射到谱面毫秒，不可用时使用播放快照。时间戳精度受 Godot 分发影响，尚未接入 Windows Raw Input。单调滚动可按时间顺序截断，其余按位置查询可见音符并排除已结算项。
5. [Judgement](../../src/Core/Play/Judgement.cs)接受有序输入，跨轨按截止时间推进。无 Mod 时采用项目自定固定判定窗，绝对误差不超过 40、85、135 ms 分别为 Perfect、Great、Good，权重 100%、70%、30%。漏击为 Miss，断连且零分。长条每条计一次，按至尾部保留头判，提前松开取头尾较差的一档。基础满分 1,000,000，之后应用 Mod 倍率。结算显示各判定数量、分数、准确率和最大连击。

## 快速验证

- `dotnet run --project tests/Play` 运行[短测](../../tests/Play/Program.cs)，覆盖四张内置谱的多帧率输入回放、边界、长条、超时顺序、暂停恢复、重试、stable 摘要校验和 OSZ 文件释放。无需打开音频设备。
- Windows x64 Debug 已验证增量构建、Godot 选曲和 7K 画面、共享 WASAPI 静音开局、暂停恢复、重试、本机 lazer 曲库筛选及单谱启动。另用单音符短谱注入键盘事件，验证满分结算和返回首页。未验证真实多指操作、整首外部谱面人工游玩、硬件延迟、导出包或移动端。
