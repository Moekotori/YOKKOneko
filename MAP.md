# YOKKO Neko 项目地图

新设备或新会话从这里进入。先读 [AGENTS.md](AGENTS.md)，再按任务定位模块。所有代码路径相对仓库根目录，Godot 的 `res://` 对应 `game/`。

## 当前状态

[正式入口](game/app/windows.tscn)连接首页、曲库、[练习与校准、结算和编辑器](docs/maps/studio.md)、[个人数据及在线房间](docs/maps/online.md)。界面预览见 [UI 地图](docs/maps/ui.md)，导出命令见[平台与换机地图](docs/maps/platforms.md)。

Windows 双击 [启动游戏](启动游戏.bat)，从首页 PLAY 进入 [谱面游玩](docs/maps/play.md)。可直接玩四张内置谱，或打开本机曲库及 [osu!mania、Malody Key、Quaver、Etterna、BMS / BMSON 谱面和曲包](docs/maps/charts.md)。Windows x64 可独立运行。Android ARM64 调试包已在模拟器短测。iOS 已有导出预设和原生音频实现，待 macOS 编译和真机验证。

## 按任务找入口

下表的反引号路径表示规划位置。落地后改为指向真实入口文件的相对链接，并更新状态。无需预建空目录。

| 我要改什么 | 从哪里开始 | 职责与相邻模块 | 状态 |
| --- | --- | --- | --- |
| 换电脑、安装工具、运行、导出 | [平台与换机地图](docs/maps/platforms.md) | 工具链、命令、平台状态、验证缺口 | 文档可用 |
| 启动和导航 | [Godot 工程](game/project.godot) · [正式入口](game/app/windows.tscn) | 开发预览和导出包分开装配 | Windows、Android 模拟器已启动 |
| 设置抽屉 | [抽屉场景](game/pages/settings/drawer.tscn) · [UI 地图](docs/maps/ui.md#设置抽屉) | 首页默认按 O 从左侧拉出，支持拖动收起、分类搜索、逐项还原、调节音量和改键 | Windows 首页短测通过，移动端待验证 |
| 快捷键、同步 osu! 键位 | [快捷键面板](game/pages/settings/shortcuts.tscn) · [UI 地图](docs/maps/ui.md#快捷键) | 4K / 7K、首页、选曲和局内操作 | Windows 已验证 lazer 实库、stable 样例与 4K 静音短局 |
| HID 和 MIDI 改键 | [外设键位](game/pages/settings/device_keys.tscn) · [操作、输入与限制](docs/maps/pacing.md#hid-和-midi) · [设备接入](game/app/ControllerInput.cs) | 轨道、单盘双盘和局内操作可同时绑定键盘、手柄和 MIDI | Windows 2K 面板、模拟事件与静音短局通过，实体设备和移动端待测 |
| 界面语言、翻译词条 | [UI 地图](docs/maps/ui.md#界面语言) · [语言入口](game/app/language.gd) · [词条检查](tests/I18n/catalog.gd) | 跟随系统、简体中文、English | Windows 已验证设置切换和重启恢复 |
| 首页与 UI 调试 | [UI 地图](docs/maps/ui.md) · [首页](game/pages/home/home.tscn) · [首页预览](game/dev/home_preview.tscn) | 首页、工具栏、设置与试听 | Windows 正式入口已接选曲 |
| 选曲界面、图包、曲绘、试听与成绩 | [选曲地图](docs/maps/song-select.md) · [正式场景](game/pages/song_select/song_select.tscn) · [图包索引](src/Library/Selection/SongPacks.cs) · [2K 独立预览](预览选曲.bat) · [HTML 参考稿](docs/previews/song-select/index.html) | Tab 按目录、压缩包、osu! 收藏夹或 lazer 谱集浏览。支持包内选曲、历史成绩和试听 | Windows 2K 实机已验证图包浏览与 ZIP 内 OSZ 静音开局 |
| 估算谱面键型 | [选曲键型分析](docs/maps/song-select.md#键型分析) · [键型判别](src/Core/Play/ChartPattern.cs) · [MinaCalc](native/minacalc/adapter.cpp) | 主次键型保留英文原名，点选展开 Etterna MSD 七轴雷达图 | Windows 2K 已验证 4K、7K、调速和折叠，移动端仅按音符估算，未实测 |
| 通用控件、字体与动效 | [菜单按钮](game/components/menu_button.gd)、[界面字体](docs/maps/ui.md#界面字体)、[首页主题](game/themes/home.tres)、[美术来源](docs/art/home.md) | 按钮反馈、MiSans 与 Outfit、看板娘和舞台背景 | Windows 2K 已检查首页、设置和选曲 |
| 轨道皮肤、投皮、挡板与界面 | [皮肤地图](docs/maps/skins.md) · [皮肤面板](game/pages/skins/skins.tscn) · [暂停时切换皮肤](docs/maps/skins.md#暂停时切换皮肤) | Windows 一键导入 osu!、Quaver 和 Etterna 皮肤，支持目录、合集、预设与 lazer 皮肤库。4K / 7K 列表标注来源，支持 Etterna 实时 Lua 回调、3D 模型与 Quaver V2 页面布局 | Windows 已验证样例导入、动态预览、页面切换与暂停换肤，兼容范围见子地图 |
| 选曲、开局、暂停、重试、结算 | [游玩地图](docs/maps/play.md) · [暂停与准备时间](docs/maps/play.md#暂停与准备时间) · [PlaySession](src/Runtime/Play/PlaySession.cs) | 复用 [AudioSession](src/Runtime/Audio/AudioSession.cs) 的播放时钟 | Windows 2K 暂停页与静音短局已验证 |
| Mod 选择、变速、谱面转换与挑战 | [Mod 地图](docs/maps/mods.md) · [选曲 Mod 弹窗](game/pages/play/mods/mods.tscn) · [独立预览](预览MODS.bat) | 4K / 7K Mania、32 个分组图标、参数和单局规则 | Windows 已逐项验证两种键数的 32 个 Mod 和组合静音短局 |
| 轨道、音符、流速、判定特效、HUD | [PlayField](game/gameplay/PlayField.cs) · [Mania / Etterna 流速调节](docs/maps/play.md#流速) | 键盘和多点触控、音符显示、流速和判定反馈 | Windows 已验证单位切换与微调，多指待实测 |
| 谱面格式、时间轴和键音 | [格式地图](docs/maps/charts.md) · [ChartReader](src/Import/ChartReader.cs) · [格式短测](tests/Play/FormatChecks.cs) | 五种来源、多难度、特殊音符、音频与采样 | Windows 五个样例包共七个难度静音开局通过 |
| BMS / BMSON 导入与转盘 | [操作与兼容范围](docs/maps/charts.md#bms) · [内置 aerial 与 GenericTheme 皮肤](docs/maps/skins.md#bms-与-bmson) · [BmsReader](src/Import/BmsReader.cs) · [BmsonReader](src/Import/BmsonReader.cs) · [轨道布局](src/Core/Play/BmsLayout.cs) · [转盘输入](game/gameplay/ScratchControls.cs) · [BmsMix](platform/windows/Audio/Decoding/BmsMix.cs) | 默认 aerial，单侧与双侧谱、手动与自动盘、长盘、音轨切片、分层伴奏与试听 | Windows 2K 单双侧、图片 BGA、暂停换肤、模拟触摸与轴输入、离线混音通过，实体盘控和移动真机待验证 |
| Quaver 变速谱 | [使用和验证](docs/maps/play.md#quaver-变速) · [QuaverTiming](src/Import/QuaverTiming.cs) · [ScrollView](src/Core/Play/ScrollView.cs) | .qua / .qp、分组 SV、SSF、停速、反向与折返长条 | 136 张实谱离线通过，Windows 4K / 7K 静音抽查，移动端待验证 |
| osu!mania 变速与叠键 | [使用和验证](docs/maps/play.md#osumania-变速与叠键) · [OsuTiming](src/Import/OsuTiming.cs) · [StackedLane](src/Core/Play/StackedLane.cs) | .osu / .osz、红绿线、主 BPM、同轨叠键与长条 | 240 张实谱离线通关，4 处屏外舍入差异，Windows 静音抽查 10 张，移动端待验证 |
| 故事板、背景视频与背景暗度 | [故事板地图](docs/maps/storyboard.md) · [显示偏好](game/app/play_visuals.gd) · [osu!](src/Import/OsuStoryboard.cs) · [BMS / BMSON](src/Import/BmsImages.cs) · [视频切换](src/Runtime/Play/VideoSequence.cs) · [绘制](game/gameplay/StoryboardCanvas.cs) | 首页显示、选曲齿轮和 F5 共用故事板开关及游玩暗度。支持嵌套循环、触发器、线性光颜色渐变、分层采样与 BGA 多段切换 | Windows 2K 对照 lazer 三张实谱 156 帧，仍有像素差异。开关、暗度、H.264 切段与 Overlay 已短测，移动端视频待接入 |
| 4K / 7K、长条、判定、计分、回放 | [判定规则与智能转换](docs/maps/judgement.md) · [判定面板](game/pages/play/judgement/judgement.tscn) · [Judgement](src/Core/Play/Judgement.cs) | 所有规则默认按 OD / RANK 智能转换，F6 调整或重置 Neko、BMS、osu!mania、Malody、Etterna 等规则 | Windows 4K / 7K 短回放、设置恢复和 4K OD9 静音开局已验证 |
| 导入外部回放、自动切换判定 | [回放地图](docs/maps/replays.md) · [ReplayReader](src/Import/Replays/ReplayReader.cs) · [曲库匹配](src/Library/ReplayFiles.cs) | osu!mania、Malody Key、Quaver、Etterna 原始输入 | 四种格式短测通过，Windows 静音回放验证，不写入个人成绩 |
| 扫谱、同步与本地曲库索引 | [曲库地图](docs/maps/library.md) · [osu! 发现](src/Library/OsuLibraryLocations.cs) · [只读挂载](src/Library/LibraryMount.cs) · [YOKKO 索引](src/Library/Index/SongIndexCache.cs) | 首页 B 可合并挂载 stable 和 lazer、同步新歌、按难度去重和跨库补齐收藏夹。每来源一份 `.ynlib`，首批可玩，重开后台核对 | Windows 实库合并首批、临时双库增量和独立进程写入 Realm 已验证。移动端待验 |
| 搜索和下载谱面 | [下载地图](docs/maps/downloads.md) · [下载页](game/pages/downloads/downloads.tscn) · [切换游戏](game/pages/downloads/game_picker.gd) · [筛选栏](game/pages/downloads/filters.tscn) · [结果网格](game/pages/downloads/results_grid.gd) · [谱面详情](game/pages/downloads/details.tscn) · [图包目录](platform/online/Downloads/OsuPackCatalog.cs) · [筛选语法](src/Runtime/Downloads/ChartQuery.cs) · [选站](game/pages/downloads/mirror_picker.gd) · [镜像切换](src/Runtime/Downloads/ChartTransfer.cs) · [曲包入库](src/Library/Selection/DownloadedCharts.cs) | 首页 DOWNLOAD、PLAY 顶栏和曲库管理。osu!mania 单曲与图包、BMS、Quaver、Etterna 目录及 Malody Key 直链。2–4 列，每页最多 32 项。详情可看完整封面、切换难度、查看长条占比，在同页或图包内切歌并逐层返回。osu! 单曲可选自动或五个镜像 | Windows 已验证目录、筛选、返回、本地 HTTPS 断流换站，合成 OSZ 和嵌套 ZIP 入库。外站完整传包及移动端待验证 |
| 曲库搜索、成绩持久化 | [SongCatalog](game/bridge/SongCatalog.cs) · [多来源挂载](src/Library/Selection/MountedSongs.cs) · [搜索](src/Library/Selection/SongSearch.cs) · [SongHistory](src/Library/Selection/SongHistory.cs) | 位图筛选、图包与收藏夹、恢复上次难度、保存 Mod 与判定参数、处理残缺尾行 | 10 万难度[查询短测](docs/maps/library.md#快速验证)、检索对照与 Godot 页面重开通过 |
| 星数、难度排序和星数筛选 | [星数地图](docs/maps/stars.md) · [计算入口](src/Core/Play/ChartDifficulty.cs) · [选曲查询](src/Library/Selection/RatedSongQuery.cs) | 默认使用 sunnyxxy 的 Star Rating Rebirth，F5 可切换 Neko | Windows 4K / 7K 原速、DT、HT 对照及 2K 选曲短测通过，移动端待验 |
| 调校、练习、结算和本地回放 | [功能地图](docs/maps/studio.md) · [回放](docs/maps/replays.md) · [单局计划](src/Runtime/Play/RoundPlan.cs) | F5、倍速、区间循环、误差分布、历史对比 | 短回放和 Windows 静音短局通过 |
| 判定与画面偏移 | [偏移面板](game/pages/play/offset/offset.tscn) · [手动调节](docs/maps/studio.md#偏移调节) · [跟拍测量](docs/maps/studio.md#跟拍测量) · [局内衔接](game/app/play_offsets.gd) | 选曲或游玩按 F7，首页音频设置也可测量全局偏移。支持单难度微调、误差建议与暂停续打 | Windows 2K 界面、原生输出模拟跟拍、4K 静音短局及 4K / 7K 时钟短测通过。真人跟拍与移动端待验 |
| 4K / 7K 编辑器 | [编辑页面](game/pages/editor/editor.tscn) · [草稿](src/Library/Editing/DraftProject.cs) | 多小节、长条、试听、自动保存和 OSZ 导出 | 保存、重开及导出回读通过 |
| 个人数据、账号、榜单和房间 | [在线地图](docs/maps/online.md) · [在线界面](game/pages/online/) · [服务端](server/Program.cs) | 本地成长记录、双人至八人同谱开局、服务端复算 | 本机双客户端已测，未上线 |
| Windows 音频 | [音频地图](docs/maps/audio.md) · [独占策略](docs/maps/audio.md#打歌优先独占) · [构建与短测](scripts/build-audio.ps1) | WASAPI 共享按设备时钟和剩余帧数调度键音。可选手动打歌优先独占，保留固定独占与 ASIO | [三种共享输出、七键并发](docs/maps/audio.md#键音短测)、独占开局、暂停恢复及回退已静音短测。断连为模拟，声学延迟待测 |
| 帧率、输入与延迟统计 | [帧率与输入地图](docs/maps/pacing.md) · [帧率设置](game/app/frame_pacing.gd) · [RoundDriver](src/Runtime/Play/RoundDriver.cs) | F5 调整帧率与前台键盘采集。桌面手动局自动调节帧率，Windows 绘制前更新键灯 | Windows 2K 静音短局、键位注册、停帧输入、帧内按放与 4K / 7K 回放通过，硬件端到端延迟待测 |
| 磁轴、快速触发与多键盘 | [测试面板](game/pages/settings/key_test/key_test.tscn) · [输入说明](docs/maps/pacing.md#磁轴与快速触发) · [实时键程](game/pages/settings/key_test/travel_panel.tscn) | 首页设置 → 快捷键，测试连点、齐按和长按。Windows 有线 Falchion Ace 75 HE 可读取 RT 配置、订阅单键键程 | 已实机读取 RT 与触发点，键程订阅已确认，实体移动样本待测 |
| 拖拽导入、文件选择与前后台 | [拖拽入口](docs/maps/library.md#拖拽导入) · [游玩页](game/pages/play/play.gd) · [平台接入表](docs/maps/platforms.md#平台接入表) | 首页和选曲页分辨曲包、目录、皮肤与回放，局内不接收拖放 | Windows 已验证 Godot 窗口信号，Android 模拟器已验证切后台 |
| 测试、构建与打包 | [游玩短测](tests/Play/Program.cs) · [启动脚本](scripts/preview.ps1) · [导出脚本](scripts/export.ps1) · [iOS](scripts/export-ios.sh) | 短谱、回放、增量构建、独立发行包 | Windows 和 Android 已导出，iOS 待 Mac 验证 |
| Windows 跨版本增量更新 | [发布与恢复](docs/maps/updates.md) · [发布脚本](scripts/release-windows.ps1) · [首页更新提示](game/components/update/update.tscn) | GitHub Releases 主源、HTTPS 备用镜像、签名分块和重启回滚 | 两份本地签名包跨版本安装通过，公网镜像已验证分段读取，正式发布后待验双源 |

旧 YOKKO 和 osu!lazer 的本地入口见 [可直接借鉴的项目](AGENTS.md#可直接借鉴的项目)。也可在线查阅 [osu!mania 规则](https://github.com/ppy/osu/tree/master/osu.Game.Rulesets.Mania)和[对应测试](https://github.com/ppy/osu/tree/master/osu.Game.Rulesets.Mania.Tests)。

## 改功能时沿哪条路径查

- **点选歌曲** → 页面发出曲目 ID → Runtime 协调曲库和试听 → 只将最新选择的结果交还页面。封面错误先查卡片复用和异步请求是否过期。
- **开始打歌** → Runtime 固定本局谱面、设置和规则 → 准备资源与索引 → 建立音频时钟映射 → 接收输入。重试不能遗留上一局的任务和按键。
- **判定偏移** → 平台事件时间戳 → Runtime 映射到谱面时间 → Core 处理输入和超时 → HUD 展示结果。仅画面错位时先查表现时间和滚动计算。
- **局内掉帧** → F5 开启[帧时间与输入统计](docs/maps/pacing.md#读懂统计) → 可见音符数量与绘制 → 主线程分配和资源上传 → 后台任务竞争。

## 地图维护

1. 新增、移动、删除入口，改变依赖、工具版本、构建命令或平台能力时，同一次改动同步地图。组件内部调整不需要写流水账。
2. 根地图保留按任务查找的入口、职责和状态。模块出现多条独立流程时，在 `docs/maps/<模块>.md` 建子地图，根地图链接过去，子地图链接回来。每项事实只在一处维护。
3. 子地图写明实际入口、状态归属、上下游、最短运行或验证方法和已知限制。优先链接文件或符号，避免容易漂移的行号。路径大小写与磁盘一致。
4. 状态可用“规划、已实现、已验证、受阻”。已验证要标明验证范围，受阻要写明具体条件。平台结果分别记录。交接时只保留下一台设备需要知道的未完成事项，历史交给版本控制。
5. 提交前快速检查改动涉及的相对链接和命令。不要把本地盘符、账号、密钥、设备标识或个人目录写进地图。
