# 本地记录与外部回放

[项目地图](../../MAP.md) · [选曲](song-select.md) · [游玩](play.md) · [谱面格式](charts.md)

## 本地记录

手动通过后，点结算分析中的观看按钮，或点左侧带回放的本机成绩。暂停时可选 0.5× 到 2×。观看、练习、自动演奏和失败不新增成绩。回放依赖原谱与音轨。

- [录制缓存](../../src/Runtime/Play/RoundPlan.cs)在开局前分配，最多 200 万条输入。记录按下、松开和暂停续按掩码。溢出时提示本局无法保存回放，仍可保存成绩。
- [ReplayStore](../../src/Library/Selection/ReplayStore.cs)在 `user://song-select/replays` 下写入带完整性校验的 YNR 文件，再用唯一编号关联本机成绩。回读核对谱面内容和难度、键数、时间顺序和判定配置。校验用于检测损坏。
- 7 轨及以下保留 YNR1。更宽的 [BMS 布局](charts.md#bms)使用 YNR2，支持 16 轨和完整续按掩码。手动盘和自动盘成绩按实际轨数分开，旧自动盘回放按原布局打开。
- 本地记录存的是已映射的判定时间，观看时恢复原来的有效偏移。外部格式才按谱面文件的时间原点折算。倍速改变播放速度，保持输入在同一谱面时刻生效。测试见 [StudioChecks](../../tests/Play/StudioChecks.cs)。

## Windows 导入外部回放

在选曲页打开包含原谱和音频的曲库或曲包，再从顶部来源菜单选 **导入回放**，也可直接拖入一份文件。首页单独拖入回放会先恢复上次曲库。也可[同时拖入原谱和回放](library.md#拖拽导入)，待曲库就绪后匹配第一份回放。匹配范围是当前打开的曲库，不受搜索、收藏和键数筛选影响。找不到时先检查谱面版本和音频是否可用。仅支持可玩的 4K / 7K 难度。

| 文件 | 本局判定 | 匹配与限制 |
| --- | --- | --- |
| [osu!mania .osr](../../src/Import/Replays/OsuReplay.cs) | stable 或 lazer，使用 CL 的 lazer 回放选 stable | 原谱 MD5。读取版本、传统 Mod 位和 lazer 附加配置，支持常见固定变速、镜像、OD。随机、双打、转键、动态变速等不支持 |
| [Malody Key .mr](../../src/Import/Replays/MalodyReplay.cs) | Malody PC，读取回放 A–E 档 | 4.x 布局，按 .mc 原文件 MD5 匹配。支持 Flip、Dash、Rush、Slow，不支持 Luck |
| [Quaver .qr](../../src/Import/Replays/QuaverReplay.cs) | Quaver Standard | 按 .qua 原文件 MD5、键数匹配。支持带头的 None 至 0.0.3，含固定变速、镜像和去长条。文件没有自定义窗数据 |
| [Etterna InputData](../../src/Import/Replays/EtternaReplay.cs) | Etterna J4 | v3 的 S 加 40 位十六进制分数键、压缩文件末尾加 z，也可打开 .gz 或 .ettr。按每个难度的 ChartKey 匹配。文件不含判定等级。仅有命中偏差的旧 Replays / ReplaysV2 无完整按下和抬起，不能播放 |

回放按录制的键位自动播放，Esc 暂停和继续，重试会从头重播。回到选曲后保留原先的 Mod 和判定偏好。结算来自本地重新判定，不能用于核验原客户端分数。部分视觉、挑战和血条 Mod 不还原。导入仅供本次观看，未复制或存档回放。

## 实现与验证

- [选曲页](../../game/pages/song_select/song_select.gd)发出观看请求。[PlayBridge](../../game/bridge/PlayBridge.cs)在开局准备阶段调用 [ReplayFiles](../../src/Library/ReplayFiles.cs)，由 [ReplayReader](../../src/Import/Replays/ReplayReader.cs)在后台解析。文件和解压数据各限 32 MiB，上限 100 万条按键事件。压缩流由 SharpCompress 和 .NET GZipStream 读取。
- [ChartReader](../../src/Import/ChartReader.cs)和 [SimfileRows](../../src/Import/SimfileRows.cs)在扫描时保留外部匹配标识。Etterna 依据[非空行和 BPM](https://github.com/etternagame/etterna/blob/master/src/Etterna/Models/StepsAndStyles/Steps.cpp)生成难度键，再按[录制偏移](https://github.com/etternagame/etterna/blob/master/src/Etterna/Models/HighScore/Replay.cpp)对齐原谱。特殊行、变拍舍入和编辑过的谱面可能无法匹配。
- [PlayReplay](../../src/Core/Play/PlayReplay.cs)保留源时间戳和判定快照。[PlaySession](../../src/Runtime/Play/PlaySession.cs)使用解码后谱面的 `ReplayOffsetMs` 对齐时间，包括 osu! v5 之前的 24 ms 修正和 Etterna 的谱面偏移。按音频时钟推进输入游标，与手动输入共用 [Judgement](../../src/Core/Play/Judgement.cs)。Quaver 标准档参考 [Quaver.API](https://github.com/Quaver/Quaver.API/blob/master/Quaver.API/Maps/Processors/Scoring/ScoreProcessorKeys.cs)，沿用本项目的分数显示。
- `dotnet run --project tests/Play -- --replay` 运行[回放短测](../../tests/Play/ReplayChecks.cs)，可追加本机回放路径做读取检查。四种格式用构造样例验证，另抽读 6 份真实 .osr。Windows Godot .NET 已验证选曲页文件选择和拖放请求，用一张 4K 长条短谱静音检查首页拖入、恢复曲库、切换判定、结算、个人成绩隔离和返回选曲。其他三种格式尚未对照真实客户端回放，移动端未验证。
