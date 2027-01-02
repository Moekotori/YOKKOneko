# 谱面游玩

[返回项目地图](../../MAP.md) · [Windows 音频](audio.md) · [曲库](library.md) · [皮肤与投皮](skins.md) · [UI 预览](ui.md)

## Windows 开局

双击 [启动游戏.bat](../../启动游戏.bat) 或在仓库根目录执行 `./scripts/preview.ps1 -NativeAudio`，从首页选择 PLAY。首次构建环境见[音频地图](audio.md)。独立首页和 UI 实验室保留试听预览。

- **内置曲目**提供 Blue Signal、Waterfall 的 4K 和 7K 难度。**打开谱面或图包**可选 [osu!mania、Malody Key、Quaver、Etterna、BMS 单谱和曲包](charts.md)。**打开曲库**选择谱面目录、stable 安装目录、Songs 或含 client.realm 的 lazer 数据目录。也可[批量拖入文件或目录](library.md#拖拽导入)。
- [BMS 转盘](charts.md#bms)默认手动，单盘按 **Z**，双盘按 **A** 和 **单引号**。支持键盘、触摸、滚轮和控制器轴。
- osu!mania 可自动加载[故事板和背景视频](storyboard.md)，也可拖入 `.osb` 选择同目录的难度。右上角显示菜单可切换画面，**影院** Mod 可隐藏轨道观看。
- [选曲页](song-select.md)直接输入搜索，点击键数选择全部或 1K–20K。点歌曲展开难度，点顶栏[收藏夹](song-select.md#收藏夹)查看本地与 osu! 收藏夹。上下键切难度，左右键切歌，滚轮只浏览。按 Enter、点击已选难度或点 **PLAY** 开局，Ctrl+Enter 临时自动演示。
- 单人开局和重试直接显示轨道，不显示 3、2、1。自动演示和回放也一样。首个音符前预留两秒，歌曲自带的前奏计入这两秒。前奏够长时直接播放音乐，短前奏只补足缺少的时间。谱面指定的更长开场仍会播放。
- 桌面端打歌时，[鼠标指针](../../game/pages/play/round_cursor.gd)静止 4 秒后自动隐藏，移动鼠标、暂停、失焦或退出游玩时恢复。使用透明指针以保留 Windows Raw Input 键盘注册。Windows 静音短局已验证，移动端不启用。
- 4K 默认为 **D F J K**，7K 默认为 **S D F 空格 J K L**。可在[快捷键设置](ui.md#快捷键)改绑或从 osu! 同步。按物理键位映射，也可在轨道内按下并保持触点。手动游玩通常按 Esc 暂停。开启 [No Pause](judgement.md#选曲与设置) 后，单按 Esc 直接回到选曲。各模式独立保存，仅 Etterna 和 StepMania 默认开启。[自动演奏与观看回放](replays.md#回放操作)时按空格或鼠标中键原地暂停，Esc 返回选曲。打歌画面默认隐藏曲名和难度，可在[游玩界面布局](#游玩界面布局)中开启。不显示判定规则、Mod 文字、流速控件、快捷键提示或暂停按钮。继续时在倒数结束前重新按住尚未结束的长条。单人游玩支持[快速重试与退出](#重试与结算)。
- 单人长前奏时，点击或触摸右下角[跳过前奏](../../game/pages/play/intro_skip.tscn)，也可按空格或鼠标前进键，跳到首个音符前两秒。按钮下方的进度线跟随播放时钟，离首键只剩三秒时自动收起。此后空格照常操作 7K 中间轨。自动演奏和回放用按钮或鼠标前进键跳过，空格仍控制暂停。区间练习和影院模式没有跳过入口。
- [局内快捷键](../../game/pages/play/round_controls.gd)中，Tab 切换本机前五名，Shift+Tab 切换界面，按住 Ctrl 临时显示界面。单人手动游玩时 + / − 调整本谱偏移，每次 1 ms。若已绑定轨道或其他局内操作，优先使用绑定。改动由单局驱动生效，在暂停、结束或离开时保存。
- 选曲页沿用首页音量和音频输出。外部曲目可按需加载封面和试听。确认开局时停止试听，同时播放[选曲退场和轨道入场动画](ui.md#界面动效)。音频、输入和判定就绪即启动，不等待动画。本地成绩按谱面内容和原始难度编号区分，同一 SM / SSC 的不同难度各自记录。[导入外部回放](replays.md)自动匹配难度和本局判定，不写入个人成绩。

在选曲页按 **F1** 或点击 **MODS** 可调整速度、难度、谱面和挑战。组合、持久化、暂停限制和计分见 [Mod 地图](mods.md)。

按 **Ctrl+O** 打开[设置抽屉](ui.md#设置抽屉)，调整[帧率与输入](pacing.md)、判定线、轨宽和局内音量。按 **F5** 直接打开[区间练习](studio.md#区间练习)。点头像看本机数据。结算页可打开误差分布、历史对比和本地回放。操作和限制见[练习与校准](studio.md)。

选曲页按 **F6** 调整[判定规则与智能转换](judgement.md)。切换判定保留谱面和键数，底栏显示匹配后的档位。

选曲或单人游玩按 **F7** 打开[偏移调节](studio.md#偏移调节)。游玩中先正常暂停，也可从暂停页「设置 → 偏移调节」进入。保存后继续或重试使用新偏移。自动演奏和回放不显示此按钮。

## 重试与结算

- [段位挑战](dans.md)在开局时固定该段的判定与可用 Mod。分曲统计和整段成绩共用同一组判定，违规暂停会取消当次过段资格。重试开启新挑战，退出返回原段位。
| 场景 | 重试 | 返回选曲 |
| --- | --- | --- |
| 单人打歌、暂停 | 按住重试键（默认反引号）或 Ctrl+R 200 ms | 按住 Ctrl+反引号 200 ms |
| 失败结算 | 同上，也可按 ↓ 选中重试后确认 | Esc、鼠标后退键，或按住 Ctrl+反引号 200 ms |
| 普通结算、回放结束 | 按住重试键或 Ctrl+R 200 ms，回放从头再看 | Esc、鼠标后退键或 Ctrl+反引号，单次按下生效 |

[长按确认](../../game/pages/play/quick_actions.gd)显示动作和进度，提前松开按键、切窗、切换页面或打开暂停子面板都会取消。点击重试按钮或确认选中的重试项立即生效。HID 和 MIDI 的重试命令仍按一次触发。

普通游玩在所有音符判定完成后才[进入结算](../../src/Runtime/Play/PlayEnding.cs)。从末个音符或长条尾算起，保留 0.45–0.9 秒实际时间展示反馈，主音轨提前结束也能打完长条。若故事板的最后一声采样落在谱尾后 1.2 秒内，可延长到最多 1.5 秒。纯视觉片尾不延长等待。[影院模式](storyboard.md#资源与时钟)保留片尾，区间练习沿用所选终点。

手动游玩血量耗尽会立即锁定判定和成绩。开启动效时，[音符散落并直接过渡到结算](ui.md#界面动效)，同时[减速淡出声音](audio.md#模块与时间)。演出期间，点击、轻触、按回车或空格可直接看结算，不会误开演奏分析。按方向键可跳过并直接选择操作。重试和返回快捷键照常生效。关闭动效时直接结算。

Windows 可在临时 APPDATA 下设置 `NEKO_ISOLATED_ROUND=1`，运行 `godot --headless --audio-driver Dummy --path game --script ../tests/SongSelect/health_failure.gd`。该[短测](../../tests/SongSelect/health_failure.gd)使用原生共享输出和静音 7K 谱，检查成绩冻结、动画中重试、空格跳过及退出。

[结算页](../../game/pages/play/result_card.tscn)用 ← / → 选择返回、[详细面板](../../game/pages/play/results/board/board.tscn)、演奏分析和再玩一次。底栏仅显示图标和操作名，键盘焦点用细线标记，长按重试仍按上表生效。详细面板显示逐键统计、长条分析和演奏曲线，按 Esc、鼠标后退键或点「标准结算」切回，再按 Esc 返回选曲。编辑布局时 Esc 先取消编辑。失败时 ↑ / ↓ 可在返回和重试间切换。Enter、小键盘回车或空格确认，未选择时打开[演奏分析](studio.md#结算和个人数据)。标准结算也可点分数或判定统计打开分析。[独立分析页](../../game/pages/play/review/report.tscn)默认聚焦「返回」，再次确认或按 Esc、鼠标后退键回到原来的标准结算或详细面板。焦点移到其他按钮后，确认键执行该按钮的操作。

Windows 2K [操作短测](../../tests/SongSelect/round_actions.gd)覆盖重试改绑、组合键取消、NP 长按及失败结算。[暂停控件](../../tests/SongSelect/pause.gd)和[静音短局](../../tests/SongSelect/round.gd)覆盖换肤、偏移、暂停导航、失焦和重试。使用隔离配置、模拟输入和无窗口模式，实体键鼠、移动端和多指触摸待实测。

## 失焦与后台运行

桌面端默认切窗后继续打歌、自动演奏和回放，后台仍按[帧率设置](pacing.md#选择帧率)限帧。手动局会释放已按下的轨道，切回前不再接收输入，期间的漏击照常判定。按 **Ctrl+O → 显示 → 失焦时自动暂停** 可恢复切窗暂停，回到游戏后手动继续。

[窗口状态](../../game/app/window_activity.gd)分别跟踪焦点与系统挂起。[游玩页](../../game/pages/play/play.gd)在开局、重试和游玩期间读取同一份[设置](../../game/app/play_tuning.gd)。移动端失焦和系统挂起仍自动暂停，不消耗手动暂停次数。Windows 2K [静音短局](../../tests/SongSelect/round.gd)已模拟失焦、恢复和挂起，验证触点释放和 Raw Input 重新注册，移动端未复测。

## 局内判定条

[判定条](../../game/gameplay/hud/hit_error_bar.tscn)用细色带显示判定窗，中央圆环表示准点，左早右晚。进入[游玩界面布局](#游玩界面布局)的「分数与判定 → 判定条」可以移动、缩放、调透明度或隐藏。手动定位优先，单项还原后恢复自动定位。精简布局默认关闭。

- [自动定位](../../game/gameplay/hud/HitErrorLayout.cs)优先在按键下方居中，反向皮肤放在上方。随实际轨宽、判定线和游玩区域调整，避开其他 HUD、挡板、BMS 仪表和进度星标。窄缝会缩短刻度或收窄色带，放不下时移到判定线侧边。左右都没有空间时才使用音符进入端。
- 换肤时在解码线程测量[按键、提示线和挡板的可见范围](../../game/gameplay/skins/StageClearance.cs)，[采样](../../game/gameplay/skins/SpriteRows.cs)时排除透明留白、纯色延伸和与黑色轨道融为一体的遮罩。两侧各用 128×64 的[占用图](../../game/gameplay/skins/StageBorder.cs)合并动画帧，在判定线附近查找插画之间的空位，复杂变换按整格预留。还会避开 BGA、ORBIT 的 BPM 读数和显示器边框。按键两种状态和血条指针的移动范围一起预留，打击和血量变化不会挪动判定条。暂停编辑复用测量结果。
- 圆头短线横跨色带，向上较长表示按下，向下较长表示抬键音符或有尾判的长条松键。最新一次输入加亮。每个标记在实际偏差位置展开，随后缩短淡出。上方小箭头表示近期按下的加权平均位置，新按键的权重在 72 谱面毫秒内渐入。
- 偏差数字默认隐藏。选中判定条，开启「显示偏差毫秒数」并点「应用」，可按皮肤和键数保存设置。数字显示最近一次输入的原始谱面偏差，保留一位小数。开启后自动定位会为数字留出高度，判定和刻度映射不变。
- 色带和标记按本局[生效判定窗](judgement.md)使用[同一刻度](../../src/Runtime/Play/HitErrorScale.cs)。[aerial](../../game/gameplay/skins/AerialHud.cs)为色带、历史标记和毫秒读数使用本皮肤的判定颜色，换肤后恢复。定位使用未取整的偏差，尾判和转盘按各档早晚窗口分别映射到色带。O2Jam 按每次输入的实际判定窗定位，跨 BPM 长条尾判沿用按下时的窗口。空按、炸弹、超时漏击、自动收尾和滚条续按不新增标记。
- [判定器](../../src/Core/Play/Judgement.cs)按输入记录[最近 64 次偏差](../../src/Core/Play/HitTimings.cs)，[帧快照](../../src/Runtime/Play/PlayFrame.cs)只在记录变化时复制。[静态色带](../../game/gameplay/hud/HitErrorBar.cs)与[动态标记](../../game/gameplay/hud/HitErrorMarks.cs)分开绘制。标记增量写入环形缓冲区，用[可复用的 MultiMesh](../../game/gameplay/hud/HitErrorTicks.cs)批量绘制[圆头短线](../../game/gameplay/hud/timing_tick.svg)。按判定时钟随渲染帧刷新，在 2400 谱面毫秒内淡出，与画面偏移无关。时钟停止或没有标记时停止刷新。回放跳转重建对应时刻的记录，重试清空。

Windows 2560×1440 已用 HUD 示例数据检查新版判定条在 rin 4K、默认 4K 和开启毫秒读数的 7K 下的显示。[布局短测](../../tests/Hud/layout.gd)覆盖手动定位、复制、避让与读数开关。以下大批量皮肤检查和性能数据来自改版前。

Windows 2560×1440 下逐组加载并截图，覆盖本机 55 个 osu!mania 皮肤包、默认皮肤和三套内置 BMS 主题。4K 共 58 组，7K 共 48 组，其余八种列数共 32 组。用 Godot .NET 加 `--headless --audio-driver Dummy --path game --script ../tests/Hud/hit_error_skins.gd` 运行[只读布局巡检](../../tests/Hud/hit_error_skins.gd)。本次在 4∶3、16∶9、21∶9 三种画布上各检查八种布局，共 3,312 项通过。每台机器的组合数取决于已安装的皮肤。

Minato Aqua 4K 和 WhiteCat 7K 各在静音短局模拟五次触摸，核对位置稳定和数字默认隐藏。另测了暂停换肤与保存恢复。[测试皮肤包](../../tests/Hud/skins.gd)覆盖 Quaver、Etterna、反向和透明留白。运行 `dotnet run --project tests/Play -- --input` 检查[各预设的变速判定窗边界、同帧多键、长条、重试与回放定位](../../tests/Play/HitTimingChecks.cs)。移动真机和未安装的第三方皮肤待验。

Windows Debug、Godot 4.6.3 .NET、OpenGL、RTX 5070 Ti、2560×1440 下在独立判定条场景同时显示 64 条合成记录，预热 32 帧后采样 160 帧。绘制指令生成耗时 P50 / P95 / P99 从 29.5 / 36.0 / 69.0 μs 降到 11.4 / 16.5 / 34.7 μs，托管分配 P50 / P95 为 0 B。该数据只衡量组件生成绘制指令的开销，不能推算整局帧时间或硬件输入延迟。

## 游玩界面布局

在首页或选曲页打开 **Ctrl+O → 外观 → 游玩界面 → 编辑布局**，或点暂停页左下角的 **设置 → 编辑布局**。从暂停页进入时会选中当前谱面的键数。应用或取消都会返回暂停页的设置栏，继续或重试时使用已保存的布局。

也可以从[皮肤面板](skins.md#适配范围)右上角点「编辑布局」，编辑正在预览的皮肤。编辑器顶部的「[实时段位](live.md#实时段位)」开关与右侧「训练」中的同名组件同步。开启后选中面板，可拖动、缩放和调透明度，点「应用」保存。Windows 已通过[皮肤入口短测](../../tests/Hud/skin_entry.gd)和[暂停续玩短测](../../tests/Hud/round.gd)，移动端待验。

- 打开[编辑器](../../game/pages/play/hud/editor.tscn)会先选中「游玩区域」。顶栏切换 4K、7K 和其他键数，右栏切换组件分类，两处都用[冰蓝下划线](../../game/pages/play/hud/tab_strip.gd)标出当前项。画布选框和右栏高亮行对应同一个组件。[画布刻度](../../game/pages/play/hud/canvas_guides.gd)标出中心和等分位置，按空格全屏预览时隐藏。[编辑器主题](../../game/pages/play/hud/controls.tres)取色自[首页纸箱猫](../art/home.md)的头发、耳机和光环，仅用于编辑控件，预览保留皮肤配色。
- 拖动轨道移动，拖右下角等比缩放，拖右边或下边单独调宽或高。三项均可用滑杆调到 50% 至 180%，宽高倍率叠加在整体缩放上。右栏显示可见区域的设计尺寸。满高时先缩小高度再上下移动。放大时宽度受屏幕限制，触屏还会留出暂停空间。高度超出画面时裁去音符进入的一侧。
- [游玩区域](../../game/gameplay/hud/PlayArea.cs)在当前轨宽和判定线设置基础上同步调整轨道、音符、按键、特效与触控范围。判定时机和音频时钟保持不变。默认连击和判定跟随轨道。三套[内置音符皮肤](skins.md#内置音符皮肤)的连击在上、判定在下，[间距](../../game/gameplay/hud/HudLayout.cs)按文字高度和动画幅度预留。缩短轨道时保持间距，手动定位后使用各自的屏幕坐标。游玩区域始终保留，套用预设会保留区域设置。单项还原可恢复皮肤原始区域。
- 拖动组件改变位置。滚轮、右下角手柄和键盘加减键均可缩放，按住 Shift 滚动或按加减键每次微调 1%。开启自动对齐时游玩区域吸附到画面中心线，其他组件还会吸附到同侧边缘或中心。按住 Alt 拖动可临时关闭对齐。用 X、Y 输入中心坐标或用方向键微调，按住 Shift 每次移动 10 个设计单位。点眼睛切换显隐。
- 31 种组件均可重复放置。选中组件后点[复制](../../game/pages/play/hud/appearance.tscn)或按 Ctrl+D，每份独立保存位置、大小、透明度、显隐和[原样、玻璃、霓虹、条纹](../../game/gameplay/hud/HudPlate.cs)外观。内置文字随样式[切换字形与光影](../../game/gameplay/hud/counters.tres)。首次启用「实时与素材」或「训练」中的组件时会[优先找轨道旁的空位](../../game/pages/play/hud/placement.gd)，重新打开保留已设位置。点垃圾桶或按 Delete 删除副本，原件按 Delete 只切换显隐。每组布局最多增加 48 份，图片含原件最多 8 张。游玩区域只有一个。
- 「套用布局 → 训练统计」预览[六种训练组件](live.md#训练-hud)，包括可单独开启的[实时段位](live.md#实时段位)。在「导入 / 导出」可以[分享整套布局或选中组件](live.md#布局分享)。[OBS 布局](live.md#windows-直播)独立编辑。
- 「实时与素材」中的[实时 PP](../../src/Runtime/Play/LivePerformance.cs)按已判定谱段的[mania 星级](../../src/Core/Play/TimedManiaStars.cs)和[实时成绩](../../src/Core/Play/ManiaPerformance.cs)在本机估算，仅供参考。启用 PP 或相应文字变量才在后台计算分段难度。[UR](../../src/Core/Play/HitTimings.cs)显示有效击打按实际倍率换算的毫秒偏差标准差乘 10。[CPS](../../src/Runtime/Play/PlayKeyHistory.cs)统计最近一秒按下次数，同时按下分开计数，暂停恢复接按不重复计数。[按键轨迹](../../game/gameplay/hud/KeyFlow.cs)展示最近 1.8 秒的按下和松开，沿用回放的输入时间。
- [动态文字](../../game/gameplay/hud/HudText.cs)每份最多 180 字符，点「变量」从[四组共 48 项](../../game/pages/play/hud/tokens.gd)插入实时数据、谱面信息、分数判定或训练统计。例如 `{Title} · {PP} / {MaxPP} pp`，其中 `{MaxPP}` 为全曲理论值，`{Accuracy}` 为实时准确率，`{OD}` 为谱面判定难度。另兼容 `{StarRating}` 和 `{Length}`。可复制文字组件分行排版。
- [图片导入](../../game/app/hud_pictures.gd)支持 PNG、JPG、WebP，单个文件上限 16 MiB、约 1600 万像素、单边 8192 像素。保留比例和透明度，最长边缩至 1024 像素以内，按内容存到 `user://hud-pictures/`。缩放范围 10% 至 500%。开局前加载，重复图片共用纹理。找不到素材时编辑器显示占位框，游玩时跳过。
- [内置判定动效](../../game/gameplay/hud/JudgementFeedback.cs)由[局内计数器](../../game/gameplay/PlayCounters.cs)接收本局结果，沿用各模式的档名。连击在命中后 32–40 ms 放大至 113%，轻微回缩后于 195 ms 回稳。判定从下方浮入，消失时略向上移。连续间隔不超过 112 ms 时收住缩放，连击照常更新。同一帧收到多档时优先显示较差档，断连判定保留 180 ms，实际连击清零时旧数字转为粉色并在 165 ms 内下落淡出。重新起连时立即替换旧数字，55 ms 内消除起连缩放。专用 BMS 反馈和皮肤贴图沿用原路径。短验用 [判定动效用例](../../tests/Play/JudgementFeedbackChecks.cs) `dotnet run --project tests/Play -- --judgement-feedback`。Windows 已用 4K Lilac Arrow 模拟触控短局检查命中、断连、重新起连与两行文字间距。7K O2Jam 自动演奏样例已检查稀疏段和每秒 30 个音符的双押混合段，真人打歌和移动端待验。
- 内置分数和当前准确率使用[等宽数字](../../game/gameplay/hud/counters.tres)，默认在右上角右对齐。皮肤只提供分数贴图时，内置准确率紧跟在下方，仍可独立移动。「分数与判定」可额外开启最高可达准确率（MAX）、最高连击和失误数。
- 「游玩信息」可开启实时 BPM、播放倍率、剩余时间、进度百分比和[按键状态](../../game/gameplay/hud/KeyStrip.cs)。[实时 BPM 和剩余时间](../../game/gameplay/hud/HudMetrics.cs)按当前播放倍率换算，剩余时间不计开头准备时间。百分比跟随进度条，按键状态跟随实际亮键，支持回放。
- [歌曲进度](../../game/gameplay/hud/SongProgress.cs)默认在准确率左侧以小扇形显示，从十二点方向顺时针填充。扇形随准确率整数位数调整横向位置，手动定位后保持固定。BMS 皮肤保留专用进度仪表，切到「内置」可使用小扇形。Windows 已检查 2K 下的 4K 和 7K 预览及换肤，移动端待验。
- 新增数字读数、分数、准确率、[最高可达准确率](training.md#回放与失误练习)、连击、进度条、时间和曲目信息可以改色。判定、判定统计、[回放排名和分差](replays.md#回放对手)和血条保留状态色。分差需要对比成绩。时间、曲目信息和判定统计默认隐藏。Shift+Tab 临时隐藏界面，影院模式沿用原有隐藏规则。
- 血条默认跟随皮肤，可在「游玩信息 → 血条」切换到[内置血条](../../game/gameplay/hud/health.tscn)，也可整体移动、缩放或隐藏。启用血量判定时，内置样式默认在左上角用白色显示 HP、血条和剩余百分比，低于 30% 时[三者一起变为淡红色](../../game/gameplay/hud/HealthGauge.cs)。Windows 已短测透明血条与内置样式切换，移动端待验。
- 每套皮肤分别保存 4K、7K、其他键数三组布局。画布左上角的[皮肤选择器](../../game/pages/play/hud/skin_chooser.tscn)默认跟随实际选皮。切换编辑对象会保留已改动的[草稿](../../game/pages/play/hud/draft.gd)。点「回到当前使用的皮肤」可继续编辑正在使用的布局。在编辑器中切换不会改变游戏选皮。要在本局换肤，使用暂停页的「切换皮肤」。
- 点皮肤名旁的叠方框或「套用布局 → 从其他皮肤复制布局」，在[来源列表](../../game/pages/play/hud/copy_layout.tscn)中选择键数组和皮肤。已自定义的布局排在前面，可按名称、作者或格式搜索。预览沿用目标皮肤的贴图，按住「对比」查看原布局。点「复制」带入来源的游玩区域和所有组件设置，包括尚未应用的调整。复制后可以独立修改，按 Esc 放弃本次预览。
- 可套用精简、详细或[实时数据](../../game/pages/play/hud/live_preset.gd)布局、复制同一皮肤的其他键数组、还原单项或当前布局。Ctrl+Z 撤销，Ctrl+Y 重做，历史操作会回到对应的皮肤和键数组。按空格可切换全屏预览，点画面或按 Esc 返回编辑。点「应用」或按 Enter 一次保存本次编辑的全部布局，按 Esc 取消。设置抽屉的「已修改」可还原所有皮肤和键数，应用前能一次撤销。
- 分数、准确率、连击、判定、血条和进度条有对应皮肤绘制时可单独切换「皮肤 / 内置」。移动、缩放、改色和不透明度保留皮肤样式。遇到透明占位图时可切到内置。数字不齐或百分号贴图过宽时，受影响的读数自动使用内置文字。实战判定仍按本局规则匹配。全局「使用内置 HUD」优先，具体格式见[皮肤适配范围](skins.md#适配范围)。
- [布局配置](../../game/app/hud_profiles.gd)由游玩设置持有，位置按安全区宽高比例存入 `user://hud-layout.cfg`。用实际加载的皮肤 ID 和键数组定位，只写修改项，保存失败保留草稿。旧版数字分区保留为未单独配置时的初值，单独还原后使用该皮肤的默认布局。[无声示例](../../game/gameplay/hud/HudSample.cs)与实战共用[场景](../../game/gameplay/field.tscn)和[布局计算](../../game/gameplay/hud/HudLayout.cs)。暂停时[预览](../../game/bridge/HudSkins.cs)沿用本局的轨道配置和贴图。
- 轨道触点优先打歌。分数隐藏或完全落在轨道内时，可触摸轨道外的右上角暂停。若右侧空间不足，使用左上角。

按 F6 可单独预览内置场景。Windows 增量构建后可在仓库根目录用 Godot .NET 加 `--headless --audio-driver Dummy --path game --script ../tests/Hud/layout.gd` 做[交互短测](../../tests/Hud/layout.gd)。运行[分皮肤保存与旧布局兼容](../../tests/Hud/profiles.gd)、[换肤与复制](../../tests/Hud/skins.gd)或[组件副本与素材](../../tests/Hud/widgets.gd)时替换脚本路径，每次将 APPDATA 和 NEKO_ISOLATED_LIBRARY 指向同一个全新临时目录。[静音短局](../../tests/Hud/round.gd)需隔离 APPDATA 并设置 `NEKO_ISOLATED_ROUND=1`。默认 4K，追加 `-- --7k` 测 7K，临时配置已启用带数字的皮肤时可加 `--skin` 校验实战贴图、暂停预览和换肤后恢复布局。运行 `dotnet run --project tests/Play -- --hud` 短测[分段星级、实时读数与回放](../../tests/Play/HudChecks.cs)。Windows 2K、小窗、4K / 7K 暂停编辑和双盘 BMS 已检查。模拟触摸覆盖区域移动缩放后的首尾轨、区域外松手和转盘。另用 55 个本机 osu!mania 皮肤副本各选一个兼容键数检查加载及连击移动缩放，32 个用 4K，23 个用 7K。仅抽样进歌，移动端与实体多点触控待验证。

## 暂停与准备时间

单人手动游玩时按 Esc、鼠标中键、鼠标后退键或点击轨道外的分数（默认在右上角）打开[暂停页](../../game/pages/play/pause/pause.tscn)。开启 [NP](mods.md) 时，右上角显示剩余暂停次数。次数用尽后在局内按住上述按键或分数区域 **500 ms** 才会退出本局，提前松开或拖离会取消。

[本局曲绘](../../game/pages/play/play.gd)按谱面编号接收大图，复用[选曲已加载的同谱封面](../../game/pages/song_select/wallpaper.gd)。无图或等待加载时显示深色底，忽略其他难度的回调、缩略图和菜单壁纸。[暮色背景](../../game/pages/play/pause/dusk.tscn)用整张封面的 [32×32 采样](../../game/pages/play/pause/dusk_palette.gd)确定色调和亮度，按窗口比例裁切并[柔焦](../../game/pages/play/pause/dusk_blur.gdshader)。静止时复用柔焦图。展开「设置」时保留暂停页的[渐暗效果](../../game/pages/play/pause/jacket.gdshader)，即使游玩暗度设为 100% 也能看到曲绘。

Windows 已用 4K / 7K 的本地 osu!lazer 谱面检查 2K 暂停场景，覆盖冷暖曲绘和缺图。在窗口模式下用 `--path game --audio-driver Dummy --script ../tests/SongSelect/dusk.gd` 可检查[取色、静止画面和暗度预览](../../tests/SongSelect/dusk.gd)。移动端渲染待实测。

右下角的[谱面信息](../../game/pages/play/pause/jacket.gd)显示曲名、难度、键数、当前准确率、连击和失误。手动游玩时还显示 **Pauses** 和 **Retries**。Pauses 统计本次尝试中已生效的主动暂停，含当前这次。失焦和设备中断不计入，继续和跳过前奏保留次数，重试或开始下一轮练习时清零。Retries 只在主动重试成功时累加，进入新局或设置新练习区间时归零。

[密度图](../../game/pages/play/pause/timeline.gd)用白点标出暂停位置，练习时还会标出原曲中的练习区间。[单局会话](../../src/Runtime/Play/PlaySession.cs)在开局时从整谱生成密度数据，重试和练习循环复用。

左侧 PAUSE 标题沿用[选曲顶栏字体](../../game/pages/song_select/bar_type.tres)，下方的四个操作依次为继续、重试、切换皮肤和返回选曲。[选中项](../../game/pages/play/pause/action.gd)有笔划下划线，键盘快捷键随焦点显示。游玩时可[切换皮肤、调节挡板和投皮](skins.md#暂停时切换皮肤)，确认后保持暂停。

暂停时按 **Ctrl+O** 或点左下角的[设置](../../game/pages/play/pause/tool.gd)，右侧的谱面信息会换成[设置栏](../../game/pages/play/pause/dock.gd)。可直接改[流速](#流速)、准备时间、[游玩背景暗度和暂停背景亮度](../../game/pages/play/pause/background_dim.tscn)，下方可进入「[编辑布局](#游玩界面布局)」和「[偏移调节](studio.md#偏移调节)」。再按一次快捷键、点齿轮、点关闭或按 Esc 收起设置，仍停在暂停页。

[音量面板](../../game/pages/play/mixer.tscn)与[选曲顶栏](song-select.md#打开与操作)共用。[总音量和静音](../../game/app/play_volume.gd)与首页同步，直接影响试听。局内音乐和打击音各自按总音量的百分比调节，松开滑杆保存到[游玩设置](../../game/app/play_tuning.gd)。这两路调到零时会记住上次的非零值。开局、继续或重试时，[混音](../../src/Runtime/Play/MutedTrack.cs)使用最新比例并保留 Muted 的效果。返回选曲后仍可查看和修改两路比例，试听只受总音量控制。

设置收起时按 F3 / F4 调速会[短暂显示当前流速](../../game/pages/play/pause/speed_hint.gd)。游玩背景暗度在右侧缩略图中预览，继续或重试时生效，范围和影院模式限制见[显示偏好](storyboard.md#如何使用)。

「暂停背景亮度」只调节暂停页背景，拖动滑杆或点加减按钮即时生效。0% 为黑底，70% 保留原有亮度，最高 100%。点回转箭头恢复默认值。离开暂停页时，[显示偏好](../../game/app/play_visuals.gd)将两项分别保存到 `user://play-visuals.cfg`。Windows 已用[静音短局](../../tests/SongSelect/round.gd)和[窗口渲染短测](../../tests/SongSelect/dusk.gd)检查快捷键、保存、亮度两端和还原，移动端待验。

点按、拖动分段条或用加减按钮调整继续前的准备时间。范围 0.5–5 秒，每格 0.5 秒，点回转箭头恢复默认的 1.5 秒。[游玩设置](../../game/app/play_tuning.gd)将毫秒值保存到 `user://play-tuning.cfg`，4K 和 7K 共用。

[主菜单](../../game/pages/play/menu_navigation.gd)用 ↑ / ↓ 循环选项，刚打开时按 ↓ 选继续，按 ↑ 选返回。滑杆有焦点时用 ← / → 微调，↑ / ↓ 回到菜单。Enter、小键盘回车或空格确认当前项，未选择时默认继续。Esc、鼠标中键和后退键先收起设置栏，在主菜单直接继续。自动演奏和回放中点[控制条](replays.md#回放操作)上的调节图标或分数也能打开此菜单，空格可直接续播。换肤、偏移或播放控制面板中，Esc 和鼠标后退先处理当前面板。

点继续后，[倒计时](../../game/gameplay/hud/ResumeCountdown.cs)在轨道中央稍偏上显示，反向滚动时稍偏下。数字按秒递减，设为 2.5 秒时先显示半秒的「2.5」，再显示「2、1」。数字下的进度条随剩余时间缩短。

手动游玩若有长条需要续按，[键位提示](../../game/pages/play/pause/advice.gd)会点亮对应的自定义按键，移动端显示轨道号。滚条、自动演奏和回放不要求续按。在倒数结束前重新按住对应键，判定线旁的粉色箭头会变为绿色对勾，提前松开会恢复箭头。全部接回时倒数标记变绿。提示读取[判定器](../../src/Core/Play/Judgement.cs)给出的续按轨道和[当前帧](../../src/Runtime/Play/PlayFrame.cs)的按键状态。

[PlayBridge](../../game/bridge/PlayBridge.cs)把准备时间传给单局会话，恢复时按音频时钟倒数，实际等待时间不随倍速变化。自动演奏和回放可随时调速，暂停页提供播放控制，隐藏重试次数、准备时间和偏移，继续时不倒数。区间练习可从选曲页 F5、全谱拖选或[失误片段](training.md#回放与失误练习)进入，开始及循环时保留 1.5 秒倒数。

开启失焦暂停时，切窗会取消正在启动的 Windows [独占输出](audio.md#打歌优先独占)。游玩期间 WASAPI 设备失效时，[判定线程](../../src/Runtime/Play/RoundDriver.cs)停止读取输入并保留最后一次有效判定。暂停不消耗 Mod 次数，重新连接后按继续，建立新时钟并在准备时间内续按。恢复仍打不开设备时保留暂停页，首次开流尚未成功时从原开局或练习起点开始。解码和谱面错误仍走错误页。

[试听失焦测试](../../tests/SongSelect/exclusive_focus.gd)使用替身验证正在播放、加载中和后台切歌。[开局取消测试](../../tests/SongSelect/exclusive_cancel.gd)使用真实 Windows 桥接和不存在的端点，需隔离用户目录并设置 `NEKO_ISOLATED_ROUND=1`。

在 Godot .NET 中构建后打开[独立预览](../../game/dev/pause_preview.tscn)按 F6，可用示例数据检查布局和调节控件，不写入设置。仓库根目录运行 `godot --headless --audio-driver Dummy --path game --script ../tests/SongSelect/pause.gd` 检查[控件交互、改键和安全区](../../tests/SongSelect/pause.gd)，用 `dotnet run --project tests/Play -- --studio` 检查准备时间、长条续按和回放变速。Windows 2560×1440 已用 4K 静音短谱和模拟按键验证双长条分次接回、重试清空提示及返回选曲。另检查了设置栏开合、键盘调速、换肤、偏移、[取消编辑](../../tests/Hud/layout.gd)和[应用布局后逐层返回](../../tests/Hud/round.gd)，以及小窗与四种语言。移动端和实体多指续按待验证。

## 流速

选曲点底部流速按钮，或在暂停页打开设置。在滑杆左侧选 **↑ 上滚（Upscroll）**、**↓ 下滚（Downscroll）** 或 **↕ 自动**。上滚时音符从下往上靠近判定线，下滚相反。方向全局保存，适用于全部谱面。自动沿用打歌皮肤的方向，默认轨道和无皮肤的选曲预览向下滚动。手动选择时预览和实战同步切换，不改变音符时间、按键顺序、谱内变速或判定。Windows 2K 已用 [8K 静音谱](../../tests/SongSelect/stepmania.gd)检查切换和模拟触控，第三方皮肤及移动端待验。

[选曲面板](../../game/pages/song_select/speed_panel.tscn)和[暂停页](../../game/pages/play/scroll_speed.tscn)点游戏名切换单位。向右拖动或点 **+** 加速，向左拖动或点 **−** 减速。游玩或暂停时可按 **F4** 加速、**F3** 减速。局内也可用快捷键。展开列表即可查看六种等效值。点数值输入后按 Enter 确认。纯数字使用当前单位，[带单位的输入](../../game/pages/play/scroll_text.gd)如 `Mania 35`、`C600`、`Quaver 32.6`、`200%`、`450 ms`、`GN270` 自动换算到当前单位。

「微调」仅改变拖动、加减和快捷键的步长。输入保留小数，切换单位或微调不改速度。加减从实际流速走到对应方向的下一个刻度。可用范围以 Mania 1–40 为准，超出范围的正数限制在端点。

| 单位 | 约合范围 | 常规步长 | 微调步长 |
| --- | --- | --- | --- |
| Mania | 1.00–40.00 | 1 | 0.01 |
| Etterna CMod | C32.815–C1312.582 | 10 | 1 |
| Quaver | 1.121–44.825 | 1 | 0.1 |
| Interlude | 7.875%–315.020% | 5% | 1% |
| BMS（beatoraja） | 11485–287.125 ms | 10 ms | 1 ms |
| IIDX 绿数字 | GN6891–GN172.275 | 5 | 1 |

[流速偏好](../../game/app/play_speed.gd)分为普通、7K、BMS 三组。BMS、BMSON、PMS 优先用 BMS 组，自动转盘和双盘也一样。其余谱面按实际轨道数选择，七轨用 7K 组，4K 和其他键数用普通组。旧配置的速度与单位作为三组初值，新配置默认 Mania 8。同步 osu! 的流速仅更新普通组的基础值。

[皮肤独立流速](skins.md#皮肤独立流速)默认关闭。开启时在同一配置文件的 `skins` 区按流速分组和安装 ID 保存。选曲按所选谱面的皮肤读取，进局按实际加载的皮肤读取。流速面板和调速快捷键只改当前生效的速度，单位仍按组共用。

选曲和暂停控件与打歌轨道通过 [ScrollSpeedBridge](../../game/bridge/ScrollSpeedBridge.cs) 共用当前流速。选曲时按 Shift+F3 / Shift+F4 减速或加速，面板收起时底栏会短暂显示新值。流速和所选单位保存到 `user://mania-scroll.cfg`，切换单位只改变显示，保留未舍入的实际速度。微调开关仅在当前游玩页面有效。

「≈」只表示显示值经过舍入。配置以可还原双精度的字符串保存，兼容旧数字。[单位换算与步长](../../src/Core/Play/ScrollScale.cs)以 [Mania 1–40](../../src/Core/Play/ManiaScroll.cs) 为基准。对照使用默认判定线、无遮挡、原速且无谱面变速的条件。主题缩放和挡板会影响实际观感。只改变音符显示，不影响音频、输入或计分。

- [Etterna 恒速](https://github.com/etternagame/etterna/blob/master/src/Etterna/Actor/Gameplay/ArrowEffects.cpp)采用[默认主题](https://github.com/etternagame/etterna/blob/master/Themes/_fallback/metrics.ini)的 480 高度、64 间距和 100% 缩放。[Quaver](https://github.com/Quaver/Quaver/blob/770b534d995f7568acfa73ed792fb7f5f910d12a/Quaver.Shared/Screens/Gameplay/Rulesets/Keys/HitObjects/TimingGroupControllerKeys.cs#L56-L70)按 [1366 到 1920 的缩放](https://github.com/Quaver/Quaver/blob/770b534d995f7568acfa73ed792fb7f5f910d12a/Quaver.Shared/QuaverGame.cs)对齐。[Interlude](https://github.com/YAVSRG/YAVSRG/blob/54cb7f0f5c38b0bd3fbef4edede218666a4b35d4/interlude/src/Features/Options/Gameplay/GameplayPage.fs)的 100% 对应 1080 高度下每毫秒移动 1 像素。
- [beatoraja 毫秒和 IIDX 绿数字](https://iidx.org/misc/iidx_lr2_beatoraja_diff)表示可见时长，数字越小越快。450 ms 对应 GN270。

Windows 下将 APPDATA 和 NEKO_ISOLATED_SETTINGS 指向同一空临时目录，运行 [scroll_profiles.gd](../../tests/SongSelect/scroll_profiles.gd) 检查旧值迁移、切歌、暂停、精度和重启恢复。普通 7K 与无转盘 7 键 BMS 已用静音短局验证选曲、开局和暂停调速，移动端待验。

快速验证用 `dotnet run --project tests/Play -- --scroll` 检查[全部单位间的往返、倍速与步长](../../tests/Play/ScrollScaleChecks.cs)。构建游戏后按[选曲短测](song-select.md#快速验证)运行 [adjustment.gd](../../tests/SongSelect/adjustment.gd) 和 [pause.gd](../../tests/SongSelect/pause.gd)。Windows 已验证菜单、拖动、跨单位输入、切换、步长和 450 ms 保存恢复，移动端及外部游戏实机对照待测。

## osu!mania 变速与叠键

osu!mania 使用原谱轨数和[对应键位](ui.md#快捷键)。本地回放在 17K–20K 使用 [YNR3](../../src/Import/Replays/NekoReplay.cs)，1K–16K 沿用原编码。其他格式的可用键数见[谱面地图](charts.md)。

Windows 用 `dotnet run --project tests/Play -- --mania-keys` 检查[二十种键数](../../tests/Play/ManiaKeyChecks.cs)的解析、全押、长条判定和回放。另用隔离配置运行[静音开局](../../tests/SongSelect/mania_keys.gd)，覆盖 1K 和 20K 选曲、开局和模拟按下抬起。未验证实体键盘全键无冲和移动端多指。

打开 1K–20K 的 `.osu`、`.osz` 或曲库中的 mania 难度。关闭 **CS（恒速）** 可跟随谱面变速，F3 / F4 修改基础流速。开启 CS 后小节线和音符一起按恒速移动。改变滚动速度不会移动判定时间。

- [OsuTiming](../../src/Import/OsuTiming.cs) 把红线的节拍、拍号与绿线的继承倍率及采样分开处理。同一连续时间块采用第一条红线和最后一条绿线。新红线重置倍率，首段倍率同时用于前导。按持续时间选取主拍长，继承倍率限制在 0.01–10，再乘主拍长与当前拍长之比。小节线保留上一段恰好落在下一条红线上的末线，跳过标记隐藏的首线。
- [PlayChart](../../src/Core/Play/PlayChart.cs) 保留同轨、同刻的全部物件与文件顺序。结束时间早于或等于头部的长条保留为单音。同刻共用一次按下，重叠长条连续按到最晚的尾，每个物件单独计分。头部恰好落在整组最后一个尾点时需重新按下。每组最多 4,096 个普通物件。
- [StackedLane](../../src/Core/Play/StackedLane.cs) 只在有叠键的轨道预留尾点队列。提前松键或暂停后未续按时只结算已经开始的物件，后续音符仍可打。自动演奏和镜像共用同一判定路径。[PlaySession](../../src/Runtime/Play/PlaySession.cs) 同轨同刻的相同键音只触发一次，保留不同的采样层和长条中途到达的音符。主音轨结束后仍能暂停和续打。
- [变速和叠键短测](../../tests/Play/OsuScrollChecks.cs) 可用 `dotnet run --project tests/Play -- --scroll` 运行，不依赖外部谱库。覆盖乱序和同刻红绿线、极端拍长、密集小节线、跨帧叠键、提前松开、暂停续按和分层键音。

2026-12-22 抽测本地 4K、7K 各 120 张。以本机 osu!lazer 解码器、Mania 转换器、小节线生成器及[滚动算法](https://github.com/ppy/osu/blob/master/osu.Game/Rulesets/UI/Scrolling/Algorithms/SequentialScrollAlgorithm.cs)作对照。1,215,607 个物件的轨道与起止时间、主 BPM、分段位移及末物件前去重的小节线均吻合。每谱各跑自动演奏、自动演奏加镜像、自动演奏加 CS 与 DT，共 720 局离线全 Perfect。判定窗和分数采用本项目规则。

2560×1440、Mania 8 下比较 2,283,655 个投影，距判定线 1,600 像素内的最大差为 0.01413 像素。4 处屏外投影超过严格误差阈值，最大差 0.06641 像素，可用 lazer 的分段单精度舍入复现。本项目保留双精度累计。Windows Debug 静音跳段检查 10 张，覆盖 `Tentacle VIP` 同轨同刻 195 个物件、连续重叠 1,037 个物件的尾段及主音轨结束后的暂停恢复。未验证真实听感、移动端或完整客户端逐帧画面。

## Quaver 变速

在 PLAY 的[选曲页](../../game/pages/song_select/song_select.gd)打开或拖入单张 `.qua` 或一个 `.qp` 曲包，选择有 MP3、OGG 或 WAV 音轨的 4K / 7K 无转盘难度。默认按谱面变速。要还原谱师编排，关闭 MODS 中的 **CS（恒速）**。F3 / F4 仍可改变基础流速。SV 和 SSF 只改变显示，判定和音频继续使用谱面时间。

- [QuaverTiming](../../src/Import/QuaverTiming.cs) 按 [Quaver.API](https://github.com/Quaver/Quaver.API/blob/master/Quaver.API/Maps/Qua.cs) 的规则处理旧谱。按持续时间取主 BPM，算到最后一个长条尾或单音。变拍时重置倍率，同刻 SV 由最后一个变拍点接收。`BPMDoesNotAffectScrollVelocity` 为真时直接使用初始流速和 SV。
- [ScrollTrack](../../src/Core/Play/ScrollTrack.cs) 分段累积带符号的 SV。SSF 按关键帧线性插值，以判定线为中心缩放当前组，允许同刻跳变、零值和负值。音符可指定独立组，缺省或未知组回到 `$Default`。`$Global` 的事件合并到每个组，同刻排在本地事件之后。小节线使用默认组，遵循拍号和隐藏标记。参见 [Quaver 滚动组](https://github.com/Quaver/Quaver/blob/develop/Quaver.Shared/Screens/Gameplay/Rulesets/Keys/HitObjects/ScrollGroupControllerKeys.cs)。
- [ScrollView](../../src/Core/Play/ScrollView.cs) 在转谱后按轨道和组建立[可见区索引](../../src/Core/Play/ScrollIndex.cs)。即使头尾都在屏外，穿过可见区的折返长条仍须绘制。按住后只计算剩余区间，`LegacyLNRendering` 仅使用两端。默认轨道和皮肤共用投影。CS 跳过全部滚动组和缩放。
- [QuaverDocument](../../src/Import/QuaverDocument.cs) 通过[变速读取器](../../src/Import/QuaverScrollReader.cs)解析 YAML 引用。组名、整个滚动组、SV / SSF 数值、单项或列表都可复用已读内容。SV 倍率为 `.nan` 时停速，时间为 `.nan` 的节拍点仅参与主 BPM 统计。超短高速段按累计位移检查溢出。投影前用 64 位整数相减，保留大幅跳变后的细小间距。SSF 选中区间后用单精度时间插值。
- 同轨普通音符可使用不同的滚动组并重叠，支持长条内叠键。沿用[叠键判定](../../src/Core/Play/StackedLane.cs)与 4096 个相连音符的上限，特殊音符仍不能与同轨音符重叠。[选曲标记和预览](song-select.md#sv-标记)使用同一套时间轴。
- `dotnet run --project tests/Play -- --scroll` 运行[变速短测](../../tests/Play/QuaverScrollChecks.cs)和[标记与预览短测](../../tests/Play/ScrollProfileChecks.cs)，无需下载曲包。覆盖停速、反向、分组、折返、叠键、跨组引用、极端跳变、相邻及正负极值 SSF 关键帧、重试、变速 Mod 和压缩包释放。

2026-12-22 用 [All Ranked](https://quavergame.com/playlists/1297) 的 60 个曲包抽测 98 张 4K 和 38 张 7K，其中 103 张含显式 SV。基于 [Quaver.API 的归一化结果](https://github.com/Quaver/Quaver.API/blob/da97eba4b4ab566a4234b6c81aa2d39613dc1d6d/Quaver.API/Maps/Qua.cs) 独立计算滚动位置、方向、缩放、小节线及长条范围，采样无差异。每谱分别跑自动演奏、自动演奏加镜像、自动演奏加恒速与 DT，共 408 局离线通过。原曲包不随项目分发。

2026-12-27 在同一批本地曲包上复核了 408 局和选曲预览。每张谱前后跳转 19 次，与实战可见音符集合及 30,626 次位置抽样一致。自动识别出 100 张 SV 谱。另 3 张有显式事件的谱只在 −1000 毫秒重复设为初始的 1 倍，保持无标记。此项离线检查不涉及音频输出和触控设备。

Windows Debug 在 2560×1440 下用默认轨道静音跳段检查了 7 张实谱，包括 `blank` 约 251 秒的长条、`Dream Odyssey` 约 138 秒的多组叠键和 `Violence` 约 199 秒的 7K 段落。另用 7K 短谱检查了默认轨道和上落式皮肤。跨过 0.015625 毫秒、1.28 × 10¹⁸ 倍瞬移段的长条在尾点远离屏幕时仍能显示屏内部分。未与 Quaver 客户端逐帧对照，未验证移动端。

## 工作路径

1. [Windows 装配](../../game/app/windows.gd)连接首页和[游玩页](../../game/pages/play/play.tscn)。[SongCatalog](../../game/bridge/SongCatalog.cs)接收后台扫描结果，取消过期扫描。列出可玩难度，包括使用分层伴奏或纯键音的 [BMS](charts.md#bms)。
2. [PlayFiles](../../src/Library/PlayFiles.cs)核验谱面内容，[ChartReader](../../src/Import/ChartReader.cs)读取选定难度。普通文件直接播放，压缩包或 lazer 的所选主音轨临时文件上限 256 MiB。各格式的时间换算、特殊音符、采样和限制见[格式地图](charts.md)。
3. [PlayBridge](../../game/bridge/PlayBridge.cs)串行处理资源准备、开局和停止。[RoundDriver](../../src/Runtime/Play/RoundDriver.cs)在播放期间独占推进[单局会话](../../src/Runtime/Play/PlaySession.cs)。开局按首个音符、谱面偏移和倍速计算所需前导。默认预留两秒实际时间，`AudioLeadIn` 按首个音符前的谱面毫秒数计算。[故事板开场与采样](storyboard.md#资源与时钟)可进一步提前起点。[Windows 音频引擎](../../platform/windows/Audio/NativeAudioEngine.cs)在 PCM 生产端按需补静音，负时间本身不触发倒数。暂停释放输出，恢复时从冻结位置重建流，重试重置判定。固定或动态变速使用设备时钟映射。轨道默认应用 BPM 和 SV，CS 可关闭这些视觉变化。[偏移面板](studio.md#偏移调节)可按需启用 stable 偏移。
4. [PlayField](../../game/gameplay/PlayField.cs)按触点 ID 和物理键处理 Godot 输入，读取[本帧快照](../../src/Runtime/Play/PlayFrame.cs)集中绘制。[ScrollView](../../src/Core/Play/ScrollView.cs)在开局时缓存单调连续滚动的音符头尾位置，恒速模式直接使用时间，停速、反向、[瞬移](charts.md#跨格式变速)和多组滚动使用可见区间索引。Windows 前台键盘独立采集与判定、同轨触点合并、暂停及量测边界见[帧率与输入](pacing.md)。
5. 默认轨道复用[键名绘制命令](../../game/gameplay/LaneCaptions.cs)，遮罩和反向滚动保留原叠放顺序。[HUD 计数器](../../game/gameplay/PlayCounters.cs)按变化更新。[长条平铺](../../game/gameplay/skins/HoldTiles.cs)把边缘可衔接的整张纹理交给 GPU 重复采样，裁剪的首尾分开绘制。图集、特殊效果和边缘不匹配的纹理沿用逐片绘制。[背景](../../game/pages/play/backdrop.gd)在不透明全屏静图上直接调暗，透明图、局部背景和故事板保留独立遮罩。
6. [Judgement](../../src/Core/Play/Judgement.cs) 按输入时间与跨轨截止时间处理判定。默认 osu!mania lazer，其他预设、长条尾判定、炸弹和难度换算见[判定地图](judgement.md)。[结算页](studio.md#结算和个人数据)分别显示所玩谱面和本局规则，列出各档判定窗、数量、占比、时间误差和成绩。

## 快速验证

- [前奏时序](../../src/Runtime/Play/PlayIntro.cs)统一计算跳转位置和可操作时间。`dotnet run --project tests/Play -- --studio` 检查[倍速、负时间、暂停次数和跳过边界](../../tests/Play/IntroChecks.cs)。Windows 2K [静音短局](../../tests/SongSelect/intro_skip.gd)已验证空格、点击、模拟触摸、鼠标前进键、跳转保留轨道、关闭动效和 7K 中间键恢复。测试需隔离 APPDATA 并设置 `NEKO_ISOLATED_ROUND=1`。移动端触控和实际听感待验证。
- `dotnet run --project tests/Play` 运行[短测](../../tests/Play/Program.cs)，覆盖四张内置谱的多帧率输入回放、边界、长条、超时顺序、暂停恢复、重试、stable 摘要校验和 OSZ 文件释放。无需打开音频设备。
- Windows x64 Debug 已验证增量构建、Godot 选曲和 7K 画面、共享 WASAPI 静音开局、暂停恢复、重试、本机 lazer 曲库筛选及单谱启动。另用单音符短谱注入键盘事件，验证满分结算和返回首页。另在静音短局用三个模拟触点检查同轨叠按、取消和切后台恢复。Android ARM64 调试包已在模拟器触控选曲、开局并暂停恢复。未验证实体键盘端到端延迟、真机多指和整首外部谱面人工游玩。
