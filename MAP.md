# YOKKO Neko 项目地图

新设备或新会话从这里进入。先读 [AGENTS.md](AGENTS.md)，再按任务定位模块。所有代码路径相对仓库根目录，Godot 的 `res://` 对应 `game/`。

## 当前状态

[首页工程](game/project.godot)和 [Windows 原生音频](docs/maps/audio.md)已接通。参见 [UI 地图](docs/maps/ui.md) 和[平台与换机地图](docs/maps/platforms.md)。

Windows 双击 [启动游戏](启动游戏.bat)，从首页 PLAY 进入 [4K / 7K 谱面游玩](docs/maps/play.md)。可直接玩四张内置谱，或打开本机曲库及 [osu!mania、Malody Key、Quaver、Etterna 谱面和曲包](docs/maps/charts.md)。Android 和 iOS 的音频接入、导出和真机验证待做。

## 按任务找入口

下表的反引号路径表示规划位置。落地后改为指向真实入口文件的相对链接，并更新状态。无需预建空目录。

| 我要改什么 | 从哪里开始 | 职责与相邻模块 | 状态 |
| --- | --- | --- | --- |
| 换电脑、安装工具、运行、导出 | [平台与换机地图](docs/maps/platforms.md) | 工具链、命令、平台状态、验证缺口 | 文档可用 |
| 启动和导航 | [Godot 工程](game/project.godot) · [Windows 入口](game/app/windows.tscn) | 平台装配与首页 | Windows 首页已实现 |
| 设置抽屉 | [抽屉场景](game/pages/settings/drawer.tscn) · [UI 地图](docs/maps/ui.md#设置抽屉) | 首页默认按 O，分类搜索、百分比输入、逐项还原与左栏试听 | Windows 首页短测通过，移动端待验证 |
| 快捷键、同步 osu! 键位 | [快捷键面板](game/pages/settings/shortcuts.tscn) · [UI 地图](docs/maps/ui.md#快捷键) | 4K / 7K、首页、选曲和局内操作 | Windows 已验证 lazer 实库、stable 样例与 4K 静音短局 |
| 界面语言、翻译词条 | [UI 地图](docs/maps/ui.md#界面语言) · [语言入口](game/app/language.gd) · [词条检查](tests/I18n/catalog.gd) | 跟随系统、简体中文、English | Windows 已验证设置切换和重启恢复 |
| 首页与 UI 调试 | [UI 地图](docs/maps/ui.md) · [首页](game/pages/home/home.tscn) · [首页预览](game/dev/home_preview.tscn) | 首页、工具栏、设置与试听 | Windows 正式入口已接选曲 |
| 选曲界面、曲绘、试听与成绩 | [选曲地图](docs/maps/song-select.md) · [正式场景](game/pages/song_select/song_select.tscn) · [2K 独立预览](预览选曲.bat) · [HTML 参考稿](docs/previews/song-select/index.html) | 搜索、切歌、切难度、查看多条成绩，试听与开局交接 | Windows 实机 2K 静音短局和样例交互已验证 |
| 通用控件、动效 | [菜单按钮](game/components/menu_button.gd)、[首页主题](game/themes/home.tres)、[美术来源](docs/art/home.md) | 按钮反馈、字体、原版看板娘和海边场景 | 首页已实现 |
| 轨道皮肤、投皮、挡板与界面 | [皮肤地图](docs/maps/skins.md) · [皮肤面板](game/pages/skins/skins.tscn) | osu! 目录、合集、预设、lazer 皮肤库与 Etterna 导入，4K / 7K 挡板、舞台、HUD、菜单和打击音 | Windows 已短测本地 113 个 osu! 键位组合，缺图与平台限制见子地图 |
| 选曲、开局、暂停、重试、结算 | [游玩地图](docs/maps/play.md) · [PlaySession](src/Runtime/Play/PlaySession.cs) | 复用 [AudioSession](src/Runtime/Audio/AudioSession.cs) 的播放时钟 | Windows 静音短局已验证 |
| Mod 选择、变速、谱面转换与挑战 | [Mod 地图](docs/maps/mods.md) · [选曲 Mod 弹窗](game/pages/play/mods/mods.tscn) · [独立预览](预览MODS.bat) | 4K / 7K Mania、配置记忆、单局规则和倍率 | Windows 组合短局已验证 |
| 轨道、音符、流速、判定特效、HUD | [PlayField](game/gameplay/PlayField.cs) · [Mania / Etterna 流速调节](docs/maps/play.md#流速) | 键盘和多点触控、音符显示、流速和判定反馈 | Windows 已验证单位切换与微调，多指待实测 |
| 谱面格式、时间轴和键音 | [格式地图](docs/maps/charts.md) · [ChartReader](src/Import/ChartReader.cs) · [格式短测](tests/Play/FormatChecks.cs) | 四种来源、多难度、特殊音符、音频与采样 | Windows 五个样例包共七个难度静音开局通过 |
| Quaver 变速谱 | [使用和验证](docs/maps/play.md#quaver-变速) · [QuaverTiming](src/Import/QuaverTiming.cs) · [ScrollView](src/Core/Play/ScrollView.cs) | .qua / .qp、分组 SV、SSF、停速、反向与折返长条 | 136 张实谱离线通过，Windows 4K / 7K 静音抽查，移动端待验证 |
| 4K / 7K、长条、判定、计分、回放 | [PlayChart](src/Core/Play/PlayChart.cs) · [Judgement](src/Core/Play/Judgement.cs) | 确定性规则，跨平台共用 | 时间戳回放短测通过，回放存档待做 |
| 扫谱、同步 osu! 曲库、读取谱面详情 | [曲库地图](docs/maps/library.md) · [LibraryMount](src/Library/LibraryMount.cs) | BMS、OSZ、stable 数据库与 Songs 核对、lazer 只读挂载、曲包和收藏夹同步 | Windows 实库挂载和样本同步通过 |
| 曲库搜索、成绩持久化 | [SongCatalog](game/bridge/SongCatalog.cs) · [SongIndex](src/Library/Selection/SongIndex.cs) · [SongHistory](src/Library/Selection/SongHistory.cs) | 按格式和键数筛选，按谱面与难度记录本地成绩 | Windows 混合目录筛选通过，回放存档待做 |
| Windows 音频 | [音频地图](docs/maps/audio.md) · [构建与短测](scripts/build-audio.ps1) | WASAPI 共享、独占与 ASIO，自动低延迟与手动缓冲 | 已验证静音开流、延迟对照和七键并发短测 |
| 输入、文件选择、前后台 | [游玩页](game/pages/play/play.gd) · [平台接入表](docs/maps/platforms.md#平台接入表) | 选文件、失焦暂停、清理按键 | Windows 已实现 |
| 测试、构建与打包 | [游玩短测](tests/Play/Program.cs) · [启动脚本](scripts/preview.ps1) | 短谱、回放样本、增量构建入口 | Windows 开发版已验证，导出待做 |

旧 YOKKO 和 osu!lazer 的本地入口见 [可直接借鉴的项目](AGENTS.md#可直接借鉴的项目)。也可在线查阅 [osu!mania 规则](https://github.com/ppy/osu/tree/master/osu.Game.Rulesets.Mania)和[对应测试](https://github.com/ppy/osu/tree/master/osu.Game.Rulesets.Mania.Tests)。

## 改功能时沿哪条路径查

- **点选歌曲** → 页面发出曲目 ID → Runtime 协调曲库和试听 → 只将最新选择的结果交还页面。封面错误先查卡片复用和异步请求是否过期。
- **开始打歌** → Runtime 固定本局谱面、设置和规则 → 准备资源与索引 → 建立音频时钟映射 → 接收输入。重试不能遗留上一局的任务和按键。
- **判定偏移** → 平台事件时间戳 → Runtime 映射到谱面时间 → Core 处理输入和超时 → HUD 展示结果。仅画面错位时先查表现时间和滚动计算。
- **局内掉帧** → 可见音符数量与绘制 → 主线程分配和资源上传 → 后台任务竞争。先确认是哪一段耗时，再优化。

## 地图维护

1. 新增、移动、删除入口，改变依赖、工具版本、构建命令或平台能力时，同一次改动同步地图。组件内部调整不需要写流水账。
2. 根地图保留按任务查找的入口、职责和状态。模块出现多条独立流程时，在 `docs/maps/<模块>.md` 建子地图，根地图链接过去，子地图链接回来。每项事实只在一处维护。
3. 子地图写明实际入口、状态归属、上下游、最短运行或验证方法和已知限制。优先链接文件或符号，避免容易漂移的行号。路径大小写与磁盘一致。
4. 状态可用“规划、已实现、已验证、受阻”。已验证要标明验证范围，受阻要写明具体条件。平台结果分别记录。交接时只保留下一台设备需要知道的未完成事项，历史交给版本控制。
5. 提交前快速检查改动涉及的相对链接和命令。不要把本地盘符、账号、密钥、设备标识或个人目录写进地图。
