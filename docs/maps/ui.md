# UI 规划与预览

[返回项目地图](../../MAP.md) · [预览首页](../../预览首页.bat) · [轨道皮肤与投皮](skins.md) · [打开编辑器](../../打开编辑器.bat)

目标是随时打开真实页面，停在关心的状态上反复调整。优先在 Godot 里预览正式组件。只有需要快速比较差异很大的美术方向时，才考虑一次性静态稿或 HTML 草图。

Windows 正式游戏默认最大化。[预览脚本](../../scripts/preview.ps1)启动首页、选曲和 MODS 时默认使用 2560×1440 无边框窗口。场景沿用 1920×1080 设计尺寸，按可用空间缩放。编辑器嵌入模式的可用空间取决于编辑器布局。[预览 MODS](../../预览MODS.bat) 直接打开[选曲页的 Mod 弹窗](mods.md)，可按 **F11** 切换全屏。

## 首页实机预览

使用 Godot 4.6.3 .NET。在其他机器上将环境变量 `GODOT4` 指向编辑器可执行文件，或将 `godot` 放入 PATH。Windows 双击根目录的预览脚本，或运行 `./scripts/preview.ps1 -Lab`。也可在 Godot 打开 [Project](../../game/project.godot)，选中 [home_preview.tscn](../../game/dev/home_preview.tscn) 按 F6。预览使用 Godot 自带播放器，原生音频另见[音频地图](audio.md)。

- **F1** 开关可拖动的调试面板，调整看板娘、菜单比例和入场时间。只影响本次预览。满意后在 [Home](../../game/pages/home/home.tscn) 根节点保存对应导出属性。
- **F2** 触发看板娘互动，**F3** 隐藏或显示看板娘，**F4** 重播入场。正式首页不加载该面板。
- **F8** 在预览中切换 Outfit、Audiowide 和中文衬线标题。也可用 F1 面板切换。正式首页默认横排，英文主标题使用直立的 Outfit，右侧中文使用 Noto Sans SC，快捷键靠右对齐。英语界面仅显示英文标题。默认样式见[导航脚本](../../game/pages/home/navigation.gd)的 `type_style`。
- **↑ / ↓** 或悬停切换主菜单选项，**Enter** 打开当前项。**P** 播放或暂停，**← / →** 切歌，**M** 静音，**F11** 切换全屏。Esc 关闭弹窗，在主页按住 2 秒退出。
- **S** 选曲，**E** 编辑器，**B** 曲库，**O** 设置，**L** 在线。点字标收起菜单，再点或按 Esc 恢复。播放时[字标](../../game/pages/home/rhythm_logo.gd)依据当前样曲 BPM 和播放位置轻跳，暂停或关闭界面动效时停用。

| 调整内容 | 负责位置 | 范围 |
| --- | --- | --- |
| 画面比例和菜单 | [首页脚本](../../game/pages/home/home.gd) | 1920×1080 基准，按宽高比重排。16:9 看板娘可见高度约占 46%，随桌面锚点缩放 |
| 主菜单 | [导航脚本](../../game/pages/home/navigation.gd) | 键鼠共享同一个选中项。移动端不显示键盘提示 |
| 右下角工具 | [工具栏场景](../../game/pages/home/tools.tscn) | 曲库、设置、声音、全屏和退出。只显示图标，悬停显示提示。移动端隐藏桌面专属操作 |
| 在线、选曲、退出 | [正式装配](../../game/app/windows.gd) · [入口弹窗](../../game/pages/home/sheet.gd) | 正式游戏进入[在线房间和榜单](online.md)、[选曲](song-select.md)。独立首页保留展示弹窗 |
| 谱面管理、编辑器 | [多来源](../../game/pages/song_select/sources.gd) · [编辑页面](../../game/pages/editor/editor.tscn) | 正式首页 B 管理曲库，E 编辑当前音乐并保存导出。旧[单小节草稿](../../game/pages/home/draft.gd)仅用于首页预览 |
| 歌曲和看板娘 | [播放器](../../game/pages/home/player.gd) · [波形](../../game/pages/home/waveform.gd) · [互动](../../game/pages/home/mascot.gd) · [素材说明](../art/home.md) | 右上角显示歌名和 BPM，点封面或歌名进入音乐盒，拖动波形定位。更换样曲时更新对应的[波形数据](../../game/pages/home/envelopes.gd) |

### 首页底部频谱

[底部频谱](../../game/pages/home/spectrum/bottom.gd)在右下角工具栏前淡出，独立于看板娘的缩放与显隐。[着色器](../../game/pages/home/spectrum/bottom.gdshader)将低频放在频谱中心，高频向两侧展开。按 **P** 播放或暂停，暂停时频谱收拢。失焦、隐藏首页或关闭界面动效时停止逐帧更新。Godot 预览与 Windows 原生播放共用播放器的秒数，拖动进度后直接定位，不在音频回调里分析。

