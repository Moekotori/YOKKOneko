# 练习、成绩分析和编辑器

[返回项目地图](../../MAP.md) · [选曲](song-select.md) · [判定](judgement.md) · [本地回放](replays.md)

## 偏移调节

- 选曲时点顶栏的偏移值，或按 **F7** 打开[偏移面板](../../game/pages/play/offset/offset.tscn)。默认调整「本难度」。切换难度后，顶栏显示当前难度实际使用的判定偏移。在曲包列表或首页 **O → 音频 → 判定 / 画面偏移** 可调全局和画面偏移。首页还原只清零这两项。
- 经常按早，向左调负值。经常按晚，向右调正值。拖动[刻度](../../game/pages/play/offset/ruler.gd)或点数字直接输入整数毫秒。默认放大 200 ms 区间，可切换完整范围。[微调按钮](../../game/pages/play/offset/editor.gd)支持长按。左右键或滚轮每次 1 ms，按住 Shift 每次 10 ms。PageUp / PageDown 切换项目，归零和还原只改当前项。点应用或按 Enter 保存，Esc 或点面板外取消。
- [单局参数](../../src/Runtime/Play/RoundPlan.cs)以谱面毫秒计算。音频时钟减去全局偏移（±500 ms）、本难度偏移（±1000 ms）和可选的 osu!stable 本地与在线偏移之和（合计限 ±1500 ms），得到判定时间。正值让判定点推迟。仅画面偏移（±500 ms）只影响显示，正值推迟画面。[面板合计](../../game/bridge/OffsetPreview.cs)复用同一公式。F5 与偏移面板共享[本机偏好](../../game/app/play_tuning.gd)，写入 `user://play-tuning.cfg`。本难度使用内容标识和难度编号，重命名文件不影响记录。
- 单人游玩按 **F7** 先执行正常暂停，受 Mod 暂停次数限制。也可点暂停页底部的偏移按钮。应用后留在暂停页，[继续或重试](../../game/app/play_offsets.gd)时生效。回放和联机对局中不开放此入口。[会话](../../src/Runtime/Play/PlaySession.cs)在输入与音频停止后更新偏移，继续时从冻结的谱面时间反推音频位置，保留已判定的输入和长条续按状态。
- 手动游玩至少有 12 个有效按键且中位误差非零时，暂停和结算分析可按「本局使用的难度偏移 + 中位误差」给出建议。需手动确认，结算保存后重试也会生效。中途改过实际判定偏移且已有命中时，保留统计，暂停和结算不再用混合样本建议校准。仅改画面不影响判定样本。

## 跟拍测量

