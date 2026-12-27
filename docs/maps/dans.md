# 段位模式

[项目地图](../../MAP.md) · [普通选曲](song-select.md) · [游玩与结算](play.md) · [判定](judgement.md) · [曲库](library.md)

## 入口与操作

从选曲页点奖杯或按 **Alt+D**。进入时优先选中当前谱面对应的段位。选曲页原来的搜索、筛选、选中曲和 Mod 留在原处。普通谱面的段位估算不会让它进入段位列表。

- 右边按 4K、7K、系列筛选，用 **Ctrl+F** 搜段位名、版本或单曲名。滚轮、上下拖动和底部翻页箭头只浏览列表，当前段位、背景和试听保持不变。点击卡片或用上下键选段，**Page Up / Page Down** 按页选段。
- 左边按曲序展示曲名、物件数、密度和时间。点任一曲目直接开始单曲练习。左右键切换试听，**Shift+Enter** 或底栏“单曲练习”练习当前曲。退出练习会回到刚练的曲目，练习不计入过段。
- **Enter** 或“开始挑战”挑战整段。逐曲制只挑战所选歌曲，有多首可选时也能点行内奖杯直接挑战该曲。正式挑战仍按所属系列处理暂停。
- 底栏只提供该段允许的 Mod。返回按钮或 **Esc** 回普通选曲。搜索框有焦点时第一次 Esc 只退焦。
- [浏览页](../../game/pages/dan/browser.tscn)组合[选择列表](../../game/pages/dan/course_list.gd)、[分曲详情](../../game/pages/dan/detail.gd)和[曲绘](../../game/pages/dan/artwork.gd)。[段位卡片列表](../../game/pages/dan/course_rows.gd)与普通选曲共用[滚动逻辑](../../game/components/row_scroll.gd)，显示七行并在上下各缓冲一张卡片。滚动时只更新可见段位和缩略图，选中段位后才读取分曲详情。
- [段位试听](../../game/pages/dan/audition.gd)在选段和切曲后通过 [DanBridge](../../game/bridge/DanBridge.cs) 复用[选曲播放器](../../game/bridge/SongPreview.cs)，跟随段位允许的变速。连续谱从当前曲首个物件开始，独立谱优先使用谱面试听点。到曲尾按音频时钟循环，无匹配时停止，开局前等待设备释放。

## 如何识别

[段位目录](../../src/Library/Dans/DanDirectory.cs)从当前曲库的不可变快照建立，按内容身份去重。[缓存](../../src/Library/Dans/DanDirectoryCache.cs)只对同一快照、判定偏好和平台有效。曲库刷新后重建，切页时从本地成绩读取最新进度。

1. [候选筛选](../../src/Library/Dans/DanRecognition.cs)检查谱包 ID、标题、原文、难度、系列、来源、标签及目录。排除非 4K / 7K、转盘、非键盘 osu! 模式、练习包和占位难度。只对候选在后台读音符。
2. [分曲](../../src/Core/Dans/DanSegments.cs)合并各轨，等最后一根长条结束，再结合谱师标注的休息区间和空白时间切分。整段谱至少要能分出两首。缺失边界不会按时长均分。分曲标记不足时，整谱成绩仍按所有实际物件结算。
3. 分开的单谱按同一来源、段位和曲序聚合。通用系列至少需要两首不同曲目以及明确的编号。Celestial 按所属段位和曲目位置归组，缺谱保留原本要求，不降低过段曲数。
4. [曲名](../../src/Library/Dans/DanSongTitles.cs)优先读取明确的曲单，再按已知版本匹配。比如本地谱的标签可以写 `pass 93% songs=夜风|冬日|冰湖|曙光`。没有曲名时按[本地单谱](../../src/Library/Dans/DanSongMatch.cs)逐轨核对相对时间、头尾和物件类型。仍不确定就保留序号和时间。没有段位标记或可辨分界的自制谱可能漏识别。

## 规则与来源

