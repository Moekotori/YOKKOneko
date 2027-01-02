# 平台与换机地图

[返回项目地图](../../MAP.md) · [开发约定](../../AGENTS.md)

## 在另一台设备接手

1. 确认项目版本和本地未提交改动。使用 Git 时先查看 `git status -sb` 与 `git log -1 --oneline`，有差异先确认归属。换机前通过版本控制同步源码、资源、配置和地图，工作区里的未提交改动不会自动传到另一台机器。
2. 按下表核对引擎、SDK 和目标平台。以仓库内的版本声明为准，避免编辑器自动升级并批量重写资源。缺失的工具只为当前目标安装。
3. 工程建立后，用匹配版本的 Godot .NET 打开 `game/project.godot`。第一次允许本机生成导入缓存。后续优先运行目标场景或对应的短测试。
4. 交接有未完成的平台工作时，在本页更新已通过的阶段、设备类别、系统版本、复现入口和下一步。项目通用进度只在[根地图](../../MAP.md)维护。

## 工具链与最短命令

正式入口由 [neko_player 导出特性](../../game/project.godot)选用，开发时按[音频地图](audio.md)启动。Godot 预览继续使用独立首页。Windows [故事板视频](storyboard.md)优先使用系统 Media Foundation。遇到无法打开的 MPEG-1 文件，再尝试系统 DirectShow 视频解码器。[游戏工程](../../game/YokkoNeko.csproj)仅在 Windows 目标还原 DirectShowLib.Standard 及其许可文件。无需另装播放器。

