# Windows 跨版本增量更新

[项目地图](../../MAP.md) · [构建工具与导出](platforms.md) · [首页](ui.md)

## 玩家入口

解压 GitHub Release 的 Windows x64 ZIP 到可写目录，保留同目录的 `windows.json`、`YOKKOUpdate.exe`、游戏 EXE、PCK 和数据目录，运行 `YOKKO.exe`。改名前的更新器只接受旧文件名，升级到改名版时需先解压一次完整包到新目录，原有用户数据会继续使用。开发预览、普通离线导出、Android 和 iOS 均不启动此流程。

首页右下角版本号可展开[更新面板](../../game/components/update/update.gd)。启动时异步检查，发现新版显示日志与预计下载量。玩家可稍后处理、暂停或继续，离开首页进入游玩会暂停传输。准备完成后点重启更新。估算基于本地签名清单，实际下载还受断点缓存和文件损坏影响。两源不可用时仍可离线游玩。

## 生成与发布

在 Windows 签名账户下按平台地图准备 Godot .NET、.NET SDK、Windows 原生构建环境。把本版面向玩家的简短说明写入 UTF-8 纯文本（最多 4096 个 UTF-16 代码单元）。例如已准备 `build/notes.txt` 时执行以下命令，版本号仅为示例。

```powershell
./scripts/release-windows.ps1 -Version 1.2.3 -NotesFile build/notes.txt
```

[发布脚本](../../scripts/release-windows.ps1)隔离导出和启动自检，再构建独立安装器。[打包程序](../../tools/Release/Program.cs)在 `build/releases/v<版本>/<批次>/assets/` 生成完整 ZIP、签名清单 `windows.json` 和分块包 `windows.bin`。仅 ZIP 用于首次安装。缺 ASIO SDK 可明确选择 `-WasapiOnly`。

要**公开发布**，在相同命令加 `-Publish`。脚本通过已登录的 GitHub CLI 给 [Moekotori/yokko](https://github.com/Moekotori/yokko/releases) 创建正式 Latest Release，标签为 `v主.次.补丁`。发布前确认版本递增、工作区与已推送的 HEAD 一致。脚本按当前磁盘文件打包，使用 HEAD 作为标签目标，不会替你提交、推送或覆盖历史版本。保留正式版本和附件，修订时用更高版本。

发布脚本在签名前将 [MPL-2.0](../../LICENSE) 和对应版本的源码、[许可说明](../../NOTICE.md)链接写入数据目录的 `YOKKO-LICENSE.txt` 与 `YOKKO-SOURCE.txt`，随完整包和增量更新分发。未发布的本地版本可能还没有对应标签。正式发布后核对链接能打开该版本的源码和声明。

签名使用当前 Windows 账户的 CNG 持久密钥 `YokkoNeko.Windows.Release.v1`（ECDSA P-256）。仓库和镜像只保存[公钥](../../platform/windows/Updates/release.pub)。打包后会用内置公钥复验。换机前需安全备份并迁移同一私钥，切勿提交私钥或令牌。丢失私钥且未过渡到新公钥的旧客户端需要重新安装受信任的完整包。

## 更新和恢复

- [应用装配](../../game/app/windows.gd)将[桥接节点](../../game/app/WindowsUpdates.cs)连接至首页。[WindowsUpdate](../../platform/windows/Updates/WindowsUpdate.cs)持有该次会话。[下载源](../../platform/windows/Updates/ReleaseSource.cs)首先读 GitHub 的 `releases/latest/download/windows.json`，随后按已验证的版本读 `releases/download/v<版本>/windows.bin`。超时、响应错误、验签或分块校验失败时切换备用源，禁用降级和同版本覆盖。
- [切块器](../../tools/Release/BlockWriter.cs)按内容确定边界，逐块 Brotli 压缩。[暂存器](../../platform/windows/Updates/UpdateStaging.cs)按 SHA-256 重用本地块，只从目标版本请求缺失的字节范围。服务端每版持有完整的可分段数据包，不需要维护每两版之间的补丁。未完成数据保存在安装目录的 `.neko-update/`，目标改变时清理过期缓存。
- [独立安装器](../../tools/UpdateInstaller/Program.cs)从工作目录运行，等游戏退出后发起[安装事务](../../platform/windows/Updates/InstallTransaction.cs)。先核对两份签名清单和待替换文件，只移除旧清单声明且新版废弃的文件。保留备份至新程序在隔离配置下通过无窗口启动检查，失败恢复旧版。曲库、成绩、设置和其他非托管文件不在替换清单内。
- 意外断电后下次启动会尝试恢复。游戏无法启动时关闭所有游戏进程，双击 `YOKKOUpdate.exe`。若安装器自身替换中断，可运行原先已校验并复制的 `.neko-update/Apply.exe` 无参数恢复。不要提前清空工作目录。安装错误查看 `.neko-update/last-error.log`。清单或更新器本身损坏时重新解压完整包。

## 备用源

[同步脚本](../../scripts/updates/mirror.py)每五分钟拉取 GitHub 正式版，验证签名、总长度和整包 SHA-256 后先落版本文件再原子替换清单。默认保留最近三版。旧安装只需要最新版分块即可直升。镜像无需 GitHub 令牌或签名私钥，不托管完整安装 ZIP。

重建镜像需 Linux、systemd、nginx、Python 3.10+ 及 cryptography。把 [部署目录](../../scripts/updates/)内文件和同一份公钥放在一起，核对 [nginx 路径](../../scripts/updates/yokko-mirror.conf) 和客户端地址。在目标主机该目录以管理员运行 `sh setup-mirror.sh "$NGINX_SITE"`，参数指向单个 HTTPS server 块的站点文件。脚本备份原配置，增加独立的静态目录和低权限定时服务。检查 `systemctl list-timers yokko-mirror.timer`、`journalctl -u yokko-mirror.service` 以及[健康文件](https://echonagi.com/yokko-neko/windows/health.txt)的 Range 响应。

## 快速验证

- `dotnet run --project tests/Updates -c Release` 覆盖跨版插入、主源中断、备用续传、篡改拒绝、损坏修复、启动失败回滚和保留玩家文件。使用本地模拟 HTTP。
- `dotnet run --project tests/Updates -c Release -- <旧版ZIP> <新版assets目录>` 用本地附件模拟双源，解压到临时目录，使用新版独立安装器无界面安装并核对全部文件。仅使用本项目受信任的试用包。
- `godot --headless --audio-driver Dummy --path game --script ../tests/Updates/panel.gd` 运行首页交互样例。
- 已用两个本地签名 Windows 包验证跨版本分段下载、独立安装、启动与全文件校验。HTTPS 镜像此前已验证公网 206 和服务端验签。首次在新仓库发布前，需将线上镜像的同步脚本更新到本仓库版本，确认上游为 `Moekotori/yokko`。发布后核对 GitHub 重定向、镜像自动拉取与实际双源下载。
