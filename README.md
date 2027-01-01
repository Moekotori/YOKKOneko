<h1 align="center">
  <img src="game/assets/home/wordmark.svg" alt="YOKKO" width="300">
</h1>

<p align="center">
  一款为键盘和多点触控设计的 4K / 7K 下落式音游<br>
  <a href="https://github.com/Moekotori/yokko/actions/workflows/ci.yml"><img src="https://github.com/Moekotori/yokko/actions/workflows/ci.yml/badge.svg?branch=main" alt="Windows CI"></a>
</p>

YOKKO 内置 **Blue Signal** 和 **Waterfall**，每首都有 4K 和 7K 两个难度。可以直接开打，也可以接入自己的曲库，从结算页找出失误最集中的几秒，回到原谱反复练习。

## 从选曲到复盘

- **接入曲库**　将谱面、曲包或文件夹拖入窗口，或选择已有的 osu! stable / lazer 曲库。支持 [osu!mania、Malody Key、Quaver、Etterna / StepMania、BMS / BMSON、PMS 和 DJMAX](docs/maps/charts.md)。
- **练习难点**　在选曲页的密度图上按两次 **F8** 标出起点和终点，按 **F5** 打开练习面板。可以变速、循环，也可以为区间命名并保存。[练习与找谱](docs/maps/training.md)
- **看清失误**　在结算页查看各轨偏差与长条表现，观看[回放](docs/maps/replays.md)时可暂停，逐个核对按键时机。
- **调整手感**　按 **Ctrl+O** 修改键位，在选曲页调整流速和[打歌皮肤](docs/maps/skins.md)。Windows 支持 [WASAPI 共享、独占和可选的 ASIO](docs/maps/audio.md)。

## 在 Windows 上运行

**玩家**可以先查看 [GitHub Releases](https://github.com/Moekotori/yokko/releases)。如有 Windows x64 完整包，解压到可写目录，保留所有文件并运行 `YOKKO.exe`。若暂无安装包，可按下文从源码启动。

**从源码启动**需要 [Godot 4.6.3 .NET](https://godotengine.org/download/archive/4.6.3-stable/)、.NET 8 SDK、CMake 3.25+ 和 Visual Studio 2022 的「使用 C++ 的桌面开发」工作负载。将 Godot 可执行文件的完整路径写入环境变量 `GODOT4`，或确保终端可以直接运行 `godot`。

在 PowerShell 中执行以下命令，首次构建使用系统自带的 WASAPI，无需 ASIO SDK。

```powershell
git clone https://github.com/Moekotori/yokko.git
cd yokko
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\build-audio.ps1 -WasapiOnly
.\启动游戏.bat
```

之后双击 [启动游戏.bat](启动游戏.bat) 即可。首次启动会导入资源并编译 MinaCalc 和游戏代码。直接在 Godot 编辑器里运行默认场景会进入首页预览。

### 第一局

从首页点 **PLAY**，选中难度后按 **Enter** 开始。按 **Ctrl+Enter** 可以先看自动演示。

| 操作 | 默认键位 |
| --- | --- |
| 切歌 / 切换难度 | ← → / ↑ ↓ |
| 4K | D F J K |
| 7K | S D F 空格 J K L |
| 暂停手动游玩 | Esc |

## 开发与验证

游戏使用 Godot 4 .NET、GDScript 和 C++。Windows x64 是当前主要平台，Android 已在模拟器上验证调试包，iOS 仍待 macOS 构建和真机验证。服务端需要 .NET 10 SDK，本地单人游玩无需启动服务端。

[Windows CI](.github/workflows/ci.yml) 在推送到 `main` 和提交到 `main` 的 PR 上运行，也可在 [Actions](https://github.com/Moekotori/yokko/actions/workflows/ci.yml) 手动触发。它构建原生音频、MinaCalc、游戏 C# 工程和服务端，并检查离线音频、输入、判定与回放。CI 不导出或发布游戏。

只改玩法规则时，可以在仓库根目录单独运行短测。

```powershell
dotnet run --project tests/Play -c Release -- --judgement
dotnet run --project tests/Play -c Release --no-build -- --replay
```

[项目地图](MAP.md) · [平台与导出](docs/maps/platforms.md) · [界面预览](docs/maps/ui.md) · [游玩说明](docs/maps/play.md) · [开发约定](AGENTS.md)
