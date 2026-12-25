# 练习、成绩分析和编辑器

[返回项目地图](../../MAP.md) · [选曲](song-select.md) · [判定](judgement.md) · [本地回放](replays.md)

## 调校和练习

- 正式选曲点顶栏的游玩设置或 Neko 星级，也可按 **F5**。入口见[设置面板](../../game/pages/play/studio.gd)，[本机偏好](../../game/app/play_tuning.gd)写入 `user://play-tuning.cfg`。谱面偏移使用内容标识和难度编号，重命名文件不影响记录。
- [单局参数](../../src/Runtime/Play/RoundPlan.cs)按谱面毫秒处理。音频时钟减去全局偏移、单谱偏移和可选的 osu!stable 本地与在线偏移之和得到判定时间。正值使判定点推迟，全局范围 ±500 ms，单谱 ±1000 ms，stable 合计限 ±1500 ms。恢复和跳转按相反方向定位音频。画面补偿只作用于绘制，移动判定线和调整轨宽不改变判定窗。
- 音乐和键音各自在当前音量基础上按比例调节，结束后恢复原混音。选曲显示选项中的背景暗度和故事板开关由[显示偏好](../../game/app/play_visuals.gd)另存。
- 从调校页开启练习，也可以暂停后选择当前段、回退 10 秒或手动输入起止秒数。练习包括起点，不含终点，跨边界长条按区间截取，音符仍使用原谱时间轴。循环或重试从选定起点重开。空区间报错，回放和自动演奏不可切换为练习。练习不写成绩和回放。
- [Neko 难度](../../src/Core/Play/ChartDifficulty.cs)在转谱后按速度估算，统计 400 ms 分段峰值、每秒音符数、纵连、和弦和长条比例。用于本机比较，独立于谱面作者等级和第三方星级。实际游玩中动态变速随表现变化，选曲估值无法预知每次调整。

## 结算和个人数据

- 结算页点分析打开[误差分布和准确率曲线](../../game/components/performance_plot.gd)。[统计器](../../src/Core/Play/RoundAnalysis.cs)采集成功按键的时间误差，排除自动超时、长条尾等事件。直方图按 5 ms 分箱，超出 ±100 ms 的值进入边缘分箱，准确率曲线最多 96 个时间点。至少 12 个有效样本才提供单谱偏移建议，需点击确认。偏差可能包含个人操作习惯。
- [成绩](../../src/Library/Selection/SongHistory.cs)保存配置版本、变速参数、随机种子、判定参数和回放编号。取同一谱面、Mod 参数和判定指纹下历史最高分，与本局比较。旧记录可查看，不从缩写猜测缺失参数。追加前检查末行换行，读取时跳过损坏的行。结算等异步写入完毕，分开提示成绩和回放写入失败。
- 点选曲右上角头像查看[本机统计](../../game/pages/profile/profile.gd)。[PlayerStats](../../src/Library/Selection/PlayerStats.cs)汇总已保存通关的分数、局数、游玩时间、平均准确率和最长连击。暂停、失败和练习时长不计入。4K / 7K 各自用最近十次有难度数据的通关计算「星级 × 准确率平方」的移动平均，展示最近 40 个点。旧记录没有的时长和星级不会补估。

## 编辑与导出

首页 **E** 用当前音轨开始，也可从选曲调校页编辑所选谱面副本。[编辑器](../../game/pages/editor/editor.tscn)支持打开 WAV、MP3、OGG，切换空白草稿的 4K / 7K 布局，设置 BPM、起始时间和分拍。点击放置，拖动或指定格数放置长条。可擦除、翻小节、试听定位、撤销重做和保存。键盘可用 PageUp / PageDown、空格、Ctrl+Z、Ctrl+Y、Ctrl+S。

- [网格模型](../../src/Core/Editing/ChartDraft.cs)保留最多 256 步音符操作。网格参数变化不会把已有音符强制吸附到新位置。[项目文件](../../src/Library/Editing/DraftProject.cs)按音轨内容与键数或原谱身份保存到 `user://drafts`。再次打开相同来源可续编。离开前保存，应用切后台时写入当前快照。
- 导出会在所选文件夹创建新 OSZ，内含 `chart.osu` 和音频。写包前回读谱面并核对物件数。可直接打开导出结果游玩，原谱保持原样。编辑器目前输出单 BPM、4/4 拍、单键和长条，不还原多时值变化、SV、特殊音符、故事板或原键音轨道。

## 短测

`dotnet run --project tests/Play` 覆盖[单局](../../tests/Play/StudioChecks.cs)、[存档](../../tests/Play/SelectionChecks.cs)和[草稿](../../tests/Play/DraftChecks.cs)。使用隔离的用户目录运行 Godot [调校页面](../../tests/SongSelect/studio.gd)、[编辑页面](../../tests/SongSelect/editor.gd) 和[短局](../../tests/SongSelect/round.gd)。最后一项要求设置 `NEKO_ISOLATED_ROUND=1`，使用共享输出和静音播放。
