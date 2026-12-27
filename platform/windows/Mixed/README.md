# Mixed 段位估算

[选曲入口](../../../docs/maps/song-select.md#键型分析) · [构建](../../../docs/maps/platforms.md) · [主地图](../../../MAP.md)

Windows x64 的 [WindowsPreview](../../../game/app/WindowsPreview.cs) 为每个选曲预览实例装配一个 [MixedEstimator](MixedEstimator.cs)。[PreviewAnalysis](../../../src/Runtime/Play/PreviewAnalysis.cs)先提供预览和原有七维 MSD，再交给后台任务计算当前谱面。切歌、换 Mod 会取消请求。退出试听时回收 V8，最近一次结果随转谱对象缓存，缓存不会延长谱面寿命。段位不参与判定、SSR、星数排序和整库扫描。

## 输入与输出

- [MixedChart](MixedChart.cs) 把已转谱的琴键起止时间、列和 OD 写成内存中的 mania 谱面。忽略转盘、地雷和独立抬键，同轨同刻起键保留最长尾。固定倍率只传一次，渐变速复用 [ChartRampTimes](../../../src/Core/Play/ChartRampTimes.cs)，自适应速度按初始值。去长条、反转、镜像等用游戏实际转谱结果。
- [estimate.js](estimate.js) 只调用内嵌的计算模块。常规倍率下保留首音符的原始时间，供上游模型内部的 MSD 使用。雷达图仍按游戏自己的起键原点使用 MinaCalc v515。两处 MSD 的时间原点和版本可能不同。
- [MixedEngine](MixedEngine.cs) 读取上游的常规和 LN 标签、常规数值及算法名称。超出范围时保留上下界标记。按游戏的预览要求至少有八行有效起键。对超过 60,000 个物件、播放时间戳超过 30 分钟或单次计算超过 4 秒的输入省略段位，保护预览资源。

## 来源与更新

算法固定到 [ManiaMapAnalyser ecd544f](https://github.com/LeoBlackMT/osumania_map_analyser/tree/ecd544f29d4d2eab2ea951b7fbf7ed8122fed751)，保留 [MIT 许可](vendor/ManiaMapAnalyser-LICENSE.txt)。使用该版本的 [Mixed 路由](https://github.com/LeoBlackMT/osumania_map_analyser/blob/ecd544f29d4d2eab2ea951b7fbf7ed8122fed751/docs/features/mixed-routing.md)、Sunny、Polaris、Azusa、Roxy、Daniel、XDC1、Interlude 和 [Companella](https://github.com/leyna64/companella) 模型。仅带上游默认的两份 Etterna WASM，0.72.3 用于马拉松修正，0.74.0 用于 Companella。模型为单输出树集成，[转换脚本](../../../tools/Mixed/forest.mjs)把 ONNX 节点、阈值、权重和树根索引写成紧凑数组，运行时直接遍历决策树。无需部署 Node.js、ONNX Runtime 或外部服务。

普通开发直接使用 `vendor/`，更新快照时才需要 Node.js 22、npm 和对应版本的上游源码。进入 [tools/Mixed](../../../tools/Mixed) 执行 `npm ci --ignore-scripts`，再执行 `node vendor.mjs <上游仓库根目录>`。生成器核对提交并打包所需模块。升级版本时核查模型结构、默认配置、WASM 和第三方许可。

在本仓库根目录运行 `dotnet run --project tests/Mixed`。先用上游原版 `runAnalysisPipeline` 选择 Mixed，按需执行 `classifyCompanellaDifficulty` 和 `applyCompanellaToMixedResult`，再与[离线测试](../../../tests/Mixed/Program.cs)中的样本标签和数值对照。桌面导出另需检查 `YokkoNeko.Mixed.dll`、ClearScript 依赖以及随附许可。
