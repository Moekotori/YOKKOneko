# 帧率与输入

[返回项目地图](../../MAP.md) · [开局和暂停](play.md) · [调校](studio.md) · [判定](judgement.md) · [音频](audio.md)

## 选择帧率

在选曲页按 **F5** 或点游玩设置。桌面端会显示所在屏幕的刷新率和各档的目标 FPS。默认开启自动低延迟，Windows 默认开启前台原始键盘输入。统计默认关闭。设置由[调校偏好](../../game/app/play_tuning.gd)保存，下一次开局使用。

| 档位 | 行为 |
| --- | --- |
| 自动 | 桌面手动局取接近 480 FPS 的刷新率整数倍，至少 2 倍，上限 1000 FPS。60、144、160 Hz 分别以 480、432、480 FPS 开始。回放和自动演奏沿用基础档。 |
| 垂直同步 | 按显示器同步呈现。优先消除撕裂时可选。 |
| 可变刷新率 | 保持同步，限在刷新率上限下方，预留至少 2 FPS 和约 1.5% 的余量。需要系统、显示器及驱动已支持并启用 VRR。 |
| 2、4、8 倍或自定义 | 请求关闭垂直同步。倍数档最多 1000 FPS，自定义范围 60–1000 FPS。 |

[帧率控制](../../game/app/frame_pacing.gd)由[正式入口](../../game/app/windows.tscn)持有，按游玩状态、焦点和当前屏幕调整。桌面前台每秒检查一次刷新率，菜单、加载、暂停和结算使用原同步模式，目标为屏幕刷新率的整数分频，最多约 120 FPS。失焦限 30，应用挂起限 15。退出恢复原设置。正数启动限帧仍是上限。驱动、合成器、显卡负载都可能使实际帧率低于目标。提高更新频率会增加负载，关闭同步有撕裂的可能。

[自动档](../../game/app/auto_frame_budget.gd)用每秒的绘制帧数检查负载。实际帧率低于当前目标的 90% 时降到能达到的刷新率整数倍，最低降至基础档。基础档取至少 2 倍且达到 240 FPS 的最小整数倍，也受 1000 FPS 和启动上限约束。降档后保持到恢复、重开或屏幕刷新率变化。指定倍数、同步和自定义档不参与降档。

移动端保留原有前台同步和帧率策略。手动游玩时关闭 Godot 的输入合并，失焦和离局时恢复。无窗口测试及固定帧模拟跳过全局切换。

## 从事件到画面

