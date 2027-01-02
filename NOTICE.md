# YOKKO · 许可说明 / License notices

## 自研代码 / Original code

除另有声明的文件和第三方材料外，YOKKO 自研的客户端、服务端、工具、构建脚本和测试代码（包括 Godot 场景和着色器）均采用 [MPL-2.0](LICENSE)。

The following notice applies to all original YOKKO client, server, tool, build and test code, including Godot scenes and shaders, except where separately licensed. Third-party material is excluded.

> This Source Code Form is subject to the terms of the Mozilla Public
> License, v. 2.0. If a copy of the MPL was not distributed with this
> file, You can obtain one at https://mozilla.org/MPL/2.0/.

从 [Releases](https://github.com/Moekotori/yokko/releases) 选择对应版本，下载 **Source code** 即可取得该版本的源码。分发修改版时，请向接收者提供包含修改的对应源码及获取方式，保留原有许可与署名。

For official builds, open the matching [release](https://github.com/Moekotori/yokko/releases) and download **Source code**. If you distribute a modified build, make the corresponding MPL-covered source with your changes available to recipients, tell them where to get it and preserve the notices.

## 第三方代码与素材 / Third-party code and assets

以下是主要许可入口。第三方组件和素材各自遵循原有条款。代码许可不涵盖音乐、谱面、插画、标识、皮肤、字体或模型数据。

These are key references, not a complete inventory of dependencies. Third-party components and assets retain their own terms. The code license excludes music, charts, artwork, logos, skins, fonts and model data.

| 项目 / Component | 许可与来源 / Terms and sources |
| --- | --- |
| Godot Engine | [MIT · Godot 许可及第三方声明 / License and third-party notices](https://godotengine.org/license/) |
| Etterna MinaCalc · ManiaMapAnalyser · Star Rating Rebirth · PL_MPEG | MIT · [Etterna](native/minacalc/vendor/etterna/LICENSE) · [ManiaMapAnalyser](platform/windows/Mixed/vendor/ManiaMapAnalyser-LICENSE.txt) · [Star Rating Rebirth](src/Core/StarRatingRebirth.NOTICE.txt) · [PL_MPEG](native/video/third_party/pl_mpeg/NOTICE.txt) |
| DanOverlay · 实时发挥估算 / Live performance | MIT · [8DOUL](src/Core/DanOverlay.NOTICE.txt) · [dan-levels.js](https://github.com/acarranzao1a-png/Dan-Overlay/blob/b66038972b007f70951390c303262d8dbf157c96/src/01_overlay_ui/web/result/dan-levels.js) |
| Watari · 皮肤互转 / Skin conversion | MIT · [Watari](platform/windows/Watari/vendor/Watari-LICENSE.txt) · [qoconv](platform/windows/Watari/vendor/qoconv-LICENSE.txt) · [SkiaSharp 与来源 / Dependencies](platform/windows/Watari/README.md) |
| Mixed | [算法和模型来源 / Algorithms and model sources](platform/windows/Mixed/README.md) |
| Windows audio & video | [SoundTouch.Net](platform/windows/Audio/YokkoNeko.Audio.Windows.csproj) · LGPL-2.1-or-later · [DirectShowLib.Standard](game/YokkoNeko.csproj) · LGPL 2.1 · [可选 ASIO SDK / Optional ASIO SDK](docs/maps/audio.md#构建与验证) |
| aerial · McEndu | [GPL-3.0-or-later](src/Library/Skins/Aerial/LICENSE.txt) · [图集与改编 / Artwork and adaptations](src/Library/Skins/Aerial/NOTICE.txt) |
| GenericTheme · Shimi9999 | [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/) · [图集与改编 / Artwork and adaptations](src/Library/Skins/GenericTheme/NOTICE.txt) |
| 字体 / Fonts | [MiSans](game/assets/fonts/MiSans-LICENSE.txt) · [OFL 文件 / OFL notices](game/assets/fonts/) |
| 内置曲目与美术 / Bundled tracks and artwork | [首页 / Home](docs/art/home.md) · [选曲 / Song select](docs/art/song-select.md) |

旧版头像和两张歌曲封面的再分发授权尚未核实。兼容其他游戏的文件格式不代表获得其官方授权或背书，也不改变玩家导入或下载内容的许可。

Redistribution rights for the legacy avatar and two song covers have yet to be verified. File format support implies no official affiliation or endorsement. Imported and downloaded content remains subject to its own terms.
