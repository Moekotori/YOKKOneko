# Windows 音频

[返回项目地图](../../MAP.md) · [平台地图](platforms.md)

## 启动与选择输出

运行 [启动游戏.bat](../../启动游戏.bat) 或 `./scripts/preview.ps1 -NativeAudio`，进入 **设置 → 音频输出**。首次默认为系统默认设备、WASAPI 共享、48 kHz、自动低延迟。保留已有手动帧数，需在面板中改选“自动低延迟”才能启用自动策略。可切换 WASAPI 独占或 ASIO，选择设备、采样率和缓冲帧数。状态行显示实际打开的参数与驱动估算延迟。设备可能调整缓冲大小。播放中切换失败会报告错误并尝试恢复原输出，暂停或停止时保存的选择在下次播放才打开。配置保存在 `user://audio.cfg`。

[Windows 场景](../../game/app/windows.tscn) 启动时用 `--audio-driver Dummy` 避免 Godot 自己占用默认输出。普通首页与 UI 实验室保留 Godot 试听，可直接预览，不触发 C++ 编译。没有选择播放前设备保持关闭，打开设置时才枚举。

## 调整延迟

- 自动缓冲在接口中用 0 表示。[ASIO 缓冲策略](../../platform/windows/Audio/AsioBufferPolicy.cs) 按驱动和采样率缓存，首次使用独立静音流检查最多两个小缓冲，每档观察约 70 ms。48 kHz 时从 32、64 帧开始，若两档都有风险则请求 128 帧。实际帧数受驱动约束。手动选择跳过检测。缓存仅在当前引擎存活期间有效。
- 回调间隔达到预算的 1.5 倍计一次异常。累计至少 20 次回调且异常至少 3 次并超过 5%，或出现处理超期、驱动过载时，自动策略会在下一次打开时增加缓冲。持续无回调会报错。播放中保持 ASIO 设备和时钟连续，遇到故障不会暗中切到共享模式。
- WASAPI 独占使用设备最小周期并满足帧对齐。自动共享模式在可协商周期时申请最小周期，排队目标为 1.25 个周期，上限为端点实际容量。若一次回调前剩余帧数降至安全余量的一半或更低，本次播放提前恢复完整缓冲。传统共享路径和手动设置保持原有填充策略。
- 在播放时打开设置查看实际帧数、回调周期和状态。间隔波动表示回调抵达时间不均匀，回调处理超期、驱动过载和 PCM 欠载另行计数。如出现爆音，优先手动选择 64 或 128 帧。解码预读只供背景音乐使用，按键音直接进入原生混音回调。
- [延迟短测](../../tests/AudioSmoke/LatencyProbe.cs) 可用 `dotnet run -c Release --project tests/AudioSmoke -- --latency SharedWasapi - 64 0` 对照手动与自动模式。可把 `SharedWasapi -` 换成 `Asio 驱动名片段` 或 `WasapiExclusive 设备名片段`。每组 96 个合成触发，48 kHz、50 ms 预加载音效、静音输出。`callback` 是触发到混音回调的等待时间，`clock` 以首个输出帧及设备时间戳估算呈现时间，`estimated` 是回调等待加上驱动或排队延迟估算。三者均不包括真实键盘扫描和声学链路。
- [稳定性短测](../../tests/AudioSmoke/LatencyProbe.cs) 示例为 `dotnet run -c Release --project tests/AudioSmoke -- --stability SharedWasapi - game/assets/audio/blue_signal.ogg 0`。可以换用任意至少一秒的本地音频，其他后端的参数与延迟短测相同。每档解码背景音乐并叠加 30 组七键同时触发，检查 210 个唯一回执、时钟推进、欠载、过载和超期。自动模式额外检查重复间隔异常。
- 本机 Windows x64 Release，48 kHz，Blue Signal 静音短测。USB ASIO 自动选择 128 帧，按键音等待回调 P95 为 2.78 ms。手动 32 帧的 P95 为 0.96 ms，但 645 次回调中 175 次间隔异常。USB DAC 独占实际 144 帧，共享耳机的排队目标为 480 帧，容量 844 帧。三种自动输出均无回调间隔异常、超期、欠载、过载和回执丢失。结果只代表本机短样本。

