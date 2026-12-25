# osu! 故事板与背景视频

[项目地图](../../MAP.md) · [曲库](library.md) · [格式](charts.md) · [选曲](song-select.md) · [游玩](play.md)

## 如何使用

Windows 进入 PLAY，选择 4K 或 7K 的 osu!mania 难度。直接拖入 `.osu`、`.osz` 或同目录的 `.osb` 均可。拖入 `.osb` 会列出同目录下文件名对应的难度，未找到同名难度时列出同目录的 `.osu`。脚本本身没有音符和主音轨。

右上角显示菜单的「osu! 故事板」默认开启，控制故事板画面和背景视频。关闭后保留静态曲绘、打击音和时间轴采样。开启时可用曲绘暗度调暗背景。选择 **F1 → 影院** 可隐藏轨道并以原亮度观看。开关和暗度由[本地偏好](../../game/app/play_visuals.gd)写入 `user://play-visuals.cfg`，独立预览不写玩家设置。

## 资源与时钟

1. [PlayFiles](../../src/Library/PlayFiles.cs) 在开局时核对谱面摘要。[PlayAssets](../../src/Library/PlayAssets.cs) 在当前难度目录、当前压缩包成员目录或 [lazer 谱集](../../src/Library/LazerFiles.cs)中找资源。指定脚本优先，其次匹配艺人、曲名和谱师，最后允许目录内唯一的共享脚本。不会合并多个不同谱集的脚本。扫描和音符预览不载入共享脚本或动画帧。
2. [OsuStoryboard](../../src/Import/OsuStoryboard.cs) 按难度内事件、共享脚本的顺序读取，支持变量、引号内逗号、数字或文字图层与锚点、空格或下划线缩进、精灵、序列动画和采样。[指令解析](../../src/Import/OsuStoryCommands.cs)覆盖淡入淡出、移动和单轴移动、等比和分轴缩放、旋转、颜色、翻转、加色、连续参数、循环及触发器。语义参照 [osu! 脚本说明](https://github.com/ppy/osu-wiki/blob/master/wiki/Storyboard/Scripting/Commands/en.md)，[缓动计算](../../src/Core/Storyboards/StoryEasing.cs)覆盖 [osu!framework](https://github.com/ppy/osu-framework/blob/master/osu.Framework/Graphics/Transforms/DefaultEasingFunction.cs) 的 0 到 34 号曲线。
3. [Storyboard](../../src/Core/Storyboards/Storyboard.cs) 保存精灵生存期和触发窗口索引。[StorySequence](../../src/Core/Storyboards/StorySequence.cs) 按属性编译关键帧，循环按周期求值。[StoryboardPlayer](../../src/Core/Storyboards/StoryboardPlayer.cs) 由[单局会话](../../src/Runtime/Play/PlaySession.cs)持有，使用表现时间绘制。命中、打击音、通过与失败状态切换可触发效果。Pass 和 Fail 以当前血量是否至少一半分层。[采样](../../src/Runtime/Play/ChartSoundBank.cs)跟随音频时钟，恢复时不重复播放。重试清除触发历史。
4. [PlayBridge](../../game/bridge/PlayBridge.cs) 后台准备素材，主线程在开始播放前上传贴图。[StoryboardCanvas](../../game/gameplay/StoryboardCanvas.cs) 以 480 高度、中心 (320, 240) 布局，根据 `WidescreenStoryboard` 裁剪到 4:3 或 16:9。Background、Fail、Pass、Foreground 在轨道下方，Overlay 在轨道上方、界面控件下方。相邻同混合模式的指令共用画布项。启用 `UseSkinSprites` 时优先复用当前键数已加载的同名、单张皮肤纹理，旧安装包缺少文件名索引时回退到谱面图片。
5. [WindowsRound](../../game/app/WindowsRound.cs) 注入 [Media Foundation 视频解码器](../../platform/windows/Video/MediaFoundationVideo.cs)，通过 NAudio.Wasapi 的互操作接口调用 [Source Reader](https://learn.microsoft.com/en-us/windows/win32/medfound/processing-media-data-with-the-source-reader)。只选择视频流，按事件偏移同步。[三帧缓冲](../../src/Runtime/Play/VideoFrames.cs)后台解码，[视频视图](../../game/gameplay/StoryboardMovie.cs)仅在出现新帧时更新纹理。重试复用资源，退出时先关闭解码器，再释放临时文件。

## 范围与验证

- 一份共享脚本最多 48 MiB。每局最多 10 万个精灵、200 万条属性指令、4096 张图片，单个动画最多 2048 帧。图片支持 PNG、JPEG、WebP 和 BMP，按文件头解码。单图最多 16 MiB、16 Mi 像素，每局最多 128 MiB 编码图片和 64 Mi 像素。每帧最多提交 8192 个精灵，触发队列可暂存 512 个信号，溢出计入 `DroppedSignals`。
- 跳过损坏或缺失的可选素材。仅处理首个视频文件，最大 512 MiB，解码输出不超过 1920×1080。播放能力取决于 Windows 已安装的解码器。未实现多段视频调度、视频自身的变换命令或任意嵌套循环。前导静音受音频后端 10 秒上限约束。
- 仓库根目录运行 `dotnet run --project tests/Play -- --storyboard`。可追加少量本地 `.osu`、`.osb` 或曲包路径，抽读每个来源的首个可玩难度。[短测](../../tests/Play/StoryboardChecks.cs)覆盖指令、图层、时间边界、采样、触发器、压缩包、视频定位和重试。[曲库测试](../../tests/Scan/Program.cs)覆盖 stable 摘要及临时 Realm 资源。
- Windows Debug 以 2560×1440 静音抽查 4K、7K、影院、暂停、重试、关闭故事板和返回选曲。四个真实谱集共解析 70 个图像引用，另用带偏移的无声 H.264 短片核对颜色、方向、片尾和重试。未逐帧对照全部客户端，未验证移动端与导出包。
