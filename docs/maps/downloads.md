# 下载谱面

[项目地图](../../MAP.md) · [选曲页](song-select.md) · [曲库与同步](library.md) · [支持的谱面格式](charts.md)

## 使用

首页点 **DOWNLOAD 下载** 或按 **D** 直接打开。可玩谱包校验通过后自动导入曲库，页面可以继续浏览。关闭时如有成功入库的任务，进入选曲并定位到最后导入的难度，否则返回首页。选曲时按 **Ctrl+B**，也可从来源菜单（再次点击已选中的 **ALL** 或按 **Alt+O**）或 **管理曲库** 进入。输入内容稍停即查，按 Enter 或点搜索可立即查询。Ctrl + F 聚焦搜索，Alt + ← / → 翻页。页面打开期间各来源分别保留搜索词，关闭即清空。

点标题旁的[游戏名](../../game/pages/downloads/game_picker.gd)切换七个来源，osu!mania 另有图包标签页。下方搜索框可直接粘贴链接。结果上方显示本页可见项数、翻页箭头和[视图切换](../../game/pages/downloads/card_density.gd)。每页最多 32 项，切换密度和调整窗口时[网格](../../game/pages/downloads/results_grid.gd)复用卡片并保留浏览位置。开启界面动效时，[滚轮滚动](../../game/pages/downloads/result_scroll.gd)按时间平滑移动，反向滚动会取消之前的剩余位移。拖动滚动条、触控和关闭动效时保留系统原有操作。[无结果时](../../game/pages/downloads/empty.gd)可继续翻页、重置筛选或修改搜索。目录超时可在原页重试。[小猫唱片图标](../../game/pages/downloads/empty_symbol.gd)随加载、搜索、筛选和连接状态变化。

- **详细视图** 默认开启，窗口宽度从 1440 像素起显示三列，更窄时显示两列。[谱面卡片](../../game/pages/downloads/offer.tscn)以曲绘铺底，左侧分行显示曲名、艺人和[谱师](../../game/pages/downloads/offer_meta.gd)，右侧保留清晰封面。底栏显示键数、难度色标和[曲目时间信息](../../game/pages/downloads/offer_timing.gd)。时长取当前匹配难度的最长值，只有各难度的 BPM 按整数显示相同且未标记变速时才列出。osu!mania 和 Quaver 的[状态标签](../../game/pages/downloads/status_badge.gd)取自目录，未知时隐藏。
- **紧凑视图** 保留曲名、艺人、键数与难度。窗口宽度从 1920 像素起显示四列，1152–1919 像素显示三列，更窄时显示两列。两种视图都可悬停在[难度行](../../game/pages/downloads/offer_stats.gd)上[预览](../../game/pages/downloads/difficulty_tip.gd)前七个难度的键数、名称与评级，点卡片可看全部。

点卡片进入[谱面详情](../../game/pages/downloads/details.tscn)。横幅下沿显示曲名、署名、镜像选择和[下载按钮](../../game/pages/downloads/download_action.gd)，[横幅高度](../../game/pages/downloads/detail_choices.gd)随难度数量调整。点右上角的展开图标查看[完整封面](../../game/pages/downloads/cover_view.gd)。用 ↑ / ↓ 或点[难度行](../../game/pages/downloads/difficulty_row.gd)切换难度，数据区标出当前键数和难度名，[时长、BPM 和物量](../../game/pages/downloads/detail_stats.gd)跟随选择。osu!mania 和 Quaver 同时提供单键数和长条数时，用[环形图](../../game/pages/downloads/note_balance.gd)显示长条占比，同时列出两个计数。下载会获取整个谱集，入库后优先定位到所选难度。

点底部的[缩略图](../../game/pages/downloads/related_strip.gd)或按 ← / → 浏览本页其他结果。包内单曲显示[图包名和曲序](../../game/pages/downloads/pack_link.gd)，← / → 切换包内可打开的曲目，点图包名返回曲目清单。点左上角 **返回**、按 Esc、Alt + ← 或鼠标后退键逐层返回，保留筛选、页码、滚动位置和焦点。

鼠标移到卡片上或用键盘聚焦时，卡片底栏右端显示[快捷操作](../../game/pages/downloads/quick_action.gd)，曲名、难度和时长保持原位。触屏设备常显，已下载的条目保留对勾。点[下载箭头](../../game/pages/downloads/quick_download.svg)直接取包，点外链图标打开作品页。

