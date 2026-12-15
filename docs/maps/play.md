# 4K / 7K 谱面游玩

[返回项目地图](../../MAP.md) · [Windows 音频](audio.md) · [曲库](library.md) · [轨道皮肤与投皮](skins.md) · [UI 预览](ui.md)

## Windows 开局

双击 [启动游戏.bat](../../启动游戏.bat) 或在仓库根目录执行 `./scripts/preview.ps1 -NativeAudio`，从首页选择 PLAY。首次构建环境见[音频地图](audio.md)。独立首页和 UI 实验室保留试听预览。

- **内置曲目**提供 Blue Signal、Waterfall 的 4K 和 7K 难度。**打开谱面**选择单张 `.osu` 或 `.osz` 曲包。**打开曲库**选择谱面目录、stable 安装目录、Songs 或含 client.realm 的 lazer 数据目录。每次打开读取一次快照。
- 输入曲名、歌手、谱师或难度搜索。点击键数切换全部、4K、7K。上下键、滚轮或单击选中，Page Up / Page Down 翻页，Enter 或「开始游玩」开局。
- 4K 为 **D F J K**，7K 为 **S D F 空格 J K L**。按物理键位映射，也可在轨道内按下并保持触点。Esc 或右下角按钮暂停，失焦自动暂停。继续时在倒数结束前重新按住尚未结束的长条。R 重试，暂停页和结算页均可返回选曲。
- 使用首页音乐音量和已选的音频输出。选曲前停止首页试听。外部曲目使用通用背景。成绩仅展示本局，尚未保存个人最佳或回放文件。

在选曲页按 **F1** 或点击 **MODS** 可调整速度、难度、谱面和挑战。组合、持久化、暂停限制和计分见 [Mod 地图](mods.md)。

## 流速

选曲和暂停页可在[流速控件](../../game/pages/play/scroll_speed.tscn)切换 Mania 或 Etterna，拖动滑条，或直接输入数值并按 Enter 确认。Etterna 支持输入 `C600` 或 `600`。选曲、暂停和游玩时按 **F3 / F4** 或点 **− / +** 调节。按住 **Shift** 再按 F3 / F4 可临时微调，也可点亮「微调」持续使用小步长。

| 单位 | 显示范围 | 常规步长 | 微调步长 |
| --- | --- | --- | --- |
| Mania | 1.00–40.00 | 1 | 0.01 |
| Etterna CMod | C33–C1313 | 10 | 1 |

4K 和 7K 共用[本地偏好](../../game/app/play_speed.gd)，初始为 Mania 8。流速和所选单位保存到 `user://mania-scroll.cfg`，切换单位只改变显示，保留未舍入的实际速度。微调开关仅在当前游玩页面有效。

[显示换算](../../src/Core/Play/ManiaScroll.cs)按 [Etterna 恒速公式](https://github.com/etternagame/etterna/blob/master/src/Etterna/Actor/Gameplay/ArrowEffects.cpp) 和[默认主题参数](https://github.com/etternagame/etterna/blob/master/Themes/_fallback/metrics.ini)采用 480 高度、64 间距、100% 缩放。其他主题的缩放可能影响对照效果。上下限仍按 Mania 1 到 40 限制。只改变普通音符和长条的显示，不影响音频播放、输入或计分。

## 工作路径

1. [Windows 装配](../../game/app/windows.gd)连接首页和[游玩页](../../game/pages/play/play.tscn)。[选曲组件](../../game/pages/play/picker.gd)复用四个难度按钮。[SongCatalog](../../game/bridge/SongCatalog.cs)接收后台扫描结果，取消过期扫描。仅列出有 MP3、OGG 或 WAV 音频的 4K / 7K osu!mania 难度。
2. [PlayFiles](../../src/Library/PlayFiles.cs)开局时核验谱面内容，[OsuReader](../../src/Import/OsuReader.cs)按列转换普通音符和长条。普通文件直接播放，OSZ 或 lazer 仅将所选音频写入随机命名的临时文件，限制 256 MiB，重试复用，退出谱面释放。每谱最多 25 万音符，不支持同轨重叠、standard 转谱、BMS 游玩或独立采样音。
3. [PlayBridge](../../game/bridge/PlayBridge.cs)串行处理资源准备、开局和停止，主线程推进[单局会话](../../src/Runtime/Play/PlaySession.cs)。[Windows 音频引擎](../../platform/windows/Audio/NativeAudioEngine.cs)在 PCM 生产端添加 1.5 秒前导静音，播放时钟从负值推进。暂停释放输出，恢复时从冻结位置重建流，重试重置判定。固定或动态变速使用设备时钟映射。轨道默认应用 BPM 和 SV，CS 可关闭这些视觉变化。尚未应用 stable 偏移。
4. [PlayField](../../game/gameplay/PlayField.cs)在 Godot 收到事件时读取单调时钟，按触点 ID 和键盘聚合同轨输入。使用设备时钟相关值映射到谱面毫秒，不可用时使用播放快照。时间戳精度受 Godot 分发影响，尚未接入 Windows Raw Input。每轨从首个未结算音符绘制到可见区边界。
5. [Judgement](../../src/Core/Play/Judgement.cs)接受有序输入，跨轨按截止时间推进。无 Mod 时采用项目自定固定判定窗，绝对误差不超过 40、85、135 ms 分别为 Perfect、Great、Good，权重 100%、70%、30%。漏击为 Miss，断连且零分。长条每条计一次，按至尾部保留头判，提前松开取头尾较差的一档。基础满分 1,000,000，之后应用 Mod 倍率。结算显示各判定数量、分数、准确率和最大连击。

## 快速验证

- `dotnet run --project tests/Play` 运行[短测](../../tests/Play/Program.cs)，覆盖四张内置谱的多帧率输入回放、边界、长条、超时顺序、暂停恢复、重试、stable 摘要校验和 OSZ 文件释放。无需打开音频设备。
- Windows x64 Debug 已验证增量构建、Godot 选曲和 7K 画面、共享 WASAPI 静音开局、暂停恢复、重试、本机 lazer 曲库筛选及单谱启动。另用单音符短谱注入键盘事件，验证满分结算和返回首页。未验证真实多指操作、整首外部谱面人工游玩、硬件延迟、导出包或移动端。