[移动视频](../../platform/mobile/Video/MobileVideo.cs)与音频独立，按谱面时钟向后台解码线程请求帧。[Android](../../native/video/src/android_video.cpp) 用 [NDK Media](https://developer.android.com/ndk/reference/group/media) 解码至 YUV 图像，[iOS](../../native/video/src/apple_video.mm) 使用 [AVAssetReaderTrackOutput](https://developer.apple.com/documentation/AVFoundation/AVAssetReaderTrackOutput) 读取 BGRA。两端共用 [MPEG-1](../../native/video/src/mpeg_video.cpp) 路径和 [PL_MPEG 许可](../../native/video/third_party/pl_mpeg/NOTICE.txt)。仅读取本地视频轨，输出尺寸上限为  1280×720，保留原尺寸用于 BGA 裁切。测试入口见[故事板地图](storyboard.md#bms-与-bmson-的-bga)。

| 项目 | 当前决定 | 首次落地时记录 |
| --- | --- | --- |
| Godot | [Godot 4.6.3 .NET](https://godotengine.org/download/archive/4.6.3-stable/) | 对应版本的 .NET 导出模板，设置 `GODOT4` 或使用 PATH。先打开 `game/project.godot` 导入资源 |
| C# | Core、Runtime、Import、Library、桌面游戏为 net8.0，移动游戏和服务器为 net10.0 | 运行 `dotnet build game/YokkoNeko.csproj`，平台条件见[项目文件](../../game/YokkoNeko.csproj) |
| C++ | Windows 音频和[键型分析](song-select.md#键型分析)使用 CMake 3.25+ 和 VS 2022 x64 | [MinaCalc 构建脚本](../../scripts/build-minacalc.ps1)生成 `build/minacalc/Release/neko_minacalc.dll`。正式启动脚本在缺库时构建，修改原生源码后手动重跑脚本。Windows 导出会增量构建并检查 DLL 和许可 |
| [Watari 皮肤互转](../../platform/windows/Watari/README.md) | Windows x64 复用 ClearScript V8，SkiaSharp 在后台处理图片。转换脚本嵌入程序集 | 构建和运行无需 Node.js。保留 SkiaSharp 本机库与 Watari 许可目录。Android、iOS 不装配转换器 |
| [Mixed 段位](../../platform/windows/Mixed/README.md) | Windows x64 通过 NuGet 引入 ClearScript V8，算法和模型嵌入独立程序集 | 常规构建无需 Node.js。随包保留 ClearScript 本机库和 Mixed 许可目录。Android、iOS 不加载 V8 |
| Windows | VS 2022 x64，CMake 3.25+ | `./scripts/export.ps1 -Platform Windows` 默认含 ASIO，缺 SDK 可加 `-WasapiOnly` |
| Android | JDK 17、Android SDK 36、Build Tools 36.1.0、NDK 27.2、CMake、Ninja | 设 `JAVA_HOME`、`ANDROID_HOME`，多个 NDK 可用 `ANDROID_NDK_ROOT` 指定。Godot 编辑器的 Android SDK 和 Java 路径应一致 |
| iOS | macOS、Xcode、iOS SDK、CMake、.NET 10 | 在本机配置签名团队，运行 `bash scripts/export-ios.sh`，用 Xcode 完成签名和部署 |

## 导出与自检

Windows 需要自动更新的发行包从[发布与恢复](updates.md)进入。以下普通导出保留离线开发和平台自检用途。

- 应用图标采用[心跳猫](../art/app-icons/heartbeat.png)，由内置 imagegen 参考首页角色与 ECHO 图标生成。[窗口图标](../../game/assets/brand/yokko.png)独立于玩家头像。[导出预设](../../game/export_presets.cfg)和 [Windows 更新程序](../../tools/UpdateInstaller/UpdateInstaller.csproj)共用[多尺寸 ICO](../../game/assets/brand/export/yokko.ico)。[导出专用目录](../../game/assets/brand/export/)通过 `.gdignore` 排除资源扫描，Android 使用分层自适应图标，iOS 浅深两版只换底色。Windows 用最小工程导出并核对了 EXE 和更新程序内嵌图标，移动端仅核对素材和配置。
- 游戏名称统一为 **YOKKO**。Windows 的 `user://` 仍指向 `Godot/app_userdata/YOKKO Neko`，移动端沿用包标识 `com.yokko.neko`。内置谱面保留原始字节以匹配历史成绩和回放，[曲库](../../src/Library/Selection/MountedSongs.cs)显示新署名。
- [预设](../../game/export_presets.cfg)均使用正式入口。导出插件将内置的两首 OGG、四个谱面原文件和摘要写入包中，[启动时](../../game/app/bundled_music.gd)安装到应用私有目录。桌面发布时带上 EXE、同名 PCK 和完整的 `data_YokkoNeko_windows_x86_64` 文件夹。
- [工程设置](../../game/project.godot)保留文本场景。Godot 4.6.3 导出时转成二进制会重置部分嵌套控件的锚点。Windows 导出自检还会用 Godot .NET 挂载本次 PCK，[检查布局](../../tests/Package/layout.gd)，覆盖设置层、选曲底栏、打歌轨道、暂停和结算。已用解压后的 Windows x64 包在 2560×1440 检查设置、同步、选曲、4K 和暂停画面。移动端尚未复测。
- [导出脚本](../../scripts/export.ps1)产物在 `build/windows` 与 `build/android`。Windows 使用 Release，隔离启动后比对内置文件摘要。[Android 原生脚本](../../scripts/build-android-native.ps1)先构建 ARM64 音频和视频库，再由 Godot 安装所需 Gradle 模板并打包，校验两个 `.so` 文件。执行 `./scripts/export.ps1 -Platform Android`，调试包为 `build/android/YOKKO.apk`。最低 API 26，目标 API 36。用 `adb install -r -t build/android/YOKKO.apk` 安装到测试机。正式签名需要在本机另行配置，再传 `-Release`。
- Windows 导出后可运行 [便携包短测](../../tests/Package/windows.ps1) `./tests/Package/windows.ps1`，也可用 `-Package` 指定解压目录。脚本隔离用户数据，以静音单音符谱和定向窗口消息检查选曲、WASAPI 开局、结算和 YNR 落盘。此项使用 Godot 后备按键，Raw Input 绑定由[游玩短测](../../tests/SongSelect/round.gd)另行检查。
- 可运行 `./scripts/build-android-native.ps1 -Module video -Abi x86_64` 单独编译视频库，默认 ABI 为 arm64-v8a。CMake 设置 `YOKKO_VIDEO_SMOKE=ON` 会生成[无声解码短测](../../native/video/tests/video_smoke.cpp)。两套 ABI 已构建，API 36 x86_64 模拟器通过 H.264 和 MPEG-1 原生开流、颜色、方向、前后定位与释放检查。Android 托管构建通过，未重新导出 APK 或验证真机。
- [iOS 脚本](../../scripts/export-ios.sh)分别为真机和模拟器准备静态音频与视频库，目标是导出 Xcode 工程压缩包。Windows 上只检查了脚本语法和 iOS 条件下关闭 AOT 的托管构建。尚需验证 Objective-C++ 编译、NativeAOT、JSON 元数据、原生链接及签名。
- 参考 [Windows 导出](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_windows.html)、[Android 导出](https://docs.godotengine.org/en/4.6/tutorials/export/exporting_for_android.html) 和[渲染器](https://docs.godotengine.org/en/4.6/tutorials/rendering/renderers.html)。

## 平台接入表

[OBS 与本地接口](live.md#windows-直播)只在 Windows 由 [Godot 工程](../../game/YokkoNeko.csproj)引用，网页和字体由[直播程序集](../../platform/windows/Broadcast/YokkoNeko.Broadcast.csproj)内嵌。移动端保留训练 HUD，隐藏监听服务。

未验证的路径仍为候选实现。桌面和移动共用谱面、判定、计分及回放。平台层只提供设备能力，不维护另一套游戏规则。

| 平台 | 输入和交互 | 音频路径 | 验证状态 |
| --- | --- | --- | --- |
| Windows | 前台 Raw Input、Godot 后备输入、[HID 手柄和 WinMM MIDI](pacing.md#hid-和-midi)、可选[失焦暂停](play.md#失焦与后台运行) | [WASAPI 共享、独占与 ASIO](audio.md) | x64 独立包可启动。开发版 2K 静音短局已验证 Raw Input 绑定和模拟多指，外设为模拟输入 |
| Android | 触点 ID、取消、系统返回、安全区及切后台处理 | [AAudio](../../native/audio/src/aaudio_output.cpp) | API 36 x86_64 模拟器通过 ARM 转译和宿主 GPU 运行 ARM64 调试 APK。已触控选曲和 7K 开局，验证暂停、后台关流、继续和返回。真机及多指待测 |
| iOS | 共用触点跟踪、安全区和前后台处理 | [RemoteIO](../../native/audio/src/remoteio_output.mm) | 待 macOS 导出和真机验证 |

## 首次跨平台验证

- **构建与启动**：先验证最小 Godot .NET 场景能调用 C# Core，再验证目标架构原生库能加载。将 C# 导出、裁剪、AOT 和原生符号问题留在最小样例里排查。旧项目的桌面 DLL 不能作为移动端验证结果。
- **输入**：键盘和触控统一为轨道、按下或抬起、事件时间和稳定顺序。触点按 ID 跟踪，覆盖同时按键、长按松开、触点取消和切后台。若平台只能提供接收时间，要注明精度限制。
- **音频**：用同一首短谱检查试听切入、暂停恢复、切换输出和中断恢复。区分显示补偿、用户校准和设备时钟。单独记录扬声器、有线和蓝牙路径的已测范围。
- **界面**：检查桌面宽屏和手机安全区，确认触控可独立完成选曲、开局、暂停与退出。验证返回前台后无残留触点、重复音频和重复回调。

日常只选受本次改动影响的项目。记录时写清“平台 / 构建配置 / 验证入口 / 通过阶段 / 未覆盖项”，无需每次跑完所有平台。

## 版本控制和本机数据

- 跟踪源码、场景、主题、必要素材、导入设置、Godot 生成的源码伴随 `.uid`、依赖版本声明、脱敏导出预设、构建脚本和地图。移动或改名时一起处理对应 UID，并检查资源引用。
- 运行 [`./tests/Package/resources.ps1`](../../tests/Package/resources.ps1) 检查场景、资源、工程设置及脚本直接加载的 `res://` 路径。缺文件或大小写不符时列出引用位置和目标路径。Windows CI 及 Windows、Android 导出前自动执行。该检查无需启动 Godot，动态拼接路径和着色器编译仍需场景短测。
- 本地生成 `.godot/`、编译缓存、SDK、临时日志和导出产物。首次初始化工程时配置相应忽略规则。不要在不同设备间复制构建缓存。
- 项目资源用 `res://`，可写数据用 `user://` 或平台授权的存储位置。曲库、谱面和皮肤引用使用稳定 ID 或相对路径，外部目录授权由各设备单独维护。
- SDK 位置、签名材料和凭据由环境变量、本机配置或系统密钥存储提供。示例配置只写变量名和用途。共享脚本从仓库位置解析路径，不依赖固定盘符、用户名或当前终端目录。

Godot 参考：[版本控制](https://docs.godotengine.org/en/stable/tutorials/best_practices/version_control_systems.html) · [UID 文件管理](https://godotengine.org/article/uid-changes-coming-to-godot-4-4/) · [C# 平台支持](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/index.html)
