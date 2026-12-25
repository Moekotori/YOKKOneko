# 选曲页

[项目地图](../../MAP.md) · [UI 与快捷键](ui.md) · [曲库](library.md) · [谱面格式](charts.md) · [开局与结算](play.md) · [Mod](mods.md) · [素材](../art/song-select.md)

## 打开与操作

- Windows 正式入口为[启动游戏](../../启动游戏.bat) → 首页 **PLAY**。首次列出两首内置歌曲，每首都有 4K、7K。再次进入时恢复上次来源和难度。首页 **B** 或选曲的来源管理可以添加、合并、刷新和移除曲库。按 **O** 或点左上角文件夹可打开单谱、曲包、目录或切回内置曲目。也可直接往选曲页拖入一个文件或目录。
- [预览选曲](../../预览选曲.bat) 或 `./scripts/preview.ps1 -SongSelect` 打开 2560×1440 独立样例。在 Godot 4.6.3 .NET 里可选中[开发场景](../../game/dev/song_select_preview.tscn)按 F6。样例将九首歌、二十五张谱和模拟成绩传给[正式场景](../../game/pages/song_select/song_select.tscn)，不扫描曲库、启用原生音频或写入玩家记录。预览可按 F1 打开[分组 Mod 弹窗](mods.md)，调整后返回同一首歌。首次缺少托管程序集时启动脚本会构建 Debug。试听、开局和真实成绩走 Windows 正式入口。

| 操作 | 默认方式 |
| --- | --- |
| 选曲 | 上下键、滚轮、拖动或点歌曲卡片。点当前歌曲收放难度，左右键或点展开行切换难度。双击选中难度、按 Enter 或点右下角 PLAY 开局 |
| 找歌 | 按 /、Ctrl + F 或直接输入未绑定的可打印字符。支持曲名、艺人、谱师、难度、格式等多个关键词。顶栏切换全部、收藏、最近游玩、图包，右上角切换键数或排序 |
| [下载谱面](downloads.md) | 顶栏或 **O** → **下载谱面**。搜索 osu!mania、BMS 或粘贴链接。可选键数与难度范围，点击结果中的星级或等级指定入库后要选中的难度。独立预览使用离线示例 |
| 搜索 osu! | 粘贴谱面或谱集链接，或输入 `id=129`、`set=43`、裸编号。普通列表和图包均支持[组合查询](../../src/Library/Selection/SongTerm.cs)，如 `key=4 bpm>=150 stars<6 length>=1:30`。键数可写 `key` 或 `keys`，星级可写 `stars`、`star` 或 `sr`。另可比较 `cs`、`ar`、`od`、`hp`。时长可写秒数，缺失字段不参与数值匹配 |
| 故事板 | 右上角显示菜单可切换[故事板与背景视频](storyboard.md)并调节曲绘暗度 |
| 图包 | Tab 切换普通列表和图包。点图包卡、按 →、按 Enter 或点 OPEN 展开。点左侧曲目可直达相应难度 |
| 收藏和随机 | F 收藏整组。F2 随机，Shift + F2 恢复之前的歌和难度 |
| 看成绩 | 在左侧滚动、拖动或点箭头查看历史，点标题旁的排序切换分数和时间。金色月桂标识最高分。带回放的行可点击[观看本局](replays.md) |
| 调校、练习与编辑 | 顶栏游玩设置或 **F5**。操作见[功能地图](studio.md) |
| 个人数据与在线 | 右上角头像查看本机数据，顶栏[在线](online.md)可登录、开房和查看同规则榜单 |
| 曲绘和试听 | 点画面中央或按 V 查看完整封面。Esc 返回。空格或 P 播放和暂停，悬停底栏查看时间，拖动跳转，M 静音 |
| 速度 | F1 打开 Mod，点底栏倍速可选 0.75、1、1.25、1.5 倍。同一面板可改下落流速，默认快捷键 F3 / F4 |
| 判定 | F6 或底栏的[判定规则](judgement.md)可按 OD / RANK 智能转换，编辑偏早、偏晚及松键窗口。Esc 取消 |

