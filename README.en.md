<h1 align="center">
  <img src="game/assets/home/wordmark.svg" alt="YOKKO" width="300">
</h1>

<p align="center">
  <a href="README.md">简体中文</a> · <strong>English</strong><br><br>
  <strong>Completely free to play. All YOKKO code is open source.</strong><br>
  A vertically scrolling rhythm game for keyboards and multi-touch screens<br>
  <a href="LICENSE">MPL-2.0</a> · <a href="https://github.com/Moekotori/yokko/releases">Download</a> · <a href="https://github.com/Moekotori/yokko/issues/new/choose">Give feedback</a><br>
  <a href="https://github.com/Moekotori/yokko/actions/workflows/ci.yml"><img src="https://github.com/Moekotori/yokko/actions/workflows/ci.yml/badge.svg?branch=main" alt="Windows CI"></a>
</p>

YOKKO comes with **Blue Signal** and **Waterfall**, each with a 4K and a 7K chart. Play a song, find the few seconds where you missed the most notes, then loop that section until it clicks.

## From song select to replay

- **Bring your library.** Drop charts, packs or folders into the window. Press **B** on the home screen to mount an existing osu! stable or lazer library in read-only mode.
- **Practice a tricky section.** On the density graph in song select, press **F8** once at each end of the section. Press **F5** to change the playback rate, loop the section or save it under a name. [Practice guide](docs/maps/training.md)
- **Review a run.** Check timing by lane and hold note accuracy on the results screen. Pause a [replay](docs/maps/replays.md) to inspect individual keystrokes.
- **Adjust the feel.** Press **Ctrl+O** to remap keys. Change scroll speed and [skins](docs/maps/skins.md) in song select. Windows supports [shared and exclusive WASAPI, plus optional ASIO](docs/maps/audio.md).

## Supported charts

| Game or format | Files you can open |
| --- | --- |
| osu!mania (1K–20K) | `.osu`, `.osz` |
| Malody Key | `.mc`, `.mcz` |
| Quaver (4K / 7K) | `.qua`, `.qp` |
| Etterna / StepMania | `.sm`, `.ssc`, `.smzip` |
| BMS / BMSON and 9-key PMS | `.bms`, `.bme`, `.bml`, `.bmson`, `.pms` |
| DJMAX Online / RESPECT series | Unencrypted keyboard charts in `.pt` or `.bytes` format |
| O2Jam (PC 7K) | `.ojn` with its sample bank or a matching audio track in the same folder |

You can also drop ZIP packs directly into the game. Support for keysounds, scroll changes, background video and special notes varies by format. See the [chart guide](docs/maps/charts.md) for details. [Skins](docs/maps/skins.md) and [replays](docs/maps/replays.md) have their own compatibility lists. The detailed guides are in Chinese.

## Run on Windows

**Players** can check [GitHub Releases](https://github.com/Moekotori/yokko/releases) for a Windows x64 ZIP. Extract the entire archive to a writable folder and run `YOKKO.exe`. If no package is available, follow the build instructions below.

**Building from source** requires [Godot 4.6.3 .NET](https://godotengine.org/download/archive/4.6.3-stable/), the .NET 8 SDK, CMake 3.25+ and Visual Studio 2022 with the **Desktop development with C++** workload. Set `GODOT4` to the full path of the Godot executable or make `godot` available on your PATH.

Run these commands in PowerShell. This build uses WASAPI and needs no ASIO SDK.

```powershell
git clone https://github.com/Moekotori/yokko.git
cd yokko
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\build-audio.ps1 -WasapiOnly
.\启动游戏.bat
```

The first launch imports assets and builds MinaCalc and the game code. After that, double-click [启动游戏.bat](启动游戏.bat) to play. Running the default scene from the Godot editor opens a home screen preview.

### Your first song

Choose **PLAY** on the home screen, select a difficulty and press **Enter** to start. Press **Ctrl+Enter** instead to watch autoplay.

| Action | Default keys |
| --- | --- |
| Change song / difficulty | ← → / ↑ ↓ |
| 4K | D F J K |
| 7K | S D F Space J K L |
| Pause during manual play | Esc |

## Development and testing

YOKKO uses Godot 4 .NET, GDScript and C++. Windows x64 is the primary platform. The Android debug build has been tested on an emulator. iOS still needs a macOS build and device testing. The server requires the .NET 10 SDK. Local single-player works without a server.

[Windows CI](.github/workflows/ci.yml) runs on pushes and pull requests to `main`. You can also start it from [Actions](https://github.com/Moekotori/yokko/actions/workflows/ci.yml). It builds native audio, MinaCalc, the Godot C# project and the server, then checks offline audio, input, judgement and replays. It does not export or publish the game.

For gameplay rule changes, run these focused checks from the repository root.

```powershell
dotnet run --project tests/Play -c Release -- --judgement
dotnet run --project tests/Play -c Release --no-build -- --replay
```

[Project map](MAP.md) · [Platforms and exports](docs/maps/platforms.md) · [UI previews](docs/maps/ui.md) · [Gameplay](docs/maps/play.md) · [Development guidelines](AGENTS.md)

## Feedback

[Search existing issues](https://github.com/Moekotori/yokko/issues) first, then choose a form in English or Chinese. For compatibility reports, include the file format, difficulty and timestamp if possible. Remove personal details and only share samples you have permission to publish.

[Report a bug](https://github.com/Moekotori/yokko/issues/new?template=02-bug-en.yml) · [Report a chart, skin or replay issue](https://github.com/Moekotori/yokko/issues/new?template=04-compatibility-en.yml) · [Request a feature](https://github.com/Moekotori/yokko/issues/new?template=06-feature-en.yml)

## Code and content licenses

YOKKO is completely free. All original YOKKO client, server and tool code is open source under the [Mozilla Public License 2.0](LICENSE). If you distribute binaries, make the corresponding MPL-covered source, including your changes, available under the MPL and tell recipients how to obtain it.

See the [license notices](NOTICE.md) for third-party code, fonts, skins and other assets. Game names identify compatible formats. Use charts, music and assets you have permission to use. Importing them grants no right to redistribute them.
