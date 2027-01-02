# UI 规划与预览

[返回项目地图](../../MAP.md) · [预览首页](../../预览首页.bat) · [皮肤与投皮](skins.md) · [打开编辑器](../../打开编辑器.bat)

目标是随时打开真实页面，停在关心的状态上反复调整。优先在 Godot 里预览正式组件。只有需要快速比较差异很大的美术方向时，才考虑一次性静态稿或 HTML 草图。

Windows 正式游戏首次启动默认最大化，后续恢复[显示模式与分辨率](#显示模式与分辨率)。[预览脚本](../../scripts/preview.ps1)启动首页、选曲和 MODS 时默认使用 2560×1440 无边框窗口。场景沿用 1920×1080 设计尺寸，按可用空间缩放。编辑器嵌入模式的可用空间取决于编辑器布局。[预览 MODS](../../预览MODS.bat) 直接打开[选曲页的 MODS 面板](mods.md)，可按 **F11** 切换全屏。

## 首页实机预览

使用 Godot 4.6.3 .NET。在其他机器上将环境变量 `GODOT4` 指向编辑器可执行文件，或将 `godot` 放入 PATH。Windows 双击根目录的预览脚本，或运行 `./scripts/preview.ps1 -Lab`。也可在 Godot 打开 [Project](../../game/project.godot)，选中 [home_preview.tscn](../../game/dev/home_preview.tscn) 按 F6。预览使用 Godot 自带播放器，原生音频另见[音频地图](audio.md)。

- **F1** 开关可拖动的调试面板，调整看板娘、菜单比例和入场时间。只影响本次预览。满意后在 [Home](../../game/pages/home/home.tscn) 根节点保存对应导出属性。
- **F2** 触发看板娘互动，**F3** 隐藏或显示看板娘，**F4** 重播入场。正式首页不加载该面板。
- **F8** 在预览中切换 Audiowide、中文衬线标题和 Outfit。也可用 F1 面板切换。正式首页默认横排，英文主标题使用全大写 Audiowide，右侧简中标题使用 MiSans VF，日文和韩文标题使用[共用强调字体](../../game/themes/fonts/semibold.tres)，[双色箭头](../../game/assets/home/cursor.svg)跟随当前选项。英语界面仅显示英文标题。默认样式见[导航脚本](../../game/pages/home/navigation.gd)的 `type_style`，字体搭配和字号见[菜单排版](../../game/pages/home/navigation_type.gd)。
- **↑ / ↓** 或悬停切换主菜单选项，**Enter** 打开当前项。**空格** 或默认的 **S** 播放或暂停，**← / →** 切歌，**M** 静音，**F11** 切换全屏。Esc 优先关闭弹窗。在桌面端首页按住 Esc 0.5 秒退出，按实际经过时间计时，提前松开或窗口失焦会取消。
- **P** 选中 PLAY，再按一次进入选曲。**E** 编辑器，**B** 曲库，**O** 设置，**D** [下载谱面](downloads.md)。点字标收起菜单，再点或按 Esc 恢复。播放时[字标](../../game/pages/home/rhythm_logo.gd)依据当前曲目 BPM 和播放位置轻跳，暂停或关闭界面动效时停用。

| 调整内容 | 负责位置 | 范围 |
| --- | --- | --- |
| 画面比例和菜单 | [首页脚本](../../game/pages/home/home.gd) | 1920×1080 基准，按宽高比重排。16:9 默认纸箱猫可见高度约占 56%，随桌面锚点缩放 |
| 首页背景 | [暮色](../../game/pages/play/pause/dusk.tscn) · [半透明舞台](../../game/assets/home/stage.svg) · [浅色字标](../../game/assets/home/stage-mark.svg) | 与暂停页共用 ECHO 暮色滤镜，按当前封面取色、柔焦和压暗。[角色背光](../../game/pages/home/stage_light.gd)、播放按钮和波形共用这次取色，关闭动效时直接换色 |
| 舞台动效 | [装饰绘制](../../game/pages/home/stage_accents.gd) · [小图集](../../game/assets/home/accents.svg) | 星光、十字和流光按播放位置变化，彩条按拍子依次抬起，超过 180 BPM 时逐次减半动效节奏。暂停、失焦、隐藏或关闭动效时停止更新。Windows 2K 已检查切歌和停用，移动端待验 |
| 主菜单 | [导航脚本](../../game/pages/home/navigation.gd) | 键鼠共享同一个选中项。切换选项时箭头向右轻推再回位。菜单行隐藏按键提示，方向键、回车和自定义快捷键仍可使用 |
| 右下角工具 | [工具栏场景](../../game/pages/home/tools.tscn) | 仅显示曲库、设置和退出，移动端隐藏退出。图标用浅蓝色。每项点击区域为 68×80。音量和全屏可在设置中调整 |
| 选曲、下载、退出 | [正式装配](../../game/app/windows.gd) · [入口弹窗](../../game/pages/home/sheet.gd) | PLAY 进入[选曲](song-select.md)，DOWNLOAD 打开[下载页](downloads.md)。音乐盒、[退出确认](../../game/pages/home/quit_dialog.tscn)、[更新提示](../../game/components/update/update.tscn)和 F1 调试面板共用深色弹窗主题。退出时默认选中「取消」。独立首页用弹窗预览选曲 |
| 谱面管理、编辑器 | [多来源](../../game/pages/song_select/sources.gd) · [编辑页面](../../game/pages/editor/editor.tscn) | 正式首页 B 管理曲库，E 编辑当前音乐并保存导出。旧[单小节草稿](../../game/pages/home/draft.gd)仅用于首页预览 |
| 歌曲和看板娘 | [播放器](../../game/pages/home/player.gd) · [波形](../../game/pages/home/waveform.gd) · [互动](../../game/pages/home/mascot.gd) · [素材说明](../art/home.md) | 右上角显示歌名和 BPM，点封面或歌名进入音乐盒，拖动波形定位。更换样曲时更新对应的[波形数据](../../game/pages/home/envelopes.gd) |

### 首页音乐

[播放器](../../game/pages/home/player.gd)通过 `cover_changed` 将当前歌曲的内置曲绘或异步到达的曲库缩略图交给[首页](../../game/pages/home/home.gd)，背景与播放器使用同一张封面。首次选定歌曲前、无图或等待加载时显示深色渐变，默认头像只出现在播放器。首页不受暂停背景亮度设置影响。用首页预览的 **← / →** 对比两首内置曲。Windows 2K 已检查内置曲、模拟缺图、纯白与暖色封面、关闭动效，并用本机曲库索引副本核对快速切歌。OSZ 返回首页的封面短测通过，完整续播测试曾在首次自动播放时超时。移动端待验。

正式首页按 **F1** 上一首、**F3** 播放或暂停、**F5** 下一首，也支持键盘上的媒体键。播放位置达到 5 秒后，上一首按钮、F1 和上一首媒体键会先回到曲首，再按一次切到上一首。← / → 始终直接切歌。自定义首页键位优先，独立调试预览保留 F1、F3 的调试操作。选曲页的 F1、F3、F5 仍分别打开 Mod、谱面选项和练习。

Windows 用 `godot --headless --path game --audio-driver Dummy --script ../tests/Home/music_controls.gd` 运行[首页播放器操作短测](../../tests/Home/music_controls.gd)。已验证模拟键盘事件、5 秒分界和改键冲突。实体媒体键能否送达游戏取决于系统和键盘驱动，尚未实测。

正式首页打开后自动播放，沿用保存的音量和静音状态。[首页音乐](../../game/bridge/HomeMusic.cs)在后台从当前来源的缓存索引[随机抽取曲目](../../src/Library/Selection/HomeSongs.cs)，每个谱集最多一首，最多抽取 32 首。首页启动时只读缓存，跳过需要现场合成的 BMS，不扫描目录或改写选曲记录。Windows 与[选曲页共用首次读取的索引](library.md#打开和更新)。没有可用缓存或选中的音频打不开时随机播放内置曲。独立预览只随机播放内置曲。

从 PLAY 返回时，[播放器](../../game/pages/home/player.gd)保留正在试听的曲目、进度、变速和手动暂停状态。曲包的临时音频随[试听会话](song-select.md)保留到切歌、停止或退出。外部曲目有音符密度时显示密度条，否则显示普通进度条。音乐盒仍可手动选择内置曲。

Windows 在空的临时目录中将 `APPDATA` 和 `NEKO_ISOLATED_LIBRARY` 指向该目录，用 Godot .NET 运行 `--headless --path game --audio-driver Dummy --script ../tests/SongSelect/home_music.gd`。[静音短测](../../tests/SongSelect/home_music.gd)检查共享输出时钟、内置曲和 OSZ 续播、暂停定位、快速返回、缓存到期后重新进入与重启读缓存。未验实际听感和移动设备。

### 首页底部频谱

[底部频谱](../../game/pages/home/spectrum/bottom.gd)在工具栏前收低，高 154 个设计像素。[着色器](../../game/pages/home/spectrum/bottom.gdshader)绘制底部渐隐的青紫粉斜切柱、辉光和独立峰值标记。正式首页的内置曲、外部曲和选曲续播均读取[当前音频的 FFT](audio.md#试听频谱)，[显示包络](../../game/pages/home/spectrum/envelope.gd)根据实测电平平滑柱高和峰值。暂停时收拢淡出。无数据或静音段留空，静音、音量为零、隐藏首页或关闭界面动效时清空并停止读取。

独立预览通过[专用 Godot 音频总线](../../game/app/home_preview_audio.gd)实时分析播放器输出。运行 `godot --headless --path game --audio-driver Dummy --script ../tests/Home/spectrum.gd` [检查](../../tests/Home/spectrum.gd)低音、高音、跳转、静音段和总线释放。Windows 已检查独立预览的 2560×1440 画面和原生内置曲、OSZ 续播数据。移动端待验证。

### 看板娘互动

[纸箱猫场景](../../game/pages/home/box_cat.tscn)组合[矢量图层](../art/home.md)。待机时每隔 4.5～7.5 秒轻眨一次眼，身体、耳朵和尾巴保持静止。关闭界面动效后保持睁眼。轻点额头会播放一次原来的 15 帧动作，结束后回到首帧。Windows 已在 2560×1440 首页检查眨眼、点击和动作结束后的画面。

- **击掌**　点箱沿的左爪或右爪，等她举起爪子后，在 2.5 秒内点[肉垫](../../game/pages/home/cat/paw.gd)。轻点额头会轮流提示玩法。
- **接毛线球**　点纸箱爪印开局，点中[毛线球](../../game/pages/home/cat/yarn.gd) 5 次点亮金色爪印。球落定后仍能接，闲置 8 秒或点别处结束。关闭动效后球会直接移到下一个位置。
- **换发卡、逗尾巴**　点发卡轮换爱心、蝴蝶结、星星和小花。点一下[尾巴](../../game/pages/home/cat/tail.gd)或左右拖动再松手。发卡和金色爪印只保留到当前首页实例结束。
- **耳机小游戏**　点任一侧耳机直接随机开局。每四局随机排列四种玩法，前后两局不重复。点左右耳机或按 **F / J** 作答，答错重试当前轮，三轮通关后戴上皇冠，保留到本次首页实例结束。点脸颊或答题时闲置 8 秒即可退出。
  1. **记顺序**　看她依次点头，轮到你时照着点。三轮依次记 3、4、5 下，点错重播。示范随首页曲速起拍，暂停时用固定间隔，只检查顺序。
  2. **[抢小鱼](../../game/pages/home/cat/fishing.gd)**　等小鱼出现，选有鱼的一边。抢按或选中毛线球要重来，选对显示反应时间。
  3. **[数星星](../../game/pages/home/cat/star_count.gd)**　选星星较多的一边，答完显示两侧数量。
  4. **[金区急停](../../game/pages/home/cat/gold_stop.gd)**　指针进入金色区间时点任一耳。每轮加快移动并缩小目标，关闭动效后改为逐格亮起。
- **喂鱼**　从光环拖出小鱼，左右移动逗她，移到嘴边松手。**纸箱弹跳**　按住纸箱往下拉，松手弹起，拉得越远跳得越高。也可连续敲三下，每次间隔小于 550 毫秒。
- **摸头**　按住头顶左右滑动，或静按 0.65 秒看她挽留。关闭界面动效后仍可看对白和箭头完成互动。

[看板娘场景](../../game/pages/home/mascot.tscn)可按 F6 单独运行。[手势脚本](../../game/pages/home/mascot.gd)按输入事件的实际落点触发互动。[角色动作](../../game/pages/home/mascot_motion.gd)在换动作时保留姿势和速度，[小鱼](../../game/pages/home/mascot_fish.gd)独立跟随和转身。隐藏或失焦时取消手势和挑战。[耳机挑战](../../game/pages/home/mascot_echo.gd)管理轮次、记忆示范和退出，另三种玩法也可以直接点题卡作答。小游戏和[短时特效](../../game/pages/home/mascot_effects.gd)仅用于首页，不参与打歌判定。Windows 已检查 2560×1440 首页、[原有互动](../../tests/Home/mascot.gd)和[小游戏短测](../../tests/Home/headset.gd)。用 `--headless --fixed-fps 60 --path game --script ../tests/Home/headset.gd` 验证单击随机开局、轮换、重试、通关和取消。触屏沿用 Godot 首指模拟鼠标，移动端真机待验证。

[猫爪和玩具短测](../../tests/Home/cat_toys.gd)使用 `--headless --fixed-fps 60 --path game --script ../tests/Home/cat_toys.gd`，覆盖互动、关闭动效、失焦和重新显示。

## 界面动效

- [动效偏好](../../game/components/motion/preference.gd)沿界面树生效，关闭时通知正在播放的控件直接复位。[原生控件反馈](../../game/components/motion/control_style.gd)在第一次悬停、聚焦或按下时按需创建，保留自绘按钮的反馈。内嵌[弹出菜单](../../game/components/motion/popup_fade.gd)在原位淡入，关闭时只淡出菜单所在区域。系统文件对话框沿用平台行为。
- 首页[切歌](../../game/pages/home/track_motion.gd)衔接曲绘、标题和播放按钮。手动切换排名顺序时从卡片当前位置移动。新导入的回放在各自行内滑入，避免旧的点击区域越过其他名次。Mod 标签刷新保留焦点，下载列表只在切换内容时做入场。[段位曲包](../../game/pages/dan/packs.gd)和 [BMS 曲目](../../game/pages/dan/bms_songs.gd)切换时短暂淡入。[短淡入](../../game/components/motion/reveal.gd)用于状态提示、表格和分析结果。[编辑器](../../game/pages/editor/edit_pulse.gd)在落键或擦除成功后短暂标记对应区域。
- Windows 已用[控件短测](../../tests/Home/control_motion.gd)、[弹窗实窗短测](../../tests/Home/popup_motion.gd)和[内容动效短测](../../tests/SongSelect/content_motion.gd)检查关闭动效、中断、控件复用和换序。移动端真机待验。
- [页面转场](../../game/components/transitions/page_turn.gd)负责首页、选曲、[历史成绩](../../game/pages/song_select/score_report.gd)、下载详情、段位和编辑器的前进与返回。前进从右侧展开，耗时 250 毫秒，返回从左侧展开，耗时 215 毫秒。[渐变](../../game/components/transitions/previous_frame.gdshader)只改变各处的透明度，文字和控件不随转场缩放或偏移。[上一帧](../../game/components/transitions/previous_frame.gd)由子视口在 GPU 上采样一次，快速反向时接续当前画面。画面最多保留 2560×1440 个像素，结束后可复用 0.6 秒。桌面切窗时按[后台帧率](pacing.md#选择帧率)完成转场。调整窗口大小、应用挂起、移动端失焦或关闭动效时立即移除。
- [标准结算和详细面板](../../game/pages/play/result_card.gd)、[演奏分析和偏差散点图](../../game/pages/play/review/report.gd)以及设置子页、下载包内单曲、HUD 预览、偏移测量和皮肤配置选择共用原位渐变。前进从右向左，耗时 225 毫秒，返回从左向右，耗时 190 毫秒。共用的曲绘、页头和操作栏保持原位。快速切换时接续当前画面，输入和焦点立即交给目标页。Windows 已用[结算短测](../../tests/SongSelect/advanced_results.gd)检查中断、关闭动效和恢复普通转场，移动端待验。
- 从选曲页确认开局时，[退场动画](../../game/pages/song_select/launch.tres)和停止试听同时开始。菜单向外展开并在 220 毫秒内淡出，曲绘轻推后在 360 毫秒内淡出。[开局衔接](../../game/pages/play/chart_entry.gd)让轨道就绪后立即在原位淡入，耗时 190 毫秒。加载快时菜单在轨道下方完成退场，加载慢时保留局内曲绘。重试和继续不重播入场。Windows 2K 已用内置谱静音检查切歌、开局与返回，移动端待验。
- [对局状态切换](../../game/pages/play/round_transition.gd)在暂停和结算准备时最多停留 120 毫秒后淡出。进入暂停页时曲绘与菜单分层淡入。继续时若有[准备倒数](play.md#暂停与准备时间)，暂停画面在第一拍内淡出，最长 160 毫秒。没有倒数时首帧移除转场，输入、音频和判定都不等待动画。
- [首页菜单](../../game/pages/home/menu_motion.gd)统一控制开场、返回和收起菜单。设置、选曲和 Mod 通过[分类标记](../../game/components/tab_motion.gd)从当前两端位置滑向新目标。首页对话框、通用工具面板、Mod、皮肤、判定和偏移共用[弹窗进出场](../../game/components/panel_entrance.gd)。面板从 98.6% 轻微放大，和遮罩一起淡入。关闭时立即归还焦点，画面淡出 150 毫秒。[工具面板](../../game/components/studio_sheet.gd)切换不同尺寸的子页时叠化，刷新同一页不重复播放。选曲小菜单仅在菜单附近淡出 105 毫秒。
- [选曲曲绘](../../game/pages/song_select/artwork.gd)用同一进度控制画幅、遮罩和菜单。[背景](../../game/pages/song_select/wallpaper.gd)在切回上一张时保留两图混合比例。点选或键盘切歌时，[曲目信息](../../game/pages/song_select/details.gd)从左滑入，[难度列表](../../game/pages/song_select/carousel.gd)逐行展开。滚轮浏览时整列一起移动。同曲切难度时箭头从当前位置滑向新行，曲名保持原位。
- [暂停](../../game/pages/play/pause/entrance.tres)和[结算](../../game/pages/play/results_entrance.tres)可在各自的 Entrance 节点调整。关闭动效或中途隐藏时，[播放器](../../game/components/panel_sequence.gd)直接定位到末帧。暂停和结算的按钮不随入场移动。
- 普通结算入场约 480 毫秒。曲绘轻微拉远，分数先于统计出现。[详细面板](../../game/pages/play/results/board/board.gd)按自定义位置依次淡入各项数据，[偏移柱](../../game/pages/play/results/board/timing.gd)从基线升起，[演奏曲线](../../game/pages/play/results/board/history.gd)从左到右展开。切换面板或编辑布局会立即结束入场。[结算预览](../../game/dev/results_preview.tscn)可切换面板后点「再玩一次」重播，↑ / ↓ 切换判定预设。
- [血量耗尽转场](../../game/pages/play/results/fall.tres)保留最后一次判定。[舞台](../../game/pages/play/results/fall.gd)短暂泛红、缩小倾斜，[可见音符](../../game/gameplay/FailureFall.cs)沿各自轨迹下落，长条整体移动。下落持续 1.26 秒，结算从第 0.85 秒开始淡入，整段转场共 1.5 秒，不显示心跳线或血量耗尽提示。其他失败原因沿用约 1.08 秒的[提示动画](../../game/pages/play/results/failure.tres)。[跳过、重试与返回](play.md#重试与结算)均不等待动画。Windows 2K 已检查 [7K 静音短局](../../tests/SongSelect/health_failure.gd)，[结算短测](../../tests/SongSelect/results.gd)覆盖关闭动效、跳过、中断和回放，移动端待验。
- Windows 上运行 `godot --headless --path game --audio-driver Dummy --fixed-fps 60 --script ../tests/SongSelect/transitions.gd` 做[切换短测](../../tests/SongSelect/transitions.gd)，覆盖连续反向、关闭动效、空列表提示、暂停按钮和结算中断。换用 `--windowed` 和 [page_turn.gd](../../tests/SongSelect/page_turn.gd) 检查实际像素、点击、窗口变化和首个可玩帧。Windows 兼容渲染器已通过，移动端待验。

## 下拉选择框

单选下拉框使用[共用场景](../../game/components/dropdown/field.tscn)。各页面保留选项、ID、翻译和选择回调。[按钮](../../game/components/dropdown/field.gd)在展开时翻转箭头，粉色对勾表示当前值，移动焦点不改值。底栏可设 `prefer_above`。[弹窗定位](../../game/components/dropdown/menu.gd)按上下空间限制列表高度，避开打开按钮，长列表沿用 Godot 原生滚动。

[下载页](../../game/pages/downloads/style.gd)与 HUD 分享菜单通过 `Menu.attach` 接入相同的[菜单主题](../../game/components/dropdown/menu.tres)。[选曲筛选栏](song-select.md#打开与操作)和顶栏星级算法使用[选曲菜单主题](../../game/pages/song_select/filter_menu.tres)，选中项右侧显示粉色对勾，浅色底表示悬停或键盘焦点。

Windows 用 Godot .NET 运行 `--headless --path game --audio-driver Dummy --script ../tests/Home/dropdown.gd`。[短测](../../tests/Home/dropdown.gd)覆盖段位选项、禁用行、键盘确认和取消、2K 与 720p 的长列表边界和下载镜像。已检查 2K 段位、设置、分组、流速和 Mod 画面，移动端触控待真机验证。

## 通知

[通知卡片](../../game/components/notifications/card.tscn)由所在场景持有。首页拖放、选曲、帧率快捷键和局内偏移共用[显示与计时逻辑](../../game/components/notifications/card.gd)。帧率和偏移提示不接收鼠标或触摸。下载队列、弹窗内的表单反馈和需要回应的邀请仍由各自面板处理。

[谱面分析进度](../../game/pages/song_select/analysis_progress.tscn)在[选曲顶栏](../../game/pages/song_select/header.gd)的偏移和星级控件左侧显示。[计数和进度条](../../game/pages/song_select/analysis_progress.gd)跟随[批量分析](stars.md#计算和缓存)更新，按总数位数预留宽度，完成后自动收起。

曲库扫描、回放导入等[其他通知](../../game/pages/song_select/selection_status.tscn)在成绩榜和曲目列表之间向上排列。[各任务](../../game/pages/song_select/selection_status.gd)只更新自己的卡片。顶栏和卡片进度都延迟 320 ms 显示，关闭进度不取消任务。普通结果会自动收起，悬停时暂停计时。曲库和保存错误可手动关闭，点带有[结构化错误](../../game/components/issue_label.gd)的正文可读完整原因。[曲库浏览](../../game/pages/song_select/catalog_browser.gd)在挂载 osu!、手动重扫或监听到可玩谱面总数变化后显示当前曲库的歌曲和可玩谱面总数。

Windows 2K 已用[独立样例](../../tests/SongSelect/notifications.gd)检查并行通知、关闭进度、切换四语和两侧列表遮挡。运行 `godot --path game --audio-driver Dummy --script ../tests/SongSelect/notifications.gd`。移动端真机待验。

## 悬停提示

- [选曲栏](../../game/pages/song_select/action.gd)和[结算按钮](../../game/pages/play/results/hover.gd)共用[可中断的悬停和按压反馈](../../game/components/motion/response.gd)。按下 75 毫秒，松开 140 毫秒，点击区域保持原位。关闭动效后即时切换，隐藏时清除。标准结算的[分数和判定区](../../game/pages/play/results/inspect.gd)与「演奏分析」按钮联动高亮，键盘焦点沿用原有焦点线。[失误列表](../../game/pages/play/review/miss_rows.gd)的高亮交替淡入淡出，回看和练习立即指向新片段。
- [演奏曲线](../../game/pages/play/results/board/history.gd)悬停显示邻近采样的时间、血量和准确率。[临时读数层](../../game/pages/play/review/graph_guide.gd)单独淡入淡出，位置直接跟随指针，切页和开始选择时立即清除。[偏差散点图](../../game/pages/play/review/offset_graph.gd)悬停显示时间和偏差，按住时保留原统计，横向移动达到 3 个设计像素才开始框选，点按松开时查询实际音符。[切换筛选](../../game/pages/play/review/offset_plot.gd)时只调整图层透明度，不逐帧重新取数。Windows 已用[选曲](../../tests/SongSelect/motion.gd)、[结算](../../tests/SongSelect/advanced_results.gd)和 [7K 样例](../../tests/SongSelect/skill_study.gd)短测，移动端待验。

- 控件继续提供 `tooltip_text` 或 `_get_tooltip()`。[工程设置](../../game/project.godot)统一等待 340 毫秒，由 Godot 处理离开和点击取消。[样式入口](../../game/components/tooltip/popup.gd)只接入 `TooltipPanel`，不保存悬停状态。主窗口的[提示层](../../game/components/tooltip/layer.gd)跟随弹窗创建和释放，直接在页面画布上绘制，避开控件和窗口边缘。绘制多行的列表可用 `tooltip_anchor()` 返回当前行的局部矩形。
- [内容布局](../../game/components/tooltip/content.gd)按首行标题、后续说明排版。带快捷键的词条用 `操作\t快捷键`，多个按键用 ` / ` 分隔，多项操作用 `\n` 分行。外观统一改[提示主题](../../game/components/tooltip/theme.tres)。[下载难度表](../../game/pages/downloads/difficulty_tip.tscn)保留自定义内容。首页和选曲的波形共用[即时读数](../../game/components/tooltip/seek.tscn)，由进度条事件驱动。
- Windows 2K 实窗已检查首页、设置和选曲样例。用 Godot .NET 运行 `--headless --path game --audio-driver Dummy --fixed-fps 60 --script ../tests/Home/tooltips.gd` 做[悬停短测](../../tests/Home/tooltips.gd)。移动端和独立原生弹窗待验。

## 界面字体

[首页主题](../../game/themes/home.tres)保留原有英文字体和中文字形，并接入日韩字体。[工程默认字体](../../game/project.godot)、[首页弹窗和通知主题](../../game/themes/overlay.tres)、选曲和游玩共用[字体资源](../../game/themes/fonts/)。英文和数字默认用 Outfit，中文用 MiSans。[标准结算、详细面板、演奏分析和散点图](../../game/pages/play/results/detail.tres)的内容区使用 Montserrat，表格使用等宽数字，大号成绩使用比例数字，沿用原有中日韩字体回退。日文界面优先使用 Noto Sans JP 的日文字形，韩文音节使用 Noto Sans KR。随包字体都没有的字符再交给系统。正文用 [body](../../game/themes/fonts/body.tres)，强调文字用 semibold 或 bold，大号标题和数字用 display，斜体用 italic。选曲左上角的曲名和设置页标题共用[圆体标题字体](../../game/themes/fonts/round_display.tres)，选曲列表的评级仍沿用[选曲主题](../../game/pages/song_select/theme.tres)的斜体。

设置抽屉和快捷键面板用 [Yokko Round](../../game/assets/fonts/yokko-round.ttf) 排印常用中、英、日文与数字，韩文通过共用字体回退。预览时按 **O** 搜索 `Noto`、`MiSans` 或 `Yokko Round` 可查看字体署名。来源、许可和生成方式见[素材说明](../art/home.md)。

修改文案后运行 `godot --headless --path game -s ../tests/I18n/fonts.gd`，用[字体检查](../../tests/I18n/fonts.gd)核对四套词条和语言名称的随包字形，以及中日韩样本的实际用字。设置、快捷键和磁轴测试另用 [settings_font.gd](../../tests/I18n/settings_font.gd) 同样运行，检查 `settings.*`、`keys.*`、`probe.*` 的圆体与韩文字形。

## 设置抽屉

桌面端在「显示」里可以打开[失焦时自动暂停](play.md#失焦与后台运行)，也能搜索「切窗」「后台」或 `focus`。开启后，切走时首页频谱、字标和选曲谱面预览停止更新，回到窗口后恢复。

首页和选曲页按 **Ctrl+O** 开关同一个设置抽屉，也可以点首页右下角或选曲页右上角的齿轮。单按 **O** 默认在首页打开设置，在选曲页会输入搜索文字，Alt+O 打开曲库来源。[正式入口](../../game/app/windows.gd)将抽屉放在当前页面上方，遮罩拦截背景点击。[选曲设置绑定](../../game/app/play_options.gd)暂停列表输入，关闭时恢复焦点和更新键位提示，保留当前歌曲、难度和搜索条件。

点顶部分类或按 **Ctrl+1 / 2 / 3 / 4** 滚到音频、显示、外观、快捷键。分类共用一列设置项。滚动时标题、搜索框和分类栏一起上移一小段并固定，列表一直延伸到抽屉底部。分类优先对齐分组边缘，接近列表末尾时对齐行间空隙。停在分类开头时，滚轮可逐组切换，触控板小幅滚动可在组内微调。点右上角叉号、右侧拉手或抽屉外的背景均可收起。按住拉手向左拖动可收起，拖动距离较短时松手会回到原位。

直接输入文字即可搜索，空格分隔的多个词需同时匹配，例如 `音频 ASIO`。在搜索框按 **回车**、**Tab** 或 **↓** 进入当前分类的首个可用设置。用 **↑ / ↓** 跨行移动，**← / →** 微调滑条，**/** 或 **Ctrl+F** 返回搜索框。清空搜索或退出「已修改」会回到筛选前的位置。**Esc** 先取消数字编辑，再退出筛选，最后关闭抽屉。

- [抽屉场景](../../game/pages/settings/drawer.tscn)可按 F6 单独预览。[抽屉脚本](../../game/pages/settings/drawer.gd)连接控件与首页，[分类列表](../../game/pages/settings/sections.gd)处理滚动、搜索和还原按钮。抽屉全高贴左，使用独立的[抽屉主题](../../game/pages/settings/drawer_panel.tres)和[开关](../../game/pages/settings/switch.gd)。改键、按键测试和 osu! 同步共用[深色弹窗主题](../../game/pages/settings/panel.tres)，选曲、流速、判定和 Mod 使用[深色控件主题](../../game/pages/settings/drawer.tres)。新增选项时把搜索别名写入行节点的 `metadata/keywords`。
- [行光标](../../game/pages/settings/row_cursor.gd)跟随鼠标、键盘和拖动目标。新增行请把主控件放在行本身或第一级子节点，让导航能跳过隐藏、禁用的选项。[蓝粉下划线](../../game/pages/settings/selection.gd)跟随最后一次分类选择，根据当前语言的标签宽度伸缩。[分区标题](../../game/pages/settings/section.gd)旁的箭头复用首页光标，正文亮度固定。[搜索框](../../game/pages/settings/search.gd)负责焦点描边和按键提示。
- 在抽屉场景的 `Drawer/Entrance` 编辑[开合动画](../../game/pages/settings/entrance.tres)。[位移脚本](../../game/pages/settings/entrance.gd)控制抽屉和遮罩，展开用 0.34 秒，收起用 0.20 秒。展开中途按 Esc 从当前进度收回。[拉手](../../game/pages/settings/grip.gd)单独识别点击和横向拖动，松手后从当前位置继续开合。首页菜单、播放器、工具栏和背景保留当前布局。
- 标题旁的设置齿轮随抽屉转入，停稳后不循环播放。搜索框在标题栏下方独占一行。关闭「界面动效」直接显示控件终态。切换看板娘显隐时只做淡入淡出。
- [键位预览](../../game/pages/settings/bindings.gd)展示已保存的 4K、7K、9K 键位及播放、静音、局内暂停、重试和流速键。点键帽可直接进入对应位置录入，按一次 Esc 取消录入，再按一次退回设置。[改键转场](../../game/pages/settings/shortcut_motion.gd)支持中途返回。键位只在应用草稿后更新。
- 「音频」中可搜索「偏移」或 `offset`，调整[全局判定与画面偏移](studio.md#偏移调节)，也可点偏移面板左下角的「[跟拍测量](studio.md#跟拍测量)」校准全局偏移。此处还原保留各难度自己的设置。
- [游玩偏好](../../game/pages/settings/play_preferences.gd)沿用 `user://play-tuning.cfg`。「音频」分别调节局内音乐和键音占当前音量的比例。「外观」调判定线位置和轨道宽度，不改变判定窗。「显示」调整[游玩帧率、右下角读数和局内统计](pacing.md#选择帧率)，Windows 在「快捷键」切换原始键盘输入。可逐项还原。桌面帧率和右下角读数也可在局内切换。[控件短测](../../tests/Home/play_preferences.gd)需隔离 APPDATA 并设置 `NEKO_ISOLATED_ROUND=1`。
- 「外观」里的[游玩界面布局](play.md#游玩界面布局)与暂停页共用，搜索 HUD 也能找到。打开后先选中游玩区域。可拖动轨道、等比缩放或单独调节宽高，在「分数与判定」「游玩信息」「实时与素材」「训练」中编辑 30 种组件。可点「复制」或按 Ctrl+D 增加副本，独立调整[样式、文字和图片](../../game/pages/play/hud/appearance.tscn)。选择「套用布局 → 实时数据」可预览 PP、UR、CPS 和按键轨迹。画布上方可按皮肤和键数切换编辑对象。点皮肤旁的[复制按钮](../../game/pages/play/hud/copy_layout.tscn)可预览其他皮肤的布局，按住「对比」查看原布局。点「应用」才保存所有已改布局，当前游戏选皮保持不变。
- 选「套用布局 → 训练统计」启用[训练 HUD](live.md#训练-hud)，顶部「导入 / 导出」支持 .ynhud 文件。Windows 的「外观」中搜索 OBS 打开[直播设置](live.md#windows-直播)，默认关闭。
- 「显示」中可搜索 `storyboard`、`mp4` 或 `background dim`，调整[故事板、背景视频与游玩背景暗度](storyboard.md#如何使用)。
- 音量、判定线、轨宽、游玩背景暗度和看板娘大小可拖动同行的[滑条](../../game/pages/settings/slider.gd)，也可点右侧[数值](../../game/pages/settings/percentage.gd)输入整数。回车或移开焦点确认，Esc 取消，越界值不生效。悬停或键盘聚焦时展开刻度，拖动时对照起始值和实时值，滑块移开后短线标出默认位置。拖动大小时[背景遮罩](../../game/pages/settings/scrim.gdshader)减淡，松手后恢复。
- 「已修改」显示偏离默认值的偏好数量，点击可只看这些项。点选项左侧的粉色回转箭头可单独还原。列表空白时点「显示全部设置」可退出筛选或清空搜索。[首页](../../game/pages/home/home.gd)沿用 `user://home.cfg` 保存首页音量、静音、界面动效、看板娘显隐和大小。
- 抽屉里的总音量、静音、局内音乐和打击音与[选曲和暂停调音](play.md#暂停与准备时间)同步。切歌、播放、暂停和波形定位集中在首页右上角的[播放器](../../game/pages/home/player.gd)。
- [Windows 入口](../../game/app/windows.gd)接入[音频输出](audio.md)与[皮肤](skins.md)，两个子面板分别管理自己的配置，不参与抽屉还原。音频行显示已配置的后端和采样率，实际输出参数见子面板。首页独立预览中这两项禁用。
- Windows 已检查 2560×1440 中英日韩四语、1024×768 英文和 1680×720 中文预览。另有 1920×1080 中英文画面、子面板入口和 1280×720、1280×800、1024×768、2560×1080 控件位置的验证记录。抽屉预览使用静音驱动，移动端触控与安全区待真机验证。
- [抽屉短测](../../tests/Home/settings.gd)使用 `--headless --fixed-fps 60 --path game --script ../tests/Home/settings.gd`，覆盖键盘导航、百分比编辑、还原计数、筛选回位和连续分类跳转。将脚本改为 [settings_motion.gd](../../tests/Home/settings_motion.gd) 检查开场中断、分类下划线、列表可用高度、搜索框回位、轨道与常用键录入、改键中途返回和连续跳转时关闭动效。[首页叠加测试](../../tests/Home/settings_overlay.gd)检查打开前后的首页位置、焦点恢复、菜单快捷键、遮罩防误触与拉手的点击、短拖、长拖及模拟触控取消。

## 显示模式与分辨率

桌面端在首页或选曲页按 **Ctrl+O → Ctrl+2**，也可搜「窗口化」或「分辨率」。[显示模式和分辨率下拉框](../../game/pages/settings/display_options.gd)选中即生效。**F11** 在全屏和进入全屏前的模式之间切换。

- **窗口化**带标题栏，可以移动、拖动边框缩放。「窗口分辨率」指游戏内容区域的像素大小。预设只列出当前工作区能容纳的尺寸，手动缩放后显示实际大小。还原时按当前屏幕重新选取合适的窗口。
- **无边框窗口**默认以非独占方式铺满当前显示器。也可在「窗口分辨率」选较小尺寸，窗口居中显示。两种窗口各自记住大小。按 **Alt+Tab** 切走时保留窗口，切回来恢复[前台帧率](pacing.md#选择帧率)，打歌时沿用[失焦暂停设置](play.md#失焦与后台运行)。
- **最大化、全屏**共用「渲染分辨率」。自动档按当前窗口像素绘制。固定档按 16:9 等比显示，宽高比不匹配时留黑边。切换只影响游戏，不改系统桌面分辨率。
- **双模显示器**建议使用「无边框窗口 → 自动」。通过显示器或 Windows 在 4K 160 Hz 和 1080p 320 Hz 间切换。[屏幕变化检测](../../game/app/desktop_watch.gd)在前台连续两次读到一致的有效桌面范围后重新适配。后台和最小化时等回到游戏再调整。超出当前屏幕的窗口尺寸和固定渲染分辨率临时回退，切回大屏后恢复偏好。只改变游戏渲染分辨率不会切换显示器档位。
- [正式入口](../../game/app/windows.gd)启用[显示偏好](../../game/app/display_settings.gd)，将模式、退出全屏的去向、普通窗口大小和渲染分辨率保存到 `user://display.cfg`。[尺寸适配](../../game/app/display_resolution.gd)在原尺寸超出当前屏幕时回退。独立场景预览不读写这份配置。移动端隐藏这两项。

Windows 已用实窗检查四种模式切换、F11、实际渲染尺寸、单项还原和配置恢复。将 `APPDATA` 与 `NEKO_ISOLATED_LIBRARY` 指向同一空临时目录，用 Godot .NET 执行 `--path game --audio-driver Dummy --script ../tests/Home/display.gd` 运行[显示短测](../../tests/Home/display.gd)。已在 1080p 实窗上模拟双模切换、临时断连、窗口模式丢失和大尺寸回退。实体双模面板及多显示器切换尚未实测。

## 同步 osu!

Windows 首次发现本机配置时，[首页提示](../../game/pages/settings/osu_sync/offer.tscn)可直接进入[同步面板](../../game/pages/settings/osu_sync/panel.tscn)，也可稍后在首页或选曲按 **Ctrl+O**，点右上角关闭按钮左侧的「同步 osu!」或搜索 `osu! sync`。选择目录、stable 的 `osu!.用户名.cfg` 或 lazer 的 `client.realm`，展开快捷键核对后勾选需要的项目。确认前不会应用改动。

- [来源发现](../../src/Library/OsuProfileLocations.cs)优先使用上次选择，其次检查已挂载目录和常见安装位置。找不到已选文件时不会自动切换来源。[读取桥](../../game/bridge/OsuSyncSource.cs)在后台读取[支持的配置项](../../src/Library/OsuProfile.cs)，包括 lazer 同目录的 `game.ini`、`framework.ini`。只读本地来源，不导入账号或云端数据。
- [同步流程](../../game/app/osu_sync.gd)用 `user://osu-sync.cfg` 保存一个来源、勾选项和各组上次的值。自动同步在启动、回到前台以及菜单中每 15 秒检查一次，仅应用变化的组。打歌和编辑设置时暂缓。停止后保留已有设置。[曲库及收藏夹](library.md)只读挂载，独立更新，需在曲库管理中移除。[回放](replays.md)有独立的自动导入开关，匹配后显示在选曲排名里。
- [分组与合并](../../game/app/osu_profile.gd)分别处理轨道和操作，冲突或无法识别时保留该项原键位。导入轨道占用单盘转盘键时，按已有 BMS 规则给转盘换一个空闲键。下落流速按 osu!mania 单位导入，背景包括暗度、故事板和视频。局内音乐、键音音量和全局判定偏移默认不选，偏移按 1× 换算，换设备后建议重新校准。
- 「全部打歌皮肤」和「跟随当前皮肤」可以分别开启。只想导入并自己挑选时，保留第一项并取消第二项。来源范围、预设和去重见[自动同步 osu! 皮肤](skins.md#自动同步-osu-皮肤)。

Windows .NET 增量构建后，给每次测试单独建一个空临时目录，把 `APPDATA` 和 `NEKO_ISOLATED_SETTINGS` 都指向它。用 Godot .NET 运行 `--headless --audio-driver Dummy --path game --script ../tests/Home/osu_sync.gd` 做[同步短测](../../tests/Home/osu_sync.gd)，或换为 [osu_onboarding.gd](../../tests/Home/osu_onboarding.gd) 验证首页到选曲。前者可通过 `NEKO_OSU_PROFILE` 指定含自定义打歌皮肤的本机配置。移动端未接入。

## 快捷键

点击「修改键位」→ **HID · MIDI** 打开[外设键位](../../game/pages/settings/device_keys.tscn)。选中轨道或局内操作后也能直接按下外设键。悬停键盘键帽可查看附加绑定。[外设配置](../../game/app/device_bindings.gd)和键盘共用一次应用或取消，导入 osu! 不改外设绑定。连续录入、试按、通道与平台限制见 [HID 和 MIDI](pacing.md#hid-和-midi)。

桌面端可在「修改键位」旁打开[磁轴与快速触发测试](pacing.md#磁轴与快速触发)，或在设置内搜索「磁轴」「键程」或「RT」。面板读取已保存的键位，提供 4K、7K 快捷切换和「更多键数」。[按键表](../../game/pages/settings/key_test/key_table.gd)负责展示自由测试、RT 连点和长按稳定性的逐键结果。Windows 检测到兼容的有线 Falchion Ace 75 HE 后显示[实时键程](../../game/pages/settings/key_test/travel_panel.tscn)。点击键帽选择一个物理键，粉色标记触发点，绿色标记峰值。

在设置中搜索「判定规则」打开[判定面板](judgement.md)。选曲页默认用 **F6** 打开判定规则，用 **F7** 调节偏移，均可在选曲快捷键组内改绑。偏移键同时用于局内，不能与轨道键冲突。

首页设置按 **Ctrl+4**，打开[快捷键面板](../../game/pages/settings/shortcuts.tscn)。点键帽后按新键，同排轨道键可互换。Esc 取消录入，再按一次放弃草稿。恢复默认也要点「应用」才保存。不同页面可复用相同键，局内暂停、重试、流速不能与任一键数的轨道冲突。Esc 始终可暂停或返回，Shift 配合随机撤回上次选择。[流速微调](play.md#流速)由速度面板的开关控制。文档列出的快捷键均为默认值。

osu!mania 支持 1K–20K 独立改键。4K、7K 常显，9K 与 PMS 共用原有 9K 行，其余键数用[下拉框](../../game/pages/settings/mania_rows.gd)切换。超过十键分两排显示。[默认键位](../../game/app/mania_bindings.gd)按左右手排列，奇数键中轨用空格。磁轴测试可单独切换 BMS 同轨数布局。[改键短测](../../tests/Home/mania_keys.gd)检查旧设置兼容及 20K 保存、重载。

向下滚动操作列表可以调整同步来的附加键位，包括切换曲组、快速退出、HUD、回放逐帧和快进。点 `+` 录入，录入时按 Delete 清除可选绑定。

**BMS 转盘**可改绑单盘和双侧两组键位，开关自动打盘或选择控制器轴。单盘与两套普通键位分别检查冲突，双侧两组一起检查。详见 [BMS 操作说明](charts.md#bms)。

- **7K 中轨双键**位于快捷键面板右上方。点 `+` 后按一个键，再点「应用」。第 4 轨的主键默认是空格，改过主键也能另绑一个键。点第二个键后用 Delete 或退格清除。两键重叠时只触发一次，最后一个松开才抬键。适用于七轨布局，包括 [DJMAX 5B](charts.md#djmax)。
- [键位配置](../../game/app/shortcuts.gd)保存主键、可选的 `center_alt` 和上次同步文件路径到 `user://shortcuts.cfg`。首页将当前配置传给[游玩页](../../game/pages/play/play.gd)，选曲快捷键提示和 [PlayField](../../game/gameplay/PlayField.cs) 使用这份配置。谱面预览不显示键位。局内按下和抬起继续用原有输入时间戳。
- Windows 改键面板里的「从 osu! 同步」只导入一次键位草稿，也可拖入配置文件，点「应用」后保存。持续跟随请用[同步 osu!](#同步-osu)。[导入桥](../../game/bridge/ShortcutImport.cs)调用[只读解析](../../src/Library/OsuShortcuts.cs)，读取完整的单人 4K / 7K / 9K 和可映射的操作，保留同一动作的多条绑定。HID 和 MIDI 仍由外设面板单独维护。
- **追加绑定**开启后，点键帽再按键或滚动鼠标滚轮，按 Delete 移除最后一个附加绑定，Esc 取消。M1 / M2 / M3 对应左、右、中键，M4 / M5 是两个侧键，MW 表示滚轮方向。操作可以组合 Ctrl、Alt、Shift，每个轨道绑定使用单独的键或鼠标输入。左右修饰键不区分，超出 Godot 标准两个侧键的按钮无法直接映射。
- [绑定存储](../../game/app/binding_slots.gd)为每个操作保存一组键，为每条轨道独立保存附加键。[打歌输入与按键测试](../../game/bridge/LaneBindings.cs)合并同轨按住状态，最后一个键松开才抬轨，滚轮按瞬时点按处理。打歌保留主键的原始输入，附加键和鼠标通过 Godot 输入事件进入同一判定路径。诊断面板对带附加键的轨道使用 Godot 事件。使用与[同步短测](#同步-osu)相同的临时环境运行 [4K 静音输入短测](../../tests/Home/osu_lane_input.gd)，覆盖模拟按键、鼠标接力和暂停。未验证实体多侧键鼠标。
- Windows .NET 增量构建后，运行 [快捷键短测](../../tests/Home/shortcuts.gd)，参数为 `--headless --path game --script ../tests/Home/shortcuts.gd`。已验证 stable 样例、换位、冲突、取消、保存恢复、选曲提示和 Mods 改键。另用本机 lazer 数据读取两套布局，4K 单音符静音输入通过。移动端未接入 osu! 同步，外接键盘待验证。

## 界面语言

首页或选曲按 **Ctrl+O → 显示 → 语言**，也能在[设置抽屉](../../game/pages/settings/drawer.gd)搜索「语言」、`language`、`언어`、`言語` 或任一语言的原名。[语言入口](../../game/app/language.gd)在场景启动前读取 `user://language.cfg`。默认跟随系统，按语言代码匹配，`zh` 各地区统一显示简体中文，`en`、`ko`、`ja` 分别使用英文、韩文、日文，其余回退英文。手动选择保存成功后立即生效，重置回到跟随系统。当前语言由 Godot 的 `TranslationServer` 管理。

- 在[简中](../../game/i18n/zh_CN.po)、[英文](../../game/i18n/en.po)、[韩文](../../game/i18n/ko.po)、[日文](../../game/i18n/ja.po)中同步维护 `模块.用途` 键。新增语言时在[工程配置](../../game/project.godot)注册 PO，更新语言入口的 `OPTIONS`、[设置搜索关键词](../../game/pages/settings/drawer.tscn)和切换测试。
- 静态控件直接写键。带参数的文案优先用[动态标签](../../game/components/formatted_label.gd)和[动态按钮](../../game/components/formatted_button.gd)的 `display(模板, 参数)`。标签参数中的 `StringName` 表示待翻译的键，普通字符串保留原文。自绘控件和拼接提示在 `NOTIFICATION_TRANSLATION_CHANGED` 时更新显示，保留焦点、输入草稿和已选项。
- [F1 的 MODS 面板](mods.md)只将 32 个 Mod 名称固定为英文，分组、参数、说明和练习菜单跟随游戏语言。搜索同时匹配英文名、缩写和当前界面语言的名称。
- 底层异常用 `issue.*` 键表示，带参数时使用 [Issue.With](../../src/Core/Issue.cs)，按顺序传入字符串。文件名和错误码作为数据保留。系统和第三方异常经 [FailureReason](../../src/Runtime/FailureReason.cs) 分类，保留 HTTP 状态、JSON 行列或错误码。后台任务不读取当前语言。下载和联机继续传递原有协议码。
- [异常文案](../../game/components/issue_text.gd)在界面显示时才翻译，只有 `REASON_FIELDS` 声明的位置会递归翻译。将错误嵌入其他句子时传入 `IssueText.new(reason)`。窄状态栏使用[可点开的标签](../../game/components/issue_label.gd)，多条错误使用[可滚动的详情](../../game/components/issue_dialog.tscn)。Godot [警告日志](../../game/bridge/IssueLog.cs)复用相同的翻译。旧曲库索引仅保存了原文时，按当前语言提示重扫可获取具体原因。
- 曲名、玩家名、设备名、皮肤名和自建收藏夹名保留原文。内置分组用 `title_key` 更新名称。[谱型名称](../../game/components/difficulty/pattern_names.gd)在展示时转换，曲库索引、筛选条件和统计仍用原始标识。 下载页的状态标记和筛选标签共用曲库的状态词条，搜索参数保留原文。顶部失败提示优先使用 `download.brief.*`，队列和悬浮提示显示完整原因。
- 从仓库根目录运行 `godot --headless --path game -s ../tests/I18n/catalog.gd`，用[词条检查](../../tests/I18n/catalog.gd)核对语言包注册、重复键、缺词、占位符及源码中的键引用。[底层检查](../../tests/I18n/issue_sources.gd)一并扫描 C# 异常、下载及联机返回码。缺词时回退英文。
- 运行 `godot --headless --path game -s ../tests/I18n/switch.gd`，用[场景短测](../../tests/I18n/switch.gd)检查语言匹配、设置搜索、标题对齐、帧率和音频选项。替换脚本名可检查[选曲、BPM 草稿及分组](../../tests/I18n/selection.gd)、[皮肤、偏移输入、回放和分析布局](../../tests/I18n/panels.gd)、[下载卡片与队列](../../tests/I18n/downloads.gd)。这些测试只切换当前进程语言，使用示例数据，不写入玩家偏好。
- `dotnet run --project tests/Play --no-restore -- --issues` 检查异常分类和参数传递。`godot --headless --path game -s ../tests/I18n/issues.gd` 使用两份损坏的回放验证导入、详情、语言切换和触摸入口。先将当前进程的 `APPDATA` 与 `NEKO_ISOLATED_LIBRARY` 设为同一个空的临时目录，避免写入玩家资料。
- Windows 已验证四语切换和隔离配置下的重启恢复。在 2560×1440 实际渲染抽查首页、设置、选曲、皮肤、暂停、回放和分析等页面，另在 1024×768 和 1680×720 检查控件尺寸与换行。已短测损坏谱面与回放、头像、键位和本地难度表的报错。更新失败、联机和音频硬件错误以示例状态或模拟异常验证。独立 HTML 样稿未接入，移动端待实测。

## Godot 选曲页

首页 PLAY 进入[正式选曲场景](../../game/pages/song_select/song_select.tscn)。开发时双击[预览选曲](../../预览选曲.bat)打开 2560×1440 独立样例，或在 Godot 打开[样例场景](../../game/dev/song_select_preview.tscn)按 F6。两者使用同一套控件、样式和动效。入口、数据流、快捷键和验证见[选曲地图](song-select.md)。

## 深色选曲 HTML 参考稿

桌面默认以 **2560×1440（2K）** 预览完整画面。Windows 双击[全屏预览选曲](../../全屏预览选曲.bat)，使用 Chrome 或 Edge 独立浏览器配置，按 F11 切换全屏。也可以直接打开[选曲 HTML](../previews/song-select/index.html)，无需安装依赖或启动服务。窗口适配检查另做。

- 上下键、右侧列表滚轮、滑动或底栏前后键切歌，左右键切难度，Enter 或底栏 PLAY 预览选择。按 / 搜索，F 收藏，F1 选模组，F2 随机，Shift + F2 撤回随机，P 试听。点击中间曲绘或按 V 临时隐藏界面，再点一次或按 Esc 返回。右上角设置可调背景遮罩或减少动效。
- 预览界面保留曲名原文。左上角常驻谱师和当前难度详情，单键、长条和成绩列标题跟随当前语言。有成绩的难度提供十条样例记录，左侧每页最多显示八条，独立滚动。可在选曲工具中点「分数」或「最近」切换排序，月桂标识最高分。
- [样例数据](../previews/song-select/songs.js)提供 9 首歌和 25 张示例谱面，仅 Blue Signal 与 Waterfall 含试听片段。成绩和游玩历史是示例，收藏只在本次打开期间保留。HTML 不扫描曲库，不启动游戏。[Windows 游玩](play.md)仍使用 Godot 选曲组件。
- [样式](../previews/song-select/style.css)控制曲绘遮罩、选中位移和难度排版。[交互](../previews/song-select/select.js)负责搜索、筛选、选曲及浏览器试听。参考本机 osu!lazer `69de74737e` 的 SongSelect、BeatmapCarousel、PanelBeatmapSet 和 PanelBeatmap，独立实现展开、难度色和连切反馈。另见[预览素材](../art/song-select.md)。

## 单场景调试

用 Inspector 与 Remote 检查卡片高度、间距、选中位移和遮罩。调好后在本地场景或主题保存。修改初始化逻辑和资源绑定后可重新运行当前场景。桌面预览默认 2560×1440，另查 1920×1080、1280×720 和手机横屏 20:9。窄屏看文字与开始按钮，触屏看滑动与点按冲突。多指和安全区仍需真机验证。

[Godot 单场景运行](https://docs.godotengine.org/en/stable/getting_started/step_by_step/nodes_and_scenes.html) · [场景与脚本同步](https://docs.godotengine.org/en/stable/tutorials/scripting/debug/overview_of_debugging_tools.html)
