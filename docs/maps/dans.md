# 段位模式

[项目地图](../../MAP.md) · [普通选曲](song-select.md) · [游玩与结算](play.md) · [判定](judgement.md) · [曲库](library.md)

## 入口与操作

从选曲页点奖杯或按 **Alt+D**。进入时优先选中当前谱面对应的段位。选曲页原来的搜索、筛选、选中曲和 Mod 留在原处。普通谱面的段位估算不会让它进入段位列表。

- 点击[顶栏](../../game/pages/dan/header.tscn)左端的奖杯和“段位模式”返回选曲。相邻的[ALL、4K、7K 和 BMS](../../game/pages/dan/key_tab.gd)用下划线标记当前筛选。右侧[下载](../../game/pages/dan/pack_toggle.gd)显示当前筛选下可下载的条目数，还可导入段位、切换皮肤和选择[系列](../../game/pages/dan/series_field.gd)，默认显示“全部系列”。[顶栏脚本](../../game/pages/dan/header.gd)保留当前键数与系列，搜索词由右侧段位列表保留。
- 点系列菜单左侧的 **皮肤** 打开[选曲换肤面板](skins.md#选曲时切换皮肤)。列表跟随当前分曲的键数和转盘布局。应用或取消后保留选段、分曲和筛选。没有选中本地分曲时沿用设置页上次浏览的键数。
- 用 **Ctrl+F** 搜段位名、版本或单曲名。滚轮、上下拖动和底部翻页箭头只浏览列表，当前段位、背景和试听保持不变。点击卡片或用上下键选段，**Page Up / Page Down** 按页选段。
- 左侧[曲目顺序](../../game/pages/dan/track_list.gd)默认选中顶部的“完整段位”，试听第一曲。单击或用左右键切换选项，按 **Enter** 或点右下角“游玩”开始。选“完整段位”从头挑战，选单曲只练这一首，退出时仍选中刚练的曲目。双击可直接开打。[滚轮和拖动](../../game/pages/dan/track_scroll.gd)只浏览，不切换试听。
- 两侧共用普通选曲的[星数算法](stars.md)和实底徽标。右侧[段位卡片](../../game/pages/dan/course_card.tscn)显示完整谱面的评级。由多张独立谱组成的段位用 **AVG** 标明本地各曲的算术平均值。[列表评级](../../game/bridge/DanPageRatings.cs)只加载当前窗口和缓冲行，切换 Mod 只改变当前段位。
- 左侧每首曲名下方显示[分曲评级](../../src/Library/Dans/DanRatings.cs)，跟随本段实际启用的 Mod。独立谱复用选曲评级，连续谱按各曲的音符区间分别计算。整谱星数和成绩不受影响。
- [曲目行](../../game/pages/dan/track.gd)在波形左侧显示本机单曲最佳准确率，无记录时留空。连续谱在有效挑战中逐曲达标或完成达标的单曲练习后显示 **PASS**。逐曲制以正式单曲通过为准，BMS 以正式挑战中该曲结束时通过血量检查为准。单曲标记不改变整段进度。
- Celestial 等逐曲制段位只列单曲，按 **Enter** 或点“游玩”挑战所选歌曲，也可以点行内奖杯。双击曲目、按 **Shift+Enter** 或点底栏“单曲练习”进入练习。练习不计入过段。
- 顶栏和底栏与选曲共用[按钮和字体](../../game/pages/song_select/bar_button.gd)。[底栏](../../game/pages/dan/mod_strip.gd)只提供该段允许的 Mod，显示当前倍率，右侧保留练习和[游玩](../../game/pages/song_select/bar_launch.gd)入口。支持加速时，反复点击同一个按钮按 **关闭 → DT → NC → 关闭** 循环。未高亮的 DT 表示关闭。返回按钮或 **Esc** 回普通选曲。搜索框有焦点时第一次 Esc 只退焦。
- [浏览页](../../game/pages/dan/browser.tscn)组合[选择列表](../../game/pages/dan/course_list.gd)、[分曲详情](../../game/pages/dan/detail.gd)和[曲绘](../../game/pages/dan/artwork.gd)。[段位卡片列表](../../game/pages/dan/course_rows.gd)与普通选曲共用[滚动逻辑](../../game/components/row_scroll.gd)，显示七行并在上下各缓冲一张卡片。滚动时只更新可见段位和缩略图，选中段位后才读取分曲详情。
- [段位试听](../../game/pages/dan/audition.gd)在选段和切曲后通过 [DanBridge](../../game/bridge/DanBridge.cs) 复用[选曲播放器](../../game/bridge/SongPreview.cs)，跟随段位允许的变速。连续谱从当前曲首个物件开始，独立谱优先使用谱面试听点。到曲尾按音频时钟循环，无匹配时停止，开局前等待设备释放。

## 下载段位图

系列菜单合并本地段位和[内置目录](../../src/Core/Dans/DanPacks.cs)，随 4K / 7K 切换。目录收录 19 个系列、81 个 osu!mania 谱包，仅含元数据。浏览时无需联网，未安装的谱面不计入可挑战段位。自制段位和没有对应下载包的系列仍可从本地导入。

- 点顶栏 **下载** 打开[下载目录](../../game/pages/dan/packs.tscn)。当前筛选没有本地段位且有可下载条目时会自动打开。右侧点卡片，左侧显示[包内难度](../../game/pages/dan/pack_detail.gd)或 BMS 逐曲状态。点 **下载** 或 **补齐** 才会入队。有本地段位时再点 **下载** 或按 Esc 可切回挑战列表。
- 键数、系列和搜索词同时作用于本地与下载目录。可按系列、段位、曲名或谱包编号搜索。下载页还可筛选 **可直接下载**、**已部分收集**、**需手动补齐**。部分收集可与另两种状态重叠。选定系列，清空搜索并恢复 **全部状态** 后，缺少多包时可点 **补齐系列**。
- [缺图检查](../../src/Library/Dans/DanPackCatalog.cs)对照当前曲库能识别的段位和难度编号。只装了一部分的包显示已装数量。Jinjin 的 [Stellium](https://osu.ppy.sh/beatmapsets/1061136) 在 Regular 和 LN 下分别检查，共用一次传输。Celestial 分成 35 包，每包按实际需要的曲数检查。
- [下载列表](../../game/pages/dan/pack_rows.gd)与本地列表共用[滚动窗口](../../game/pages/dan/card_window.gd)，连续滚动，无需翻页。七行可见，另复用两张缓冲卡。支持滚轮、拖动、右侧滚动条、方向键、Page Up / Down 和 Home / End。切换筛选时回到首条。
- [卡片](../../game/pages/dan/pack_row.gd)用彩色标记显示已收集数和总数，右侧[图标](../../game/pages/dan/pack_action.gd)用于下载或查看来源，也会显示队列状态。离线目录不含封面，[系列插画](../../game/pages/dan/artwork.gd)取自内置素材，选中时同步切换背景。
- 左侧[谱包详情](../../game/pages/dan/pack_detail.gd)和 [BMS 曲目](../../game/pages/dan/bms_songs.gd)共用[标题与收集状态](../../game/pages/dan/pack_heading.gd)和[曲目条](../../game/pages/dan/pack_track.gd)。底栏左边筛选状态，右边下载选中项。BMS 仍可逐曲补齐、访问作品页或导入手动文件。
- [下载入口](../../game/app/ChartDownloader.cs)沿用[下载页的镜像偏好、队列与校验](downloads.md)。传输单位为整包。底栏可看进度、取消或重试。下载中返回会打开队列。任务结束后，曲库合并已登记的来源和下载目录，重建段位列表，保留段位键数、系列与搜索条件。普通选曲的活动来源会切到全部来源。
- [曲包存储](../../src/Library/Selection/DownloadedCharts.cs)检查所列各难度与音频成员。已有完整包直接登记。旧包缺难度时保留旧文件，完整新版另存。镜像缺图、谱包改版或没有可辨分曲边界都可能影响可用性。

## 拖入段位

**Alt+D → 导入段位** 可选文件夹、多选谱面和曲包。也能直接拖到段位页，任何键数和系列都能接收。支持 [RAR、7z、ZIP、OSZ、MCZ、QP、SMZIP 与各类单谱](charts.md)。扫描时再拖入的文件会排队，已挂载的曲库一起参与识别。[导入菜单](../../game/pages/dan/course_import.gd)也能重新识别已有曲库。曲库保存原路径，保留原文件。最多登记 32 个来源，大批曲包可以只拖上层文件夹。

[分卷与加密包](library.md#分卷与加密包)适用于所有段位系列。各卷放在同一文件夹，保留原有编号，拖入任意一卷即可。遇到加密包时输入密码并回车，输错可以重试，取消只跳过当前包。

[识别结果](../../src/Library/Dans/DanImportSnapshot.cs)按谱面内容与分曲顺序比较导入前后的段位。4K 和 7K 使用已有[段位规则](../../src/Library/Dans/DanRecognition.cs)，BMS 使用[课程表与采样检查](../../src/Library/Dans/Bms/BmsGradeCatalog.cs)。新段位被当前筛选挡住时会自动切换到能显示它的列表。普通单曲可以加入曲库，只有符合段位规则的谱面才会显示为段位。压缩包读取和限制见[拖拽导入](library.md#拖拽导入)。

## BMS 段位

**Alt+D → BMS** 只列 BMS 课程。打开下载目录后，右侧列出缺谱段位，点段位名可在左侧看[逐曲详情](../../game/pages/dan/bms_songs.gd)，可按曲补齐或从作品页查看来源。点 **补齐** 后，已齐的段位出现在右侧，选中“完整段位”后点 **游玩**。没装齐时保留已入库的曲目。

- [内置曲序](../../src/Library/Dans/Bms/Grades.json)共 18 个系列、189 段，每段 4 曲。154 段单盘、35 段双盘。YOKKO SP 01–06 由项目编排。早期段位、LR2IR 2009、GENOSIDE 2012 和 2018 单盘来自[通常表](https://miraiscarlet.github.io/bms/table/genocide_normal/header_normal.json)和[发狂表](https://miraiscarlet.github.io/bms/table/genocide_insane/header_insane.json)，另含[第二通常表](https://rattoto10.github.io/second_table/header.json)的 2015、2018 和 NEW GENERATION 通常段位，以及 [NEW GENERATION 发狂](https://rattoto10.github.io/second_table/insane_header.json)。2007 只收录表内的发狂十段和皆传。
- [Satellite v2、Stella v4 和 DP Satellite](https://stellabms.xyz/skill-simulator)各 13 段。曲序和谱面编号取自[难度表镜像](https://zris.work/bmstable.htm)的 [sl](https://zris.work/bmstable/satellite/header.json)、[st](https://zris.work/bmstable/stella/header.json)、[DPsl](https://zris.work/bmstable/dp_satellite/header.json)。GENOSIDE 2018 双盘的[通常](https://zris.work/bmstable/dp_normal/header.json)和[发狂](https://zris.work/bmstable/dp_insane/header.json)按各曲 SHA-256 核对。按谱面摘要结合 [BMS SEARCH](https://bmssearch.net/) 和 [Mocha-Repository](https://mocha-repository.info/) 补全元数据，仓库不含这些作品的谱面和音乐。
- [搜索与本地识别](../../src/Library/Dans/Bms/BmsGradeCatalog.cs)支持「发狂初段」「發狂皆傳」「GENOCIDE 2018 10段」「DPsl1」和谱面摘要前缀。按指定谱面摘要匹配，只解析命中的候选。每曲都需有可用音符及可读采样。Alt+O 导入的[本地难度表](song-select.md#bms-难度表)可额外提供段位，[曲序解析](../../src/Import/Tables/TableCourses.cs)也读取 charts 数组和副标题，不使用本地表提供的网址。osu!mania 的 BMS Overjoy 仍归属 osu!mania 谱包。
- 标有「手动导入」的曲目也可打开[导入菜单](../../game/pages/dan/course_import.gd)，有下载地址的曲目同样能从顶栏导入或直接拖入。
- [导入前后对比](../../src/Library/Dans/Bms/BmsImportSnapshot.cs)覆盖内置与本地段位，显示进度变化和新可挑战的段数。优先回到正在查看的段位，缺谱时保留分曲清单。谱面摘要命中但采样不齐会单独标记。单独的差分可[匹配本体采样](../../src/Library/BmsSampleBank.cs)，优先用本目录，缺失时检查已入库的同作者、同曲名谱面所在目录或 ZIP，曲名可去掉末尾的括号难度。只接受唯一能提供全部引用采样的来源。超过 16 个候选目录、作者未知或存在歧义时，请将差分放进本体目录再识别。
- [补齐](../../game/bridge/DanDownloadShelf.cs)按作品合并缺少的难度，逐一校验。YOKKO SP 全系列的 24 张谱面合为 12 个作品。整批能放入队列时才提供补齐系列。点击下载才[查询作者的下载地址](../../platform/online/Downloads/BmsGradeDownloads.cs)。跳过标为「差分页」和「手动导入」的谱面。在线补齐与手动导入共用段位谱面和采样校验。
- GENOSIDE 详情点 **整包来源**，可打开 [2018](https://nekokan.dyndns.info/~lobsak/genocide/grade.html) 或 [2012](https://nekokan.dyndns.info/~lobsak/genoside/) 发布页。注意同时查看 Append，部分 2018 曲目还需要前一期曲包。部分系列有[逐段索引](https://srdbms.otodo.net/)或 **段位来源**。从发布页取得曲包后，可直接拖到段位页。
- [逐曲来源菜单](../../game/pages/dan/bms_links.gd)覆盖 720 张不同谱面，350 张关联 Manbow 活动页，302 张可复制难度表或存档中的本体链接。328 张标为独立差分，其中 321 张可复制差分链接。缺少作品编号或需要差分时，还可按 MD5 查看 Mocha-Repository 和 [LR2DB](https://lr2db.congenial-spirits.com/)。旧站地址只复制，页面和文件可能已失效，来源数不代表成功下载数。[下载请求](../../platform/online/Downloads/ChartHttp.cs)排除已跳转至博彩站的旧域名 csport.me。
- 正式挑战固定从第一曲开始，手动搓盘，逐曲使用谱面的 BMS 判定设置。每曲结束后[自动接续](../../src/Library/Dans/DanProgress.cs)并[继承血量及已完成曲目的成绩](../../src/Core/Dans/BmsCourseRun.cs)。[段位血条](../../src/Core/Dans/BmsGradeGauge.cs)参照 beatoraja 的 [CLASS_LR2](https://github.com/exch-bms2/beatoraja/blob/master/src/bms/player/beatoraja/play/GaugeProperty.java)，起始 100%，30% 及以下减轻扣血。归零失败，暂停取消资格，重试从第一曲开始。选择单曲后点“游玩”只练习该曲。
- 最后一曲完成才记过段，记录按有序谱面摘要和镜像限制区分。结算主面板显示当前曲，段位栏显示已打曲目的准确率、MISS、剩余血量及总进度。这里是本地挑战，未验证与原客户端完全一致。

## 如何识别

[段位目录](../../src/Library/Dans/DanDirectory.cs)从当前曲库的不可变快照建立，按内容身份去重。[内存缓存](../../src/Library/Dans/DanDirectoryCache.cs)同时核对快照、判定偏好、平台和本地难度表版本。切页时从本地成绩读取最新进度。

重启或刷新曲库后，[识别缓存](../../src/Library/Dans/DanAnalysisCache.cs)按谱面摘要、路径和元数据复用普通谱的排除结果及段位的[分曲和密度](../../src/Library/Dans/DanAnalysis.cs)。索引位置和判定按当前曲库与设置重新确定。依赖其他单谱推断曲名的段位会在曲库变化后重新匹配。BMS 课程仍单独检查谱面和采样。缓存只保留最近一份快照，存放在 `user://song-select/index/dan-analysis.cache`，上限 12 MiB。超过 20 万张谱时跳过磁盘缓存。缓存缺失或损坏时自动重新识别。

普通谱和 osu!mania 段位按以下步骤识别。

1. [候选筛选](../../src/Library/Dans/DanRecognition.cs)检查谱包 ID、标题、原文、难度、系列、来源、标签及目录。排除非 4K / 7K、转盘、非键盘 osu! 模式、练习包和占位难度。只对候选在后台读音符。
2. [分曲](../../src/Core/Dans/DanSegments.cs)合并各轨，等最后一根长条结束，再结合谱师标注的休息区间和空白时间切分。整段谱至少要能分出两首。缺失边界不会按时长均分。分曲标记不足时，整谱成绩仍按所有实际物件结算。
3. 分开的单谱按同一来源、段位和曲序聚合。通用系列至少需要两首不同曲目以及明确的编号。Celestial 按所属段位和曲目位置归组，缺谱保留原本要求，不降低过段曲数。
4. [曲名](../../src/Library/Dans/DanSongTitles.cs)优先读取明确的曲单，再按已知版本匹配。比如本地谱的标签可以写 `pass 93% songs=夜风|冬日|冰湖|曙光`。没有曲名时按[本地单谱](../../src/Library/Dans/DanSongMatch.cs)逐轨核对相对时间、头尾和物件类型。仍不确定就保留序号和时间。没有段位标记或可辨分界的自制谱可能漏识别。

## 规则与来源

[系列识别](../../src/Core/Dans/DanRuleBook.cs)确定[过段规则](../../src/Core/Dans/DanRules.cs)。下表记录本地实现的主要条件，不涉及线上认证、视频验真或最新官方谱包校验。变速只在允许 DT / NC 的段位开放标准 1.5 倍，自动、辅助、降速、换键数、随机和自定义判定不能带入挑战。

| 系列及依据 | 本地挑战 |
| --- | --- |
| [4K REFORM](https://osu.ppy.sh/community/forums/topics/597350?start=6349924) | Intro 95%，常规与 Extra 96%，全程禁暂停。只开放 MR、HD、FI、FL、HR、DT、NC。[第一包](https://osu.ppy.sh/beatmapsets/1079991)和[第二包](https://osu.ppy.sh/beatmapsets/1079998)的 6th 分别保留实际第三曲。[旧版 Zeta](https://www.bilibili.com/opus/333847868052129047) 还校验作者、包名和物件数，避免混用新版。 |
| [4K LN Dan v2](https://osu.ppy.sh/beatmapsets/891143) · [高段谱包](https://osu.ppy.sh/beatmapsets/1116467) | 97%，固定 [ScoreV2](judgement.md#判定与计分)，全程禁暂停。长条头尾分判，MAX 按 305 计算[准确率](https://osu.ppy.sh/wiki/en/Gameplay/Accuracy)。 |
| [Jinjin 7K](https://osu.ppy.sh/beatmapsets/450649/) · [Regular](https://osu.ppy.sh/beatmapsets/930218) · [LN](https://osu.ppy.sh/beatmapsets/1220647) | Regular 96%，LN 和 Kyu 95%，只允许在曲间休息区暂停。 |
| [RGVL 7K](https://osu.ppy.sh/teams/13459/mania) | Regular 96%，LN 95%，只允许曲间暂停，ET 全程禁暂停。 |
| [Celestial](https://osu.ppy.sh/community/forums/topics/1803173) | 逐曲记录，stable 97%，lazer 96%。七个等级依次要求 1、3、4、5、5、6、8 曲。后四级另有 Easy，依次为 4、4、5、6 曲。单曲内禁暂停。 |
| [Signicial](https://osu.ppy.sh/community/forums/topics/2135031) | 入门五段依次检查前置，98% 可跳过前置。前四段 95%，Spirit 96%。正式与 Extra 按 HP、96% 合格、97% Overclear 和分包 Master 判定，允许暂停。 |
| [Malody v2](https://osu.ppy.sh/beatmapsets/1508428) · [v3 段位组说明](https://www.bilibili.com/opus/628463670870260863) · [平台判定](https://gamerch.com/malody/364389) | Regular 95%，Extra 96%，全程禁暂停。桌面 PC B、移动端 V C。v3 可切换后光，分别改用 PC C 和 V E。允许恒速，v3 另允许镜像。未复现 v2 客户端专有的 Dash 和 Rush。 |
| [xfpsb LN Advanced](https://osu.ppy.sh/beatmapsets/1688718) | 4K，96.50%，固定 Score V2，允许曲间暂停。 |
| [Regular Advanced](https://osu.ppy.sh/beatmapsets/2595658) · [Technical](https://osu.ppy.sh/beatmapsets/1924726) | 4K，前者 96% 且禁暂停。后者使用原谱的 OD9、HP7，要求准确率严格高于 96%。 |
| Axin [第一包](https://osu.ppy.sh/beatmapsets/2433186) · [第二包](https://osu.ppy.sh/beatmapsets/2433173) | 4K，分别为 95.50% 和 96%。 |
| [Shoegazer 低段](https://osu.ppy.sh/beatmapsets/2224934) · [高段](https://osu.ppy.sh/beatmapsets/1269642) | 4K 复刻包跨多个版本，采用 96% 本地目标。 |
| [DIADIA Beginner](https://osu.ppy.sh/beatmapsets/2606682) · [Wild 7K](https://osu.ppy.sh/beatmapsets/1903197) · [BMS Overjoy](https://osu.ppy.sh/beatmapsets/1250207) | 7K，依次为 96%、96% 和 95%。Wild 只允许曲间暂停。DIADIA 采用普通通过线。 |
| 未收录系列 | 有明示目标或禁暂停标记时采用标注。其余默认显示“本地目标”96%，允许暂停，仅开放镜像。 |

[新增系列规则](../../src/Core/Dans/CommunityCourses.cs)默认使用 stable，xfpsb 使用 ScoreV2。xfpsb 和 LN Dan v2 保留原有过段记录。仅开放镜像，未注明暂停限制时本地允许暂停。

[Malody 曲单](../../src/Library/Dans/MalodySetlists.cs)按版本区分。v2 对照[物件数与曲名数据](https://github.com/uzxn/acc/blob/main/data.json)和 [Jack](https://osu.ppy.sh/beatmapsets/1687055)、[Tech](https://osu.ppy.sh/beatmapsets/1685336)、[Speed](https://osu.ppy.sh/beatmapsets/1687038)、[Stream](https://osu.ppy.sh/beatmapsets/1829708) 的单曲包。v3 参考[入门分曲](https://osu.ppy.sh/beatmapsets/1701668)、[常规技巧](https://osu.ppy.sh/beatmapsets/1701662)、[常规高速](https://osu.ppy.sh/beatmapsets/1701664)和[发狂高速](https://osu.ppy.sh/beatmapsets/1701675)等谱包的公开元数据。曲名匹配离线完成，只有点击下载或补齐系列才会请求谱包。

## 开局与结算

开始[单曲练习](../../game/pages/dan/browser.gd)时，选中曲目高亮回弹，段位页在加载期间淡出。关闭动效时直接切换。[练习范围](../../src/Runtime/Play/PracticeRange.cs)只包含所选曲目。开局和重试沿用[普通游玩的前奏](../../src/Runtime/Play/PlayIntro.cs)，首键前预留两秒，不显示倒数。连续谱从中间曲目开始练习时，若上一曲结束后空白不足两秒，开头会补静音。暂停继续和普通[区间练习](play.md#暂停与准备时间)保留原有倒数。

[DanBridge](../../game/bridge/DanBridge.cs)返回当前可用选项，开局传入与曲库项绑定的 [DanTicket](../../game/bridge/DanTicket.cs)。[PlaySession](../../src/Runtime/Play/PlaySession.cs)重新应用固定规则。只有手动完整挑战建立 [DanAttempt](../../src/Core/Dans/DanAttempt.cs)。按物件时间把实际判定归入单曲，整段按原始累计分数比较阈值，显示值四舍五入不影响结果。

[局内提示](../../game/pages/dan/hud.gd)使用判定时间显示当前曲和曲间提示。违规暂停取消该次资格，仍可继续打完或重试。[本地进度](../../src/Library/Dans/DanProgress.cs)只读携带匹配过段标记的成绩，同一曲只记一次。普通游玩、练习、回放、旧成绩均不补发资格。后光通过计入普通成绩，普通通过不解锁后光。

[单曲记录](../../src/Library/Dans/DanSongHistory.cs)按谱面身份和分曲起止时间匹配。连续谱完成后随本地成绩保存各曲准确率，普通选曲开局只提供准确率。删除成绩时一起移除对应分曲记录。旧成绩只有整段总分时无法还原分曲。单曲练习完成后单独保留最佳记录，不进整谱排名。

### 单曲准确率

[结算](../../game/pages/dan/report.gd)下方按曲序显示[曲名、Accuracy 和 MISS](../../game/pages/dan/report_song.tscn)，每页四曲。每曲由 [DanSongScores](../../src/Core/Dans/DanSongScores.cs) 按本局实际判定独立累计，准确率保留两位小数。全漏显示 0.00%，尚无判定显示「—」。正式挑战另显示合格线和结论。

从普通选曲打开连续段位谱或回放时，[DanMarathons.ForResults](../../src/Library/Dans/DanMarathons.cs) 在开局后台用已加载的原谱分曲，保留本局的 Mod 和判定。曲名取自谱面信息或内置曲单，未知时显示曲序，不扫描其他谱面。无法分出至少两曲、区间练习和键型练习不显示这栏。

## 快速验证

- Windows 2K 用全新临时目录同时设置 `APPDATA` 和 `NEKO_ISOLATED_DAN`，运行 `godot --path game --audio-driver Dummy --script ../tests/Dans/skins.gd -- --capture`。[换肤短测](../../tests/Dans/skins.gd)覆盖 7K 排除 4K 皮肤、取消、4K 应用后整段挑战与单曲练习、返回普通选曲。另用本地 BMS 7K+1S 样例验证从 ORBIT 切换至默认皮肤后开局。移动端待测。

- `godot --headless --path game --audio-driver Dummy --script ../tests/Dans/header.gd` 运行[顶栏短测](../../tests/Dans/header.gd)。Windows 2K 已检查中、英、日、韩四语标题与下载按钮间距、长系列名省略、关闭动效时切换筛选和重置。2K 与 720p 已做整页预览，移动端触控待测。

- `dotnet run --project tests/Dans` 中的[目录短测](../../tests/Dans/PackChecks.cs)核对系列、难度、空曲库和阈值。可用 `dotnet run --project tests/Downloads` 运行[镜像替身短测](../../tests/Downloads/DanDownloadChecks.cs)，验证错包换站、旧包保留和重新登记。
- 同两条命令覆盖 [BMS 段位规则和本地表缓存](../../tests/Dans/BmsCourseChecks.cs)、[本机 HTTPS 两包下载和入库](../../tests/Downloads/BmsGradeChecks.cs)，包含错谱、缺采样及同作品少难度的拒收路径。
- [备用来源短测](../../tests/Downloads/BmsSourceChecks.cs)使用本地样包检查旧 Dropbox、活动页、换源、错谱拒收。运行 `godot --headless --path game --script ../tests/Dans/bms_links.gd` 检查[来源菜单](../../tests/Dans/bms_links.gd)，覆盖整包入口、本体链接、差分索引和本地表隔离，不打开浏览器或改动剪贴板。
- [分卷短测](../../tests/Dans/VolumeChecks.cs)覆盖 RAR、7z、ZIP 的非首卷、缺卷、加密重试、嵌套谱包和音频读取。用下方隔离环境运行 [密码弹窗](../../tests/Dans/archive_password.gd) 检查选曲页取消保留原曲库、段位页错误密码重试与多卷去重。
- [混合压缩包短测](../../tests/Dans/ArchiveImportChecks.cs)覆盖 RAR、7z、内嵌 OSZ、重开、损坏包和跨筛选自动定位。使用下方隔离环境运行 [窗口拖放](../../tests/Dans/drop.gd) 检查首页和选曲页。静音场景用 `--archives` 验证从 BMS 筛选拖入 RAR 后切换到 4K 并开局，用 `--import --7z --finish` 验证差分配对与两曲结算。
- [手动导入短测](../../tests/Dans/BmsImportChecks.cs)随段位规则运行，覆盖递归目录、错版、部分采样、多来源合并、重复导入、重开曲库、采样歧义。下方静音场景加 `--import --capture --finish` 可验证无效拖放、单独差分、ZIP 本体、重扫和整段结算。通过窗口拖放信号和文件选择回调注入路径，未操作系统原生选择框。
- Windows 2K 在全新临时目录同时设置 `APPDATA` 和 `NEKO_ISOLATED_DAN` 后运行 `godot --path game --audio-driver Dummy --script ../tests/Dans/bms.gd -- --capture --finish --tap`。[两曲静音样例](../../tests/Dans/bms.gd)已验证页面补齐未登记的 ZIP、7K+1S、R3 → R1、模拟键盘与搓盘、血量继承和结算返回。不加 `--finish` 验证中途重试。YOKKO SP 12 个线上 ZIP 已核对文件目录中的谱面名、大小及音频条目，未从外站下载完整音乐包，实体输入和移动端待测。
- Windows 2K 用空临时目录同时设置 `APPDATA` 和 `NEKO_ISOLATED_DAN`，编译游戏后运行 `godot --path game --audio-driver Dummy --script ../tests/Dans/download.gd -- --capture`。已用[本地合成 OSZ](../../tests/Dans/download.gd)通过单包导入、补齐系列、原页刷新、挑战和返回。
- Windows 2K 实谱短测覆盖 Celestial Beginner I（2255469）、Jinjin Regular Phase I（450069）和 LN Dan v2 FINAL（1116467）。临时测试适配器从 Sayobot 分段读取 ZIP 目录和 `.osu`，校验 CRC 后配上本机曲库音频和背景。段位页自动入库，三包各验证一次试听解码、开打、模拟按键计分和返回。移除适配器后重启，7 个段位均能进入手动挑战。未验证外站连同音频的整包传输、实体键盘或移动端。

- [段位浏览短测](../../tests/Dans/browser.gd)已在 Windows 2K 静音样例验证完整段位和单曲的回车与“游玩”开局、练习返回后保留选曲、详情与卡片的[圆体段位名](../../game/themes/fonts/round_display.tres)、版本行键数、整段和逐曲星数、DT 与 NC 循环切换、NC 开局和返回、卡片布局与筛选后的独立谱均值。
- `godot --headless --path game --audio-driver Dummy --fixed-fps 160 --script ../tests/Dans/track_scroll.gd` 运行[曲目列表短测](../../tests/Dans/track_scroll.gd)。Windows 2K 五曲样例已验证滚轮反向、滚动条定位、模拟触控板与触摸拖动、单击试听选择、双击练习请求和奖杯操作。移动端真机待测。
- `godot --headless --path game --audio-driver Dummy --fixed-fps 160 --script ../tests/Dans/course_scroll.gd` 运行[段位滚动短测](../../tests/Dans/course_scroll.gd)。Windows 2K 离线样例用 111 个段位检查小幅滚动、连续反向、跨页、拖动、末页点击、筛选和关闭动效。移动端触控待实测。
- `dotnet run --project tests/Dans` 覆盖判定边界、分曲、版本、曲序、筛选、暂停、进度持久化和快照缓存。
- `dotnet run --project tests/Play -- --studio` 检查[单曲前奏](../../tests/Play/IntroChecks.cs)、1.5 倍短曲间隙、偏移、暂停继续和重试。Windows 2K 静音样例已验证点曲、底栏、Shift+Enter、快速返回和关闭动效。
- `godot --headless --path game --audio-driver Dummy --script ../tests/Dans/report.gd` 检查[单曲结算](../../tests/Dans/report.gd)的四语显示、翻页和连打布局。Windows 已用 2K 与 720p 样例检查布局，用两曲静音短谱验证普通选曲和正式挑战的单曲与整段准确率。
- Windows 用临时空目录同时设置 `APPDATA` 和 `NEKO_ISOLATED_DAN`，再运行 Godot .NET 的 `--headless --path game --audio-driver Dummy --script ../tests/Dans/browser.gd`。脚本将游戏输出静音，通过样例信号检查解码频谱、切曲和循环，并覆盖搜索、翻页、开局、暂停、重试、连续谱和独立谱的单击选曲、双击练习、结算及返回。窗口预览可去掉 `--headless` 并追加 `-- --capture`。
- 已检查 Windows 2K 桌面和 1280×720 窗口、真实曲库目录及静音短局。移动端只验证规则分支，未做导出或真机操作。外部客户端逐帧判定一致性未验证。
