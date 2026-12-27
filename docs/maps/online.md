# 在线成绩和房间原型

[项目地图](../../MAP.md) · [本机统计](studio.md#结算和个人数据) · [游玩](play.md)

正式游戏暂不加载在线面板。选曲右上角头像可查看本机统计，[下载谱面](downloads.md)独立可用。以下为开发测试保留的功能。

## 独立测试

1. 在仓库根目录用 .NET 10 运行 `dotnet run --project server`。默认地址为 `http://127.0.0.1:5089`。也可运行 `dotnet publish server -c Release -o build/server`，在目标主机启动 `dotnet build/server/YokkoNeko.Server.dll`。通过 `GET /health` 查看已加载的难度数量，默认是四张内置谱。
2. [场景测试](../../tests/Online/lobby.gd)单独加载[在线面板](../../game/pages/online/online.tscn)，连接本机服务并注册测试账号。账号名 3 至 20 个字符，支持文字、数字和下划线，密码 12 至 128 个字符。离线游玩、本机成绩和档案无需登录。手机上的回环地址指向手机自身。
3. 两位玩家各自在本机选同一份谱面和相同参数。房主新建房间，另一人输入八位邀请码。2 至 8 人全员准备后，服务端安排约 7.5 秒的统一倒计时。客户端以服务端时间和本地单调时钟计算剩余时间并预加载。设备速度和网络会影响实际起点。联机模式为同谱各自游玩和赛后比较。
4. 测试客户端可提交单局成绩或有回放的本机最佳。提交包含谱面标识、规则、按键时间和续按记录，不上传曲包、媒体或本地文件路径。服务端从已安装的谱面复算成绩。按谱面、判定和 Mod 配置分别排行，每人保留最佳，返回前 50。复算可校验分数，无法证明输入来自真人。

## 模块与边界

- [客户端](../../platform/online/OnlineClient.cs)和[场景桥](../../game/bridge/OnlineBridge.cs)使用[共享消息](../../src/Runtime/Online/Protocol.cs)。仅回环允许 HTTP，远程地址使用 HTTPS。地址保存在 `user://community.cfg`，密码与会话令牌不写本地偏好。服务端不会主动连接玩家，也不参与本地实时判定。
- [启动入口](../../server/Program.cs)可通过 `--urls`、`--database`、`--charts` 配置监听、数据库和散谱目录。默认 SQLite 位于本机应用数据目录下的 `YokkoNeko/Server/neko.db`。[服务端曲库](../../server/ChartReferee.cs)在启动时读取散谱，默认发布包只附带内置谱面文本。添加自有谱面后重启。客户端仍需自己的音轨。回放提交会拒绝自动演奏、越界输入和挑战失败。服务端按自身谱面识别 SV，拒绝在变速谱上使用 CS 的 [NSV 练习](song-select.md#sv-标记)规则。
- [账号](../../server/Accounts.cs)用 ASP.NET Core Identity 的 PasswordHasher，令牌存于服务进程内，12 小时到期。新登录使旧令牌失效。[SQLite 成绩](../../server/ScoreDatabase.cs)跨重启保存。[房间](../../server/Rooms.cs)随进程退出清空，闲置 30 分钟后回收，支持房主转交和重赛。实现参考 [PasswordHasher](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/consumer-apis/password-hashing?view=aspnetcore-10.0)、[请求限流](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit?view=aspnetcore-10.0)和 [SQLite 参数](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/parameters)。

## 快速验证

解压服务包并安装 ASP.NET Core 10 运行时后，可运行 `dotnet YokkoNeko.Server.dll --check`。自检在回环地址临时启动服务，检查默认谱库后自行关闭，使用内存数据库。Windows 也可以双击 `YokkoNeko.Server.exe` 启动服务。

运行 `dotnet run --project tests/Online`，附加 `-- --godot <Godot .NET 可执行文件路径>` 还会检查场景登录和退出。[短测](../../tests/Online/Program.cs)使用临时数据库与随机回环端口，覆盖两位玩家、规则不匹配、倒计时、成绩校验、重赛和令牌过期。尚未部署到公网，未验证跨设备同步、正式证书和负载。
