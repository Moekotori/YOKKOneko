# Etterna MinaCalc v515

[选曲键型分析](../../docs/maps/song-select.md#键型分析)使用旧 YOKKO 引入的 Etterna 源码快照。上游版本为 [b6566006](https://github.com/etternagame/etterna/tree/b65660062ef2a23121e331c36e23c23a8f6eafaa/src/Etterna/MinaCalc)，包含 MinaCalc、对应的 NoteDataStructures.h 和 [MIT 许可](vendor/etterna/LICENSE)。快照沿用独立构建时跳过运行期 XML 参数加载的修改，使用内置参数。

[独立适配器](adapter.cpp)仅在 Windows x64 构建。输入为按起键时间递增的轨道位掩码和相对秒数，输出依次为 Overall、Stream、Jumpstream、Handstream、Stamina、JackSpeed、Chordjack、Technical。7K 按 v515 的左右手掩码排除中键。限制变速后首末起键跨度为 30 分钟，以控制半秒分段缓冲区的内存占用。无有效结果时返回零，由调用方使用全轨估算。

在仓库根目录运行 [构建脚本](../../scripts/build-minacalc.ps1) 后再构建游戏。[Windows 适配器](../../platform/windows/Difficulty/MinaCalc.cs)从应用目录加载 DLL，结束计算即释放。[项目配置](../../platform/windows/Difficulty/MinaCalc.props)将许可随 DLL 一同分发。更新时应按同一上游提交整体替换快照，并复核[基准分值](../../tests/Play/PatternChecks.cs)。