[系列识别](../../src/Core/Dans/DanRuleBook.cs)确定[过段规则](../../src/Core/Dans/DanRules.cs)。下表记录本地实现的主要条件，不涉及线上认证、视频验真或最新官方谱包校验。变速只在允许 DT / NC 的段位开放标准 1.5 倍，自动、辅助、降速、换键数、随机和自定义判定不能带入挑战。

| 系列及依据 | 本地挑战 |
| --- | --- |
| [4K REFORM](https://osu.ppy.sh/community/forums/topics/597350?start=6349924) | Intro 95%，常规与 Extra 96%，全程禁暂停。只开放 MR、HD、FI、FL、HR、DT、NC。[第一包](https://osu.ppy.sh/beatmapsets/1079991)和[第二包](https://osu.ppy.sh/beatmapsets/1079998)的 6th 分别保留实际第三曲。[旧版 Zeta](https://www.bilibili.com/opus/333847868052129047) 还校验作者、包名和物件数，避免混用新版。 |
| [4K LN Dan v2](https://osu.ppy.sh/beatmapsets/891143) · [高段谱包](https://osu.ppy.sh/beatmapsets/1116467) | 97%，固定 Score V2，全程禁暂停。使用本地 osu!lazer 的 305 分准确率和长条头尾独立判定。[准确率说明](https://osu.ppy.sh/wiki/en/Gameplay/Accuracy) |
| [Jinjin 7K](https://osu.ppy.sh/beatmapsets/450649/) · [Regular](https://osu.ppy.sh/beatmapsets/930218) · [LN](https://osu.ppy.sh/beatmapsets/1220647) | Regular 96%，LN 和 Kyu 95%，只允许在曲间休息区暂停。 |
| [RGVL 7K](https://osu.ppy.sh/teams/13459/mania) | Regular 96%，LN 95%，只允许曲间暂停，ET 全程禁暂停。 |
| [Celestial](https://osu.ppy.sh/community/forums/topics/1803173) | 逐曲记录，stable 97%，lazer 96%。七个等级依次要求 1、3、4、5、5、6、8 曲。后四级另有 Easy，依次为 4、4、5、6 曲。单曲内禁暂停。 |
| [Signicial](https://osu.ppy.sh/community/forums/topics/2135031) | 入门五段依次检查前置，98% 可跳过前置。前四段 95%，Spirit 96%。正式与 Extra 按 HP、96% 合格、97% Overclear 和分包 Master 判定，允许暂停。 |
| [Malody v2](https://osu.ppy.sh/beatmapsets/1508428) · [v3 段位组说明](https://www.bilibili.com/opus/628463670870260863) · [平台判定](https://gamerch.com/malody/364389) | Regular 95%，Extra 96%，全程禁暂停。桌面 PC B、移动端 V C。v3 可切换后光，分别改用 PC C 和 V E。允许恒速，v3 另允许镜像。未复现 v2 客户端专有的 Dash 和 Rush。 |
| 未收录系列 | 有明示目标或禁暂停标记时采用标注。其余默认显示“本地目标”96%，允许暂停，仅开放镜像。 |

[Malody 曲单](../../src/Library/Dans/MalodySetlists.cs)按版本区分。v2 对照[物件数与曲名数据](https://github.com/uzxn/acc/blob/main/data.json)和 [Jack](https://osu.ppy.sh/beatmapsets/1687055)、[Tech](https://osu.ppy.sh/beatmapsets/1685336)、[Speed](https://osu.ppy.sh/beatmapsets/1687038)、[Stream](https://osu.ppy.sh/beatmapsets/1829708) 的单曲包。v3 参考[入门分曲](https://osu.ppy.sh/beatmapsets/1701668)、[常规技巧](https://osu.ppy.sh/beatmapsets/1701662)、[常规高速](https://osu.ppy.sh/beatmapsets/1701664)和[发狂高速](https://osu.ppy.sh/beatmapsets/1701675)等谱包的公开元数据。运行时离线使用，不下载音频或谱面。

## 开局与结算

点击[单曲练习](../../game/pages/dan/browser.gd)时，选中曲目高亮回弹，段位页在加载期间淡出。关闭动效时直接切换。[练习范围](../../src/Runtime/Play/PracticeRange.cs)只包含所选曲目。开局和重试沿用[普通游玩的前奏](../../src/Runtime/Play/PlayIntro.cs)，首键前预留两秒，不显示倒数。连续谱从中间曲目开始练习时，若上一曲结束后空白不足两秒，开头会补静音。暂停继续和普通[区间练习](play.md#暂停与准备时间)保留原有倒数。

[DanBridge](../../game/bridge/DanBridge.cs)返回当前可用选项，开局传入与曲库项绑定的 [DanTicket](../../game/bridge/DanTicket.cs)。[PlaySession](../../src/Runtime/Play/PlaySession.cs)重新应用固定规则。只有手动完整挑战建立 [DanAttempt](../../src/Core/Dans/DanAttempt.cs)。按物件时间把实际判定归入单曲，整段按原始累计分数比较阈值，显示值四舍五入不影响结果。

[局内提示](../../game/pages/dan/hud.gd)使用判定时间显示当前曲和曲间提示。违规暂停取消该次资格，仍可继续打完或重试。[本地进度](../../src/Library/Dans/DanProgress.cs)只读携带匹配过段标记的成绩，同一曲只记一次。普通游玩、练习、回放、旧成绩均不补发资格。后光通过计入普通成绩，普通通过不解锁后光。

### 单曲准确率

[结算](../../game/pages/dan/report.gd)下方按曲序显示[曲名、Accuracy 和 MISS](../../game/pages/dan/report_song.tscn)，每页四曲。每曲由 [DanSongScores](../../src/Core/Dans/DanSongScores.cs) 按本局实际判定独立累计，准确率保留两位小数。全漏显示 0.00%，尚无判定显示「—」。正式挑战另显示合格线和结论。

从普通选曲打开连续段位谱或回放时，[DanMarathons.ForResults](../../src/Library/Dans/DanMarathons.cs) 在开局后台用已加载的原谱分曲，保留本局的 Mod 和判定。曲名取自谱面信息或内置曲单，未知时显示曲序，不扫描其他谱面。无法分出至少两曲、区间练习和键型练习不显示这栏。

## 快速验证

- `godot --headless --path game --audio-driver Dummy --fixed-fps 160 --script ../tests/Dans/course_scroll.gd` 运行[段位滚动短测](../../tests/Dans/course_scroll.gd)。Windows 2K 离线样例用 111 个段位检查小幅滚动、连续反向、跨页、拖动、末页点击、筛选和关闭动效。移动端触控待实测。
- `dotnet run --project tests/Dans` 覆盖判定边界、分曲、版本、曲序、筛选、暂停、进度持久化和快照缓存。
- `dotnet run --project tests/Play -- --studio` 检查[单曲前奏](../../tests/Play/IntroChecks.cs)、1.5 倍短曲间隙、偏移、暂停继续和重试。Windows 2K 静音样例已验证点曲、底栏、Shift+Enter、快速返回和关闭动效。
- `godot --headless --path game --audio-driver Dummy --script ../tests/Dans/report.gd` 检查[单曲结算](../../tests/Dans/report.gd)的四语显示、翻页和连打布局。Windows 已用 2K 与 720p 样例检查布局，用两曲静音短谱验证普通选曲和正式挑战的单曲与整段准确率。
- Windows 用临时空目录同时设置 `APPDATA` 和 `NEKO_ISOLATED_DAN`，再运行 Godot .NET 的 `--headless --path game --audio-driver Dummy --script ../tests/Dans/browser.gd`。脚本将游戏输出静音，通过样例信号检查解码频谱、切曲和循环，并覆盖搜索、翻页、开局、暂停、重试、连续谱和独立谱的点击练习、结算及返回。窗口预览可去掉 `--headless` 并追加 `-- --capture`。
- 已检查 Windows 2K 桌面和 1280×720 窗口、真实曲库目录及静音短局。移动端只验证规则分支，未做导出或真机操作。外部客户端逐帧判定一致性未验证。