可改绑项跟随[快捷键设置](ui.md#快捷键)。歌曲详情常驻左上角，TAP 与 HOLD 分别表示单键和长条。使用谱面已有的星级，无星级时按格式显示 OD 或 LV，缺失值显示短横线。

## 图包

进入 PLAY 后按 **O** 选来源，也可拖入一个文件或目录。用 **Tab** 浏览[图包索引](../../src/Library/Selection/SongPacks.cs)。右上角可按来源、4K / 7K 筛选，关键词同时匹配包名与包内谱面。

- 目录按所选根目录下的第一层子目录分组。根目录散谱归入同名图包，目录只含一个压缩包时只列该压缩包。
- 压缩包按最外层文件分组。通用 ZIP 支持一层内包，曲绘、试听、开局按内包分别读取。支持的扩展名和限额见[谱面格式](charts.md)。
- 打开 stable 安装目录、Songs、collection.db 或 lazer 数据目录、client.realm 可读取 osu! 收藏夹。只展示能匹配到的可玩难度，按首次出现的歌曲顺序合并重复项。与本机 F 收藏分开。lazer 谱集也可单独筛选。

[左侧列表](../../game/pages/song_select/pack_summary.gd)复用五行，滚轮逐首滚动，底部箭头翻页。点曲目会直接选中包内对应难度。展开后顶栏会显示包名，点包名或在清空搜索后按 Esc 返回图包。Tab 返回普通列表时恢复原搜索、键数和难度。独立预览含八个图包样例。

## 组件与数据

[选曲页](../../game/pages/song_select/song_select.gd)组合控件并转发开局和导航意图。修改具体行为时按以下入口定位。

| 任务 | 状态与入口 |
| --- | --- |
| 打开来源、筛选和回放 | [文件选择框](../../game/pages/song_select/source_dialog.gd)配置格式和目录模式。[曲库请求](../../game/pages/song_select/catalog_browser.gd)协调扫描、搜索防抖和待打开的回放，等列表稳定后才转发回放请求。 |
| 切换列表和图包 | [导航](../../game/pages/song_select/navigation.gd)保存各层的搜索、键数、排序和返回位置。[随机历史](../../game/pages/song_select/shuffle.gd)记录最近 50 次跳转，换列表时清空。 |
| 更新界面 | [工具栏](../../game/pages/song_select/bars.gd)管理按钮和提示。[曲绘](../../game/pages/song_select/artwork.gd)选择封面、内置波形和全图模式。[详情](../../game/pages/song_select/details.gd)转发成绩区操作。 |

1. [游玩页](../../game/pages/play/play.gd)连接 [SongSelect](../../game/pages/song_select/song_select.gd)、曲库、试听、Mod 和开局。[SongCatalog](../../game/bridge/SongCatalog.cs)异步[挂载多来源](library.md#正式选曲)、接收文件变动，通过 [SongIndex](../../src/Library/Selection/SongIndex.cs)按曲组查询。搜索保留仍可见的当前难度。替换曲库时取消旧查询并清空旧索引。
2. [歌曲列表](../../game/pages/song_select/carousel.gd)复用七张歌曲卡和五个难度行。[SongCovers](../../game/bridge/SongCovers.cs)并行解码最多两张图，保留 24 张缩略图和 2 张背景的缓存。曲绘读取支持普通文件和曲包内 PNG、JPEG、WebP，体积与尺寸上限见 [SongArtwork](../../src/Library/Selection/SongArtwork.cs)。[背景](../../game/pages/song_select/wallpaper.gd)只接受当前谱面的加载结果，缺图时回退到皮肤或默认背景。
3. [底栏播放器](../../game/pages/song_select/transport.gd)在选择稳定后请求 [SongPreview](../../game/bridge/SongPreview.cs)。[PreviewSession](../../src/Runtime/Audio/PreviewSession.cs)串行交接共用音频设备和[临时音轨](../../src/Library/TrackFiles.cs)，切换同一音轨的难度时可保留位置。开局或返回首页先等试听停止。内置曲目使用已有波形，外部曲目使用[音符密度](../../src/Runtime/Play/ChartPreview.cs)。没有成绩时，[按键预览](../../game/pages/song_select/keys.gd)跟随试听时钟显示该难度的音符，不产生判定。
4. [PlayBridge](../../game/bridge/PlayBridge.cs)在实际开局时更新最近游玩，在正常通过并结算后追加成绩。练习、观看回放、自动演奏、失败和中途退出不计入。[SongHistory](../../src/Library/Selection/SongHistory.cs)把收藏和最近 500 个曲组保存在 `user://song-select/shelves.json`，成绩按谱面内容摘要和难度编号写入 `scores.jsonl`。[成绩区](../../game/pages/song_select/scores.gd)每屏七条，记录包含分数、准确率、最大连击、时间、完整 Mod 参数、判定规则、时长、难度和回放编号。当前仅展示本机游戏成绩。

## 快速验证

- `godot --headless --path game --script ../tests/SongSelect/catalog_browser.gd` 运行[异步选曲短测](../../tests/SongSelect/catalog_browser.gd)，覆盖启动时打开回放、搜索期间替换回放和空列表。
- `dotnet run --project tests/Play -- --selection` 运行[数据和试听短测](../../tests/Play/SelectionChecks.cs)及[目录、stable 收藏夹、ZIP 内 OSZ 读图和开局测试](../../tests/Play/PackChecks.cs)。`dotnet run --project tests/Scan` 包含 [lazer 临时库与收藏夹](../../tests/Scan/LazerFixture.cs)。
- `godot --headless --path game --script ../tests/SongSelect/page.gd` 运行[页面短测](../../tests/SongSelect/page.gd)，覆盖切歌、难度收放、成绩和图包翻页、来源筛选、包内选曲与返回、随机撤销、空列表恢复、全图模式和倍速面板。
- Windows x64 Debug 已验证 2K 样例、内置谱、外部 lazer 谱集、stable 样本收藏夹、ZIP 内 OSZ 双击开局和返回、试听控制及单音符静音短局结算回写。Windows x64 独立包另用隔离的单音符 4K 谱验证选曲、开局、满分和回放写入。Android 模拟器已验证 7K 触控选择和返回。听感及真机多指待测。
