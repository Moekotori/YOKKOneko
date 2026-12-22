# 选曲页

[项目地图](../../MAP.md) · [UI 与快捷键](ui.md) · [曲库](library.md) · [谱面格式](charts.md) · [开局与结算](play.md) · [Mod](mods.md) · [素材](../art/song-select.md)

## 打开与操作

- Windows 正式入口为[启动游戏](../../启动游戏.bat) → 首页 **PLAY**。默认列出两首内置歌曲，每首都有 4K、7K。按 **O** 或点左上角文件夹可打开单谱、曲包、目录或切回内置曲目。也可直接往选曲页拖入一个文件或目录。
- [预览选曲](../../预览选曲.bat) 或 `./scripts/preview.ps1 -SongSelect` 打开 2560×1440 独立样例。在 Godot 4.6.3 .NET 里可选中[开发场景](../../game/dev/song_select_preview.tscn)按 F6。样例将九首歌、二十五张谱和模拟成绩传给[正式场景](../../game/pages/song_select/song_select.tscn)，不扫描曲库、启用原生音频或写入玩家记录。试听、开局和真实成绩走 Windows 正式入口。

| 操作 | 默认方式 |
| --- | --- |
| 选曲 | 上下键、滚轮、拖动或点歌曲卡片。左右键或点展开行切换难度。Enter 或右下角 PLAY 开局 |
| 找歌 | 按 / 聚焦搜索。支持曲名、艺人、谱师、难度、格式等多个关键词。顶栏切换全部、收藏、最近游玩，右上角切换键数或排序 |
| 收藏和随机 | F 收藏整组。F2 随机，Shift + F2 恢复之前的歌和难度 |
| 看成绩 | 在左侧滚动、拖动或点箭头查看历史，点标题旁的排序切换分数和时间。金色月桂标识最高分 |
| 曲绘和试听 | 点画面中央或按 V 查看完整封面。Esc 返回。空格或 P 播放和暂停，拖动底栏进度，M 静音 |
| 速度 | F1 打开 Mod，点底栏倍速可选 0.75、1、1.25、1.5 倍。同一面板可改下落流速，默认快捷键 F3 / F4 |

可改绑项跟随[快捷键设置](ui.md#快捷键)。歌曲详情常驻左上角，TAP 与 HOLD 分别表示单键和长条。使用谱面已有的星级，无星级时按格式显示 OD 或 LV，缺失值显示短横线。

## 组件与数据

1. [游玩页](../../game/pages/play/play.gd)连接 [SongSelect](../../game/pages/song_select/song_select.gd)、曲库、试听、Mod 和开局。[SongCatalog](../../game/bridge/SongCatalog.cs)异步扫描并通过 [SongIndex](../../src/Library/Selection/SongIndex.cs)按曲组查询。搜索保留仍可见的当前难度。替换曲库时取消旧查询并清空旧索引。
2. [歌曲列表](../../game/pages/song_select/carousel.gd)复用七张歌曲卡和五个难度行。[SongCovers](../../game/bridge/SongCovers.cs)并行解码最多两张图，保留 24 张缩略图和 2 张背景的缓存。曲绘读取支持普通文件和曲包内 PNG、JPEG、WebP，体积与尺寸上限见 [SongArtwork](../../src/Library/Selection/SongArtwork.cs)。[背景](../../game/pages/song_select/wallpaper.gd)只接受当前谱面的加载结果，缺图时回退到皮肤或默认背景。
3. [底栏播放器](../../game/pages/song_select/transport.gd)在选择稳定后请求 [SongPreview](../../game/bridge/SongPreview.cs)。[PreviewSession](../../src/Runtime/Audio/PreviewSession.cs)串行交接共用音频设备和[临时音轨](../../src/Library/TrackFiles.cs)，切换同一音轨的难度时可保留位置。开局或返回首页先等试听停止。内置曲目使用已有波形，外部曲目使用[音符密度](../../src/Runtime/Play/ChartPreview.cs)。没有成绩时，[按键预览](../../game/pages/song_select/keys.gd)跟随试听时钟显示该难度的音符，不产生判定。
4. [PlayBridge](../../game/bridge/PlayBridge.cs)在实际开局时更新最近游玩，在正常通过并结算后追加成绩。自动演奏、失败和中途退出不计入。[SongHistory](../../src/Library/Selection/SongHistory.cs)把收藏和最近 500 个曲组保存在 `user://song-select/shelves.json`，成绩按谱面内容摘要和难度编号写入 `scores.jsonl`。[成绩区](../../game/pages/song_select/scores.gd)每屏七条，记录包含分数、准确率、最大连击、时间和 Mod。当前仅展示本机游戏成绩。

## 快速验证

- `dotnet run --project tests/Play -- --selection` 运行[数据和试听短测](../../tests/Play/SelectionChecks.cs)，使用临时记录目录与测试音频时钟。
- `godot --headless --path game --script ../tests/SongSelect/page.gd` 运行[页面短测](../../tests/SongSelect/page.gd)，覆盖切歌、切难度、成绩排序与翻页、随机撤销、空列表恢复、全图模式和倍速面板。
- Windows x64 Debug 已验证 2K 样例、内置谱、外部 lazer 曲库、试听控制、开局和单音符静音短局结算回写。完整曲目听测、移动端触控与导出包待验证。
