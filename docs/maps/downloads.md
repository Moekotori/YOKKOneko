# 下载谱面

[项目地图](../../MAP.md) · [选曲页](song-select.md) · [曲库与同步](library.md) · [支持的谱面格式](charts.md)

## 使用

首页 **PLAY** → 顶栏 **下载谱面**。也可按 **O** 打开来源菜单，或从 **管理曲库** 进入。输入内容稍停即查，按 Enter 或点搜索可立即查询。Ctrl + F 聚焦搜索，Alt + ← / → 翻页。面板打开期间各来源分别保留搜索词，关闭即清空。每页最多 12 项，点击下载才请求曲包。

| 来源 | 查找与下载 |
| --- | --- |
| osu!mania | [Mino](https://catboy.best/about) 按关键词搜索，留空显示近期 Ranked 谱集。显示 4K / 7K 和对应星级范围。用 [Sayobot](https://osu.sayobot.cn/support) 解析谱集编号、`set=编号`、`id=单谱编号`、新旧 osu! 链接并下载 OSZ。`#mania/编号` 会优先定位指定难度。 |
| BMS | [BMS SEARCH](https://bmssearch.net/) 支持关键词和作品页链接。优先用作者提供的 ZIP，也识别 Dropbox ZIP 和公开的 Google Drive 文件分享。只有作品页时点 **作品页** 在浏览器查看。需要登录或确认的网盘请按原站指引操作。仅支持带采样的单侧 [BMS / BME / BML](charts.md#bms) ZIP。 |

## 组合筛选

左栏可点选键数和难度档，拖动滑杆的两端，或输入上下限后按 Enter。再次点击选中档可取消，**重置** 会保留歌曲关键词。筛选与搜索框双向同步，关键词和条件用空格隔开。

| 输入示例 | 范围 |
| --- | --- |
| `key=4 stars=4` | osu!mania 4K，显示星级为 4.00 至 4.99。可用 `4k`、`keys=4`、`cs=4`，星级也可写 `star` 或 `sr`。8+ 快捷档只设下限 |
| `曲名 key=7 stars>=3.5 stars<5` | osu!mania 7K，3.50 至 4.99 星。也可写 `stars=3.5-4.99`，范围包含两端。小数最多两位 |
| `key=7 level=6-10` | BMS 单侧 7K，作者的 PLAYLEVEL 为 6 至 10。可写 `lv=7` 精选某一级，5K 按原始键数筛选，游玩时使用 7K 中间五列 |

- 每个难度独立匹配所有条件。点击结果的星级或等级可指定一个难度，下载保留完整曲包，回到选曲时定位到指定难度。自动选择时使用包内首个符合条件且可玩的难度。
- osu!mania 按目录显示精度核对，排除转换谱。BMS 筛选使用 [BMS SEARCH 难度目录](https://api.bmssearch.net/v1/patterns/search?limit=1)，仅列有作品归属且随包附带的单侧 BMS、BME、BML。目录未收录难度的作品仍可通过不带条件的搜索查找。筛选后在下载时才解析作者的链接。某页无匹配时可继续翻页。
- 谱集编号、作品页可配合对应来源的筛选。公开 HTTPS 曲包直链没有目录难度，使用前清除筛选。后缀为 `.osz` 或 `.zip` 时分别切到 osu!mania 或 BMS，其他文件服务链接按当前标签处理。直链不会作为搜索词发送。单包上限 512 MiB，暂不支持 RAR、7z 和断点续传。
- 传输时点 **取消下载** 或按 Esc 取消。成功后能继续下载，点 **去选曲**、**打开已下载** 或关闭面板可切换到下载目录。未下载就直接关闭会保留原来的选曲。**管理曲库** 可切回原有来源或合并浏览。
- 下载目录为 `user://song-select/Downloads`。同一 osu! 谱集、BMS 作品或同一直链重复打开会重新检查本地包，已有曲包不会被替换。曲库移除只解除挂载。更换直链或使用不同来源可能保留多份副本。

## 入口和边界

[筛选栏](../../game/pages/downloads/filters.gd)通过[查询桥](../../game/bridge/DownloadQuery.cs)共用运行时的[解析与范围规则](../../src/Runtime/Downloads/ChartQuery.cs)。[双端滑杆](../../game/pages/downloads/rating_range.gd)只处理输入和显示，松开时发出范围。[结果行](../../game/pages/downloads/offer.gd)按难度升序展现可选项，使用原始索引指定下载目标。

1. [游玩页](../../game/pages/play/play.gd)连接选曲和[下载面板](../../game/pages/downloads/downloads.gd)。[应用装配](../../game/app/ChartDownloader.cs)注入网络和曲库实现。[桥接节点](../../game/bridge/DownloadBridge.cs)只保留当前页的操作目标，取消旧查询，限频回报进度，退树取消请求并释放连接。
2. [运行时](../../src/Runtime/Downloads/ChartDownloads.cs)在后台协调[搜索与直链](../../platform/online/Downloads/ChartFeed.cs)、[osu!](../../platform/online/Downloads/OsuCatalog.cs)、[BMS](../../platform/online/Downloads/BmsCatalog.cs)和[传输](../../platform/online/Downloads/ChartHttp.cs)。独立客户端不带账号或 Cookie，逐跳检查 HTTPS 域名与实际连接地址，最多五次跳转，不读取网页中的脚本或确认表单。
3. [曲包存储](../../src/Library/Selection/DownloadedCharts.cs)写入同一用户目录下的 `incoming`，用 [ChartScanner](../../src/Library/ChartScanner.cs) 和 [PlayFiles](../../src/Library/PlayFiles.cs) 检查格式、可玩谱面正文和可读音频成员。至少一个匹配难度通过才移动原包，不落盘解压。取消或异常会清理临时文件。校验不解码整首音频，也不保证每个难度或全部键音完整。
4. [SongCatalog.ScanDownloads](../../game/bridge/SongCatalog.cs) 将整个下载目录作为一个来源，按内容标识选择刚下载的难度，原有曲库路径保持不变。判定、试听与开局沿用本地流程。

## 快速验证

- `dotnet run --project tests/Downloads` 运行[离线短测](../../tests/Downloads/Program.cs)，使用模拟 HTTP、合成谱面和静音 WAV，检查查询、跳转、进度、重复安装、取消、错误包、重新挂载和开局文件。
- `dotnet build game/YokkoNeko.csproj` 后运行 `godot --headless --path game --script ../tests/SongSelect/downloads.gd` 检查[面板](../../tests/SongSelect/downloads.gd)。[独立预览](../../game/pages/downloads/downloads.tscn)可以按 F6 离线查看。
- 以上面板短测追加 `-- --catalog` 使用真实下载客户端检查在线列表与组合筛选，不请求曲包。Windows x64 Debug 2K 已在隔离用户目录核对两站列表、筛选及难度菜单，并用本地样例验证返回选曲与恢复。外站实际传包、音频听测、导出和移动真机待验证。
