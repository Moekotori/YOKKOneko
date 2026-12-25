# 谱面格式与音符转换

[返回项目地图](../../MAP.md) · [曲库与同步](library.md) · [Windows 开局](play.md#windows-开局)

在 Windows 的 PLAY 选曲页打开谱面、曲包或曲库，也可以一次拖入一个文件或目录。输入 `osu`、`Malody`、`Quaver`、`Etterna`、`BMS` 可按来源搜索，也可与曲名和 `4K` 或 `7K` 组合。保留谱面和音频的相对目录结构，曲包无需手动解压。

首页也可直接拖入单谱、`.osb`、`.osz`、`.mcz`、`.qp` 或可识别的 osu! 曲库目录和数据库，自动进入对应选曲列表。普通目录、`.zip` 和 `.smzip` 在首页仍用于[皮肤导入](skins.md)，导入这些来源的谱面请先进入 PLAY。

| 来源 | 单谱 | 曲包 | 可玩范围与转换入口 |
| --- | --- | --- | --- |
| osu!mania | `.osu` | `.osz` | [OsuReader](../../src/Import/OsuReader.cs) 读取 Mode 3，处理长条、[变速与叠键](play.md#osumania-变速与叠键)、旧版时间偏移和[自定义采样](../../src/Import/OsuSamples.cs)。旧 mania 滑条按长度、重复、BPM 和 SV 换算长条，[转盘](../../src/Import/OsuSpinnerLanes.cs)按谱面参数确定轨道。内嵌事件和共享 `.osb` 见[故事板与视频](storyboard.md)。也可只读打开 [stable 与 lazer 曲库](library.md)。 |
| Malody Key | `.mc` | `.mcz` | [MalodyReader](../../src/Import/MalodyReader.cs) 读取 Key 模式、零起始列、分数拍、跨变拍长条、scroll / sv、曲绘和原文曲名。最后一条无列的 type 1 音频事件作为主曲，其拍点时间和 offset 一起从音符时间扣除。 |
| Quaver | `.qua` | `.qp` | [QuaverDocument](../../src/Import/QuaverDocument.cs) 用 YAML 事件读取 Keys4 / Keys7。[QuaverReader](../../src/Import/QuaverReader.cs) 解析单音、长条、地雷、自定义采样和时间轴音效。分组、停速、负速和旧版归一化见 [Quaver 变速](play.md#quaver-变速)。 |
| Etterna / StepMania | `.sm`、`.ssc` | `.smzip`、`.zip` | [SimfileReader](../../src/Import/SimfileReader.cs) 按实际列数选择难度，支持 NOTES 和 NOTES2。SSC 难度可以有独立音乐、偏移和时间表。[SimfileRows](../../src/Import/SimfileRows.cs) 处理跨小节长条、滚条、地雷、抬键、假音符和键音索引。 |
| BMS | `.bms`、`.bme`、`.bml` | `.zip` | [BmsReader](../../src/Import/BmsReader.cs) 读取单侧键盘谱，支持[自动转盘、分层伴奏与纯键音](#bms)。 |

通用 `.zip` 可混放这五类散谱，也可包含一层 `.osz`、`.mcz`、`.qp`、`.smzip` 或 `.zip`。[图包](song-select.md#图包)按最外层文件展示，扫描和读取时限额见[曲库地图](library.md)。专用曲包只读取对应格式。暂不支持 7z、RAR。

除 BMS 外，选曲仅显示带独立 MP3、Ogg Vorbis 或 WAV 主音轨的 4K / 7K 无转盘键谱。SM / SSC 缺少 MUSIC 标签时，仅在同目录恰有一个可用音频文件的情况下自动匹配。osu!mania 和 BMS 的普通单音和长条支持同轨重叠，每组连续重叠最多 4,096 个物件。暂不支持 osu!standard 自动转谱和 Malody jump。

## BMS

[判定智能转换](judgement.md#转换依据) 读取 `#RANK` 和原始键数。`#PLAYLEVEL` 只表示谱面等级，不能代替判定难度。

- 首页拖入单谱，或在 PLAY 打开目录和 ZIP。4K、7K 直接使用对应布局。出现第 5 键但没有第 6、7 键的普通 BMS 按 5K 读入，使用 7K 中间五轨，可搜 `BMS 5K`。BME 默认 7K。转盘自动发声，不参与判定，详情标记 AUTO-SCR。双侧谱仅索引。
- [语法](../../src/Import/BmsDocument.cs)支持 UTF-8、CP932、BASE 62、SETRANDOM 和嵌套条件，RANDOM 固定取 1，最多 25 万个事件。重复行同位置取最后一个非零物件，01 伴奏通道保留叠加。按小节倍率、03 / 08 BPM、09 STOP 换算时间。同拍先变速，物件落在停顿前，SC 只改变滚动。支持 LNOBJ、成对长条、LNTYPE 2 连续格和 D 通道地雷。长条不同编号的尾音按谱面时间自动播放。参见 [BMS command memo](https://hitkey.nekokan.dyndns.info/cmds.htm)。
- [试听](../../src/Library/TrackFiles.cs)优先使用 PREVIEW 或同目录 preview 音频，否则把键音也加入试听。[开局](../../src/Library/PlayFiles.cs)按相对路径解析 WAV、Ogg Vorbis、MP3，可用同名不同后缀，最多 4096 个文件、合计 256 MiB。完全缺少所需采样会报错。唯一从零开始的伴奏可直接播放，其余由 [Windows 预混](../../platform/windows/Audio/Decoding/BmsMix.cs)在后台生成临时 48 kHz 双声道 WAV，最长 10 分钟，累计混音量上限为 80 分钟单路音频。键音仍由击打触发。退出时释放临时文件。
- [BGA](../../src/Import/BmsImages.cs)将 04、07 通道图片交给故事板，可传入首段视频。未实现手动转盘、双侧游玩、隐形键、逐雷伤害、CN / HCN 专用计分、多段视频切换和 BMSON。使用当前游戏判定配置。

## 扫描、开局与时间

1. [ChartReader.ReadAll](../../src/Import/ChartReader.cs) 返回摘要。[ChartIndexer](../../src/Library/ChartIndexer.cs) 为同一文件的难度共用内容哈希。`DifficultyIndex` 从零开始，保留原始块位置。跳过其他键数、损坏的难度时不重排后续编号。损坏的块通过扫描问题列表报告。
2. [PlayFiles.Open](../../src/Library/PlayFiles.cs) 校验所选文件并传入原始编号。[ChartBody](../../src/Import/ChartBody.cs) 只为本次开局构造音符、滚动时间表和采样索引。[PlayChart](../../src/Core/Play/PlayChart.cs) 在开局前检查轨道重叠、时间和数量。每个难度最多 25 万个物件。
3. [BeatTimeline](../../src/Import/BeatTimeline.cs) 用双精度在拍点间换算时间，最后才将音符头尾取整到毫秒。[SimfileTiming](../../src/Import/SimfileTiming.cs) 将 OFFSET 秒转换为负的毫秒偏移。DELAY 在该行之前，STOP 在该行之后。WARPS 跳过区间，FAKES 排除判定。SCROLLS 和 SPEEDS 只影响显示。旧 SM 的负停顿和负 BPM 会转换为跳拍。
4. 各来源共用 [Neko 判定和计分](play.md#工作路径)。白色上箭头在松键时判定。黄色条纹表示滚条，从头到尾每隔最多 500 谱面毫秒再按一次。红色叉号表示地雷，在判定点仍按住或在其 Perfect 窗内误按会记 Miss。避开地雷不加连击，也不计入最终准确率分母。按键更接近地雷后的正常音符时，优先判定后者。

## 采样与资源

- [ChartArchive](../../src/Library/ChartArchive.cs) 以成员所在目录为基准查找资源，拒绝绝对路径和上级目录。压缩包最多 10 万项。主曲和采样只在需要时由 [TrackFiles](../../src/Library/TrackFiles.cs) 写到随机命名的临时文件，重试复用，退出释放。lazer 开局按[谱集 ID](../../src/Library/LazerFiles.cs)查找实际用到的采样。
- 除 BMS 外，每局最多索引 512 个采样文件，单个上限 16 MiB，合计 64 MiB。音频引擎另有限制解码时长和常驻容量。[ChartSoundBank](../../src/Runtime/Play/ChartSoundBank.cs) 与[皮肤音效](../../src/Runtime/Skins/SkinSoundBank.cs)共用已准备的采样。缺失键音可回退到皮肤。独立音效按播放时钟在主线程更新时触发，每次最多 128 项，精度受帧时间影响。恢复不重播已触发音效，重试重置游标。

## 快速验证

- `dotnet run --project tests/Play -- --bms` 检查[谱面、曲包和暂停恢复](../../tests/Play/BmsChecks.cs)。`dotnet run --project tests/AudioSmoke -- --bms` 离线检查[脉冲位置、伴奏叠加和试听](../../tests/AudioSmoke/BmsMixChecks.cs)。Windows Godot 无界面静音验证了自制 5K 带转盘谱的拖入、试听、开局、暂停、继续、重试和返回。未验证真实曲包听感、视频播放或移动端。

- 仓库根目录执行 `dotnet run --project tests/Play`。[格式样本](../../tests/Play/FormatChecks.cs) 覆盖混合目录、曲包、多难度缓存、错误隔离、时间换算、特殊音符、变帧率回放、采样和释放。另见 [lazer 只读采样测试](../../tests/Scan/LazerFixture.cs) 和[曲库短测命令](library.md#快速验证)。
- Windows x64 Debug 的 Godot 无界面静音验证使用五个自制曲包，覆盖四种格式、七个难度的拖入、试听、开局、暂停和返回。另对照 osu!lazer 的四个转换样例，核对了 1,434 个音符的轨道与头尾时间。未覆盖所有客户端版本、完整曲库、听感、导出和移动真机。

格式参考见 [osu! 文件格式](https://github.com/ppy/osu-wiki/blob/master/wiki/Client/File_formats/osu_(file_format)/en.md)、[Malody 数据结构](https://prefixaut.github.io/rconv/rconv/malody.html)、[Quaver.API](https://github.com/Quaver/Quaver.API/blob/master/Quaver.API/Maps/Qua.cs)、[Etterna 时间表](https://github.com/etternagame/etterna/blob/master/src/Etterna/Models/Misc/TimingData.cpp)及 [StepMania 旧谱加载](https://github.com/stepmania/stepmania/blob/5_1-new/src/NotesLoaderSM.cpp)。
