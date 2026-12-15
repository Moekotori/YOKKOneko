# UI 规划与预览

[返回项目地图](../../MAP.md) · [预览首页](../../预览首页.bat) · [轨道皮肤与投皮](skins.md) · [打开编辑器](../../打开编辑器.bat)

目标是随时打开真实页面，停在关心的状态上反复调整。优先在 Godot 里预览正式组件。只有需要快速比较差异很大的美术方向时，才考虑一次性静态稿或 HTML 草图。

## 首页实机预览

使用 Godot 4.6.3 .NET。在其他机器上将环境变量 `GODOT4` 指向编辑器可执行文件，或将 `godot` 放入 PATH。Windows 双击根目录的预览脚本，或运行 `./scripts/preview.ps1 -Lab`。也可在 Godot 打开 [Project](../../game/project.godot)，选中 [home_preview.tscn](../../game/dev/home_preview.tscn) 按 F6。预览使用 Godot 自带播放器，原生音频另见[音频地图](audio.md)。

- **F1** 开关可拖动的调试面板，调整看板娘、菜单比例和入场时间。只影响本次预览。满意后在 [Home](../../game/pages/home/home.tscn) 根节点保存对应导出属性。
- **F2** 触发看板娘互动，**F3** 隐藏或显示看板娘，**F4** 重播入场。正式首页不加载该面板。
- **Enter** 进入选曲预览，**P** 播放或暂停，**← / →** 切歌，**M** 静音，**F11** 切换全屏。Esc 关闭弹窗，在主页按住 2 秒退出。
- **E** 编辑器，**B** 谱面管理，**O** 设置，**L** 在线。点字标收起菜单，再点或按 Esc 恢复。播放时[字标](../../game/pages/home/rhythm_logo.gd)依据当前样曲 BPM 和播放位置轻跳，暂停或关闭界面动效时停用。

| 调整内容 | 负责位置 | 范围 |
| --- | --- | --- |
| 画面比例和菜单 | [首页脚本](../../game/pages/home/home.gd) | 1920×1080 基准，按宽高比重排。16:9 看板娘可见高度约占 46%，随桌面锚点缩放 |
| 右下角工具 | [工具栏场景](../../game/pages/home/tools.tscn) | 时间、谱面管理、设置、声音、全屏和退出。移动端隐藏桌面专属操作 |
| 头像、在线、选曲、退出 | [入口弹窗](../../game/pages/home/sheet.gd) | 玩家数据仅预览，联机待开放。独立预览仅试听，Windows 正式入口见[谱面游玩](play.md) |
| 谱面管理、编辑器 | [草稿网格](../../game/pages/home/draft.gd) | 切换两首样曲并编辑单小节 4K 草稿，仅会话内保留。未接入外部曲库和保存导出 |
| 歌曲和看板娘 | [播放器](../../game/pages/home/player.gd) · [互动](../../game/pages/home/mascot.gd) · [素材说明](../art/home.md) | 点击封面进入音乐盒，点击进度条定位，点击原版看板娘换台词 |

## 设置抽屉

