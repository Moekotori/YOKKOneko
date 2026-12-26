# 下载谱面

[项目地图](../../MAP.md) · [选曲页](song-select.md) · [曲库与同步](library.md) · [支持的谱面格式](charts.md)

## 使用

首页点 **DOWNLOAD 下载** 或按 **D** 直接打开。未下载时关闭会回到首页，成功下载后关闭会进入选曲并定位到刚下载的谱面。也可从 **PLAY** 顶栏的 **下载谱面**、来源菜单（**O**）或 **管理曲库** 进入。输入内容稍停即查，按 Enter 或点搜索可立即查询。Ctrl + F 聚焦搜索，Alt + ← / → 翻页。页面打开期间各来源分别保留搜索词，关闭即清空。

点标题旁的[游戏名](../../game/pages/downloads/game_picker.gd)切换来源。右侧搜索框可直接粘贴链接。每页最多 32 项，小于 1280 像素显示两列，1280–1919 像素显示三列，1920 像素起显示四列。按窗口高度安排约 5–7 行，滚动查看其余结果，底部箭头翻页。

点卡片进入[谱面详情](../../game/pages/downloads/details.tscn)。点右上角的展开图标查看[完整封面](../../game/pages/downloads/cover_view.gd)。用 ↑ / ↓ 或点[难度行](../../game/pages/downloads/difficulty_row.gd)切换难度，[时长、BPM 和物量](../../game/pages/downloads/detail_stats.gd)跟随选择。osu!mania 和 Quaver 同时提供单键数和长条数时，显示[长条占比](../../game/pages/downloads/note_balance.gd)。下载会获取整个谱集，入库后优先定位到所选难度。

点底部的[缩略图](../../game/pages/downloads/related_strip.gd)或按 ← / → 浏览本页其他结果。包内单曲显示[图包名和曲序](../../game/pages/downloads/pack_link.gd)，← / → 切换包内可打开的曲目，点图包名返回曲目清单。点左上角 **返回**、按 Esc、Alt + ← 或鼠标后退键逐层返回，保留筛选、页码、滚动位置和焦点。鼠标移到卡片上或用键盘聚焦时，右下角显示快捷操作。触屏设备常显，已下载的条目保留对勾。下载箭头直接取包，外链图标打开作品页。

