# 轨道皮肤和投皮

[返回项目地图](../../MAP.md) · [游玩](play.md) · [界面](ui.md)

## Windows 使用

双击[启动游戏](../../启动游戏.bat)，首页按 O → 外观 → 轨道皮肤，也可把单个皮肤目录、`.osk`、`.zip` 或 `.smzip` 拖进首页。选择包含皮肤配置和贴图的单个目录。多套并列的合集需分别导入。纯 GDScript 首页预览没有该入口。旧版安装的皮肤仍能使用，需要重新导入原包才能补齐旧版未保存的界面和挡板素材。

- 4K / 7K 分别记住选择。导入后在当前键数启用，若仅支持另一种键数则自动切换。列表只显示支持当前键数的皮肤。选择内置项可恢复默认。移除会清除该副本在两种键数下的选择，保留原文件。
- 投皮保留原图透明区域。额外截尾默认为 0，按当前列宽的 0 至 2 倍调节，两种键数共用。只移动长条视觉尾端，最多移动至头部。不会更改谱面时间、按键状态、判定窗或松键时机。
- 动态预览使用循环示例。正式开局按谱面键数载入，皮肤损坏时回到内置绘制。暂停、重试复用，返回选曲或关闭预览时释放纹理。
- [界面与挡板](../../game/pages/skins/display.tscn)按 4K、7K 分别保存上下遮挡百分比、强制居中和使用内置界面。上下合计最多 90%。原皮肤如有 `lane cover/样式/mania-key*.png`，可在下拉框替换按键图。切换皮肤时恢复该皮肤默认贴图。轨道预览聚焦中央，全景按 16:9 展示位置，还能查看暂停背景和结算面板原图。
- 首页和选曲使用上次在面板浏览的键数所选的皮肤。开局、暂停和结算跟随谱面键数。勾选「使用内置界面」保留音符、按键和挡板，恢复游戏菜单、侧边和 HUD。
- 「关闭皮肤打击音」单独按键数保存。皮肤打击音跟随游戏音量，之前安装的皮肤需要从原包重新导入才能包含声音。

## 导入和存储

1. [Windows 装配](../../game/app/windows.gd)连接[皮肤面板](../../game/pages/skins/skins.tscn)与[游玩页](../../game/pages/play/play.gd)。[SkinLibrary](../../game/app/SkinLibrary.cs)注入存储和 Godot CPU 图片解码器。[SkinBridge](../../game/bridge/SkinBridge.cs)串行提交后台任务，[SkinSession](../../src/Runtime/Skins/SkinSession.cs)管理选择和加载。
2. [SkinSource](../../src/Import/Skins/SkinSource.cs)按名称索引文件，忽略大小写，拒绝越界路径，不按压缩包文件名落盘。两种解析器输出同一个[皮肤模型](../../src/Core/Skins/SkinDefinition.cs)。[SkinStore](../../src/Library/Skins/SkinStore.cs)在 `user://skins/` 按 GUID 写入独立的 `.skin` 包，保存配置、引用图片及支持的音效。选择记录为 `selection.json`。菜单和单一键数的局内纹理各限 128 MiB。超出预算时重试标清图，单张图片上限 16 兆像素、宽度 32768，支持 PNG、JPEG、WebP 与部分伪装成 PNG 的[无压缩 TIFF](../../src/Library/Skins/LegacyTiff.cs)。
3. [PlayBridge](../../game/bridge/PlayBridge.cs)在音频启动前完成准备。[SkinTextures](../../game/gameplay/skins/SkinTextures.cs)将长图和宽图分成最大 4096 × 4096 的纹理。[SkinField](../../game/gameplay/skins/SkinField.cs)按可见范围绘制，供[预览](../../game/pages/skins/SkinPreview.cs)和[局内](../../game/gameplay/PlayField.cs)共用。触点按列位置映射，键盘和判定仍走原有输入路径。

## 兼容范围

