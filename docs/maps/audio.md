# 原生音频

[返回项目地图](../../MAP.md) · [平台地图](platforms.md)

## 三段 EQ

首页或选曲按 **Ctrl+O → 音频**。[均衡器 (EQ)](../../game/pages/settings/equalizer_header.gd)每次打开设置时默认折叠，按低音、中音、高音的顺序显示增益。点标题行展开或收起，点标题左侧的粉色回转箭头一次还原全部三段，折叠时也可用。搜索“均衡器”或 `EQ` 可直接查看三段，「已修改」只列出改过的频段。

各段可调 −12 至 +12 dB，步长 1 dB。拖动即时试听，松手保存到 [play-tuning.cfg](../../game/app/play_tuning.gd)。点右侧数值可直接输入，点频段左侧的还原键可单独归零。三段均为 0 dB 时完全旁路。大幅提升可能削波，可适当降低总音量。

[原生 EQ](../../native/audio/src/output_equalizer.hpp)处理首页、试听和打歌的总混音，包含键音和节拍器。以 250 Hz 和 4 kHz 分频，播放中切换增益用 10 毫秒平滑过渡，不增加缓冲。首页频谱仍取自混音前。更换曲目或输出时[原生引擎](../../platform/windows/Audio/NativeAudioEngine.cs)复用设定。需同步更新原生音频库，旧库仍播放原声。独立 Godot 首页预览不经过原生 EQ。

Windows 已验证[原生分频和归零](../../native/audio/tests/audio_core_tests.cpp)、[抽屉搜索、保存与还原](../../tests/Home/play_preferences.gd)及正式首页静音切歌。实际听感和移动端待验证。

## 试听频谱

[PreviewSession](../../src/Runtime/Audio/PreviewSession.cs)为首页和选曲试听启用频谱。[PCM 供给线程](../../platform/windows/Audio/PcmFeeder.cs)只分析原生队列已接收的双声道样本。[PcmSpectrum](../../platform/windows/Audio/PcmSpectrum.cs)用 Hann 窗和 FFT 每秒计算 60 帧。每帧按频段保存 67 个混音前电平，统一映射 −72 至 0 dBFS，显示时计入音乐音量。按原生输出时间选取窗中心最接近的一帧，变速后的采样无需再次映射。缓存覆盖预读队列和两秒余量，重开流时重建。设备回调和打歌不执行分析。

