# 选曲页

[项目地图](../../MAP.md) · [UI 与快捷键](ui.md) · [曲库](library.md) · [谱面格式](charts.md) · [开局与结算](play.md) · [Mod](mods.md) · [素材](../art/song-select.md)

## 打开与操作

- 点顶栏奖杯或按 **Alt+D** 打开[段位模式](dans.md)。段位目录单独搜索和筛选，只收录验证过的 4K / 7K 段位。返回后恢复原来的普通选曲和 Mod。
- Windows 正式入口为[启动游戏](../../启动游戏.bat) → 首页 **PLAY**。默认合并所有已挂载曲库并恢复上次难度。没有挂载时列出两首内置歌曲，每首都有 4K、7K。首页 **B** 或选曲的来源管理可以添加、合并、刷新和移除曲库。按 **Alt+O** 或再次点击已选中的 **ALL**，可打开单谱、曲包、目录或切到内置曲目。已有挂载时，同一菜单项变成「返回曲库」。在内置曲目列表按 Esc 或点左下角返回也能恢复原来源与难度。搜索、弹窗和收藏夹仍优先逐层退出。首页、选曲页和曲库管理都支持[批量拖拽导入](library.md#拖拽导入)。
- 点「段位」右侧的[曲库](../../game/pages/library/library.tscn)先看全部曲库汇总，点具体来源查看曲绘、歌曲数、谱面数和键数分布。Windows 支持[自动发现与定位客户端](library.md#自动发现本机曲库)，可单独挂载或全部挂载。移除只解除引用。
- 选「浏览全部」同时接收各个来源的新歌。只看一个来源时只监听该来源。状态「只读 · 自动同步」表示监听正在运行。大库首次扫描时可先玩首批曲目，重开时先显示上次完整索引。后台核对完成后在选曲空闲时更新并保留所选难度。手动「重新扫描」会重读本地谱面和压缩包，耗时更长。
- [预览选曲](../../预览选曲.bat) 或 `./scripts/preview.ps1 -SongSelect` 打开 2560×1440 独立样例。在 Godot 4.6.3 .NET 里可选中[开发场景](../../game/dev/song_select_preview.tscn)按 F6。样例将九首歌、二十五张谱和模拟成绩传给[正式场景](../../game/pages/song_select/song_select.tscn)，不扫描曲库、启用原生音频或写入玩家记录。预览可按 F1 打开[MODS 面板](mods.md)，调整后返回同一首歌。首次缺少托管程序集时启动脚本会构建 Debug。试听、开局和真实成绩走 Windows 正式入口。

| 操作 | 默认方式 |
| --- | --- |
| 选曲 | 键盘切歌时收起难度列表。收起时 ↑ / ↓ 切歌，Enter 展开多难度歌曲。展开后 ↑ / ↓ 选难度，越过首尾切到相邻歌曲，再按 Enter 可展开新歌。← / → 或媒体键上一首、下一首切歌，优先同键数和接近的星数。PgUp / PgDn 翻页。 |
| 开局 | 难度已展开或只有一个难度时，按 Enter 开局。也可点击已选难度或右下角的 [YOKKO](../../game/pages/song_select/bar_launch.gd) 开局。[字标动效](../../game/pages/song_select/launch_surface.gdshader)让字母依次轻微起伏，星芒和箭头缓慢变化。关闭界面动效、浏览分组或没有可选谱面时静止。按住 Ctrl 再确认，只为本局开启[自动演奏](replays.md#回放操作) |
| 歌曲卡片 | 只有一个可选难度时（包括筛选后），[卡片](../../game/pages/song_select/song_card.gd)直接显示星级、键数和难度名，不显示折叠箭头。点击选中，再点开局。有多个难度时，点当前歌名展开或收起难度列表。 |
| 快速浏览 | 滚轮、触控板平移和左键拖动只移动列表，试听继续。滚轮和触控板保留难度展开状态，难度和歌名一起移动。开启动效时，触屏快速滑动后按松手速度滑行，再按住可停下。右键点空白处按光标高度定位，按住右键上下拖动可快速浏览整份列表。在歌曲或难度上也能起拖，原地右击仍打开谱面选项。切窗或打开弹窗会取消[拖动](../../game/pages/song_select/carousel_drag.gd) |
| 找歌 | 直接输入、Ctrl+F 或 Ctrl+V。Enter 会等当前筛选完成再开局，改筛选或切出窗口会取消这次开局。在空搜索框按 Esc 只退出输入。搜索无结果时按 Esc 清空搜索，恢复之前选中的难度。可组合 `artist=`、`title="Blue Signal"`、`mapper=`、`creator=`、`diff=`、`tag=`、`source=`、`status=ranked`、`played=no` 和 `lastplayed<7d` |
| [占位难度](../../src/Library/Selection/SongPlaceholders.cs) | 默认隐藏音符数不超过 20、难度名标有 `(Marathon) - Delete`、`Delete it`、`Delete Upon Download` 等删除提示的 osu!mania 谱面。保留原谱和成绩，可用 `diff=delete` 或指定谱面 ID 查找。 |
| [搜索结果顺序](../../src/Library/Selection/SongRelevance.cs) | 默认按曲名排序时，优先显示曲名完全一致、以搜索词开头或包含连续短语的歌曲。可在曲名前后加艺人或谱师名，如 `on and on seira`。零散命中和仅标签命中靠后。同等匹配保留原顺序，输入时若当前歌曲仍在最匹配的一组就保留选中难度。最近列表和其他排序沿用原顺序。 |
| 按名字找歌 | 点曲名下方的[艺术家或谱师](../../game/pages/song_select/credits.gd)，用完整名字替换搜索框内容，保留当前列表、键数、星级和模式。再点同一名字取消。手动输入 `artist=="DJ Sharpnel"` 或 `mapper=="IcyWorld"` 按全名匹配，单个等号仍支持部分匹配。 |
| 跳转 | 方向键在首尾循环，Home / End 跳到首张或末张谱面。鼠标后退键逐层返回，Alt+Home 回首页。Ctrl+B 打开下载，Ctrl+P 打开个人资料 |
| [排序](../../src/Library/Selection/SongOrdering.cs) | 可按谱师、来源、添加日期、上榜日期、提交日期和上次游玩排序。日期降序，缺失的上榜或提交日期排在最后。整组按最大 BPM、最长时长或最近游玩时间排序 |
| [星级区间](stars.md#使用) | 拖动搜索框下方的两个滑块设置最低和最高星级，拖动中间彩条可保持宽度平移区间。右端拖到 ∞ 不限最高星级。点「星级」旁的回转箭头单独清除区间，保留搜索词和键数。 |
| 模式和键数 | 点「模式」选 osu!mania、BMS、BMSON、Malody、Quaver、Etterna、[PMS](charts.md#pms)、[DJMAX](charts.md#djmax) 或 [O2Jam](charts.md#o2jam)。StepMania 的 SM / SSC 归入 Etterna。点琴键图标打开单列下拉框，用滚轮浏览「全部」和 1K–20K，点击选择，或按 ↑ / ↓ 后按 Enter 确认。再次打开时显示当前选项。BMS 不计转盘，DJMAX RESPECT 按转换后的轨数筛选。模式与星级在各列表间共用。 |
| [筛选](../../game/pages/song_select/chart_filters.tscn) | 点星级条右侧的「筛选」，可多选[故事板、背景视频](storyboard.md#选曲筛选)、SV 或段位。每个难度须满足全部勾选项。再点取消，点「全部」清除这四项，保留曲名、星级、键数和谱面格式。段位按[段位目录](../../src/Library/Dans/DanDirectoryCache.cs)收录的难度匹配，含分曲和已齐谱的 BMS 课程。可输入 `dan=yes` 或 `dan=no`。 |
| [SV 标记](#sv-标记) | 在「模式」菜单里选 osu!mania 下方的「SV」，跨格式筛选带金色 SV 标记的难度，等同于搜索 `sv=yes`。用 `sv=no` 排除变速谱。点「谱面选项」或按 F3 可手动标记。 |
| 转盘 | 仅在 BMS 和 BMSON 模式下显示「转盘」，可筛选带盘或无盘的谱面。切到「全部」或其他模式时，清除转盘条件，星级滑杆自动延伸至筛选菜单旁。自动盘设置不影响筛选。 |
| 分组 | 点星级下方的「分组」，可按艺术家、谱师、标题首字母，日期、星数、排名状态、成绩、键数、时长、BPM、来源和收藏分组。Shift+Enter 展开或收起。Shift+左右键换组，组内筛选无结果时也可换组。重选当前分组只收起菜单。按难度排序时单独列出每张谱面 |
| [下载谱面](downloads.md) | 按 **Ctrl+B**，或在来源菜单（已选中的 **ALL** 或 **Alt+O**）中选 **下载谱面**。标题旁切换 osu!mania 单曲与图包、BMS、PMS 9K、Quaver、Etterna、StepMania 或 Malody Key 直链。StepMania 可筛 ITG / DDR 分类。各来源分别记住搜索条件。搜索框旁 **?** 可插入当前来源支持的字段和组合规则。拖动双端滑杆选难度，点卡片进详情。详情按 ← / → 切歌，↑ / ↓ 选难度。图包内可点曲目或按左右键切歌，点返回或按 Esc 逐层回到原位置。在 osu! 单曲列表上方工具栏右侧或详情中选择镜像。悬停或键盘聚焦后可快捷下载，触屏常显。[可玩谱包](downloads.md)校验通过后自动入库，osu!mania 支持 1K–20K。点 **去选曲** 或关闭下载页定位到最后成功导入的难度。独立预览使用离线示例 |
| 搜索 osu! | 粘贴谱面或谱集链接，或输入 `id=129`、`set=43`、裸编号。普通列表和收藏夹均支持[组合查询](../../src/Library/Selection/SongTerm.cs)，如 `key=4 bpm>=150 stars<6 length>=1:30`。键数可写 `key` 或 `keys`，星级可写 `stars`、`star` 或 `sr`。另可比较 `cs`、`ar`、`od`、`hp`。时长可写秒数，缺失字段不参与数值匹配 |
| 设置 | **Ctrl+O** 或右上角齿轮打开与首页相同的[设置抽屉](ui.md#设置抽屉)。搜索框中也可按 Ctrl+O。关闭后继续选曲 |
| [皮肤](skins.md#选曲时切换皮肤) | 点顶栏全屏与显示选项之间的衣服图标，按当前谱面布局选皮肤、调挡板和投皮。点「应用皮肤」保存，取消则放弃修改。关闭后保留当前歌曲、难度和筛选 |
| [背景显示](../../game/pages/song_select/display_panel.tscn) | 点齿轮左侧的滑杆按钮，分别调节游玩和选曲背景暗度。点击整行切换[故事板、背景视频](storyboard.md#如何使用)或界面动效。底部「欣赏曲绘」预览当前背景，点击查看全图 |
| [收藏夹](#收藏夹) | 点「分组」→「收藏夹」查看本地与 osu! 收藏夹。点击收藏夹或按 Enter 展开。点左侧曲目可直达相应难度 |
| 收藏和随机 | 点搜索框右侧的[谱面选项](../../game/pages/song_select/selection_tools.gd)管理本地收藏夹，也可按 F3 或右键点曲目打开。Alt+F 收藏整首歌。F2 随机切歌，Shift+F2 恢复之前的歌和难度，打完回到相同列表后仍可用 |
| 看成绩 | 左侧[排名](../../game/pages/song_select/scores.gd)同时显示当前难度的本机成绩和已匹配的回放。滚轮或上下拖动翻页，按 F3 在「分数」和「最近」间切换。默认按原始分排序，各来源计分规则不同。薄荷绿和奖杯标出本机个人最佳 |
| 个人记录右键菜单 | 右键点成绩卡片或播放键，在[菜单](../../game/pages/song_select/score_menu.gd)里查看成绩详情、观看或导出回放、套用这局模组。只显示该记录可用的操作。已完成的外部回放可设为对手或取消。↑ / ↓ 选择，Enter 确认，Esc 或点击菜单外收起 |
| 删除个人记录 | 右键选「删除记录」，在[确认弹窗](../../game/pages/song_select/score_removal.gd)核对歌曲、难度、分数和时间。默认选中「取消」。确认后仅移除这一条，重新计算个人最佳。删除无法撤销，保留回放文件和原游戏数据 |
| 看回放 | 点排名卡片主体查看[完整结算](replays.md#本地记录)，在底部导出或观看回放，或点导入记录右侧的评级、本机记录时间旁的播放键直接观看。来源菜单（已选中的 **ALL** 或 **Alt+O**）→ **导入回放** 可选文件、设置扫描目录和排查未匹配的文件 |
| 谱面预览 | 当前难度的排名为空时，左侧显示[黑白谱面预览](../../game/pages/song_select/chart_preview.tscn)。点 **Chart preview** 标题或右侧箭头折叠、展开。点轨道或放大图标临时放大，再点轨道、按 Esc 或切换难度退出放大。关闭动效或使用无试听的独立样例时只显示暂无记录提示 |
| 预览选段 | [顶部密度图](../../game/pages/song_select/preview_density.gd)的柱高表示每秒按键数（NPS），粉色部分表示同时按下的音符。悬停查看时间、NPS 和 BPM。点击或拖动定位，松开才跳转音频，保持原播放或暂停状态。左侧按钮切换播放，Shift 拖选打开练习段。也可按两次 **F8** 选段，点底栏「练习模式」或在 [StartPos 栏](studio.md#区间练习)保存。点铅笔改名，点区间直接循环练习。无成绩时该栏位于 Chart preview 下方，有成绩时位于成绩列表上方 |
| 练习与编辑 | 选定难度后按 **F5** 直接进入[区间练习](studio.md#区间练习)。点搜索框右侧的「谱面选项」或按 **F3**，可选择练习或[编辑本谱](studio.md#编辑与导出) |
| 判定与画面偏移 | 点顶栏偏移值或按 **F7** 打开[偏移调节](studio.md#偏移调节)。默认调整当前难度，切换难度时顶栏同步显示实际判定偏移。可随时进入[跟拍测量](studio.md#跟拍测量)校准全局值 |
| 个人数据 | 点左上角玩家名片或按 **Ctrl+P** [查看本机统计、改昵称或换头像](studio.md#结算和个人数据)。所有本地成绩都显示当前昵称，奖杯标出个人最佳 |
| 曲绘和试听 | 桌面端用鼠标左键按住列表外的空白处 0.2 秒可[临时看曲绘](../../game/pages/song_select/artwork.gd)，松开返回。要持续看图，可在背景显示面板点「欣赏曲绘」或按 Alt+V，点全图或按 Esc 返回。按空格、Alt+S、媒体播放键或点底栏时间暂停和继续试听，编辑搜索时空格用于输入。悬停波形查看时间，拖动跳转 |
| 音量与输出 | 点顶栏扬声器打开[混音面板](../../game/pages/play/mixer.tscn)。Windows 可在下方[直接选择 WASAPI、Exclusive 或 ASIO 设备](audio.md#启动与选择输出)。总音量影响试听和游玩，局内音乐与打击音单独设置，与[暂停页](play.md#暂停与准备时间)和设置抽屉同步。拖动滑杆或在滑杆上滚轮微调，左侧图标静音或恢复该路，右侧箭头还原默认值。Ctrl+F4 或 Alt+M 切换总静音，Alt+↑ / ↓ 调总音量 |
| 速度 | 点底栏倍速打开[调节面板](../../game/pages/song_select/speed_panel.tscn)。上方长刻度条调[音符流速](play.md#流速)，点游戏名查看六种等效值并切换单位，可直接输入其他游戏的流速，勾选「微调」后使用小步长。左下的歌曲倍速可拖动或输入，范围 0.1×–3.0×，每格 0.05×，Ctrl+↑ / ↓ 同步调节。改动后点回转箭头恢复 1.0×。下方[目标 BPM](../../game/pages/song_select/target_bpm.gd)按主速或起始速度精确换算。与 F1 的 [Mod](mods.md) 共用设置。右击底栏 Mod 可清空组合，未输入搜索时也可按 Backspace。普通、7K 和 BMS 分别记忆流速和单位。选曲按 Shift+F3 / Shift+F4，局内和暂停时按 F3 / F4 调流速 |
| [调节面板快捷键](../../game/pages/song_select/speed_keys.gd) | 选曲和开局前设置打开面板后，按 F3 / F4 或 − / + 调流速，↑ / ↓ 调歌曲倍速，Shift+↑ / ↓ 调 OD（每次 0.1），Ctrl+← / → 调目标 BPM（每次 1）。可按住连调。保留 Shift+F3 / F4、Ctrl+↑ / ↓ 和自定义流速、倍速键。编辑数字时先按 Enter 提交，再用快捷键。 |
| 判定 | 倍速面板右下方的 OD 用于匹配内置档位，点回转箭头恢复跟谱。[EZ2AC FNEX](judgement.md#ez2ac-fnex) 固定判定窗，不调 OD 和尾判。F6 或底栏的[判定规则](judgement.md)可选择游戏与版本、调节 OD、J 等游戏原生档位、还原跟谱设置，开关尾判和炸弹。点应用保存，Esc 取消 |

可改绑项跟随[快捷键设置](ui.md#快捷键)。歌曲详情常驻左上角，TAP 与 HOLD 分别表示单键和长条。正式选曲的[星数](stars.md)默认按 osu!mania 计算，跟随转谱和播放倍速。顶栏将 osu!mania 简写为 osu，悬停显示完整算法名，点击可切换算法。

## 开局前设置

- **Ctrl+O → 显示 → 开局前提示进入游玩设置**，也可搜索 `StepMania` 或 `Etterna`。开关默认关闭，由[游玩偏好](../../game/app/play_tuning.gd)保存在 `user://play-tuning.cfg`。
- 开启后，在选曲页确认任意格式的普通谱面，1.2 秒内再按 Enter 或点击提示进入设置。等待则自动开打。按住 Enter 不会触发第二次确认。提示期间切出窗口会取消开局。自动演奏、回放、区间练习、段位和联机保留原流程。
- [开局前面板](../../game/pages/song_select/preplay.gd)复用[选曲调速面板](../../game/pages/song_select/speed_panel.tscn)，可调整流速、方向、倍速、目标 BPM 和可用的 OD，也可打开模组、判定、皮肤或完整设置。进入后停止倒计时。输入数值时 Enter 提交该项，再按 Enter 或点「开始游戏」开打。Esc 或「返回选曲」取消开局，已应用的调整保留。
- 在独立 PowerShell 7 窗口设置 `$env:APPDATA = $env:NEKO_ISOLATED_SETTINGS = [System.IO.Directory]::CreateTempSubdirectory().FullName`，运行 `godot --path game --audio-driver Dummy --resolution 2560x1440 --script ../tests/SongSelect/preplay.gd`。Windows 2K [内置谱短测](../../tests/SongSelect/preplay.gd)验证开关保存与还原、键鼠确认、失焦取消、调速、子面板返回与超时开打。移动端真机待测。

## BMS 难度表

- Alt+O → [BMS 难度表](../../game/pages/song_select/tables/browser.gd)。可选 [★ 发狂 BMS](https://miraiscarlet.github.io/bms/table/genocide_insane/insane_bms.html)、[▼ 第二发狂](https://rattoto10.jounin.jp/table_insane.html)或导入本地表。选择等级后可只看缺谱，每页最多七条。「定位」会清除筛选并选中对应难度，不会开局。
- [在线源](../../platform/online/Downloads/BmsTableFeed.cs)仅在首次选择或手动更新时取表头和数据，不下载歌曲。两张内置表和最近一次成功导入的本地表分别保存在 `user://song-select/tables/`。[缓存](../../src/Library/Tables/TableStore.cs)更新失败时保留上一份。
- 本地表的 [course / courses](../../src/Import/Tables/TableCourses.cs) 支持分组段位、MD5 或 SHA-256 列表及逐曲对象。每段 2–12 曲，最多 256 段。缺少摘要或带有不支持的限制时跳过整段。只有段位的表也能按段位浏览缺谱。重新打开 [Alt+D → BMS](dans.md#bms-段位) 即可查看最近导入的兼容段位，游戏不会请求表中任意下载地址。
- [解析器](../../src/Import/Tables/BmsTableReader.cs)读取 UTF-8 JSON 数组、引用同目录 JSON 的表头以及普通或 gzip 压缩的 .bmt 分组表。上限 16 MiB、50,000 条、512 级。只统计带有效摘要的条目。[匹配](../../src/Library/Tables/TableMatches.cs)按 SHA-256 或 MD5 对照当前曲库里的可选 BMS / BMSON 难度。旧索引后台核对后补齐 MD5。
- Windows 已用[隔离曲库](../../tests/SongSelect/tables.gd)验证分级、缺谱、分页和清除筛选后定位。Godot 脚本参数 `-- --online` 另查两张在线表。移动端选文件和联网待验。

## 谱面参数

左上角的[谱面信息栏](../../game/pages/song_select/chart_stats.gd)从 [SongCatalog.Level](../../game/bridge/SongCatalog.cs) 读取当前谱面。切换歌曲、难度或收到星数结果时更新。上排显示星级、SV 标记、键数和难度名，下排显示判定参数、时长、BPM 和音符数。[歌名和难度名](../../game/pages/song_select/track_name.gd)按可用宽度缩放和换行。超过两行时，点击名称可逐行查看，读到末尾再点回到开头，也可悬停查看。

- **判定调整**直接显示在参数行。手动调整 osu!mania 判定后，原始 OD 与指定 OD 用箭头连接，例如「OD 9 → 7.3」。在其他格式上选用 Etterna 等规则时，参数行也会显示手动档位，例如「Etterna J7」。还原后恢复跟谱显示。
- **osu!mania** 显示谱面的 OD 和 HP。固定判定、Mod 和倍速不会覆盖这里的原值。
- **BMS / BMSON / PMS** 显示谱面声明的 RANK、TOTAL 和 LV，缺项省略。BMSON 保留百分比与旧版档位的区别。[曲库索引](../../src/Library/Index/IndexChart.cs)单独保存原始参数，旧索引在核对时补读缺少参数的 BMS 散谱和曲包。
- **Etterna / StepMania** 显示 METER。**Malody / Quaver** 在星数结果可用时显示峰值 NPS。使用对应游戏的判定规则时，另显示[当前判定](../../game/bridge/JudgementBridge.cs)的 J 档、Malody 档位或 Quaver 窗口比例。没有可显示的参数时，按已知音符数显示长条占比。

## 谱面预览

简中界面的[键型栏、雷达图和筛选项](../../game/components/difficulty/pattern_names.gd)沿用英文键型名。预览标题和入口显示为 **Chart preview** 和 **Overview**，数量标签使用 **TAP** 和 **HOLD**。操作提示仍用中文。

[预览控件](../../game/pages/song_select/keys.gd)默认展开，在当前选曲页记住折叠状态。切歌、切难度和退出放大都会保留这一选择。折叠时只显示标题栏，仍可打开 Overview 或放大预览。试听不受影响，展开后轨道和密度图直接跟随当前试听位置。白色横条标记起键，灰色长条上的亮线标记松键。按下时，判定线上对应的列会亮起。

预览顶部与底栏共用[试听时钟](../../game/pages/song_select/transport.gd)和[分段统计](../../src/Runtime/Play/ChartProgress.cs)。每段按中点的歌曲倍速换算 NPS 和 BPM，没有时间轴时省略 BPM。同一毫秒内两列及以上的起键计入同时按键，长条只计头部，松键和地雷不计。切换难度、失焦或收起页面时取消拖动。

[预览密度图](../../game/pages/song_select/preview_density.gd)参考 [Etterna Rebirth 的选段操作](https://github.com/etternagame/etterna/blob/cba44efd2af89c0d44396fee0799be2d57f11091/Themes/Rebirth/BGAnimations/chordDensityGraph.lua#L231-L269)。拖动时只更新本地音符位置，松开后由底栏播放器跳转。黑白轨道保留小节线和按键反馈，不加载用户皮肤、挡板或投皮。

## SV 标记

- 当前难度带金色 SV 标记时，底栏判定规则右侧会滑出 [NSV](../../game/pages/song_select/nsv_button.gd)。点亮后显示「不记成绩」，预览和游玩都以恒定滚速显示，音乐倍速、判定和试听位置保持不变。再点一次恢复变速。快速切歌时动画从当前位置继续，关闭动效后直接展开或收起。
- [ModSelection](../../src/Runtime/Play/ModSelection.cs) 将底栏 NSV 作为当前难度临时启用的 CS，切换难度、取消标记或清空 Mod 时解除，不写入偏好。F1 面板里的 CS 与底栏同步，单独在面板启用的 CS 仍按原有偏好跨谱保留。段位挑战独立按段规选取 Mod。
- [PlaySession](../../src/Runtime/Play/PlaySession.cs) 在开局时确定资格。普通游玩中，只要 CS 屏蔽了原谱的显著变速，或通过已标记的 SV 难度启用 NSV，本局就按练习处理。可看结算和复盘，不写成绩、个人最佳或计分回放。手动隐藏原谱 SV 标记不会恢复恒速局的计分资格。
- [金色 SV](../../game/pages/song_select/sv_badge.tscn)显示在左上角和对应难度行，单张谱面的折叠卡片也会显示。点搜索框右侧的「谱面选项」或按 **F3**，在「变速标记」里选择「标为 SV」「非 SV」或「自动识别」。手动选择按谱面摘要和难度编号保存在本机 `user://song-select/shelves.json`，不修改谱面、滚动效果或成绩。
- [自动识别](../../src/Core/Play/SvClassification.cs)按原谱各音符组的实际滚速估算，通常从首键前最多 1 秒检查到各组最后一次松键。单排音符只看入场。常规变速要求滚速变化至少 0.1 倍，扣除 BPM 自然带来的变化后仍达到 0.1 倍。全谱需满足 6 次，短谱按每 10 秒一次向上取整，最多要求 6 次。若次数不足，只有幅度至少 0.25 倍的变化平均达到每 3 秒一次，才继续检查覆盖时长。
- 两种情况都要求偏离 1 倍至少 0.1 倍的时长达到全谱的 7%。再按时长估算该组的主要滚速，偏离主要滚速至少 10% 且差值至少 0.1 倍的时长也要达到全谱的 7%，每段稳定滚速最多计 3 秒。固定倍率、重复控制点和短暂点缀很难凑足覆盖时长。
- 不同组持续以不同速度入场、明显停速、反向和动态缩放另行识别。瞬移按绝对位移计入特殊效果，累计达到正常滚速下 150 毫秒的距离即可标记。固定缩放不单独触发标签。局部效果可用 F3 手动标记。
- [恒速计分资格](../../src/Core/Play/ScrollProfile.cs)检查原谱滚速、缩放和瞬移。任何非零瞬移，或任一区间滚速或缩放低于 0.99 或高于 1.01，都会影响资格。即使没有自动标签，CS 屏蔽局部变速时仍不记成绩。手动标记和自动分类都不改变原谱滚动。
- [筛选](../../src/Library/Selection/RatedSongQuery.cs)优先使用手动选择，其余随星级在后台分析。首次筛选大量未缓存谱面可能需要等待。只看 Quaver 变速谱时，选「模式 → SV」并搜索 `format=Quaver`，或选「模式 → Quaver」并搜索 `sv=yes`。两种方式都可以再按键数和星级筛选。
- 普通和放大[预览](../../src/Runtime/Play/PreviewScroll.cs)与实战共用 [ScrollView](../../src/Core/Play/ScrollView.cs)。[轨道绘制](../../game/pages/song_select/PreviewNotePainter.cs)为反向音符留出判定线下方的空间，跳转后从当前试听时间还原折返长条和叠键。CS 模式保持相同的判定线位置，忽略滚动组和缩放，关闭后恢复原谱变速。
- [试听播放器](../../game/pages/song_select/transport.gd)接收当前难度的[投影](../../game/bridge/PreviewProjection.cs)，恢复同一首歌的预览时一起重用，切歌或更改 Mod 时释放。带时间轴的谱面无需再复制一套音符时间数组。手动标记和[进度条](../../game/pages/song_select/chart_rail.gd)不参与位置计算。进度条显示区间内各组的倍率范围，有缩放时显示判定线附近的 `SV × SSF`，[瞬移](charts.md#跨格式变速)在每个区间的首次跳变处显示金色尖角，悬停时的 `JUMP ×N` 表示该区间的跳变次数。开启 CS 时隐藏曲线和瞬移标记。

## 键型分析

选定谱面后按 F3 或打开谱面选项。**Ctrl+J** 直达[分段难度](training.md#分段难度)，轨道和双手数据共用时间轴。**Ctrl+G** 打开[个人目标](training.md#个人目标)，可按完成状态筛选并按目标倍率回到选曲。

在搜索框输入 `stream` 就能找出主键型或副键型为 Stream 的难度，也可组合输入 `stream keys=4 bpm>=160`。用 `"stream"` 按普通文字查找。[键型找谱、连打与全谱概览](training.md#选曲与长条)也可从谱面选项 F3 进入。

[难度行](../../game/pages/song_select/level_card.tscn)在难度名下显示[主、副键型](../../game/pages/song_select/pattern_caption.tscn)，主键型排在前面。只有一个可见难度时，键型显示在[歌曲卡片](../../game/pages/song_select/song_card.tscn)的难度名右侧。[可见行请求](../../src/Library/Selection/SongStars.cs)按当前倍速和转谱 Mod 在后台补齐标签，和搜索共用[键型缓存](../../src/Library/Selection/PatternTags.cs)。折叠的多难度歌曲不额外计算标签。分析中或没有可靠结果时留空。

[进度条与区间练习](studio.md#区间练习)和[历史键型表现](studio.md#结算和个人数据)分别展示当前谱面和已保存成绩。选曲、星级与开局共用[已转谱的列](stars.md#计算和缓存)。

正式选曲时，左上角的[键型栏](../../game/pages/song_select/pattern.tscn)默认折叠，保留成绩和谱面预览。点有雷达缩略图的这一行，左侧展开[七轴雷达图](../../game/pages/song_select/pattern_radar.gd)，右侧按从顶部顺时针的顺序列出七项分数，粉色标出主键型。再点一次或按 Esc 收起。连续点击从当前进度反向，关闭动效时立即切换。

[键型栏](../../game/pages/song_select/pattern.gd)在当前选曲页记住手动收放状态。切歌、切难度、改变歌曲倍速或转谱 Mod 时，[试听组件](../../game/pages/song_select/transport.gd)通知面板清空旧分数，展开的面板原地等待新结果。只有音符估算时显示琴键图标，不能展开。没有七项评分时让出成绩和谱面预览区域，切回有评分的谱面会恢复先前的选择。仅调整音符流速不影响键型。独立预览的模拟曲目没有音符数据。

- [预览分析](../../src/Runtime/Play/PreviewAnalysis.cs)在后台使用转谱后的音符。[起键行](../../src/Core/Play/PatternRows.cs)合并同一时刻的同轨起键，跳过地雷、抬键、转盘和长条尾。LN 是长条头占全部有效起键的比例。固定倍速直接传给计算器，渐变速使用累计播放时间，自适应速度使用初始值。
- Windows 4K / 7K 优先用 [Etterna MinaCalc v515](../../native/minacalc/README.md)。[键型判别](../../src/Core/Play/ChartPattern.cs)取七项中最高的一项，次高项达到最高项的 90% 时并列显示。雷达图外圈和横条满格都对应当前谱面的最高单项分，跨谱比较请看右侧数值。顶栏可选 [Etterna MSD](stars.md#etterna-msd) 使用同一份 Overall 分数，也可单独搜索 `msd>=18`。切换算法不改变判定和计分。
- Windows x64 使用 [ManiaMapAnalyser Mixed](../../platform/windows/Mixed/README.md)。[选曲预览](../../game/bridge/SongPreview.cs)先发 MSD 雷达图，再从同一份转谱结果异步计算 4K Reform、7K Regular 和 LN。显示 `Mixed …` 时仍可切歌，悬停可查看实际算法和可用的常规段位数值。长标签分两行。[段位栏](../../game/components/difficulty/pattern_dans.gd)保留上游的低、中、高细分及超出范围标记。这是单谱难度参考，不读取个人成绩，不影响段位挑战。
  - Mixed 用起键中的长条比例区分常规、混合与长条谱，达到 15% 时可给出 LN。4K 由上游选择 Azusa、Companella、Roxy、XDC1 等组合，7K 走 Polaris。切换显示星数不改变结果。5K 映射到七轨不参与，手动转盘不作为琴键。选谱时不进行联网查询。
  - 未装配 Mixed 的平台保留[原有估算](../../src/Core/Play/DanEstimate.cs)。[7K](../../src/Core/Play/SevenKeyDan.cs)对照 Jinjin 整段星数，4K 需要 MSD。此路径的 LN 要求普通长条至少 8 个且占比达到 20%。Windows 上 Mixed 计算失败时仅隐藏段位，不混用旧分数。
  - `dotnet run --project tests/Mixed` 对照原版计算结果，覆盖变速、去长条、两种键数和雷达图隔离。Windows x64 已用 9 张本地谱的 10 组输入对照上游，包含 4K 常规、4K LN、7K 常规、7K LN、整段与 1.5 倍速。估算与玩家实际通过能力的相关性未验证。
- [键型名称](../../game/bridge/SongPreview.cs)沿用 MinaCalc 名称。7K 的 Jumpstream 和 Handstream 分别对应 Chordstream 和 Bracketing。[中键](../../native/minacalc/README.md#7k-中键)按两手负担分配，按七轨计算 MSD，雷达图与键型筛选共用分数。移动端、其他键数、缺少原生库或计算器无法评分时按起键宽度、连打和节奏变化估算。此时 7K 的[段位栏](../../game/components/difficulty/pattern_dans.tscn)直接显示在折叠栏内。少于八行或特征不足的谱面不显示推断。
- Windows 运行 `./scripts/build-minacalc.ps1` 后，`dotnet run --project tests/Play -- --patterns --native` 对照[旧版基准谱和短谱](../../tests/Play/PatternChecks.cs)，检查[段位、调速和去长条](../../tests/Play/DanChecks.cs)。不带 `--native` 可独立验证全轨估算。构建游戏后，在临时 PowerShell 7 窗口设置 `$env:APPDATA = $env:NEKO_ISOLATED_PATTERN = [System.IO.Directory]::CreateTempSubdirectory().FullName`，运行 `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/pattern.gd` 做[内置谱切换、调速和收放短测](../../tests/SongSelect/pattern.gd)。
- 同一隔离环境运行 `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/pattern_rows.gd`，用[内置谱](../../tests/SongSelect/pattern_rows.gd)检查未选中难度、筛到单难度和复用行清空标签。Windows x64 已验证，移动端待测。

## 收藏夹

普通曲库、目录和[压缩包](charts.md)打开后直接列出歌曲，点歌展开难度。Tab 不切换列表。「分组」下的「收藏夹」只列出有匹配难度的本地收藏夹和[导入收藏夹](../../src/Library/Selection/SongPacks.cs)。本地收藏夹可新建、重命名、删除，也可添加或移出当前难度。导入的 osu! 收藏夹只读。搜索可匹配收藏夹名和曲目，也能组合模式、键数和星级筛选。

打开 stable 安装目录、Songs 或 lazer 数据目录、client.realm 可读取 osu! 收藏夹。直接打开 collection.db 时进入收藏夹列表。只展示能匹配到的可玩难度，按首次出现的歌曲顺序合并重复项。按 Alt+F 收藏的歌曲保存在本机的「我的收藏」。

[左侧列表](../../game/pages/song_select/pack_summary.gd)复用五行，滚轮逐首滚动，底部箭头翻页。展开后点顶栏收藏夹名或在清空搜索后按 Esc 返回收藏夹列表。再按 Esc 恢复原搜索、键数和难度。没有可用收藏夹时可点「返回选曲」。

## 组件与数据

[选曲页](../../game/pages/song_select/song_select.gd)组合控件并转发开局和导航意图。修改具体行为时按以下入口定位。

| 任务 | 状态与入口 |
| --- | --- |
| 首页 PLAY | [Windows 入口](../../game/app/windows.gd)在首页首帧前创建并停用[游玩页](../../game/pages/play/play.gd)。进入时复用控件并同步设置，返回时停用输入和刷新。[曲库缓存](library.md#打开和更新)单独计时释放。 |
| 打开来源、筛选和回放 | [文件选择框](../../game/pages/song_select/source_dialog.gd)配置格式和目录模式。[曲库请求](../../game/pages/song_select/catalog_browser.gd)轮询扫描进度，准备更新时短暂加快轮询。文字输入取消过期请求，同一批编辑只提交最后一次[查询](library.md#索引与查询)。Enter 可立即提交。仍选中相同难度且详情未变时只刷新列表和上下曲按钮，保留已有的详情加载和试听进度。从回放启动或扫描中拖入回放时，等曲库核对和列表筛选完成后再转发最近一批。[回放同步](../../game/pages/song_select/replays/sync.gd)负责发现、取消和单文件点播。 |
| 切换列表和收藏夹 | [导航](../../game/pages/song_select/navigation.gd)保存各层的搜索、键数和返回位置，歌曲列表共用排序方式。[随机历史](../../game/pages/song_select/shuffle.gd)记录最近 50 次跳转，换列表时清空。 |
| 拖动选曲 | [拖动手势](../../game/pages/song_select/carousel_drag.gd)跟踪按下位置和触点，鼠标移动必须仍按住左键。只有触屏保留松手滑动。列表失焦、隐藏或停止接收输入时取消手势。 |
| 滚动与动效 | [自由滚动](../../game/pages/song_select/carousel_scroll.gd)从当前卡片的位置、高度和透明度接续，整列共用一个滚动位置。滚轮反向时取消余速，拖动按实际行距换算。跨行时只为新进窗口的[歌曲卡片](../../game/pages/song_select/song_card.gd)取数，复用仍在窗口内的难度和封面。同一次筛选分批返回歌曲时，按视口中间的谱面保持浏览位置和剩余滚动距离。新搜索和主动选曲重新定位。点选和键盘切歌用[位移动画](../../game/pages/song_select/card_motion.gd)。[难度条](../../game/pages/song_select/level_meter.gdshader)独立显示。 |
| 左侧个人记录 | [成绩卡片](../../game/pages/song_select/score_row.tscn)在本机准确率或独立回放来源上方显示该局保存的判定，例如 O2Jam Normal。osu!mania 来源简写为 osu。两侧显示 COMBO、分数和[评级](replays.md#本地记录)。排序时复用等高卡片，[底图](../../game/pages/song_select/score_surface.gdshader)绘制斜切色块、头像、个人最佳和悬停反馈。 |
| 试听动效 | [播放器](../../game/pages/song_select/transport.gd)按画面帧读取试听位置，驱动谱面预览和卡片节拍。暂停、隐藏、关闭动效或启用[失焦暂停](play.md#失焦与后台运行)后切窗时停止逐帧采样。播放状态按原有 30 Hz 轮询，[波形](../../game/pages/home/waveform.gd)只在进度跨过波形柱或内容、交互发生变化时重绘。 |
| 更新界面 | [工具栏](../../game/pages/song_select/bars.gd)管理按钮和提示。[曲绘](../../game/pages/song_select/artwork.gd)选择封面、内置波形和全图模式。[详情](../../game/pages/song_select/details.gd)转发成绩区操作。 |
| [选曲顶栏](../../game/pages/song_select/header.tscn) | [顶栏](../../game/pages/song_select/header.gd)左端的[玩家名片](../../game/pages/song_select/player_plate.tscn)只显示圆头像和单行昵称，点击打开个人数据。空间不足时收起昵称。[分类按钮](../../game/pages/song_select/bar_button.gd)紧跟名片，改名时随名片实际宽度移动。按钮显示[图标](../../game/pages/song_select/header_tabs.svg)和短名称（ALL、收藏、最近），空间不足时收起文字。顶栏和底栏共用[栏内字体](../../game/pages/song_select/bar_type.tres)，西文和等宽数字使用 Montserrat，中文使用 MiSans。顶栏星级按钮只显示灰白星形图标和算法名（osu、Sunny、Etterna MSD），悬停可查看数值。曲目详情和列表仍用颜色区分难度。段位紧随分类，进入分组后在旁边显示返回按钮和组名。再次点击已选中的 ALL，在下方打开[来源菜单](../../game/pages/song_select/popovers.gd)。 |
| [选曲筛选栏](../../game/pages/song_select/search_strip.tscn) | [搜索框](../../game/pages/song_select/search_strip.gd)内显示结果数，右侧省略号打开谱面选项。中间是[星级滑杆](../../game/pages/song_select/star_range.tscn)、转盘和键数菜单，下排为排序、分组和模式。[筛选按钮](../../game/pages/song_select/filter_button.gd)标出当前值，[下拉菜单](../../game/pages/song_select/filter_menu.tscn)跟随按钮，单列最多显示六项，长列表可滚动，打开时定位当前选项。↑ / ↓ 选择，Enter 确定，Esc 收起。浏览分组和收藏夹列表时隐藏排序和谱面选项，扩大搜索框。 |
| [选曲底栏](../../game/pages/song_select/footer.tscn) | 和顶栏共用[按钮与字形](../../game/pages/song_select/bar_button.gd)及[线性图标](../../game/pages/song_select/header_tabs.svg)。左侧为返回、模组、倍速、判定和按谱面显示的 NSV。[布局脚本](../../game/pages/song_select/footer.gd)在宽度不足时将时间和练习入口上下排列，模组缩写放不下时显示剩余数量。右侧开局键沿用底栏深色背景，白色 YOKKO 字标搭配粉色圆箭头，浏览分组时字标改为「打开」。 |
| [底栏试听](../../game/pages/song_select/transport.gd) | 底栏隐藏随机、上一首、播放暂停和下一首图标，波形、时间和「练习模式」从左到右排列，整组靠右下角的 YOKKO 按钮，空间不足时「练习模式」移到时间下方。波形最长 360 个设计像素。内置波形和谱面密度图共用[播放指针](../../game/pages/song_select/transport_wave.gd)。点击时指针从当前位置滑向目标，拖动时指针、时间和谱面预览跟随手势。松开后跳转一次，等待音频就绪期间保留最后一次落点。正常播放时指针逐帧跟随试听时钟，跨过下一条柱时才重绘进度。当前时间和总时长分开更新。[切歌过渡](../../game/pages/song_select/transport_transition.gd)复用两层[波形控件](../../game/pages/song_select/transport_wave.tscn)，旧图只负责淡出，等待新图时保留定位线。关闭动效直接切换。 |
| 歌曲和难度排版 | [歌曲列表](../../game/pages/song_select/carousel.tscn)的曲名和难度名沿用顶栏字体，歌手名和键数使用较细的字重，星级使用比例数字。字体只在列表内生效。[卡片封面](../../game/pages/song_select/jacket.gdshader)在左侧等比裁切。缩略图加载时，[歌曲卡片](../../game/pages/song_select/song_card.gd)保留同一首歌的封面，换歌后先显示暗色底。确认缺图或读取失败才显示[黑胶唱片](../../game/pages/song_select/record.svg)。单难度卡片把键数和难度名放在艺术家前面。[难度行](../../game/pages/song_select/level_card.gd)与歌曲标题对齐，[选中行](../../game/pages/song_select/level_surface.gdshader)沿用星级颜色。Windows 2K 和 720p 独立样例已检查，移动端待验证。 |

1. [游玩页](../../game/pages/play/play.gd)连接 [SongSelect](../../game/pages/song_select/song_select.gd)、曲库、试听、Mod 和开局。[SongCatalog](../../game/bridge/SongCatalog.cs)异步[挂载多来源](library.md#正式选曲)、接收文件变动，通过 [SongIndex](../../src/Library/Selection/SongIndex.cs)按曲组查询。搜索保留仍可见的当前难度。替换曲库时取消旧查询并清空旧索引。
2. [歌曲列表](../../game/pages/song_select/carousel.gd)复用九张歌曲卡，含上下各一张滚动缓冲。[难度列表](../../game/pages/song_select/difficulty_window.gd)在当前歌名卡与下一张卡之间展开，每屏最多五行，另留五行复用滑出中的难度。切换可见难度保留行位置、相邻歌曲与当前星数请求。跨出窗口才滚动，连续输入或反向时从当前显示位置继续。[SongCovers](../../game/bridge/SongCovers.cs)并行解码最多两张图，保留 24 张缩略图和 2 张背景的缓存。osu!stable 没有缓存缩略图时，[卡片封面](../../src/Library/Selection/SongThumbnails.cs)优先读取当前难度的背景，缺图时按顺序查找同一谱包的其他难度，找到后即停。曲绘读取支持普通文件和曲包内 PNG、JPEG、WebP，体积与尺寸上限见 [SongArtwork](../../src/Library/Selection/SongArtwork.cs)。[背景](../../game/pages/song_select/wallpaper.gd)只接受当前谱面的加载结果，缺图时回退到皮肤或默认背景。两张图还在混合时，快速完成当前过渡，只接上最后选中的曲绘。
3. [底栏播放器](../../game/pages/song_select/transport.gd)在单次选曲 70 ms 后请求 [SongPreview](../../game/bridge/SongPreview.cs)。连续选择间隔小于 130 ms 时，等最后一次选择稳定 130 ms。等待期间可以按暂停，只作用于最后选中的谱面。[PreviewSession](../../src/Runtime/Audio/PreviewSession.cs)在旧歌播放时准备下一首的[临时音轨](../../src/Library/TrackFiles.cs)，就绪后串行交接共用音频设备，切换同一音轨的难度时可保留位置。开局或进入编辑器先等试听停止。进入选曲时由试听队列异步停止首页曲目。返回[首页](ui.md#首页音乐)时由 `TakeForHome` 交还同一条流，保持播放位置。内置曲目使用已有波形，外部曲目使用[音符密度](../../src/Runtime/Play/ChartPreview.cs)。没有成绩时，[预览控件](../../game/pages/song_select/keys.gd)负责放大和收起，[轨道](../../game/pages/song_select/preview_lanes.gd)跟随试听时钟显示该难度的音符，不产生判定。[预览轨道](../../game/pages/song_select/preview_lanes.gd)与实战共用[基础流速和歌曲倍速换算](play.md#流速)，缩放保持相同的下落时长。预览跟随[谱面变速](#sv-标记)，不加载玩家皮肤，也不应用挡板和投皮截尾。
4. [PlayBridge](../../game/bridge/PlayBridge.cs)在实际开局时更新最近游玩，在正常通过并结算后追加成绩。练习、观看回放、自动演奏、失败和中途退出不计入。[SongHistory](../../src/Library/Selection/SongHistory.cs)把收藏和最近 500 个曲组保存在 `user://song-select/shelves.json`，成绩按谱面内容摘要和难度编号写入 `scores.jsonl`。[成绩区](../../game/pages/song_select/scores.gd)每屏最多八条，记录包含分数、准确率、最大连击、时间、完整 Mod 参数、判定规则、时长、难度和回放编号。[合并排名](../../src/Library/Replays/ChartRecordings.cs)在展示时加入匹配的回放，成绩自带的录像只显示一次。导入记录不写入个人成绩。启用按当前 Mod 精确筛选时，只展示能核对完整配置的本机成绩。

[谱面详情](../../src/Library/Selection/RecentChartDetails.cs)在索引可用时先显示摘要。相邻切换间隔小于 100 ms 时，等 55 ms 再读取尚未校验的原谱，新选择会取消旧请求。选曲和全图共用最多 16 张已校验谱面的详情，换库或离开选曲时清空。[可见星级](../../src/Library/Selection/SongStars.cs)只为尚未计算的难度安排刷新批次。

## 快速验证

- Windows 选曲卡片和背景遇到超过 16 × 1024²、至多 32 × 1024² 像素的 JPEG 时，用 [SkiaSharp 缩小解码](../../platform/windows/Library/LargeJpeg.cs)。单边 16384 像素和文件 16 MiB 的限制不变。移动端和其他格式保留原像素上限。按下文曲绘缓存短测隔离用户目录后，运行 `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/large_cover.gd` 检查[缩略图和背景](../../tests/SongSelect/large_cover.gd)。Windows 已用 6376 × 4036 的真实曲绘副本验证。
- [歌曲卡片](../../game/pages/song_select/song_card.gd)在确定缺图后按曲名和歌手绘制[风景封面](../../game/pages/song_select/landscape.gdshaderinc)，不生成磁盘缓存，也不替换大背景。收藏夹缺图仍显示唱片。运行 `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/jacket.gd` 检查[列表刷新、切难度、卡片复用、延迟返回和缺图回退](../../tests/SongSelect/jacket.gd)。Windows 已验证 2K 示例预览，移动端待测。
- [曲绘缓存](../../game/bridge/CoverTextures.cs)由首页、选曲和下载各自持有。淘汰或清空时释放托管引用，正在显示的控件可继续使用原贴图。在独立 PowerShell 7 窗口设置 `$env:APPDATA = $env:NEKO_ISOLATED_LIBRARY = [System.IO.Directory]::CreateTempSubdirectory().FullName`，运行 `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/cover_lifetime.gd`。[Windows 短测](../../tests/SongSelect/cover_lifetime.gd)检查缩略图读取失败、离屏取消和重试，并用弱引用检查选曲缩略图、背景上限、退回首页和最后一个控件释放，未测驱动显存或移动端。

- `godot --headless --path game --audio-driver Dummy --fixed-fps 60 --script ../tests/SongSelect/mixer.gd` 运行[选曲调音短测](../../tests/SongSelect/mixer.gd)。Windows 2K 离线样例已验证四语布局、分路调节、静音恢复、快捷键、设置同步、设备列表滚动、展开中途反向、关闭动效及模拟设备的共享、独占和 ASIO 切换。正式入口另用静音试听验证从系统默认切到同一指定端点，并在暂停时切换和保存独占模式。快捷入口的独占和 ASIO 实播、移动端触控待验。
- `godot --headless --path game --audio-driver Dummy --fixed-fps 60 --script ../tests/SongSelect/pointer_shortcuts.gd` 运行[选曲鼠标短测](../../tests/SongSelect/pointer_shortcuts.gd)。Windows 2560×1440 已用模拟输入检查右键定位和菜单、底栏波形布局、清空 Mod、临时看图、失焦取消和 Ctrl 点击开局意图。未连接真实音频或移动设备。
- `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/score_menu.gd` 运行[个人记录右键短测](../../tests/SongSelect/score_menu.gd)。Windows 2560×1440 样例已检查底行菜单位置、按记录显示操作、键鼠选择、换行后关闭、取消删除和删除个人最佳。[隔离回放短测](../../tests/SongSelect/replays.gd)另用导入样例验证对手切换、删除后重扫和保留文件。移动端未验证。
- `dotnet run --project tests/Play -- --score-removal` 运行[删除存储短测](../../tests/Play/ScoreRemovalChecks.cs)。[成绩日志](../../src/Library/Selection/ScoreLog.cs)按同谱写入顺序定位并核对原记录，在后台替换日志。[曲库偏好](../../src/Library/Selection/SongShelves.cs)按谱面保存已删除记录对应的回放文件名，避免重新扫描时再次上榜，同时解除被删记录的对手设置。Windows 已检查重复成绩、文件占用、重新加载和关联回放。
- 在独立 PowerShell 7 窗口设置 `$env:APPDATA = $env:NEKO_ISOLATED_LIBRARY = [System.IO.Directory]::CreateTempSubdirectory().FullName`，运行 `godot --path game --audio-driver Dummy --resolution 2560x1440 --script ../tests/SongSelect/chart_stats.gd`。Windows 2K 已用[谱面参数样例](../../tests/SongSelect/chart_stats.gd)检查六种格式、切换难度、长名称换行和点击翻阅，另在 720p 检查了中文长名称布局。移动端待测。
- `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/key_preview.gd` 运行[谱面预览短测](../../tests/SongSelect/key_preview.gd)，检查跳转、折叠中途反向、切歌和切难度保留收放状态、临时放大、Esc、轨道高度和关闭动效后的空状态。Windows 2K 已用样例检查折叠和展开布局，用内置谱静音试听检查 4K 和 7K 预览，以及换肤、调整挡板和投皮后预览画面保持不变。移动端真机待测。
- Windows 用临时 `APPDATA`、`LOCALAPPDATA` 和 `NEKO_ISOLATED_ROUND=1`，将上条命令的脚本换成 [sv.gd](../../tests/SongSelect/sv.gd)。用两张临时 Quaver 难度验证自动标记、手动覆盖、筛选联动和变速预览。已在 2560×1440 静音窗口验证，未连接真实音频设备。
- 同样的隔离环境下，运行 `godot --path game --audio-driver Dummy --resolution 2560x1440 --script ../tests/SongSelect/sv_preview.gd`。[7K 预览实窗短测](../../tests/SongSelect/sv_preview.gd)通过正式播放器和 Windows 共享输出播放静音 WAV，检查暂停跳转、放大、反向拖回、底栏 NSV 点击前后的试听位置和开关 CS 时的音符像素位置。无窗口模式会跳过像素检查。`dotnet run --project tests/Play -- --scroll` 覆盖[恒速局的成绩资格和切谱恢复](../../tests/Play/ScrollProfileChecks.cs)。
- `godot --headless --path game --audio-driver Dummy --fixed-fps 160 --script ../tests/SongSelect/carousel_scroll.gd` 运行[自由滚动短测](../../tests/SongSelect/carousel_scroll.gd)。Windows 2K 离线样例用模拟输入检查了滚轮反向、卡片间距、小幅滚动、跨行拖动和手动收放。五行难度窗口另检查了滚动后原位点选、计数器跟随和滚出屏幕后返回。
- 同一命令换用 [carousel_travel.gd](../../tests/SongSelect/carousel_travel.gd) 检查首次滚动、跨行取数、60 / 120 / 160 / 240 Hz 轨迹、触控板平移和按住停滑。Windows 2K 离线样例首滚卡片边缘瞬移最大值从 70 降至 0 个设计像素。80 次窗口移动的曲目读取从 553 降至 79 次，难度读取从 237 降至 0 次。实体触控板和移动端真机待验。
- Windows 2K、Godot 4.6.3 .NET Debug、9950X3D、RTX 5070 Ti、160 Hz 垂直同步，隔离索引 7,881 首、30,272 张谱。从 ARES 开始每 6 帧模拟一次滚轮，前进 24 次再反向 8 次，原路返回时反转方向。各 192 帧主循环间隔 P95 / P99 / 最大值分别为 6.62 / 18.44 / 22.80 ms 和 6.47 / 6.93 / 9.09 ms。首次浏览仍有长帧，往返后试听曲目和列表位置未变。
- 同一命令换用 [carousel_batches.gd](../../tests/SongSelect/carousel_batches.gd)。Windows 2K 离线样例模拟星级筛选分批返回，已检查试听曲滚出屏幕后在上方插入结果、滚动中刷新、按住拖动和重新搜索。模拟鼠标按住相邻歌曲时在上方插入结果，松开仍能选中原歌曲。最后一批返回时也能点选难度，卡片换成其他歌曲或难度时不会误选。
- 同一命令换用 [motion.gd](../../tests/SongSelect/motion.gd) 检查切歌反向、卡片回收、试听跳转、暂停、失焦和关闭动效。
- 同一命令换用 [rapid_selection.gd](../../tests/SongSelect/rapid_selection.gd) 检查快速切歌、难度区边界和连续换背景。Windows 2K 独立样例在 `--fixed-fps 60` 通过，160 FPS 下详情和难度行的中间帧透明度检查仍失败。Ryzen 9 9950X3D、Godot 4.6.3 .NET 调试环境下，Blue Signal 三个难度连续切换 48 次，歌曲行读取从 240 次降到 0 次，难度读取从 192 次降到 48 次，星数请求从 48 次降到 0 次。脚本输出的 P95 / P99 只计同步切换耗时。另用 [difficulty_window.gd](../../tests/SongSelect/difficulty_window.gd) 检查八难度谱包连续跨行和反向。
- [真实曲库短测](../../tests/SongSelect/library_motion.gd)使用独立的临时 `APPDATA` 和同路径的 `NEKO_ISOLATED_LIBRARY`。先复制原配置下的 `Godot/app_userdata/YOKKO Neko/song-select` 索引、挂载配置与记录到临时配置同一位置，再运行 `godot --path game --audio-driver Dummy --windowed --resolution 2560x1440 --script ../tests/SongSelect/library_motion.gd`。保留窗口焦点。使用正式页面、原曲库文件、静音试听和方向键事件，统计主循环帧间隔。
- Windows Debug、Godot 4.6.3 .NET、9950X3D、RTX 5070 Ti、2560×1440、159.975 Hz，三个来源共 10,535 首、34,696 张谱。从 FORViDDEN ENERZY 开始每 8 帧切歌，18 次向右、6 次反向，192 帧 P95 / P99 / 最大值由 7.46 / 31.70 / 56.71 ms 降至 6.48 / 12.89 / 14.91 ms。Fractured Heaven 十难度每 5 帧切换，往返 36 次，180 帧为 6.45 / 7.00 / 7.05 ms。另测每 25 帧切歌，225 帧中仍有一帧 21.32 ms。未测显示器端到端延迟、真机触控或长期运行。
- 同机同库用[静音连切脚本](../../tests/SongSelect/library_motion.gd)复测，进入选曲到列表可操作约 651 ms。每 25 帧和 42 帧切歌各触发 9 次试听，帧间隔 P95 / P99 / 最大值分别为 6.82 / 9.03 / 11.09 ms 和 7.02 / 10.86 / 36.57 ms。后者 378 帧中有 2 帧超过 12.5 ms，带诊断的同类短测记录到约 31 ms 的托管回收暂停。每 8 帧切歌和每 5 帧切难度的最大值分别为 17.97 和 7.11 ms。这里只检查了输入、试听触发与最终播放状态，未验听。
- 此前同机同库固定等待 130 ms 的复测中，连续换音轨间隔小于 450 ms 时，谱面和键型分析最早在本次试听请求后 220 ms 启动，换歌可取消等待。同音轨切难度沿用原时机。[长标题](../../game/pages/song_select/details.gd)使用同一字号的字形，按可用宽度缩放。两组各 9 次试听均触发，25 帧组 P95 / P99 / 最大值为 6.60 / 7.88 / 8.23 ms，42 帧组为 6.59 / 7.15 / 7.79 ms。每 8 帧快速切歌的首帧仍有 16.19 ms。只统计前台有效分段，失焦限帧的样本不纳入对比。另一次运行验证停下后预览和最后选择一致。
- Windows 2K、Godot 4.6.3 .NET Debug、9950X3D、RTX 5070 Ti、160 Hz，隔离索引 10,527 首、34,768 张谱。从 2008 开始，用 300 Nuts Per Minute 切难度。调整试听等待后，[实库静音短测](../../tests/SongSelect/library_motion.gd)每 25 帧与 42 帧切歌各触发 9 次试听，帧间隔 P95 / P99 / 最大值分别为 6.88 / 8.47 / 37.29 ms 和 6.78 / 8.48 / 9.31 ms。后组从按键到观察到试听请求最长 76.11 ms。每 8 帧连切 24 次没有启动中间试听。统计的是软件时间，未验证听感和移动端。
- `godot --headless --path game --audio-driver Dummy --fixed-fps 160 --script ../tests/SongSelect/preview_controls.gd` 运行[试听操作短测](../../tests/SongSelect/preview_controls.gd)。模拟空格暂停与继续、点击时间、切歌时暂停、连续跳过、旧图淡出、关闭动效和跳转期间反复拖动，检查[进度条](../../game/pages/song_select/chart_rail.gd)切歌、失焦、区间选择和触点释放，以及预览密度图的分段读数、拖动看谱和松开定位。Windows 已通过模拟输入，真实音频设备和移动端触控待验证。
- Windows PowerShell 7 下设置 `$env:APPDATA = $env:NEKO_ISOLATED_LIBRARY = [System.IO.Directory]::CreateTempSubdirectory().FullName`，将上条命令的脚本换为 [difficulty_window.gd](../../tests/SongSelect/difficulty_window.gd)。Windows 2K 已用八难度临时谱集验证原位连点、连续跨行、反向滚动和关闭动效。移动端真机待测。
- Windows Debug、Godot 4.6.3 .NET GL Compatibility、RTX 5070 Ti、2560×1440、159.975 Hz 垂直同步。在九首歌的离线预览中预热后，每 10 帧切换一次，各采 160 个主循环帧。滚轮切歌、方向键切歌、切换难度的帧间隔 P95 / P99 分别为 6.47 / 6.80、6.63 / 6.80、6.55 / 6.81 ms。模拟 4K 键型试听为 6.60 / 6.87 ms。另在无窗口固定 160 FPS 的 320 帧连续切难度对照中，难度行重绘从 518 次降至 71 次。未计入大曲库读图、真机触控或显示器呈现延迟。
- Windows 下用 `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/carousel_input.gd` 检查[悬停、漏松键、失焦、滚动与点击、模拟触摸](../../tests/SongSelect/carousel_input.gd)，覆盖单难度歌曲、筛选后只剩一首歌和收藏夹滚动中松键。在独立 PowerShell 7 窗口设置 `$env:APPDATA = $env:NEKO_ISOLATED_SETTINGS = [System.IO.Directory]::CreateTempSubdirectory().FullName`，将脚本换成 [settings.gd](../../tests/SongSelect/settings.gd) 检查正式入口、Ctrl+O、齿轮、改键和回到原难度。[独立预览](../../game/dev/song_settings.gd)只在内存中修改偏好。移动端真机待测。
- Windows 上先构建游戏托管程序集。在独立 PowerShell 7 窗口执行 `$env:APPDATA = $env:NEKO_ISOLATED_LIBRARY = [System.IO.Directory]::CreateTempSubdirectory().FullName`，再运行 `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/library.gd`。[曲库页面短测](../../tests/SongSelect/library.gd)使用真实 C# 桥接，检查监听状态、来源统计、连续输入、重开、后台核对、手动重扫和新增歌曲后保留难度。运行完关闭该窗口即可还原环境变量。
- 在能找到两种客户端的 Windows 上，用全新临时配置给上述 Godot 命令追加 `-- --osu`，只读测量自动发现、点击「全部挂载」到首行可选及后续批次到达。该模式只测打开阶段，不等待全库扫描。
- `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/search.gd` 运行[文字搜索短测](../../tests/SongSelect/search.gd)，覆盖同批输入、退格、详情复用、Enter 和离开时取消。
- [实库搜索短测](../../tests/SongSelect/library_search.gd)按上方真实曲库短测准备隔离配置和完整索引，运行 `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/library_search.gd`。Windows 的[卡片标题字体](../../game/pages/song_select/card_fonts.gd)在随包字形之后增加系统符号字体，减少曲名含心形或音符时的字体查找。Windows x64、Godot 4.6.3 .NET Debug、9950X3D、无窗口 2560×1440、限帧 160，挂载 10,527 首、34,768 张谱。28 次逐步输入、删除、清空和组合查询，从文字变更到列表回调完成，中位数 8.37 ms、P95 16.00 ms、最大 17.14 ms。未计入实际画面呈现、试听启动和移动端操作。
- `godot --headless --path game --script ../tests/SongSelect/catalog_browser.gd` 运行[异步选曲短测](../../tests/SongSelect/catalog_browser.gd)，覆盖启动时打开回放、搜索期间替换回放和空列表。
- `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/selection_intent.gd` 运行[选曲误触短测](../../tests/SongSelect/selection_intent.gd)，检查按住时切难度、滚动成绩和收藏夹、重复确认筛选项、搜索中确认与取消、空结果换组和逐层返回。
- `dotnet run --project tests/Play -- --selection` 运行[数据和试听短测](../../tests/Play/SelectionChecks.cs)及[目录、stable 收藏夹、ZIP 内 OSZ 读图和开局测试](../../tests/Play/PackChecks.cs)。`dotnet run --project tests/Scan` 包含 [lazer 临时库与收藏夹](../../tests/Scan/LazerFixture.cs)。
- `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/filters.gd` 运行[筛选栏短测](../../tests/SongSelect/filters.gd)，检查菜单切换、键盘选项、鼠标和模拟触摸拖动星级、单独重置、键数与模式组合筛选、转盘显隐与重置、收藏夹返回。Windows 2560×1440 中文预览已检查四项勾选、取消和零结果时点「全部」保留曲名与键数。另有 1366×768 英文样例检查，移动端触控待验证。
- [独立预览](../../game/dev/song_select_preview.gd)包含八种格式的样例。Windows 已用临时曲库验证八种格式筛选、跨格式 SV 和 Quaver 单谱与曲包，移动端待验证。
- `godot --headless --path game --script ../tests/SongSelect/page.gd` 运行[页面短测](../../tests/SongSelect/page.gd)，覆盖切歌、难度收放、成绩排序和个人最佳、收藏夹筛选与翻页、选曲与返回、随机撤销、空列表恢复、全图模式和倍速面板。Windows 2560×1440 中文和 1366×768 英文已检查[成绩行](../../game/pages/song_select/score_row.gd)样例，移动端真机待测。
- [快捷调节短测](../../tests/SongSelect/adjustment.gd)用上述命令换成 `adjustment.gd`，检查[滑杆](../../game/pages/song_select/adjustment.tscn)的拖动、输入、撤销和复位。[选曲预览](../../game/dev/song_select_preview.tscn)和正式选曲共用[设置绑定](../../game/app/play_options.gd)。拖动时预览数值，松手才应用倍速或 OD，独立预览不保存配置。
- Windows x64 Debug 已验证 2K 样例、内置谱、外部 lazer 谱集、stable 样本收藏夹、ZIP 内 OSZ 双击开局和返回、试听控制及单音符静音短局结算回写。Windows x64 独立包另用隔离的单音符 4K 谱验证选曲、开局、满分和回放写入。Android 模拟器已验证 7K 触控选择和返回。听感及真机多指待测。
