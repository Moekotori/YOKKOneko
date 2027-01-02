# 训练 HUD、布局分享和本机直播

[项目地图](../../MAP.md) · [游玩界面布局](play.md#游玩界面布局) · [个人目标与回放练习](training.md) · [设置](ui.md#设置抽屉)

## 训练 HUD

打开 **Ctrl+O → 外观 → 游玩界面 → 编辑布局**，也可以从暂停页进入 **设置 → 编辑布局**。选好皮肤和键数组，在「套用布局」选择「训练统计」，或从右侧「训练」单独添加组件。点「应用」才会保存。旧布局保留原样。编辑器的数字和曲线为示例。

| [组件](../../game/gameplay/hud/training/) | 数据与限制 |
| --- | --- |
| [实时段位](#实时段位) | 4K Reform / 7K Regular 谱面难度、当前发挥、准确率与目标差值。下方是整谱按键密度和本局进度。 |
| 目标与容错 | [课程门槛](../../src/Core/Dans/DanRules.cs)优先，其次是准确率挑战、[本谱面本键数同倍率的个人目标](../../src/Library/Selection/TrainingGoals.cs)。个人目标通过选曲页 Ctrl+G 创建。未完成目标先按 P1 至 P5，再按准确率从低到高选取。全部完成时保留最高目标。变速和片段练习跳过个人目标。 |
| 难度进度条 | 沿判定时间显示整谱进度，练习区外调暗。可切换综合负荷、左右手、按键密度、纵连密度和长条占用。粉色标记来自[最近匹配的本机回放](../../src/Library/Selection/SectionHistory.cs)。各副本可用不同曲线。 |
| 每轨按键频率 | [最近一秒的按下数](../../src/Runtime/Play/Training/KeyLoad.cs)、各轨峰值和全局同时峰值。L / R 按物理列划分，奇数键的中键单列为 C。排除重复按下及暂停恢复时重新接住的长条。 |
| 按键偏差 | [最近 64 条判定记录](../../src/Core/Play/TimingWindow.cs)中有实际输入的非 Miss 样本。负值偏早，正值偏晚。正好命中的样本参与均值及 UR，不参与早晚比例。条尾单独统计。每个偏差按该次击打的倍率换算为实际游玩毫秒。近期 UR 为总体标准差的十倍，不足两次显示横线。 |
| 本次练习 | [本局连续手打](../../src/Runtime/Play/Training/PracticeRun.cs)累计有效时长、尝试、最远进度和最高连击。自动循环、主动重试都增加尝试，只有主动重试增加重试数。暂停、恢复和跳过前奏不增加尝试。最佳准确率与最近五次趋势只记完整且未失败的演奏。更换练习片段或重新选曲清空。回放和自动演奏隐藏这一项。 |

**余量**按「最高可达准确率减目标」显示百分点。例如最高可达 99.27%，目标 98%，余量为 +1.27。失格、无目标时显示横线，未启用目标时仍可看 MAX。这是准确率上限，体力和暂停规则仍由各自的判定逻辑决定。

[动态文字](../../game/pages/play/hud/tokens.gd)可插入 `{TargetAcc}`、`{Margin}`、`{PeakKPS}`、`{LeftKPS}`、`{CenterKPS}`、`{RightKPS}`、`{RecentUR}`、`{MeanMs}`、`{TailMs}`、`{Attempts}`、`{RunTime}` 和 `{Retries}`。

[曲线](../../src/Runtime/Play/Training/TrainingCurve.cs)只在使用该组件或开启直播后于开局准备阶段生成，重试与暂停复用。4K / 7K 使用 [SectionStudy](../../src/Core/Play/SectionStudy.cs)，按整谱时间压缩为 112 个区间，保留各区间峰值。缺少负荷模型或倍率动态变化时回退至密度。其他键数使用整谱按键密度。

### 实时段位

「训练 → 实时段位」默认关闭。可[单独预览](../../game/gameplay/hud/dan/meter.tscn)，也可套用「训练统计」。原有布局不自动添加。该组件直接读取游戏快照，无需 tosu 或网络。

- [开局准备](../../src/Runtime/Play/RoundDan.cs)在后台使用整张转谱后的谱面，练习截取不改变谱面评级。Windows x64 与选曲、结算共用 [Mixed](../../platform/windows/Mixed/README.md)。上方红字是常规段位，旁边为难度名、失误数和剩余谱面时间。超出量程保留上下界。缺少数值时无法推算发挥，用横线占位。未装配 Mixed 的平台仅使用[已有估算](song-select.md#键型分析)。
- [发挥估算](../../src/Core/Play/DanPerformance.cs)参考 [DanOverlay 的 accWorth 与 playedAt](https://github.com/acarranzao1a-png/Dan-Overlay/blob/b66038972b007f70951390c303262d8dbf157c96/src/01_overlay_ui/web/result/dan-levels.js)。按本局判定规则的准确率，以 96% 对应谱面等级，分五档显示。开局用相当于 150 次判定的参考值减小波动，随剩余物件比例降至零。原换算来自 4K 散键，7K 与其他判定模式沿用该曲线，仅供参考。
- PASS 表示仍在游玩且低于参考线，TO CLEAR 是当前差距，达到后显示 CLEAR 与超出值。普通谱以 96% 为参考，段位挑战读取[本段目标](../../src/Runtime/Play/Training/TrainingTarget.cs)，不替代正式结算。首次判定前显示 READY，失格或无准确率门槛时不显示达标提示。
- [图形](../../game/gameplay/hud/dan/DanGraph.cs)复用开局缓存的 176 格起键密度，白点跟随判定时间，红色为已打部分，灰色为剩余部分。记录失误位置时标出本局失误，同一小格内合并。片段练习与自动演奏不记录位置。
- Windows 2K 检查了 4K / 7K [训练预设](../../tests/Hud/training.gd)、4K 静音短局和 7K 无界面开局。运行 `dotnet run --project tests/Play -- --hud` 检查换算、图尾失误与重试。移动端及整曲真人发挥尚未验证。

## 布局分享

在[编辑器顶部](../../game/pages/play/hud/share.gd)点「导入 / 导出」。整套导出当前皮肤和键数组的布局，包含游玩区域。也可只导出选中的单个组件。导入整套布局替换当前草稿，导入单个组件优先保留已有设置并增加副本。可以撤销、取消或应用。分享文件不含皮肤本体。

[.ynhud v1](../../game/app/hud_pack.gd) 是 UTF-8 JSON。附图按内容去重后嵌入，接收端校验摘要和[图片尺寸](../../game/bridge/HudPicture.cs)。仅接受已知组件和属性。文件上限 48 MiB，内嵌图片合计 32 MiB，单图 16 MiB。每组最多 48 个副本、8 张图片。取消编辑时[清理未使用的新图片](../../game/app/hud_pictures.gd)。

## Discord 游戏动态

Windows 正式入口按 **Ctrl+O → 外观 → Discord 游戏动态**，也可搜索 RPC。[开关](../../game/pages/settings/discord.tscn)默认开启，手动关闭后会记住选择，恢复默认设置会重新开启。偏好保存于 `user://discord.cfg`。启动本机 Discord 桌面端即可自动连接。状态为「已连接」表示客户端已确认更新，其他人能否看到还取决于 Discord 的活动隐私设置。关闭或正常退出会请求清除。移动端和独立预览未接入。

[应用节点](../../game/app/WindowsDiscord.cs)使用 YOKKO 公开应用 ID 和 `heartbeat` 图标，跟随界面语言。动态可显示当前页面、首页试听、曲名、曲师、难度、键型、模式、倍率、Mod、准确率、连击和时间信息。选曲停稳后更新，单局状态变化时和演奏中每 15 秒读取[公开快照](../../src/Runtime/Play/RoundPresence.cs)。[动态格式](../../platform/windows/Discord/DiscordActivity.cs)按音频位置、区间和实际倍率换算进度，暂停、结算和动态倍率不显示倒计时。回放、自动演奏、练习、段位、多人对战、每日挑战和歌单竞赛有独立标记。

普通动态提供项目 GitHub 按钮。带有效谱面集编号的 osu!mania 和 Quaver 曲目还会提供[公开谱面页和封面链接](../../platform/windows/Discord/DiscordChart.cs)，心跳猫作为小图标。链接由站点和数字编号生成，不上传本地封面或音频。主动开启[对战或观战邀请](online.md#discord-邀请)后改用 Discord 邀请入口，暂停显示自定义按钮。

[后台客户端](../../platform/windows/Discord/DiscordClient.cs)通过 [Discord 本机 RPC](https://docs.discord.com/developers/topics/rpc) 连接，合并重复动态并在重连后重发最新一条。撤下邀请时跳过普通更新的等待。无需机器人令牌、Discord 登录凭据或 OBS 服务。运行 `dotnet run --project tests/Discord` 使用[独立模拟管道](../../tests/Discord/Program.cs)检查握手、进度、谱面链接、事件订阅、加入申请回复、撤下、重连与清除，测试不会连接玩家的 Discord。

## Windows 直播

1. 按 **Ctrl+O** 搜索 **OBS**，在「外观」打开[OBS 直播与本地接口](../../game/pages/settings/broadcast.tscn)。默认关闭。监听地址固定为 `127.0.0.1`，默认端口 `24056`，关闭后可改为 1024 至 65535。开关与端口保存在 `user://broadcast.cfg`。
2. 点「编辑直播布局」打开[本机编辑页](../../platform/windows/Broadcast/web/studio.html)。选 4K、7K 示例或实时数据。可以切换两侧、底栏、训练预设，拖动或用方向键调整，按 Shift 每次移动 10 个设计单位。支持独立显隐、缩放、强调色与底色不透明度。浏览器按当前地址记住布局。
3. 在编辑页点「复制 OBS 地址」。在 OBS 新建「浏览器」源，粘贴地址，宽高设为 **1920 × 1080**。编辑后的布局参数写在地址里，调整后需要更新 OBS 中的地址。游戏设置中的复制按钮提供默认布局。
4. [透明页](../../platform/windows/Broadcast/web/overlay.html)只显示真实数据。示例轨道和背景仅在编辑页出现。暂停和结算保留最后画面，离开谱面或断线清空，连接恢复时重新订阅。直播配置独立于游戏内布局和 Shift+Tab。

[Windows 装配](../../game/app/WindowsBroadcast.cs)跟随应用生命周期，移动端隐藏入口，不引用[监听服务工程](../../platform/windows/Broadcast/YokkoNeko.Broadcast.csproj)。网页资源随程序集分发，无需安装 Node 或另起后台程序。开启时同机程序可以读取下列公开字段。接口不提供设备操作、账号信息、本机路径、曲库文件或写入操作。

## 只读接口 v1

| 地址 | 用途 |
| --- | --- |
| `http://127.0.0.1:24056/` | 编辑页，支持 `?lang=zh_CN`、`en`、`ja`、`ko` |
| `http://127.0.0.1:24056/overlay` | 默认透明源，布局参数由[布局编码器](../../platform/windows/Broadcast/web/layout.js)生成 |
| `http://127.0.0.1:24056/api/v1/state` | GET 一次当前 JSON 快照 |
| `ws://127.0.0.1:24056/ws/v1` | 只读 WebSocket，连接后立即返回当前状态，之后有新快照才推送 |

HTTP 与 WebSocket 均支持 `fields=song,play,keys,timing,training,curve`，省略返回全部可用组。WebSocket 另支持 `hz=1` 至 `60`，默认 30，代表发送上限。示例为 `ws://127.0.0.1:24056/ws/v1?fields=play,keys&hz=20`。非法频率或未知字段返回 400。浏览器必须同源，原生客户端可省略 Origin。最多同时 8 个 WebSocket 连接。向套接字发送应用消息会断开。

[JSON 字段](../../platform/windows/Broadcast/LiveJson.cs)始终含 `version`、`sequence`、`generation` 和 `state`，状态为 `idle`、`loading`、`playing`、`paused` 或 `results`。无局内快照时不含数据组，使用时先检查组是否存在。新局、重试、恢复、回放定位会更新 generation。重新连接或 generation 改变时清空本地事件游标。sequence 允许跳号。

| 字段组 | 含义 |
| --- | --- |
| `song` | 曲名、曲师、难度名、模组、规则、实际键数 |
| `play` | 模式 manual / replay / auto，谱面时间与范围（毫秒）、倍率、课程曲序、失败、血量（0 至 1）、分数、连击、判定数。准确率和可达上限为 0 至 100 |
| `keys` | 按键位图、每轨与左右中 KPS、峰值、累计按下数、最多 32 条按下和抬起。轨道下标从 0 开始，timeMs 为折算后的游玩时钟，counted 表示计入 KPS |
| `timing` | 全局 UR、近期 UR、早晚次数、每轨和条尾均值、最近最多 16 条判定。chartMs 为谱面时间，errorMs 为带正负号的实际游玩毫秒 |
| `training` | 目标来源、目标百分比、余量（百分点）、失格状态。手打另含尝试、重试、时长、最远进度、最佳成绩、连击与趋势。暂无读数时为 null |
| `curve` | endMs、metric 和 112 个 0 至 100 的相对高度。metric 为 pressure 或 density |

外部工具用 `keys.edgeCount`、`timing.hitCount` 和各事件的 `id` 去重。客户端落后时可能跳过事件，回放请使用游戏的回放文件。[Bridge](../../game/bridge/BroadcastTap.cs)限速发布，[Runtime](../../src/Runtime/Broadcast/LiveFeed.cs)用三个预分配槽交换最新只读快照，序列化和网络 I/O 在[平台侧](../../platform/windows/Broadcast/LoopbackServer.cs)执行。

## 快速验证

- `dotnet run --project tests/Play --no-restore -- --live` 覆盖训练数据、课程、回放定位和自动演奏。`--training` 覆盖个人目标和已有练习流程。
- `dotnet run --project tests/Broadcast` 覆盖 HTTP、WebSocket、过滤、来源限制、关闭和端口复用。`-- --preview` 可手动输入 playing、paused、results、idle 和 quit 验证编辑器。
- 使用临时 APPDATA 和 LOCALAPPDATA，设置 `NEKO_ISOLATED_ROUND=1`，`NEKO_ISOLATED_LIBRARY`、`NEKO_TEST_OUT` 指向临时目录。Godot .NET 从 game 运行 [训练预设](../../tests/Hud/training.gd)、[分享](../../tests/Hud/share.gd)、[组件](../../tests/Hud/widgets.gd) 和 [Windows 设置与短局](../../tests/Hud/broadcast.gd)。网络短局使用 `--max-fps 100`，按真实时间等待本机响应。
- Windows 已验证 2K 编辑器和设置界面、内置谱短局、浏览器中的透明源和重连。OBS 客户端采集、移动端真机和系统原生文件选择器操作待验证。
