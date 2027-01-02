# 谱面格式与音符转换

[返回项目地图](../../MAP.md) · [曲库与同步](library.md) · [Windows 开局](play.md#windows-开局)

在 Windows 的 PLAY 选曲页打开谱面、曲包或曲库，也可从首页、选曲页或段位页[批量拖入文件和目录](library.md#拖拽导入)。输入 `osu`、`Malody`、`Quaver`、`Etterna`、`StepMania`、`BMS`、`BMSON`、`PMS`、`DJMAX`、`O2Jam` 可按来源搜索，也可与曲名和 `4K`、`7K` 或 `9K` 组合。保留谱面和音频的相对目录结构，曲包无需手动解压。

可直接拖入下表中的单谱和曲包、`.osb`、普通谱面目录或 osu! 曲库目录和数据库。`.zip`、`.smzip` 与普通目录会根据其中的文件名区分谱面和[皮肤](skins.md)。

| 来源 | 单谱 | 曲包 | 可玩范围与转换入口 |
| --- | --- | --- | --- |
| osu!mania | `.osu` | `.osz` | [OsuReader](../../src/Import/OsuReader.cs) 读取 Mode 3，处理长条、[变速与叠键](play.md#osumania-变速与叠键)、旧版时间偏移和[自定义采样](../../src/Import/OsuSamples.cs)。旧 mania 滑条按长度、重复、BPM 和 SV 换算长条，[转盘](../../src/Import/OsuSpinnerLanes.cs)按谱面参数确定轨道。内嵌事件和共享 `.osb` 见[故事板与视频](storyboard.md)。也可只读打开 [stable 与 lazer 曲库](library.md)。 |
| Malody Key | `.mc` | `.mcz` | [MalodyReader](../../src/Import/MalodyReader.cs) 读取 Key 模式、零起始列、分数拍、跨变拍长条、scroll / sv、jump、曲绘和原文曲名。最后一条无列的 type 1 音频事件作为主曲，其拍点时间和 offset 一起从音符时间扣除。 |
| Quaver | `.qua` | `.qp` | [QuaverDocument](../../src/Import/QuaverDocument.cs) 用 YAML 事件读取 Keys4 / Keys7。[QuaverReader](../../src/Import/QuaverReader.cs) 解析单音、长条、地雷、自定义采样和时间轴音效。分组、停速、负速和旧版归一化见 [Quaver 变速](play.md#quaver-变速)。 |
| Etterna / StepMania | `.sm`、`.ssc` | `.smzip`、`.zip` | [SimfileReader](../../src/Import/SimfileReader.cs) 按实际列数选择难度，支持 NOTES 和 NOTES2。SSC 难度可以有独立音乐、偏移和时间表。[SimfileRows](../../src/Import/SimfileRows.cs) 处理跨小节长条、滚条、地雷、抬键、假音符和键音索引。 |
| BMS | `.bms`、`.bme`、`.bml`、`.bmson` | `.zip` | [BMSON](#bmson) 和 [BmsReader](../../src/Import/BmsReader.cs) 支持[单侧和双侧转盘、分层伴奏与纯键音](#bms)。 |
| [O2Jam](#o2jam) | `.ojn` | `.zip` | [OjnReader](../../src/Import/O2Jam/OjnReader.cs) 读取 PC 7K 的 EX、NX、HX，自动选用 [O2Jam 判定](judgement.md#o2jam)。 |
| [DJMAX](#djmax) | `.pt`、`.bytes` | `.zip` | [二进制读取](../../src/Import/DjmaxBinary.cs)和[轨道转换](../../src/Import/DjmaxReader.cs)支持未加密的 Online 和 RESPECT 系列键盘谱。 |
| [PMS 九键](#pms) | `.pms` | `.zip` | [PmsChannels](../../src/Import/PmsChannels.cs) 将两种排布映射到九个普通按键，沿用 BMS 的时间轴、采样和背景。 |

通用 `.zip`、`.rar` 和 `.7z` 可混放上表全部格式的散谱，也可包含一层 OSZ、MCZ、QP、SMZIP、ZIP、RAR 或 7z。[选曲页](song-select.md)直接列出包内歌曲，曲绘、试听、开局按内包分别读取。扫描和读取限额见[曲库地图](library.md)。专用曲包只读取对应格式。本地 RAR、7z、ZIP 支持[分卷与加密包](library.md#分卷与加密包)，无需外部解压软件。

osu!mania 和 [SM / SSC](#stepmania) 支持 1K–20K，按原谱键数游玩。Quaver、Malody Key 支持 4K / 7K 无转盘键谱，主音轨可用 MP3、Ogg Vorbis 或 WAV。Windows 上 osu!mania 的 `AudioFilename` 也可明确指定[带音频流的 MP4](audio.md)，背景视频不会自动当作伴奏。osu!mania 和 BMS 的普通单音和长条支持同轨重叠，每组连续重叠最多 4,096 个物件。暂不支持 osu!standard 自动转谱。

## StepMania

拖入 `.sm`、`.ssc`、`.smzip`、`.zip` 或歌曲目录，选「全部」键数，搜 `StepMania 8K` 或 `format=StepMania`。与 Etterna 共用格式分类。重新扫描时，旧索引会补读之前跳过的难度，原文件内的难度编号保持不变。

- 按实际列数使用 1K–20K 普通键位，包括 Dance Single、Solo、Double、Pump、KB7 和其他[列布局](https://github.com/stepmania/stepmania/blob/5_1-new/src/GameManager.cpp#L47-L98)。不套用 BMS 转盘。跳过灯光轨。Routine 的两份[分谱](https://github.com/stepmania/stepmania/blob/5_1-new/src/NoteDataUtil.cpp#L279-L300)各自解析长条，合在同一组轨道上单人游玩，不分玩家计分，无法用单人 Etterna 谱面键匹配回放。
- 有独立 PREVIEW 时从该文件开头试听，开局仍用 MUSIC。缺少 MUSIC 时，声明了 KEYSOUNDS 的谱面按键音和自动采样播放，其他谱面尝试匹配同目录唯一音轨。支持同名 WAV、Ogg、MP3 替代采样。
- [滚动方向](play.md#流速)独立于谱面变速和[判定选择](judgement.md)。使用 YOKKO 的判定配置，可在 F6 选择 Etterna。不会执行谱内攻击指令、主题脚本或 BGCHANGES 演出。仍受同轨重叠和音符时间范围限制。
- [格式短测](../../tests/Play/SimfileLayoutChecks.cs)覆盖合成列宽、Routine、跨小节长条、键音与预览。[Windows 短局](../../tests/SongSelect/stepmania.gd)使用隔离配置和静音 8K SSC。真实曲包、实体舞垫和移动端待验。

## 跨格式变速

[BeatScroll](../../src/Import/BeatScroll.cs) 将拍点转换为滚速、缩放和瞬移。[ScrollTrack](../../src/Core/Play/ScrollTrack.cs) 按时间累加位移。同刻的瞬移合并，精确跳到该时刻时取跳变后的位置。跨越瞬移的长条保留两侧的可见范围。[音符](../../src/Core/Play/Note.cs)保留头尾不足一毫秒的显示偏差，判定和回放仍用原有整数毫秒。实战与[选曲预览](song-select.md#sv-标记)共用投影，CS 忽略滚动效果，保留音符时间。

| 格式 | 读取与表现 |
| --- | --- |
| [osu!mania](play.md#osumania-变速与叠键) 和 [Quaver](play.md#quaver-变速) | 前者按红绿线和主 BPM 换算。后者保留分组、带符号的 SV、SSF 关键帧和旧版归一化。 |
| Malody Key | `scroll` 或 `sv` 调整滚动倍率。`jump` 参考[社区记录](https://note.com/milktea_as_astb/n/ne85e9e76ad20)，以正常速度下的毫秒距离累加正负位移。原版与 V 的差异仍需客户端对照。 |
| Etterna / StepMania | [SimfileTiming](../../src/Import/SimfileTiming.cs) 处理 `SCROLLS`、`SPEEDS`、`STOPS`、`DELAYS` 和 `WARPS`。跳拍时按各段滚动方向保留跨过的距离。按拍或按秒的[缩放过渡](https://github.com/stepmania/stepmania/blob/5_1-new/src/TimingData.cpp#L1073-L1123)在同拍延迟前开始，被打断时从前一目标值开始下一段。明确标为 0.7 以前的 [SSC](https://github.com/stepmania/stepmania/blob/5_1-new/src/NotesLoaderSSC.cpp#L696-L720) 在第二个值大于起拍时按结束拍读取，其他情况按长度读取。 |
| BMS / BME / BML / PMS | [SC 与 SP](https://bemuse.ninja/project/docs/bms-extensions/) 分别引用 `#SCROLLxx` 和 `#SPEEDxx`，前者改变累计位移，后者缩放当前画面。两种通道都接受 `#EXT` 包装。[#BASEBPM](https://hitkey.bms.ms/cmds) 指定显示基准，省略时用起始 BPM。 |
| BMSON 和 DJMAX | BMSON 支持 `bpm_events`、`stop_events` 和 `scroll_events`。DJMAX 的 PT 和 bytes 按文件内的变拍事件滚动。 |

`dotnet run --project tests/Play -- --scroll` 运行[滚动与边界用例](../../tests/Play/BeatScrollChecks.cs)和[旧 SSC 索引迁移](../../tests/Play/SimfileScrollIndexChecks.cs)。用 `--formats` 检查 O2Jam、DJMAX 和散谱、曲包，用 `--bms` 检查 BMS 与 BMSON。Windows 2560×1440 已用静音 Malody 样谱验证正反跳、拖回、进度条和 NSV 开关。合成用例未覆盖全部原客户端和移动设备。

## osu!mania 虚拟音轨

- `AudioFilename` 省略、留空、明确写为 `virtual` 或引用的文件缺失时，[选曲和开局](../../src/Library/PlayFiles.cs)保留非空谱面。原文件名留在索引里，补回主音轨后可通过同步恢复。不会把同目录其他歌曲或键音当作伴奏。
- 按 osu!lazer 的 `WorkingBeatmap.GetVirtualTrack` 规则，取首个物件到最后一个物件结束的时长再加 1 秒。[试听](../../src/Library/TrackFiles.cs)使用虚拟音轨，未指定或超出范围的试听点取时长的 40%。首页自动换歌时跳过虚拟音轨。开局与[回放](replays.md)由[设备时钟](audio.md)驱动，保留可读取的自定义键音和事件采样。
- 支持末音远在 24 小时之后的稀疏谱面。物件时间上限为 `PlayChart.MaxNoteTimeMs`，给时间相加预留整数空间。超过 25 万条小节线时，[计时解析](../../src/Import/OsuTiming.cs)改用可见范围内按需计算，音符时间不变。
- Windows 三库索引中曾因主音频缺失而被过滤的 205 张谱均已通过试听资源、谱面分析与模拟音频时钟开局检查。另用无主音频样例在 Godot 静音短局完成选曲、试听与结算。未逐张试听、完赛或验证移动真机。

## O2Jam

把 `.ojn`、目录或 ZIP 拖入选曲页，选择「格式 → O2Jam」或搜 `劲乐团`、`format=O2Jam 7k`。每个难度按原始编号分别保存成绩和 YOKKO 回放。F6 单独记住 OJN 的[判定选择](judgement.md#o2jam)，EX、NX、HX 是谱面难度，与血条档位分开。

- [谱头和内嵌封面](../../src/Import/O2Jam/OjnReader.cs)按 [OJN 资料](https://open2jam.wordpress.com/the-ojn-documentation/)读取，文本优先 UTF-8，失败回退 CP949。未标明编码且成员名无法按 UTF-8 解码的 OJN ZIP 也可回退 CP949，混合包优先沿用 BMS 的 CP932。
- [事件转换](../../src/Import/O2Jam/OjnPattern.cs)按[通道定义](https://open2jam.wordpress.com/2010/10/05/the-notes-section/)处理小节长度、BPM、七轨单音、跨小节长条、自动伴奏和音量。暂未还原单个采样的声像。同轨相邻的长条头尾配成一条。孤立端点保留为原时刻的单键，每个受影响难度提示一次。
- 保留同目录的音色库。[OjmBank](../../src/Import/O2Jam/OjmBank.cs)按[音色库布局](https://open2jam.wordpress.com/the-ojm-documentation/)顺序读取明文 OJM 的 PCM 和 Ogg、未加密 M30 的 Ogg、OMC 的明文 Ogg。单库上限 256 MiB，最多引用 4096 个采样。受保护的采样或缺失的引用会报错。可提供与谱面同名的完整 OGG、WAV 或 MP3，优先播放整曲，跳过音色库。没有音源时可用虚拟时钟静音练习。
- Windows 已用 `dotnet run --project tests/Play --no-restore -- --o2jam` 验证[合成谱、ZIP 与回放](../../tests/Play/OjnChecks.cs)及[判定与 JAM](../../tests/Play/O2JamChecks.cs)。隔离 APPDATA 和 NEKO_ISOLATED_LIBRARY 至同一空目录，用 Godot .NET `--headless --path game --audio-driver Dummy --script ../tests/SongSelect/ojn.gd` 验证[静音 7K 开局与结算](../../tests/SongSelect/ojn.gd)。
- 用 `dotnet run --project tests/Play --no-restore -- --o2jam-real <目录>` [对照本地实谱](../../tests/Play/OjnParityChecks.cs)。Windows 已核对 [10 份公开 OJN](https://github.com/kangalio/vsrg-format-docs/tree/503382ad69b6c16c33251dd22a87feafb5e1705c/ojn-samples) 的谱头与事件区，30 个难度共 108,262 个判定点。全 COOL 分和回放重判相符，10,424 次窗口抽查通过。o2ma2906 三档与 o2ma2968 HX 触发孤立端点恢复。只对照[公开规则](judgement.md#o2jam)和自动输入，原版客户端同谱成绩、实际听感和移动端待验。

## DJMAX

拖入未加密的单谱、目录或 ZIP，在选曲页选「格式 → DJMAX」或搜 `format=DJMAX`。保留原文件名中的键数和难度，例如 `demo_ORG_HD_7KEY.pt`、`demo_5B_SC.bytes`。没有键数标记时按有音符的轨道推断，空轨可能导致误判。曲名取自文件名，不读取游戏数据库。

- **Online** 的 PTFF 5K 使用七轨中间五键，7K 将额外两键放在最外侧。选曲分别显示 5K、7K。
- **RESPECT / V** 的 4B、6B、8B 保留主键，有侧轨音符时将左右侧轨放到最外侧，对应 6、8、10 轨。8B 的两个 FX 键位于六个主键两旁。5B 固定为七轨，中间一轨支持[双键绑定](ui.md#快捷键)。侧轨和 FX 以普通轨道判定。各轨数使用[现有键位](../../game/app/shortcuts.gd)，可在按键测试面板查看。
- [时间轴](../../src/Import/BeatTimeline.cs)按每小节刻度和 BPM 变化换算头尾。时值超过 6 个刻度的音符转为长条。支持击打键音和定时伴奏，沿用 [PlayFiles](../../src/Library/PlayFiles.cs) 的 4,096 个采样、合计 256 MiB 限额和 [Windows 预混](../../platform/windows/Audio/Decoding/BmsMix.cs)。相对路径优先，可换同名 WAV、OGG 或 MP3。没有可用采样时尝试同曲名或目录中唯一的完整音轨，按零时刻对齐。支持独立 preview 音频、曲名或 cover 命名的 JPG / PNG。
- 不读取加密文件、PAK、游戏安装包或 Technika 触摸谱。不还原专用视频、声像和动态音量。格式字段参考 [PTFF](https://github.com/hsreina/DJMax-Editor/blob/c843c9f2e182fdf77aa92abed87cb58ee7e27c54/DJMaxEditor/Files/pt/PTOpenFile.cs)、[Online 轨道顺序](https://github.com/mirai364/PTfluffy/blob/1646f6a5af96d3ce782b28fcc1294e0b4c295a4d/ptfluffy.py) 和 [RESPECT 记录布局](https://github.com/hsreina/DJMax-Editor/blob/c843c9f2e182fdf77aa92abed87cb58ee7e27c54/DJMaxEditor/Files/bytes/TrailerChartReader.cs)。

运行 `dotnet run --project tests/Play -- --djmax` 检查[合成谱、曲包与旧索引](../../tests/Play/DjmaxChecks.cs)。Windows 隔离 APPDATA 并设置 `NEKO_ISOLATED_ROUND=1`，用 Godot .NET `--headless --path game --script ../tests/SongSelect/djmax.gd` 检查 [5B 静音开局及空格与 V 换手](../../tests/SongSelect/djmax.gd)。实谱、实际听感、实体键盘换手和移动端待验证。

## BMS

BMS / BMSON 默认使用 **F6 → BMS → AUTO**（9 键除外），按键灯、命中闪光和空按键音使用 [beatoraja 风格反馈](judgement.md#击键反馈)。

[beatoraja 判定](judgement.md#bms-beatoraja)读取 `#RANK`、`#DEFEXRANK` 和原始键数。`#PLAYLEVEL` 只表示谱面等级，不能代替判定难度。

在首页或 PLAY 拖入单谱、目录或 ZIP。选曲切到全部键数，搜 `BMS scratch` 或 `转盘` 找盘谱，搜 `BMS DP`、`10K`、`14K` 找双侧谱。普通 BMS 按实际键道推断 4K、5K 或 7K，BME 默认 7K。双侧谱每边取 5 或 7 键。[布局](../../src/Core/Play/BmsLayout.cs)将单盘放在左侧，双盘放在最外侧，镜像和随机按左右两组分别处理，保留盘位。

- **手动盘默认开启**。单盘按 **Z**，4K 和 7K 用原键位，5K 用 7K 中间五键。双盘按 **A** 和 **单引号**。左右两组的 7 键依次为 `Z S X D C F V` 和 `M K , L . ; /`，10K 各取中间五键。旧配置有冲突时以[快捷键面板](ui.md#快捷键)显示为准。
- **打盘**可点按盘轨、按键或上下滚动鼠标滚轮。双盘按鼠标所在半屏分配滚轮。长盘可按住键、保持触摸或持续转动。[转盘轴](../../game/gameplay/ScratchControls.cs)默认关闭。开局前接好控制器，在首页设置 → 快捷键 → BMS 转盘选择 X、Y、RX 或 RY。双设备各取同一轴，单设备右盘取配对轴（X 与 Y、RX 与 RY）。停转 100 毫秒后松开。
- **自动打盘**会把盘音加入伴奏，盘轨不参与判定。详情标记 AUTO-SCR，[成绩和回放](replays.md#本地记录)按布局区分。纯盘谱保留手动盘。非 4 / 7 轨使用内置轨道外观，编辑器只按自动盘打开单侧谱。
- [语法](../../src/Import/BmsDocument.cs)支持 UTF-8、CP932、BASE 62、[嵌套分支](../../src/Import/BmsBranches.cs)与全角空格。RANDOM 和 SWITCH 固定取 1，SETRANDOM 和 SETSWITCH 读取指定值，CASE 命中后执行到 SKIP 或 ENDSW。游玩事件上限 25 万，BGA 另计 25 万，多出的画面事件会跳过。重复行同位置取最后一个非零物件，01 伴奏通道保留叠加。按小节倍率、03 / 08 BPM、09 STOP 和 STP 毫秒停拍换算时间。STP 的小节内位置以千分之一小节为单位，同位置停拍相加。同拍先变速，物件落在停顿前，SC 只改变滚动。16 / 26 是普通盘，56 / 66 是长盘。支持 LNOBJ、成对长条和 LNTYPE 2 连续格。长条不同编号的尾音按谱面时间自动播放。3x / 4x 隐形物件改变空按键音，D / E 通道地雷按谱面数值扣血，命中时触发 WAV00。参见 [BMS command memo](https://hitkey.nekokan.dyndns.info/cmds.htm)。
- [试听](../../src/Library/TrackFiles.cs)优先使用 PREVIEW 或同目录 preview 音频，否则把键音也加入试听。[开局](../../src/Library/PlayFiles.cs)按相对路径解析 WAV、Ogg Vorbis、MP3，可用同名不同后缀，最多 4096 个文件、合计 256 MiB。完全缺少所需采样会报错。唯一从零开始的伴奏可直接播放，其余由 [Windows 预混](../../platform/windows/Audio/Decoding/BmsMix.cs)在后台生成临时 48 kHz 双声道 WAV，最长 10 分钟，累计混音量上限为 80 分钟单路音频。键音仍由击打触发。退出时释放临时文件。
- [BGA 图层与视频](storyboard.md#bms-与-bmson-的-bga)支持 04 背景、07 与 0A 叠加层、A5 按键动画、06 失误层、BMP00 默认失误画面、GIF、图集裁切、抠色和透明度。选用 [BMS 判定](judgement.md)时，LNMODE 2 / 3 头尾分别计分，长盘可反转收尾。LNMODE 3 还按持续按住或松开的时间调整血量。
- [BMS 专用皮肤](skins.md#bms-与-bmson)默认使用 ORBIT。可在皮肤页选择 BMS 标签，或在选曲和暂停时按当前谱面切换。支持 LR2、beatoraja 的游玩图集迁移。

## PMS

- 在[下载页](downloads.md)选 **PMS 9K**，也可以直接打开 `.pms`、目录或 ZIP。选曲时可选 **PMS** 或搜 `format=PMS`。九键 `popn-9k` 的 JSON 谱面保留 **BMSON** 格式名，按 `9K` 可同时找到两种文件。
- [九键通道](../../src/Import/PmsChannels.cs)支持 `11–15、22–25` 和 `11–15、18、19、16、17`，顺序从左到右。普通键、长条、地雷与隐形键音共用同一映射，自动盘不移除第八、九键。按扩展名区分 PMS 与普通 BMS，不将两套排布混合的双人谱折叠到九键。暂不支持 18K。通道参考 [BMS 命令说明](https://bms.ms/~hitkey/cmdsJP.htm)。
- Windows 已用[自制样例](../../tests/Downloads/PmsChecks.cs)验证两种排布、ZIP 入库和文件重开，并用静音谱在 Godot 完成选曲、九键开局及返回。外站完整曲包与移动真机待验证。

## BMSON

- 直接拖入 `.bmson`，或在 PLAY 打开目录、ZIP。选曲切到全部键数，搜 `BMSON`，也可组合 `scratch`、`DP`、`9K`。[导入器](../../src/Import/BmsonReader.cs)按 [BMSON 1.0 规范](https://bmson-spec.readthedocs.io/en/master/doc/index.html)解析 UTF-8 JSON。无 `mode_hint` 时按 beat-7k。beat-5k、7k、10k、14k 用第 8 和 16 列作盘位。popn-5k 用 7K 中间五键，popn-9k 用九个普通键，默认 `A S D F 空格 J K L ;`，可在 BMS 转盘面板改绑。
- [时间轴](../../src/Import/BmsonTiming.cs)按 resolution 将脉冲换算到谱面毫秒，支持变速、同拍多次 STOP、小节线与滚动倍率。[音符](../../src/Import/BmsonNotes.cs)支持长条、隐形键、地雷、同轨同拍合并和自动盘。beatoraja 判定直接使用 `judge_rank` 整数百分比，血条沿用本局配置。长条模式按整谱处理，混合长条类型尚未逐条区分。
- sound_channels 的 `c` 决定继续读取原音轨或从头播放。同一通道的和弦共用一份切片，多个通道同位置可叠加。[切片准备](../../src/Runtime/Play/ChartSlices.cs)在开局前完成，键音与[试听混音](../../platform/windows/Audio/Decoding/BmsMix.cs)使用同一套[采样边界](../../platform/windows/Audio/Decoding/SampleRanges.cs)。单次击打最多播放 60 秒。[BGA](../../src/Import/BmsonBga.cs) 按 bga_header 找素材，背景、叠加层和失误层都可使用图片和视频。叠加图保留文件自身透明度。

## 扫描、开局与时间

1. [ChartReader.ReadAll](../../src/Import/ChartReader.cs) 返回摘要。[ChartIndexer](../../src/Library/ChartIndexer.cs) 为同一文件的难度共用内容哈希。`DifficultyIndex` 从零开始，保留原始块位置。跳过其他键数、损坏的难度时不重排后续编号。损坏的块通过扫描问题列表报告。
2. [PlayFiles.Open](../../src/Library/PlayFiles.cs) 校验所选文件并传入原始编号。[ChartBody](../../src/Import/ChartBody.cs) 只为本次开局构造音符、滚动时间表和采样索引。[PlayChart](../../src/Core/Play/PlayChart.cs) 在开局前检查轨道重叠、时间和数量。每个难度最多 25 万个物件。
3. [BeatTimeline](../../src/Import/BeatTimeline.cs) 用双精度在拍点间换算时间，最后才将音符头尾取整到毫秒。[SimfileTiming](../../src/Import/SimfileTiming.cs) 将 OFFSET 秒转换为负的毫秒偏移。DELAY 在该行之前，STOP 在该行之后。WARPS 跳过区间，FAKES 排除判定。SCROLLS 和 SPEEDS 只影响显示。旧 SM 的负停顿和负 BPM 会转换为跳拍。
4. 各来源共用 [YOKKO 判定和计分](play.md#工作路径)。白色上箭头在松键时判定。黄色条纹表示滚条，从头到尾每隔最多 500 谱面毫秒再按一次。红色叉号表示地雷，在判定点仍按住或在其 Perfect 窗内误按会记 Miss。避开地雷不加连击，也不计入最终准确率分母。按键更接近地雷后的正常音符时，优先判定后者。

## 采样与资源

- [ChartArchive](../../src/Library/ChartArchive.cs) 以成员所在目录为基准查找资源，拒绝绝对路径和上级目录。压缩包最多 10 万项。主曲和采样只在需要时由 [TrackFiles](../../src/Library/TrackFiles.cs) 写到随机命名的临时文件，重试复用，退出释放。lazer 开局按[谱集 ID](../../src/Library/LazerFiles.cs)查找实际用到的采样。
- 除 BMS、DJMAX 和 O2Jam 外，每局最多索引 512 个采样文件，单个上限 16 MiB，合计 64 MiB。音频引擎另有限制解码时长和常驻容量。[ChartSoundBank](../../src/Runtime/Play/ChartSoundBank.cs) 与[皮肤音效](../../src/Runtime/Skins/SkinSoundBank.cs)共用已准备的采样。缺失键音可回退到皮肤。独立音效按播放时钟在主线程更新时触发，每次最多 128 项，精度受帧时间影响。恢复不重播已触发音效，重试重置游标。

## 快速验证

- `dotnet run --project tests/Play -- --bms` 检查 [BGA](../../tests/Play/BgaChecks.cs)、[旧谱分支、停拍和日文 ZIP](../../tests/Play/BmsLegacyChecks.cs)、[BMSON](../../tests/Play/BmsonChecks.cs) 与 [BMS 谱面、曲包和暂停恢复](../../tests/Play/BmsChecks.cs)。`dotnet run --project tests/AudioSmoke -- --bms` 离线检查[脉冲位置、伴奏叠加和试听](../../tests/AudioSmoke/BmsMixChecks.cs)。Windows 的 [14K 双盘静音短测](../../tests/SongSelect/bms.gd)使用独立 APPDATA 和 `NEKO_ISOLATED_ROUND=1`，通过 Godot .NET `--headless --path game --script ../tests/SongSelect/bms.gd` 检查选曲、左右盘、触控、滚轮、模拟控制器轴与暂停恢复。未验证实体盘控、实际听感或移动真机。视频切换验证见[故事板地图](storyboard.md)。

- 仓库根目录执行 `dotnet run --project tests/Play`。[格式样本](../../tests/Play/FormatChecks.cs) 覆盖混合目录、曲包、多难度缓存、错误隔离、时间换算、特殊音符、变帧率回放、采样和释放。另见 [lazer 只读采样测试](../../tests/Scan/LazerFixture.cs) 和[曲库短测命令](library.md#快速验证)。
- Windows x64 Debug 的 Godot 无界面静音验证使用五个自制曲包，覆盖四种格式、七个难度的拖入、试听、开局、暂停和返回。另对照 osu!lazer 的四个转换样例，核对了 1,434 个音符的轨道与头尾时间。未覆盖所有客户端版本、完整曲库、听感、导出和移动真机。

格式参考见 [osu! 文件格式](https://github.com/ppy/osu-wiki/blob/master/wiki/Client/File_formats/osu_(file_format)/en.md)、[Malody 数据结构](https://prefixaut.github.io/rconv/rconv/malody.html)、[Quaver.API](https://github.com/Quaver/Quaver.API/blob/master/Quaver.API/Maps/Qua.cs)、[Etterna 时间表](https://github.com/etternagame/etterna/blob/master/src/Etterna/Models/Misc/TimingData.cpp)及 [StepMania 旧谱加载](https://github.com/stepmania/stepmania/blob/5_1-new/src/NotesLoaderSM.cpp)。