| 来源 | 查找与下载 |
| --- | --- |
| osu!mania | [Mino](https://catboy.best/about) 按关键词搜索，留空显示近期 Ranked 谱集。显示 4K / 7K 和对应星级范围。用 [Sayobot](https://osu.sayobot.cn/support) 解析谱集编号、`set=编号`、`id=单谱编号` 和新旧 osu! 链接。`#mania/编号` 会优先定位指定难度。已知谱集编号时，查询服务异常会尝试 [hinai 元数据接口](https://mirror.hinamizawa.ai/docs/beatmap-info)。 |
| osu!mania 图包 | 切到 **图包**，按名称、整理人或编号搜索。也可直接输入 `SM375`、`pack=375` 或 [osu! 图包链接](https://osu.ppy.sh/beatmaps/packs/SM375)。点图包查看收录曲目，再点曲目进入单曲详情。单曲和整包分别下载、分别标记。支持隐藏已下载，键数与星级筛选留在单曲页。 |
| BMS | [BMS SEARCH](https://bmssearch.net/) 支持关键词和作品页链接。普通列表点进详情后按需读取本体难度，读取失败仍可使用原下载地址。优先用作者提供的 ZIP，也识别 Dropbox ZIP 和公开的 Google Drive 文件分享。只有作品页时点 **作品页** 在浏览器查看。需要登录或确认的网盘请按原站指引操作。仅支持带采样的单侧及双侧 [BMS / BME / BML / BMSON](charts.md#bms) ZIP。 |
| Quaver | [谱集目录](https://quavergame.com/docs/api-v2/mapsets)支持关键词、谱集编号、`set=编号`、`id=单谱编号` 和作品链接。默认 Ranked，可切到 Unranked。难度显示 DR，下载 QP 曲包，支持无盘轨的 4K / 7K。 |
| Etterna / StepMania | [Etterna Online](https://etternaonline.com/packs) 支持包名、包编号和作品链接。MSD 与曲目数描述整个包，下载后由本地导入器识别可玩的 4K / 7K 谱面。优先使用目录给出的主链接，其次尝试备用地址。标注超过 512 MiB 的包只显示作品页入口。 |
| Malody Key | 粘贴公开的 HTTPS `.mcz` 曲包直链。支持 Key 模式 4K / 7K。[商店接口](https://github.com/Mugzone/Malody_Store_API)需要账号参数，当前不提供站内搜索或登录。 |

## 下载镜像

在 osu!mania 单曲列表右下角或谱集详情的下载按钮左侧点[下载镜像](../../game/pages/downloads/mirror_picker.gd)。列表、单曲和图包内单曲同步，快捷下载使用相同选择，重启后从 `user://downloads.cfg` 恢复。固定镜像只请求所选站点。**自动** 依次尝试 [Sayobot](https://osu.sayobot.cn/support)、[Beatconnect](https://beatconnect.io/)、[Mino](https://catboy.best/docs)、[osu.direct](https://osu.direct/api/docs) 和 [Nerinyan](https://nerinyan.moe/)。镜像只影响有谱集编号的 OSZ 传输，搜索和编号解析仍使用上表的服务。直链与其他游戏不使用此设置。

连接超时或曲包损坏时可换站后点 **重试**，保留原来的谱集和难度。搜索、翻页、查看其他详情、切换游戏或关闭页面时清除重试目标。下载连接每次等待响应头最多 12 秒，整个跳转过程最多 32 秒。传输开始后连续 30 秒没有新数据才算超时。

[图包目录](../../platform/online/Downloads/OsuPackCatalog.cs)从 [hinai](https://mirror.hinamizawa.ai/docs/map-packs) 获取标准 osu!mania 编号和曲目数量，缓存五分钟。查看详情时才读取[曲目清单](../../game/pages/downloads/pack_tracks.gd)并拼合最多三张[曲绘](../../game/pages/downloads/pack_art.gd)。整包优先使用目录提供的 `packs.ppy.sh` ZIP，首站暂时不可用、文件损坏或所列曲目不足时尝试 hinai ZIP。历史条目若只列出 7z，直接尝试后者。整包独立于 OSZ 镜像设置。

BMS 会依次尝试作者提供的可用地址，直接 ZIP 优先，去重后最多四条。用户粘贴的曲包直链只请求指定地址并跟随安全跳转。下载栏显示当前站点，遇到网络中断、超时、临时服务错误、缺包或校验失败时，自动模式会用新的临时文件从下一站重试。用户取消、访问受限、超出大小限制或本地写入失败时停止。已有曲包仍按原谱集或作品标识检查，换站不会重复入库。

## 组合筛选

在搜索框下方选键数，拖动星级或谱面等级滑杆的两端。设好上下限后可以拖动中间整段平移，松开才查询。两侧数值可直接输入，按 Enter 或移开焦点生效。聚焦滑杆后按上下键切换端点，左右键微调。点滑杆右边的 × 只清除难度。**更多筛选** 收纳状态或文件类型、BPM、时长、物量和隐藏已下载，旁边的数字表示已启用的附加条件数。**重置** 保留歌曲关键词。筛选与搜索框双向同步，关键词和条件用空格隔开。

| 输入示例 | 范围 |
| --- | --- |
| `key=4 stars=4` | osu!mania 4K，显示星级为 4.00 至 4.99。可用 `4k`、`keys=4`、`cs=4`，星级也可写 `star` 或 `sr`。只设下限可用 `stars>=8` |
| `曲名 key=7 stars>=3.5 stars<5` | osu!mania 7K，3.50 至 4.99 星。也可写 `stars=3.5-4.99`，范围包含两端。小数最多两位 |
| `key=7 level=6-10` | BMS 单侧 7K，作者的 PLAYLEVEL 为 6 至 10。写 `lv=7` 只选 7 级。按原始键数筛选，盘轨另计，双侧谱选 `key=10` 或 `key=14` |
| `key=4 status=loved length<=180` | osu!mania 的 Loved 谱面，时长不超过 180 秒。状态可选 all、ranked、loved、qualified、pending、graveyard。未指定时，空关键词默认 Ranked，有关键词默认全部 |
| `bpm=140-180 notes>=800 installed=no` | osu!mania、Quaver 和 BMS 通用。BPM 在 140 到 180 之间、物量至少 800，隐藏下载目录中已有的曲包。物量按目录报告的音符数统计 |
| `key=4 rating=12-20 status=unranked` | Quaver 4K，DR 在 12 到 20 之间，可用 `dr` 代替 `rating`，支持按秒筛选时长 |
| `msd=10-18 installed=no` | Etterna 按曲包平均 MSD 筛选并隐藏已下载的包。目录没有单谱键数与时长，滑杆只筛选当前页的包，可继续翻页 |
| `key=7 ext=bme bpm<=200` | BMS 的 7K BME 文件，最高 BPM 不超过 200。文件类型可选 bms、bme、bml、bmson，变速谱按目录提供的最高 BPM 匹配 |

- 每个难度独立匹配所有条件。点卡片打开右侧详情，选择难度后下载完整曲包，回到选曲时定位到指定难度。直接点卡片上的下载图标会使用包内首个符合条件且可玩的难度。
- osu!mania 按目录显示精度核对，排除转换谱。BMS 筛选使用 [BMS SEARCH 难度目录](https://api.bmssearch.net/v1/patterns/search?limit=1)，仅列有作品归属且随包附带的单侧或双侧 BMS、BME、BML、BMSON。目录未收录难度的作品仍可通过不带条件的搜索查找。筛选后在下载时才解析作者的链接。某页无匹配时可继续翻页。
- 谱集编号、作品页可配合对应来源的筛选。使用公开 HTTPS 曲包直链前清除筛选。`.osz`、`.qp`、`.smzip`、`.mcz` 按扩展名切换游戏。粘贴 `.zip` 时，osu!mania 图包页或 `packs.ppy.sh` 地址按 osu! 图包识别，Etterna 按 StepMania 曲包处理，其余来源默认识别为 BMS。其他文件服务链接按当前游戏处理。直链不会作为搜索词发送。单包上限 512 MiB，ZIP 内每个嵌套 OSZ 上限 64 MiB，暂不支持 RAR、7z 和断点续传。
- 传输时点 **取消下载** 或按 Esc 取消。成功后能继续下载，点 **去选曲**、**已下载** 或关闭面板可切换到下载目录。未下载就直接关闭会保留原来的选曲。**管理曲库** 可切回原有来源或合并浏览。
- 下载目录为 `user://song-select/Downloads`。osu! 与 Quaver 的谱集编号按游戏区分。其余条目按作品页或直链标识。同一来源重复打开会重新检查本地包，已有曲包不会被替换。曲库移除只解除挂载。更换直链或使用不同来源可能保留多份副本。

## 入口和边界

[筛选栏](../../game/pages/downloads/filters.gd)通过[查询桥](../../game/bridge/DownloadQuery.cs)共用运行时的[查询解析](../../src/Runtime/Downloads/ChartQuery.cs)与[数值区间](../../src/Runtime/Downloads/ChartRange.cs)。[单选项](../../game/pages/downloads/filter_choices.gd)、[双端滑杆](../../game/pages/downloads/rating_range.gd)和[范围输入框](../../game/pages/downloads/bounds.gd)分别处理对应的输入与显示。

- [目录](../../game/pages/downloads/catalog.gd)保存查询与翻页位置。[结果网格](../../game/pages/downloads/results_grid.gd)重排并复用一页[卡片](../../game/pages/downloads/offer.gd)。[详情](../../game/pages/downloads/details.gd)复用同一场景展示图包和包内单曲，[难度行](../../game/pages/downloads/difficulty_list.gd)按等级升序排列，保留[谱面条目](../../src/Runtime/Downloads/ChartOffer.cs)的原始索引。[传输栏](../../game/pages/downloads/transfer.gd)展示进度和取消状态。
- [缩略图](../../game/bridge/DownloadCovers.cs)最多并发 4 项，缓存最多 64 张，换页取消旧请求，关闭清空。osu! 使用目录提供的非敏感卡片图，BMS 按作品预览中的 YouTube 编号读取静态缩略图，Quaver 和 Etterna 分别使用谱集封面和曲包横幅。后台解码后按宽高比缩放，每张不超过 230400 像素，宽高分别不超过 1024 和 512 像素。[列表背景](../../game/pages/downloads/detail_backdrop.gdshader)、[卡片](../../game/pages/downloads/offer_art.gdshader)、[详情背景](../../game/pages/downloads/detail_shade.gdshader)和同页缩略图复用同一批纹理。缺图时[封面组件](../../game/pages/downloads/sleeve.gd)显示曲名首字或图包编号。浏览不会请求音视频或曲包。
- osu!mania 的时长、BPM 和物量在单个难度上核对。BMS 向[目录](https://doc.api.bmssearch.net/)传入键数与文件类型，在本地按数值范围[筛选并归并难度](../../platform/online/Downloads/BmsPatternPage.cs)。两站补充结果时最多读取三批，翻页从未处理的记录继续。缺失数值的谱面不会匹配对应的数值条件。

1. [游玩页](../../game/pages/play/play.gd)连接选曲和[下载面板](../../game/pages/downloads/downloads.gd)。[应用装配](../../game/app/ChartDownloader.cs)注入网络和曲库实现。[桥接节点](../../game/bridge/DownloadBridge.cs)只保留当前页和打开的包内单曲，取消旧查询，限频回报进度，退树取消请求并释放连接。
2. [运行时](../../src/Runtime/Downloads/ChartDownloads.cs)在后台协调[搜索](../../platform/online/Downloads/ChartFeed.cs)和[链接识别](../../platform/online/Downloads/ChartLinks.cs)。[osu!](../../platform/online/Downloads/OsuCatalog.cs)、[BMS](../../platform/online/Downloads/BmsCatalog.cs)、[Quaver](../../platform/online/Downloads/QuaverCatalog.cs) 和 [Etterna](../../platform/online/Downloads/EtternaCatalog.cs) 各自处理目录数据。[传输流程](../../src/Runtime/Downloads/ChartTransfer.cs)按选择尝试 [osu! 镜像](../../platform/online/Downloads/OsuMirrors.cs)或作品地址。[网络客户端](../../platform/online/Downloads/ChartHttp.cs)不带账号或 Cookie，逐跳检查 HTTPS 域名与实际连接地址，最多五次跳转，不读取网页中的脚本或确认表单。
3. [曲包存储](../../src/Library/Selection/DownloadedCharts.cs)写入同一用户目录下的 `incoming`，用 [ChartScanner](../../src/Library/ChartScanner.cs) 和 [PlayFiles](../../src/Library/PlayFiles.cs) 检查格式、可玩谱面正文和可读音频成员。有目录数量的 osu! 图包还会按内层 OSZ 或平铺谱集编号检查数量，缺曲时拒绝入库。至少一个匹配难度通过才移动原包，不落盘解压。取消或异常会清理临时文件。校验不解码整首音频，也不保证每个难度或全部键音完整。
4. [SongCatalog.ScanDownloads](../../game/bridge/SongCatalog.cs) 将整个下载目录作为一个来源，按内容标识选择刚下载的难度，原有曲库路径保持不变。判定、试听与开局沿用本地流程。

## 快速验证

- `dotnet run --project tests/Downloads` 运行[离线短测](../../tests/Downloads/Program.cs)，检查查询、[跨游戏入库](../../tests/Downloads/GameChecks.cs)、[图包目录和嵌套 OSZ](../../tests/Downloads/PackChecks.cs)、[五站切换与固定站点](../../tests/Downloads/MirrorChecks.cs)、进度、重复安装、取消、错误包、重新挂载和开局文件。[本地 HTTPS 测试](../../tests/Downloads/LocalTransferChecks.cs)使用合成谱面和静音 WAV，验证 OSZ 和 ZIP 的重定向、半途断流、换站分块传输、临时文件清理以及入库后逐字节比对。
- `dotnet build game/YokkoNeko.csproj` 后运行 `godot --headless --path game --script ../tests/SongSelect/downloads.gd` 检查[面板](../../tests/SongSelect/downloads.gd)。[独立预览](../../game/pages/downloads/downloads.tscn)可以按 F6 离线查看。
- 以上面板短测追加 `-- --catalog` 检查 osu! 和 BMS 目录、封面与组合筛选。追加 `-- --catalog --packs` 检查图包、包内曲目、单曲详情与两次返回。追加 `-- --catalog --games` 检查 Quaver、Etterna 和三类新直链。图形窗口下使用 `-- --catalog --window --sizes --layout` 保存多宽度布局、选站和悬停截图，网络较慢时可加 `--art` 等待首屏封面。Windows x64 Debug 已核对 2–4 列重排、悬停和键盘入口、封面展开、同页切歌、难度及长条统计、包内导航、详情与列表选站同步、重试、镜像设置回读和本地样例返回选曲。外站核对目录、封面、详情和部分下载响应头，外站完整传包、音频听测、导出和移动真机待验证。
