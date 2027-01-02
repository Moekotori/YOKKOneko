# 皮肤与投皮

[返回项目地图](../../MAP.md) · [游玩](play.md) · [界面](ui.md)

## 适配范围

在首页、选曲、段位或暂停的皮肤面板，点「轨道设置」旁的「编辑布局」可为正在预览的皮肤和键数[设置游玩界面](play.md#游玩界面布局)。应用或取消后返回原面板，保留对比和选择状态。保存布局不会自动应用选曲或暂停时暂选的皮肤，换肤仍需在皮肤面板确认。

皮肤只作用于[打歌画面](../../game/gameplay/PlayField.cs)和局内音效，皮肤面板可预览同一套资源。首页、选曲、设置、加载、暂停、失败和结算统一使用游戏内置界面。后续适配集中在轨道、音符、按键、舞台、挡板、判定特效、HUD 和打击音。新导入时跳过菜单图片、布局和菜单音效，旧包中的对应资源也不加载。

[游玩界面编辑器](play.md#游玩界面布局)与皮肤面板共用[无声演示](../../game/gameplay/skins/SkinDemo.cs)。可按键数预览 YOKKO、已导入的 osu!mania、Quaver、Etterna 和三套内置 BMS 主题。只提供轨道与音符的皮肤沿用内置读数。移动和缩放直接作用于[数字](../../game/gameplay/skins/SkinDigits.cs)、[血条](../../game/gameplay/skins/SkinMeter.cs)和判定贴图。单独调血条时整屏装饰保留原位。调整[游玩区域](../../game/gameplay/hud/PlayArea.cs)时，舞台遮罩、音符、按键、特效和触控区共用一套变换，反向滚动保留出键侧。未手动定位的 Quaver 侧边血条与 BMS 底部仪表跟随轨道。同种组件的[多个副本](../../game/gameplay/hud/HudCopies.cs)可同时显示皮肤贴图与内置读数，各有自己的位置、缩放、样式和显隐。预览不会写入皮肤选择，也不会改写皮肤包。

[布局配置](../../game/app/hud_profiles.gd)跟随实际载入的皮肤和键数组。默认皮肤、安装包、ORBIT、aerial 与 GenericTheme 各自独立，同名安装包按 ID 区分。开局、暂停换肤后继续或重试时自动套用。皮肤载入失败时使用内置布局。[复制布局](../../game/pages/play/hud/copy_layout.gd)允许跨皮肤、跨键数组取用游玩区域和各组件副本，包括样式、动态文字和已导入的图片引用，保留目标皮肤的素材、挡板、投皮和音效设置。

[判定条](play.md#局内判定条)随实际舞台、按键贴图、挡板、读数与两侧装饰自动定位，手动移动后以自定义位置为准。[无谱预览](../../src/Runtime/Skins/SkinSession.cs)按可操作列数还原内置 BMS 主题的手动转盘与双侧舞台，暂停编辑沿用当前谱面的布局。

## 内置音符皮肤

按 **Ctrl+O → 外观 → 皮肤**，在 4K 或 7K 列表中直接选择。三套内置音符皮肤都标有 `[DEFAULT]`，可搜索 `default`。新档和原先选择 YOKKO 原版的键数使用首项 **Frost Brick**，其他已选皮肤和 HUD 配置按原 ID 保留。三套[内置皮肤](../../src/Library/Skins/Notes/NoteThemes.cs)各有独立的 HUD 布局，保留游戏原有打击音。BMS 仍沿用独立的舞台和选择。

三套内置音符皮肤使用不透明纯黑轨道，覆盖列间隙。按住时仅按键和长条提供反馈，整列保持黑色。[曲绘和视频](storyboard.md#如何使用)仍显示在轨道两侧，故事板前景另行绘制。

- **Lilac Arrow** 默认向下落。4K 为 ← ↑ ↓ →，外侧紫色、内侧浅紫。7K 为 ← ↖ ↓ ◆ ↑ ↗ →，斜箭头为浅紫色，中键为金色。箭头使用圆角白边，长条头为灰色，判定区的灰色轮廓在按下时变白。手动指定滚动方向时以玩家设置为准。
- **Soda Dot** 使用薄荷绿和粉色的纯色实心圆。**Frost Brick** 使用白色和天蓝色的纯色矩形，底部只显示一条细判定线，按下时对应段加粗并点亮。两套默认下落，7K 中键为金色。

三套皮肤按 480 高度设计。4K / 7K 的箭头列宽为 69 / 55，圆键为 70 / 55，4K 圆键另留 2 单位列间距。条形列宽为 66 / 47，音符高度均为列宽的 35%。音符中心与下方判定区中心对齐。[灰色长条](../../src/Library/Skins/Notes/HoldPixels.cs)按住时条身和尾端提亮。箭头使用尖尾，圆键使用圆尾，条形使用平尾。条身和尾端在皮肤准备阶段生成，沿用现有截尾与松键判定。

[绘图源文件](../../tools/NoteSkins/draw.mjs)仅在修改美术时使用。在仓库根目录用装有 `@resvg/resvg-js@2.6.2` 的 Node.js 运行 `node tools/NoteSkins/draw.mjs` 可重新生成图集。[皮肤工程](../../src/Library/Skins/YokkoNeko.Skins.csproj)直接嵌入 PNG，构建和运行无需 Node.js。

Windows 已通过[默认选择、恢复与条形比例短测](../../tests/Skins/NoteThemeChecks.cs)、三套皮肤的 4K / 7K 2560×1440 预览、Lilac Arrow 的 4K 静音开局和 Frost Brick 的 7K 静音开局。移动端与导出包待验。

## 自动同步 osu! 皮肤

Windows 按 **Ctrl+O → 同步 osu!**，选择一个 stable 或 lazer 来源，勾选「全部打歌皮肤」和「自动同步」后确认。首次同步会导入所有兼容的打歌预设，以后只处理新增和变动的包。手动再次同步会重新检查全部包。[入口和检查时机](ui.md#同步-osu)与键位共用。

- [皮肤清单](../../src/Library/OsuSkinCatalog.cs)按所选 stable 的 `Skins` 子目录和其中顶层的 `.osk`、`.zip` 包，或所选 lazer 数据库中有文件且未删除的自定义皮肤建立。只保存相对目录名或皮肤 ID 和版本标记。lazer 内置无文件项、菜单界面和编辑器布局不导入。
- [批量导入](../../src/Library/Skins/SkinBatch.cs)展开多个预设，按实际打歌包内容去重。确认后显示新增、重复和跳过数量，悬停可查看异常。取消导入或在原库删除皮肤会保留已安装的本地副本。修改过的包作为新版本保留，方便继续使用旧布局。
- **跟随当前皮肤**独立选择。[当前皮肤](../../src/Library/OsuActiveSkin.cs)根据文件变化识别当前包，[导入器](../../src/Library/Skins/ActiveSkinImport.cs)复用已导入的根目录 `skin.ini` 预设。[皮肤会话](../../src/Runtime/Skins/SkinSession.cs)只切换支持的 4K / 7K，保留其他键数和 BMS。手动选定 7K 皮肤后，即使选回内置皮肤，自动跟随也会保留该选择。手动同步支持 7K 的当前皮肤可重新跟随。
- Windows 已在隔离目录用 [osu_sync.gd](../../tests/Home/osu_sync.gd) 验证本机 lazer 皮肤与多预设、stable 样例新增未启用的皮肤、重复导入和按键数换肤。移动端未接入。

## Windows 使用

双击[启动游戏](../../启动游戏.bat)，按 Ctrl+O → 外观 → 皮肤。可直接把皮肤目录、`.osk`、`.qs`、`.msz`、`.msp`、`.zip` 或 `.smzip` [拖进首页或选曲页](library.md#拖拽导入)。单个皮肤可选择配置，多份皮肤一起拖入时批量导入全部配置，跳过重复项，保留当前选择。纯 GDScript 首页预览没有该入口。已安装的打歌皮肤可直接沿用。

- 顶部切到 **7K** 后选用的皮肤、挡板、截尾和打击音开关会[单独保存](../../src/Runtime/Skins/SkinSelection.cs)。选曲和暂停换肤按谱面自动切换，七轨 BMS 保留自己的选皮和挡板。
- 在左侧[皮肤列表](../../game/pages/skins/browser.tscn)点选或用上下键切换，中间显示当前皮肤、作者和动态预览。右侧直接调整[斜轨强度](#斜轨)、挡板贴图、上下挡板与投皮截尾，预览同步更新。直接输入或按 Ctrl+F 可按名称、作者、来源搜索，空格分隔多个关键词。筛选不会换肤，输入关键词后按 Enter 选用首项。Esc 清空搜索，搜索为空时关闭面板。点击面板外也可关闭。

- 列表底部的[导入皮肤](../../game/pages/skins/import_menu.tscn)菜单提供皮肤包、文件夹和本机扫描。只有支持本机发现的平台显示扫描项。
- Windows 点击「导入本机皮肤」会保留当前 4K / 7K 选择。[本机发现](../../src/Library/LocalSkinLocations.cs)检查常用 Quaver 安装的 Skins、常见 Steam 库的 Quaver 创意工坊目录、桌面与下载目录的 `.qs`，以及 Etterna 的 NoteSkins。非标准安装位置可手动导入。
- [osu! 位置发现](../../src/Library/OsuSkinLocations.cs)只在点击后探测本地固定盘根目录、用户目录和应用数据目录下的常用 osu! 安装位置，读取 stable 的 Skins、导出和下载包、lazer 与 Ez2Lazer 的自定义皮肤。也检查桌面、下载目录、OneDrive 根目录及其「音游」目录中的本地 .osk 和 Skins.zip。其他位置请手动导入。不会递归搜索整盘或 Songs。
- [批量导入](../../src/Library/Skins/SkinBatch.cs)按已打包的配置、图片和声音条目名称、长度与 CRC32 去重。同名不同内容分别保留，列表为重名项加序号。单项失败会继续处理其余项，悬停结果可看错误。原包更新后可再次导入，旧版副本可自行移除。
- Quaver 可选 `.qs`、ZIP、`skin.ini`、`skin.yml` 或皮肤文件夹。[V2 配置](../../src/Import/Skins/QuaverMetadata.cs)只读取名称和作者。只有菜单、没有可用局内资源的包不再导入。Etterna 可选单套目录、`metrics.ini`、`NoteSkin.lua`、整个 `NoteSkins` 目录或 ZIP / SMZIP。需要继承其他皮肤时请选择包含它们的上级目录或合集。配置文件按所在目录读取。同一 NoteSkin 的多个标志文件合并为一项。
- [皮肤列表](../../game/pages/skins/browser.gd)用青色竖线标出正在预览的条目。混合多种导入来源时，外部皮肤显示前缀，如 `[Etterna]  Pulse`、`[Quaver]  Pulse`。重名项按来源编号，搜索时保留原序号，按安装 ID 切换。已安装皮肤沿用包内格式标记，补充新贴图或继承关系需重新导入。
- 手动导入 osu!stable 可选单个皮肤，也可选整个 `Skins` 目录或 ZIP 合集。在列表中选中所需皮肤或配置，双击或按「导入所选项」。每次只安装选中项，取消不会修改当前选择。根目录默认配置排在同目录备用配置前。支持子目录中的替换版 `skin.ini`、与主配置并列的 `skin*.ini`、`4k.ini`、`7k.ini`，无段头的键数配置只替换轨道并沿用主配置的局内数字字体和常规设置。不会改动玩家键位。
- osu!lazer 和 Ez2Lazer 在**皮肤面板内**选择或拖入与 `files` 目录同级的 `.realm`，选择自定义皮肤，若有多份配置再选预设。也可选库目录，优先打开 `client.realm`，没有时匹配唯一的 `client_*.realm`。首页直接拖入 `client.realm` 是曲库入口。[Windows 皮肤库读取](../../src/Library/LazerSkins.cs)复用曲库的动态只读 Realm 和哈希文件定位，跳过待删除项与无文件的内置项。选择按 ID 解析，只读取选中皮肤的文件索引，导入后不依赖原库。只转换包内兼容的传统皮肤资源，未还原 lazer 编辑器自定义布局。
- 4K / 7K 分别记住选择。导入后在当前键数启用，若仅支持另一种键数则自动切换。列表只显示支持当前键数的皮肤。选择首项 Frost Brick 可恢复默认。移除导入的皮肤后，使用该副本的键数会切回 Frost Brick，其他选择和原文件保留。
- 投皮保留原图透明区域。「投皮 · 额外截尾」默认为 0，按当前列宽的 0 至 2 倍调节。普通 7K 单独保存，首次沿用原有截尾值。只移动长条视觉尾端，最多移动至头部。不会更改谱面时间、按键状态、判定窗或松键时机。
- 动态预览使用循环示例。正式开局按谱面键数载入，皮肤损坏时回到内置绘制。暂停、重试复用，返回选曲或关闭预览时释放纹理。
- [挡板与投皮](../../game/pages/skins/display.tscn)按 4K、7K 分别保存上下遮挡百分比、挡板贴图、强制居中和「使用内置 HUD」。上下合计最多 90%。原皮肤如有 `lane cover/样式/mania-key*.png`，可在下拉框替换按键图。「隐藏舞台挡板」只移除舞台上、下覆盖图，保留手动遮挡、按键与 HUD。切换皮肤时恢复该皮肤默认贴图。轨道预览聚焦中央，调整强制居中时自动转到 16:9 全景。「使用内置 HUD」保留音符、按键和挡板，恢复内置计分与判定显示。
- 「关闭皮肤打击音」单独按键数保存。皮肤打击音跟随游戏音量，之前安装的皮肤需要从原包重新导入才能包含声音。

## 导出与互转

Windows x64 在 Ctrl+O → 外观 → 皮肤中选择 **4K** 或 **7K** 和一套皮肤，点击左下角的[导出皮肤](../../game/pages/skins/export_menu.tscn)，选择格式和保存位置。每个包只含当前键数，内置音符皮肤和导入的皮肤都可作为来源。可把导出包拖回游戏，打开[对比](#对比预览)检查效果。BMS、只有界面的皮肤、选曲和暂停时的临时选择面板没有导出入口。

| 目标 | 文件 | 内容 |
| --- | --- | --- |
| osu!mania | `.osk` | `skin.ini`、各列音符和按键、支持的舞台和 HUD 图片。原有 osu! 打击音和长条音效分组保留 |
| Quaver | `.qs` | 按键数分目录保存音符、按键、灯光和支持的判定、数字、打击音 |
| Etterna / StepMania | `.zip` | NoteSkins 目录、metrics 和目标游戏使用的 Lua。HUD 与打击音由目标主题负责 |
| Malody 4.3.7 | `.msz` | Key 模式的 MUI、图片和可用的击打、断连音 |
| Malody V | `.msp` | Key 模式的 `info.asm` 和图片。通过游戏内导入打开 |

- [SkinSession](../../src/Runtime/Skins/SkinSession.cs)在保存时核对皮肤 ID 和键数。[打包](../../src/Library/Skins/SkinExport.cs)先写目标同目录的临时文件，成功后才替换目标。保存不会安装副本或改变选择。
- [Windows 转换器](../../platform/windows/Watari/README.md)离线处理图片、音效和格式配置。它以当前键数的局内素材为准，保留所选按键贴图和强制居中。额外截尾、斜轨、遮挡、个人 HUD 布局、主题菜单与脚本逻辑不会一并导出。不同游戏的对齐、动画、分拍颜色和按住状态可能有差异。只有动态模型且缺少平面音符图的轨道会提示无法导出。
- [Malody 导入](../../src/Library/Skins/MalodyPackage.cs)识别单套皮肤的 `script-key-4K.mui`、`script-key-7K.mui` 或 `info.asm`，经 Watari 在内存中转换为 osu!mania 布局再安装。列表保留原格式，安装完成后无需原文件或转换器。Android 和 iOS 不装配转换器。

## 滚动方向

皮肤面板右侧的「轨道设置」可选 **自动**、**↓ 下滚（Downscroll）** 或 **↑ 上滚（Upscroll）**。自动跟随当前预览皮肤。方向和[流速面板](play.md#流速)共用[全局设置](../../game/app/play_speed.gd)，切换 4K、7K 或 BMS 会保留选择。

从设置进入皮肤库时，切换方向立即保存。选曲、段位和暂停时先预览，点击「应用皮肤」后生效，取消则保留原方向。只改方向时无需重新加载皮肤。

手动改变 osu!mania 皮肤原有方向时，[轨道绘制](../../game/gameplay/skins/SkinField.cs)同步翻转挡板、按键、灯光和长条尾部，[判定条避让](../../game/gameplay/skins/StageClearance.cs)按翻转后的可见范围计算。上滚时窄轨道预览将分数和准确率移到底部，保留全景和实战 HUD 的位置。Windows 2K 独立场景已检查带非对称挡板的 4K 皮肤。

Windows 2560×1440 已用 [4K 静音短局](../../tests/Skins/direction.gd)检查下滚、对比上滚、取消、应用、开局、暂停切回自动和读回配置。使用全新临时 APPDATA 并设置同路径的 `NEKO_ISOLATED_LIBRARY`，运行 `godot --path game --audio-driver Dummy --script ../tests/Skins/direction.gd`。移动端待验。

## 皮肤独立流速

[独立流速](../../game/pages/skins/skin_speed.tscn)默认关闭。开启后显示减速、数值输入和加速控件，初值沿用当前模式的流速。支持直接输入小数，按住 Shift 点加减可微调。预览随速度变化。关闭并保存会删除本皮肤在当前模式的独立值，恢复模式流速。

皮肤库即时保存。选曲、段位和暂停页只提交点击「应用皮肤」时选中的皮肤，切换预览或取消会丢弃未提交的流速。只改方向或流速无需重新载入贴图。存储和快捷调速见[流速](play.md#流速)。

Windows 2K [4K 静音短局](../../tests/Skins/direction.gd)已检查默认关闭、换肤恢复、取消、应用、开局和暂停关闭。7K 与 BMS 已做[配置隔离和重载检查](../../tests/SongSelect/scroll_profiles.gd)，独立流速在这两种模式的实战和移动设备上待验。

## 斜轨

**Ctrl+O → 外观 → 皮肤 → 轨道设置 → 斜轨强度**，也可在选曲或暂停换肤时调整。默认为 0% 直轨，最大 85%。例如 65% 会将出键端收窄到判定线宽度的 35%。反向滚动时从下方收窄。4K、7K 按[既有显示分组](../../src/Runtime/Skins/SkinSelection.cs)分别保存，同组内换肤保留强度。适用于内置和已支持的导入皮肤，不读取 Malody 皮肤包。

[轨道投影](../../game/gameplay/LanePerspective.cs)仅在启用时使用透明视口，将轨道、音符、长条、挡板、击键效果和回放标记一起[横向收窄](../../game/gameplay/lane_perspective.gdshader)。按键区、HUD 读数、纵向速度和判定不变。[触控](../../game/gameplay/hud/PlayArea.cs)按可见高度反推原列位置，舞台缩放和移动后仍以实际轨道为准。切回直轨或清除皮肤时释放视口。

Windows 2K 已用[静音短局](../../tests/Skins/perspective.gd)检查 4K、7K 正反向、缩放移位、模拟多指和空白角。使用全新临时 APPDATA，将 `NEKO_ISOLATED_LIBRARY` 设为同一路径，运行 `godot --path game --audio-driver Dummy --script ../tests/Skins/perspective.gd`，7K 另用新目录并追加 `-- --7k`。同样隔离后运行 [hold_tiles.gd](../../tests/Skins/hold_tiles.gd) 并追加 `-- --tilt`，已检查导入 7K 皮肤的收窄方向、长条平铺和恢复直轨。移动端和实体多指待验。

## BMS 与 BMSON

[BMS 和 BMSON 谱面](charts.md#bms)默认使用 [ORBIT](../../src/Library/Skins/Orbit/Orbit.cs)。皮肤页的 **BMS** 标签可以预览和切换，手动选择内置主题会应用到所有 BMS 布局。选曲和暂停时可按当前谱面切换，沿用 4 轨、7 轨及其他布局三组[偏好](../../src/Runtime/Skins/BmsSkinSelection.cs)。对应的 4 轨和 7 轨还可选已安装的普通皮肤。外部 BMS 皮肤按原谱键数记忆，手动盘与自动盘共用，5K 和 7K 独立。不会改普通 4K / 7K 的选择。

- ORBIT 的[音符、键帽和盘面](../../src/Library/Skins/Orbit/OrbitPixels.cs)在开局前生成。[机台](../../game/gameplay/skins/OrbitStage.cs)按谱面时间旋转唱盘，单侧与双侧均支持。[演出窗](../../game/gameplay/skins/OrbitMonitor.cs)在轨道旁显示 BGA、BPM 和剩余时间，[读数与仪表](../../game/gameplay/skins/OrbitHud.cs)沿用布局编辑器。可用空间不足时回到铺满背景。
- [aerial](../../src/Library/Skins/Aerial/Aerial.cs)使用 [McEndu 的 beatoraja 皮肤](https://github.com/mcendu/aerial)的音符与光束图集。原 PNG、SVG 源文件、[署名与许可](../../src/Library/Skins/Aerial/NOTICE.txt)随程序集提供，图集及其改编遵循 GPL-3.0-or-later。[居中舞台](../../game/gameplay/skins/AerialStage.cs)用白、粉两种键和外侧亮粉宽盘，下方显示歌曲进度，启用血量时另显示血条。
- aerial 的[局内界面](../../game/gameplay/skins/AerialHud.cs)默认在右上显示分数与准确率。判定条居中放在按键和仪表之间，毫秒读数、色带和输入标记跟随判定配色。曲绘铺满背景，沿用[游玩背景暗度](storyboard.md#如何使用)。[BGA](storyboard.md#bms-与-bmson-的-bga)按原比例悬浮在轨道右侧，细框跟随实际画面。自定义布局挤满右侧时优先使用左侧空位，两侧都放不下时回到全屏背景。
- [GenericTheme](../../src/Library/Skins/GenericTheme/GenericTheme.cs)使用 [Shimi9999 的 beatoraja 游玩皮肤](https://github.com/Shimi9999/GenericTheme)的八张图集。[署名、许可和改动说明](../../src/Library/Skins/GenericTheme/NOTICE.txt)随图片嵌入程序集。图片与视觉改编按 CC BY-SA 3.0 提供。[舞台](../../game/gameplay/skins/BmsStage.cs)使用白键、蓝键和外侧宽盘，BMS 判定使用原图集。单侧右方留出曲绘和 BGA 区域，双侧或强制居中时背景铺满画面。

三套内置皮肤都在开局前[准备图集](../../src/Library/Skins/BmsAtlas.cs)，不附带打击音。离开或切换时恢复控件和背景布局。Windows 验证了 2K 单侧和双侧静音短局、[BGA](storyboard.md#bms-与-bmson-的-bga)、模拟触摸和暂停换肤。实体盘控及移动真机尚未验证。

### 导入模拟器游玩皮肤

拖入文件、目录或 ZIP，或在皮肤页选择导入。只迁移用户提供的游玩素材，安装后可移走原文件。内置素材不会写入外部皮肤包。多个可用配置会列出供选择。

- [LR2](../../src/Import/Skins/Bms/Lr2PlaySkin.cs) 读取 `.lr2skin` 的 INFORMATION、RESOLUTION、IMAGE、INCLUDE、常用条件分支以及 NOTE、LN、HCN、MINE 与 BGA 的来源和位置。支持 UTF-8 与 CP932，包含文件和通配符只在所选目录或压缩包的[资源索引](../../src/Import/Skins/Bms/BmsSkinFiles.cs)中查找。可参考 [beatoraja 的 LR2 加载器](https://github.com/exch-bms2/beatoraja/blob/master/src/bms/player/beatoraja/skin/lr2/LR2PlaySkinLoader.java)。
- [beatoraja](../../src/Import/Skins/Bms/BeatorajaPlaySkin.cs) 读取 `.json`、`.jsonskin` 的 [source、image、note 与 BGA destination](https://github.com/exch-bms2/beatoraja/blob/master/src/bms/player/beatoraja/skin/json/JsonSkin.java)。[自包含的 .luaskin](../../src/Import/Skins/Bms/BeatorajaLua.cs) 可在受限环境生成同样的数据表。仅导入时求值，不提供外部模块、文件系统或运行时回调。
- [图集迁移](../../src/Library/Skins/ImportedDeck.cs)支持 5K、7K、9K、10K、14K。保留指定的音符、长条、地雷、动画周期、列宽、判定线与 BGA 窗口，按可用空间限制位置。缺省部件由 ORBIT 提供。菜单、任意场景脚本、动态材质、完整条件与自定义选项不在迁移范围。

## 对比预览

[共用皮肤面板](../../game/pages/skins/picker.tscn)点「对比」固定左侧的皮肤、滚动方向、流速、长条截尾和挡板。右侧继续切换或调整，左右[按各自的流速推进](../../game/pages/skins/SkinPreview.cs)，同步暂停和切换视图。可把当前样式重新固定到左侧。关闭对比、切换键数或离开面板会释放参照，保存与应用仍按原入口处理。

[皮肤纹理](../../game/gameplay/skins/SkinTextures.cs)在固定时共享已上传的贴图，脚本与模型播放状态分开。最多保留一个参照。Windows [双栏短测](../../tests/Skins/preview.gd)已检查 2K 并排展示、切皮肤和挡板调节，移动端待验。

## 选曲时切换皮肤

[段位页](dans.md#入口与操作)顶栏的「皮肤」和普通选曲共用打歌皮肤偏好。面板按当前分曲的谱面布局列出皮肤，应用后在整段挑战和单曲练习中生效。

点[选曲顶栏](../../game/pages/song_select/header.tscn)全屏与显示选项之间的衣服图标，直接打开和暂停页相同的[换肤面板](../../game/pages/skins/chart_picker.tscn)。[SongSkins](../../game/bridge/SongSkins.cs)按当前难度的键数和转盘模式筛选兼容皮肤，不用开局。没有选中具体难度时沿用设置页上次浏览的键数。预览期间选曲快捷键停用，应用或取消后回到原曲和原难度。

选曲左侧的[谱面预览](../../game/pages/song_select/chart_preview.tscn)固定使用黑白样式，普通和放大视图都不加载玩家皮肤。挡板和投皮可在换肤面板里预览，应用后用于打歌。

Windows 2560×1440 静音短测已验证 4K 选皮肤、改挡板和投皮后开局，暂停时仍为同一皮肤与数值。7K 已验证取消后保留原难度，14K+2S 已用无窗口短局验证选曲与暂停间的设置共用。移动端待验证。

## 暂停时切换皮肤

暂停页和选曲页的[切换皮肤](../../game/pages/skins/chart_picker.tscn)与设置共用[三栏面板](../../game/pages/skins/picker.tscn)。局内固定当前谱面布局，左侧搜索兼容皮肤，中间实时预览，右侧可直接改斜轨、挡板和投皮。切换预览保留滑杆数值，挡板贴图跟随皮肤。导入和移除留在设置页，回放保留速度入口。

点「应用皮肤」保存，也可以在列表中双击或按 Enter 确认。只改挡板或投皮也能应用。Esc 先清空搜索，搜索为空时放弃修改。点取消、关闭或面板外也会放弃修改。应用和取消都会返回原暂停位置。

[PauseSkins](../../game/bridge/PauseSkins.cs)通过 PlayBridge 串行请求[皮肤会话](../../src/Runtime/Skins/SkinSession.cs)。预览不写入设置，确认后保存当前斜轨、挡板和投皮截尾，保留设置页上次浏览的键数。BMS 单独保存挡板贴图，4 轨和 7 轨以外的布局共用一组遮挡参数。应用时更新轨道、局内 HUD 和故事板引用，仅换肤或切换打击音开关时重新准备音效。

Windows 2K 隔离静音短局已验证 4K 换肤、只改挡板、投皮保存、取消和原位续玩。14K+2S 暂停换肤与续玩通过无窗口验证。7K 和其他布局的设置隔离有自动测试，移动端和真实音频未验证。

## 导入和存储

1. [Windows 装配](../../game/app/windows.gd)连接[皮肤面板](../../game/pages/skins/skins.tscn)与[游玩页](../../game/pages/play/play.gd)。[SkinLibrary](../../game/app/SkinLibrary.cs)注入存储和 Godot CPU 图片解码器。[SkinBridge](../../game/bridge/SkinBridge.cs)串行提交后台任务，[SkinSession](../../src/Runtime/Skins/SkinSession.cs)管理选择和加载。
2. [SkinSource](../../src/Import/Skins/SkinSource.cs)按名称索引文件，忽略大小写，拒绝越界路径，不按压缩包文件名落盘。ZIP 最多 1 GiB，OSK、QS、MSZ、MSP、SMZIP 最多 512 MiB，索引上限 20,000 项。未标编码且含无效 UTF-8 的包会重试 GBK。只接受索引中列出的配置，按所属皮肤隔离同级目录。[配置发现](../../src/Import/Skins/SkinConfigurations.cs)识别配置与预设，各解析器输出同一个[皮肤模型](../../src/Core/Skins/SkinDefinition.cs)。[SkinStore](../../src/Library/Skins/SkinStore.cs)在 `user://skins/` 按 GUID 写入独立的 `.skin` 包，保存配置、引用图片及支持的音效。选择记录为 `selection.json`。每个键数的局内纹理上限为 128 MiB。osu!mania 超出预算时重试标清图，单张图片上限 16 兆像素、宽度 32768，支持 PNG、JPEG、WebP 与部分伪装成 PNG 的[无压缩 TIFF](../../src/Library/Skins/LegacyTiff.cs)。
3. [PlayBridge](../../game/bridge/PlayBridge.cs)在音频启动前完成准备。[SkinTextures](../../game/gameplay/skins/SkinTextures.cs)将长图和宽图分成最大 4096 × 4096 的纹理。[SkinField](../../game/gameplay/skins/SkinField.cs)按可见范围绘制，供[预览](../../game/pages/skins/SkinPreview.cs)和[局内](../../game/gameplay/PlayField.cs)共用。触点按列位置映射，键盘和判定仍走原有输入路径。

## 兼容范围

### osu!mania 打歌界面

- [osu!mania](../../src/Import/Skins/ManiaSkin.cs)读取重复的 Mania 段、高清图、序列帧、列宽与间距、颜色、上下翻转、按键、长条、舞台和灯光。按 [skin.ini](https://osu.ppy.sh/wiki/en/Skinning/skin.ini) 处理 ColumnStart、ColumnRight、ComboPosition 和 ScorePosition。按 [舞台资源规则](https://osu.ppy.sh/wiki/en/Skinning/osu!mania)在音符上方绘制原尺寸 StageBottom。osu!mania 按六档读取 Hit300g、Hit300、Hit200、Hit100、Hit50、Hit0。YOKKO 沿用四档映射，缺图或其他预设显示本局判定名。
- [贴图查找](../../src/Import/Skins/ManiaArt.cs)优先使用选中预设内的相对路径，再查皮肤根目录、标准文件名、相邻长条目录和同键数常用目录。替换配置逐项继承主配置的 General 和 Fonts。备用配置缺图时可借用主配置同键数的对应音符。7K 缺单键时也会查找按键目录中成套的 1H、2H、3H 长条头，同键数 notes 目录缺长条主体时可共用第一种主体。仍缺单键或长条主体时提示并补用内置图形。没有 Mania 段和轨道资源但有局内 HUD 或判定图的 osu! 皮肤可配合两种内置轨道使用。已有专用键数的皮肤不会强行生成另一键数。[谱面时间点](../../src/Core/Play/ChartTiming.cs)区分拍号、小节起点和继承变速，支持隐藏首条小节线。
- [轨道绘制](../../game/gameplay/skins/SkinField.cs)支持 HitPosition 到 480。调列宽时保持按键、判定提示和按键灯光的纵向尺寸。不同宽度的列按实际边界和间隙中点划分触控区。2.5 及以上版本默认翻转长条尾，按方向和分列设置调整，缺图时分别处理头、尾和按下状态。
- [局内数字与血条导入](../../src/Import/Skins/ManiaInterface.cs)读取前缀、字距和连击颜色。[加载时测量字形](../../src/Runtime/Skins/ManiaDisplay.cs)，[分数和准确率](../../game/gameplay/skins/SkinCounterRuns.cs)按数字可见高度排版。超宽百分号只取左侧可分离的符号，缺失的标点单独补绘，无法分离的不透明长图回退到内置准确率。若 scorebar-bg 右上角有[能识别的上下双框](../../src/Runtime/Skins/ManiaPanels.cs)，且宽高比匹配、舞台未移动，数字按框定位。其余布局按屏幕右上角排列。默认[成绩对比](../../game/gameplay/hud/RivalPlacement.cs)优先选择两侧空白区，手动布局优先。
- 右上角两行按数字和百分号的可见边缘对齐。osu!mania 皮肤与内置 HUD 共用[歌曲进度扇形](play.md#游玩界面布局)。已装皮肤无需重新导入。
- [血条](../../game/gameplay/skins/SkinMeter.cs)区分 scorebar-marker 与旧式 scorebar-ki 的定位和危险状态。默认沿用皮肤的 scorebar-colour，包括用于隐藏血条的透明图或单像素图。皮肤未提供血条或玩家选择「内置」时使用[内置血条](play.md#游玩界面布局)。未开启血量判定时，皮肤血条保持满值，内置血条隐藏。
- [打歌反馈](../../game/gameplay/skins/ManiaFeedback.cs)按判定时间播放判定、连击和断连动画，长按与断连分别使用 ColourHold 和 ColourBreak。每百连击按顺序或 ComboBurstRandom 选择插图，最多收录 16 张，超出纹理预算回退到标清首张。
- 已装包可直接用新的布局测量与绘制。新增图片、配置继承、长条翻转和连击配色需要从原皮肤重新导入。[判定规则](judgement.md)由本局设置决定。[判定贴图](../../game/gameplay/PlayField.cs)在 Malody 普通局和段位中按 YOKKO 的四档映射显示 BEST、COOL、GOOD、MISS，缺图或手动选用内置样式时显示文字。未覆盖任意手绘底框、分屏舞台或完整 stable 动画。
- [皮肤音效](../../src/Library/Skins/SkinSounds.cs)收录 normal、soft、drum 的 hitnormal、hitwhistle、hitfinish、hitclap、sliderslide 和 sliderwhistle，另含 combobreak。WAV、OGG、MP3 单个限 4 MiB，合计限 16 MiB。旧包需重新导入以收录新素材。[运行时](../../src/Runtime/Skins/SkinSoundBank.cs)根据采样组、音量和 LayeredHitSounds 触发单键与长条头。长条循环音跟随持有、抬键、暂停和续按，断掉至少 20 连击时触发断连音。谱面自带采样见[格式地图](charts.md)。

### Quaver 与 Etterna

- [Quaver](../../src/Import/Skins/QuaverSkin.cs)对照 [SkinKeys](https://github.com/Quaver/Quaver/blob/develop/Quaver.Shared/Skinning/SkinKeys.cs) 处理 4K / 7K、SharedK 回退、列宽和间距、按键位置、旋转、长条头身尾、地雷、列光和命中特效。[图片索引](../../src/Import/Skins/QuaverArt.cs)支持按拍色拆图和 `@行x列` 图集。[按键定位](../../game/gameplay/skins/ReceptorField.cs)按未按下的贴图比例计算显示位置。支持舞台、手动挡板贴图、数字、血条、判定图和部分局内 SFX。六档判定图用于 Quaver 规则，YOKKO 和 Malody 使用对应四档。缺图沿用本游戏的回退绘制。未复现客户端默认资源、全部 HUD 坐标或独立列判定动画。
- [Etterna](../../src/Import/Skins/EtternaSkin.cs)按 [NoteSkins 目录约定](https://github.com/etternagame/etterna/blob/master/NoteSkins/instructions.txt)识别 dance 4K 与 kb7、部分 beat 7K。[同包继承](../../src/Import/Skins/EtternaLayers.cs)解析同级 FallbackNoteSkin、default 和 common/common，最多 12 层，遇到循环停止。[元素查找](../../src/Import/Skins/EtternaResources.cs)读取方向贴图、重定向、图集、静态 Lua 表与部分 GetPath 字面量。支持常用 metrics 偏移、地雷、抬键、连打长条与按拍色行播放的动画。[音符导入](../../src/Import/ChartBody.cs)预计算九档节拍颜色，较短的图集沿用最后一档。可读取同包 Themes 下的 ScreenGameplay 轨道挡板。[动画解析](../../src/Import/Skins/EtternaAnimation.cs)支持 .sprite 的 Frame / Delay 序列、Lua 字面量帧表和 Sprite.LinearFrames，按[图集时间](../../src/Core/Skins/AtlasAnimation.cs)选帧，单段最多 256 帧。缺失部分音符时会提示并补用内置图形。

### 动态皮肤

- [Etterna Lua](../../src/Import/Skins/NoteSkinLua.cs)在导入线程用 MoonSharp 2.0.0 执行受限的 NoteSkin 加载器和元素脚本。支持 `Var`、`NOTESKIN:GetPath`、`GetMetricA`、`LoadActor`、`Def.ActorFrame`、`Def.Sprite`、`Def.Quad`、`Def.Model` 和部分 `cmd`。[命令录制](../../src/Import/Skins/ActorCommands.cs)将初始化、按下、抬起、命中、长按和循环命令转成[可按时间采样的动画](../../src/Core/Skins/ActorMotion.cs)。
- [动态绑定](../../src/Import/Skins/ActorBindings.cs)将需要回调的脚本随皮肤保存。旧包需重新导入。[预览和游玩](../../game/gameplay/skins/ActorSignals.cs)向[独立工作线程](../../src/Runtime/Skins/ActorPlayback.cs)提交最新显示时间、节拍、按键、长按、判定和连击快照，音频和判定线程不执行脚本。[运行时](../../src/Import/Skins/LiveNoteSkin.cs)维护闭包，时间回退后重建。[表现拍数](../../src/Core/Play/ChartTiming.cs)跨速度段累计，停拍时冻结，并读取[按拍谱面](../../src/Import/BeatTimeline.cs)的跳拍锚点。支持 [ActorFrame](https://github.com/etternagame/etterna/blob/master/src/Etterna/Actor/Base/ActorFrame.cpp) 的部分接口，包括 `SetUpdateFunction`、更新间隔、父子图层访问，以及 `UpdateCommand`、判定、跨拍和连击消息。[接口列表](../../src/Import/Skins/LiveActorApi.cs)和[绘制](../../game/gameplay/skins/ActorPainter.cs)限定为表现层的变换、色彩、显隐和帧号。
  - 每个键型最多 48 个动态程序、128 个绑定，单次回调约 24000 条指令，每轮合计约 48000 条。工作线程合并快照，极短的连续变化可能跳过。超限或出错的回调回退到导入时的表现，累计分配达阈值后重建解释器。只查同包资源，不开放文件、网络、系统模块或完整主题引擎。[实时补间](../../src/Import/Skins/LiveActorTimeline.cs)支持 `linear`、`accelerate`、`decelerate`、`sleep`、停止、完成和 `queuecommand`，每个图层队列上限 24 项。循环特效仍按导入时的命令采样。
- [模型导入](../../src/Import/Skins/EtternaModels.cs)读取 Etterna 的 [MilkShape ASCII 网格](https://github.com/etternagame/etterna/blob/master/src/RageUtil/Graphics/RageModelGeometry.cpp)、材质、贴图、AnimatedTexture 帧序列与 UV 滚动、父骨在前的骨骼及平移和旋转关键帧。[Godot 绘制](../../game/gameplay/skins/NoteModelView.cs)按模型共享 192×192 透明 3D 视口，骨骼按每秒 30 帧采样。每套至多 16 个模型、24576 个三角形，索引上限 4 MiB。未覆盖多材质混合特效、球面映射、独立透明通道或外部模型格式。旧包需从原目录或压缩包重新导入。

## 快速验证

- Windows x64 运行 `dotnet run --project tests/Watari` 做[皮肤互转短测](../../tests/Watari/Program.cs)，覆盖五种格式回读、连续互转、按键与轮廓检查、选项变化和失败保护。在隔离的 `APPDATA` 下令 `NEKO_ISOLATED_LIBRARY` 指向同一目录，运行 `godot --headless --path game --audio-driver Dummy --script ../tests/Skins/export.gd` 检查[面板](../../tests/Skins/export.gd)。Windows Debug 已检查 2K 实窗菜单和 Malody V 回导，保存测试使用内嵌对话框。系统保存对话框和各外部客户端仍需实测。

- [osu!mania 导入与排版短测](../../tests/Skins/ManiaSkinChecks.cs)随 `dotnet run --project tests/Skins` 运行。将已安装的 `.skin` 副本放入隔离用户目录的 `user://skins/`，运行 `godot --headless --path game --audio-driver Dummy --script ../tests/Hud/osu_skins.gd`，按键数[检查局内布局](../../tests/Hud/osu_skins.gd)。Windows Debug 已用 55 个安装包检查 54 个 4K 和 44 个 7K 配置在 2560×1440、1920×1440、2520×1080 下的边界、读数相交、成绩对比与手动位置恢复。2K 实窗抽查箭头、圆形、条形与键盘式舞台。[静音短局](../../tests/Hud/round.gd)已验证两种键数暂停换肤与续玩。未逐套比对 osu! 客户端，移动端待验。
- [动态皮肤短测](../../tests/Skins/DynamicSkinChecks.cs)覆盖闭包、节拍、更新间隔、命名子图层、判定消息、时间回退、后台采样、停拍和跳拍、消息补间与排队命令、死循环隔离、按键补间、带骨骼和滚动材质的模型。另验证只含菜单的 V2 包不会替换当前皮肤，混合包保留作者、名称和打歌素材。
- [Godot 预览短测](../../tests/Skins/preview.gd)检查首页与设置布局、轨道和全景、直接输入与组合搜索、回车换肤、Esc 清空搜索、上下挡板合计限值、切换键数时挡板和截尾独立保存。无窗口模式下模型只验证 3D 视口创建。Windows 2560×1440 已检查三栏布局与挡板、投皮的实时预览，移动端待验。

- `dotnet run --project tests/Skins` 包含 [BMS 布局与选择恢复](../../tests/Skins/BmsSkinChecks.cs)与[外部图集检查](../../tests/Skins/ImportedDeckChecks.cs)，覆盖 CP932、条件与引用、左右盘、跨纹理切片、独立安装、删除回退和脚本预算。Windows Debug 2560×1440 静音示例验证 7K+1S 和 14K+2S 画面。按[格式地图](charts.md#快速验证)运行[双盘短测](../../tests/SongSelect/bms.gd)，已验证盘轨边缘触控、暂停双向切换与自动盘开局。[BMSON 视频短测](../../tests/SongSelect/bmson.gd)已验证两段静音视频切换与叠加层释放。移动端与实体盘控待验。
- 隔离 APPDATA 并令 `NEKO_ISOLATED_LIBRARY` 指向同一目录，运行 `godot --headless --path game --audio-driver Dummy --script ../tests/Skins/bms_packages.gd` 检查自制 LR2、JSON 和 Lua 包的拖放、解码、预览和删除。
- [实机截图](../../tests/Skins/bms_stages.gd)使用空白 APPDATA，设置 `NEKO_ISOLATED_ROUND=1`、`NEKO_DECK_CAPTURES` 为输出目录，运行 `godot --path game --audio-driver Dummy --script ../tests/Skins/bms_stages.gd`。按相同 BMS 判定、自动演奏、15% 暗度和 7K+1S 和弦截取三个 2560×1440 画面以及皮肤列表。 设置 `NEKO_DECK_THEME=aerial` 可以单独拍摄，增加 `NEKO_DECK_DP=1` 可切换到 14K+2S。Windows 已检查两种盘面下的判定条和宽屏 BGA。另见[偏差读数和切换配色短测](../../tests/Hud/skins.gd)。

- [外部皮肤短测](../../tests/Skins/ExternalSkinChecks.cs)随 `dotnet run --project tests/Skins` 运行，覆盖混合合集、两种键数、图集与分拍、回退、声音映射、原包移除后重开。按[选曲短测](song-select.md#快速验证)设置临时用户目录，运行 `godot --headless --path game --audio-driver Dummy --script ../tests/Skins/preview.gd`。Windows Debug 已用生成的 PNG 样例验证拖放分类、真实解码、2560×1440 预览、两处同名标注和 7K 筛选。4K 静音短局已从 Quaver 切到同名 Etterna 并恢复游玩。未逐套比对第三方皮肤、实测创意工坊发现或移动端。

- `dotnet run --project tests/Skins` 运行[皮肤短测](../../tests/Skins/Program.cs)，使用替身解码器检查解析、打包、旧菜单字段兼容、切换、恢复、移除、异常包、长条循环音、分层音量、截尾与节拍颜色。`dotnet run --project tests/Play` 检查游玩回放。
- `dotnet run --project tests/Skins -- <皮肤目录、合集或包> ...` 在临时目录逐份检查配置和各键数引用，输出单键和长条主体覆盖率。该命令使用替身解码器，lazer 数据库由 Windows 游戏入口验证。
- `dotnet build game/YokkoNeko.csproj` 后可在 Godot .NET 打开皮肤面板场景按 F6。Windows Debug 2560×1440 用旧版 osu!mania 4K 皮肤副本静音验证了打歌、流速快捷键、点分数暂停、暂停换肤、续玩和原生结算。未逐套验证第三方皮肤、实际听感、移动端或导出包。