- 从上面的任一入口点「开始测量」。先听 4 拍倒数，再按 120 BPM 跟着声音敲 12 次，全程约 8 秒。空格、4K / 7K 轨道键、鼠标或触屏点按圆圈都可用。漏拍不用补，粉色圆点表示已记录。Esc 停止或返回微调，结果页可按 R 重测。
- [结果页](../../game/pages/play/offset/measurement.tscn)显示有效拍数、早晚分布和波动，灰点为剔除的样本。「采用结果」仅替换全局偏移草稿，保留本难度、导入偏移与画面设置。点「应用」才保存。重测以节拍声为基准，不叠加旧值。暂停期间也可测量，返回后仍停在暂停页。
- [测量会话](../../src/Runtime/Play/CalibrationSession.cs)以[节拍音轨](audio.md#跟拍校准)的播放时钟换算输入时间。启用原始输入时会按绑定屏蔽重复的引擎键盘事件。[桥接节点](../../game/bridge/CalibrationBridge.cs)在失焦、设备中断或输入丢失时终止测量。游戏静音和独立界面预览不会打开校准音轨。
- [估计规则](../../src/Core/Play/OffsetMeasurement.cs)在最近节拍前后 210 ms 内每拍取一次，忽略 75 ms 内的连击。用误差中位数和绝对中位差剔除离群值，剩余至少 8 拍、波动不超过 25 ms 且多余敲击不超过 3 次才建议结果。跟拍包含个人习惯和当前设备延迟。大幅错拍可能被对齐到相邻拍，需结合手动调节确认。

## 调校和练习

- 正式选曲点顶栏的游玩设置或[星数](stars.md)，也可按 **F5** 打开[设置面板](../../game/pages/play/studio.gd)。移动判定线和调整轨宽不改变判定窗。
- 音乐和键音各自在当前音量基础上按比例调节，结束后恢复原混音。F5 中的[游玩背景暗度和故事板开关](storyboard.md#如何使用)与首页和选曲显示菜单同步，重置后需点「应用设置」，不改变选曲背景暗度。
- [帧率与输入](pacing.md)可设置桌面游玩帧率、Windows 原始键盘输入和局内统计。点「应用设置」保存，下一次开局生效。
- 在选曲页按 F5 打开调校，输入起止秒数后开启练习。练习包括起点，不含终点，跨边界长条按区间截取，音符仍使用原谱时间轴。循环或重试从选定起点重开。空区间报错，回放和自动演奏不可切换为练习。练习不写成绩和回放。
- [星数算法](stars.md)默认使用 Star Rating Rebirth，也可选择原有 Neko 估算。选曲提示同时显示每秒音符峰值、纵连、和弦和长条比例。

## 结算和个人数据

- 结算页点分析打开[误差分布和准确率曲线](../../game/components/performance_plot.gd)。[统计器](../../src/Core/Play/RoundAnalysis.cs)采集成功按键的时间误差，排除自动超时、长条尾等事件。直方图按 5 ms 分箱，超出 ±100 ms 的值进入边缘分箱，准确率曲线最多 96 个时间点。至少 12 个有效样本才提供单谱偏移建议，需点击确认。偏差可能包含个人操作习惯。
- [成绩](../../src/Library/Selection/SongHistory.cs)保存配置版本、变速参数、随机种子、判定参数和回放编号。取同一谱面、Mod 参数和判定指纹下历史最高分，与本局比较。旧记录可查看，不从缩写猜测缺失参数。追加前检查末行换行，读取时跳过损坏的行。结算等异步写入完毕，分开提示成绩和回放写入失败。
- 点选曲右上角头像查看[本机统计](../../game/pages/profile/profile.gd)。[PlayerStats](../../src/Library/Selection/PlayerStats.cs)汇总已保存通关的分数、局数、游玩时间、平均准确率和最长连击。暂停、失败和练习时长不计入。4K / 7K 各自用最近十次有难度数据的通关计算「星级 × 准确率平方」的移动平均，展示最近 40 个点。旧记录没有的时长和星级不会补估。

## 编辑与导出

首页 **E** 用当前音轨开始，也可从选曲调校页编辑所选谱面副本。[编辑器](../../game/pages/editor/editor.tscn)支持打开 WAV、MP3、OGG，切换空白草稿的 4K / 7K 布局，设置 BPM、起始时间和分拍。点击放置，拖动或指定格数放置长条。可擦除、翻小节、试听定位、撤销重做和保存。键盘可用 PageUp / PageDown、空格、Ctrl+Z、Ctrl+Y、Ctrl+S。

- [网格模型](../../src/Core/Editing/ChartDraft.cs)保留最多 256 步音符操作。网格参数变化不会把已有音符强制吸附到新位置。[项目文件](../../src/Library/Editing/DraftProject.cs)按音轨内容与键数或原谱身份保存到 `user://drafts`。再次打开相同来源可续编。离开前保存，应用切后台时写入当前快照。
- 导出会在所选文件夹创建新 OSZ，内含 `chart.osu` 和音频。写包前回读谱面并核对物件数。可直接打开导出结果游玩，原谱保持原样。编辑器目前输出单 BPM、4/4 拍、单键和长条，不还原多时值变化、SV、特殊音符、故事板或原键音轨道。

## 短测

`dotnet run --project tests/Play -- --studio` 中的[偏移短测](../../tests/Play/OffsetChecks.cs)覆盖 4K 长条、暂停定位、回放复算及 7K 建议。Godot [选曲调节](../../tests/SongSelect/offset.gd)、[暂停建议](../../tests/SongSelect/pause.gd)和[首页还原](../../tests/Home/settings.gd)使用内存配置。Windows 已检查 2560×1440 中文、1280×720 英文及静音重试和续打。未测移动端真机和端到端声学延迟。

同一命令运行[跟拍算法和会话短测](../../tests/Play/CalibrationChecks.cs)。Godot [跟拍交互](../../tests/SongSelect/calibration.gd)用模拟节拍检查键盘、鼠标、触摸、取消、重测和保存。Windows 正式场景还用静音级输出、16 个原生节拍和 12 次模拟点按检查了试听恢复，未做真人听感校准。

`dotnet run --project tests/Play` 覆盖[单局](../../tests/Play/StudioChecks.cs)、[存档](../../tests/Play/SelectionChecks.cs)和[草稿](../../tests/Play/DraftChecks.cs)。使用隔离的用户目录运行 Godot [调校页面](../../tests/SongSelect/studio.gd)、[编辑页面](../../tests/SongSelect/editor.gd) 和[短局](../../tests/SongSelect/round.gd)。最后一项要求设置 `NEKO_ISOLATED_ROUND=1`，使用共享输出和静音播放。