| 来源 | 查找与下载 |
| --- | --- |
| osu!mania | [单曲搜索](../../platform/online/Downloads/OsuSearch.cs)默认用 [Mino](https://catboy.best/about)，首屏请求受限或服务异常时尝试 [hinai](https://mirror.hinamizawa.ai/docs/beatmap-search)。切换成功后优先用可用目录，翻页沿用同一目录的排序和偏移。留空显示近期 Ranked 谱集。支持 1K–20K 原生谱面和星级范围，hinai 的键数和星级在本地逐难度核对。用 [Sayobot](https://osu.sayobot.cn/support) 解析谱集编号、`set=编号`、`id=单谱编号` 和新旧 osu! 链接。`#mania/编号` 会优先定位指定难度。已知谱集编号时，查询服务异常会尝试 [hinai 元数据接口](https://mirror.hinamizawa.ai/docs/beatmap-info)。 |
| osu!mania 图包 | 切到 **图包**，按名称、整理人或编号搜索。也可直接输入 `SM375`、`pack=375` 或 [osu! 图包链接](https://osu.ppy.sh/beatmaps/packs/SM375)。点图包查看收录曲目，再点曲目进入单曲详情。单曲和整包分别下载、分别标记。支持隐藏已下载，键数与星级筛选留在单曲页。 |
| BMS | [BMS SEARCH](https://bmssearch.net/) 支持关键词和作品页链接。普通列表点进详情后按需读取本体难度，读取失败仍可使用原下载地址。优先用作者提供的 ZIP，也识别 Dropbox ZIP 和公开的 Google Drive 文件分享。只有作品页时点 **作品页** 查看。Windows 在详情取得可核对的谱面信息后可用 **浏览器下载**。遇到网盘确认页时，可在失败项上选择浏览器接收。Google Drive 确认时直接打开对应文件，其他情况仍打开作品页。支持带采样的 [BMS / BME / BML / BMSON](charts.md#bms) 和 [PMS](charts.md#pms) ZIP。 |
| PMS 9K | 通过 [BMS SEARCH 九键目录](https://api.bmssearch.net/v1/patterns/search?limit=1&laneType=P_9K) 搜索作品，支持作品链接。只列随包附带的 `.pms` 和九键 `.bmson`，可按文件类型、等级、最高 BPM 和物量筛选。与 BMS 共用作品标识，同一作品只入队和保存一次。 |
| Quaver | [谱集目录](https://quavergame.com/docs/api-v2/mapsets)支持关键词、谱集编号、`set=编号`、`id=单谱编号` 和作品链接。默认 Ranked，可切到 Unranked。难度显示 DR，支持无盘轨的 4K / 7K。[官方下载](https://github.com/Quaver/api2/blob/master/handlers/download.go#L45-L52)需要登录。Windows 通过浏览器接收官网 QP，公开 HTTPS `.qp` 直链仍可在游戏里下载。 |
| Etterna | [Etterna Online](https://etternaonline.com/packs) 支持包名、包编号和作品链接。MSD 与曲目数描述整个包，下载后由本地导入器识别可玩的 [1K–20K 谱面](charts.md#stepmania)。优先使用目录给出的主链接，其次尝试备用地址。标注超过 512 MiB 的包只显示作品页入口。 |
| StepMania | [StepMania Online](https://stepmaniaonline.net/packs) 支持包名、编号、`pack=编号`、作品链接和主备下载链接。按编号从新到旧排列，可选键盘、ITG、DDR、踏板、混合。ITG 与 DDR 为曲包分类。入库时按实际谱面检查 `.sm` / `.ssc` 的 [1K–20K 难度](charts.md#stepmania)，目录的曲目数不等同于可玩数量。超过 512 MiB 显示 **仅限网页**。 |
| Malody Key | 粘贴公开的 HTTPS `.mcz` 或含 `.mc` 和配套音频的 `.zip` 曲包直链。支持 Key 模式 4K / 7K。[商店接口](https://github.com/Mugzone/Malody_Store_API)需要账号参数，当前不提供站内搜索或登录。 |

## 下载队列

从卡片或详情发起下载后可以继续搜索、翻页、切换游戏和查看其他谱面。在详情里点 **加入队列** 或继续点卡片的下载箭头。每项保留加入时的难度和镜像。相同曲包只排一次，图包与包内单曲独立。队列最多容纳 36 项，包含失败项，按顺序逐个下载和校验。[段位页](dans.md#下载段位图)也使用这条队列，可一次加入整套 Celestial。

[顶栏](../../game/pages/downloads/transfer.gd)显示当前曲名、站点、进度和传输速度。点进度展开[下载队列](../../game/pages/downloads/queue_panel.tscn)，可逐项取消、移除、重试或全部取消。[队列行](../../game/pages/downloads/queue_row.tscn)按曲包标识复用，前一项完成时保留后续任务的键盘焦点。打开面板或任务变化时从现有缩略图缓存读取封面，不额外请求图片。当前任务的进度和速度与顶栏同步。失败和取消都不阻塞后续任务。详情里按 Esc 逐层返回，列表中仅有一项传输时按 Esc 取消，有多项时打开队列。传输期间点列表返回会打开队列，全部完成或取消后才能离开下载页。关闭页面不保留队列。

[BMS 段位](dans.md#bms-段位)按作品合并同一批中缺少的难度，单次操作先检查整批是否能放进队列。作品编号未知时按指定谱面摘要向 BMS SEARCH 查询。已知独立差分由用户从差分页取得，避免重复下载本体。入库完成后在段位页刷新可挑战列表。

### 浏览器下载

Windows 点 **浏览器下载** 后，在系统浏览器内完成登录或确认，把 Quaver 的 `.qp` 或 BMS / PMS 的 `.zip` 保存到系统「下载」文件夹。等候时间从该任务开始时算起，最长 5 分钟。请保留下载页，期间可以继续浏览。保存到其他位置或超时后，可将文件拖入选曲页。

[接收器](../../src/Library/Selection/BrowserPackages.cs)只处理该任务开始后在目标目录新建或改名到位的文件，忽略已有文件的改动、子目录和重解析点。[匹配](../../src/Library/Selection/BrowserPackageMatch.cs)使用 Quaver 包校验值或谱集、单谱编号，BMS / PMS 核对包内谱面的 SHA-256。只给出 MD5 的 BMS 段位按 MD5 核对。匹配后从同一个文件句柄复制到临时目录，保留浏览器原件。取消或退出时停止接收，不会关闭外部浏览器。游戏不读取浏览器账号或 Cookie。

## 下载镜像

在 osu!mania 单曲列表上方工具栏右侧或谱集详情的下载按钮左侧点[下载镜像](../../game/pages/downloads/mirror_picker.gd)。列表、单曲和图包内单曲同步，快捷下载使用相同选择，重启后从 `user://downloads.cfg` 恢复。固定镜像只请求所选站点。**自动** 依次尝试 [Sayobot](https://osu.sayobot.cn/support)、[Beatconnect](https://beatconnect.io/)、[Mino](https://catboy.best/docs)、[osu.direct](https://osu.direct/api/docs) 和 [Nerinyan](https://nerinyan.moe/)。镜像只影响有谱集编号的 OSZ 传输，搜索和编号解析仍使用上表的服务。直链与其他游戏不使用此设置。

连接超时或曲包损坏时可换站后点 **重试**，原谱集和难度会使用当前镜像重新排队。搜索、翻页和切换游戏不会清除失败项。下载连接每次等待响应头最多 12 秒，整个跳转过程最多 32 秒。传输开始后连续 30 秒没有新数据才算超时。

[图包目录](../../platform/online/Downloads/OsuPackCatalog.cs)从 [hinai](https://mirror.hinamizawa.ai/docs/map-packs) 获取标准 osu!mania 编号和曲目数量，缓存五分钟。查看详情时才读取[曲目清单](../../game/pages/downloads/pack_tracks.gd)并拼合最多三张[曲绘](../../game/pages/downloads/pack_art.gd)。整包优先使用目录提供的 `packs.ppy.sh` ZIP，首站暂时不可用、文件损坏或所列曲目不足时尝试 hinai ZIP。历史条目若只列出 7z，直接尝试后者。整包独立于 OSZ 镜像设置。

BMS 和 PMS 的[来源解析](../../platform/online/Downloads/BmsSources.cs)只发 HTTPS 请求。目录中的旧 Dropbox Public 数字账号 ZIP 按[镜像项目](https://dropbox.bms.ms/)的规则沿用文件路径，不传原查询参数。没有直链或直链均可重试但失败时，按需读取一个 [Manbow 活动页](../../platform/online/Downloads/BmsEventPage.cs)。只接受固定站点和作品编号，只读 DownloadAddress 栏，忽略评论和跳转。目录和活动页各取最多四个地址，跨来源去重。单独粘贴的直链不会触发活动页或旧站镜像查询。

StepMania 先用主站，再尝试 SMO 镜像。BMS 和 PMS 先尝试作者提供的地址，直接 ZIP 优先。用户粘贴的曲包直链只请求指定地址并跟随安全跳转。下载栏显示当前站点，遇到网络中断、超时、临时服务错误、缺包或校验失败时，自动模式会用新的临时文件从下一站重试。用户取消、访问受限、超出大小限制或本地写入失败时停止。已有曲包仍按原谱集或作品标识检查，换站不会重复入库。

## 组合筛选

搜索框下的[快捷筛选](../../game/pages/downloads/quick_filters.gd)固定使用英文。**Keys** 选键数，**Status** 选收录状态，**All** 取消该组限制。osu!mania 单曲保留 4K、7K 快捷项，点 [More](../../game/pages/downloads/mania_keys.tscn) 可单选 1K–20K。选中后按钮显示当前键数。也可直接输入 `6K`、`key=9` 或 `cs=12`。BMS 和 PMS 按 **Format** 选文件类型，StepMania 按 **Pack type** 选曲包分类。搜索提示、错误说明和更多筛选仍用界面语言。BMS 的键数与文件类型冲突时，点击按钮保留新选择，手动输入则提示冲突。

右侧的[难度色带](../../game/pages/downloads/rating_track.gd)常显，按来源标为 **Stars**、**Level**、**DR** 或 **MSD**。拖动两端手柄时，选区外变暗，输入框显示对应颜色和数值。设好上下限后可以从中间拖动整段，松开才查询。两侧数值可直接输入，按 Enter 或移开焦点生效。聚焦滑杆后按上下键切换端点，左右键微调。点滑杆右边的 × 只清除难度。**隐藏已下载** 在首行，**更多筛选** 收纳 BPM、时长和物量，旁边的数字表示已启用的附加条件数。**重置** 保留歌曲关键词。筛选与搜索框双向同步，关键词和条件用空格隔开。

点搜索框右侧的 [**?**](../../game/pages/downloads/query_rules.tscn) 查看[当前来源支持的规则](../../game/pages/downloads/query_rules.gd)。左列是字段，右列是示例。点击一行，或用 ↑ / ↓ 选择后按 Enter，插入条件并选中可修改的值。空格连接的条件要同时满足，双引号保留短语内的空格。同一字段用 `|` 分隔候选值，满足其一即可。文本用 `=` 或 `:` 包含匹配，`==` 完整匹配，`!=` 排除包含该词的结果，均忽略大小写。可以用 `-remix` 排除关键词。**只看已下载** 与 **隐藏已下载** 互斥，两者都按当前下载目录判断。

- osu!mania 和 Quaver 单曲支持曲名、艺人、谱师、难度名、标签、作品出处及长条占比。BMS / PMS 支持曲名、艺人、曲风和难度标识（文件名或难度名）。长条占比按长条数除以总物量计算，目录缺少统计时不匹配 `ln=0%`。
- osu! 图包、Etterna 和 StepMania 支持包名及曲目数，osu! 图包还支持按整理人过滤。Malody 仅接收直链。输入当前来源不能提供的已知字段会显示提示。
- 远端目录先按普通关键词或一个明确的正向曲名、艺人、谱师或短语检索，再在返回的候选里核对其余条件。仅用排除、多个备选值或其他本地条件时可能需要翻页。已下载筛选同样作用于目录结果。

| 输入示例 | 范围 |
| --- | --- |
| `曲名="Blue Signal" 艺人=Wave mapper=YOKKO -remix` | 同时限定曲名、艺人和谱师，排除 remix。可用 `title`、`artist`、`creator` 或 `谱师` |
| `4K diff=Hard\|Expert length=1:10-2:30 ln>=25%` | 同一个 4K 难度的名字含 Hard 或 Expert，长度在 70 至 150 秒之间，长条占比至少 25% |
| `title==Forest genre=house diff!=another` | BMS / PMS 曲名完整匹配 Forest，曲风含 house，排除名称含 another 的难度 |
| `title=summer songs>=10 installed=yes` | 只看下载目录中已有、包名含 summer、曲目数至少 10 的包 |
| `key=4 stars=4` | osu!mania 4K，显示星级为 4.00 至 4.99。可用 `4k`、`keys=4`、`cs=4`，星级也可写 `star` 或 `sr`。只设下限可用 `stars>=8` |
| `曲名 key=7 stars>=3.5 stars<5` | osu!mania 7K，3.50 至 4.99 星。也可写 `stars=3.5-4.99`，范围包含两端。小数最多两位 |
| `key=7 level=6-10` | BMS 单侧 7K，作者的 PLAYLEVEL 为 6 至 10。写 `lv=7` 只选 7 级。按原始键数筛选，盘轨另计，双侧谱选 `key=10` 或 `key=14` |
| `key=4 status=loved length<=180` | osu!mania 的 Loved 谱面，时长不超过 180 秒。状态可选 all、ranked、loved、qualified、pending、graveyard。未指定时，空关键词默认 Ranked，有关键词默认全部 |
| `bpm=140-180 notes>=800 installed=no` | osu!mania、Quaver、BMS 和 PMS 通用。BPM 在 140 到 180 之间、物量至少 800，隐藏下载目录中已有的曲包。物量按目录报告的音符数统计 |
| `key=4 rating=12-20 status=unranked` | Quaver 4K，DR 在 12 到 20 之间，可用 `dr` 代替 `rating`，支持按秒筛选时长 |
| `msd=10-18 installed=no` | Etterna 按曲包平均 MSD 筛选并隐藏已下载的包。目录没有单谱键数与时长，滑杆只筛选当前页的包，可继续翻页 |
| `key=7 ext=bme bpm<=200` | BMS 的 7K BME 文件，最高 BPM 不超过 200。文件类型可选 bms、bme、bml、bmson、pms，变速谱按目录提供的最高 BPM 匹配 |
| `level=30-42 ext=pms` | PMS 9K 仅显示 30 到 42 级的 PMS 文件。BMS 菜单中选 `key=9` 同样可筛九键谱，滑杆默认显示到 50 级，可手动输入更高值 |
| `type=itg installed=no` | StepMania 隐藏已下载，仅看 ITG 曲包。另可用 `type=ddr`、`type=keyboard`、`type=pad`、`type=mixed`。此目录中的 `4K` 按包名查找，无难度或键数筛选 |

- 每个难度独立匹配所有条件。点卡片打开详情，选择难度后下载完整曲包，回到选曲时定位到指定难度。直接点卡片上的下载图标会使用包内首个符合条件且可玩的难度。
- osu!mania 1K–20K 均可自动入库。单曲详情里选中的难度通过校验后，进入选曲可直接[开局](play.md)。
- osu!mania 按目录显示精度核对，排除转换谱。BMS 筛选使用 [BMS SEARCH 难度目录](https://api.bmssearch.net/v1/patterns/search?limit=1)，仅列有作品归属且随包附带的 BMS、BME、BML、BMSON、PMS。目录未收录难度的作品仍可通过不带条件的搜索查找。筛选后在下载时才解析作者的链接。某页无匹配时可继续翻页。
- 谱集编号、作品页可配合对应来源的筛选。使用公开 HTTPS 曲包直链前清除筛选。`.osz`、`.qp`、`.smzip`、`.mcz` 按扩展名切换游戏。粘贴 `.zip` 时，osu!mania 图包页或 `packs.ppy.sh` 地址按 osu! 图包识别，Etterna 和 StepMania 按 SM / SSC 曲包处理，Quaver 和 Malody 分别查找 `.qua` 和 `.mc`，PMS 要求包中有可玩的九键谱，其他来源默认识别为 BMS。osu!mania 缺少主音频时可用[虚拟音轨](charts.md#osumania-虚拟音轨)入库。若多个难度都符合条件，优先定位能找到主音频的难度。Quaver 和 Malody 等需要主音频的格式仍会提示缺少音频并拒绝入库。其他文件服务链接按当前游戏处理。直链不会作为搜索词发送。单包上限 512 MiB，嵌套包按[曲库限制](library.md#拖拽导入)读取。直链下载暂不支持 RAR、7z 和断点续传，已有的本地 RAR、7z 可直接拖入。
- 下载完成后点 **去选曲**、**已下载** 或关闭面板可切换到下载目录，默认定位最后成功入库的谱面。未下载就直接关闭会保留原来的选曲。**管理曲库** 可切回原有来源或合并浏览。
- 下载目录为 `user://song-select/Downloads`。osu! 与 Quaver 的谱集编号按游戏区分。其余条目按作品页或直链标识。同一来源重复打开会重新检查本地包，已有曲包不会被替换。曲库移除只解除挂载。更换直链或使用不同来源可能保留多份副本。

## 入口和边界

[筛选栏](../../game/pages/downloads/filters.gd)通过[查询桥](../../game/bridge/DownloadQuery.cs)共用运行时的[查询解析](../../src/Runtime/Downloads/ChartQueryParser.cs)、[分词与别名](../../src/Runtime/Downloads/ChartWords.cs)、[文本条件](../../src/Runtime/Downloads/ChartTextRules.cs)、[数值区间](../../src/Runtime/Downloads/ChartRange.cs)与[逐谱匹配](../../src/Runtime/Downloads/ChartQuery.cs)。[单选项](../../game/pages/downloads/filter_choices.gd)、[双端滑杆](../../game/pages/downloads/rating_range.gd)和[范围输入框](../../game/pages/downloads/bounds.gd)分别处理对应的输入与显示。

- [目录](../../game/pages/downloads/catalog.gd)保存查询与翻页位置。[结果网格](../../game/pages/downloads/results_grid.gd)重排并复用一页[卡片](../../game/pages/downloads/offer.gd)。[详情](../../game/pages/downloads/details.gd)复用同一场景展示图包和包内单曲，[难度行](../../game/pages/downloads/difficulty_list.gd)按等级升序排列，保留[谱面条目](../../src/Runtime/Downloads/ChartOffer.cs)的原始索引。[传输栏](../../game/pages/downloads/transfer.gd)展示进度和取消状态。
- [缩略图](../../game/bridge/DownloadCovers.cs)最多并发 4 项，缓存最多 64 张，换页取消旧请求，关闭清空。osu! 使用目录提供的非敏感卡片图，BMS 和 PMS 按作品预览中的 YouTube 编号读取静态缩略图，Quaver 和 Etterna 分别使用谱集封面和曲包横幅。StepMania 的[横幅](../../platform/online/Downloads/StepManiaBanners.cs)和 BMS 难度目录缺失的预览图分别按包或作品编号批量匹配，失败不影响列表。后台解码后按宽高比缩放，每张不超过 230400 像素，宽高分别不超过 1024 和 512 像素。[列表背景](../../game/pages/downloads/detail_backdrop.gdshader)、[卡片](../../game/pages/downloads/offer_art.gdshader)、详情横幅和同页缩略图复用同一批纹理。[卡片](../../game/pages/downloads/offer_art.gd)按右侧可用尺寸裁切曲绘，图包横幅保留完整宽度，文字区淡显同一张图。[横幅遮罩](../../game/pages/downloads/detail_shade.gdshader)压暗标题和下载按钮背后的区域。缺图时卡片用[唱片](../../game/pages/downloads/offer_record.gd)显示曲名首字或图包编号，队列与详情底部的缩略图使用[封套](../../game/pages/downloads/sleeve.gd)。浏览不会请求音视频或曲包。
- osu!mania 的时长、BPM 和物量在单个难度上核对。BMS 向[目录](https://doc.api.bmssearch.net/)传入键数与文件类型，在本地按数值范围[筛选并归并难度](../../platform/online/Downloads/BmsPatternPage.cs)。两站补充结果时最多读取三批，翻页从未处理的记录继续。缺失数值的谱面不会匹配对应的数值条件。

1. [游玩页](../../game/pages/play/play.gd)连接选曲和[下载面板](../../game/pages/downloads/downloads.gd)。[应用装配](../../game/app/ChartDownloader.cs)注入网络和曲库实现。[桥接节点](../../game/bridge/DownloadBridge.cs)管理当前查询与包内单曲，按曲库共用的 `ChartOffer.PackageKey` 更新安装状态，退树取消请求并释放连接。[下载队列](../../src/Runtime/Downloads/DownloadQueue.cs)保留独立于当前页的任务，负责去重、顺序传输、限频回报进度、取消和重试。
2. [运行时](../../src/Runtime/Downloads/ChartDownloads.cs)在后台协调[搜索](../../platform/online/Downloads/ChartFeed.cs)和[链接识别](../../platform/online/Downloads/ChartLinks.cs)。[osu!](../../platform/online/Downloads/OsuCatalog.cs)、[BMS / PMS](../../platform/online/Downloads/BmsCatalog.cs)、[Quaver](../../platform/online/Downloads/QuaverCatalog.cs)、[Etterna](../../platform/online/Downloads/EtternaCatalog.cs) 和 [StepMania](../../platform/online/Downloads/StepManiaCatalog.cs) 各自处理目录数据。StepMania 使用 [SMO CSV](https://stepmaniaonline.net/api/packs)，在内存缓存五分钟，按名称和分类本地分页。[传输流程](../../src/Runtime/Downloads/ChartTransfer.cs)按选择尝试 [osu! 镜像](../../platform/online/Downloads/OsuMirrors.cs)或作品地址。[网络客户端](../../platform/online/Downloads/ChartHttp.cs)不带账号或 Cookie，逐跳检查 HTTPS 域名与实际连接地址，最多五次跳转，不读取网页中的脚本或确认表单。
3. [曲包存储](../../src/Library/Selection/DownloadedCharts.cs)写入同一用户目录下的 `incoming`，用 [ChartScanner](../../src/Library/ChartScanner.cs) 和 [PlayFiles](../../src/Library/PlayFiles.cs) 检查格式、可玩谱面正文和可读音频成员。有目录数量的 osu! 图包还会按内层 OSZ 或平铺谱集编号检查数量，缺曲时拒绝入库。至少一个匹配难度通过才移动原包，大型内包可使用临时缓存。取消或异常会清理临时文件。校验不解码整首音频，也不保证每个难度或全部键音完整。
4. [自动导入](../../src/Library/Selection/DownloadImport.cs)在传输前检查来源容量和配置可读性。曲包移入目标后，在最终路径核对选中的难度并更新下载目录的磁盘索引。有可用索引时仅复查刚改动的子目录。[来源配置](../../src/Library/Selection/LibrarySources.cs)合并原有路径并保存当前来源和难度后，队列才通知页面成功。移入后注册失败时保留已校验的包，下次重试可直接重新登记。
5. [SongCatalog.ScanDownloads](../../game/bridge/SongCatalog.cs) 在下载成功后按内容标识定位到最后入库的难度。有其他曲库时合并浏览，先显示已有索引，再后台核对。判定、试听与开局沿用本地流程。

## 快速验证

- [osu!mania 搜索短测](../../tests/Downloads/OsuSearchChecks.cs)随下载离线短测检查 403 切换、空结果、分页、组合筛选和取消。Windows Godot 无窗口模式已在下载页验证默认列表翻页、`a fool moon` 和 `a fool moon 4K status=ranked stars>=3` 的在线搜索。不同目录的收录和排序可能不同。
- `dotnet run --project tests/Downloads` 运行[离线短测](../../tests/Downloads/Program.cs)，检查 1K–20K 查询、6K 自动入库和选曲定位、[跨游戏入库](../../tests/Downloads/GameChecks.cs)、[PMS 通道与九键筛选](../../tests/Downloads/PmsChecks.cs)、[StepMania 目录与镜像](../../tests/Downloads/StepManiaChecks.cs)、[图包目录和嵌套 OSZ](../../tests/Downloads/PackChecks.cs)、[五站切换与固定站点](../../tests/Downloads/MirrorChecks.cs)、进度、重复安装、取消、错误包、重新挂载和开局文件。[本地 HTTPS 测试](../../tests/Downloads/LocalTransferChecks.cs)使用合成谱面和静音 WAV，验证 OSZ 和 ZIP 的重定向、半途断流、换站分块传输、临时文件清理以及入库后逐字节比对。
- [混合队列](../../tests/Downloads/ImportQueueChecks.cs)在本地 HTTPS 服务上顺序传送七个游戏入口及 osu! 图包共 8 个合成包和一个损坏包，检查成功事件前的来源记录、重开缓存及 10 个可玩难度。[浏览器短测](../../tests/Downloads/BrowserImportChecks.cs)模拟浏览器在临时文件夹里改名或分段写入，验证拒收同名错包、取消和原件保留。[来源短测](../../tests/Downloads/ImportStateChecks.cs)覆盖满额、损坏配置及无需联网的恢复。
- 在空的隔离 `APPDATA` 下设置 `NEKO_ISOLATED_ROUND=1`，编译游戏后用 `godot --headless --path game --script ../tests/SongSelect/download_import.gd` 跑[首页到选曲](../../tests/SongSelect/download_import.gd)。搜索后在本地放入静音 MCZ，检查页面关闭前的持久化和关闭后的 4K 定位。
- [队列短测](../../tests/Downloads/QueueChecks.cs)随上述命令检查去重、容量、失败续传下一项、换站重试和取消。`dotnet build game/YokkoNeko.csproj` 后运行 `godot --headless --path game --script ../tests/SongSelect/downloads.gd` 检查[面板](../../tests/SongSelect/downloads.gd)，含滚轮平滑移动与反向、1K–20K 键数面板、英文快捷筛选、偏离端点拖动、窄区间平移、规则键盘选择、视图切换、滚动位置、难度预览、长条占比、跨搜索队列封面、任务切换与键盘焦点、详情内下载、隐藏已下载、空页和重试。[独立预览](../../game/pages/downloads/downloads.tscn)可以按 F6 离线查看。
- 以上面板短测追加 `-- --catalog` 检查 osu! 和 BMS 目录、封面与组合筛选。追加 `-- --catalog --packs` 检查图包、包内曲目、单曲详情与两次返回。追加 `-- --catalog --games` 检查 Quaver、Etterna、PMS、StepMania 和三类直链。图形窗口下使用 `-- --catalog --window --sizes --layout` 保存多宽度布局、选站和悬停截图，网络较慢时可加 `--art` 等待首屏封面。Windows x64 Debug 已核对 2–4 列重排、悬停和键盘入口、封面展开、同页切歌、难度及长条统计、包内导航、详情与列表选站同步、重试、镜像设置回读和本地样例返回选曲。[搜索短测](../../tests/Downloads/QueryRuleChecks.cs)覆盖中英别名、引号、备选、排除、同难度组合、缺失统计、已下载状态和非法条件拦截。

### 外站短测（Windows x64 Debug）

使用空的隔离曲库，走首页下载、打开面板时自动登记、关闭定位、自动演示、返回选曲。目录与直链分别记录。只验证以下样例，不代表每个镜像或所有包均可用。

[在线短测](../../tests/SongSelect/download_live.gd)只在手动指定时运行。先编译游戏，在新建的空 `APPDATA` 下设 `NEKO_ISOLATED_ROUND=1`。设置 `YOKKO_SOURCE` 为游戏标识，`YOKKO_TERM` 为搜索词或已确认内容的 HTTPS 直链，`YOKKO_EXPECT` 为目标条目的精确标识或标题，然后运行 `godot --headless --path game --script ../tests/SongSelect/download_live.gd`。例如下方校准谱使用 `OsuMania` 与 `osu-2565635`。仅测直接传输，核对登记与选中难度的标识一致。短谱跑到结算，超过 11.5 秒的谱面在 3.1 秒后暂停检查连击，选取开头就有音符的测试谱。

- osu!mania 用组合条件 `曲名=metronome 艺人="for calibration" mapper=keanuaer 4k bpm=140 length<=0:12 notes=28 ln=0% -remix` 搜到[校准谱](https://osu.ppy.sh/beatmapsets/2565635#mania/5706408)，经 Sayobot 下载并结算 28 连。
- BMS 使用 [R-BMS 练习 ZIP](https://github.com/B-HS/R-BMS/blob/5404662ecf2a8bdaa88be2b36a24ef50285971f0/contract/training-chart/basic-160.zip)，7K 短打至 16 连后暂停。PMS 通过 [be-music 样例](https://github.com/nulltask/be-music/blob/fff1fbddcab0d60722b6176f6f02d24322c01c3f/test/fixtures/9key-all-keys-quarter.pms)所在的 ZIP 结算 9K 144 连。Etterna 与 StepMania 各自下载一次 [StepNTime 静音样例](https://github.com/kthompson/stepntime/tree/07e44d7c886e5695460fee94e2337a8ba167d72f/tests/fixtures/stepmania)所在的 ZIP，均结算 4K 4 连。这四项使用外站直链，未验证目录主站整包下载。
- [Quaver 官网](https://quavergame.com/mapsets/41562)进入 Steam 登录页。另测 [Quaver](https://github.com/iceyio/watari/blob/332a38a177ecda7b3841eb8f361a1d003633add2/vendor/rhythm-open-exchange/assets/quaver/4K.qua) 与 [Malody](https://github.com/LiarXinR/MalodyKeyScope/blob/feddc10e4ada0a532eee46954f7d820d4c74d21f/assets/preview.mc) 的公开样例 ZIP，均缺少引用音频，正确拒收。给这两份谱面单独配临时静音轨后，本地 QP / MCZ 导入并结算 73 / 151 连。两项的完整外站包仍待验。
- 尚未验证真实账号登录后的接收、网盘确认、手动打键、音频听感、导出和移动真机。