## 构建与验证

- Windows x64、VS 2022 C++ 桌面工具及 Windows SDK、CMake 3.25+、.NET 8 目标框架、Godot 4.6.3 .NET。通过 `GODOT4` 指定可执行文件。C# 包由 NuGet 还原。
- ASIO 构建使用外部 Steinberg ASIO SDK（实测 2.3.4）。将 `YOKKO_ASIO_SDK_DIR` 指向含 `common/asio.h` 的根目录，或放在 `.tools/ASIOSDK`。SDK、设备驱动和编译产物不入库。分发前确认所选 SDK 的许可和第三方声明。
- [构建脚本](../../scripts/build-audio.ps1) 默认构建 Release 两个后端。Godot 开发场景保留 Debug 托管程序集，原生回调使用 Release DLL。首次启动缺 DLL 时自动调用。只需 WASAPI 时先执行 `./scripts/build-audio.ps1 -WasapiOnly`。改 C++ 或更换 SDK 后重跑脚本。构建缓存位于 `build/audio`，DLL 随 [Windows 适配器](../../platform/windows/Audio/YokkoNeko.Audio.Windows.csproj) 复制到程序集旁。改 C# 可运行 `dotnet build game/YokkoNeko.csproj`。
- `./scripts/build-audio.ps1 -Test` 运行 [原生测试](../../native/audio/tests/audio_core_tests.cpp) 与 [托管短测](../../tests/AudioSmoke/Program.cs)。默认枚举设备、校验错误路径与重采样。实际静音开流可运行 `dotnet run -c Release --project tests/AudioSmoke -- SharedWasapi`，或把参数换为 `WasapiExclusive`、`Asio`，后接设备名的唯一片段、采样率和可选音频路径。

## 模块与时间

- [应用装配](../../game/app/windows.gd) 连接首页、[设置面板](../../game/components/audio_output/output.tscn) 和 [Bridge](../../game/bridge/AudioBridge.cs)。[AudioSession](../../src/Runtime/Audio/AudioSession.cs) 串行接收播放控制。暂停释放端点，恢复、定位和切换按歌曲毫秒重建流。输入映射使用同一流的 [快照](../../src/Runtime/Audio/AudioEngineSnapshot.cs) 与原始单调时间戳。用户判定偏移和画面补偿留给玩法层。
- [Windows 引擎](../../platform/windows/Audio/NativeAudioEngine.cs) 在后台解码 WAV、MP3、OGG Vorbis，在变速前重采样到目标频率。按键音开局前准备并绑定句柄，复用时直接触发。原始样本和输出样本各限 256 MiB。歌曲结束后仍可混入按键音，调用方负责停止或换歌。
- [C ABI](../../native/audio/include/yokko_audio.h) → [混音器](../../native/audio/src/audio_engine.cpp) → [WASAPI](../../native/audio/src/wasapi_output.cpp) / [ASIO](../../native/audio/src/asio_output.cpp)。单生产者环形缓冲传递 PCM，回调不进入托管代码。设备时钟驱动进度。ASIO 无有效位置时按驱动回调帧数推进，首个硬件计数归零。快照报告欠载、回调超期、驱动错误及阶段。

## 已验证和限制

Windows x64 的 Release 原生库已通过原生、托管和 Godot 无界面短测。共享输出、USB DAC 独占及 ASIO 在 48 kHz 下均有设备回调，已验证设置切换及暂停恢复。只验证了静音开流和软件时钟。尚未验证听感、端到端硬件延迟、长时间稳定性、所有驱动、移动端或导出包。当前解码器需要磁盘路径，导出时需单独部署原始曲目或先从 PCK 释放至可读路径。