[读取契约](../../src/Runtime/Audio/IPreviewSpectrum.cs)经 [AudioBridge](../../game/bridge/AudioBridge.cs)提供给[首页](ui.md#首页底部频谱)。运行 `dotnet run --project tests/AudioSmoke -- --spectrum` 验证反相双声道、频段定位、等幅信号、音量减半与静音。Windows [首页静音短测](../../tests/SongSelect/home_music.gd)验证曲包续播与随机播放。

## 启动与选择输出

[首页](../../game/app/windows.gd)在自动播放打开输出期间允许进入选曲。[AudioBridge](../../game/bridge/AudioBridge.cs)确认当前操作属于同一条试听队列后，[选曲试听](../../game/bridge/SongPreview.cs)接管尚在打开的音轨，串行取消、释放再开始试听。切换设备、直接定位和校准仍各自等待完成。此改动只解除页面等待，原生输出仍需完成设备初始化。

Windows 共享输出静音短测中，解码与预填约 47–63 ms，打开输出约 1.25–1.30 秒。窗口就绪后立即[拖入谱面](../../tests/SongSelect/drop.gd)，选曲页约 73 ms 打开。未测实际出声延迟或移动端。

Windows 选曲页点顶栏扬声器，在三路音量下方展开[设备列表](../../game/components/audio_output/quick_output.tscn)。切换 **WASAPI**（共享）、**Exclusive**（固定独占）或 **ASIO** 标签只浏览设备，点设备行才应用。前两组可跟随系统默认，没有 ASIO 驱动时隐藏该标签。[列表](../../game/components/audio_output/device_list.gd)与音量面板同宽，最多显示五行，其余滚动查看。Esc 先收起列表，再关闭面板。[输出偏好](../../game/app/output_preferences.gd)保留缓冲大小和指定采样率，从「跟随设备」切到 ASIO 时使用 48 kHz。选择固定独占或 ASIO 会关闭「手动打歌时优先独占」。移动端隐藏设备列表。

运行 [启动游戏.bat](../../启动游戏.bat) 或 `./scripts/preview.ps1 -NativeAudio`，进入 **设置 → 音频输出**。Windows 首次默认用系统默认设备、**WASAPI 共享 → 跟随设备 → 自动低延迟**。已保存的采样率和缓冲帧数继续有效，想使用新默认值时在面板中选择这两项。共享和独占都可跟随设备，切换这两种模式会保留所选输出。所选设备断开时需重新选择后才能应用。

[音频输出页](../../game/components/audio_output/output.tscn)沿用[设置抽屉](ui.md#设置抽屉)的主题。顶部显示当前实际输出，下方点选[输出模式](../../game/components/audio_output/modes.tscn)、设备、采样率和缓冲大小，点 **应用输出设置** 后生效。系统默认项附带设备名时仍跟随系统。按 Esc 先收起下拉菜单，再返回上一页。也可以点左上角箭头或面板外侧返回。

在 Windows [输出面板](../../game/components/audio_output/output.gd)中选择共享和自动缓冲后，可开启 **手动打歌时优先独占**，默认关闭。[独占可能打断其他应用的声音](https://learn.microsoft.com/en-us/windows/win32/coreaudio/exclusive-mode-streams)。选择此项后，主页、试听、自动演奏和回放仍走共享，手动打歌和练习可用独占，暂停和离局释放设备。明确选择固定独占或 ASIO 时沿用指定后端，不做上述切换。固定独占下，首页、[选曲试听](../../game/pages/song_select/transport.gd)和[编辑器试听](../../game/pages/editor/editor.gd)会在窗口失焦时释放输出，回到前台需要主动播放。

状态行显示实际打开的参数和缓冲延迟估计。在 **Ctrl+O → 显示** 打开[局内统计](pacing.md#读懂统计)后可查看实际模式、周期、回退原因和输入至键音输出的时钟估计。不开统计也会在开局短暂提示回退原因。设备可能调整缓冲大小。播放中切换失败会报告错误并尝试恢复原输出，暂停或停止时保存的选择在下次播放才打开。配置保存在 `user://audio.cfg`。

按 F6 单独预览输出页，不打开音频设备或保存设置。Windows 用 Godot .NET 运行 `--headless --path game --audio-driver Dummy --script ../tests/SongSelect/audio_output.gd` 做[面板短测](../../tests/SongSelect/audio_output.gd)。已检查 2560×1440 中文和 1280×720 英文画面，设备切换和断连使用样例数据，移动端触控待验证。

[正式场景](../../game/app/windows.tscn)使用 `Dummy` 作为 Godot 音频驱动，实际声音走原生输出。独立首页预览仍使用 Godot。皮肤音效仅在打歌时加载。首页播放器、选曲试听和打歌共用 [AudioSession](../../src/Runtime/Audio/AudioSession.cs)，离开页面时释放不再使用的样本。

## 跟拍校准

[跟拍测量](studio.md#跟拍测量)沿用当前输出参数、手动游玩的独占偏好和音乐音量。[平台装配](../../game/app/WindowsCalibration.cs)提供临时原生输出。[校准音轨](../../platform/windows/Audio/Decoding/CalibrationStream.cs)在 PCM 生产端按采样位置写入已有节拍器音色，画面只跟随时钟显示。正常结束或主动取消时恢复原先播放的首页音乐或选曲试听，原本暂停的音轨保持暂停。失焦时停止校准，不在后台主动恢复原音轨。

在 Windows 运行 `dotnet run --project tests/AudioSmoke -- --calibration`，用[专用短测](../../tests/AudioSmoke/CalibrationChecks.cs)检查 44.1、48、96 kHz 离线节拍位置和跨缓冲区连续性，再用静音 WASAPI 共享输出检查时钟推进和恢复。独占、ASIO 和移动设备实听待验。

## 调整延迟

### 打歌优先独占

1. [启动策略](../../platform/windows/Audio/WasapiPlaybackPolicy.cs)通过[端点查询](../../native/audio/src/wasapi_devices.cpp)直接取得默认输出 ID，或沿用明确选择的设备。完成歌曲解码预填和采样准备后才申请独占。自动缓冲按最小周期申请，遵守设备要求的帧对齐。[格式协商](../../native/audio/src/wasapi_format.hpp)在所选采样率上依次尝试浮点、32 位整数、32 位容器内的 24 位、紧凑 24 位、16 位。兼容[旧式和扩展立体声声明](https://learn.microsoft.com/en-us/windows/win32/coreaudio/device-formats)，[整数转换](../../native/audio/src/wasapi_pcm.hpp)使用预分配缓冲。
2. [静音检测](../../native/audio/src/wasapi_exclusive_check.hpp)与正式播放共用同一个独占客户端。驱动实际周期及报告的缓冲延迟均需在 5 ms 内。首次收到通知后测量 [20 个间隔](../../native/audio/src/wasapi_cadence.hpp)，3 ms 周期约需 60 ms。核查过密或过疏的通知、设备位置、时钟频率及时间戳。检测不读歌曲或键音，不计入正式回调统计。通过后停止并[重置同一条流](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudioclient-reset)，清空静音和旧通知，再写第一块歌曲数据。取消开局会唤醒等待中的检测线程。
3. 只记住最近一次相同设备、采样率与实际周期的通过结果。每次重新打开都核对缓冲，周期变化时重新检测。出现欠载、超期、过载、反复间隔异常或设备故障时清除通过记录。设备忙时 2 秒内、其他检测失败时 15 秒内的重试沿用共享。切换设备或采样率会重新评估。
4. 检测失败时在原设备、原歌曲起点按共享模式启动。未消耗 PCM 时直接复用预填数据，正式首块已经混入时重新定位。界面按[失败原因](../../platform/windows/Audio/Native/WasapiFailure.cs)提示占用、独占被禁、格式不支持、周期过长、回调不稳、时钟异常或设备不可用。新增的默认端点查询和检查入口保持 ABI 14 结构布局，旧 DLL 不提供检测入口时优先独占回退共享。
5. 播放期间不切换时钟。[运行时检查](../../native/audio/src/wasapi_clock_watch.hpp)忽略倒退的时间戳或位置。时钟连续停滞会触发暂停，阈值取 60 ms 和四个周期中的较大值。独占下[暂时没有可写数据包](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudiorenderclient-getbuffer)会记一次过载并等下一次通知，连续失败或设备失效时释放输出并[保留本局](play.md#暂停与准备时间)。

### 缓冲与混音

- 自动缓冲在接口中用 0 表示。[ASIO 缓冲策略](../../platform/windows/Audio/AsioBufferPolicy.cs) 按驱动和采样率缓存，首次使用独立静音流检查最多两个小缓冲，每档观察约 70 ms。48 kHz 时从 32、64 帧开始，若两档都有风险则请求 128 帧。实际帧数受驱动约束。手动选择 ASIO 缓冲时跳过检测。缓存仅在当前引擎存活期间有效。
- 回调间隔达到预算的 1.5 倍计一次异常。累计至少 20 次回调且异常至少 3 次并超过 5%，或出现处理超期、驱动过载时，ASIO 自动策略会在下一次打开时增加缓冲。持续无回调会报错。播放中保持 ASIO 设备和时钟连续，遇到故障不会暗中切到共享模式。
- WASAPI 共享和独占模式下，采样率 0 表示跟随设备。每次开流前，[Windows 适配器](../../platform/windows/Audio/Native/NativeWasapiDevices.cs)在工作线程查询所选端点的 [GetMixFormat](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudioclient-getmixformat)，统一解码器、键音和输出流的采样率。旧版 DLL 缺少此查询、读取失败或超出支持范围时使用 48 kHz。只查询格式，不修改系统设置。
- WASAPI 独占使用设备最小周期并满足帧对齐。共享自动缓冲申请[设备支持的最小周期](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudioclient3-getsharedmodeengineperiod)，将当前混音周期换算成客户端帧数，再按[实际剩余帧数](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudioclient-getcurrentpadding)补充。44.1 kHz 下的 441 帧对应 48 kHz 客户端的 480 帧，都是 10 ms。
- [共享队列](../../native/audio/src/wasapi_queue.hpp)保留一个周期再加余量。成功按指定周期开流时起始余量取四分之一周期与 1 ms 中的较小值，传统共享流取半周期与 2 ms 中的较大值。首次按时唤醒后分别缩至 0.25 ms 和 1 ms。连续四次定时唤醒都恰好取走一个周期，再缩至 0.0625 ms（至少三帧）和 0.25 ms。调整只改变后续写入量，不丢弃已提交的 PCM。
- 取帧量波动时先增加余量。剩余帧数降至上一轮余量的一半或更低，或延后写入时仍有异常的整周期数据未取走，当前流恢复完整容量。只有按指定周期开流且设备在首次通知时取空启动数据，才会在完整容量下再观察四次。四次都准确取走一个周期后恢复自动调节。手动缓冲和无法确认周期的传统共享路径使用完整容量。
- 有预载键音、自动缓冲且共享周期为 6–12 ms 时，[混音调度](../../native/audio/src/wasapi_mix_deadline.hpp)在设备通知后、取得下一块缓冲前继续接收按键。用已渲染帧数减去当前排队帧数，估算系统混音器已取走的音频末端，再通过[设备位置和时间戳](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudioclock-getposition)换算到 [QPC](../../native/audio/src/windows_qpc.hpp)。下次通知后等待时间受这个时刻和一个设备周期共同限制。时钟缺失或窗口不足时立即补帧。
- 先观察三个稳定间隔，定时唤醒起初预留至少 2 ms，再按通知抖动、晚醒和混音耗时调整，指定周期和传统共享路径的预约余量分别不低于 0.75 和 1.2 ms。接近截止时间时重新扩大余量，险些超时时本次播放保留至少 1.6 ms。指定周期路径稳定后，仅在最近 250 ms 内消费过采样触发且计时器偏早时，才在取缓冲前短暂轮询。单次预算取 0.25 ms 和周期的 2.5% 中的较小值，另留至少 0.25 ms 和实际混音开销。
- [独占事件流使用双缓冲](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudioclient-initialize)。自动缓冲且实际周期为 2.8–5 ms 时，先观察 12 个稳定间隔，再逐步延后混音。预约时至少留出半个周期和 1.5 ms 中的较大值。根据通知抖动、累计迟到、实际混音耗时及最近的定时器晚醒量提前唤醒。此路径不会更改谱面时间、按键时间戳或歌曲速率。
- [高精度计时器](../../native/audio/src/wasapi_mix_timer.hpp)只在两次回调间等待，期间不持有渲染缓冲。停机和设备通知优先。间隔异常后立即补帧并重新观察。计时器不可用、错过通知、工作超出安全预算或共享队列持续恢复完整容量时停用延后调度。手动指定缓冲帧数、ASIO、移动端和没有预载键音的播放不经过该计时器。
- 在播放时打开设置查看实际帧数、回调周期和状态。间隔波动表示回调抵达时间不均匀，回调处理超期、驱动过载和 PCM 欠载另行计数。如出现爆音，优先手动选择 64 或 128 帧。解码预读只供背景音乐使用，按键音直接进入原生混音回调。

## 与 osu!lazer 对照

- 参考 osu! `69de74737e` 和 osu.Framework `2026.1203.0`。lazer 的[采样声道](https://github.com/ppy/osu-framework/blob/2026.1203.0/osu.Framework/Audio/Sample/SampleChannelBass.cs#L119-L139)将播放操作交给音频线程，[歌曲与采样分开混音](https://github.com/ppy/osu-framework/blob/2026.1203.0/osu.Framework/Audio/AudioManager.cs#L206-L207)。[BASS 混音器](https://github.com/ppy/osu-framework/blob/2026.1203.0/osu.Framework/Audio/Mixing/Bass/BassAudioMixer.cs#L286-L332)关闭声道播放缓冲，加入通道时禁用淡入。
- [WASAPI 路径](https://github.com/ppy/osu-framework/blob/2026.1203.0/osu.Framework/Threading/AudioThread.cs#L226-L279)按设备格式创建总混音器，由事件回调取数。请求很短的共享周期仍受 [BASS 和驱动支持范围](https://www.un4seen.com/doc/basswasapi/BASS_WASAPI_Init.html)制约。lazer 的[平台时钟校正](https://github.com/ppy/osu/blob/69de74737e/osu.Game/Beatmaps/FramedBeatmapClock.cs#L144-L166)用于对齐时间轴。YOKKO 保留现有偏移，预载的键音直接进入原生队列，缩短尚未交给设备的音频等待时间。

## 键音短测

- [延迟短测](../../tests/AudioSmoke/LatencyProbe.cs) 可用 `dotnet run -c Release --project tests/AudioSmoke -- --latency SharedWasapi - 64 0 auto`。数字表示 48 kHz 下的缓冲帧数，0 选自动缓冲，WASAPI 的 `auto` 取设备混音采样率并自动选缓冲。每组 96 次触发预载的 50 ms 合成音效，输出静音。`callback` 是触发到回调取出，`clock` 按该采样首个混入帧及[设备位置和时间戳](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudioclock-getposition)估算呈现时间。`postMix` 逐条计算二者之差再取分位数。`estimated` 仅使用回调等待和设备报告的延迟。所有数据都不包括键盘扫描和声学链路。
- [稳定性短测](../../tests/AudioSmoke/LatencyProbe.cs) 示例为 `dotnet run -c Release --project tests/AudioSmoke -- --stability SharedWasapi - game/assets/audio/blue_signal.ogg 0`。可以换用任意至少一秒的本地音频，其他后端的参数与延迟短测相同。每档解码背景音乐并叠加 30 组七键同时触发，检查 210 个唯一回执、时钟推进、欠载、过载和超期。自动模式额外检查重复间隔异常。

- `drift` 比较预热后设备时钟与 QPC 的推进量。共享自动缓冲的差值绝对值超过半个周期与 2 ms 中的较大值时，短测报错。这样可以发现通知间隔正常但实际播放进度落后的情况。

Windows x64 Release，Ryzen 9 9950X3D。下表对照相同设备和采样率下的共享自动缓冲，单位为 ms。单键每轮 96 次，七键为 Blue Signal 叠加 30 组同押。默认 Mini-i 使用 `auto`，固定 48 kHz 一行使用 `0`，保留系统重采样。

| 设备及场景 | 周期帧数 | 稳态队列帧数 | 混音后等待 P50 | 输出估计 P95 |
| --- | ---: | ---: | ---: | ---: |
| Mini-i 44.1 kHz，单键两轮 | 441 | 453 → 444 | 11.55 / 11.69 → 10.44 / 10.41 | 21.13 / 21.18 → 20.00 / 19.66 |
| Mini-i 44.1 kHz，七键 | 441 | 453 → 444 | 11.61 → 10.47 | 21.10 → 20.03 |
| Mini-i 固定 48 kHz，单键 | 480 | 528 → 492 | 13.30 → 11.79 | 22.83 → 21.42 |
| INZONE H6 Air 48 kHz，单键 | 384 | 396 → 387 | 8.72 → 8.41 | 16.51 → 16.21 |

Realtek Digital Output 共享 48 kHz、480 帧时，曾在第一次通知取空启动缓冲。旧版一次输出估计 P95 为 45.23 ms。加入启动复查后，最终构建稳定在 483 帧，P95 为 19.98 ms。启动时机有差异，不能将这组降幅推到其他设备。以上最终构建短测均无欠载、超期、过载、间隔异常或回执丢失，设备时钟与 QPC 推进量差值绝对值小于 0.1 ms。未测长局稳定性或声学延迟。

以下为同型 CPU、Mi Monitor（NVIDIA High Definition Audio），独占 44.1 kHz，144 帧，周期约 3.27 ms。前后均使用自动缓冲，单位为 ms。前两行各 96 次独立静音触发，最后一行使用 Blue Signal 背景音乐和 30 组七键同押。

| 场景 | 回调 P95 | 回调后等待 P95 | 输出 P50 | 输出 P95 | 输出最大值 |
| --- | ---: | ---: | ---: | ---: | ---: |
| 通知后立即混音 | 3.06 | 3.28 | 4.64 | 6.33 | 6.51 |
| 按实际唤醒时间调度 | 3.21 | 1.90 | 3.20 | 4.80 | 6.07 |
| 七键并发，210 个回执 | 3.42 | 1.75 | 3.05 | 4.69 | 4.85 |

这三组均无欠载、回调超期、过载、间隔异常或回执丢失。混音前等待可能稍长，收益来自减少混音后到设备取数的等待。分位数按每条样本独立计算，各列不能直接相加。实际判定路径和窗口数据见[玩法短测](pacing.md#快速验证)。

以下为前次 Mini-i 测量，独占数据来自启用本轮混音调度之前。Windows x64 Release，Ryzen 9 9950X3D，Mini-i Series，设备共享混音 44.1 kHz，最小与默认周期均为 441 帧。每档 96 次静音触发，单位为 ms。共享基线在收到通知后立即补帧，独占只测了一次。

| 输出 | 周期 / 稳态排队帧数 | 前次输出 P95 | 回调 P95 | 回调后等待 P95 | 输出 P50 | 输出 P95 | 最慢 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 共享，固定 48 kHz | 480 / 528 | 36.38 | 9.79 | 14.61 | 18.96 | 23.29 | 24.50 |
| 共享，跟随 44.1 kHz | 441 / 453 | 30.37 | 9.38 | 12.14 | 16.69 | 21.30 | 22.00 |
| 独占，44.1 kHz | 132 / 每块 132 | — | 2.94 | 3.25 | 4.31 | 5.68 | 6.04 |

另以 Blue Signal 运行 `--stability SharedWasapi - game/assets/audio/blue_signal.ogg 0 auto`，两组各 210 条回执，输出 P95 为 22.65 和 21.36 ms。上述各组无欠载、超期、间隔异常、过载和回执丢失。Mini-i 独占短测只验证了实际设备流，启用选项和回退另用其他空闲设备验证，见[玩法短测](pacing.md#快速验证)。没有同机运行 lazer 做声学对测。

先前 48 kHz 的独立设备短测中，USB ASIO 自动选择 128 帧，按键音等待回调 P95 为 2.78 ms。手动 32 帧的 P95 为 0.96 ms，但 645 次回调中 175 次间隔异常。本轮没有重测 ASIO。

## 构建与验证

- Windows x64、VS 2022 C++ 桌面工具及 Windows SDK、CMake 3.25+、.NET 8 目标框架、Godot 4.6.3 .NET。通过 `GODOT4` 指定可执行文件。C# 包由 NuGet 还原。
- ASIO 构建使用外部 Steinberg ASIO SDK（实测 2.3.4）。将 `YOKKO_ASIO_SDK_DIR` 指向含 `common/asio.h` 的根目录，或放在 `.tools/ASIOSDK`。SDK、设备驱动和编译产物不入库。分发前确认所选 SDK 的许可和第三方声明。
- [构建脚本](../../scripts/build-audio.ps1) 默认构建 Release 两个后端。Godot 开发场景保留 Debug 托管程序集，原生回调使用 Release DLL。首次启动缺 DLL 时自动调用。只需 WASAPI 时先执行 `./scripts/build-audio.ps1 -WasapiOnly`。改 C++ 或更换 SDK 后重跑脚本。构建缓存位于 `build/audio`，DLL 随 [Windows 适配器](../../platform/windows/Audio/YokkoNeko.Audio.Windows.csproj) 复制到程序集旁。改 C# 可运行 `dotnet build game/YokkoNeko.csproj`。
- `./scripts/build-audio.ps1 -Test` 运行 [原生测试](../../native/audio/tests/audio_core_tests.cpp) 与 [托管短测](../../tests/AudioSmoke/Program.cs)。默认枚举设备、校验错误路径与重采样。实际静音开流可运行 `dotnet run -c Release --project tests/AudioSmoke -- SharedWasapi`，或把参数换为 `WasapiExclusive`、`Asio`，后接设备名的唯一片段、采样率和可选音频路径。
- [共享测试](../../native/audio/tests/wasapi_shared_tests.cpp)离线覆盖设备通知晚到、时钟缺失、队列调整、启动排空与等待上限。[独占测试](../../native/audio/tests/wasapi_exclusive_tests.cpp)覆盖设备节奏、时钟、调度、格式与数值边界。[策略检查](../../tests/AudioSmoke/WasapiPolicyChecks.cs)覆盖故障分类、冷却及取消。需要真机时，在确认空闲的非默认输出上执行 `dotnet run -c Release --project tests/AudioSmoke -- --exclusive-lifecycle "设备名的唯一片段"`，核对[播放起点、暂停释放及旧时钟失效](../../tests/AudioSmoke/ExclusiveLifecycleChecks.cs)。该项会短暂独占两次。

## 模块与时间

- [血量耗尽](play.md#重试与结算)时，[收尾流程](../../src/Runtime/Play/FailureOutro.cs)在判定停止后让[最终混音](../../native/audio/src/output_brake.hpp)用 1.26 秒降速、降调并淡出。控制线程准备缓冲，回调只处理已有采样，播放时钟保持原速。跳过、重试和离开会提前结束，后续播放等旧输出关闭再启动。旧原生库缺少可选入口时直接停音。Windows 已做[离线双声道采样检查](../../native/audio/tests/audio_core_tests.cpp)和共享输出静音短测，听感与移动端待验。

- [歌曲倍速](mods.md)可调 0.1×–3.0×。[播放请求](../../src/Runtime/Audio/AudioEngineStartRequest.cs)允许 0.1×–4.0×，包括回放叠加的变速。Windows 解码、时钟和原生音乐采样共用这个下限。默认短测检查 0.1×、0.2× 和 3.0× 的解码时长，`dotnet run -c Release --project tests/AudioSmoke -- --rates` 另用共享 WASAPI 静音核对设备时钟与谱面时间。
- [应用装配](../../game/app/windows.gd) 连接首页、[设置面板](../../game/components/audio_output/output.tscn) 和 [Bridge](../../game/bridge/AudioBridge.cs)。[AudioSession](../../src/Runtime/Audio/AudioSession.cs) 串行接收播放控制。暂停释放端点，恢复、定位和切换按歌曲毫秒重建流。输入映射使用同一流的 [快照](../../src/Runtime/Audio/AudioEngineSnapshot.cs) 与原始单调时间戳。用户判定偏移和画面补偿留给玩法层。
- [托管引擎](../../platform/windows/Audio/NativeAudioEngine.cs)串行管理启停和时钟。[输出设备](../../platform/windows/Audio/NativeOutputDevices.cs)列出后端能力、端点和名称。[PCM 供给](../../platform/windows/Audio/PcmFeeder.cs)在后台读取解码器并写入前导静音与音乐，停流时取消任务并等待退出。WAV、MP3、OGG Vorbis 在变速前重采样到目标频率。
- [虚拟音轨](../../platform/windows/Audio/Decoding/VirtualTrackStream.cs)按需输出静音 PCM，复用设备时钟、变速与定位。osu!mania 的[缺音频处理](charts.md#osumania-虚拟音轨)不会写入临时 WAV。运行 `dotnet run --project tests/AudioSmoke -- --virtual` 做[离线检查](../../tests/AudioSmoke/VirtualTrackChecks.cs)，覆盖静音、变速、跨天跳转和最后一帧。
- Windows 上 osu!mania 指定的 MP4 主音轨由[后台解码器](../../platform/windows/Audio/Decoding/DecodedAudioSource.cs)通过 Media Foundation 读取，需系统支持对应音频编码。索引时不探测文件内的音频流。运行 `dotnet run --project tests/AudioSmoke -- --mp4 <带音轨的本地MP4>` 做[离线短测](../../tests/AudioSmoke/Mp4TrackChecks.cs)。已验证一个实谱 AAC 音轨的起播、重采样和跳转读取，未验证全曲同步。移动端未启用此路径。
- Windows MP3 播放只读 [ID3v2 头](../../platform/windows/Audio/Decoding/Id3Header.cs)确定音频起点，跳过标签内嵌图片。无缝播放信息探测和建帧索引复用同一个流。运行 `dotnet run --project tests/AudioSmoke -- --id3` 检查标签大小、可选尾部、截断和读取范围。实库 6 首 MP3 在开头、45.033 秒和距结束 117 ms 处的解码样本及总时长与修改前一致。
- [键音样本库](../../platform/windows/Audio/NativeSampleBank.cs)按批次准备句柄，开流时绑定原生样本编号，停流时解除绑定。原始样本和输出样本在桌面端各限 256 MiB，移动端各限 64 MiB。Windows 首次开流在开始播放前[预热普通与计时触发路径](../../platform/windows/Audio/NativeSampleWarmup.cs)，不向队列写入音效。[触发遥测](../../platform/windows/Audio/NativeSampleTelemetry.cs)换算时间戳并读取队列状态。歌曲结束后仍可混入按键音，调用方负责停止或换歌。
- 在主音轨已结束的谱面尾段恢复时，[解码器](../../platform/windows/Audio/Decoding/DecodedAudioSource.cs)保留请求的谱面时间并停止提供音乐 PCM。端点时钟照常推进，前导和键音仍可用。已用 1 秒 WAV 离线检查 1.5 倍速越界定位，也在 Windows 共享输出下用时长 261.499 秒的 MP3 静音验证了 483.87 秒暂停续打。
- [C ABI](../../native/audio/include/yokko_audio.h) → [参数校验与入口实现](../../native/audio/src/audio_abi.cpp) → [混音器](../../native/audio/src/audio_engine.cpp) → [WASAPI](../../native/audio/src/wasapi_output.cpp) / [ASIO](../../native/audio/src/asio_output.cpp)。单生产者环形缓冲传递 PCM，回调不进入托管代码。设备时钟驱动进度。ASIO 无有效位置时按驱动回调帧数推进，首个硬件计数归零。快照报告欠载、回调超期、驱动错误及阶段。

## 已验证和限制

Windows x64 的 Release 原生库已通过原生、托管和 Godot 无界面短测。共享输出、USB DAC 独占及 ASIO 在 48 kHz 下均有设备回调，已验证设置切换及暂停恢复。只验证了静音开流和软件时钟。独立导出包通过静音单音符短局和内置文件摘要对照。听感、端到端硬件延迟、长时间稳定性和所有驱动兼容性未测。

## 出包和移动输出

- [导出插件](../../game/addons/neko_tracks/plugin.gd)额外打包内置谱面和音频原始字节。[加载器](../../game/app/bundled_music.gd)按清单摘要分目录，校验文件后使用可读磁盘路径。编辑器沿用原资源路径。
- [Android 适配器](../../native/audio/src/aaudio_output.cpp)使用 [AAudio](https://developer.android.com/ndk/guides/audio/aaudio/aaudio)，[iOS 适配器](../../native/audio/src/remoteio_output.mm)使用 [RemoteIO](https://developer.apple.com/documentation/audiotoolbox/kaudiounitsubtype_remoteio)。复用原生混音、队列与播放时钟。Android 模拟器已观察到启动、暂停关闭和恢复重开流。iOS 尚未编译原生部分。构建、设备和未验证范围见[平台地图](platforms.md)。
