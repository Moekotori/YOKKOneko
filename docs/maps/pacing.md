# 帧率与输入

[返回项目地图](../../MAP.md) · [开局和暂停](play.md) · [练习](studio.md) · [判定](judgement.md) · [音频](audio.md)

## 选择帧率

首页或选曲按 **Ctrl+O → 显示** 设置游玩帧率、右下角读数和局内统计。桌面帧率菜单展开时按当前屏幕重新计算目标 FPS，悬停可查看刷新率。默认使用自动低延迟，两个读数默认关闭。**Ctrl+O → 快捷键** 可切换 Windows 前台原始键盘输入，默认开启。

桌面端按 **Ctrl+F7** 按下表顺序切换游玩帧率，按 **Ctrl+F11** 切换[右下角读数](#读懂统计)。[快捷键](../../game/app/frame_controls.gd)在打歌时立即生效，暂停或离局时由[游玩偏好](../../game/app/play_tuning.gd)保存。在桌面前台菜单中切入或切出不限帧立即生效，其他档位的倍数和自定义上限只用于游玩。录入键位时不触发快捷键，当前手动局用作轨道的功能键也优先留给轨道。单按 F7 仍可按原绑定调整偏移，单按 F11 仍可在菜单切换全屏。

| 档位 | 行为 |
| --- | --- |
| 自动 | 桌面手动局取接近 480 FPS 的刷新率整数倍，至少 2 倍。60、144、160、360、540 Hz 的目标分别为 480、432、480、720、1080 FPS。回放和自动演奏沿用基础档。 |
| 垂直同步 | 按显示器同步呈现。优先消除撕裂时可选。 |
| 可变刷新率 | 保持同步，限在刷新率上限下方，预留至少 2 FPS 和约 1.5% 的余量。需要系统、显示器及驱动已支持并启用 VRR。 |
| 2、4、8 倍 | 关闭垂直同步。刷新率乘以倍数后取整，159.975 Hz 对应 320、640、1280 FPS。 |
| 不限帧 | 关闭垂直同步，游戏内不设定时上限。仍尊重启动限帧。 |
| 自定义 | 关闭垂直同步，可填 60–8000 FPS。沿用旧配置的档位编号和数值，切到其他档位后仍保留自定义值。 |

[帧率控制](../../game/app/frame_pacing.gd)由[正式入口](../../game/app/windows.tscn)持有，按游玩状态、焦点和当前屏幕调整。桌面端每秒核对窗口焦点、可见状态和刷新率，纠正切换窗口模式时漏掉的焦点变化。不限帧在前台菜单、加载、暂停、结算和局内都关闭垂直同步和软件限帧。其他档位在菜单等非游玩状态保留启动时的同步模式。默认由垂直同步跟随屏幕刷新率，自适应同步也不叠加软件限帧。关闭同步或使用 Mailbox 时按屏幕刷新率限帧。退出恢复原设置。正数启动限帧仍是上限。驱动、合成器、显卡负载都可能使实际帧率低于目标。提高更新频率会增加负载，关闭同步有撕裂的可能。

[双模显示器](ui.md#显示模式与分辨率)切换分辨率后主动复查刷新率，只有刷新率变化时由每秒检查捕获。暂时读不到有效值时沿用上一次有效刷新率。打开的帧率菜单同步更新。Windows [帧率控件短测](../../tests/Home/frame_controls.gd)模拟 159.975 → 319.95 → 159.975 Hz，自动低延迟手动局目标为 480 → 640 → 480 FPS。该值是限帧目标，实际帧率与面板切换耗时待实测。

桌面端同时处理应用和窗口的焦点通知，重复通知只应用一次。在同一屏幕快速 **Alt+Tab** 时复用刷新率，保持当前场景的垂直同步模式，切回时恢复前台限帧和输入策略。窗口失焦且没有最小化时，刷新率取整后低于 120 Hz 按当前同步模式使用菜单限帧策略，更高时按整数个刷新周期设定目标，尽量保留至少 60 FPS。例如 144、160、240 Hz 对应 72、80、60 FPS。窗口最小化、隐藏或应用挂起时限 15 FPS。移动端失焦仍限 30 FPS。

Windows 单屏 1920×1080 隔离桌面短测中，[无边框窗口](ui.md#显示模式与分辨率)与另一进程的窗口连续切换六次往返，窗口尺寸和同步模式保持不变，前后台限帧和输入累积状态均恢复。使用系统窗口激活测试，未测实体键盘切窗和显示器黑屏时长。[帧率短测](../../tests/SongSelect/pacing.gd)覆盖焦点通知顺序，[静音短局](../../tests/SongSelect/round.gd)覆盖连续失焦后的触点释放与 Raw Input 恢复。

Windows 选曲页短测使用隔离桌面、Godot 4.6.3 .NET Compatibility、Debug、RTX 5070 Ti、3840×2160 全屏、159.975 Hz 和静音示例数据。用另一个窗口触发失焦，每次采样约 0.4 秒。失焦后绘制间隔的中位数由 33.3 降到 12.4 毫秒，P95 由 33.9 降到 13.0 毫秒。关闭背景粒子后，连续五帧静态画面与切窗前像素一致。该测试只检查游戏绘制，未测显示器闪烁。

[自动档](../../game/app/auto_frame_budget.gd)按屏幕刷新率计算目标。桌面前台打歌时，持续高负载、实际 FPS 偏低或偶发长帧都不会触发降档。基础档取至少 2 倍且达到 240 FPS 的最小整数倍。帧率控制与原始输入时间戳、判定时钟相互独立。

移动端保留原有前台同步和帧率策略。手动游玩时关闭 Godot 的输入合并，失焦和离局时恢复。无窗口测试及固定帧模拟跳过全局切换。

## 从事件到画面

1. [Windows 装配](../../game/app/WindowsRound.cs)提供[键盘适配器](../../platform/windows/Input/RawLaneKeyboard.cs)。手动游玩时，[接收线程](../../platform/windows/Input/RawKeyboardWindow.cs)用独立消息窗口等待 [WM_INPUT](https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-input)，仅处理游戏前台的轨道按键。Windows [同一进程每类设备只能注册一个目标](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerrawinputdevices)。允许从空状态注册或临时借用兼容的普通键盘注册，仅当目标仍为自己的窗口时才撤销或恢复。鼠标和普通窗口消息保持可用。
2. 按下、抬起各保留接收线程取出消息时的高精度单调时间。[扫描码映射](../../platform/windows/Input/PhysicalScanCodes.cs)覆盖字母、数字行、常用标点、空格、方向键、导航键、小键盘和 F1–F24。按 [Godot 的物理键位](https://github.com/godotengine/godot/blob/4.6.3-stable/platform/windows/key_mapping_windows.cpp)区分带 [E0 前缀](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-rawkeyboard)的扩展键。未覆盖的键位、关闭或无法启动 Raw Input 时用 Godot 分发时间。[触控](../../game/gameplay/LaneContacts.cs)按触点 ID 记住原轨道，取消也释放，最后一个来源松开才抬键。
3. [队列](../../src/Runtime/Play/LaneInput.cs)容纳 511 次按下或抬起，过滤重复按下并唤醒 [RoundDriver](../../src/Runtime/Play/RoundDriver.cs)。启用原始键盘时，只有判定线程推进本局。没有原始键盘、观看回放或自动演奏时直接在调用线程推进。采集异常、注册丢失、队列溢出或按住时移除设备将中断本局并提示暂停。恢复、重试和退出均结束旧采集，使用新的输入状态。
4. [PlaySession](../../src/Runtime/Play/PlaySession.cs)对同批事件读一次音频时钟，按每个时间戳分别映射到谱面，应用变速和判定偏移。命中先提交预备好的键音，再记录按键反馈。帧请求推进无输入时的超时、伴奏和变速更新。接收和判定采用高于普通的线程优先级，空闲时阻塞等待。
5. [画面快照](../../src/Runtime/Play/PlayFrame.cs)只在视图请求时发布。快照截止之后到达的按键可由判定线程接着处理。[轨道](../../game/gameplay/PlayField.cs)绘制时对齐滚动位置。[乱序命中可见性](../../src/Core/Play/LaneVisibility.cs)和[故事板触发](../../src/Core/Storyboards/StoryboardPlayer.cs)分开保存待交接和已发布数据，防止绘制途中状态改变。
6. 使用 Windows 前台原始键盘时，绘制前一次读取[所有轨道的键灯](../../src/Runtime/Play/ReceptorLights.cs)，可显示快照之后已处理的按下和抬起。这个读取不等待判定线程，也不改变长条、分数、回放或音频时钟。回放和自动演奏只看快照。两次绘制之间完成的短点保留一帧亮键，同帧重复绘制不会提前熄灭。

## 音符滚动与击键反馈

- [ScrollClock](../../src/Runtime/Play/ScrollClock.cs)复用本帧音频观测和变速时间轴，在绘制时把音符、小节线和回放轨迹对齐到同一时刻，不再读取设备。前推最多 8 ms，受已渲染音频上限约束。对相隔不超过 50 ms 的连续观测，仅平滑 1.5 ms 以内的偏差，半衰期 20 ms。按音频观测更新，帧率变化不加快衰减。换流、跳转和续按倒数重置投影，没有有效时钟关联时沿用快照。判定、计分、录制和故事板触发始终使用原时间轴。
- [LaneFeedback](../../src/Runtime/Play/LaneFeedback.cs)汇总手打和回放的按放与[本次输入的命中记录](../../src/Core/Play/HitTimings.cs)。空按只亮键，成功的头判、尾判与抬键音符才触发命中光。滚条允许两次敲击间保持激活。跳转重建状态时不补亮历史按键。
- osu!mania 规则下，提前按住普通长条立即亮键，[条头](../../src/Core/Play/ScrollView.cs)到线后固定。到起点前松开又按回可以恢复贴线，已记录的断条仍按原规则计分。未断的单根长条在等待尾判时保留条头，松手或超时后消失。漏头沿原轨迹滚动。到线后断条，[画面快照](../../src/Runtime/Play/PlayFrame.cs)将松手时刻映射到显示时间，剩余条身继续滚动，条身和尾帽在 60 毫秒内变暗，续按不拉回条身。
- [长条反馈](../../src/Runtime/Play/ManiaHoldFeedback.cs)按播放时间控制 osu!mania 皮肤的持续灯，80 毫秒淡入、120 毫秒淡出，快速续按从当前亮度开始。stable 长条单独增加连击时，[Combo 动画](../../game/gameplay/skins/ManiaFeedback.cs)从本次快照开始，不重放判定提示。
- [皮肤](../../game/gameplay/skins/SkinField.cs)在普通单向长条收尾时按条头中心裁剪 osu!mania 尾帽。静态 RepeatBottom 条身配透明尾帽时，加载阶段[测量开头留白](../../src/Runtime/Skins/ManiaHoldPadding.cs)，短条按剩余长度减少空白采样，保留列宽、玩家截尾和实际尾点。
- Windows [短回放](../../tests/Play/OsuScrollChecks.cs)覆盖 stable 和 lazer 的早按、断条与续按，另用 stable 在视觉偏移 −30、0、+30 毫秒下对照计分、晚松和灯光。2K 静音轨道短测使用两套 4K 皮肤副本和模拟触点，流速 33 下检查 60、75、85、100 毫秒的上下滚动短条。[7K 预览](../../tests/Skins/hold_tiles.gd)覆盖尾帽裁剪与平铺。未验证实体键盘手感和移动端。
- [默认轨道](../../game/gameplay/DefaultStage.cs)用播放毫秒计算亮键余光与命中效果，命中光绘制在音符下方。皮肤保留自身动画长度。[默认连击与判定](../../game/gameplay/PlayCounters.cs)降低遮挡，低判定停留更久，编辑后的布局沿用用户透明度。
- JIT 环境准备谱面时按判定模式跑一次[独立短谱](../../src/Runtime/Play/InputWarmup.cs)，覆盖手打、自动演奏和回放共用的判定、误差记录与反馈。进入游玩布局时按启用项预先生成[数字与判定字形](../../game/gameplay/hud/CounterGlyphs.cs)，[误差条](../../game/gameplay/hud/HitErrorTicks.cs)在首次绘制时准备空实例缓冲。不会写入真实成绩或播放示例键音。

滚动参考 [osu!lazer 的谱面时钟](https://github.com/ppy/osu/blob/69de74737e/osu.Game/Beatmaps/FramedBeatmapClock.cs)及旧 YOKKO 的 `GameplayPresentationClock`。按放与命中特效分离参考 [Etterna 的键灯](https://github.com/etternagame/etterna/blob/master/src/Etterna/Actor/Gameplay/ReceptorArrow.cpp)和[命中特效](https://github.com/etternagame/etterna/blob/master/src/Etterna/Actor/Gameplay/GhostArrowRow.cpp)。

## HID 和 MIDI

首页默认按 **O → Ctrl+4 → 修改键位 → HID · MIDI**。在[外设面板](../../game/pages/settings/device_keys.tscn)选 HID 或 MIDI，点键帽再按设备上的键。打开「连续录入」可从任意位置顺序录到本排末尾。未选键帽时可试按，面板显示来源并点亮对应键帽。Esc 取消录入，选中已有绑定后按 Delete 或点「清除此键」解绑。最后点「应用」。

- 每轨及暂停、重试、流速、偏移调节各保留一个键盘键、一个 HID 输入和一个 MIDI 输入。[7K 中轨](ui.md#快捷键)可额外绑定一个键盘键。[按键状态](../../src/Runtime/Play/KeyboardHolds.cs)按物理键合并输入，Windows 原始键盘逐设备处理。任一键无法映射时，两键一起走 Godot 后备路径。同排重复会换位，同一布局或局内操作有冲突时禁止应用。4K、7K、9K、[BMS 单双盘](charts.md#bms)共用[键位配置](../../game/app/shortcuts.gd)的轨道排列。设备绑定保存在 `user://shortcuts.cfg` 的 `hid`、`midi` 区段，旧键盘配置可直接使用。
- HID 键盘和模拟键盘的控制器走键盘路径。手柄、街机控制器和盘控使用 [Godot 手柄事件](https://docs.godotengine.org/en/4.6/tutorials/inputs/controllers_gamepads_joysticks.html)，按分发时刻计时。按钮 B 和轴 A 从 1 开始编号。轴正负方向分别录入，推到 60% 按下，回到 35% 松开。启用 BMS 转盘轴时为手动盘保留该轴，双侧布局还保留配对轴。仅发送厂商自定义 HID 报文的设备需要可识别的键盘或游戏控制器模式。
- MIDI 琴键、打击垫按端口、通道和音符区分，中央 C 为 C4（60），键帽最后的数字是通道 1–16。Note Off 或力度为 0 的 Note On 松开。CC 0–119 可绑定踏板或开关，值 ≥64 按下，≤47 松开。通道复位、设备断开会清理对应按键。持续发送按下且从不发送松开的设备需要先切到瞬时按键模式。
- [端口管理](../../game/app/ControllerPorts.cs)用手柄 GUID 或名称、MIDI 端口名和同型号序号识别设备。相同型号在重连或重启后可能需要核对顺序。Windows 录入时枚举 MIDI，开局前只打开有绑定的端口，返回选曲后关闭。每秒检查端口数量变化，等量替换或端口被占用时可在面板点「重新检测」。[WinMM 输入](../../platform/windows/Input/MidiPort.cs)在回调接收时记单调时间，每端口最多排队 1023 条短消息，溢出或采集报错会提示并中断当前采集。主线程按时间合并，仍会受帧调度影响。
- [输入节点](../../game/app/ControllerInput.cs)和[按键状态](../../src/Runtime/Play/ControllerButtons.cs)供录入与游玩共用。手动局进入 [PlayField](../../game/gameplay/PlayField.cs) 合并触控、转盘和后备键盘，再由 RoundDriver 合并原始键盘。最后一个来源松开才抬键。暂停、重试及失焦清空状态，回放与自动演奏不接收外设轨道输入。

Windows 已用 `--headless --path game --script ../tests/Home/controllers.gd` 跑[改键短测](../../tests/Home/controllers.gd)，并在 2560×1440 查看中英文面板。隔离 APPDATA、设置 `NEKO_ISOLATED_ROUND=1` 后换用 [SongSelect/controllers.gd](../../tests/SongSelect/controllers.gd) 检查静音短局的混合按住、反向、暂停及重试。下方输入短测包含[设备状态](../../tests/Play/ControllerChecks.cs)与 [WinMM 队列](../../tests/WindowsInput/MidiPortChecks.cs)。这些检查使用模拟输入，未验证实体设备、端到端延迟或移动真机。Linux 和 macOS 沿用 [Godot MIDI](https://docs.godotengine.org/en/4.6/classes/class_os.html#class-os-method-open-midi-inputs) 的分发时间，未实测。Android、iOS 尚未接入 MIDI。

## 磁轴与快速触发

桌面端从首页按 **O → Ctrl+4 → 磁轴与快速触发测试**。4K、7K 和「更多键数」沿用[已有键位](../../game/app/shortcuts.gd)的轨道顺序。Windows 沿用快捷键分类的前台 Raw Input 选项。面板标出实际使用的输入通道，Godot 后备键位使用事件分发时间。只统计当前轨道键，结果不写盘。切换键数、项目、RT 时限或重新测试会清空读数。失焦、断开或采集异常后需松开按键再重新测试。

- **自由测试**显示按下次数、当前或上次按住时长、上一次和最短的松开到再按间隔。三个项目都可在[时间图](../../game/pages/settings/key_test/PressTrace.cs)切换最近 1 秒或 100 ms，保留已有读数。粉色表示正在按住，蓝色表示已松开。全部松开后停在最后一次抬键。每轨最多显示最近 128 段，极短按压用最小可见宽度绘制，以数值为准。
- **RT 连点**检查同键轻抬再按。松开到再按的间隔在 50、100（默认）或 200 ms 的选定时限内，含零和边界，计一次并以绿色竖线标记。每键连续 3 次达标。超时后从零重新计数，保留最佳值。此时限只用于[测试统计](../../src/Runtime/Play/KeyExercises.cs)，不改变游玩输入或判定。
- **长按稳定性**记录各键最长按住时长、未满 2 秒的松开次数和全键最长齐按时长。最后一个键按下时开始齐按计时，中途最先松开的键会被标出，同帧按回也会重新计时。保持不动时若次数增加，可检查 RT 抬起距离。若多键互斥，检查 SOCD 或 Speed Tap。
- Windows 打开面板时[识别有线 ROG Falchion Ace 75 HE](../../platform/windows/Input/KeyboardModels.cs) 的两个厂商 HID 接口。支持单把 M705（0B05:1C7D）。[RT 连点](../../game/pages/settings/key_test/key_test.gd)会展示实读的总开关、连续模式和已配置的轨道键。数字按键仍接收所有前台键盘的输入，连点成绩不能证明某把键盘启用了 RT。其他型号和平台保留数字测试。
- **实时键程**在[面板](../../game/pages/settings/key_test/travel_panel.gd)选择一个[物理键](../../platform/windows/Input/FalchionKeys.cs)，读取触发点、RT 按下和抬起距离。按键标记表示已配置，实际启用还取决于总开关。键程按 0.01 mm 接收，500 ms 没有新通知时显示等待并保留峰值。只在重新测试或换键后重新统计峰值。没有通知不代表 0 mm。
- [后台读取](../../platform/windows/Input/FalchionMonitor.cs)使用 [Gear Link 对应型号](https://gearlink.asus.com/view/7293/manifest.json) 1.00.25 的[报告格式](../../platform/windows/Input/FalchionReports.cs)。只发送配置查询和临时通知订阅，25 秒续订，失焦、换页、退出时取消读取并释放句柄。固件差异、同型号多台或其他程序占用时可能不可用。页面通过[独立桥接节点](../../game/bridge/KeyTravelBridge.cs)读取快照，配置调整由 [Gear Link](https://gearlink.asus.com/) 负责。键程不写盘，不参与游玩判定或回放，不能据此推算 USB 回报率或物理延迟。
- Windows [按原始设备句柄跟踪](../../platform/windows/Input/RawKeySources.cs)最多 16 个正在按轨道键的来源。同轨首个按下和最后一个抬起才入队，忽略同状态重复报告。抬起后立即重按仍按原顺序入队，不设最短间隔。移除空闲设备不会打断游玩，丢失仍有按键按住的设备或来源超限会中断采集。
- [测试面板](../../game/pages/settings/key_test/key_test.tscn)通过[Windows 装配](../../game/app/WindowsKeyProbe.cs)和[桥接节点](../../game/bridge/KeyProbeBridge.cs)使用与游玩一致的键盘适配器。[测试会话](../../src/Runtime/Play/KeyProbe.cs)独立统计每次变化和最大同时按键数，不启动音频、判定或回放。

## 读懂统计

打开「显示帧率与帧时间」后，[右下角读数](../../game/components/frame_counter.gd)单行显示，选曲时放在曲目列表和底栏之间。菜单和游玩中每约 200 ms 更新一次。FPS 取这段时间内 Godot 已绘制的帧数除以实耗秒数，ms 为平均绘制间隔。遇到 20 ms 以上且超过目标间隔 1.5 倍的主循环长帧时，末尾用 MAX 标出最慢一帧。不限帧时只检查 20 ms 门槛。关闭后停止逐帧采样。读数不参与限帧、输入或判定。

另行打开「局内统计（帧率、帧时间与输入）」后，[局内读数](../../game/gameplay/TimingReadout.cs)每半秒刷新，恢复或重试时重新计数。[统计器](../../src/Runtime/Play/PlayTiming.cs)只在启用时分配固定采样空间。

| 项目 | 口径 |
| --- | --- |
| FPS、P95、P99 | FPS 覆盖本次报告的完整游玩更新区间。P95、P99 统计同一区间最近最多 4096 个更新间隔。P99 是覆盖 99% 间隔的毫秒数。屏幕实际刷新次数由显示设备决定。 |
| Raw Input、排队与判定 P95 | 已处理的原始按下和抬起数量。最近最多 256 个事件分别从接收计到判定线程取出、处理完成。 |
| 输入至画面快照 P95 | 原始事件到下一个游玩更新快照发布的时间，包含等帧。键灯可能先赶上当前帧绘制。该读数不测绘制、合成或屏幕扫描。 |
| Godot | 后备键盘、触点、转盘、HID 与 MIDI 合并后经主线程提交的按下和抬起次数。 |
| WASAPI 模式和周期 | 当前实际使用的模式、设备回调周期。[优先独占](audio.md#打歌优先独占)检测未通过或打开失败时显示已回退共享及原因。没开统计也会短暂提示。周期不等于键音延迟。 |
| 键音提交与回调 P95 | 最近最多 256 个手动触发的一次性采样，从输入接收分别计到进入原生混音队列、回调取出。多层键音可产生多个样本。无采样时隐藏。 |
| 输入至输出估计 P95 | 根据[输入时间戳和首个混入帧](../../src/Runtime/Audio/AudioSampleTriggerTelemetry.cs)，用同一输出流的设备时钟估算。无有效时钟时隐藏。 |
| 音频欠载 | 当前输出流报告的累计次数，非零时显示。 |

各项时长都从事件接收开始，不能相加。没有命中键音的按键仍可计入输入统计。计时不含实体键盘扫描和接收前的系统调度，无法证明按键到屏幕发光或扬声器出声的实际延迟。

## 与 osu!lazer 对照

- 参考 osu! `69de74737e` [渲染设置](https://github.com/ppy/osu/blob/69de74737e/osu.Game/Overlays/Settings/Sections/Graphics/RendererSettings.cs)及其 [osu.Framework 2026.1203.0 调度](https://github.com/ppy/osu-framework/blob/2026.1203.0/osu.Framework/Platform/GameHost.cs)。框架区分更新、绘制和输入，提供同步、VRR 及按刷新率倍增的选择。YOKKO 保留 Godot 主循环，独立处理需要及时响应的 Windows 轨道输入。
- 借鉴 [Ctrl+F7 循环切档](https://github.com/ppy/osu-framework/blob/2026.1203.0/osu.Framework/Game.cs)和 [FPS 读数的长帧提示](https://github.com/ppy/osu/blob/69de74737e/osu.Game/Graphics/UserInterface/FPSCounter.cs)。该版本框架在常规运行时会把绘制与更新目标限制到 [1000 Hz](https://github.com/ppy/osu-framework/blob/2026.1203.0/osu.Framework/Threading/GameThread.cs)。YOKKO 保留自动档和自定义档，允许高刷屏完整使用倍数档，另提供真正不限帧的选项。Ctrl+F11 在 YOKKO 控制简洁读数。
- 框架的[键盘处理器](https://github.com/ppy/osu-framework/blob/2026.1203.0/osu.Framework/Input/Handlers/Keyboard/KeyboardHandler.cs)将按键状态放入队列，所查 mania [单键](https://github.com/ppy/osu/blob/69de74737e/osu.Game.Rulesets.Mania/Objects/Drawables/DrawableNote.cs)和[长条](https://github.com/ppy/osu/blob/69de74737e/osu.Game.Rulesets.Mania/Objects/Drawables/DrawableHoldNote.cs)使用当前玩法时间处理事件。YOKKO 在原始按下和抬起时分别取时，渲染停顿时也能唤醒判定和提交键音。
- lazer 的[稳定帧容器](https://github.com/ppy/osu/blob/69de74737e/osu.Game/Rulesets/UI/FrameStabilityContainer.cs)在开启稳定推进、跨度大于约 20 ms 时按约 16.67 ms 分步追赶，单次追赶预算为 10 ms。YOKKO 已有按时间排序的输入和跨轨超时处理，直接沿用同一套[判定](../../src/Core/Play/Judgement.cs)和回放规则。
- lazer 的[局内性能管理](https://github.com/ppy/osu/blob/69de74737e/osu.Game/Performance/HighPerformanceSessionManager.cs)在进入时切换 GC 模式并在退出时恢复。YOKKO 在 Windows 手动游玩期间只将默认交互模式切换为适合长时运行的 [SustainedLowLatency](https://learn.microsoft.com/en-us/dotnet/standard/garbage-collection/latency)，[暂停和离局时恢复](../../game/app/GameplayGc.cs)。不强制回收，内存压力较高时仍可能暂停。

## 7K 密集段短测

Windows x64，Ryzen 9 9950X3D、RTX 5070 Ti，Godot 4.6.3 .NET Compatibility，托管 Debug、原生 Release，2560×1440 窗口、159.975 Hz，WASAPI 共享 44.1 kHz 静音练习。后台保留持续占用 GPU 的应用。默认皮肤、Mania 流速 34.64，每组取相同的约 1.2 秒密集段，按音频进度模拟按下和抬起。PEACE BREAKER 使用自动档，Echoes of Memoria 使用自定义档，同一首前后保持相同的高帧率目标。表中使用 osu!mania 星级，Sunny 星级分别为 10.36 和 10.08。

| 7K 谱面与起点 | 目标 FPS | 平均 FPS | 轨道绘制 P95 / P99（μs） | 帧间隔 P95 / P99（ms） | 长帧数 |
| --- | ---: | ---: | ---: | ---: | ---: |
| PEACE BREAKER [Fallout. 1.4] · 10.79★ · 202.900 s | 480 | 299.66 | 45.4 / 56.4 | 16.35 / 17.76 | 36 |
| 同段，优化后 | 480 | 315.36 | 27.9 / 32.8 | 15.38 / 17.24 | 36 |
| Echoes of Memoria [Fragments of Reality] · 10.62★ · 322.719 s | 1000 | 513.17 | 38.0 / 52.2 | 17.02 / 18.99 | 36 |
| 同段，优化后 | 1000 | 492.29 | 25.0 / 28.2 | 17.57 / 19.62 | 36 |

轨道绘制计时只覆盖 [PlayField._Draw](../../game/gameplay/PlayField.cs) 的 CPU 工作。帧间隔取相邻两次 `process_frame` 的时间差，超过约 9.38 ms（1.5 个屏幕刷新周期）计为长帧。两组优化后轨道绘制均无托管分配，采样期无 GC、Miss 或音频欠载。长帧总耗时的 98.3% 和 98.7% 位于 `frame_pre_draw` 与 `frame_post_draw` 之间。相同环境中只画色块也出现约每秒 30 次长帧。该区间包含引擎提交和等待，无法单独量出 GPU 执行时间。实测未消除长帧，1000 FPS 组的整帧 P99 也未改善。短测不能代表实际屏幕呈现、真人输入或整局稳定性。

将优化后两组实测帧间隔分别循环用于整曲离线判定，按原时间戳回放 16,228 和 21,200 个按放事件。与各自稳定 480 / 1000 FPS 的 osu!lazer 判定结果和分数一致，均无 Miss。开局位置缓存分别多用约 130 / 170 KB，稳态查询和投影无托管分配。

后台高 GPU 占用应用退出后，在同机、相同分辨率、流速和起点复测。每组约 1.2 秒，保留模拟输入和主循环计时，移除轨道内部计时。期间工作区有其他改动，结果仅用于同机前后对照。

| 谱面 | 目标 FPS | 平均 FPS | 帧间隔 P95 / P99（ms） | 最大（ms） |
| --- | ---: | ---: | ---: | ---: |
| PEACE BREAKER | 480 | 480.18 | 2.101 / 2.104 | 2.180 |
| Echoes of Memoria | 1000 | 1000.23 | 1.018 / 1.075 | 1.627 |
| PEACE BREAKER | 1000 | 1000.25 | 1.017 / 1.021 | 1.716 |

三组共 2,979 帧，均未超过 160 Hz 屏幕的一个刷新周期（约 6.25 ms），无 GC、Miss 或音频欠载。两组 1000 FPS 各有一帧超过 1.5 ms。

同机 2K 不限帧短测沿用以上两处密集段起点，在隔离测试进程将 `Engine.max_fps` 设为 0 并关闭垂直同步。后台高 GPU 占用应用已退出。每张采样约 2 秒，按每帧完成时间向前滑动 1 秒统计峰值，100 ms 窗口单列实际帧数。游戏内设置未变。

| 7K 谱面 | 平均 FPS | 最快 1 秒（帧） | 最快 100 ms（帧） | 帧间隔 P95 / P99（ms） | 最长单帧（ms） |
| --- | ---: | ---: | ---: | ---: | ---: |
| PEACE BREAKER | 2405.44 | 2494 | 263 | 0.719 / 1.099 | 5.092 |
| Echoes of Memoria | 2454.71 | 2551 | 273 | 0.771 / 1.152 | 2.481 |

两组实际绘制帧数分别为 4,811 和 4,910，均与主循环样本数一致。没有超过约 6.25 ms 的帧，未见 GC、Miss 或音频欠载。结果反映本次引擎吞吐，无法推算整曲最低帧率或显示器实际呈现帧数。

接入新档位后，沿用同机 2K、159.975 Hz、流速 34.64、PEACE BREAKER 10.79★ 的 202.9 秒密集段。通过隔离偏好选档，开启右下角计数器，模拟按放，每组约 2 秒。以下数据来自主循环采样，绘制帧数与样本数一致。

| 设置 | 平均 FPS | 最快 1 秒（帧） | 帧间隔 P95 / P99（ms） | 最长单帧（ms） |
| --- | ---: | ---: | ---: | ---: |
| 刷新率 × 8，目标 1280 FPS | 1274.05 | 1276 | 0.970 / 1.419 | 2.272 |
| 不限帧 | 2238.20 | 2254 | 0.736 / 1.107 | 2.928 |

两组均关闭垂直同步，共 7,026 帧。未见超过一个刷新周期的帧、GC、Miss 或音频欠载。与上次隔离进程测试的采样条件有差异，无法由两次结果推断计数器开销。

## 快速验证

- `dotnet run -c Release --project tests/Play -- --scroll` 检查[密集 7K 的可见音符、长条、变速、回跳和稳态分配](../../tests/Play/DenseScrollChecks.cs)，同时覆盖 osu! 和 Quaver 滚动。
- 用 Godot .NET 的 `--path game --script ../tests/SongSelect/backdrop.gd` 对照[单次绘制和遮罩的背景亮度](../../tests/SongSelect/backdrop.gd)。在 Windows 将 APPDATA 和 NEKO_ISOLATED_LIBRARY 指向同一临时目录，再用 `--path game --script ../tests/Skins/hold_tiles.gd` 运行[7K 平铺长条与逐片绘制的像素对照](../../tests/Skins/hold_tiles.gd)。像素对照需要图形窗口。

- Windows Debug、Godot 4.6.3 .NET GL Compatibility、RTX 5070 Ti、3840×2036 窗口、159.975 Hz。首页入场和设置抽屉开合预热后，同一进程各采样约 1.36 秒。垂直同步叠加 80 FPS 上限时，平均 79.83 FPS，帧间隔 P95 / P99 为 16.10 / 21.21 ms。仅垂直同步时，平均 159.97 FPS，P95 / P99 为 6.80 / 7.21 ms。采样点为 Godot 主循环的 `process_frame`，未测显示器实际呈现时间。

- [Falchion 报告测试](../../tests/WindowsInput/FalchionChecks.cs)默认仅使用模拟数据。显式加 `dotnet run -c Release --project tests/WindowsInput -- --falchion` 才会向 M705 查询 4K 配置并短暂订阅 D 键。Godot 参数 `--headless --path game --script ../tests/Home/key_travel.gd` [检查读数、换键与断开](../../tests/Home/key_travel.gd)。Windows 2K 已实机读取 4K、7K、16K 配置并确认订阅应答，尚未收到实体按压的移动样本。
- `dotnet run --project tests/Play -- --input` 跑[输入短测](../../tests/Play/InputChecks.cs)，覆盖 4K / 7K、30 到 1000 FPS、两秒跨帧、短连点、长条、触控与键盘重叠、回放、采集失败、音频中断后续按、键音回调与统计。`BeforeDraw` 另查第 16 轨短点、快照后的抬键、重复绘制与零分配。用 `--storyboard` 检查触发交接。
- 同一组 `--input` 包含[滚动时钟](../../tests/Play/ScrollClockChecks.cs)与[分轨反馈](../../tests/Play/LaneFeedbackChecks.cs)短测，覆盖输出抖动、变速和校准、续按倒数、稳态分配、同次输入的命中与强制漏判、漏头、尾判、抬键音符、滚条与回放跳转。
- 首个和弦的短测使用隔离的 APPDATA，将 `NEKO_ISOLATED_LIBRARY` 指向同一临时目录并设 `NEKO_ISOLATED_ROUND=1`。Godot .NET 运行 `--path game --audio-driver Dummy --windowed --resolution 2560x1440 --script ../tests/SongSelect/autoplay.gd -- --first-chord`。游戏另走静音的共享 WASAPI。[7K 样本](../../tests/SongSelect/first_chord.gd)从首个四键和弦前跳入，带两条长条与间隔 60 ms 的双押。同一进程首次和重复各取约 0.54 秒，输出相邻轨道绘制间隔，不设跨设备的固定耗时门槛。
- Windows x64、Ryzen 9 9950X3D、RTX 5070 Ti、Godot 4.6.3 .NET Compatibility、托管 Debug、2560×1440、上限 480 FPS。加入回放判定和字形预热前，首次播放绘制间隔 P95 / P99 / 最大值为 2.15 / 3.26 / 14.83 ms。预热后为 2.20 / 2.46 / 3.31 ms，同进程重播为 2.15 / 2.28 / 2.34 ms。这里观察的是首个和弦的长帧，未测屏幕实际呈现时间。
- `dotnet run -c Release --project tests/WindowsInput` 检查 [19 组物理键](../../tests/WindowsInput/KeyMappingChecks.cs)、[多键盘与快速触发](../../tests/WindowsInput/RawKeySourceChecks.cs)、[窗口注册与释放](../../tests/WindowsInput/RegistrationChecks.cs)和 [GC 策略](../../tests/WindowsInput/GcPolicyChecks.cs)。只操作测试进程的消息窗口。
- Windows .NET 增量构建后用 Godot 参数 `--headless --path game --script ../tests/Home/key_test.gd` 检查[入口、改键、RT、缩放、齐按、失焦和退出](../../tests/Home/key_test.gd)。上方输入短测包含[时限与长按中断边界](../../tests/Play/KeyExerciseChecks.cs)。Windows 2K 已确认 4K / 7K / 16K 前台原始键盘注册和 Falchion 型号识别。模拟 0.125 ms 间隔、同时间戳松开重按及长条后连点回放通过，未测实体磁轴轻抬重按。
- Windows 已有[原生音频构建](audio.md)时，`dotnet run -c Release --project tests/AudioSmoke -- --round-latency` 用默认共享输出运行[静音计时](../../tests/AudioSmoke/RoundLatencyProbe.cs)。向队列注入 20 次模拟点按，无画面请求时也要得到 40 个输入和 20 条键音混音回执。可在选项后追加 `0 320` 跟随设备并按 320 FPS 请求快照，或 `48000 60` 指定采样率和更新频率。该探针不发送系统按键，不执行 GPU 绘制。
- 本次 4K 探针 `0 480` 使用共享 44.1 kHz、441 帧周期、444 帧队列，按谱面前奏加上末键后的统计刷新时间设置截止点。首次入队从 0.451 ms 到两次短测的 0.062 / 0.164 ms，后两次入队 P95 为 0.067 / 0.085 ms，输出时钟估计 P95 为 20.97 / 19.43 ms。均收齐 40 个按放与 20 条回执，无欠载。仅供检查首键软件开销。
- 增量构建后用 Godot .NET 执行 `--path game --script ../tests/SongSelect/pacing.gd` 检查[各档、失焦和恢复](../../tests/SongSelect/pacing.gd)。另用隔离的 APPDATA 和 `NEKO_ISOLATED_ROUND=1` 运行[游玩偏好控件](../../tests/Home/play_preferences.gd)、[实窗快捷键与计数器](../../tests/Home/frame_controls.gd)和[共享输出静音短局](../../tests/SongSelect/round.gd)。默认使用共享输出。Windows 可在确认次要输出空闲后给短局脚本追加 `-- --prefer-exclusive "设备名唯一片段"`，明确指定非默认设备，另检查独占开局、暂停释放、独占恢复及结算释放。已在 Mi Monitor 的 2K 窗口通过，Raw Input 在游玩时启用、暂停和结算时释放。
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
