# YOKKO Neko 项目地图

新设备或新会话从这里进入。先读 [AGENTS.md](AGENTS.md)，再按任务定位模块。所有代码路径相对仓库根目录，Godot 的 `res://` 对应 `game/`。

## 当前状态

[正式入口](game/app/windows.tscn)连接首页、曲库、[练习与校准、结算和编辑器](docs/maps/studio.md)、[本机个人数据](docs/maps/studio.md#结算和个人数据)。界面预览见 [UI 地图](docs/maps/ui.md)，导出命令见[平台与换机地图](docs/maps/platforms.md)。

Windows 双击 [启动游戏](启动游戏.bat)，从首页 PLAY 进入 [谱面游玩](docs/maps/play.md)。可直接玩四张内置谱，或打开本机曲库及 [osu!mania、Malody Key、Quaver、Etterna / StepMania、BMS / BMSON、PMS 和 DJMAX 谱面及曲包](docs/maps/charts.md)。Windows x64 可独立运行。Android ARM64 调试包已在模拟器短测。iOS 已有导出预设和原生音频实现，待 macOS 编译和真机验证。

## 按任务找入口

下表的反引号路径表示规划位置。落地后改为指向真实入口文件的相对链接，并更新状态。无需预建空目录。

| 我要改什么 | 从哪里开始 | 职责与相邻模块 | 状态 |
| --- | --- | --- | --- |
| 换电脑、安装工具、运行、导出 | [平台与换机地图](docs/maps/platforms.md) | 工具链、命令、平台状态、验证缺口 | 文档可用 |
| 启动和导航 | [Godot 工程](game/project.godot) · [正式入口](game/app/windows.tscn) | 开发预览和导出包分开装配 | Windows、Android 模拟器已启动 |
| 设置抽屉 | [抽屉场景](game/pages/settings/drawer.tscn) · [UI 地图](docs/maps/ui.md#设置抽屉) | 首页和选曲用 Ctrl+O 或齿轮原地打开同一抽屉，支持分类搜索、逐项还原、调节音量和改键 | Windows 首页与选曲输入短测通过，移动端待验证 |
| 窗口化、全屏和分辨率 | [显示设置](game/app/display_settings.gd) · [操作与验证](docs/maps/ui.md#显示模式与分辨率) | 窗口化、最大化、全屏，保存窗口大小和渲染分辨率，F11 切回原模式 | Windows 实窗短测通过，移动端隐藏 |
| 同步 osu! | [设置面板](game/pages/settings/osu_sync/panel.tscn) · [同步说明](docs/maps/ui.md#同步-osu) · [皮肤库同步](docs/maps/skins.md#自动同步-osu-皮肤) | 首页引导，选择 stable / lazer 来源，挂载曲库，分组跟随键位、全部打歌皮肤、当前皮肤及偏好 | Windows 2K 已验证 lazer 整库导入、stable 样例增量换肤和引导进入选曲。移动端未接入 |
| 快捷键、同步 osu! 键位 | [快捷键面板](game/pages/settings/shortcuts.tscn) · [UI 地图](docs/maps/ui.md#快捷键) | 4K / 7K / 9K、首页、选曲、局内和回放操作，支持鼠标、组合键和多重绑定 | Windows 已验证 lazer 实库、stable 样例、模拟键鼠混合按住的 4K 静音短局 |
| HID 和 MIDI 改键 | [外设键位](game/pages/settings/device_keys.tscn) · [操作、输入与限制](docs/maps/pacing.md#hid-和-midi) · [设备接入](game/app/ControllerInput.cs) | 轨道、单盘双盘和局内操作可同时绑定键盘、手柄和 MIDI | Windows 2K 面板、模拟事件与静音短局通过，实体设备和移动端待测 |
| 界面语言、翻译词条 | [UI 地图](docs/maps/ui.md#界面语言) · [语言入口](game/app/language.gd) · [词条检查](tests/I18n/catalog.gd) · [布局短测](tests/I18n/panels.gd) · [异常分类](src/Runtime/FailureReason.cs) · [报错短测](tests/I18n/issues.gd) | 跟随系统、简体中文、English、한국어、日本語 | Windows 已验证四语切换、重启恢复、字体覆盖、常用页面布局和损坏文件报错，移动端待验 |
| 首页与 UI 调试 | [UI 地图](docs/maps/ui.md) · [首页音乐](docs/maps/ui.md#首页音乐) · [首页](game/pages/home/home.tscn) · [首页预览](game/dev/home_preview.tscn) | 工具栏、设置、播放器快捷键、随机播放和返回续播 | Windows 播放器按键模拟、内置曲与 OSZ 静音短测通过，移动端待验 |
| 选曲界面、收藏夹、曲绘、试听与成绩 | [选曲地图](docs/maps/song-select.md) · [谱面参数](docs/maps/song-select.md#谱面参数) · [谱面预览](docs/maps/song-select.md#谱面预览) · [正式场景](game/pages/song_select/song_select.tscn) · [收藏夹索引](src/Library/Selection/SongPacks.cs) · [2K 独立预览](预览选曲.bat) · [HTML 参考稿](docs/previews/song-select/index.html) | [键鼠选曲和快速浏览](docs/maps/song-select.md#打开与操作)，支持[分组](src/Library/Selection/SongGrouping.cs)、[排序](src/Library/Selection/SongOrdering.cs)、[Mod 搜索](game/pages/play/mods/mod_search.gd)、本地与只读 osu! 收藏夹 | Windows 已短测选曲键鼠操作、六种格式的谱面参数、样例收藏夹与临时曲库，移动端待验证 |
| 键型找谱、连打与失误复盘 | [训练入口与统计口径](docs/maps/training.md) · [全谱概览](game/pages/song_select/overview/overview.tscn) · [连打候选](src/Library/Selection/SongRotation.cs) · [失误片段](game/pages/play/review/misses.tscn) | F3 找谱、全谱选段或连续选曲。可输入目标 BPM，按需开启最高可达准确率，结算点红段看按键轨迹并原地练习 | Windows 2K 静音短谱已验证，移动端和大曲库首轮筛选待验 |
| 分段难度、个人目标与回放标记 | [分段图](docs/maps/training.md#分段难度) · [个人目标](docs/maps/training.md#个人目标) · [回放标记](game/gameplay/ReplayOffsetInk.cs) | F3 或 Ctrl+J 看双手负荷、7K 中键和上次失误，框选后循环练习。Ctrl+G 设置倍率和准确率目标。暂停回放查看逐音符偏差 | Windows 2K 静音短局已验证，原生负荷图限 Windows x64。移动端待验 |
| 段位模式、分曲与过段规则 | [段位地图](docs/maps/dans.md) · [段位选曲](game/pages/dan/browser.tscn) · [识别](src/Library/Dans/DanDirectory.cs) · [规则](src/Core/Dans/DanRuleBook.cs) | 选曲页奖杯或 Alt+D。选段自动试听，点左侧曲目直接练习，点开始挑战按规则过段 | Windows 2K 预览、实库识别、样例试听与单曲短局已验证，移动端待实测 |
| 估算谱面键型和段位 | [选曲键型分析](docs/maps/song-select.md#键型分析) · [键型判别](src/Core/Play/ChartPattern.cs) · [MinaCalc](native/minacalc/adapter.cpp) · [Mixed](platform/windows/Mixed/README.md) | Etterna MSD 七轴雷达图独立显示，Windows x64 用 Mixed 估算 4K Reform、7K Regular 及两种键数的 LN | Windows 已对照上游实谱并短测面板，移动端沿用原有估算路径 |
| 通用控件、字体与动效 | [界面动效](docs/maps/ui.md#界面动效)、[页面转场](game/components/transitions/page_turn.gd)、[菜单按钮](game/components/menu_button.gd)、[界面字体](docs/maps/ui.md#界面字体)、[首页主题](game/themes/home.tres)、[美术来源](docs/art/home.md) | 按钮反馈、页面切换、MiSans、Outfit 与日韩字体、看板娘和舞台背景 | Windows 2K 实窗已检查首页、选曲、设置、编辑器与暂停返回，结算已做样例检查，移动端待验 |
| 打歌皮肤、投皮与挡板 | [皮肤地图](docs/maps/skins.md) · [osu!mania 打歌界面](docs/maps/skins.md#osumania-打歌界面) · [左右对比](docs/maps/skins.md#对比预览) · [皮肤面板](game/pages/skins/skins.tscn) · [暂停时切换皮肤](docs/maps/skins.md#暂停时切换皮肤) | [选曲时切换皮肤](docs/maps/skins.md#选曲时切换皮肤)可调整打歌外观、挡板和投皮。Windows 可导入 osu!、Quaver、Etterna 皮肤，支持目录、合集、预设和 lazer 皮肤库 | Windows 已检查 55 套 osu! 皮肤的三种宽高比、2K 预览及 4K / 7K 暂停换肤续玩，移动端待验 |
| 选曲、开局、暂停、重试、结算 | [游玩地图](docs/maps/play.md) · [暂停与准备时间](docs/maps/play.md#暂停与准备时间) · [选曲与暂停调音](game/pages/play/mixer.tscn) · [重试与结算](docs/maps/play.md#重试与结算) · [PlaySession](src/Runtime/Play/PlaySession.cs) | [局内操作](game/pages/play/round_controls.gd)通过单局驱动使用 [AudioSession](src/Runtime/Audio/AudioSession.cs) 的播放时钟 | Windows 2K 暂停转场、调音、倒数、双长条续按、长按确认与结算静音短测通过，移动端待验证 |
| Mod 选择、变速、谱面转换与挑战 | [Mod 地图](docs/maps/mods.md) · [选曲 MODS 面板](game/pages/play/mods/mods.tscn) · [独立预览](预览MODS.bat) | 4K / 7K Mania，F1 分四列展示 12 个常用 Mod，可展开全部 32 个。仅名称固定英文，支持本地语言搜索、互斥替换提示、集中调参、BPM 对照和[四种键型练习](docs/maps/mods.md#键型练习) | Windows 2K 两种键数逐项点选、四语切换和组合静音短局已验证，移动端待验 |
| 轨道、音符、流速、判定特效、HUD | [PlayField](game/gameplay/PlayField.cs) · [局内判定条](docs/maps/play.md#局内判定条) · [流速自动换算与微调](docs/maps/play.md#流速) | 键盘和多点触控、音符显示、流速和判定反馈，判定条随皮肤自动定位 | Windows 2K 已检查 138 组皮肤与列数组合，三种宽高比、选曲、暂停换肤和六种流速自动换算与预览短测通过，多指待实测 |
| 自定义游玩界面 | [布局编辑器](game/pages/play/hud/editor.tscn) · [操作与限制](docs/maps/play.md#游玩界面布局) · [复制布局](game/pages/play/hud/copy_layout.tscn) | [游玩区域](game/gameplay/hud/PlayArea.cs)和 30 种组件按皮肤与键数独立保存，换肤自动切换，可导入导出、复制布局、重复放置组件、[切换样式](game/pages/play/hud/appearance.tscn)和插入动态文字、图片 | Windows 2K、4K / 7K 短局和双盘 BMS 暂停换肤已验证，触摸为模拟输入，移动端待验 |
| 训练 HUD、分享和本机直播 | [操作与接口](docs/maps/live.md) · [组件](game/gameplay/hud/training/) · [直播设置](game/pages/settings/broadcast.tscn) | 目标、难度曲线、KPS、按键偏差、练习统计、.ynhud、独立 OBS 布局与 WebSocket | Windows 2K、4K / 7K 训练预设和本机接口短测通过，OBS 客户端与移动端真机待验 |
| 谱面格式、时间轴和键音 | [格式地图](docs/maps/charts.md) · [ChartReader](src/Import/ChartReader.cs) · [格式短测](tests/Play/FormatChecks.cs) | 多难度、特殊音符、音频与采样，含 [PMS 九键](docs/maps/charts.md#pms) 和 [DJMAX](docs/maps/charts.md#djmax) | Windows 五个样例包共七个难度及独立 PMS 九键静音开局通过。DJMAX 合成谱与 5B 中轨双键静音短局通过，实谱和移动端待验 |
| BMS / BMSON 导入、转盘与 BGA | [操作与兼容范围](docs/maps/charts.md#bms) · [ORBIT、aerial、GenericTheme 与外部皮肤](docs/maps/skins.md#bms-与-bmson) · [BGA 分层与视频](docs/maps/storyboard.md#bms-与-bmson-的-bga) · [BmsReader](src/Import/BmsReader.cs) · [BmsonReader](src/Import/BmsonReader.cs) · [轨道布局](src/Core/Play/BmsLayout.cs) · [转盘输入](game/gameplay/ScratchControls.cs) · [BmsMix](platform/windows/Audio/Decoding/BmsMix.cs) | 默认 ORBIT，支持 LR2 和 beatoraja 游玩皮肤导入，单侧与双侧谱、手动与自动盘、长盘、音轨切片、分层伴奏、试听与多层 BGA | Windows 2K 单双侧、[aerial 居中判定条与原比例 BGA](tests/Skins/bms_stages.gd)、图集裁切、叠加层、GIF、SWBGA、H.264 和 MPEG-1 失误视频、暂停换肤、模拟触摸与轴输入、离线混音通过，实体盘控和移动真机待验证 |
| SV 变速谱、选曲标记与 NSV 背谱 | [Quaver 变速](docs/maps/play.md#quaver-变速) · [选曲标记与恒速练习](docs/maps/song-select.md#sv-标记) · [预览投影](src/Runtime/Play/PreviewScroll.cs) · [QuaverTiming](src/Import/QuaverTiming.cs) · [ScrollView](src/Core/Play/ScrollView.cs) | 分组 SV、SSF、停速、反向与折返长条。选曲按难度自动识别，F3 可手动标记，搜索 `sv=yes`。底栏 NSV 开启恒速练习，不记成绩 | Quaver 136 张实谱离线通过，Windows 2K 普通和放大预览、NSV 开关已验证，移动端待验证 |
| osu!mania 变速与叠键 | [使用和验证](docs/maps/play.md#osumania-变速与叠键) · [OsuTiming](src/Import/OsuTiming.cs) · [StackedLane](src/Core/Play/StackedLane.cs) | .osu / .osz、红绿线、主 BPM、同轨叠键与长条 | 240 张实谱离线通关，4 处屏外舍入差异，Windows 静音抽查 10 张，移动端待验证 |
| 故事板、背景视频与背景暗度 | [故事板地图](docs/maps/storyboard.md) · [显示偏好](game/app/play_visuals.gd) · [osu!](src/Import/OsuStoryboard.cs) · [BMS / BMSON](src/Import/BmsImages.cs) · [BGA 绘制](game/gameplay/BgaRenderer.cs) · [视频切换](src/Runtime/Play/VideoSequence.cs) · [绘制](game/gameplay/StoryboardCanvas.cs) | [F3 按难度筛选故事板和视频](docs/maps/storyboard.md#选曲筛选)。设置和选曲显示面板可分别开关两者。[Esc 暂停](docs/maps/play.md#暂停与准备时间)可直接调节游玩暗度。支持嵌套循环、触发器、线性光颜色渐变、分层采样与 BGA 多段切换 | Windows 2K 对照 lazer 三张实谱 156 帧，仍有像素差异。筛选、四种开关组合、暗度、H.264 切段与 Overlay 已短测，[Android 视频](docs/maps/platforms.md)通过模拟器原生解码短测，iOS 原生构建和真机待验证 |
| 4K / 7K、长条、判定、计分、回放 | [判定规则与智能转换](docs/maps/judgement.md) · [判定面板](game/pages/play/judgement/judgement.tscn) · [Judgement](src/Core/Play/Judgement.cs) | 默认 osu!mania lazer，按 OD / RANK 匹配。F6 可选 [EZ2AC FNEX](docs/maps/judgement.md#ez2ac-fnex)、[O2Jam](docs/maps/judgement.md#o2jam) 等判定，按规则提供尾判和炸弹开关 | Windows 4K / 7K 短回放、判定面板与设置恢复通过，移动端待验 |
| 自动演奏、回放导入与观看 | [回放地图](docs/maps/replays.md) · [播放操作](docs/maps/replays.md#回放操作) · [回放库](game/pages/song_select/replays/library.tscn) · [自动发现](src/Library/Replays/ReplayLocations.cs) | 选曲文件夹 → 回放库。支持七类来源，缺谱保留、批量去重、原地暂停、逐帧定位与调速 | Windows 2K 自动演奏、影院、回放静音短局和 [osu!mania 逐份复算](docs/maps/replays.md#原成绩与复算)已验证，部分尾判受整数毫秒精度限制。移动端未验证 |
| 扫谱、同步与本地曲库索引 | [曲库地图](docs/maps/library.md) · [osu! 发现](src/Library/OsuLibraryLocations.cs) · [只读挂载](src/Library/LibraryMount.cs) · [YOKKO 索引](src/Library/Index/SongIndexCache.cs) | 首页 B 可挂载 stable 和 lazer、同步新歌、按难度[合并副本](src/Library/OsuCopies.cs)和跨库补齐收藏夹。每来源一份 `.ynlib`，首批可玩，重开后台核对 | Windows 实库首批、三库去重、双库增量和独立进程写入 Realm 已验证。205 张[缺主音频的 osu!mania 谱](docs/maps/charts.md#osumania-虚拟音轨)通过离线开局检查，移动端待验 |
| 搜索和下载谱面 | [下载地图](docs/maps/downloads.md) · [下载页](game/pages/downloads/downloads.tscn) · [切换游戏](game/pages/downloads/game_picker.gd) · [筛选栏](game/pages/downloads/filters.tscn) · [英文快捷筛选](game/pages/downloads/quick_filters.gd) · [结果网格](game/pages/downloads/results_grid.gd) · [谱面卡片](game/pages/downloads/offer.tscn) · [难度预览](game/pages/downloads/difficulty_tip.tscn) · [谱面详情](game/pages/downloads/details.tscn) · [图包目录](platform/online/Downloads/OsuPackCatalog.cs) · [规则菜单](game/pages/downloads/query_rules.tscn) · [筛选语法](src/Runtime/Downloads/ChartQueryParser.cs) · [条件匹配](src/Runtime/Downloads/ChartQuery.cs) · [队列面板](game/pages/downloads/queue_panel.tscn) · [下载队列](src/Runtime/Downloads/DownloadQueue.cs) · [选站](game/pages/downloads/mirror_picker.gd) · [镜像切换](src/Runtime/Downloads/ChartTransfer.cs) · [曲包校验](src/Library/Selection/DownloadedCharts.cs) · [自动入库](src/Library/Selection/DownloadImport.cs) · [浏览器接收](src/Library/Selection/BrowserPackages.cs) | 首页 DOWNLOAD、选曲顶栏下载图标和曲库管理。osu!mania 单曲与图包、BMS、[PMS 9K](docs/maps/charts.md#pms)、Quaver、Etterna、[StepMania](platform/online/Downloads/StepManiaCatalog.cs)（含 ITG / DDR 分类）及 Malody Key 直链。详细视图 2–3 列，紧凑视图 2–4 列，每页最多 32 项。曲绘卡片支持难度预览，详情显示物量和长条占比。可边下载边浏览，查看各项进度，同页和包内切歌、逐层返回。osu! 单曲可选自动或五个镜像 | Windows 验证了组合搜索、封面、视图、导航、断流换站及七个入口和图包的本地 HTTPS 自动入库。外站实际下载并开局覆盖 osu!mania 目录及 BMS、PMS、Etterna、StepMania 外站 ZIP 直链。Quaver 登录下载、Malody 完整外站包和移动端待验 |
| 曲库搜索、成绩持久化 | [SongCatalog](game/bridge/SongCatalog.cs) · [多来源挂载](src/Library/Selection/MountedSongs.cs) · [搜索](src/Library/Selection/SongSearch.cs) · [星级查询](src/Library/Selection/RatedSongQuery.cs) · [SongHistory](src/Library/Selection/SongHistory.cs) | 位图筛选、排序与分组、图包与收藏夹、恢复上次难度、保存 Mod 与判定参数、处理残缺尾行 | Windows 10 万难度[查询短测](docs/maps/library.md#快速验证)、检索对照、[实库搜索](docs/maps/song-select.md#快速验证)与 Godot 页面重开通过，移动端性能待验 |
| 星数、MSD、难度排序和筛选 | [难度算法](docs/maps/stars.md) · [计算入口](src/Core/Play/ChartDifficulty.cs) · [选曲查询](src/Library/Selection/RatedSongQuery.cs) | 默认使用 [osu!mania 星数](src/Core/Play/ManiaStars.cs)，点顶栏可切换 Sunny 或 [Etterna MSD](docs/maps/stars.md#etterna-msd) | Windows 2K 已验证算法切换与区间筛选，MSD 限 Windows x64 |
| 发狂 BMS 难度表 | [选曲入口与缺谱统计](docs/maps/song-select.md#bms-难度表) · [表单读取](src/Import/Tables/BmsTableReader.cs) | Alt+O 打开，浏览等级、查缺谱、定位本地难度 | Windows 已验证两张在线表及本地 JSON，移动端待验 |
| 结算界面与判定明细 | [结算场景](game/pages/play/results/overlay.tscn) · [本局数据](game/bridge/RoundResults.cs) · [独立预览](game/dev/results_preview.tscn) | 分别展示谱面来源和本局判定，按实际档位统计。见[结算和个人数据](docs/maps/studio.md#结算和个人数据) | Windows 2K、720p 预览和 8 组共 14 种判定预设短测通过，移动端待验 |
| 逐键与长条分析、自定义结算、多回放同场 | [详细面板](docs/maps/studio.md#详细面板) · [演奏曲线](game/pages/play/results/board/history.tscn) · [回放对手](docs/maps/replays.md#回放对手) | 结算可编辑布局，点掉血位置回看或练习。回放库可指定对手 | Windows 2K 短局、四人排名与 720p 面板已验证，移动端待验 |
| 七维能力、按数值找谱与偏差散点图 | [精确筛选](docs/maps/training.md#精确筛选) · [个人 Rating](docs/maps/training.md#七维能力) · [框选统计](docs/maps/training.md#偏差散点图) | F3 按七项 MSD、倍率和最佳准确率找谱。4K / 7K 分开统计，[7K 中键](native/minacalc/README.md#7k-中键)按两手负担计入 MSD 和 SSR | Windows x64 原生计算和 2K 静音短局已验证，移动端无 MinaCalc，大曲库待测 |
| 结算模拟与键型表现 | [结算和个人数据](docs/maps/studio.md#结算和个人数据) · [回放试算](src/Runtime/Play/ReplayStudy.cs) · [选曲转谱缓存](docs/maps/stars.md#计算和缓存) | 复用判定器，模拟不写分。4K、7K 分开统计 | Windows 短回放、静音重试和 2K 样例已验证，移动端待验 |
| 区间练习、结算和本地回放 | [功能地图](docs/maps/studio.md) · [回放](docs/maps/replays.md) · [单局计划](src/Runtime/Play/RoundPlan.cs) | [密度与变速图](docs/maps/studio.md#区间练习)支持拖选，F5 打开区间练习和循环 | 短回放和 Windows 静音短局通过 |
| 判定与画面偏移 | [偏移面板](game/pages/play/offset/offset.tscn) · [手动调节](docs/maps/studio.md#偏移调节) · [跟拍测量](docs/maps/studio.md#跟拍测量) · [局内衔接](game/app/play_offsets.gd) | 选曲或游玩按 F7，首页音频设置也可测量全局偏移。支持单难度微调、误差建议与暂停续打 | Windows 2K 界面、原生输出模拟跟拍、4K 静音短局及 4K / 7K 时钟短测通过。真人跟拍与移动端待验 |
| 4K / 7K 编辑器 | [编辑页面](game/pages/editor/editor.tscn) · [草稿](src/Library/Editing/DraftProject.cs) | 多小节、长条、试听、自动保存和 OSZ 导出 | 保存、重开及导出回读通过 |
| 个人数据与联机原型 | [本机统计](game/pages/profile/profile.gd) · [头像与昵称](docs/maps/studio.md#结算和个人数据) · [联机原型](docs/maps/online.md) · [服务端](server/Program.cs) | 点选曲右上角头像查看记录、改昵称或换头像。账号、榜单和房间仅供独立测试 | Windows 已短测头像与昵称保存、重开和成绩显示，移动端待验。正式游戏未接入联机 |
| Windows 音频 | [音频地图](docs/maps/audio.md) · [独占策略](docs/maps/audio.md#打歌优先独占) · [构建与短测](scripts/build-audio.ps1) | WASAPI 共享按设备时钟和剩余帧数调度键音。可选手动打歌优先独占，保留固定独占与 ASIO | [三种共享输出、七键并发](docs/maps/audio.md#键音短测)、独占开局、暂停恢复及回退已静音短测。断连为模拟，声学延迟待测 |
| 帧率、输入与延迟统计 | [帧率与输入地图](docs/maps/pacing.md) · [帧率设置](game/app/frame_pacing.gd) · [局内切档](game/app/frame_controls.gd) · [RoundDriver](src/Runtime/Play/RoundDriver.cs) | Ctrl+O → 显示。桌面 Ctrl+F7 切档，Ctrl+F11 切换帧率读数，局中不按负载降档。绘制时对齐[音符滚动与击键反馈](docs/maps/pacing.md#音符滚动与击键反馈) | Windows 2K [7K 十星密集段短测](docs/maps/pacing.md#7k-密集段短测)已验证 8 倍和不限帧，后台 GPU 高负载下仍可能有长帧。首个和弦、静音短局、键位注册、停帧输入、帧内按放与 4K / 7K 回放通过，硬件端到端延迟待测 |
| 磁轴、快速触发与多键盘 | [测试面板](game/pages/settings/key_test/key_test.tscn) · [输入说明](docs/maps/pacing.md#磁轴与快速触发) · [实时键程](game/pages/settings/key_test/travel_panel.tscn) | 首页设置 → 快捷键，测试连点、齐按和长按。Windows 有线 Falchion Ace 75 HE 可读取 RT 配置、订阅单键键程 | 已实机读取 RT 与触发点，键程订阅已确认，实体移动样本待测 |
| 拖拽导入、文件选择与前后台 | [拖拽入口](docs/maps/library.md#拖拽导入) · [失焦暂停](docs/maps/play.md#失焦与后台运行) · [平台接入表](docs/maps/platforms.md#平台接入表) | 首页和选曲页分辨曲包、目录、皮肤与回放，局内不接收拖放 | Windows 已验证 Godot 窗口信号，Android 模拟器已验证切后台 |
| 测试、构建与打包 | [游玩短测](tests/Play/Program.cs) · [启动脚本](scripts/preview.ps1) · [导出脚本](scripts/export.ps1) · [iOS](scripts/export-ios.sh) | 短谱、回放、增量构建、独立发行包 | Windows 和 Android 已导出，iOS 待 Mac 验证 |
| Windows 跨版本增量更新 | [发布与恢复](docs/maps/updates.md) · [发布脚本](scripts/release-windows.ps1) · [首页更新提示](game/components/update/update.tscn) | GitHub Releases 主源、HTTPS 备用镜像、签名分块和重启回滚 | 两份本地签名包跨版本安装通过，公网镜像已验证分段读取，正式发布后待验双源 |

旧 YOKKO 和 osu!lazer 的本地入口见 [可直接借鉴的项目](AGENTS.md#可直接借鉴的项目)。也可在线查阅 [osu!mania 规则](https://github.com/ppy/osu/tree/master/osu.Game.Rulesets.Mania)和[对应测试](https://github.com/ppy/osu/tree/master/osu.Game.Rulesets.Mania.Tests)。

## 改功能时沿哪条路径查

- **点选歌曲** → 页面发出曲目 ID → Runtime 协调曲库和试听 → 只将最新选择的结果交还页面。封面错误先查卡片复用和异步请求是否过期。
- **开始打歌** → Runtime 固定本局谱面、设置和规则 → 准备资源与索引 → 建立音频时钟映射 → 接收输入。重试不能遗留上一局的任务和按键。
- **判定偏移** → 平台事件时间戳 → Runtime 映射到谱面时间 → Core 处理输入和超时 → HUD 展示结果。仅画面错位时先查表现时间和滚动计算。
- **局内掉帧** → Ctrl+O → 显示 → 开启[帧时间与输入统计](docs/maps/pacing.md#读懂统计) → 可见音符数量与绘制 → 主线程分配和资源上传 → 后台任务竞争。

## 地图维护

1. 新增、移动、删除入口，改变依赖、工具版本、构建命令或平台能力时，同一次改动同步地图。组件内部调整不需要写流水账。
2. 根地图保留按任务查找的入口、职责和状态。模块出现多条独立流程时，在 `docs/maps/<模块>.md` 建子地图，根地图链接过去，子地图链接回来。每项事实只在一处维护。
3. 子地图写明实际入口、状态归属、上下游、最短运行或验证方法和已知限制。优先链接文件或符号，避免容易漂移的行号。路径大小写与磁盘一致。
4. 状态可用“规划、已实现、已验证、受阻”。已验证要标明验证范围，受阻要写明具体条件。平台结果分别记录。交接时只保留下一台设备需要知道的未完成事项，历史交给版本控制。
5. 提交前快速检查改动涉及的相对链接和命令。不要把本地盘符、账号、密钥、设备标识或个人目录写进地图。
