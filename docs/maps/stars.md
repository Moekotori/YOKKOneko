# 星数

[返回项目地图](../../MAP.md) · [选曲](song-select.md) · [调校和成绩](studio.md) · [曲库](library.md)

## 使用

- 本地选曲默认显示 **Sunny**。点顶栏星数或按 **F5**，在「星数算法」选择 sunnyxxy 的 Star Rating Rebirth 或原有 Neko 估算，点「应用设置」保存。恢复默认后应用会切回 Sunny。[设置](../../game/app/play_tuning.gd)保存在 `user://play-tuning.cfg`。
- 难度卡、详情、顶栏、难度排序和 `stars`、`star`、`sr` 查询共用当前 Mod 下的两位小数。例子为 `keys=4 sr>=3.5 sr<5`。按难度排序时，谱集内从低到高排列，谱集按匹配难度中的最高值排列。提示里保留可用的来源星级、OD 或 LV。[在线下载](downloads.md)仍按远端提供的难度筛选。
- [单局](../../src/Runtime/Play/PlaySession.cs)按完整谱面计算，练习截取不改变星数。结算和本机成绩保存实际算法和数值。[个人趋势](../../src/Library/Selection/PlayerStats.cs)按当前算法分开计算。旧成绩的已有星数归 Neko，原始成绩和总局数不变。

## 计算和缓存

- [ChartDifficulty](../../src/Core/Play/ChartDifficulty.cs)接收转谱后的谱面。[SunnyStars](../../src/Core/Play/SunnyStars.cs)把轨道、起键、长条尾和 OD 传给 [StarRatingRebirth 0.1.1](https://github.com/zzzzv/StarRatingRebirth)，对应 [sunnyxxy 的 2025-04-15 算法](https://github.com/sunnyxxy/Star-Rating-Rebirth)。[Core 工程](../../src/Core/YokkoNeko.Core.csproj)从 NuGet 还原纯托管依赖，并带上[第三方声明](../../src/Core/StarRatingRebirth.NOTICE.txt)。运行时无需 Python 或其他游戏的安装目录。
- 固定倍速对头尾分别除以播放倍率并向下取整，渐变速按头尾间隔换算，自适应速度取初速。使用谱面 OD 或 DA 指定的 OD。地雷跳过，滚条按长条、抬键按单点估算。判定预设、显示流速和画面偏移不参与星数计算。
- 超过 10 轨、为限制内存而超过计算预算（非地雷音符数与普通长条数之和乘轨数超过 240000）或算法无法给出有效结果时，显示实际使用的 Neko 估算。文件读失败显示短横线，星数筛选跳过该难度。
- [SongStars](../../src/Library/Selection/SongStars.cs)优先处理选中难度和可见卡片。[RatedSongQuery](../../src/Library/Selection/RatedSongQuery.cs)先按文本、键数等缩小候选，再后台计算筛选或排序所需的星数。首次处理大库会分批更新，计算中显示进度。切换查询、谱库、算法或 Mod 时丢弃旧任务结果，离开选曲停止后续计算。
- [缓存](../../src/Library/Selection/StarCache.cs)仅将无 Mod 结果写入 `user://song-select/stars-v1.jsonl`，按算法、格式、自动盘、内容摘要和难度编号区分，最多 125000 项。转谱规则或算法变化时需更新缓存版本。带 Mod 的结果只保留在当前选曲快照。

## 快速验证

运行 `dotnet run --project tests/Play -- --stars` 检查[原版对照、转谱、排序、图包和历史](../../tests/Play/StarChecks.cs)。构建游戏后，在临时 PowerShell 7 窗口设置 `$env:APPDATA = [System.IO.Directory]::CreateTempSubdirectory().FullName` 和 `$env:NEKO_ISOLATED_ROUND = '1'`，运行 `godot --headless --path game --audio-driver Dummy --script ../tests/SongSelect/stars.gd` 做[页面短测](../../tests/SongSelect/stars.gd)。

Windows 已对照四张内置谱及两张混合长条、和弦样例的原速、DT 和 HT，另已验证 2560×1440 选曲、切换、保存、重置及快速切歌。大库完整耗时、移动端和导出包待验证。
