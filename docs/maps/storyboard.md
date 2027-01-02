# 故事板、BGA 与背景视频

[项目地图](../../MAP.md) · [曲库](library.md) · [格式](charts.md) · [选曲](song-select.md) · [游玩](play.md)

## 如何使用

Windows 进入 PLAY，选择 4K 或 7K 的 osu!mania 难度。直接拖入 `.osu`、`.osz` 或同目录的 `.osb` 均可。拖入 `.osb` 会列出同目录下文件名对应的难度，未找到同名难度时列出同目录的 `.osu`。脚本本身没有音符和主音轨。

在首页或选曲页按 **Ctrl+O → 显示**，或在选曲页点右上角齿轮左侧的滑杆按钮，关闭面板自动保存。这两个入口共用[显示偏好](../../game/app/play_visuals.gd)，下一次开局生效。游玩中按 **Esc** 可在[暂停页](play.md#暂停与准备时间)修改同一份游玩背景暗度，本局继续时生效。

- 「背景视频」和「故事板」默认都开。想只看视频时关掉「故事板」。想保留动画并跳过视频解码时关掉「背景视频」。两者都关仍保留静态曲绘、打击音和时间轴采样。旧配置的故事板开关作为两个开关的初始值，之后分别保存为 `display.storyboard` 和 `display.video`。
- osu!mania 优先按 `Video` 或 `1` 事件的时间和偏移播放。没有这类事件时，使用 `Background` 或 `0` 指向的视频，最后才尝试 Windows 上谱面明确指定的 MP4 主音轨。音画同文件时只解包一次。Quaver、Malody、SM / SSC 的单张背景字段直接指向视频时从音轨零点播放。视频不额外混入声音。
- BMS、PMS 和 BMSON 的 BGA 图片及 GIF 跟随「故事板」，视频层跟随「背景视频」。
- 「游玩背景暗度」默认 70%，每次调节 1%。0% 保持原亮度，100% 背景全黑。暗度作用于静态曲绘、视频和故事板，轨道、音符与 HUD 保持原亮度。**F1 → 影院** 隐藏轨道并临时使用 0% 暗度，仍遵循这两个开关。
- [内置音符皮肤](skins.md#内置音符皮肤)的轨道保持纯黑，关闭轨道背景模糊。其他皮肤在静态曲绘、视频、故事板或全屏 BGA 铺在轨道下方时，[轨道区域](../../game/gameplay/hud/PlayArea.cs)自动显示[柔化压暗的背景](../../game/gameplay/lane_blur.gdshader)，保留皮肤底色的 22% 不透明度。范围跟随轨道移动和缩放，两侧画面、音符、判定线和 Overlay 不参与模糊。[曲绘](../../game/pages/play/play.gd)加载完成后即可启用，无需开启视频或故事板。仅有菜单壁纸、侧窗 BGA、影院或暗度 100% 时关闭效果。
- 暗度为 100% 时，[画布](../../game/gameplay/StoryboardCanvas.cs)跳过精灵绘制、视频帧上传和 BGA 合成。开局仍准备素材，有触发事件的谱面继续按显示时间处理已发布的事件。暂停时调亮，继续游玩即可恢复画面。
- 选曲页滑杆按钮中的「选曲背景暗度」默认 17%，只影响选曲页，范围 0–70%。`user://play-visuals.cfg` 用 `display.dim` 保存游玩暗度，`display.menu_dim` 单独保存选曲暗度。已保存的值继续生效，只有游玩暗度的旧配置沿用该值作为两者的初始值。独立选曲预览不写玩家设置。

## 选曲筛选

在本机选曲列表点星级条右侧的[筛选](song-select.md#打开与操作)，直接勾选「故事板」或「背景视频」。勾选时保留搜索框原文，点「全部」清除四项筛选。按 **F3** 或点搜索框右侧的省略号也可设置故事板和视频，选「无」会在搜索框加入排除条件。筛到零结果时仍可修改。显示开关不影响搜索。

- `storyboard=yes` 或 `sb=yes` 匹配当前难度的 osu! 精灵或序列动画，含内嵌事件和匹配的共享 `.osb`。只含静态背景、视频、采样、空脚本或 BGA 的难度不算故事板。只检查脚本，缺少贴图仍可能命中。
- `video=yes storyboard=no` 只找有视频且没有故事板的难度。视频按引用、相对路径、文件存在与大小判断，不预解码，实际能否播放取决于平台和编码。两个字段均接受 `yes/no`、`true/false` 和 `1/0`，也可输入 `has:storyboard` 或 `has:video`。
- [后台查询](../../src/Library/Selection/RatedSongQuery.cs)先用文字、键数等条件缩小范围，再由 [SongVisuals](../../src/Library/Selection/SongVisuals.cs)按需读取，首次筛大库会分批返回。只在当前曲库索引内缓存每个难度的结果。更换谱包内素材后重新扫描可刷新结果。

## BMS 与 BMSON 的 BGA

将谱面和素材放在原目录或同一曲包，拖入 PLAY 开局即可。默认 [ORBIT](skins.md#bms-与-bmson) 在轨道旁显示 BGA。切换皮肤时跟随各自的舞台区域。想只看动画可在选曲按 **F1 → 影院**。缺少画面时先检查「故事板」和「背景视频」、游玩背景暗度和谱包内的相对路径。

- [经典 BMS](../../src/Import/BmsBga.cs) 从下至上绘制 `#VIDEOFILE` 循环底片、04 主画面、07 与 0A 叠加层、A5 按键动画、06 失误层。[VIDEOFILE 播放](../../src/Core/Storyboards/BgaPlayback.cs)以解码首帧的时长换算 `#VIDEOf/s` 指定帧率和 `#VIDEODLY` 起始帧。没有 VIDEOFILE 时，`#MOVIE` 从头播放并停在末帧，优先于 04 静图，遇到 04 视频交给新片段。05 引用 `#SEEKxx`，按毫秒定位当前主视频，没有主视频时定位底片。各层可独立切换图片和视频。07、0A 默认将纯黑变为透明，有 VIDEOFILE 时主画面也抠黑。支持 EXBMP、0B–0E 透明度和 ARGB 的 A1–A4 通道。改透明度不重启影片。`#VIDEOCOLORS` 可取 8、15、16、24、32，默认 16。8 位用 RGB332 近似，15 和 16 位分别用 RGB555 与 RGB565，24 和 32 位保留解码颜色。
- [SWBGA](../../src/Import/BmsKeyAnimations.cs) 由 A5 通道给指定的按键或盘轨绑定图片序列，支持帧时长、总时长、循环、透明度和色键。时长为 0 时松开结束，后按下的已绑定键优先。序列中的 00 指向 BMP00。[动画游标](../../src/Core/Storyboards/BgaKeyAnimation.cs)使用实打与回放共用的按键事件，跟随镜像、乱序和跳转。
- `#BGAxx` 的四个源坐标是左上角与右下角，`#@BGAxx` 用起点和宽高。最后两个参数是 256×256 画布上的目标位置。[合成器](../../game/gameplay/BgaRenderer.cs)同步裁掉源图与目标越界部分，复用原图集。没有裁切指令的素材保持宽高比，居中放入舞台。参见 [BMS 指令说明](https://hitkey.nekokan.dyndns.info/cmds.htm)。
- [aerial](skins.md#bms-与-bmson) 的悬浮 BGA 随底片、主画面或替换式失误画面调整衬底尺寸，保留原比例和完整画面。叠加层沿用底层画布。图集裁切仍以整个 256×256 画布定位。谱面指定的黑场、素材中已有的黑边、固定显示器和影院布局保持原样。
- [BMSON](../../src/Import/BmsonBga.cs) 支持新版和旧版字段名、编号 0、同位置最后一条事件、背景、叠加及失误视频。按 [BMSON 规范](https://bmson-spec.readthedocs.io/en/master/doc/index.html#bga-bga)保留图片透明通道，黑色本身不透明。
- [切换列表](../../src/Import/BmsImages.cs)按层编译。[BGA 时间轴](../../src/Core/Storyboards/BgaTimeline.cs)按表现时间二分选取各层，使用与音符一致的变速和停拍结果。BMS 默认使用 `#BMP00`，06 改写之后的失误画面。失误时按实际判定时刻选图或从片头播放视频，持续 350 ms，连续失误重新计时。POORBGA 取 0 时替换、1 时叠加、2 时禁用。回放跳转会重建触发状态，重试会清空。
- [资源解析](../../src/Import/BgaMedia.cs)先查原路径。图片和视频可在各自类别中找同名替代文件，省略后缀时先查图片。只读谱面所在目录以内的资源，支持[日文旧 ZIP](library.md#曲包与自动同步)和一层嵌套。两个开关均关闭或只扫描音符时跳过 BGA。支持 PNG、BMP、JPEG、WebP 和 [GIF](../../src/Import/Gif/BgaGif.cs)，单张不超过 16 MiB 与 16 Mi 像素，合计不超过 128 MiB 与 64 Mi 像素。按 [GIF89a](https://www.w3.org/Graphics/GIF/spec-gif89a.txt) 处理透明、局部色表、交错、帧延时和处置方式，支持有限或无限循环。[纹理表](../../game/gameplay/BgaTextures.cs)按触发时刻选帧。单个动图超过 1024 帧或剩余像素预算时保留首帧。

## 资源与时钟

1. [PlayFiles](../../src/Library/PlayFiles.cs) 在开局时核对谱面摘要。[PlayAssets](../../src/Library/PlayAssets.cs) 在当前难度目录、当前压缩包成员目录或 [lazer 谱集](../../src/Library/LazerFiles.cs)中找资源。指定脚本优先，其次匹配艺人、曲名和谱师，最后允许目录内唯一的共享脚本。不会合并多个不同谱集的脚本。扫描和音符预览不载入共享脚本或动画帧。
2. [OsuStoryboard](../../src/Import/OsuStoryboard.cs) 先读难度内事件，再读共享脚本，支持变量、引号内逗号、数值或文字图层与锚点、空格、制表符或下划线缩进、精灵、序列动画和采样。[指令解析](../../src/Import/OsuStoryCommands.cs)覆盖淡入淡出、移动和单轴移动、等比和分轴缩放、旋转、颜色、翻转、加色、连续参数及省略末尾目标分量的写法。[指令组](../../src/Import/OsuStoryGroups.cs)按缩进编译循环及触发器。[缓动计算](../../src/Core/Storyboards/StoryEasing.cs)支持 [osu! 脚本](https://github.com/ppy/osu-wiki/blob/master/wiki/Storyboard/Scripting/Commands/en.md) 的 0–34 号曲线和 [osu!framework](https://github.com/ppy/osu-framework/blob/master/osu.Framework/Graphics/Transforms/DefaultEasingFunction.cs) 的 35 号 OutPow10。
3. [Storyboard](../../src/Core/Storyboards/Storyboard.cs) 用[区间索引](../../src/Core/Storyboards/StoryIndex.cs)查询精灵生存期和触发窗口。[StorySequence](../../src/Core/Storyboards/StorySequence.cs) 按属性编译关键帧，循环按周期定位，保留上一轮到下一条指令之间的属性值。动画从最早的变换开始计帧，透明开场不会推迟动画相位。[StoryboardPlayer](../../src/Core/Storyboards/StoryboardPlayer.cs) 按表现时间绘制。[触发状态](../../src/Core/Storyboards/StoryTriggers.cs)接收命中、打击音及血量跨过一半的事件，按信号时间切换 Pass 和 Fail。纯触发精灵仅在生效期间加入绘制。同一对象的同组触发器互相替换，窗口首尾均包含，共用端点时后声明者优先。`HitSound` 省略编号匹配全部，显式 `0` 只匹配继承后的默认编号。重试清除历史。
4. [PlayBridge](../../game/bridge/PlayBridge.cs) 后台[解码素材](../../game/gameplay/StoryboardImages.cs)，主线程在开始播放前上传贴图。[StoryboardCanvas](../../game/gameplay/StoryboardCanvas.cs) 以 480 高度、中心 (320, 240) 布局，根据 `WidescreenStoryboard` 裁剪到 4:3 或 16:9。静态曲绘支持背景事件偏移。Video、Background、Fail、Pass、Foreground 在轨道下方，Overlay 在轨道上方、界面控件下方。相邻同混合模式的指令共用画布项。启用 `UseSkinSprites` 时优先复用当前键数已加载的同名、单张皮肤纹理，旧安装包缺少文件名索引时回退到谱面图片。
5. [WindowsRound](../../game/app/WindowsRound.cs) 注入 [Media Foundation 视频解码器](../../platform/windows/Video/MediaFoundationVideo.cs)，通过 NAudio.Wasapi 的互操作接口调用 [Source Reader](https://learn.microsoft.com/en-us/windows/win32/medfound/processing-media-data-with-the-source-reader)。对于无法打开的 MPEG-1 文件，尝试用 [DirectShow](../../platform/windows/Video/MpegVideo.cs) 连接系统分离器、[视频解码器](https://learn.microsoft.com/en-us/windows/win32/directshow/mpeg-1-video-decoder-filter)与[帧缓冲回调](../../platform/windows/Video/MpegSamples.cs)。两条路径都只选择视频流，按事件偏移同步。[三帧缓冲](../../src/Runtime/Play/VideoFrames.cs)后台解码，[视频视图](../../game/gameplay/StoryboardMovie.cs)仅在出现新帧时更新纹理。重试复用资源，退出时先关闭解码器，再释放临时文件。
6. [视频调度](../../src/Runtime/Play/VideoSequence.cs)按表现时间二分查找片段，使用片段内时间定位。[各视频层](../../src/Runtime/Play/VideoTracks.cs)分别保留当前段和下一段的缓冲，后台打开文件，跳转或重试时丢弃旧帧。osu! 的 Video 事件按时间切换，同一时刻优先难度内事件。[BMS 及 BMSON](charts.md#bmson) 的背景、叠加层和失误层独立切换，图片和空引用都会结束同层旧视频。重复引用只提取一次，每次进入从片头播放。

7. 视频下的变换与精灵共用谱面时间和触发器，位置相对画面中心。默认保持比例铺满画面，存在 `S` 指令时按原始分辨率缩放。单段 osu! 视频没有指定透明度时默认用 500 ms 淡入淡出，短片最多占各半段，未知时长时只淡入。多段视频按谱面直接切换。
8. [单局会话](../../src/Runtime/Play/PlaySession.cs) 根据最早可见变换、负时间[采样](../../src/Runtime/Play/ChartSoundBank.cs)、音符和 `AudioLeadIn` 预留开场。视觉时间含谱面及显示偏移，采样使用音频时钟，恢复时不重播。视频偏移与未触发的窗口不单独延长开场。影院模式保留主音轨和片尾，循环按首轮结束时间计算，故事板和末次采样最多延长到音轨结束后 3 秒。普通游玩和练习见[结算时机](play.md#重试与结算)。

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

- Windows、Ryzen 9 9950X3D、RTX 5070 Ti、Godot 4.6.3 .NET GL Compatibility、Debug，3840×2160 全屏不限帧。用带 36 个全屏半透明精灵的 4K 合成谱在 100% 暗度下静音练习，优化前后各采样约 0.62 秒。平均帧率从 473 提高到 1234 FPS，主循环帧间隔 P95 / P99 从 3.77 / 4.83 ms 降至 1.09 / 1.43 ms。仅反映这组遮挡负载。Windows 2K 另验证暂停调暗后恢复视频、故事板以及 BGA 多层的隐藏和恢复，移动端待测。
- 使用临时 APPDATA 并设置 `NEKO_ISOLATED_ROUND=1` 后，运行 `godot --headless --path game --script ../tests/SongSelect/visuals.gd`。Windows [显示设置短测](../../tests/SongSelect/visuals.gd)覆盖旧配置、搜索、百分比输入、三个入口的同步、取消、重置和写入后重读。移动端交互待实测。
- 在同样的隔离环境下将 `LOCALAPPDATA` 也指向临时目录，运行 `godot --path game --audio-driver Dummy --script ../tests/SongSelect/visual_filters.gd`。Windows 2560×1440 已验证 [F3 筛选](../../tests/SongSelect/visual_filters.gd)、组合条件、空结果恢复和保留带空格的搜索词。[离线筛选用例](../../tests/Play/VisualFilterChecks.cs)随 `--storyboard` 运行。真实大曲库、移动端尚未验证。
- 一份共享脚本最多 48 MiB。每局最多 10 万个精灵、200 万条属性指令、4096 张图片，单个动画最多 2048 帧。图片支持 PNG、JPEG、WebP 和 BMP，按文件头解码。单图最多 16 MiB、16 Mi 像素，每局最多 128 MiB 编码图片和 64 Mi 像素。每帧最多提交 8192 个精灵，触发队列可暂存 512 个信号，溢出计入 `DroppedSignals`。
- 指令组最多 8 层，每层循环最多 100 万次。支持循环中嵌套循环、触发器内嵌套循环。触发器须直接放在对象下。前导静音按播放速度换算，最多 60 秒。
- 跳过损坏或缺失的可选素材。单段文件最大 512 MiB，每局最多解析 256 个不同路径，合计 1 GiB，解码输出不超过 1920×1080。Windows 格式支持取决于已安装的解码器。[Android 和 iOS](platforms.md) 使用系统视频接口，并为 MPEG-1 提供独立路径。移动端输出上限 1280×720。
- 仓库根目录运行 `dotnet run --project tests/Play -- --storyboard`。可追加少量本地 `.osu`、`.osb` 或曲包路径，抽读每个来源的首个可玩难度。[短测](../../tests/Play/StoryboardChecks.cs)覆盖指令、图层、时间边界、采样、触发器、压缩包、视频定位和重试。[曲库测试](../../tests/Scan/Program.cs)覆盖 stable 摘要及临时 Realm 资源。
- [时序短测](../../tests/Play/StoryboardTimingChecks.cs)随上述命令运行，覆盖嵌套循环、动画相位、触发器分组、视频指令、长开场、变速与片尾。Windows Debug 抽读三张 4K / 7K 实谱，58 个图片引用全部解析，跳过指令数为 0。未逐帧对照全部客户端，未验证移动端与导出包。
- [osu! 视频静音短局](../../tests/SongSelect/storyboard.gd)需隔离 APPDATA，设置 `NEKO_ISOLATED_ROUND=1`，`NEKO_STORY_MOVIE` 指向 320×180、上红下蓝、至少两秒的无声 H.264 MP4。增量构建后运行 Godot .NET，参数为 `--path game --audio-driver Dummy --script <测试脚本绝对路径>`，需要图形输出。Windows 2560×1440 已检查半像素覆盖、奇数尺寸贴图缩小、半透明加色、纵向翻转、偏移、缩放、Overlay、切段与退出清理。另验证影院原亮度、65% 暗度下两层同时显示、35% 暗度下分别单独显示视频或故事板，以及两者关闭时的全黑背景。
- 同一视频短测在 Windows 2K 默认 4K 轨道上检查了红蓝视频下的纯黑底色、两侧画面、曲绘延迟加载与移除、影院和暂停调暗后的关闭与恢复。自定义皮肤和移动端的模糊效果待验证。
- [BMSON 静音短局](../../tests/SongSelect/bmson.gd)使用隔离的 APPDATA、`NEKO_ISOLATED_ROUND=1` 和临时目录 `NEKO_MOVIE_FIXTURES`，目录内放两段一秒以上、宽度分别为 96 与 128 的无声 H.264 文件 `one.mp4` 和 `two.mp4`。测试会写入静音 WAV 和测试谱。Windows Godot .NET 无界面已验证背景按 96 → 128 → 96 切换、叠加层独立关闭和退出释放纹理。
- [BGA 规则与资源短测](../../tests/Play/BgaChecks.cs)随 `dotnet run --project tests/Play -- --bms` 运行，连同 [SWBGA](../../tests/Play/KeyAnimationChecks.cs) 和 [GIF](../../tests/Play/BgaGifChecks.cs) 覆盖裁切、时钟、失误重触发、回放跳转、同名替代和临时文件清理。[BMS 像素短测](../../tests/SongSelect/bga.gd)沿用上面的隔离环境和红蓝无声视频。Windows 2560×1440 下 H.264 MP4 与 MPEG-1 MPG 均通过裁切叠加、抠黑、半透明、失误视频方向与遮挡、恢复底图、04 切换至视频后继续叠加 07 图片、GIF 换帧、触控触发和释放、退出释放检查。 设置 `NEKO_DECK_THEME=aerial` 可在同一脚本检查方形图集、宽屏视频与 GIF 之间切换时衬底是否贴合。
