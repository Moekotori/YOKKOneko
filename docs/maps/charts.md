# 谱面格式与音符转换

[返回项目地图](../../MAP.md) · [曲库与同步](library.md) · [Windows 开局](play.md#windows-开局)

在 Windows 的 PLAY 选曲页打开谱面、曲包或曲库，也可从首页或选曲页[批量拖入文件和目录](library.md#拖拽导入)。输入 `osu`、`Malody`、`Quaver`、`Etterna`、`BMS` 可按来源搜索，也可与曲名和 `4K` 或 `7K` 组合。保留谱面和音频的相对目录结构，曲包无需手动解压。

可直接拖入下表中的单谱和曲包、`.osb`、普通谱面目录或 osu! 曲库目录和数据库。`.zip`、`.smzip` 与普通目录会根据其中的文件名区分谱面和[皮肤](skins.md)。

| 来源 | 单谱 | 曲包 | 可玩范围与转换入口 |
| --- | --- | --- | --- |
| osu!mania | `.osu` | `.osz` | [OsuReader](../../src/Import/OsuReader.cs) 读取 Mode 3，处理长条、[变速与叠键](play.md#osumania-变速与叠键)、旧版时间偏移和[自定义采样](../../src/Import/OsuSamples.cs)。旧 mania 滑条按长度、重复、BPM 和 SV 换算长条，[转盘](../../src/Import/OsuSpinnerLanes.cs)按谱面参数确定轨道。内嵌事件和共享 `.osb` 见[故事板与视频](storyboard.md)。也可只读打开 [stable 与 lazer 曲库](library.md)。 |
| Malody Key | `.mc` | `.mcz` | [MalodyReader](../../src/Import/MalodyReader.cs) 读取 Key 模式、零起始列、分数拍、跨变拍长条、scroll / sv、曲绘和原文曲名。最后一条无列的 type 1 音频事件作为主曲，其拍点时间和 offset 一起从音符时间扣除。 |
| Quaver | `.qua` | `.qp` | [QuaverDocument](../../src/Import/QuaverDocument.cs) 用 YAML 事件读取 Keys4 / Keys7。[QuaverReader](../../src/Import/QuaverReader.cs) 解析单音、长条、地雷、自定义采样和时间轴音效。分组、停速、负速和旧版归一化见 [Quaver 变速](play.md#quaver-变速)。 |
| Etterna / StepMania | `.sm`、`.ssc` | `.smzip`、`.zip` | [SimfileReader](../../src/Import/SimfileReader.cs) 按实际列数选择难度，支持 NOTES 和 NOTES2。SSC 难度可以有独立音乐、偏移和时间表。[SimfileRows](../../src/Import/SimfileRows.cs) 处理跨小节长条、滚条、地雷、抬键、假音符和键音索引。 |
| BMS | `.bms`、`.bme`、`.bml`、`.bmson` | `.zip` | [BMSON](#bmson) 和 [BmsReader](../../src/Import/BmsReader.cs) 支持[单侧和双侧转盘、分层伴奏与纯键音](#bms)。 |

通用 `.zip` 可混放这五类散谱，也可包含一层 `.osz`、`.mcz`、`.qp`、`.smzip` 或 `.zip`。[图包](song-select.md#图包)按最外层文件展示，扫描和读取时限额见[曲库地图](library.md)。专用曲包只读取对应格式。暂不支持 7z、RAR。

除 BMS 外，选曲仅显示带独立 MP3、Ogg Vorbis 或 WAV 主音轨的 4K / 7K 无转盘键谱。SM / SSC 缺少 MUSIC 标签时，仅在同目录恰有一个可用音频文件的情况下自动匹配。osu!mania 和 BMS 的普通单音和长条支持同轨重叠，每组连续重叠最多 4,096 个物件。暂不支持 osu!standard 自动转谱和 Malody jump。

## BMS

[判定智能转换](judgement.md#转换依据) 读取 `#RANK` 和原始键数。`#PLAYLEVEL` 只表示谱面等级，不能代替判定难度。

在首页或 PLAY 拖入单谱、目录或 ZIP。选曲切到全部键数，搜 `BMS scratch` 或 `转盘` 找盘谱，搜 `BMS DP`、`10K`、`14K` 找双侧谱。普通 BMS 按实际键道推断 4K、5K 或 7K，BME 默认 7K。双侧谱每边取 5 或 7 键。[布局](../../src/Core/Play/BmsLayout.cs)将单盘放在左侧，双盘放在最外侧，镜像和随机按左右两组分别处理，保留盘位。

- **手动盘默认开启**。单盘按 **Z**，4K 和 7K 用原键位，5K 用 7K 中间五键。双盘按 **A** 和 **单引号**。左右两组的 7 键依次为 `Z S X D C F V` 和 `M K , L . ; /`，10K 各取中间五键。旧配置有冲突时以[快捷键面板](ui.md#快捷键)显示为准。
- **打盘**可点按盘轨、按键或上下滚动鼠标滚轮。双盘按鼠标所在半屏分配滚轮。长盘可按住键、保持触摸或持续转动。[转盘轴](../../game/gameplay/ScratchControls.cs)默认关闭。开局前接好控制器，在首页设置 → 快捷键 → BMS 转盘选择 X、Y、RX 或 RY。双设备各取同一轴，单设备右盘取配对轴（X 与 Y、RX 与 RY）。停转 100 毫秒后松开。
- **自动打盘**会把盘音加入伴奏，盘轨不参与判定。详情标记 AUTO-SCR，[成绩和回放](replays.md#本地记录)按布局区分。联机对局和纯盘谱保留手动盘。非 4 / 7 轨使用内置轨道外观，编辑器只按自动盘打开单侧谱。
- [语法](../../src/Import/BmsDocument.cs)支持 UTF-8、CP932、BASE 62、SETRANDOM 和嵌套条件，RANDOM 固定取 1，最多 25 万个事件。重复行同位置取最后一个非零物件，01 伴奏通道保留叠加。按小节倍率、03 / 08 BPM、09 STOP 换算时间。同拍先变速，物件落在停顿前，SC 只改变滚动。16 / 26 是普通盘，56 / 66 是长盘。支持 LNOBJ、成对长条和 LNTYPE 2 连续格。长条不同编号的尾音按谱面时间自动播放。3x / 4x 隐形物件改变空按键音，D / E 通道地雷按谱面数值扣血，命中时触发 WAV00。参见 [BMS command memo](https://hitkey.nekokan.dyndns.info/cmds.htm)。
- [试听](../../src/Library/TrackFiles.cs)优先使用 PREVIEW 或同目录 preview 音频，否则把键音也加入试听。[开局](../../src/Library/PlayFiles.cs)按相对路径解析 WAV、Ogg Vorbis、MP3，可用同名不同后缀，最多 4096 个文件、合计 256 MiB。完全缺少所需采样会报错。唯一从零开始的伴奏可直接播放，其余由 [Windows 预混](../../platform/windows/Audio/Decoding/BmsMix.cs)在后台生成临时 48 kHz 双声道 WAV，最长 10 分钟，累计混音量上限为 80 分钟单路音频。键音仍由击打触发。退出时释放临时文件。
- [BGA](../../src/Import/BmsImages.cs)的 04 背景层和 07 叠加层可独立[切换多段视频与图片](storyboard.md)。06 通道支持失误图片。选用 [BMS 判定](judgement.md)时，LNMODE 2 / 3 头尾分别计分，长盘可反转收尾。LNMODE 3 还按持续按住或松开的时间调整血量。

## BMSON

- 直接拖入 `.bmson`，或在 PLAY 打开目录、ZIP。选曲切到全部键数，搜 `BMSON`，也可组合 `scratch`、`DP`、`9K`。[导入器](../../src/Import/BmsonReader.cs)按 [BMSON 1.0 规范](https://bmson-spec.readthedocs.io/en/master/doc/index.html)解析 UTF-8 JSON。无 `mode_hint` 时按 beat-7k。beat-5k、7k、10k、14k 用第 8 和 16 列作盘位。popn-5k 用 7K 中间五键，popn-9k 用九个普通键，默认 `A S D F 空格 J K L ;`，可在 BMS 转盘面板改绑。
- [时间轴](../../src/Import/BmsonTiming.cs)按 resolution 将脉冲换算到谱面毫秒，支持变速、同拍多次 STOP、小节线与滚动倍率。[音符](../../src/Import/BmsonNotes.cs)支持长条、隐形键、地雷、同轨同拍合并和自动盘。judge_rank 百分比近似到游戏现有判定档，血条沿用本局配置。长条模式按整谱处理，混合长条类型尚未逐条区分。
- sound_channels 的 `c` 决定继续读取原音轨或从头播放。同一通道的和弦共用一份切片，多个通道同位置可叠加。[切片准备](../../src/Runtime/Play/ChartSlices.cs)在开局前完成，键音与[试听混音](../../platform/windows/Audio/Decoding/BmsMix.cs)使用同一套[采样边界](../../platform/windows/Audio/Decoding/SampleRanges.cs)。单次击打最多播放 60 秒。BGA 按 bga_header 找素材，支持背景、叠加层和失误图片。

## 扫描、开局与时间

1. [ChartReader.ReadAll](../../src/Import/ChartReader.cs) 返回摘要。[ChartIndexer](../../src/Library/ChartIndexer.cs) 为同一文件的难度共用内容哈希。`DifficultyIndex` 从零开始，保留原始块位置。跳过其他键数、损坏的难度时不重排后续编号。损坏的块通过扫描问题列表报告。
2. [PlayFiles.Open](../../src/Library/PlayFiles.cs) 校验所选文件并传入原始编号。[ChartBody](../../src/Import/ChartBody.cs) 只为本次开局构造音符、滚动时间表和采样索引。[PlayChart](../../src/Core/Play/PlayChart.cs) 在开局前检查轨道重叠、时间和数量。每个难度最多 25 万个物件。
3. [BeatTimeline](../../src/Import/BeatTimeline.cs) 用双精度在拍点间换算时间，最后才将音符头尾取整到毫秒。[SimfileTiming](../../src/Import/SimfileTiming.cs) 将 OFFSET 秒转换为负的毫秒偏移。DELAY 在该行之前，STOP 在该行之后。WARPS 跳过区间，FAKES 排除判定。SCROLLS 和 SPEEDS 只影响显示。旧 SM 的负停顿和负 BPM 会转换为跳拍。
4. 各来源共用 [Neko 判定和计分](play.md#工作路径)。白色上箭头在松键时判定。黄色条纹表示滚条，从头到尾每隔最多 500 谱面毫秒再按一次。红色叉号表示地雷，在判定点仍按住或在其 Perfect 窗内误按会记 Miss。避开地雷不加连击，也不计入最终准确率分母。按键更接近地雷后的正常音符时，优先判定后者。

## 采样与资源

- [ChartArchive](../../src/Library/ChartArchive.cs) 以成员所在目录为基准查找资源，拒绝绝对路径和上级目录。压缩包最多 10 万项。主曲和采样只在需要时由 [TrackFiles](../../src/Library/TrackFiles.cs) 写到随机命名的临时文件，重试复用，退出释放。lazer 开局按[谱集 ID](../../src/Library/LazerFiles.cs)查找实际用到的采样。
- 除 BMS 外，每局最多索引 512 个采样文件，单个上限 16 MiB，合计 64 MiB。音频引擎另有限制解码时长和常驻容量。[ChartSoundBank](../../src/Runtime/Play/ChartSoundBank.cs) 与[皮肤音效](../../src/Runtime/Skins/SkinSoundBank.cs)共用已准备的采样。缺失键音可回退到皮肤。独立音效按播放时钟在主线程更新时触发，每次最多 128 项，精度受帧时间影响。恢复不重播已触发音效，重试重置游标。

## 快速验证

- `dotnet run --project tests/Play -- --bms` 检查 [BMSON](../../tests/Play/BmsonChecks.cs) 与 [BMS 谱面、曲包和暂停恢复](../../tests/Play/BmsChecks.cs)。`dotnet run --project tests/AudioSmoke -- --bms` 离线检查[脉冲位置、伴奏叠加和试听](../../tests/AudioSmoke/BmsMixChecks.cs)。Windows 的 [14K 双盘静音短测](../../tests/SongSelect/bms.gd)使用独立 APPDATA 和 `NEKO_ISOLATED_ROUND=1`，通过 Godot .NET `--headless --path game --script ../tests/SongSelect/bms.gd` 检查选曲、左右盘、触控、滚轮、模拟控制器轴与暂停恢复。未验证实体盘控、实际听感或移动真机。视频切换验证见[故事板地图](storyboard.md)。

- 仓库根目录执行 `dotnet run --project tests/Play`。[格式样本](../../tests/Play/FormatChecks.cs) 覆盖混合目录、曲包、多难度缓存、错误隔离、时间换算、特殊音符、变帧率回放、采样和释放。另见 [lazer 只读采样测试](../../tests/Scan/LazerFixture.cs) 和[曲库短测命令](library.md#快速验证)。
- Windows x64 Debug 的 Godot 无界面静音验证使用五个自制曲包，覆盖四种格式、七个难度的拖入、试听、开局、暂停和返回。另对照 osu!lazer 的四个转换样例，核对了 1,434 个音符的轨道与头尾时间。未覆盖所有客户端版本、完整曲库、听感、导出和移动真机。

格式参考见 [osu! 文件格式](https://github.com/ppy/osu-wiki/blob/master/wiki/Client/File_formats/osu_(file_format)/en.md)、[Malody 数据结构](https://prefixaut.github.io/rconv/rconv/malody.html)、[Quaver.API](https://github.com/Quaver/Quaver.API/blob/master/Quaver.API/Maps/Qua.cs)、[Etterna 时间表](https://github.com/etternagame/etterna/blob/master/src/Etterna/Models/Misc/TimingData.cpp)及 [StepMania 旧谱加载](https://github.com/stepmania/stepmania/blob/5_1-new/src/NotesLoaderSM.cpp)。
