# 轨道皮肤和投皮

[返回项目地图](../../MAP.md) · [游玩](play.md) · [界面](ui.md)

## Windows 使用

双击[启动游戏](../../启动游戏.bat)，首页按 O → 外观 → 轨道皮肤。可直接把皮肤目录、`.osk`、`.qs`、`.zip` 或 `.smzip` [拖进首页或选曲页](library.md#拖拽导入)。单个皮肤可选择配置，多份皮肤一起拖入时批量导入全部配置，跳过重复项，保留当前选择。纯 GDScript 首页预览没有该入口。旧版安装的皮肤仍能使用，需要重新导入原包才能补齐旧版未保存的界面和挡板素材。

- Windows 点击「导入本机皮肤」会保留当前 4K / 7K 选择。[本机发现](../../src/Library/LocalSkinLocations.cs)检查常用 Quaver 安装的 Skins、常见 Steam 库的 Quaver 创意工坊目录、桌面与下载目录的 `.qs`，以及 Etterna 的 NoteSkins。非标准安装位置可手动导入。
- [osu! 位置发现](../../src/Library/OsuSkinLocations.cs)只在点击后探测本地固定盘根目录、用户目录和应用数据目录下的常用 osu! 安装位置，读取 stable 的 Skins、导出和下载包、lazer 与 Ez2Lazer 的自定义皮肤。也检查桌面、下载目录、OneDrive 根目录及其「音游」目录中的本地 .osk 和 Skins.zip。其他位置请手动导入。不会递归搜索整盘或 Songs。
- [批量导入](../../src/Library/Skins/SkinBatch.cs)按已打包的配置、图片和声音条目名称、长度与 CRC32 去重。同名不同内容分别保留，列表为重名项加序号。单项失败会继续处理其余项，悬停结果可看错误。原包更新后可再次导入，旧版副本可自行移除。
- Quaver 可选 `.qs`、ZIP、`skin.ini`、`skin.yml` 或皮肤文件夹。同目录的 INI 与 V2 配置合并。只有 V2 菜单时可配合 4K / 7K 内置音符使用。Etterna 可选单套目录、`metrics.ini`、`NoteSkin.lua`、整个 `NoteSkins` 目录或 ZIP / SMZIP。需要继承其他皮肤时请选择包含它们的上级目录或合集。配置文件按所在目录读取。同一 NoteSkin 的多个标志文件合并为一项。
- [设置和暂停列表](../../game/pages/skins/skin_list.gd)在名称前显示来源，如 `[Etterna]  Pulse`、`[Quaver]  Pulse`。同一来源的重名项才加序号，按安装 ID 切换。已安装皮肤沿用包内格式标记，补充新贴图或继承关系需重新导入。
- 手动导入 osu!stable 可选单个皮肤，也可选整个 `Skins` 目录或 ZIP 合集。在列表中选中所需皮肤或配置，双击或按「导入所选项」。每次只安装选中项，取消不会修改当前选择。根目录默认配置排在同目录备用配置前。支持子目录中的替换版 `skin.ini`、与主配置并列的 `skin*.ini`、`4k.ini`、`7k.ini`，无段头的键数配置只替换轨道并沿用主界面的字体与配色。不会改动玩家键位。
- osu!lazer 和 Ez2Lazer 在**轨道皮肤面板内**选择或拖入与 `files` 目录同级的 `.realm`，选择自定义皮肤，若有多份配置再选预设。也可选库目录，优先打开 `client.realm`，没有时匹配唯一的 `client_*.realm`。首页直接拖入 `client.realm` 是曲库入口。[Windows 皮肤库读取](../../src/Library/LazerSkins.cs)复用曲库的动态只读 Realm 和哈希文件定位，跳过待删除项与无文件的内置项。选择按 ID 解析，只读取选中皮肤的文件索引，导入后不依赖原库。只转换包内兼容的传统皮肤资源，未还原 lazer 编辑器自定义布局。
- 4K / 7K 分别记住选择。导入后在当前键数启用，若仅支持另一种键数则自动切换。列表只显示支持当前键数的皮肤。选择内置项可恢复默认。移除会清除该副本在两种键数下的选择，保留原文件。
- 投皮保留原图透明区域。额外截尾默认为 0，按当前列宽的 0 至 2 倍调节，两种键数共用。只移动长条视觉尾端，最多移动至头部。不会更改谱面时间、按键状态、判定窗或松键时机。
- 动态预览使用循环示例。正式开局按谱面键数载入，皮肤损坏时回到内置绘制。暂停、重试复用，返回选曲或关闭预览时释放纹理。
- [界面与挡板](../../game/pages/skins/display.tscn)按 4K、7K 分别保存上下遮挡百分比、挡板贴图、强制居中和使用内置界面。上下合计最多 90%。原皮肤如有 `lane cover/样式/mania-key*.png`，可在下拉框替换按键图。「隐藏舞台挡板」只移除舞台上、下覆盖图，保留手动遮挡、按键与 HUD。切换皮肤时恢复该皮肤默认贴图。轨道预览聚焦中央，全景按 16:9 展示位置，还能查看暂停、结算和失败原图。
- 首页和选曲使用上次在面板浏览的键数所选的皮肤。开局、暂停和结算跟随谱面键数。勾选「使用内置界面」保留音符、按键和挡板，恢复游戏菜单、侧边和 HUD。
- 「关闭皮肤打击音」单独按键数保存。皮肤打击音跟随游戏音量，之前安装的皮肤需要从原包重新导入才能包含声音。

## BMS 与 BMSON

[BMS 和 BMSON 谱面](charts.md#bms)默认使用内置的 `[BMS]  aerial`。暂停 → 切换皮肤可选 GenericTheme 或 YOKKO Neko。按[实际轨道数](../../src/Core/Play/BmsLayout.cs)分为 4 轨、7 轨和其他布局三组，[分别保存](../../src/Runtime/Skins/BmsSkinSelection.cs)，不改普通 4K / 7K 的皮肤选择。前两组还可选已安装的对应键数皮肤，沿用该键数的遮挡、居中与内置界面设置。回放时沿用已选皮肤。

- [aerial](../../src/Library/Skins/Aerial/Aerial.cs)使用 [McEndu 的 beatoraja 皮肤](https://github.com/mcendu/aerial)的音符与光束图集。原 PNG、SVG 源文件、[署名与许可](../../src/Library/Skins/Aerial/NOTICE.txt)随程序集提供，图集及其改编遵循 GPL-3.0-or-later。[居中舞台](../../game/gameplay/skins/AerialStage.cs)用白、粉两种键和外侧亮粉宽盘，下方显示歌曲进度，启用血量时另显示血条。
- aerial 的[局内界面](../../game/gameplay/skins/AerialHud.cs)在右上显示分数与准确率，隐藏曲目信息、流速、快捷键提示与暂停按钮。按 Esc 或触屏点分数暂停，仍可用快捷键或暂停菜单调速。曲绘铺满背景，沿用[游玩背景暗度](storyboard.md#如何使用)。空间足够时 [BGA](../../game/gameplay/StoryboardCanvas.cs) 单独显示在轨道右侧。
- [GenericTheme](../../src/Library/Skins/GenericTheme/GenericTheme.cs)使用 [Shimi9999 的 beatoraja 游玩皮肤](https://github.com/Shimi9999/GenericTheme)的八张图集。[署名、许可和改动说明](../../src/Library/Skins/GenericTheme/NOTICE.txt)随图片嵌入程序集。图片与视觉改编按 CC BY-SA 3.0 提供。[舞台](../../game/gameplay/skins/BmsStage.cs)使用白键、蓝键和外侧宽盘，BMS 判定使用原图集。单侧右方留出曲绘和 BGA 区域，双侧或强制居中时背景铺满画面。

两套皮肤都在开局时按谱面布局[后台准备图集](../../src/Library/Skins/BmsAtlas.cs)，不附带打击音，不执行 Lua，也不提供通用 beatoraja 皮肤导入。离开或切换时恢复控件和背景布局。Windows 已验证 2K 单双侧静音短局、图片 BGA、模拟触摸和暂停换肤。aerial 的视频 BGA、实体盘控及移动真机尚未验证。

## 暂停时切换皮肤

游玩暂停后打开[切换皮肤](../../game/pages/play/pause/skin_picker.tscn)，可选内置或已安装且支持当前键数的皮肤。点「应用皮肤」、双击或按 Enter 确认，Esc 放弃。应用后仍停在原位置，继续和重试由玩家决定。回放保留速度入口。

[PauseSkins](../../game/bridge/PauseSkins.cs)通过 PlayBridge 在暂停期间串行请求[皮肤会话](../../src/Runtime/Skins/SkinSession.cs)，按谱面键数保存选择，保留另一键数和菜单上次浏览的模式。换肤时更新轨道、界面、故事板引用和音效，保留谱面采样进度。Windows 已用隔离配置和静音短局验证 4K 切换、恢复内置、取消和续玩。7K 模式隔离有自动测试，移动端和真实音频未验证。

## 导入和存储

1. [Windows 装配](../../game/app/windows.gd)连接[皮肤面板](../../game/pages/skins/skins.tscn)与[游玩页](../../game/pages/play/play.gd)。[SkinLibrary](../../game/app/SkinLibrary.cs)注入存储和 Godot CPU 图片解码器。[SkinBridge](../../game/bridge/SkinBridge.cs)串行提交后台任务，[SkinSession](../../src/Runtime/Skins/SkinSession.cs)管理选择和加载。
2. [SkinSource](../../src/Import/Skins/SkinSource.cs)按名称索引文件，忽略大小写，拒绝越界路径，不按压缩包文件名落盘。ZIP 最多 1 GiB，OSK、QS、SMZIP 最多 512 MiB，索引上限 20,000 项。未标编码且含无效 UTF-8 的包会重试 GBK。只接受索引中列出的配置，按所属皮肤隔离同级目录。[配置发现](../../src/Import/Skins/SkinConfigurations.cs)区分三种格式，各解析器输出同一个[皮肤模型](../../src/Core/Skins/SkinDefinition.cs)。[SkinStore](../../src/Library/Skins/SkinStore.cs)在 `user://skins/` 按 GUID 写入独立的 `.skin` 包，保存配置、引用图片及支持的音效。选择记录为 `selection.json`。菜单和单一键数的局内纹理各限 128 MiB。osu!mania 超出预算时重试标清图，单张图片上限 16 兆像素、宽度 32768，支持 PNG、JPEG、WebP 与部分伪装成 PNG 的[无压缩 TIFF](../../src/Library/Skins/LegacyTiff.cs)。需要单张纹理的超大菜单和暂停、结算背景由 Godot 解码器在后台按比例缩至长边 4096，保留轨道、投皮和分数图的原始尺寸。
3. [PlayBridge](../../game/bridge/PlayBridge.cs)在音频启动前完成准备。[SkinTextures](../../game/gameplay/skins/SkinTextures.cs)将长图和宽图分成最大 4096 × 4096 的纹理。[SkinField](../../game/gameplay/skins/SkinField.cs)按可见范围绘制，供[预览](../../game/pages/skins/SkinPreview.cs)和[局内](../../game/gameplay/PlayField.cs)共用。触点按列位置映射，键盘和判定仍走原有输入路径。

## 兼容范围

- [osu!mania](../../src/Import/Skins/ManiaSkin.cs)读取重复的 Mania 段、高清图、序列帧、列宽与间距、颜色、上下翻转、按键、长条、舞台和灯光。按 [skin.ini](https://osu.ppy.sh/wiki/en/Skinning/skin.ini) 处理 ColumnStart、ColumnRight、ComboPosition 和 ScorePosition。按 [舞台资源规则](https://osu.ppy.sh/wiki/en/Skinning/osu!mania)在音符上方绘制原尺寸 StageBottom。osu!mania 按六档读取 Hit300g、Hit300、Hit200、Hit100、Hit50、Hit0。Neko 沿用四档映射，缺图或其他预设显示本局判定名。
- 先匹配配置路径和标准文件名，再查预设同目录、相邻长条目录和同键数常用目录。备用配置缺图时可借用主配置同键数的对应音符。7K 缺单键时也会查找按键目录中成套的 1H、2H、3H 长条头，同键数 notes 目录缺长条主体时可共用第一种主体。仍缺单键或长条主体时提示并补用内置图形。没有 Mania 段和轨道资源但有通用界面图的 osu! 皮肤可配合两种内置轨道使用。已有专用键数的皮肤不会强行生成另一键数。[谱面时间点](../../src/Core/Play/ChartTiming.cs)区分拍号、小节起点和继承变速，支持隐藏首条小节线。
- [界面模型](../../src/Core/Skins/SkinInterface.cs)和[数字绘制](../../game/gameplay/skins/SkinDigits.cs)处理分数、准确率、连击的前缀与字距。scorebar-bg 可作为覆盖层，scorebar-colour 和危险标记跟随本局血量，未开启血量判定时保持满值。歌曲进度单独绘制。判定与按键特效从命中时刻播放，每百连击触发首张连击插图。首页背景、选曲卡片和文字色、[暂停、结算和失败](../../game/pages/play/skin_overlay.gd)背景、标题和按钮图使用现有布局。[判定规则](judgement.md)由本局设置决定，皮肤只改变表现，未覆盖完整 stable 页面和所有动画。
- [皮肤音效](../../src/Library/Skins/SkinSounds.cs)收录 normal、soft、drum 的 hitnormal、hitwhistle、hitfinish、hitclap、sliderslide 和 sliderwhistle，另含 combobreak 和菜单采样。WAV、OGG、MP3 单个限 4 MiB，合计限 16 MiB。旧包需重新导入以收录新素材。[运行时](../../src/Runtime/Skins/SkinSoundBank.cs)根据采样组、音量和 LayeredHitSounds 触发单键与长条头。长条循环音跟随持有、抬键、暂停和续按，断掉至少 20 连击时触发断连音。[菜单音](../../src/Runtime/Skins/MenuSoundBank.cs)在首页与选曲按需加载。谱面自带采样见[格式地图](charts.md)。
- [Quaver](../../src/Import/Skins/QuaverSkin.cs)对照 [SkinKeys](https://github.com/Quaver/Quaver/blob/develop/Quaver.Shared/Skinning/SkinKeys.cs) 处理 4K / 7K、SharedK 回退、列宽和间距、按键位置、旋转、长条头身尾、地雷、列光和命中特效。[图片索引](../../src/Import/Skins/QuaverArt.cs)支持按拍色拆图和 `@行x列` 图集。[按键定位](../../game/gameplay/skins/ReceptorField.cs)按未按下的贴图比例计算显示位置。支持舞台、手动挡板贴图、数字、血条、判定图、暂停图、首张启用的背景和部分 SFX。六档判定图用于 Quaver 规则，Neko 使用对应四档。缺图沿用本游戏的回退绘制。未复现客户端默认资源、全部 HUD 坐标或独立列判定动画。
- [Etterna](../../src/Import/Skins/EtternaSkin.cs)按 [NoteSkins 目录约定](https://github.com/etternagame/etterna/blob/master/NoteSkins/instructions.txt)识别 dance 4K 与 kb7、部分 beat 7K。[同包继承](../../src/Import/Skins/EtternaLayers.cs)解析同级 FallbackNoteSkin、default 和 common/common，最多 12 层，遇到循环停止。[元素查找](../../src/Import/Skins/EtternaResources.cs)读取方向贴图、重定向、图集、静态 Lua 表与部分 GetPath 字面量。支持常用 metrics 偏移、地雷、抬键、连打长条与按拍色行播放的动画。[音符导入](../../src/Import/ChartBody.cs)预计算九档节拍颜色，较短的图集沿用最后一档。支持同包 Themes 下部分静态 ScreenSelectMusic、ScreenGameplay lane cover、ScreenPause、ScreenEvaluation 素材。[动画解析](../../src/Import/Skins/EtternaAnimation.cs)支持 .sprite 的 Frame / Delay 序列、Lua 字面量帧表和 Sprite.LinearFrames，按[图集时间](../../src/Core/Skins/AtlasAnimation.cs)选帧，单段最多 256 帧。缺失部分音符时会提示并补用内置图形。

### 动态皮肤与菜单

- [Quaver V2 读取](../../src/Import/Skins/QuaverMenus.cs)按 [SkinStoreV2](https://github.com/Quaver/Quaver/blob/develop/Quaver.Shared/Skinning/V2/SkinStoreV2.cs) 定位 `skin.yml`，读取 Metadata、Shared 的品牌色、导航图标、播放器样式和 Screens 的分页面配置。支持图片、纯色、线性或径向渐变及谱面背景亮度。[布局解析](../../src/Import/Skins/QuaverPages.cs)限制尺寸和间距，[菜单贴图](../../game/gameplay/skins/MenuArtwork.cs)随皮肤切换分发配置。重新导入旧包后启用，切回默认皮肤时还原。
  - [首页](../../game/pages/home/quaver_layout.gd)按 Main 调整居中 Logo、留白、按钮行高、间距、选中指示和四列换两列的宽度阈值。保留本游戏的入口、键盘导航和触控操作。
  - [选曲](../../game/pages/song_select/quaver_layout.gd)按 Selection 分配左右栏比例和筛选区，虚拟列表支持行高、间距、横幅开关、曲名与艺术家字号、难度配色和圆角。
  - [设置](../../game/pages/settings/quaver_sidebar.gd)按 Options 调整窗口与分类侧栏，空间不足时使用原抽屉。Results 使用本游戏结算布局，可更改背景和标题颜色、字号。未覆盖新闻、联机大厅、字体文件、粒子或 YAML 外部引用。
- [Etterna Lua](../../src/Import/Skins/NoteSkinLua.cs)在导入线程用 MoonSharp 2.0.0 执行受限的 NoteSkin 加载器和元素脚本。支持 `Var`、`NOTESKIN:GetPath`、`GetMetricA`、`LoadActor`、`Def.ActorFrame`、`Def.Sprite`、`Def.Quad`、`Def.Model` 和部分 `cmd`。[命令录制](../../src/Import/Skins/ActorCommands.cs)将初始化、按下、抬起、命中、长按和循环命令转成[可按时间采样的动画](../../src/Core/Skins/ActorMotion.cs)。
- [动态绑定](../../src/Import/Skins/ActorBindings.cs)将需要回调的脚本随皮肤保存。旧包需重新导入。[预览和游玩](../../game/gameplay/skins/ActorSignals.cs)向[独立工作线程](../../src/Runtime/Skins/ActorPlayback.cs)提交最新显示时间、节拍、按键、长按、判定和连击快照，音频和判定线程不执行脚本。[运行时](../../src/Import/Skins/LiveNoteSkin.cs)维护闭包，时间回退后重建。[表现拍数](../../src/Core/Play/ChartTiming.cs)跨速度段累计，停拍时冻结，并读取[按拍谱面](../../src/Import/BeatTimeline.cs)的跳拍锚点。支持 [ActorFrame](https://github.com/etternagame/etterna/blob/master/src/Etterna/Actor/Base/ActorFrame.cpp) 的部分接口，包括 `SetUpdateFunction`、更新间隔、父子图层访问，以及 `UpdateCommand`、判定、跨拍和连击消息。[接口列表](../../src/Import/Skins/LiveActorApi.cs)和[绘制](../../game/gameplay/skins/ActorPainter.cs)限定为表现层的变换、色彩、显隐和帧号。
  - 每个键型最多 48 个动态程序、128 个绑定，单次回调约 24000 条指令，每轮合计约 48000 条。工作线程合并快照，极短的连续变化可能跳过。超限或出错的回调回退到导入时的表现，累计分配达阈值后重建解释器。只查同包资源，不开放文件、网络、系统模块或完整主题引擎。[实时补间](../../src/Import/Skins/LiveActorTimeline.cs)支持 `linear`、`accelerate`、`decelerate`、`sleep`、停止、完成和 `queuecommand`，每个图层队列上限 24 项。循环特效仍按导入时的命令采样。
- [模型导入](../../src/Import/Skins/EtternaModels.cs)读取 Etterna 的 [MilkShape ASCII 网格](https://github.com/etternagame/etterna/blob/master/src/RageUtil/Graphics/RageModelGeometry.cpp)、材质、贴图、AnimatedTexture 帧序列与 UV 滚动、父骨在前的骨骼及平移和旋转关键帧。[Godot 绘制](../../game/gameplay/skins/NoteModelView.cs)按模型共享 192×192 透明 3D 视口，骨骼按每秒 30 帧采样。每套至多 16 个模型、24576 个三角形，索引上限 4 MiB。未覆盖多材质混合特效、球面映射、独立透明通道或外部模型格式。旧包需从原目录或压缩包重新导入。

## 快速验证

- [动态皮肤短测](../../tests/Skins/DynamicSkinChecks.cs)覆盖闭包、节拍、更新间隔、命名子图层、判定消息、时间回退、后台采样、停拍和跳拍、消息补间与排队命令、死循环隔离、按键补间、带骨骼和滚动材质的模型、V2 单独导入、混合包与移除原包后读取布局。Windows Debug 用[生成样例](../../tests/Skins/preview.gd)在有窗口的 Godot 下验证模型画面变化、首页四列与两列、设置侧栏尺寸和默认布局还原。1920×1080 静音短局检查选曲左右栏、暂停换肤和恢复。无窗口模式只验证 3D 视口创建。未逐套验证第三方脚本、移动端或导出包。

- `dotnet run --project tests/Skins` 包含 [BMS 布局与选择恢复](../../tests/Skins/BmsSkinChecks.cs)。Windows Debug 2560×1440 静音示例验证 7K+1S 和 14K+2S 画面。按[格式地图](charts.md#快速验证)运行[双盘短测](../../tests/SongSelect/bms.gd)，已验证盘轨边缘触控、暂停双向切换与自动盘开局。[BMSON 视频短测](../../tests/SongSelect/bmson.gd)已验证两段静音视频切换与叠加层释放。移动端与实体盘控待验。

- [外部皮肤短测](../../tests/Skins/ExternalSkinChecks.cs)随 `dotnet run --project tests/Skins` 运行，覆盖混合合集、两种键数、图集与分拍、回退、声音映射、原包移除后重开。按[选曲短测](song-select.md#快速验证)设置临时用户目录，运行 `godot --headless --path game --audio-driver Dummy --script ../tests/Skins/preview.gd`。Windows Debug 已用生成的 PNG 样例验证拖放分类、真实解码、2560×1440 预览、两处同名标注和 7K 筛选。4K 静音短局已从 Quaver 切到同名 Etterna 并恢复游玩。未逐套比对第三方皮肤、实测创意工坊发现或移动端。

- `dotnet run --project tests/Skins` 运行[皮肤短测](../../tests/Skins/Program.cs)，使用替身解码器检查解析、打包、切换、恢复、移除、异常包、截尾与节拍颜色。`dotnet run --project tests/Play` 检查游玩回放。
- `dotnet run --project tests/Skins -- <皮肤目录、合集或包> ...` 在临时目录逐份检查配置和各键数引用，输出单键和长条主体覆盖率。该命令使用替身解码器，lazer 数据库由 Windows 游戏入口验证。
- `dotnet build game/YokkoNeko.csproj` 后可在 Godot .NET 打开皮肤面板场景按 F6。Windows Debug 从本机读到 65 份配置，安装 55 套，跳过 10 份重复项，失败 0 份。再次导入新增 0 套。Godot 无窗口预览切换、解码通过 54 个 4K 和 44 个 7K 组合。93 个组合的每列均引用包内单键和长条主体，MEIKO 的 7K 与 Fusion skin 的两种键数补用内置图形，☆Shiratama★ 两种键数仅使用通用界面。统计包含替代路径及作者的透明图。本轮未逐像素对照原客户端或逐套实打。
- [短测](../../tests/Skins/Program.cs)验证长条循环、菜单采样、分层音量、Etterna 图集帧时序及同包静态主题。未听测，未验证所有动态主题、导出包或移动端皮肤。