1. [Windows 装配](../../game/app/WindowsRound.cs)提供[键盘适配器](../../platform/windows/Input/RawLaneKeyboard.cs)。手动游玩时，[接收线程](../../platform/windows/Input/RawKeyboardWindow.cs)用独立消息窗口等待 [WM_INPUT](https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-input)，仅处理游戏前台的轨道按键。Windows [同一进程每类设备只能注册一个目标](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerrawinputdevices)。允许从空状态注册或临时借用兼容的普通键盘注册，仅当目标仍为自己的窗口时才撤销或恢复。鼠标和普通窗口消息保持可用。
2. 按下、抬起各保留接收线程取出消息时的高精度单调时间。[扫描码映射](../../platform/windows/Input/PhysicalScanCodes.cs)覆盖字母、数字行、常用标点、空格、方向键、导航键、小键盘和 F1–F24。按 [Godot 的物理键位](https://github.com/godotengine/godot/blob/4.6.3-stable/platform/windows/key_mapping_windows.cpp)区分带 [E0 前缀](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-rawkeyboard)的扩展键。未覆盖的键位、关闭或无法启动 Raw Input 时用 Godot 分发时间。[触控](../../game/gameplay/LaneContacts.cs)按触点 ID 记住原轨道，取消也释放，最后一个来源松开才抬键。
3. [队列](../../src/Runtime/Play/LaneInput.cs)容纳 511 次按下或抬起，过滤重复按下并唤醒 [RoundDriver](../../src/Runtime/Play/RoundDriver.cs)。启用原始键盘时，只有判定线程推进本局。没有原始键盘、观看回放或自动演奏时直接在调用线程推进。采集异常、注册丢失、队列溢出或按住时移除设备将中断本局并提示暂停。恢复、重试和退出均结束旧采集，使用新的输入状态。
4. [PlaySession](../../src/Runtime/Play/PlaySession.cs)对同批事件读一次音频时钟，按每个时间戳分别映射到谱面，应用变速和判定偏移。命中可直接提交预备好的键音。帧请求推进无输入时的超时、伴奏和变速更新。接收和判定采用高于普通的线程优先级，空闲时阻塞等待。JIT 环境在准备阶段用[独立短谱和方法预编译](../../src/Runtime/Play/InputWarmup.cs)覆盖首键的判定、录制和键音路径。
5. [画面快照](../../src/Runtime/Play/PlayFrame.cs)只在视图请求时发布。快照截止之后到达的按键可由判定线程接着处理。[轨道](../../game/gameplay/PlayField.cs)用补偿后的时间滚动音符，用判定时间计算命中和连击特效。[乱序命中可见性](../../src/Core/Play/LaneVisibility.cs)和[故事板触发](../../src/Core/Storyboards/StoryboardPlayer.cs)分开保存待交接和已发布数据，防止绘制途中状态改变。
6. 使用前台原始键盘时，绘制前一次读取[所有轨道的键灯](../../src/Runtime/Play/ReceptorLights.cs)，可显示快照之后已处理的按下和抬起。短点只亮一帧，同帧重复绘制保留亮键。这个读取不等待判定线程，也不改变长条、分数、回放或音频时钟。回放和自动演奏只看快照。

## HID 和 MIDI

首页默认按 **O → Ctrl+4 → 修改键位 → HID · MIDI**。在[外设面板](../../game/pages/settings/device_keys.tscn)选 HID 或 MIDI，点键帽再按设备上的键。打开「连续录入」可从任意位置顺序录到本排末尾。未选键帽时可试按，面板显示来源并点亮对应键帽。Esc 取消录入，选中已有绑定后按 Delete 或点「清除此键」解绑。最后点「应用」。

- 每轨及暂停、重试、流速、偏移调节各保留一个键盘键、一个 HID 输入和一个 MIDI 输入。同排重复会换位，同一布局或局内操作有冲突时禁止应用。4K、7K、9K、[BMS 单双盘](charts.md#bms)共用[键位配置](../../game/app/shortcuts.gd)的轨道排列。设备绑定保存在 `user://shortcuts.cfg` 的 `hid`、`midi` 区段，旧键盘配置可直接使用。
- HID 键盘和模拟键盘的控制器走键盘路径。手柄、街机控制器和盘控使用 [Godot 手柄事件](https://docs.godotengine.org/en/4.6/tutorials/inputs/controllers_gamepads_joysticks.html)，按分发时刻计时。按钮 B 和轴 A 从 1 开始编号。轴正负方向分别录入，推到 60% 按下，回到 35% 松开。启用 BMS 转盘轴时为手动盘保留该轴，双侧布局还保留配对轴。仅发送厂商自定义 HID 报文的设备需要可识别的键盘或游戏控制器模式。
- MIDI 琴键、打击垫按端口、通道和音符区分，中央 C 为 C4（60），键帽最后的数字是通道 1–16。Note Off 或力度为 0 的 Note On 松开。CC 0–119 可绑定踏板或开关，值 ≥64 按下，≤47 松开。通道复位、设备断开会清理对应按键。持续发送按下且从不发送松开的设备需要先切到瞬时按键模式。
- [端口管理](../../game/app/ControllerPorts.cs)用手柄 GUID 或名称、MIDI 端口名和同型号序号识别设备。相同型号在重连或重启后可能需要核对顺序。Windows 录入时枚举 MIDI，开局前只打开有绑定的端口，返回选曲后关闭。每秒检查端口数量变化，等量替换或端口被占用时可在面板点「重新检测」。[WinMM 输入](../../platform/windows/Input/MidiPort.cs)在回调接收时记单调时间，每端口最多排队 1023 条短消息，溢出或采集报错会提示并中断当前采集。主线程按时间合并，仍会受帧调度影响。
- [输入节点](../../game/app/ControllerInput.cs)和[按键状态](../../src/Runtime/Play/ControllerButtons.cs)供录入与游玩共用。手动局进入 [PlayField](../../game/gameplay/PlayField.cs) 合并触控、转盘和后备键盘，再由 RoundDriver 合并原始键盘。最后一个来源松开才抬键。暂停、重试及失焦清空状态，回放与自动演奏不接收外设轨道输入。

Windows 已用 `--headless --path game --script ../tests/Home/controllers.gd` 跑[改键短测](../../tests/Home/controllers.gd)，并在 2560×1440 查看中英文面板。隔离 APPDATA、设置 `NEKO_ISOLATED_ROUND=1` 后换用 [SongSelect/controllers.gd](../../tests/SongSelect/controllers.gd) 检查静音短局的混合按住、反向、暂停及重试。下方输入短测包含[设备状态](../../tests/Play/ControllerChecks.cs)与 [WinMM 队列](../../tests/WindowsInput/MidiPortChecks.cs)。这些检查使用模拟输入，未验证实体设备、端到端延迟或移动真机。Linux 和 macOS 沿用 [Godot MIDI](https://docs.godotengine.org/en/4.6/classes/class_os.html#class-os-method-open-midi-inputs) 的分发时间，未实测。Android、iOS 尚未接入 MIDI。

## 磁轴与快速触发

桌面端从首页按 **O → Ctrl+4 → 磁轴与快速触发测试**。4K、7K 和「更多键数」沿用[已有键位](../../game/app/shortcuts.gd)的轨道顺序。Windows 沿用 F5 的前台 Raw Input 选项。面板标出实际使用的输入通道，Godot 后备键位使用事件分发时间。只统计当前轨道键，结果不写盘。切换键数、项目、RT 时限或重新测试会清空读数。失焦、断开或采集异常后需松开按键再重新测试。

- **自由测试**显示按下次数、当前或上次按住时长、上一次和最短的松开到再按间隔。三个项目都可在[时间图](../../game/pages/settings/key_test/PressTrace.cs)切换最近 1 秒或 100 ms，保留已有读数。粉色表示正在按住，蓝色表示已松开。全部松开后停在最后一次抬键。每轨最多显示最近 128 段，极短按压用最小可见宽度绘制，以数值为准。
- **RT 连点**检查同键轻抬再按。松开到再按的间隔在 50、100（默认）或 200 ms 的选定时限内，含零和边界，计一次并以绿色竖线标记。每键连续 3 次达标。超时后从零重新计数，保留最佳值。此时限只用于[测试统计](../../src/Runtime/Play/KeyExercises.cs)，不改变游玩输入或判定。
- **长按稳定性**记录各键最长按住时长、未满 2 秒的松开次数和全键最长齐按时长。最后一个键按下时开始齐按计时，中途最先松开的键会被标出，同帧按回也会重新计时。保持不动时若次数增加，可检查 RT 抬起距离。若多键互斥，检查 SOCD 或 Speed Tap。
- Windows 打开面板时[识别有线 ROG Falchion Ace 75 HE](../../platform/windows/Input/KeyboardModels.cs) 的两个厂商 HID 接口。支持单把 M705（0B05:1C7D）。[RT 连点](../../game/pages/settings/key_test/key_test.gd)会展示实读的总开关、连续模式和已配置的轨道键。数字按键仍接收所有前台键盘的输入，连点成绩不能证明某把键盘启用了 RT。其他型号和平台保留数字测试。
- **实时键程**在[面板](../../game/pages/settings/key_test/travel_panel.gd)选择一个[物理键](../../platform/windows/Input/FalchionKeys.cs)，读取触发点、RT 按下和抬起距离。按键标记表示已配置，实际启用还取决于总开关。键程按 0.01 mm 接收，500 ms 没有新通知时显示等待并保留峰值。只在重新测试或换键后重新统计峰值。没有通知不代表 0 mm。
- [后台读取](../../platform/windows/Input/FalchionMonitor.cs)使用 [Gear Link 对应型号](https://gearlink.asus.com/view/7293/manifest.json) 1.00.25 的[报告格式](../../platform/windows/Input/FalchionReports.cs)。只发送配置查询和临时通知订阅，25 秒续订，失焦、换页、退出时取消读取并释放句柄。固件差异、同型号多台或其他程序占用时可能不可用。页面通过[独立桥接节点](../../game/bridge/KeyTravelBridge.cs)读取快照，配置调整由 [Gear Link](https://gearlink.asus.com/) 负责。键程不写盘，不参与游玩判定或回放，不能据此推算 USB 回报率或物理延迟。
- Windows [按原始设备句柄跟踪](../../platform/windows/Input/RawKeySources.cs)最多 16 个正在按轨道键的来源。同轨首个按下和最后一个抬起才入队，忽略同状态重复报告。抬起后立即重按仍按原顺序入队，不设最短间隔。移除空闲设备不会打断游玩，丢失仍有按键按住的设备或来源超限会中断采集。
- [测试面板](../../game/pages/settings/key_test/key_test.tscn)通过[Windows 装配](../../game/app/WindowsKeyProbe.cs)和[桥接节点](../../game/bridge/KeyProbeBridge.cs)使用与游玩一致的键盘适配器。[测试会话](../../src/Runtime/Play/KeyProbe.cs)独立统计每次变化和最大同时按键数，不启动音频、判定或回放。

## 读懂统计

打开「显示帧率、帧时间与输入统计」后，[局内读数](../../game/gameplay/TimingReadout.cs)每半秒刷新，恢复或重试时重新计数。[统计器](../../src/Runtime/Play/PlayTiming.cs)只在启用时分配固定采样空间。

| 项目 | 口径 |
| --- | --- |
| FPS、P95、P99 | 最近最多 1024 个游玩更新间隔。P99 是覆盖 99% 间隔的毫秒数。这里测量主循环更新频率，屏幕实际刷新次数由显示设备决定。 |
| Raw Input、排队与判定 P95 | 已处理的原始按下和抬起数量。最近最多 256 个事件分别从接收计到判定线程取出、处理完成。 |
| 输入至画面快照 P95 | 原始事件到下一个游玩更新快照发布的时间，包含等帧。键灯可能先赶上当前帧绘制。该读数不测绘制、合成或屏幕扫描。 |
| Godot | 后备键盘、触点、转盘、HID 与 MIDI 合并后经主线程提交的按下和抬起次数。 |
| WASAPI 模式和周期 | 当前实际使用的模式、设备回调周期。[优先独占](audio.md#打歌优先独占)检测未通过或打开失败时显示已回退共享及原因。没开统计也会短暂提示。周期不等于键音延迟。 |
| 键音提交与回调 P95 | 最近最多 256 个手动触发的一次性采样，从输入接收分别计到进入原生混音队列、回调取出。多层键音可产生多个样本。无采样时隐藏。 |
| 输入至输出估计 P95 | 根据[输入时间戳和首个混入帧](../../src/Runtime/Audio/AudioSampleTriggerTelemetry.cs)，用同一输出流的设备时钟估算。无有效时钟时隐藏。 |
| 音频欠载 | 当前输出流报告的累计次数，非零时显示。 |

各项时长都从事件接收开始，不能相加。没有命中键音的按键仍可计入输入统计。计时不含实体键盘扫描和接收前的系统调度，无法证明按键到屏幕发光或扬声器出声的实际延迟。

## 与 osu!lazer 对照

- 参考 osu! `69de74737e` [渲染设置](https://github.com/ppy/osu/blob/69de74737e/osu.Game/Overlays/Settings/Sections/Graphics/RendererSettings.cs)及其 [osu.Framework 2026.1203.0 调度](https://github.com/ppy/osu-framework/blob/2026.1203.0/osu.Framework/Platform/GameHost.cs)。框架区分更新、绘制和输入，提供同步、VRR 及按刷新率倍增的选择。Neko 保留 Godot 主循环，独立处理需要及时响应的 Windows 轨道输入。
- 框架的[键盘处理器](https://github.com/ppy/osu-framework/blob/2026.1203.0/osu.Framework/Input/Handlers/Keyboard/KeyboardHandler.cs)将按键状态放入队列，所查 mania [单键](https://github.com/ppy/osu/blob/69de74737e/osu.Game.Rulesets.Mania/Objects/Drawables/DrawableNote.cs)和[长条](https://github.com/ppy/osu/blob/69de74737e/osu.Game.Rulesets.Mania/Objects/Drawables/DrawableHoldNote.cs)使用当前玩法时间处理事件。Neko 在原始按下和抬起时分别取时，渲染停顿时也能唤醒判定和提交键音。
- lazer 的[稳定帧容器](https://github.com/ppy/osu/blob/69de74737e/osu.Game/Rulesets/UI/FrameStabilityContainer.cs)在开启稳定推进、跨度大于约 20 ms 时按约 16.67 ms 分步追赶，单次追赶预算为 10 ms。Neko 已有按时间排序的输入和跨轨超时处理，直接沿用同一套[判定](../../src/Core/Play/Judgement.cs)和回放规则。
- lazer 的[局内性能管理](https://github.com/ppy/osu/blob/69de74737e/osu.Game/Performance/HighPerformanceSessionManager.cs)在进入时切换 GC 模式并在退出时恢复。Neko 在 Windows 手动游玩期间只将默认交互模式切换为适合长时运行的 [SustainedLowLatency](https://learn.microsoft.com/en-us/dotnet/standard/garbage-collection/latency)，[暂停和离局时恢复](../../game/app/GameplayGc.cs)。不强制回收，内存压力较高时仍可能暂停。

## 快速验证

- [Falchion 报告测试](../../tests/WindowsInput/FalchionChecks.cs)默认仅使用模拟数据。显式加 `dotnet run -c Release --project tests/WindowsInput -- --falchion` 才会向 M705 查询 4K 配置并短暂订阅 D 键。Godot 参数 `--headless --path game --script ../tests/Home/key_travel.gd` [检查读数、换键与断开](../../tests/Home/key_travel.gd)。Windows 2K 已实机读取 4K、7K、16K 配置并确认订阅应答，尚未收到实体按压的移动样本。
- `dotnet run --project tests/Play -- --input` 跑[输入短测](../../tests/Play/InputChecks.cs)，覆盖 4K / 7K、30 到 1000 FPS、两秒跨帧、短连点、长条、触控与键盘重叠、回放、采集失败、音频中断后续按、键音回调与统计。`BeforeDraw` 另查第 16 轨短点、快照后的抬键、重复绘制与零分配。用 `--storyboard` 检查触发交接。
- `dotnet run -c Release --project tests/WindowsInput` 检查 [19 组物理键](../../tests/WindowsInput/KeyMappingChecks.cs)、[多键盘与快速触发](../../tests/WindowsInput/RawKeySourceChecks.cs)、[窗口注册与释放](../../tests/WindowsInput/RegistrationChecks.cs)和 [GC 策略](../../tests/WindowsInput/GcPolicyChecks.cs)。只操作测试进程的消息窗口。
- Windows .NET 增量构建后用 Godot 参数 `--headless --path game --script ../tests/Home/key_test.gd` 检查[入口、改键、RT、缩放、齐按、失焦和退出](../../tests/Home/key_test.gd)。上方输入短测包含[时限与长按中断边界](../../tests/Play/KeyExerciseChecks.cs)。Windows 2K 已确认 4K / 7K / 16K 前台原始键盘注册和 Falchion 型号识别。模拟 0.125 ms 间隔、同时间戳松开重按及长条后连点回放通过，未测实体磁轴轻抬重按。
- Windows 已有[原生音频构建](audio.md)时，`dotnet run -c Release --project tests/AudioSmoke -- --round-latency` 用默认共享输出运行[静音计时](../../tests/AudioSmoke/RoundLatencyProbe.cs)。向队列注入 20 次模拟点按，无画面请求时也要得到 40 个输入和 20 条键音混音回执。可在选项后追加 `0 320` 跟随设备并按 320 FPS 请求快照，或 `48000 60` 指定采样率和更新频率。该探针不发送系统按键，不执行 GPU 绘制。
- 增量构建后用 Godot .NET 执行 `--path game --script ../tests/SongSelect/pacing.gd` 检查[各档、失焦和恢复](../../tests/SongSelect/pacing.gd)。使用隔离的用户目录运行[调校界面](../../tests/SongSelect/studio.gd)和[共享输出静音短局](../../tests/SongSelect/round.gd)，后者要求 `NEKO_ISOLATED_ROUND=1`。 默认使用共享输出。Windows 可在确认次要输出空闲后给短局脚本追加 `-- --prefer-exclusive "设备名唯一片段"`，明确指定非默认设备，另检查独占开局、暂停释放、独占恢复及结算释放。已在 Mi Monitor 的 2K 窗口通过，Raw Input 在游玩时启用、暂停和结算时释放。
- Windows x64，Ryzen 9 9950X3D、RTX 5070 Ti，Godot 4.6.3 Compatibility，托管 Debug、原生 Release，2560×1440 窗口、约 160 Hz，共享 WASAPI 44.1 kHz。内置 Blue Signal 4K 静音练习中各取约 1.32 秒。限 320 FPS 时平均 319.12 FPS，帧间隔 P95 / P99 为 3.27 / 4.24 ms。自动档目标 480 FPS 时平均 472.20 FPS，P95 / P99 为 2.83 / 4.07 ms。最慢单帧分别为 5.81 和 6.90 ms。
- 同机 Release 队列探针使用默认共享输出（44.1 kHz，441 帧），每组 20 次模拟点按。改动前 `0 320` 的首次键音提交为 0.414 ms，判定完成、快照和输出估计 P95 分别为 0.048、2.81、21.26 ms。改动后 `0 480` 两次短测首次提交为 0.050 和 0.048 ms，判定完成 P95 约 0.05 ms，快照 P95 约 2.03 ms，输出估计 P95 为 21.33 和 20.56 ms。各组均收齐 40 个按放事件和 20 条回执，无欠载。短样本只反映本机当时的调度。
- 同样的 2K 窗口和内置谱，隔离配置从音频面板选择 Mi Monitor 并开启手动打歌优先独占。练习实际为 44.1 kHz、144 帧。限 320 FPS 时采到 419 帧，平均 317.40 FPS，帧间隔 P95 / P99 为 3.16 / 3.19 ms，最慢一帧 17.18 ms。窗口短测没有实体按键。另在 INZONE H6 Air 上验证格式不支持时回到共享，关闭统计后仍显示回退原因，约 1.5 秒后消失。
- 下表为单独启动的 Release 队列探针，各组均无欠载和回执丢失，单位为毫秒。停帧组直到所有键音已进入回调才请求画面。Mini-i Series 共享跟随设备为 44.1 kHz、441 帧周期。按设备时钟调度的 480 FPS 组使用 444 帧稳态队列，收齐 40 个按放事件和 20 条键音回执。设备与缓冲对照见[键音短测](audio.md#键音短测)。

| 快照请求 | 首次键音提交 | 排队 P95 | 判定完成 P95 | 快照 P95 | 混音回调 P95 | 输出估计 P95 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 前次 Mini-i 共享，320 FPS | 0.405 | 0.057 | 0.167 | 3.00 | 9.76 | 30.76 |
| Mini-i 共享，320 FPS | 0.480 | 0.092 | 0.135 | 2.80 | 9.58 | 21.61 |
| Mini-i 共享，停帧 | 0.549 | 0.076 | 0.089 | 897.73 | 9.38 | 21.27 |
| Mini-i 共享，按设备时钟调度，480 FPS | 0.059 | 0.048 | 0.059 | 1.92 | 9.52 | 19.85 |
| Mi Monitor 独占，立即混音，44.1 kHz，320 FPS | 0.519 | 0.062 | 0.080 | 2.81 | 2.74 | 5.99 |
| Mi Monitor 独占，自适应混音，44.1 kHz，320 FPS | 0.467 | 0.049 | 0.054 | 3.13 | 3.21 | 4.87 |
| 前次 Mi Monitor 优先独占，48 kHz，320 FPS | 0.756 | 0.046 | 0.069 | 2.66 | 2.82 | 5.77 |

- 如需验证开局策略，可用 `--round-latency 0 320 --prefer-exclusive "设备名的唯一片段"`。即使静音，独占也可能中断其他应用。Mi Monitor 成功使用独占，INZONE H6 Air 拒绝格式、Realtek USB Audio 回调间隔不稳，两者均在开局前回退到共享并完整收到 20 条键音回执。当时 Realtek 回退后使用完整队列，输出估计 P95 为 40.47 ms。加入启动复查后只复测了直接共享开流，见[键音短测](audio.md#键音短测)。以上结果与具体驱动和负载有关。
- 未测真人端到端延迟、VRR 显示器实际同步、长局稳定性或移动真机，也未运行两个客户端做同条件硬件对测。