首页按 **O** 或点右下角齿轮。点左侧分类或按 **Ctrl+1 / 2 / 3** 滚到音频、显示、外观。滚动时收起插画，保留搜索框。直接输入文字即可搜索，空格分隔的多个词需同时匹配，例如 `音频 ASIO`。**/** 或 **Ctrl+F** 重新聚焦。**Esc** 先退出搜索或「已修改」，再按关闭。也可点左上角返回或抽屉外的背景。

- [抽屉场景](../../game/pages/settings/drawer.tscn)可按 F6 单独预览。[抽屉脚本](../../game/pages/settings/drawer.gd)连接控件与首页，[分类列表](../../game/pages/settings/sections.gd)处理滚动、搜索和还原按钮。[主题](../../game/pages/settings/drawer.tres)和[开关](../../game/pages/settings/switch.gd)负责控件外观。新增选项时把搜索别名写入行节点的 `metadata/keywords`。
- 「已修改」只列出抽屉内偏离默认值的偏好。点金色箭头可单独还原。[首页](../../game/pages/home/home.gd)沿用 `user://home.cfg` 保存首页音量、静音、界面动效、看板娘显隐和大小。全屏跟随当前窗口。底栏复用[首页播放器](../../game/pages/home/player.gd)与[波形](../../game/pages/home/waveform.gd)，可切歌、暂停、拖动定位。
- [Windows 入口](../../game/app/windows.gd)接入[音频输出](audio.md)与[轨道皮肤](skins.md)，两个子面板分别管理自己的配置，不参与抽屉还原。音频行显示已配置的后端和采样率，实际输出参数见子面板。首页独立预览中这两项禁用。
- Windows 已检查 1280×720 和 1920×1080 布局、分类跳转、搜索、逐项还原和子面板入口。试听控制使用静音驱动短测，移动端触控与安全区待真机验证。

## 界面语言

按 **O → 显示 → 语言**，也可搜 `language` 或「语言」。[设置抽屉](../../game/pages/settings/drawer.gd)支持按当前语言的名称和中英文关键词筛选。[语言入口](../../game/app/language.gd)在场景启动前读取 `user://language.cfg`。默认跟随系统，中文区域使用简体中文，其他区域使用英语。手动选择立即生效，当前语言由 Godot 的 TranslationServer 管理。

- 在[简中](../../game/i18n/zh_CN.po)和[英文](../../game/i18n/en.po)中同步添加 `模块.用途` 键。添加新语言时在[工程配置](../../game/project.godot)注册 PO，同步维护语言入口的选项和系统匹配规则。
- 静态控件直接写键。动态文本先用 GDScript 的 `tr()` 或 C# 的 `Tr()` 翻译模板，再填参数。常驻组件在 `NOTIFICATION_TRANSLATION_CHANGED` 时刷新已格式化的文本。曲名、设备名和皮肤名保留原文。
- 从仓库根目录运行 `godot --headless --path game -s ../tests/I18n/catalog.gd`，用[词条检查](../../tests/I18n/catalog.gd)核对语言包注册、键、占位符及源码中的键引用。英文为缺词时的回退语言。
- 运行 `godot --headless --path game -s ../tests/I18n/switch.gd`，用[场景短测](../../tests/I18n/switch.gd)检查语言匹配、设置搜索、首页标题、试听 BPM 和缓冲选项。短测只切换当前进程语言，不改玩家偏好。
- Windows 已验证设置抽屉即时切换、搜索和隔离配置下的重启恢复。底层异常可能按原文显示，独立 HTML 样稿未接入，移动端待实测。

## 深色选曲 HTML 预览

桌面默认以 **2560×1440（2K）** 预览完整画面。Windows 双击[全屏预览选曲](../../全屏预览选曲.bat)，使用 Chrome 或 Edge 独立浏览器配置，按 F11 切换全屏。也可以直接打开[选曲 HTML](../previews/song-select/index.html)，无需安装依赖或启动服务。窗口适配检查另做。

- 上下键、右侧列表滚轮、滑动或底栏前后键切歌，左右键切难度，Enter 或底栏 PLAY 预览选择。按 / 搜索，F 收藏，F1 选模组，F2 随机，Shift + F2 撤回随机，P 试听。点击中间曲绘或按 V 临时隐藏界面，再点一次或按 Esc 返回。右上角设置可调背景遮罩或减少动效。
- 预览界面使用英文，保留曲名原文。左上角常驻谱师和当前难度详情，TAP 与 HOLD 分别为单键和长条数。有成绩的难度提供十条样例记录，2K 桌面首屏显示五条，左侧独立滚动。点 Score 或 Recent 切换排序，月桂标识最高分。
- [样例数据](../previews/song-select/songs.js)提供 9 首歌和 25 张示例谱面，仅 Blue Signal 与 Waterfall 含试听片段。成绩和游玩历史是示例，收藏只在本次打开期间保留。HTML 不扫描曲库，不启动游戏。[Windows 游玩](play.md)仍使用 Godot 选曲组件。
- [样式](../previews/song-select/style.css)控制曲绘遮罩、选中位移和难度排版。[交互](../previews/song-select/select.js)负责搜索、筛选、选曲及浏览器试听。参考本机 osu!lazer `69de74737e` 的 SongSelect、BeatmapCarousel、PanelBeatmapSet 和 PanelBeatmap，独立实现展开、难度色和连切反馈。另见[预览素材](../art/song-select.md)。

## 选曲页与后续设计

先做一张歌曲卡片，再把它放进可滚动的选曲页。用这一屏同时判断字体、插画可读性、选中反馈、键盘连切和触摸手感。旧版的全屏谱面壁纸与纸张卡片仅作为第一轮视觉参考，配色和装饰尚未定稿。

| 区域 | 桌面布局建议 | 手机横屏建议 |
| --- | --- | --- |
| 背景 | 当前曲目壁纸铺满，中央留出插画焦点，局部压暗文字下方 | 按焦点裁切，兼顾刘海与圆角 |
| 左侧 | 曲名、作者、难度和个人最佳，排行可收起 | 优先保留曲名、难度，排行点开再看 |
| 右侧 | 搜索、4K / 7K 筛选、带横图的歌曲列表 | 增大触控区，手指拖动列表不触发开局 |
| 底部 | 返回、Mods、开始，显示对应快捷键 | 常用操作放在安全区内，隐藏键盘提示 |

上下键或单击切歌，回车或点开始确认。悬浮只给视觉反馈，选中状态独立保留。连切时先更新卡片与文字，只显示最后一次选择的背景。Windows [正式游玩页](../../game/pages/play/play.tscn)已接音频与判定，当前复用四行按钮分页展示。

## 随时调试的最短路径

1. 规划入口为 `game/dev/song_select_preview.tscn`。开发者打开后按 F6 运行当前场景，直接实例化 `game/pages/song_select/song_select.tscn`。预览只提供示例数据和调试控件，布局与动画只有一份实现。
2. 先用 Godot 自带的 Inspector、场景同步和脚本同步。将卡片高度、间距、选中位移、动效时长、背景遮罩强度等常调参数集中在组件导出属性或 Theme 资源。Remote 检视器用来试值，满意后回到本地场景或资源保存。
3. 预览可切换普通列表、超长中日英曲名、缺封面、空结果和快速连续切歌。重放入场动效时保留当前选曲。只有反复手动操作确实费时，才增加专用调试面板。
4. 检查 1920×1080、1280×720 和手机横屏 20:9。窄屏看文字截断和开始按钮，触屏看滑动与点按冲突。窗口模拟只验证布局，多指和安全区还需真机确认。

预览不依赖真实曲库、登录、C# 会话或原生音频。调试资源不进入正式导出。外部编辑器修改场景文件或初始化逻辑时，允许重新运行预览，不能假定所有修改都能实时同步。

## 后续顺序

为局内 HUD 与结算各准备一份可重复播放的样例状态。首页按最终导航需求组合。引入真实曲库时以同一页面接口替换样例数据。

[Godot 单场景运行](https://docs.godotengine.org/en/stable/getting_started/step_by_step/nodes_and_scenes.html) · [场景与脚本同步](https://docs.godotengine.org/en/stable/tutorials/scripting/debug/overview_of_debugging_tools.html)
