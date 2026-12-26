# 故事板、BGA 与背景视频

[项目地图](../../MAP.md) · [曲库](library.md) · [格式](charts.md) · [选曲](song-select.md) · [游玩](play.md)

## 如何使用

Windows 进入 PLAY，选择 4K 或 7K 的 osu!mania 难度。直接拖入 `.osu`、`.osz` 或同目录的 `.osb` 均可。拖入 `.osb` 会列出同目录下文件名对应的难度，未找到同名难度时列出同目录的 `.osu`。脚本本身没有音符和主音轨。

在首页按 **O → 显示**，或在选曲页点右上角齿轮，关闭面板自动保存。也可以在选曲页按 **F5**，修改后点「应用设置」。三个入口共用[显示偏好](../../game/app/play_visuals.gd)，下一次开局生效。

- 「故事板与背景视频」默认开启，控制 osu!mania、BMS 和 BMSON 的动态画面。关闭后不加载精灵贴图或视频，保留静态曲绘、打击音和时间轴采样。
- 「游玩背景暗度」默认 50%，每次调节 1%。0% 保持原亮度，100% 背景全黑。暗度作用于静态曲绘、视频和故事板，轨道、音符与 HUD 保持原亮度。**F1 → 影院** 隐藏轨道并临时使用 0% 暗度，仍遵循故事板开关。
- 右上角齿轮中的「选曲背景暗度」默认 17%，只影响选曲页，范围 0–70%。`user://play-visuals.cfg` 用 `display.dim` 保存游玩暗度，`display.menu_dim` 单独保存选曲暗度。已保存的值继续生效，只有游玩暗度的旧配置沿用该值作为两者的初始值。独立选曲预览不写玩家设置。

## 资源与时钟

