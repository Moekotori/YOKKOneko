# 轨道皮肤和投皮

[返回项目地图](../../MAP.md) · [游玩](play.md) · [界面](ui.md)

## Windows 使用

双击[启动游戏](../../启动游戏.bat)，首页按 O → 外观 → 轨道皮肤。可直接把皮肤目录、`.osk`、`.zip` 或 `.smzip` 拖进首页。纯 GDScript 首页预览没有该入口。旧版安装的皮肤仍能使用，需要重新导入原包才能补齐旧版未保存的界面和挡板素材。

- Windows 点击「导入本机 osu! 皮肤」可一次装入全部找到的皮肤和备用配置，保留当前 4K / 7K 选择。[位置发现](../../src/Library/OsuSkinLocations.cs)只在点击后探测本地固定盘根目录、用户目录和应用数据目录下的常用 osu! 安装位置，读取 stable 的 Skins、导出和下载包、lazer 与 Ez2Lazer 的自定义皮肤。也检查桌面、下载目录、OneDrive 根目录及其「音游」目录中的本地 .osk 和 Skins.zip。其他位置请手动导入。不会递归搜索整盘或 Songs。
- [批量导入](../../src/Library/Skins/SkinBatch.cs)按已打包的配置、图片和声音条目名称、长度与 CRC32 去重。同名不同内容分别保留，列表为重名项加序号。单项失败会继续处理其余项，悬停结果可看错误。原包更新后可再次导入，旧版副本可自行移除。
- 手动导入 osu!stable 可选单个皮肤，也可选整个 `Skins` 目录或 ZIP 合集。在列表中选中所需皮肤或配置，双击或按「导入所选项」。每次只安装选中项，取消不会修改当前选择。根目录默认配置排在同目录备用配置前。支持子目录中的替换版 `skin.ini`、与主配置并列的 `skin*.ini`、`4k.ini`、`7k.ini`，无段头的键数配置只替换轨道并沿用主界面的字体与配色。不会改动玩家键位。
- osu!lazer 和 Ez2Lazer 在**轨道皮肤面板内**选择或拖入与 `files` 目录同级的 `.realm`，选择自定义皮肤，若有多份配置再选预设。也可选库目录，优先打开 `client.realm`，没有时匹配唯一的 `client_*.realm`。首页直接拖入 `client.realm` 是曲库入口。[Windows 皮肤库读取](../../src/Library/LazerSkins.cs)复用曲库的动态只读 Realm 和哈希文件定位，跳过待删除项与无文件的内置项。选择按 ID 解析，只读取选中皮肤的文件索引，导入后不依赖原库。只转换包内兼容的传统皮肤资源，未还原 lazer 编辑器自定义布局。
- 4K / 7K 分别记住选择。导入后在当前键数启用，若仅支持另一种键数则自动切换。列表只显示支持当前键数的皮肤。选择内置项可恢复默认。移除会清除该副本在两种键数下的选择，保留原文件。
- 投皮保留原图透明区域。额外截尾默认为 0，按当前列宽的 0 至 2 倍调节，两种键数共用。只移动长条视觉尾端，最多移动至头部。不会更改谱面时间、按键状态、判定窗或松键时机。
- 动态预览使用循环示例。正式开局按谱面键数载入，皮肤损坏时回到内置绘制。暂停、重试复用，返回选曲或关闭预览时释放纹理。
- [界面与挡板](../../game/pages/skins/display.tscn)按 4K、7K 分别保存上下遮挡百分比、挡板贴图、强制居中和使用内置界面。上下合计最多 90%。原皮肤如有 `lane cover/样式/mania-key*.png`，可在下拉框替换按键图。「隐藏舞台挡板」只移除舞台上、下覆盖图，保留手动遮挡、按键与 HUD。切换皮肤时恢复该皮肤默认贴图。轨道预览聚焦中央，全景按 16:9 展示位置，还能查看暂停、结算和失败原图。
- 首页和选曲使用上次在面板浏览的键数所选的皮肤。开局、暂停和结算跟随谱面键数。勾选「使用内置界面」保留音符、按键和挡板，恢复游戏菜单、侧边和 HUD。
- 「关闭皮肤打击音」单独按键数保存。皮肤打击音跟随游戏音量，之前安装的皮肤需要从原包重新导入才能包含声音。