替换内置 OGG 后，在仓库根目录运行 `dotnet run --project scripts/HomeSpectrum`。[生成脚本](../../scripts/HomeSpectrum/Program.cs)将 48 个频段按每秒 30 行写入两张单通道纹理，由 [TRACKS](../../game/pages/home/player.gd) 关联。日常预览直接用仓库中的纹理。Windows 已用 Godot 独立首页检查 2560×1440 画面、播放与切歌，移动端待验证。

### 看板娘互动

- **左右耳记忆挑战**　点两次耳机，或在首页用 **F / J** 触发两次。看她按顺序点头，提示轮到你时点左耳或右耳，也可以按 **F** 左、**J** 右。三轮依次记 3、4、5 下。点错会重播，全部答对后她会戴上皇冠，保留到本次首页实例结束。点脸颊或答题时闲置 8 秒可退出。
- **喂鱼**　从光环拖出小鱼，左右移动逗她，移到嘴边松手。**纸箱弹跳**　按住纸箱往下拉，松手弹起，拉得越远跳得越高。也可连续敲三下，每次间隔小于 550 毫秒。
- **摸头**　按住头顶左右滑动，或静按 0.65 秒看她挽留。关闭界面动效后仍可看对白和箭头完成互动。

[看板娘场景](../../game/pages/home/mascot.tscn)可按 F6 单独运行。[手势脚本](../../game/pages/home/mascot.gd)按输入事件的实际落点触发互动。[角色动作](../../game/pages/home/mascot_motion.gd)在换动作时保留姿势和速度，[小鱼](../../game/pages/home/mascot_fish.gd)独立跟随和转身。隐藏或失焦时停止待机动画。[记忆挑战](../../game/pages/home/mascot_echo.gd)和[短时特效](../../game/pages/home/mascot_effects.gd)只处理首页反馈。首页播放样曲时示范按当前曲速起拍，暂停时用固定间隔。只检查左右顺序，不参与打歌判定。Windows 可运行 [Godot 输入短测](../../tests/Home/mascot.gd)，参数为 `--headless --fixed-fps 60 --path game --script ../tests/Home/mascot.gd`。触屏沿用 Godot 首指模拟鼠标，移动端真机待验证。

## 设置抽屉

首页默认按 **O** 或点右下角齿轮。点左侧分类或按 **Ctrl+1 / 2 / 3 / 4** 滚到音频、显示、外观、快捷键。分类共用一列设置项，滚动时收起标题，搜索框固定在顶部。分类定位会就近对齐行间空隙。也可点左下角返回或抽屉外的背景。