1. [PlayFiles](../../src/Library/PlayFiles.cs) 在开局时核对谱面摘要。[PlayAssets](../../src/Library/PlayAssets.cs) 在当前难度目录、当前压缩包成员目录或 [lazer 谱集](../../src/Library/LazerFiles.cs)中找资源。指定脚本优先，其次匹配艺人、曲名和谱师，最后允许目录内唯一的共享脚本。不会合并多个不同谱集的脚本。扫描和音符预览不载入共享脚本或动画帧。
2. [OsuStoryboard](../../src/Import/OsuStoryboard.cs) 先读难度内事件，再读共享脚本，支持变量、引号内逗号、数值或文字图层与锚点、空格、制表符或下划线缩进、精灵、序列动画和采样。[指令解析](../../src/Import/OsuStoryCommands.cs)覆盖淡入淡出、移动和单轴移动、等比和分轴缩放、旋转、颜色、翻转、加色、连续参数及省略末尾目标分量的写法。[指令组](../../src/Import/OsuStoryGroups.cs)按缩进编译循环及触发器。[缓动计算](../../src/Core/Storyboards/StoryEasing.cs)支持 [osu! 脚本](https://github.com/ppy/osu-wiki/blob/master/wiki/Storyboard/Scripting/Commands/en.md) 的 0–34 号曲线和 [osu!framework](https://github.com/ppy/osu-framework/blob/master/osu.Framework/Graphics/Transforms/DefaultEasingFunction.cs) 的 35 号 OutPow10。
3. [Storyboard](../../src/Core/Storyboards/Storyboard.cs) 用[区间索引](../../src/Core/Storyboards/StoryIndex.cs)查询精灵生存期和触发窗口。[StorySequence](../../src/Core/Storyboards/StorySequence.cs) 按属性编译关键帧，循环按周期定位，保留上一轮到下一条指令之间的属性值。动画从最早的变换开始计帧，透明开场不会推迟动画相位。[StoryboardPlayer](../../src/Core/Storyboards/StoryboardPlayer.cs) 按表现时间绘制。[触发状态](../../src/Core/Storyboards/StoryTriggers.cs)接收命中、打击音及血量跨过一半的事件，按信号时间切换 Pass 和 Fail。纯触发精灵仅在生效期间加入绘制。同一对象的同组触发器互相替换，窗口首尾均包含，共用端点时后声明者优先。`HitSound` 省略编号匹配全部，显式 `0` 只匹配继承后的默认编号。重试清除历史。
4. [PlayBridge](../../game/bridge/PlayBridge.cs) 后台[解码素材](../../game/gameplay/StoryboardImages.cs)，主线程在开始播放前上传贴图。[StoryboardCanvas](../../game/gameplay/StoryboardCanvas.cs) 以 480 高度、中心 (320, 240) 布局，根据 `WidescreenStoryboard` 裁剪到 4:3 或 16:9。静态曲绘支持背景事件偏移。Video、Background、Fail、Pass、Foreground 在轨道下方，Overlay 在轨道上方、界面控件下方。相邻同混合模式的指令共用画布项。启用 `UseSkinSprites` 时优先复用当前键数已加载的同名、单张皮肤纹理，旧安装包缺少文件名索引时回退到谱面图片。
5. [WindowsRound](../../game/app/WindowsRound.cs) 注入 [Media Foundation 视频解码器](../../platform/windows/Video/MediaFoundationVideo.cs)，通过 NAudio.Wasapi 的互操作接口调用 [Source Reader](https://learn.microsoft.com/en-us/windows/win32/medfound/processing-media-data-with-the-source-reader)。只选择视频流，按事件偏移同步。[三帧缓冲](../../src/Runtime/Play/VideoFrames.cs)后台解码，[视频视图](../../game/gameplay/StoryboardMovie.cs)仅在出现新帧时更新纹理。重试复用资源，退出时先关闭解码器，再释放临时文件。
6. [视频调度](../../src/Runtime/Play/VideoSequence.cs)按表现时间二分查找片段，使用片段内时间定位。每层保留当前段和下一段的缓冲，后台打开文件，跳转或重试时丢弃旧帧。osu! 的 Video 事件按时间切换，同一时刻优先难度内事件。[BMS 及 BMSON](charts.md#bmson) 的背景、叠加层独立切换，图片和空引用都会结束同层旧视频。重复引用只提取一次，每次进入从片头播放。

7. 视频下的变换与精灵共用谱面时间和触发器，位置相对画面中心。默认保持比例铺满画面，存在 `S` 指令时按原始分辨率缩放。单段 osu! 视频没有指定透明度时默认用 500 ms 淡入淡出，短片最多占各半段，未知时长时只淡入。多段视频按谱面直接切换。
8. [单局会话](../../src/Runtime/Play/PlaySession.cs) 根据最早可见变换、负时间[采样](../../src/Runtime/Play/ChartSoundBank.cs)、音符和 `AudioLeadIn` 预留开场。视觉时间含谱面及显示偏移，采样使用音频时钟，恢复时不重播。视频偏移与未触发的窗口不单独延长开场。结算等待片尾与末次采样，循环按首轮结束时间计算，影院至少保留主音轨时长。故事板最多延长到音轨结束后 3 秒，练习仍以所选区间为准。

## osu! 图像与逐帧对照

- [颜色](../../src/Core/Storyboards/StoryColour.cs)在线性 RGB 空间插值，再转回 sRGB。透明度单独计算。移动、缩放、旋转与淡入淡出在缓动和插值结束后才转为单精度。
- 后台解码时准备[缩小贴图](../../game/gameplay/StoryboardMipmaps.cs)，奇数边长在前三层保留边缘采样。完整 mip 链对普通二维贴图约增加三分之一显存。单张原图的像素限制保持不变。BMS 沿用原有采样方式。
- [材质](../../game/gameplay/StoryboardMaterials.cs)使用 −0.9 级偏移和最多三级缩小。GL 兼容渲染器在有 osu! 精灵的对局中启用窗口的 RGBA8 画布，逐层进行 8 位混合，清理时恢复 `TransparentBg`。该选项会影响同一窗口内的其他绘制。画布对水平边界恰好落在半像素处的精灵按实际视口缩放调整覆盖行。
- Windows Debug、Godot 4.6.3 .NET GL Compatibility、RTX 5070 Ti、2560×1440。使用本地 osu!lazer 2025.1209.0 的解码器、`DrawableStoryboard` 与 osu!framework OpenGL 渲染器，以同一谱面时钟和本地素材对照游戏的故事板画布。无按键、无轨道与 HUD、黑底、无暗化。每段从表内时刻起按 60 FPS 连续取 12 帧，排除左上角 6×6 同步标记，仅比较 RGB。

| 实谱 | 片段起点（ms） | 帧数 | 修复前后 RGB 平均绝对误差（0–255） | 修复后任一通道差超过 8 的像素总数 |
| --- | --- | ---: | ---: | ---: |
| The Last Page [Grand Finale] 4K | 8000、29703、33000、81500、129500 | 60 | 1.292994 → 0.000505 | 91 |
| Nothing but Theory [Antigravity] 4K | 3657、44000、88750 | 36 | 0 → 0 | 0 |
| Monochrome and Vivid [New Palettes] 7K | 63000、97750、126520、261000、419000 | 60 | 0.427995 → 0.004202 | 38 |

156 帧中有 36 帧完全相同。剩余较大的单像素差异集中在旋转细线和粒子边缘，最大单通道差 211。结果仅覆盖这些片段与当前渲染后端，未对照按键触发效果、所有曲目、其他客户端版本、移动端或导出包。

## 范围与验证

- 使用临时 APPDATA 并设置 `NEKO_ISOLATED_ROUND=1` 后，运行 `godot --headless --path game --script ../tests/SongSelect/visuals.gd`。Windows [显示设置短测](../../tests/SongSelect/visuals.gd)覆盖旧配置、搜索、百分比输入、三个入口的同步、取消、重置和写入后重读。移动端交互待实测。
- 一份共享脚本最多 48 MiB。每局最多 10 万个精灵、200 万条属性指令、4096 张图片，单个动画最多 2048 帧。图片支持 PNG、JPEG、WebP 和 BMP，按文件头解码。单图最多 16 MiB、16 Mi 像素，每局最多 128 MiB 编码图片和 64 Mi 像素。每帧最多提交 8192 个精灵，触发队列可暂存 512 个信号，溢出计入 `DroppedSignals`。
- 指令组最多 8 层，每层循环最多 100 万次。支持循环中嵌套循环、触发器内嵌套循环。触发器须直接放在对象下。前导静音按播放速度换算，最多 60 秒。
- 跳过损坏或缺失的可选素材。单段文件最大 512 MiB，每局最多解析 256 个不同路径，合计 1 GiB，解码输出不超过 1920×1080。播放能力取决于 Windows 已安装的解码器。BMS 失误层目前只显示图片。移动端尚未接入视频解码。
- 仓库根目录运行 `dotnet run --project tests/Play -- --storyboard`。可追加少量本地 `.osu`、`.osb` 或曲包路径，抽读每个来源的首个可玩难度。[短测](../../tests/Play/StoryboardChecks.cs)覆盖指令、图层、时间边界、采样、触发器、压缩包、视频定位和重试。[曲库测试](../../tests/Scan/Program.cs)覆盖 stable 摘要及临时 Realm 资源。
- [时序短测](../../tests/Play/StoryboardTimingChecks.cs)随上述命令运行，覆盖嵌套循环、动画相位、触发器分组、视频指令、长开场、变速与片尾。Windows Debug 抽读三张 4K / 7K 实谱，58 个图片引用全部解析，跳过指令数为 0。未逐帧对照全部客户端，未验证移动端与导出包。
- [osu! 视频静音短局](../../tests/SongSelect/storyboard.gd)需隔离 APPDATA，设置 `NEKO_ISOLATED_ROUND=1`，`NEKO_STORY_MOVIE` 指向 320×180、上红下蓝、至少两秒的无声 H.264 MP4。增量构建后运行 Godot .NET，参数为 `--path game --audio-driver Dummy --script <测试脚本绝对路径>`，需要图形输出。Windows 2560×1440 已检查半像素覆盖、奇数尺寸贴图缩小、半透明加色、纵向翻转、偏移、缩放、Overlay、切段与退出清理。另验证影院保留原亮度、65% 暗度下的视频及叠加层像素，以及关闭故事板并设为 100% 暗度后的黑色背景。
- [BMSON 静音短局](../../tests/SongSelect/bmson.gd)使用隔离的 APPDATA、`NEKO_ISOLATED_ROUND=1` 和临时目录 `NEKO_MOVIE_FIXTURES`，目录内放两段一秒以上、宽度分别为 96 与 128 的无声 H.264 文件 `one.mp4` 和 `two.mp4`。测试会写入静音 WAV 和测试谱。Windows Godot .NET 无界面已验证背景按 96 → 128 → 96 切换、叠加层独立关闭和退出释放纹理。