- [osu!mania](../../src/Import/Skins/ManiaSkin.cs)读取重复的 Mania 段、高清图、序列帧、列宽与间距、颜色、上下翻转、按键、长条、舞台和灯光。按 [skin.ini](https://osu.ppy.sh/wiki/en/Skinning/skin.ini) 处理 ColumnStart、ColumnRight、ComboPosition 和 ScorePosition。按 [舞台资源规则](https://osu.ppy.sh/wiki/en/Skinning/osu!mania)在音符上方绘制原尺寸 StageBottom。四档判定优先取 Hit300g、Hit300、Hit100、Hit0。
- 先匹配配置路径和标准文件名，再查相邻的长条目录及常见键数目录。缺少单键图的配置保留原布局，提示并回退为内置图形。[谱面时间点](../../src/Core/Play/ChartTiming.cs)区分拍号、小节起点和继承变速，支持隐藏首条小节线。
- [界面模型](../../src/Core/Skins/SkinInterface.cs)和[数字绘制](../../game/gameplay/skins/SkinDigits.cs)处理分数、准确率、连击的前缀与字距。scorebar-bg 可作为覆盖层，scorebar-colour 和危险标记跟随本局血量，未开启血量判定时保持满值。歌曲进度单独绘制。判定与按键特效从命中时刻播放，每百连击触发首张连击插图。首页背景、选曲卡片和文字色、[暂停、结算和失败](../../game/pages/play/skin_overlay.gd)背景、标题和按钮图使用现有布局。保留本项目的四档判定、血量与计分规则，未覆盖完整 stable 页面和所有动画。
- [皮肤音效存储](../../src/Library/Skins/SkinSounds.cs)收录根目录 normal、soft、drum 三套 hitnormal、hitwhistle、hitfinish、hitclap 及 combobreak，支持 WAV、OGG、MP3，单个限 4 MiB，合计限 16 MiB。[运行时音效](../../src/Runtime/Skins/SkinSoundBank.cs)在开局前绑定句柄，按谱面采样组、音量和 LayeredHitSounds 触发。单键和长条头共用成功按下事件，断掉至少 20 连击时触发断连音。暂不覆盖谱面自带采样文件、长条循环音和菜单音效。
- [Etterna](../../src/Import/Skins/EtternaSkin.cs)按 [NoteSkins 目录约定](https://github.com/etternagame/etterna/blob/master/NoteSkins/instructions.txt)识别 dance 4K 与 kb7、部分 beat 7K。读取常用 metrics 偏移、方向贴图、重定向、图集、静态 Lua 表与部分 GetPath 字面量。[OsuReader](../../src/Import/OsuReader.cs)按正拍时值预计算节拍颜色。支持同包 Themes 下部分静态 ScreenSelectMusic、ScreenGameplay lane cover、ScreenPause、ScreenEvaluation 素材。不会执行 Lua，不解析完整 Actor 逻辑、跨包继承和 3D 模型。缺失部分音符时会提示并补用内置图形。

## 快速验证

- `dotnet run --project tests/Skins` 运行[皮肤短测](../../tests/Skins/Program.cs)，使用替身解码器检查解析、打包、切换、恢复、移除、异常包、截尾与节拍颜色。`dotnet run --project tests/Play` 检查游玩回放。
- `dotnet run --project tests/Skins -- <皮肤目录或包> ...` 在临时目录检查安装和各键数引用，输出音符贴图覆盖率。17 套本地 osu!mania 皮肤共 29 个配置通过，3 个 7K 配置缺少单键图。该检查使用替身解码器。
- `dotnet build game/YokkoNeko.csproj` 后可在 Godot .NET 打开皮肤面板场景按 F6。Windows Debug 已短测真实 osu!mania 目录与 OSK、32,768 和 40,000 行长图、4367 像素宽贴图、4K / 7K 静音开局、挡板、暂停与返回选曲。4K 三音符短谱静音自动游玩满分结算，确认结算图绑定。打击音分层和音量使用替身验证，未听测。Etterna 已测自建图集预览和同包静态主题解析。未逐套验证第三方包、完整实玩、导出包或移动端。