直接输入文字即可搜索，空格分隔的多个词需同时匹配，例如 `音频 ASIO`。在搜索框按 **回车**、**Tab** 或 **↓** 进入当前分类的首个可用设置。用 **↑ / ↓** 跨行移动，**← / →** 微调滑条，**/** 或 **Ctrl+F** 返回搜索框。清空搜索或退出「已修改」会回到筛选前的位置。**Esc** 先取消数字编辑，再退出筛选，最后关闭抽屉。

- [抽屉场景](../../game/pages/settings/drawer.tscn)可按 F6 单独预览。[抽屉脚本](../../game/pages/settings/drawer.gd)连接控件与首页，[分类列表](../../game/pages/settings/sections.gd)处理滚动、搜索和还原按钮。[主题](../../game/pages/settings/drawer.tres)和[开关](../../game/pages/settings/switch.gd)负责控件外观。新增选项时把搜索别名写入行节点的 `metadata/keywords`。
- [行光标](../../game/pages/settings/row_cursor.gd)跟随鼠标、键盘和拖动目标。新增行请把主控件放在行本身或第一级子节点，让导航能跳过隐藏、禁用的选项。四个分区标题和空列表的纸船共用[插画图集](../../game/pages/settings/horizons.svg)。选中分类会提亮对应插画，纸船只在列表清空时播放一次入场动画。
- 在抽屉场景的 `Drawer/Entrance` 编辑[开合动画](../../game/pages/settings/entrance.tres)。[位移脚本](../../game/pages/settings/entrance.gd)分别定位侧栏与正文，展开用 0.46 秒，收起用 0.20 秒。展开中途按 Esc 从当前进度收回。首页根据遮罩进度移动菜单和海面，桌面锚点与看板娘大小保持不变。
- [标题区](../../game/pages/settings/masthead.tscn)右上角的磁带可播放或暂停首页音乐。[卷轴和心跳线](../../game/pages/settings/masthead.gd)读取首页播放器的可视节拍，暂停或滚出标题区即停止更新。关闭「界面动效」直接显示控件终态。切换看板娘显隐时复用角色已有的点头和落地动作。
- [主题](../../game/pages/settings/drawer.tres)使用 Outfit 和随项目分发的 Noto Sans SC 可变字体子集 [settings-sc.ttf](../../game/assets/fonts/settings-sc.ttf)。调整设置或快捷键中文文案时核对字形覆盖，保留[字体许可](../../game/assets/fonts/notosanssc-OFL.txt)。
- 音量和看板娘大小可拖动[滑条](../../game/pages/settings/slider.gd)，也可点右侧[百分比](../../game/pages/settings/percentage.gd)输入整数。回车或移开焦点确认，Esc 取消，越界值不生效。悬停或键盘聚焦时展开刻度，拖动时对照起始值和实时值，滑块移开后短线标出默认位置。拖动大小时[背景遮罩](../../game/pages/settings/scrim.gdshader)减淡，松手后恢复。
- 「已修改」显示偏离默认值的偏好数量，点击可只看这些项。点选项左侧的粉色回转箭头可单独还原。列表空白时点「显示全部设置」可退出筛选或清空搜索。[首页](../../game/pages/home/home.gd)沿用 `user://home.cfg` 保存首页音量、静音、界面动效、看板娘显隐和大小。全屏跟随当前窗口。
- [左栏试听区](../../game/pages/settings/music.gd)复用[首页播放器](../../game/pages/home/player.gd)与[波形](../../game/pages/home/waveform.gd)，可切歌、暂停、拖动定位。指向波形时目标时间和总时长替换 BPM，移开后恢复。单独运行抽屉时隐藏试听区。
- [Windows 入口](../../game/app/windows.gd)接入[音频输出](audio.md)与[轨道皮肤](skins.md)，两个子面板分别管理自己的配置，不参与抽屉还原。音频行显示已配置的后端和采样率，实际输出参数见子面板。首页独立预览中这两项禁用。
- Windows 已检查 1920×1080 中英文画面、分类跳转、筛选回位、键盘导航、数值输入、逐项还原和子面板入口。无窗口短测另覆盖 1280×720、1280×800、1024×768 和 2560×1080 的控件位置。试听与动效使用 Godot 静音驱动和离线录制验证，移动端触控与安全区待真机验证。
- [抽屉短测](../../tests/Home/settings.gd)使用 `--headless --fixed-fps 60 --path game --script ../tests/Home/settings.gd`，覆盖键盘导航、百分比编辑、还原计数、筛选回位和连续分类跳转。将脚本改为 [settings_motion.gd](../../tests/Home/settings_motion.gd) 检查开场中断、磁带点击、跳转后节拍、搜索时标题回位和关闭动效。

## 快捷键

在设置中搜索「判定」打开[判定面板](judgement.md)。选曲页默认用 **F6** 打开，同一操作可在选曲快捷键组内改绑。

首页设置按 **Ctrl+4**，打开[快捷键面板](../../game/pages/settings/shortcuts.tscn)。点键帽后按新键，同排轨道键可互换。Esc 取消录入，再按一次放弃草稿。恢复默认也要点「应用」才保存。不同页面可复用相同键，局内暂停、重试、流速不能与任一键数的轨道冲突。Esc 始终可暂停或返回，Shift 配合随机撤回上次选择，配合流速微调。文档列出的快捷键均为默认值。

- [键位配置](../../game/app/shortcuts.gd)保存单个物理键和上次同步文件路径到 `user://shortcuts.cfg`。首页将当前配置传给[游玩页](../../game/pages/play/play.gd)，选曲预览、提示和 [PlayField](../../game/gameplay/PlayField.cs) 共用同一布局。局内按下和抬起继续用原有输入时间戳。
- Windows 点击「从 osu! 同步」，选择 lazer 的 `client.realm` 或 stable 的 `osu!.用户名.cfg`。正式入口也可在快捷键面板拖入文件。应用后再次同步会重读该文件，可点「更换文件」切换来源。[导入桥](../../game/bridge/ShortcutImport.cs)在后台调用[只读解析](../../src/Library/OsuShortcuts.cs)，同步完整的单人 4K / 7K、暂停、重试和流速。lazer 还可读模组、随机、静音和设置。每项只取一个可识别的键盘单键，组合键、鼠标及缺失项不覆盖原值。不会监听文件变化或写回 osu!。
- Windows .NET 增量构建后，运行 [快捷键短测](../../tests/Home/shortcuts.gd)，参数为 `--headless --path game --script ../tests/Home/shortcuts.gd`。已验证 stable 样例、换位、冲突、取消、保存恢复、选曲提示和 Mods 改键。另用本机 lazer 数据读取两套布局，4K 单音符静音输入通过。移动端未接入 osu! 同步，外接键盘待验证。

## 界面语言

按 **O → 显示 → 语言**，也可搜 `language` 或「语言」。[设置抽屉](../../game/pages/settings/drawer.gd)支持按当前语言的名称和中英文关键词筛选。[语言入口](../../game/app/language.gd)在场景启动前读取 `user://language.cfg`。默认跟随系统，中文区域使用简体中文，其他区域使用英语。手动选择立即生效，当前语言由 Godot 的 TranslationServer 管理。

- 在[简中](../../game/i18n/zh_CN.po)和[英文](../../game/i18n/en.po)中同步添加 `模块.用途` 键。添加新语言时在[工程配置](../../game/project.godot)注册 PO，同步维护语言入口的选项和系统匹配规则。
- 静态控件直接写键。动态文本先用 GDScript 的 `tr()` 或 C# 的 `Tr()` 翻译模板，再填参数。常驻组件在 `NOTIFICATION_TRANSLATION_CHANGED` 时刷新已格式化的文本。曲名、设备名和皮肤名保留原文。
- 从仓库根目录运行 `godot --headless --path game -s ../tests/I18n/catalog.gd`，用[词条检查](../../tests/I18n/catalog.gd)核对语言包注册、键、占位符及源码中的键引用。英文为缺词时的回退语言。
- 运行 `godot --headless --path game -s ../tests/I18n/switch.gd`，用[场景短测](../../tests/I18n/switch.gd)检查语言匹配、设置搜索、首页标题、试听 BPM 和缓冲选项。短测只切换当前进程语言，不改玩家偏好。
- Windows 已验证设置抽屉即时切换、搜索和隔离配置下的重启恢复。底层异常可能按原文显示，独立 HTML 样稿未接入，移动端待实测。

## Godot 选曲页

首页 PLAY 进入[正式选曲场景](../../game/pages/song_select/song_select.tscn)。开发时双击[预览选曲](../../预览选曲.bat)打开 2560×1440 独立样例，或在 Godot 打开[样例场景](../../game/dev/song_select_preview.tscn)按 F6。两者使用同一套控件、样式和动效。入口、数据流、快捷键和验证见[选曲地图](song-select.md)。

## 深色选曲 HTML 参考稿

桌面默认以 **2560×1440（2K）** 预览完整画面。Windows 双击[全屏预览选曲](../../全屏预览选曲.bat)，使用 Chrome 或 Edge 独立浏览器配置，按 F11 切换全屏。也可以直接打开[选曲 HTML](../previews/song-select/index.html)，无需安装依赖或启动服务。窗口适配检查另做。

- 上下键、右侧列表滚轮、滑动或底栏前后键切歌，左右键切难度，Enter 或底栏 PLAY 预览选择。按 / 搜索，F 收藏，F1 选模组，F2 随机，Shift + F2 撤回随机，P 试听。点击中间曲绘或按 V 临时隐藏界面，再点一次或按 Esc 返回。右上角设置可调背景遮罩或减少动效。
- 预览界面使用英文，保留曲名原文。左上角常驻谱师和当前难度详情，TAP 与 HOLD 分别为单键和长条数。有成绩的难度提供十条样例记录，2K 桌面首屏显示五条，左侧独立滚动。点 Score 或 Recent 切换排序，月桂标识最高分。
- [样例数据](../previews/song-select/songs.js)提供 9 首歌和 25 张示例谱面，仅 Blue Signal 与 Waterfall 含试听片段。成绩和游玩历史是示例，收藏只在本次打开期间保留。HTML 不扫描曲库，不启动游戏。[Windows 游玩](play.md)仍使用 Godot 选曲组件。
- [样式](../previews/song-select/style.css)控制曲绘遮罩、选中位移和难度排版。[交互](../previews/song-select/select.js)负责搜索、筛选、选曲及浏览器试听。参考本机 osu!lazer `69de74737e` 的 SongSelect、BeatmapCarousel、PanelBeatmapSet 和 PanelBeatmap，独立实现展开、难度色和连切反馈。另见[预览素材](../art/song-select.md)。

## 单场景调试

用 Inspector 与 Remote 检查卡片高度、间距、选中位移和遮罩。调好后在本地场景或主题保存。修改初始化逻辑和资源绑定后可重新运行当前场景。桌面预览默认 2560×1440，另查 1920×1080、1280×720 和手机横屏 20:9。窄屏看文字与开始按钮，触屏看滑动与点按冲突。多指和安全区仍需真机验证。

[Godot 单场景运行](https://docs.godotengine.org/en/stable/getting_started/step_by_step/nodes_and_scenes.html) · [场景与脚本同步](https://docs.godotengine.org/en/stable/tutorials/scripting/debug/overview_of_debugging_tools.html)
