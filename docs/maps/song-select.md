# 选曲页

[项目地图](../../MAP.md) · [UI 与快捷键](ui.md) · [曲库](library.md) · [谱面格式](charts.md) · [开局与结算](play.md) · [Mod](mods.md) · [素材](../art/song-select.md)

## 打开与操作

- 点顶栏奖杯或按 **Alt+D** 打开[段位模式](dans.md)。段位目录单独搜索和筛选，只收录验证过的 4K / 7K 段位。返回后恢复原来的普通选曲和 Mod。
- Windows 正式入口为[启动游戏](../../启动游戏.bat) → 首页 **PLAY**。首次列出两首内置歌曲，每首都有 4K、7K。再次进入时恢复上次来源和难度。首页 **B** 或选曲的来源管理可以添加、合并、刷新和移除曲库。按 **Alt+O** 或点左上角文件夹可打开单谱、曲包、目录或切回内置曲目。首页、选曲页和曲库管理都支持[批量拖拽导入](library.md#拖拽导入)。
- [我的曲库](../../game/pages/song_select/sources.gd)显示当前曲库的歌曲数、谱面数和键数分布。Windows 打开时[后台查找](../../game/bridge/OsuLocations.cs)本机 osu!stable 和 osu!lazer。选「挂载」或「全部挂载」加入合并列表，找不到时可手动添加安装目录或数据目录。只读挂载保留原文件，移除只解除引用。
- 选「浏览全部」同时接收各个来源的新歌。只看一个来源时只监听该来源。状态「只读 · 自动同步」表示监听正在运行。大库首次扫描时可先玩首批曲目，重开时先显示上次完整索引。后台核对完成后在选曲空闲时更新并保留所选难度。手动「重新扫描」会重读本地谱面和压缩包，耗时更长。
- [预览选曲](../../预览选曲.bat) 或 `./scripts/preview.ps1 -SongSelect` 打开 2560×1440 独立样例。在 Godot 4.6.3 .NET 里可选中[开发场景](../../game/dev/song_select_preview.tscn)按 F6。样例将九首歌、二十五张谱和模拟成绩传给[正式场景](../../game/pages/song_select/song_select.tscn)，不扫描曲库、启用原生音频或写入玩家记录。预览可按 F1 打开[MODS 面板](mods.md)，调整后返回同一首歌。首次缺少托管程序集时启动脚本会构建 Debug。试听、开局和真实成绩走 Windows 正式入口。

| 操作 | 默认方式 |
| --- | --- |
| 选曲 | ↑ / ↓ 逐个难度移动，跨过末尾进入相邻歌曲。← / → 或媒体键上一首、下一首切歌，优先同键数和接近的星数。PgUp / PgDn 翻页。点击已选难度、按 Enter 或点 PLAY 开局。按住 Ctrl 再确认，只为本局开启[自动演奏](replays.md#回放操作) |
| 快速浏览 | 滚轮和左键拖动只移动列表，试听继续。滚轮保留当前曲目的难度展开或收起状态，来回滚动时难度和歌名一起移动。点当前歌名可切换收放。右键点空白处按光标高度定位，按住右键上下拖动可快速浏览整份列表。在歌曲或难度上也能起拖，原地右击仍打开谱面选项。切窗或打开弹窗会取消[拖动](../../game/pages/song_select/carousel_drag.gd) |
| 找歌 | 直接输入、Ctrl+F 或 Ctrl+V。Enter 会等当前筛选完成再开局，改筛选或切出窗口会取消这次开局。在空搜索框按 Esc 只退出输入。搜索无结果时按 Esc 清空搜索，恢复之前选中的难度。可组合 `artist=`、`title="Blue Signal"`、`mapper=`、`creator=`、`diff=`、`tag=`、`source=`、`status=ranked`、`played=no` 和 `lastplayed<7d` |
| 跳转 | 方向键在首尾循环，Home / End 跳到首张或末张谱面。鼠标后退键逐层返回，Alt+Home 回首页。Ctrl+B 打开下载，Ctrl+P 打开个人资料 |
| [排序](../../src/Library/Selection/SongOrdering.cs) | 可按谱师、来源、添加日期、上榜日期、提交日期和上次游玩排序。日期降序，缺失的上榜或提交日期排在最后。整组按最大 BPM、最长时长或最近游玩时间排序 |
| [星级区间](stars.md#使用) | 拖动搜索框下方的两个滑块设置最低和最高星级，拖动中间彩条可保持宽度平移区间。右端拖到 ∞ 不限最高星级。点「星级」旁的回转箭头单独清除区间，保留搜索词和键数。 |
| 格式和键数 | 点「格式」选 osu!mania、BMS、BMSON、Malody、Quaver、Etterna、[PMS](charts.md#pms) 或 [DJMAX](charts.md#djmax)。StepMania 的 SM / SSC 归入 Etterna。点「全部键数」筛选 4K、5K、6K、7K、8K、9K、10K 或 14K。BMS 不计转盘，DJMAX RESPECT 按转换后的轨数筛选。格式与星级在各列表间共用。 |
| [故事板和背景视频](storyboard.md#选曲筛选) | 按 F3 或点搜索框右侧省略号，按难度筛选有无故事板和视频。可直接组合搜索 `storyboard=yes video=no`。 |
| [SV 标记](#sv-标记) | 难度旁的金色 SV 表示该谱有变速。点「谱面选项」或按 F3 可手动标记。搜索 `sv=yes` 或 `sv=no` 可筛选。 |
| 转盘 | 格式为「全部」、BMS 或 BMSON 时，点星级右侧的「转盘」单独筛带盘或无盘的 BMS 系列谱面，可叠加键数和星级。切到其他格式会清除并隐藏此条件。自动盘设置不影响筛选。 |
| 分组 | 点星级下方的「分组」，可按艺术家、谱师、标题首字母，日期、星数、排名状态、成绩、键数、时长、BPM、来源和收藏分组。Shift+Enter 展开或收起。Shift+左右键换组，组内筛选无结果时也可换组。重选已勾选的筛选项只收起菜单。按难度排序时单独列出每张谱面 |
| [下载谱面](downloads.md) | 点顶栏文件夹右侧的下载图标，或按 **Ctrl+B**。也可在 **Alt+O** 来源菜单中选 **下载谱面**。标题旁切换 osu!mania 单曲与图包、BMS、PMS 9K、Quaver、Etterna、StepMania 或 Malody Key 直链。StepMania 可筛 ITG / DDR 分类。各来源分别记住搜索条件。搜索框旁 **?** 可插入当前来源支持的字段和组合规则。拖动双端滑杆选难度，点卡片进详情。详情按 ← / → 切歌，↑ / ↓ 选难度。图包内可点曲目或按左右键切歌，点返回或按 Esc 逐层回到原位置。在 osu! 单曲列表上方工具栏右侧或详情中选择镜像。悬停或键盘聚焦后可快捷下载，触屏常显。每包校验通过后自动入库。点 **去选曲** 或关闭下载页定位到最后成功导入的难度。独立预览使用离线示例 |
| 搜索 osu! | 粘贴谱面或谱集链接，或输入 `id=129`、`set=43`、裸编号。普通列表和收藏夹均支持[组合查询](../../src/Library/Selection/SongTerm.cs)，如 `key=4 bpm>=150 stars<6 length>=1:30`。键数可写 `key` 或 `keys`，星级可写 `stars`、`star` 或 `sr`。另可比较 `cs`、`ar`、`od`、`hp`。时长可写秒数，缺失字段不参与数值匹配 |
| 设置 | **Ctrl+O** 或右上角齿轮打开与首页相同的[设置抽屉](ui.md#设置抽屉)。搜索框中也可按 Ctrl+O。关闭后继续选曲 |
| [皮肤](skins.md#选曲时切换皮肤) | 点顶栏全屏与显示选项之间的衣服图标，或点底栏判定规则右侧的「皮肤」，按当前谱面布局选皮肤、调挡板和投皮。点「应用皮肤」保存，取消则放弃修改。关闭后保留当前歌曲、难度和筛选 |
| 背景显示 | 点齿轮左侧的滑杆按钮，切换[故事板与背景视频](storyboard.md#如何使用)，分别调节游玩和选曲背景暗度 |
| [收藏夹](#收藏夹) | 点顶栏「收藏夹」查看本地与 osu! 收藏夹。点击收藏夹或按 Enter 展开。点左侧曲目可直达相应难度 |
| 收藏和随机 | 点搜索框右侧的[谱面选项](../../game/pages/song_select/selection_tools.gd)管理本地收藏夹，也可按 F3 或右键点曲目打开。Alt+F 收藏整首歌。F2 或点底栏随机按钮切歌。Shift+F2、右击随机按钮或 Shift+左击该按钮恢复之前的歌和难度，打完回到相同列表后仍可用 |
| 看成绩 | 左侧[成绩列表](../../game/pages/song_select/scores.gd)默认按分数排名，用滚轮或上下拖动翻看历史。有多条记录时，打开「谱面选项」（F3）可切换「分数」和「最近」。薄荷绿标出个人最佳，右端颜色对应评级。点成绩查看详情，带播放图标的记录可选择[观看本局](replays.md) |
| 看回放 | 顶栏文件夹或 **Alt+O** → [回放库](replays.md)。点成绩列表下方或谱面预览旁的回放数量，可直接按当前难度筛选。这里可以管理扫描目录、批量导入、查看待匹配项和点播。外部回放不会挤进本机成绩排名 |
| 谱面预览 | 当前难度没有本地成绩时，左侧显示[黑白谱面预览](../../game/pages/song_select/chart_preview.tscn)。白色横条标记起键，灰色长条上的亮线标记松键。判定线上对应的列在按下时亮起。点轨道放大，再点或按 Esc 收起。切换难度自动收起。关闭动效或使用无试听的独立样例时只显示暂无记录提示 |
| 预览选段 | [顶部密度图](../../game/pages/song_select/preview_density.gd)的柱高表示每秒按键数（NPS），粉色部分表示同时按下的音符。悬停查看时间、NPS 和 BPM。点击或拖动定位，松开才跳转音频，保持原播放或暂停状态。左侧按钮切换播放，Shift 拖选打开练习段 |
| 练习与编辑 | 选定难度后按 **F5** 直接进入[区间练习](studio.md#区间练习)。点搜索框右侧的「谱面选项」或按 **F3**，可选择练习或[编辑本谱](studio.md#编辑与导出) |
| 判定与画面偏移 | 点顶栏偏移值或按 **F7** 打开[偏移调节](studio.md#偏移调节)。默认调整当前难度，切换难度时顶栏同步显示实际判定偏移。可随时进入[跟拍测量](studio.md#跟拍测量)校准全局值 |
| 个人数据 | 点右上角头像或按 **Ctrl+P** [查看本机统计、改昵称或换头像](studio.md#结算和个人数据)。所有本地成绩都显示当前昵称，奖杯标出个人最佳 |
| 曲绘和试听 | 桌面端用鼠标左键按住列表外的空白处 0.2 秒可[临时看曲绘](../../game/pages/song_select/artwork.gd)，松开返回。要持续看图，可在背景显示面板点「欣赏曲绘」或按 Alt+V，点全图或按 Esc 返回。空格、Alt+S 或媒体播放键暂停和继续试听，编辑搜索时空格用于输入。悬停底栏查看时间，拖动跳转，Ctrl+F4 或 Alt+M 静音，Alt+↑ / ↓ 调音量 |
| 速度 | 点底栏倍速打开[调节面板](../../game/pages/song_select/speed_panel.tscn)。上方长刻度条调[音符流速](play.md#流速)，点游戏名查看六种等效值并切换单位，可直接输入其他游戏的流速，勾选「微调」后使用小步长。左下的歌曲倍速可拖动或输入，范围 0.1×–3.0×，每格 0.05×，Ctrl+↑ / ↓ 同步调节。改动后点回转箭头恢复 1.0×。下方[目标 BPM](../../game/pages/song_select/target_bpm.gd)按主速或起始速度精确换算。与 F1 的 [Mod](mods.md) 共用设置。右击底栏 Mod 可清空组合，未输入搜索时也可按 Backspace。局内和暂停时 F3 / F4 调流速 |
| 判定 | 倍速面板右下方的 OD 用于匹配内置档位，点回转箭头恢复跟谱。[EZ2AC FNEX](judgement.md#ez2ac-fnex) 固定判定窗，不调 OD 和尾判。F6 或底栏的[判定规则](judgement.md)只可选择游戏与版本、开关 LN 尾判定和炸弹。时间窗只读，Esc 取消 |

可改绑项跟随[快捷键设置](ui.md#快捷键)。歌曲详情常驻左上角，TAP 与 HOLD 分别表示单键和长条。正式选曲的[星数](stars.md)默认按 osu!mania 计算，跟随转谱和播放倍速。点顶栏星数直接切换算法。

## BMS 难度表

- Alt+O → [BMS 难度表](../../game/pages/song_select/tables/browser.gd)。可选 [★ 发狂 BMS](https://miraiscarlet.github.io/bms/table/genocide_insane/insane_bms.html)、[▼ 第二发狂](https://rattoto10.jounin.jp/table_insane.html)或导入本地表。选择等级后可只看缺谱，每页最多七条。「定位」会清除筛选并选中对应难度，不会开局。
- [在线源](../../platform/online/Downloads/BmsTableFeed.cs)仅在首次选择或手动更新时取表头和数据，不下载歌曲。两张内置表和最近一次成功导入的本地表分别保存在 `user://song-select/tables/`。[缓存](../../src/Library/Tables/TableStore.cs)更新失败时保留上一份。
- [解析器](../../src/Import/Tables/BmsTableReader.cs)读取 UTF-8 JSON 数组、引用同目录 JSON 的表头以及普通或 gzip 压缩的 .bmt 分组表。上限 16 MiB、50,000 条、512 级。只统计带有效摘要的条目。[匹配](../../src/Library/Tables/TableMatches.cs)按 SHA-256 或 MD5 对照当前曲库里的可选 BMS / BMSON 难度。旧索引后台核对后补齐 MD5。
- Windows 已用[隔离曲库](../../tests/SongSelect/tables.gd)验证分级、缺谱、分页和清除筛选后定位。Godot 脚本参数 `-- --online` 另查两张在线表。移动端选文件和联网待验。

## 谱面参数

左上角的[难度信息行](../../game/pages/song_select/chart_stats.gd)从 [SongCatalog.Level](../../game/bridge/SongCatalog.cs) 读取当前谱面。切换歌曲、难度或收到星数结果时更新。长难度名优先省略，悬停可看全名。

- **osu!mania** 显示谱面的 OD 和 HP。固定判定、Mod 和倍速不会覆盖这里的原值。
- **BMS / BMSON / PMS** 显示谱面声明的 RANK、TOTAL 和 LV，缺项省略。BMSON 保留百分比与旧版档位的区别。[曲库索引](../../src/Library/Index/IndexChart.cs)单独保存原始参数，旧索引在核对时补读缺少参数的 BMS 散谱和曲包。
- **Etterna / StepMania** 显示 METER。**Malody / Quaver** 在星数结果可用时显示峰值 NPS。使用对应游戏的判定规则时，另显示[当前判定](../../game/bridge/JudgementBridge.cs)的 J 档、Malody 档位或 Quaver 窗口比例。没有可显示的参数时，按已知音符数显示长条占比。

## 谱面预览

简中界面的[键型栏、雷达图和筛选项](../../game/components/difficulty/pattern_names.gd)沿用英文键型名。预览标题和入口显示为 **Chart preview** 和 **Overview**，数量标签使用 **TAP** 和 **HOLD**。操作提示仍用中文。

预览顶部与底栏共用[试听时钟](../../game/pages/song_select/transport.gd)和[分段统计](../../src/Runtime/Play/ChartProgress.cs)。每段按中点的歌曲倍速换算 NPS 和 BPM，没有时间轴时省略 BPM。同一毫秒内两列及以上的起键计入同时按键，长条只计头部，松键和地雷不计。切换难度、失焦或收起页面时取消拖动。

[预览密度图](../../game/pages/song_select/preview_density.gd)参考 [Etterna Rebirth 的选段操作](https://github.com/etternagame/etterna/blob/cba44efd2af89c0d44396fee0799be2d57f11091/Themes/Rebirth/BGAnimations/chordDensityGraph.lua#L231-L269)。拖动时只更新本地音符位置，松开后由底栏播放器跳转。黑白轨道保留小节线和按键反馈，不加载用户皮肤、挡板或投皮。

## SV 标记

- [金色 SV](../../game/pages/song_select/sv_badge.tscn)显示在左上角和对应难度行，单张谱面的折叠卡片也会显示。点搜索框右侧的「谱面选项」或按 **F3**，在「变速标记」里选择「标为 SV」「非 SV」或「自动识别」。手动选择按谱面摘要和难度编号保存在本机 `user://song-select/shelves.json`，不修改谱面、滚动效果或成绩。
- [自动识别](../../src/Core/Play/ScrollProfile.cs)检查各音符组实际使用的滚动区间，算到该组最后一次松键。倍率或缩放低于 0.99 或高于 1.01 时标记，参考 [Quaver 的显著变速范围](https://github.com/Quaver/Quaver/blob/develop/Quaver.Shared/Screens/Gameplay/Rulesets/Keys/HitObjects/HitObjectManagerKeys.cs#L260-L275)。同刻覆盖、互相抵消的 BPM 和 SV、未使用的组不会单独触发。启用 CS 恒速仍保留原谱标记。
- [筛选](../../src/Library/Selection/RatedSongQuery.cs)优先使用手动选择，其余随星级在后台分析。首次筛选大量未缓存谱面可能需要等待。可组合 `format=Quaver 4K sv=yes`，也可用 `sv=no` 排除已标记的谱面。
- 普通和放大[预览](../../src/Runtime/Play/PreviewScroll.cs)与实战共用 [ScrollView](../../src/Core/Play/ScrollView.cs)。[轨道绘制](../../game/pages/song_select/PreviewNotePainter.cs)为反向音符留出判定线下方的空间，跳转后从当前试听时间还原折返长条和叠键。CS 模式保持相同的判定线位置，忽略滚动组和缩放，关闭后恢复原谱变速。
- [试听播放器](../../game/pages/song_select/transport.gd)接收当前难度的[投影](../../game/bridge/PreviewProjection.cs)，恢复同一首歌的预览时一起重用，切歌或更改 Mod 时释放。带时间轴的谱面无需再复制一套音符时间数组。手动标记和[进度条](../../game/pages/song_select/chart_rail.gd)不参与位置计算。进度条显示区间内各组的倍率范围，有缩放时显示判定线附近的 `SV × SSF`，开启 CS 时隐藏曲线。

## 键型分析

选定谱面后按 F3 或打开谱面选项。**Ctrl+J** 直达[分段难度](training.md#分段难度)，轨道和双手数据共用时间轴。**Ctrl+G** 打开[个人目标](training.md#个人目标)，可按完成状态筛选并按目标倍率回到选曲。

[键型找谱、连打与全谱概览](training.md#选曲与长条)从谱面选项 F3 进入。搜索框可组合输入 `pattern=Jack bpm>=160`，也可以从个人键型表现行跳回选曲。

[进度条与区间练习](studio.md#区间练习)和[历史键型表现](studio.md#结算和个人数据)分别展示当前谱面和已保存成绩。选曲、星级与开局共用[已转谱的列](stars.md#计算和缓存)。

正式选曲时，左上角的[键型栏](../../game/pages/song_select/pattern.tscn)默认折叠，保留成绩和谱面预览。点有雷达缩略图的这一行，左侧展开[七轴雷达图](../../game/pages/song_select/pattern_radar.gd)，右侧按从顶部顺时针的顺序列出七项分数，粉色标出主键型。再点一次或按 Esc 收起。连续点击从当前进度反向，关闭动效时立即切换。

[键型栏](../../game/pages/song_select/pattern.gd)在当前选曲页记住手动收放状态。切歌、切难度、改变歌曲倍速或转谱 Mod 时，[试听组件](../../game/pages/song_select/transport.gd)通知面板清空旧分数，展开的面板原地等待新结果。只有音符估算时显示琴键图标，不能展开。没有七项评分时让出成绩和谱面预览区域，切回有评分的谱面会恢复先前的选择。仅调整音符流速不影响键型。独立预览的模拟曲目没有音符数据。

- [预览分析](../../src/Runtime/Play/PreviewAnalysis.cs)在后台使用转谱后的音符。[起键行](../../src/Core/Play/PatternRows.cs)合并同一时刻的同轨起键，跳过地雷、抬键、转盘和长条尾。LN 是长条头占全部有效起键的比例。固定倍速直接传给计算器，渐变速使用累计播放时间，自适应速度使用初始值。
- Windows 4K / 7K 优先用 [Etterna MinaCalc v515](../../native/minacalc/README.md)。[键型判别](../../src/Core/Play/ChartPattern.cs)取七项中最高的一项，次高项达到最高项的 90% 时并列显示。雷达图外圈和横条满格都对应当前谱面的最高单项分，跨谱比较请看右侧数值。顶栏可选 [Etterna MSD](stars.md#etterna-msd) 使用同一份 Overall 分数，也可单独搜索 `msd>=18`。切换算法不改变判定和计分。
- [段位估算](../../src/Core/Play/DanEstimate.cs)按当前谱面的难度找[最接近的参考段位](../../src/Core/Play/DanCourse.cs)，不读取个人成绩。普通长条不足 8 个或长条占比低于 20% 时，LN 显示「—」。单一键型、短谱和相邻段位的结果可能偏差较大。
  - 4K Reform 用起键 MSD 对照 [1st Pack](https://osu.ppy.sh/beatmapsets/1079991) 和 [2nd Pack](https://osu.ppy.sh/beatmapsets/1079998) 的整套谱。LN 用包含松键的 [Sunny 星数](stars.md) 加上 MSD / 16，对照 4K LN Dan Courses v2 的整套谱和分曲，含 [Extra](https://osu.ppy.sh/beatmapsets/891164) 与 [Final](https://osu.ppy.sh/beatmapsets/1116467)。选择其他星数算法时，后台单独计算所需的 Sunny 值。缺 MSD 时不估 4K 段位，Sunny 不可用时省略 LN。
  - [7K Regular / LN](../../src/Core/Play/SevenKeyDan.cs)按七轨音符计算[本地 osu!mania 星数](../../src/Core/Play/ManiaStars.cs)，含中键，跳过转盘。Regular 仅计起键，LN 计入长条重叠和松键间隔。两项均跟随转谱与歌曲倍速，独立于显示星数。5K BMS 映射到七轨也不参与。
  - 7K 对照 Jinjin 整套段位谱的原速公开星数，涵盖 Regular [I](https://osu.ppy.sh/beatmapsets/450069)、[II](https://osu.ppy.sh/beatmapsets/451788)、[III](https://osu.ppy.sh/beatmapsets/930218)，LN [I](https://osu.ppy.sh/beatmapsets/450649)、[II](https://osu.ppy.sh/beatmapsets/895138)、[III](https://osu.ppy.sh/beatmapsets/1220647) 和 [Stellium](https://osu.ppy.sh/beatmapsets/1061136)。Regular 3 段与 4 段的参考星数约为 5.32 和 5.31，合并显示「3–4」。
- [键型名称](../../game/bridge/SongPreview.cs)沿用 MinaCalc 名称。7K 的 Jumpstream 和 Handstream 分别对应 Chordstream 和 Bracketing。[中键](../../native/minacalc/README.md#7k-中键)按两手负担分配，按七轨计算 MSD，雷达图与键型筛选共用分数。移动端、其他键数、缺少原生库或计算器无法评分时按起键宽度、连打和节奏变化估算。此时 7K 的[段位栏](../../game/pages/song_select/pattern_dans.tscn)直接显示在折叠栏内。少于八行或特征不足的谱面不显示推断。
- Windows 运行 `./scripts/build-minacalc.ps1` 后，`dotnet run --project tests/Play -- --patterns --native` 对照[旧版基准谱和短谱](../../tests/Play/PatternChecks.cs)，检查[段位、调速和去长条](../../tests/Play/DanChecks.cs)。不带 `--native` 可独立验证全轨估算。构建游戏后，在临时 PowerShell 7 窗口设置 `$env:APPDATA = $env:NEKO_ISOLATED_PATTERN = [System.IO.Directory]::CreateTempSubdirectory().FullName`，运行 `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/pattern.gd` 做[内置谱切换、调速和收放短测](../../tests/SongSelect/pattern.gd)。

## 收藏夹

普通曲库、目录和[压缩包](charts.md)打开后直接列出歌曲，点歌展开难度。Tab 不切换列表。顶栏「收藏夹」只列出有匹配难度的本地收藏夹和[导入收藏夹](../../src/Library/Selection/SongPacks.cs)。本地收藏夹可新建、重命名、删除，也可添加或移出当前难度。导入的 osu! 收藏夹只读。搜索可匹配收藏夹名和曲目，也能组合格式、键数和星级筛选。

打开 stable 安装目录、Songs 或 lazer 数据目录、client.realm 可读取 osu! 收藏夹。直接打开 collection.db 时进入收藏夹列表。只展示能匹配到的可玩难度，按首次出现的歌曲顺序合并重复项。按 Alt+F 收藏的歌曲保存在本机的「我的收藏」。

[左侧列表](../../game/pages/song_select/pack_summary.gd)复用五行，滚轮逐首滚动，底部箭头翻页。展开后点顶栏收藏夹名或在清空搜索后按 Esc 返回收藏夹列表。再按 Esc 恢复原搜索、键数和难度。没有可用收藏夹时可点「返回选曲」。

## 组件与数据

[选曲页](../../game/pages/song_select/song_select.gd)组合控件并转发开局和导航意图。修改具体行为时按以下入口定位。

| 任务 | 状态与入口 |
| --- | --- |
| 首页 PLAY | [Windows 入口](../../game/app/windows.gd)在首页首帧前创建并停用[游玩页](../../game/pages/play/play.gd)。进入时复用控件并同步设置，返回时停用输入和刷新。[曲库缓存](library.md#打开和更新)单独计时释放。 |
| 打开来源、筛选和回放 | [文件选择框](../../game/pages/song_select/source_dialog.gd)配置格式和目录模式。[曲库请求](../../game/pages/song_select/catalog_browser.gd)轮询扫描进度，准备更新时短暂加快轮询。连续输入时取消过期请求，停止输入 30 ms 后提交[查询](library.md#索引与查询)。从回放启动或扫描中拖入回放时，等曲库核对和列表筛选完成后再转发最近一批。[回放同步](../../game/pages/song_select/replays/sync.gd)负责发现、取消和单文件点播。 |
| 切换列表和收藏夹 | [导航](../../game/pages/song_select/navigation.gd)保存各层的搜索、键数和返回位置，歌曲列表共用排序方式。[随机历史](../../game/pages/song_select/shuffle.gd)记录最近 50 次跳转，换列表时清空。 |
| 拖动选曲 | [拖动手势](../../game/pages/song_select/carousel_drag.gd)跟踪按下位置和触点，鼠标移动必须仍按住左键。只有触屏保留松手滑动。列表失焦、隐藏或停止接收输入时取消手势。 |
| 滚动与动效 | [自由滚动](../../game/pages/song_select/carousel_scroll.gd)让整列共用一个位置。滚轮按输入幅度移动，反向时取消原方向余速，拖动按实际行距换算。只有可见窗口换行时才重绑[歌曲卡片](../../game/pages/song_select/song_card.gd)。点选和键盘切歌用[位移动画](../../game/pages/song_select/card_motion.gd)。[难度条](../../game/pages/song_select/level_meter.gdshader)独立显示。排序时复用等高的[成绩行](../../game/pages/song_select/score_row.tscn)，[底图着色器](../../game/pages/song_select/score_surface.gdshader)负责斜切、评级色和悬停反馈。 |
| 试听动效 | [播放器](../../game/pages/song_select/transport.gd)按画面帧读取试听位置，驱动谱面预览和卡片节拍。暂停、隐藏、关闭动效或启用[失焦暂停](play.md#失焦与后台运行)后切窗时停止逐帧采样。播放状态按原有 30 Hz 轮询，[波形](../../game/pages/home/waveform.gd)只在进度跨过波形柱或内容、交互发生变化时重绘。 |
| 更新界面 | [工具栏](../../game/pages/song_select/bars.gd)管理按钮和提示。[曲绘](../../game/pages/song_select/artwork.gd)选择封面、内置波形和全图模式。[详情](../../game/pages/song_select/details.gd)转发成绩区操作。 |
| [选曲顶栏](../../game/pages/song_select/header.tscn) | [顶栏](../../game/pages/song_select/header.gd)左侧依次为全部曲目、我的收藏、最近玩过和收藏夹，常驻[图标](../../game/pages/song_select/header_tabs.svg)，悬停显示名称。[标签按钮](../../game/pages/song_select/header_button.gd)沿斜边划分点击范围。文件夹与下载入口紧随其后，[来源菜单](../../game/pages/song_select/popovers.gd)跟随打开按钮。 |
| [选曲筛选栏](../../game/pages/song_select/search_strip.tscn) | [搜索框](../../game/pages/song_select/search_strip.gd)内显示结果数，右侧省略号打开谱面选项。中间是[星级滑杆](../../game/pages/song_select/star_range.tscn)、转盘和键数菜单，下排为排序、分组和格式。[筛选按钮](../../game/pages/song_select/filter_button.gd)标出当前值，[下拉菜单](../../game/pages/song_select/filter_menu.gd)跟随按钮，方向键选择，Enter 确定，Esc 收起。浏览分组和收藏夹列表时隐藏排序和谱面选项，扩大搜索框。 |
| [选曲底栏](../../game/pages/song_select/footer.tscn) | 左侧为返回、模组、倍速、判定和皮肤，中间为随机切歌和试听。[布局脚本](../../game/pages/song_select/footer.gd)按可用宽度调整波形，模组缩写放不下时显示剩余数量。[底栏按钮](../../game/pages/song_select/footer_button.gd)按斜边划分点击区域，使用[调节图标](../../game/pages/song_select/footer_icons.svg)和[皮肤图标](../../game/pages/play/pause/jersey.svg)。右侧的 [PLAY / OPEN](../../game/pages/song_select/launch_button.gd) 使用首页字体和[双色箭头](../../game/pages/song_select/launch.svg)，在按钮上方显示快捷键提示。 |
| 歌曲和难度排版 | [卡片封面](../../game/pages/song_select/jacket.gdshader)在左侧等比裁切，缺图时显示按歌名配色的[黑胶唱片](../../game/pages/song_select/record.svg)。[难度行](../../game/pages/song_select/level_card.gd)与歌曲标题对齐，末行收圆角。Windows 2K 与 1366×768 独立样例已检查，移动端新布局待验证。 |

1. [游玩页](../../game/pages/play/play.gd)连接 [SongSelect](../../game/pages/song_select/song_select.gd)、曲库、试听、Mod 和开局。[SongCatalog](../../game/bridge/SongCatalog.cs)异步[挂载多来源](library.md#正式选曲)、接收文件变动，通过 [SongIndex](../../src/Library/Selection/SongIndex.cs)按曲组查询。搜索保留仍可见的当前难度。替换曲库时取消旧查询并清空旧索引。
2. [歌曲列表](../../game/pages/song_select/carousel.gd)复用九张歌曲卡，含上下各一张滚动缓冲。[难度列表](../../game/pages/song_select/difficulty_window.gd)在当前歌名卡与下一张卡之间展开，每屏最多五行，另留五行复用滑出中的难度。切换可见难度保留行位置、相邻歌曲与当前星数请求。跨出窗口才滚动，连续输入或反向时从当前显示位置继续。[SongCovers](../../game/bridge/SongCovers.cs)并行解码最多两张图，保留 24 张缩略图和 2 张背景的缓存。曲绘读取支持普通文件和曲包内 PNG、JPEG、WebP，体积与尺寸上限见 [SongArtwork](../../src/Library/Selection/SongArtwork.cs)。[背景](../../game/pages/song_select/wallpaper.gd)只接受当前谱面的加载结果，缺图时回退到皮肤或默认背景。两张图还在混合时，快速完成当前过渡，只接上最后选中的曲绘。
3. [底栏播放器](../../game/pages/song_select/transport.gd)在选择稳定后请求 [SongPreview](../../game/bridge/SongPreview.cs)。[PreviewSession](../../src/Runtime/Audio/PreviewSession.cs)串行交接共用音频设备和[临时音轨](../../src/Library/TrackFiles.cs)，切换同一音轨的难度时可保留位置。开局或进入编辑器先等试听停止。进入选曲时由试听队列异步停止首页曲目。返回[首页](ui.md#首页音乐)时由 `TakeForHome` 交还同一条流，保持播放位置。内置曲目使用已有波形，外部曲目使用[音符密度](../../src/Runtime/Play/ChartPreview.cs)。没有成绩时，[预览控件](../../game/pages/song_select/keys.gd)负责放大和收起，[轨道](../../game/pages/song_select/preview_lanes.gd)跟随试听时钟显示该难度的音符，不产生判定。[预览轨道](../../game/pages/song_select/preview_lanes.gd)与实战共用[基础流速和歌曲倍速换算](play.md#流速)，缩放保持相同的下落时长。预览跟随[谱面变速](#sv-标记)，不加载玩家皮肤，也不应用挡板和投皮截尾。
4. [PlayBridge](../../game/bridge/PlayBridge.cs)在实际开局时更新最近游玩，在正常通过并结算后追加成绩。练习、观看回放、自动演奏、失败和中途退出不计入。[SongHistory](../../src/Library/Selection/SongHistory.cs)把收藏和最近 500 个曲组保存在 `user://song-select/shelves.json`，成绩按谱面内容摘要和难度编号写入 `scores.jsonl`。[成绩区](../../game/pages/song_select/scores.gd)每屏最多八条，记录包含分数、准确率、最大连击、时间、完整 Mod 参数、判定规则、时长、难度和回放编号。当前仅展示本机游戏成绩。

[谱面详情](../../src/Library/Selection/RecentChartDetails.cs)在索引可用时先显示摘要。相邻切换间隔小于 100 ms 时，等 55 ms 再读取尚未校验的原谱，新选择会取消旧请求。选曲和全图共用最多 16 张已校验谱面的详情，换库或离开选曲时清空。[可见星级](../../src/Library/Selection/SongStars.cs)只为尚未计算的难度安排刷新批次。

## 快速验证

- `godot --headless --path game --audio-driver Dummy --fixed-fps 60 --script ../tests/SongSelect/pointer_shortcuts.gd` 运行[选曲鼠标短测](../../tests/SongSelect/pointer_shortcuts.gd)。Windows 2560×1440 已用模拟输入检查右键定位和菜单、撤回随机、清空 Mod、临时看图、失焦取消和 Ctrl 点击开局意图。未连接真实音频或移动设备。
- 在独立 PowerShell 7 窗口设置 `$env:APPDATA = $env:NEKO_ISOLATED_LIBRARY = [System.IO.Directory]::CreateTempSubdirectory().FullName`，运行 `godot --path game --audio-driver Dummy --resolution 2560x1440 --script ../tests/SongSelect/chart_stats.gd`。Windows 2K 已用[谱面参数样例](../../tests/SongSelect/chart_stats.gd)检查六种格式、切换难度和长难度名。移动端待测。
- `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/key_preview.gd` 运行[谱面预览短测](../../tests/SongSelect/key_preview.gd)，检查跳转、点击放大与收起、Esc、切换难度、轨道占用高度和关闭动效后的空状态。Windows 2K 已用内置谱静音试听检查 4K 和 7K 预览，以及换肤、调整挡板和投皮后预览画面保持不变。移动端真机待测。
- Windows 用临时 `APPDATA`、`LOCALAPPDATA` 和 `NEKO_ISOLATED_ROUND=1`，将上条命令的脚本换成 [sv.gd](../../tests/SongSelect/sv.gd)。用两张临时 Quaver 难度验证自动标记、手动覆盖、筛选联动和变速预览。已在 2560×1440 静音窗口验证，未连接真实音频设备。
- 同样的隔离环境下，运行 `godot --path game --audio-driver Dummy --resolution 2560x1440 --script ../tests/SongSelect/sv_preview.gd`。[7K 预览实窗短测](../../tests/SongSelect/sv_preview.gd)通过正式播放器和 Windows 共享输出播放静音 WAV，检查暂停跳转、放大、反向拖回与开关 CS 时的音符像素位置。无窗口模式会跳过像素检查。
- `godot --headless --path game --audio-driver Dummy --fixed-fps 160 --script ../tests/SongSelect/carousel_scroll.gd` 运行[自由滚动短测](../../tests/SongSelect/carousel_scroll.gd)。Windows 2K 离线样例用模拟输入检查了滚轮反向、卡片间距、小幅滚动、跨行拖动和手动收放。五行难度窗口另检查了滚动后原位点选、计数器跟随和滚出屏幕后返回。真实大曲库和移动端触控待验。
- 同一命令换用 [motion.gd](../../tests/SongSelect/motion.gd) 检查切歌反向、卡片回收、试听跳转、暂停、失焦和关闭动效。
- 同一命令换用 [rapid_selection.gd](../../tests/SongSelect/rapid_selection.gd) 检查快速切歌、难度区边界和连续换背景。Windows 2K 独立样例已检查切歌中间帧。Ryzen 9 9950X3D、Godot 4.6.3 .NET 调试环境下，Blue Signal 三个难度连续切换 48 次，歌曲行读取从 240 次降到 0 次，难度读取从 192 次降到 48 次，星数请求从 48 次降到 0 次。脚本输出的 P95 / P99 只计同步切换耗时。另用 [difficulty_window.gd](../../tests/SongSelect/difficulty_window.gd) 检查八难度谱包连续跨行和反向。
- [真实曲库短测](../../tests/SongSelect/library_motion.gd)使用独立的临时 `APPDATA` 和同路径的 `NEKO_ISOLATED_LIBRARY`。先复制原配置下的 `Godot/app_userdata/YOKKO Neko/song-select` 索引、挂载配置与记录到临时配置同一位置，再运行 `godot --path game --audio-driver Dummy --windowed --resolution 2560x1440 --script ../tests/SongSelect/library_motion.gd`。保留窗口焦点。使用正式页面、原曲库文件、静音试听和方向键事件，统计主循环帧间隔。
- Windows Debug、Godot 4.6.3 .NET、9950X3D、RTX 5070 Ti、2560×1440、159.975 Hz，三个来源共 10,535 首、34,696 张谱。从 FORViDDEN ENERZY 开始每 8 帧切歌，18 次向右、6 次反向，192 帧 P95 / P99 / 最大值由 7.46 / 31.70 / 56.71 ms 降至 6.48 / 12.89 / 14.91 ms。Fractured Heaven 十难度每 5 帧切换，往返 36 次，180 帧为 6.45 / 7.00 / 7.05 ms。另测每 25 帧切歌，225 帧中仍有一帧 21.32 ms。未测显示器端到端延迟、真机触控或长期运行。
- 同机同库用[静音连切脚本](../../tests/SongSelect/library_motion.gd)复测，进入选曲到列表可操作约 651 ms。每 25 帧和 42 帧切歌各触发 9 次试听，帧间隔 P95 / P99 / 最大值分别为 6.82 / 9.03 / 11.09 ms 和 7.02 / 10.86 / 36.57 ms。后者 378 帧中有 2 帧超过 12.5 ms，带诊断的同类短测记录到约 31 ms 的托管回收暂停。每 8 帧切歌和每 5 帧切难度的最大值分别为 17.97 和 7.11 ms。这里只检查了输入、试听触发与最终播放状态，未验听。
- 后续在同机同库上复测。[试听](../../game/bridge/SongPreview.cs)仍在选中 130 ms 后触发，连续换音轨间隔小于 450 ms 时，谱面和键型分析最早在本次试听请求后 220 ms 启动，换歌可取消等待。同音轨切难度沿用原时机。[长标题](../../game/pages/song_select/details.gd)使用同一字号的字形，按可用宽度缩放。两组各 9 次试听均触发，25 帧组 P95 / P99 / 最大值为 6.60 / 7.88 / 8.23 ms，42 帧组为 6.59 / 7.15 / 7.79 ms。每 8 帧快速切歌的首帧仍有 16.19 ms。只统计前台有效分段，失焦限帧的样本不纳入对比。另一次运行验证停下后预览和最后选择一致。
- `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/preview_controls.gd` 运行[试听操作短测](../../tests/SongSelect/preview_controls.gd)。模拟加载和跳转期间连续按空格、反复拖动，检查[进度条](../../game/pages/song_select/chart_rail.gd)切歌、失焦、区间选择和触点释放，以及预览密度图的分段读数、拖动看谱和松开定位。Windows 已通过模拟输入，真实音频设备和移动端触控待验证。
- Windows PowerShell 7 下设置 `$env:APPDATA = $env:NEKO_ISOLATED_LIBRARY = [System.IO.Directory]::CreateTempSubdirectory().FullName`，将上条命令的脚本换为 [difficulty_window.gd](../../tests/SongSelect/difficulty_window.gd)。Windows 2K 已用八难度临时谱集验证原位连点、连续跨行、反向滚动和关闭动效。移动端真机待测。
- Windows Debug、Godot 4.6.3 .NET GL Compatibility、RTX 5070 Ti、2560×1440、159.975 Hz 垂直同步。在九首歌的离线预览中预热后，每 10 帧切换一次，各采 160 个主循环帧。滚轮切歌、方向键切歌、切换难度的帧间隔 P95 / P99 分别为 6.47 / 6.80、6.63 / 6.80、6.55 / 6.81 ms。模拟 4K 键型试听为 6.60 / 6.87 ms。另在无窗口固定 160 FPS 的 320 帧连续切难度对照中，难度行重绘从 518 次降至 71 次。未计入大曲库读图、真机触控或显示器呈现延迟。
- Windows 下用 `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/carousel_input.gd` 检查[悬停、漏松键、失焦、滚动与点击、模拟触摸](../../tests/SongSelect/carousel_input.gd)，覆盖单难度歌曲、筛选后只剩一首歌和收藏夹滚动中松键。在独立 PowerShell 7 窗口设置 `$env:APPDATA = $env:NEKO_ISOLATED_SETTINGS = [System.IO.Directory]::CreateTempSubdirectory().FullName`，将脚本换成 [settings.gd](../../tests/SongSelect/settings.gd) 检查正式入口、Ctrl+O、齿轮、改键和回到原难度。[独立预览](../../game/dev/song_settings.gd)只在内存中修改偏好。移动端真机待测。
- Windows 上先构建游戏托管程序集。在独立 PowerShell 7 窗口执行 `$env:APPDATA = $env:NEKO_ISOLATED_LIBRARY = [System.IO.Directory]::CreateTempSubdirectory().FullName`，再运行 `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/library.gd`。[曲库页面短测](../../tests/SongSelect/library.gd)使用真实 C# 桥接，检查监听状态、来源统计、连续输入、重开、后台核对、手动重扫和新增歌曲后保留难度。运行完关闭该窗口即可还原环境变量。
- 在能找到两种客户端的 Windows 上，用全新临时配置给上述 Godot 命令追加 `-- --osu`，只读测量自动发现、点击「全部挂载」到首行可选及后续批次到达。该模式只测打开阶段，不等待全库扫描。
- `godot --headless --path game --script ../tests/SongSelect/catalog_browser.gd` 运行[异步选曲短测](../../tests/SongSelect/catalog_browser.gd)，覆盖启动时打开回放、搜索期间替换回放和空列表。
- `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/selection_intent.gd` 运行[选曲误触短测](../../tests/SongSelect/selection_intent.gd)，检查按住时切难度、滚动成绩和收藏夹、重复确认筛选项、搜索中确认与取消、空结果换组和逐层返回。
- `dotnet run --project tests/Play -- --selection` 运行[数据和试听短测](../../tests/Play/SelectionChecks.cs)及[目录、stable 收藏夹、ZIP 内 OSZ 读图和开局测试](../../tests/Play/PackChecks.cs)。`dotnet run --project tests/Scan` 包含 [lazer 临时库与收藏夹](../../tests/Scan/LazerFixture.cs)。
- `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/filters.gd` 运行[筛选栏短测](../../tests/SongSelect/filters.gd)，检查菜单切换、键盘选项、鼠标和模拟触摸拖动星级、单独重置、键数与格式组合筛选、收藏夹返回。Windows 已检查 2560×1440 中文和 1366×768 英文样例，移动端触控待验证。
- `godot --headless --path game --script ../tests/SongSelect/page.gd` 运行[页面短测](../../tests/SongSelect/page.gd)，覆盖切歌、难度收放、成绩排序和个人最佳、收藏夹筛选与翻页、选曲与返回、随机撤销、空列表恢复、全图模式和倍速面板。Windows 2560×1440 中文和 1366×768 英文已检查[成绩行](../../game/pages/song_select/score_row.gd)样例，移动端真机待测。
- [快捷调节短测](../../tests/SongSelect/adjustment.gd)用上述命令换成 `adjustment.gd`，检查[滑杆](../../game/pages/song_select/adjustment.tscn)的拖动、输入、撤销和复位。[选曲预览](../../game/dev/song_select_preview.tscn)和正式选曲共用[设置绑定](../../game/app/play_options.gd)。拖动时预览数值，松手才应用倍速或 OD，独立预览不保存配置。
- Windows x64 Debug 已验证 2K 样例、内置谱、外部 lazer 谱集、stable 样本收藏夹、ZIP 内 OSZ 双击开局和返回、试听控制及单音符静音短局结算回写。Windows x64 独立包另用隔离的单音符 4K 谱验证选曲、开局、满分和回放写入。Android 模拟器已验证 7K 触控选择和返回。听感及真机多指待测。
