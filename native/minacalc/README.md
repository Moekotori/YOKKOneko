# Etterna MinaCalc v515

[选曲键型分析](../../docs/maps/song-select.md#键型分析)使用旧 YOKKO 引入的 Etterna 源码快照。上游版本为 [b6566006](https://github.com/etternagame/etterna/tree/b65660062ef2a23121e331c36e23c23a8f6eafaa/src/Etterna/MinaCalc)，包含 MinaCalc、对应的 NoteDataStructures.h 和 [MIT 许可](vendor/etterna/LICENSE)。快照沿用独立构建时跳过运行期 XML 参数加载的修改，使用内置参数。

[独立适配器](adapter.cpp)仅在 Windows x64 构建。输入为按起键时间递增的轨道位掩码和相对秒数，输出依次为 Overall、Stream、Jumpstream、Handstream、Stamina、JackSpeed、Chordjack、Technical。限制变速后首末起键跨度为 30 分钟，以控制半秒分段缓冲区的内存占用。无有效结果时返回失败状态，仅键型标签可使用全轨估算，MSD 和 SSR 留空。

`neko_msd_515` 使用 93% 目标计算谱面难度。`neko_ssr_515` 将本局准确率传给上游 `MinaSDCalc`，沿用 96.5% 上限。`neko_player_515` 接收按谱面排列的七项最佳 SSR，每项使用 `aggregate_skill`（0.1、1.05）汇总。数据筛选和本机口径见[七维能力](../../docs/maps/training.md#七维能力)。

## 7K 中键

YOKKO 在 v515 上加入[拇指分配](shared_thumb.h)。保留七列起键、7K 专用键型和难度缩放。为了让镜像谱进入同一次序的双手平滑计算，含中键时取第一处不对称行中掩码较小的朝向，仅翻转计算器的私有副本。

- 第 1–3 键归左手，5–7 键归右手。按播放时间把相邻间隔不超过 230 ms 的中键分为同一串，夹杂其他键也保持同手。先比较中键所在各行两侧的起键总数，少的一侧承担这串中键。相同则看整串及前后各 250 ms 的起键数，再相同则沿用上一串的手，首次平局取统一朝向的左手。固定倍率只换算一次。
- [每行](vendor/etterna/src/Etterna/MinaCalc/MinaCalc.h)保留物理键位，用两手各自的位掩码替代原有两个计数。[分手](vendor/etterna/src/Etterna/MinaCalc/UlbuAcolytes.h)保证两手没有重复键且并集等于原行。[单指间隔和纵连](vendor/etterna/src/Etterna/MinaCalc/SequencedBaseDiffCalc.h)、[手部键型](vendor/etterna/src/Etterna/MinaCalc/UlbuBase.h)共用该分配。三根普通手指沿用三键的交替规则，拇指单独计入。
- 7K 走 `neko_seven_515_v1`。准确率参数为零时计算 MSD，大于零时计算 SSR。旧版 DLL 缺少入口时不写入新版分数。7K 缓存和个人成绩使用同一版号，4K 沿用原入口和缓存。

## 分段负荷

`neko_pressure_515_v1` 用与 MSD 相同的全谱输入取出[分段数据](section_pressure.h)。调用方传入以 float 为单位的容量，返回写入的半秒段数，零表示没有结果。每段 16 个 float，按上述八项顺序分别写入左右手，7K 镜像归一化后在导出时还原左右手方向。

键型值取自求解评分前的局部难度，纵连按同一分段内的峰值，综合取六种非耐力键型的最大值。耐力使用各键型的耐力基础值，由 [SectionPressure](../../src/Core/Play/SectionPressure.cs) 对最近最多 16 段做移动平均。分段数据只供定位难点，不进入成绩和评级缓存。上游与本地接入的变更可用 [SectionChecks](../../tests/Play/SectionChecks.cs) 检查手别和镜像。

## 构建

在仓库根目录运行 [构建脚本](../../scripts/build-minacalc.ps1) 后再构建游戏。[启动脚本](../../scripts/preview.ps1)在 DLL 缺失或早于源码、头文件、构建配置时执行增量构建。[Windows 适配器](../../platform/windows/Difficulty/MinaCalc.cs)首次调用时从应用目录加载 DLL，托管程序集存活期间由 SafeHandle 持有。各次调用独立创建 Calc 和工作缓冲，允许[限量并行分析](../../docs/maps/stars.md#计算和缓存)。[项目配置](../../platform/windows/Difficulty/MinaCalc.props)将许可随 DLL 一同分发。更新上游快照时保留上述四处接入，复核[4K 基准](../../tests/Play/PatternChecks.cs)和[中键对照](../../tests/Play/SevenKeyThumbChecks.cs)。