## 导入和存储

1. [Windows 装配](../../game/app/windows.gd)连接[皮肤面板](../../game/pages/skins/skins.tscn)与[游玩页](../../game/pages/play/play.gd)。[SkinLibrary](../../game/app/SkinLibrary.cs)注入存储和 Godot CPU 图片解码器。[SkinBridge](../../game/bridge/SkinBridge.cs)串行提交后台任务，[SkinSession](../../src/Runtime/Skins/SkinSession.cs)管理选择和加载。
2. [SkinSource](../../src/Import/Skins/SkinSource.cs)按名称索引文件，忽略大小写，拒绝越界路径，不按压缩包文件名落盘。ZIP 最多 1 GiB，OSK、SMZIP 最多 512 MiB，索引上限 20,000 项。未标编码且含无效 UTF-8 的包会重试 GBK。只接受索引中列出的配置，按所属皮肤隔离同级目录。两种解析器输出同一个[皮肤模型](../../src/Core/Skins/SkinDefinition.cs)。[SkinStore](../../src/Library/Skins/SkinStore.cs)在 `user://skins/` 按 GUID 写入独立的 `.skin` 包，保存配置、引用图片及支持的音效。选择记录为 `selection.json`。菜单和单一键数的局内纹理各限 128 MiB。超出预算时重试标清图，单张图片上限 16 兆像素、宽度 32768，支持 PNG、JPEG、WebP 与部分伪装成 PNG 的[无压缩 TIFF](../../src/Library/Skins/LegacyTiff.cs)。需要单张纹理的超大菜单和暂停、结算背景由 Godot 解码器在后台按比例缩至长边 4096，保留轨道、投皮和分数图的原始尺寸。
3. [PlayBridge](../../game/bridge/PlayBridge.cs)在音频启动前完成准备。[SkinTextures](../../game/gameplay/skins/SkinTextures.cs)将长图和宽图分成最大 4096 × 4096 的纹理。[SkinField](../../game/gameplay/skins/SkinField.cs)按可见范围绘制，供[预览](../../game/pages/skins/SkinPreview.cs)和[局内](../../game/gameplay/PlayField.cs)共用。触点按列位置映射，键盘和判定仍走原有输入路径。

## 兼容范围

