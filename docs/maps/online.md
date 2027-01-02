# 在线大厅与多人游玩

[项目地图](../../MAP.md) · [本机统计](studio.md#结算和个人数据) · [游玩](play.md)

选曲界面按 **F3 → 在线大厅**，或从谱面选项打开[在线面板](../../game/pages/online/online.tscn)。选曲左上角玩家名片可查看本机统计，[下载谱面](downloads.md)独立可用。

## 连接和房间

1. 在仓库根目录用 .NET 10 运行 `dotnet run --project server`。默认地址为 `http://127.0.0.1:5089`。也可运行 `dotnet publish server -c Release -o build/server`，在目标主机启动 `dotnet build/server/YokkoNeko.Server.dll`。通过 `GET /health` 查看已加载的难度数量，默认是四张内置谱。
2. 在大厅填写服务地址，注册或登录。账号名 3 至 20 个字符，支持文字、数字和下划线，密码 12 至 128 个字符。离线游玩、本机成绩和档案无需登录。手机上的回环地址指向手机自身。
3. 两位玩家各自在本机选同一份谱面和相同参数。房主新建房间，另一人输入八位邀请码。2 至 8 人全员准备后，服务端安排约 7.5 秒的统一倒计时。客户端以服务端时间和本地单调时钟计算剩余时间并预加载。设备速度和网络会影响实际起点。联机模式为同谱各自游玩和赛后比较。
4. 在大厅可提交有回放的本机最佳。房间准备后通关自动提交，中途重试转为单机。提交包含谱面标识、规则、按键时间和续按记录，不上传曲包、媒体或本地文件路径。服务端从已安装的谱面复算成绩。按谱面、判定和 Mod 配置分别排行，每人保留最佳，返回前 50。复算可校验分数，无法证明输入来自真人。

尚未准备时关掉面板回到选曲，选好新难度再进大厅点 **当前难度入队**。所有成员都能添加，队列最多 16 首。房主可移除队首、切到下一首或重赛。换曲会清空准备状态，其他成员可定位本机谱面，需自行匹配判定与模组。换曲或重赛时将开过局的谱面保留在最近 32 首历史中。已准备时关掉房间面板会退出房间。

## 练习与转盘

- [大厅](../../game/bridge/OnlineBridge.cs)和[裁判](../../server/ChartReferee.cs)共用[参赛限制](../../src/Runtime/Online/Protocol.cs)。启用键型练习、NSV 练习或自动演奏时，当前配置不能进入房间对战、入队、查榜或提交成绩。关闭练习后重新打开大厅即可。每日挑战和歌单竞赛仍使用独立固定规则。
- BMS 有转盘且有普通音符时，手动盘与 AUTO-SCR 分别匹配房间、读取本机回放、复算和排名。纯转盘谱沿用手动盘。服务端从同一份散谱生成两种排布，原手动盘榜单保持不变。旧协议未传 `AutoScratch` 时默认为关闭，使用自动盘需同时更新客户端和服务端。
- [双账号回环检查](../../tests/Online/MatchChecks.cs)覆盖四种键型练习限制、7K+1S 与 7K 自动盘的加入、准备、成绩复算和分榜。未验证公网、实体盘控或移动端。

## 每日挑战与歌单竞赛

- [赛事页面](../../game/pages/online/events.gd)展示进行中的赛事、截止时间、每谱已用次数、个人最高分和榜单。每日挑战以 UTC 零点换日，4K、7K 各从服务端可用曲库轮换一张。任一组成功提交即计一天，同日两组不重复计数。
- 在 **创建歌单竞赛** 中加入当前难度，返回选曲后可继续添加。草稿只保留在当前客户端会话。每份含 1 至 16 张不同谱面，期限 1 至 168 小时，人数上限 2 至 128，每人每谱 1 至 50 次。每位发起人最多同时开放 5 份。各自选时间游玩，按每谱个人最高分之和排名。
- [赛事桥](../../game/bridge/EventBridge.cs)先在当前曲库匹配同一版本，再向[服务端](../../server/Events.cs)申请本局名额。申请成功即消耗一次机会，载入失败或退出也不返还。固定原速无模组、osu!lazer 判定，通关自动提交按键，重试转为单机。服务端检查用户、谱面、规则、截止时间与一次性参赛编号，复算后写 SQLite。无法据此证明真人实时游玩。提交状态可在重新打开大厅后查看。

## 实时观战

默认关闭。进入 **实时观战 → 开启观战**，把 12 位观战码交给已登录的观众，返回选曲开始一局 4K 或 7K 手动游玩。另一端在同一服务输入观战码。分享者可在大厅停止分享，结算、退出该局、回首页和登出时也会停止。断线后[服务端](../../server/Spectators.cs)在后续请求时清理超过 60 秒未更新的频道。

[观战桥](../../game/bridge/SpectatorBridge.cs)约每 650 毫秒发送一次曲名、部分音符、轨道按放和成绩。[观众界面](../../game/pages/online/watch.gd)用短缓冲绘制简化轨道，有网络延迟，无音频、视频或屏幕采集。回放、自动演奏及区间练习不推送演奏画面。

## Discord 邀请

双方在 Windows 上运行 YOKKO 和 Discord 桌面端，开启[Discord 游戏动态](live.md#discord-游戏动态)，并登录同一地址的在线服务。邀请只在游戏已运行时接收。

- **对战**　房主在未开局且未满员的房间点 **允许 Discord 加入**。收到申请会显示对方的 Discord 用户名，由房主选 **发送邀请** 或 **拒绝**。离开房间面板、失去房主身份、满员或开局会撤下入口。
- **观战**　在 **实时观战 → 开启观战** 后点 **允许 Discord 观战**，回选曲开始支持的手动演奏。停止分享时撤下入口。对战与观战同时只能分享一个。
- **接收**　[邀请提示](../../game/components/discord/inbox.gd)保留两分钟，演奏中不打断操作。点 **打开大厅** 后，[大厅](../../game/pages/online/discord_lobby.gd)校验服务标识并预填邀请码，仍需手动加入或观战。谱面不符时点 **定位邀请谱面**，选好后重新打开大厅并核对判定和 Mod。邀请不会替玩家切换服务、登录或开局。

[分享内容](../../platform/windows/Discord/DiscordInvite.cs)包括临时队伍标识、由服务地址生成的短摘要和邀请码，对战还带谱面标识和房间人数。不传明文服务地址、游戏账号或令牌。点 **撤下 Discord 入口** 或关闭游戏动态可停止展示，已发出的房间码和观战码仍按原服务规则生效。

## 模块与边界

- [客户端](../../platform/online/OnlineClient.cs)和[场景桥](../../game/bridge/OnlineBridge.cs)使用[共享消息](../../src/Runtime/Online/Protocol.cs)。仅回环允许 HTTP，远程地址使用 HTTPS。地址保存在 `user://community.cfg`，密码与会话令牌不写本地偏好。服务端不会主动连接玩家，也不参与本地实时判定。
- [启动入口](../../server/Program.cs)可通过 `--urls`、`--database`、`--charts` 配置监听、数据库和散谱目录。默认 SQLite 位于本机应用数据目录下的 `YokkoNeko/Server/neko.db`。[服务端曲库](../../server/ChartReferee.cs)在启动时读取散谱，默认发布包只附带内置谱面文本。添加自有谱面后重启。客户端仍需自己的音轨。回放提交会拒绝自动演奏、越界输入和挑战失败。服务端按自身谱面识别 SV，拒绝在变速谱上使用 CS 的 [NSV 练习](song-select.md#sv-标记)规则。
- [账号](../../server/Accounts.cs)用 ASP.NET Core Identity 的 PasswordHasher，令牌存于服务进程内，12 小时到期。新登录使旧令牌失效。[SQLite 成绩](../../server/ScoreDatabase.cs)跨重启保存。[房间](../../server/Rooms.cs)随进程退出清空，闲置 30 分钟后回收，支持房主转交和重赛。实现参考 [PasswordHasher](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/consumer-apis/password-hashing?view=aspnetcore-10.0)、[请求限流](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit?view=aspnetcore-10.0)和 [SQLite 参数](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/parameters)。

## 快速验证

解压服务包并安装 ASP.NET Core 10 运行时后，可运行 `dotnet YokkoNeko.Server.dll --check`。自检在回环地址临时启动服务，检查默认谱库后自行关闭，使用内存数据库。Windows 也可以双击 `YokkoNeko.Server.exe` 启动服务。

运行 `dotnet run --project tests/Online`，附加 `-- --godot <Godot .NET 可执行文件路径>` 还会加载[正式游玩场景](../../tests/Online/lobby.gd)，检查登录、创建赛事、谱面匹配、观战码和退出。[短测](../../tests/Online/Program.cs)使用临时数据库与随机回环端口，覆盖两位玩家、规则不匹配、倒计时、成绩校验、重赛、队列、挑战次数、每日连续天数、观战权限和令牌过期。尚未部署到公网，未验证跨设备同步、正式证书和负载。

大厅短测用[模拟 Discord 事件](../../tests/Online/discord.gd)检查分享开关、跨服务拦截和邀请码预填。本机 Discord 桌面端已确认动态更新与加入、观战和加入申请订阅。好友端按钮展示及两位真实 Discord 用户间的邀请流程待验。