- [osu!mania](../../src/Import/Skins/ManiaSkin.cs)读取重复的 Mania 段、高清图、序列帧、列宽与间距、颜色、上下翻转、按键、长条、舞台和灯光。按 [skin.ini](https://osu.ppy.sh/wiki/en/Skinning/skin.ini) 处理 ColumnStart、ColumnRight、ComboPosition 和 ScorePosition。按 [舞台资源规则](https://osu.ppy.sh/wiki/en/Skinning/osu!mania)在音符上方绘制原尺寸 StageBottom。osu!mania 按六档读取 Hit300g、Hit300、Hit200、Hit100、Hit50、Hit0。Neko 沿用四档映射，缺图或其他预设显示本局判定名。
- 先匹配配置路径和标准文件名，再查预设同目录、相邻长条目录和同键数常用目录。备用配置缺图时可借用主配置同键数的对应音符。7K 缺单键时也会查找按键目录中成套的 1H、2H、3H 长条头，同键数 notes 目录缺长条主体时可共用第一种主体。仍缺单键或长条主体时提示并补用内置图形。没有 Mania 段和轨道资源但有通用界面图的 osu! 皮肤可配合两种内置轨道使用。已有专用键数的皮肤不会强行生成另一键数。[谱面时间点](../../src/Core/Play/ChartTiming.cs)区分拍号、小节起点和继承变速，支持隐藏首条小节线。
- [界面模型](../../src/Core/Skins/SkinInterface.cs)和[数字绘制](../../game/gameplay/skins/SkinDigits.cs)处理分数、准确率、连击的前缀与字距。scorebar-bg 可作为覆盖层，scorebar-colour 和危险标记跟随本局血量，未开启血量判定时保持满值。歌曲进度单独绘制。判定与按键特效从命中时刻播放，每百连击触发首张连击插图。首页背景、选曲卡片和文字色、[暂停、结算和失败](../../game/pages/play/skin_overlay.gd)背景、标题和按钮图使用现有布局。[判定规则](judgement.md)由本局设置决定，皮肤只改变表现，未覆盖完整 stable 页面和所有动画。
- [皮肤音效](../../src/Library/Skins/SkinSounds.cs)收录 normal、soft、drum 的 hitnormal、hitwhistle、hitfinish、hitclap、sliderslide 和 sliderwhistle，另含 combobreak 和菜单采样。WAV、OGG、MP3 单个限 4 MiB，合计限 16 MiB。旧包需重新导入以收录新素材。[运行时](../../src/Runtime/Skins/SkinSoundBank.cs)根据采样组、音量和 LayeredHitSounds 触发单键与长条头。长条循环音跟随持有、抬键、暂停和续按，断掉至少 20 连击时触发断连音。[菜单音](../../src/Runtime/Skins/MenuSoundBank.cs)在首页与选曲按需加载。谱面自带采样见[格式地图](charts.md)。
- [Etterna](../../src/Import/Skins/EtternaSkin.cs)按 [NoteSkins 目录约定](https://github.com/etternagame/etterna/blob/master/NoteSkins/instructions.txt)识别 dance 4K 与 kb7、部分 beat 7K。读取常用 metrics 偏移、方向贴图、重定向、图集、静态 Lua 表与部分 GetPath 字面量。[OsuReader](../../src/Import/OsuReader.cs)按正拍时值预计算节拍颜色。支持同包 Themes 下部分静态 ScreenSelectMusic、ScreenGameplay lane cover、ScreenPause、ScreenEvaluation 素材。[动画解析](../../src/Import/Skins/EtternaAnimation.cs)支持 .sprite 的 Frame / Delay 序列、Lua 字面量帧表和 Sprite.LinearFrames，按[图集时间](../../src/Core/Skins/AtlasAnimation.cs)选帧，单段最多 256 帧。不会执行 Lua，不解析完整 Actor 逻辑、跨包继承和 3D 模型。缺失部分音符时会提示并补用内置图形。

## 快速验证

- `dotnet run --project tests/Skins` 运行[皮肤短测](../../tests/Skins/Program.cs)，使用替身解码器检查解析、打包、切换、恢复、移除、异常包、截尾与节拍颜色。`dotnet run --project tests/Play` 检查游玩回放。
- `dotnet run --project tests/Skins -- <皮肤目录、合集或包> ...` 在临时目录逐份检查配置和各键数引用，输出单键和长条主体覆盖率。该命令使用替身解码器，lazer 数据库由 Windows 游戏入口验证。
- `dotnet build game/YokkoNeko.csproj` 后可在 Godot .NET 打开皮肤面板场景按 F6。Windows Debug 从本机读到 65 份配置，安装 55 套，跳过 10 份重复项，失败 0 份。再次导入新增 0 套。Godot 无窗口预览切换、解码通过 54 个 4K 和 44 个 7K 组合。93 个组合的每列均引用包内单键和长条主体，MEIKO 的 7K 与 Fusion skin 的两种键数补用内置图形，☆Shiratama★ 两种键数仅使用通用界面。统计包含替代路径及作者的透明图。本轮未逐像素对照原客户端或逐套实打。
- [短测](../../tests/Skins/Program.cs)验证长条循环、菜单采样、分层音量、Etterna 图集帧时序及同包静态主题。未听测，未验证所有动态主题、导出包或移动端皮肤。
