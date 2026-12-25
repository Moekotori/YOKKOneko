# 夏日海岸 · 首页素材

[返回 UI 地图](../maps/ui.md)

- 看板娘直接取自旧 YOKKO 的 `kbn.gif`。按原帧解码为 PNG，15 帧共用 8 张不同纹理，保留原始时序。角色未用生成模型绘制或修改。头像沿用旧版 `Ui/yokko-avatar-256.png`，两张歌曲封面沿用旧版 SongSelect 素材。源项目中这些素材的授权范围尚未单独核实。
- [海边背景](../../game/assets/home/seaside.png) 使用内置 image_gen 工具独立生成，无人物。按钮、图标和 [YOKKO Neko 字标](../../game/assets/home/wordmark.svg) 使用项目内独立 SVG。
- 设置页从同一张海边背景取标题区的天空。[磁带](../../game/pages/settings/tape.svg)、[卷轴](../../game/pages/settings/spool.svg)、[心跳线](../../game/pages/settings/tune.svg)和[分类选中条](../../game/pages/settings/ribbon.svg)均为本项目绘制的 SVG，动效见[设置抽屉](../maps/ui.md#设置抽屉)。
- 看板娘互动使用独立绘制的[小鱼](../../game/assets/home/mascot/fish.svg)和[皇冠](../../game/assets/home/mascot/crown.svg)，运行时叠加在原始帧上。
- 两段试听为本次制作的合成器短曲。Blue Signal 128 BPM，Waterfall 108 BPM。首页节拍仅驱动界面，不能用于判定。
- 菜单默认使用 [Noto Sans SC](https://github.com/google/fonts/tree/main/ofl/notosanssc) 与 [Outfit](https://github.com/google/fonts/tree/main/ofl/outfit)。[menu-sc.ttf](../../game/assets/fonts/menu-sc.ttf) 是保留字重轴的菜单中文子集，覆盖「开始游戏、编辑器、在线游戏」的 9 个汉字。预览还支持 [Audiowide](https://github.com/google/fonts/tree/main/ofl/audiowide) 和 [Noto Serif SC](https://github.com/google/fonts/tree/main/ofl/notoserifsc) 900 中文标题。更换标题时检查中文子集覆盖范围。OFL 许可随字体保留。
- 交互参考本机 osu!lazer 版本 `69de74737e` 的 `osu.Game/Screens/Menu/OsuLogo.cs`、`ButtonSystem.cs`。使用自己的字标、节拍反馈与听歌模式实现。

## 背景生成提示词

> Create a full bleed 16:9 landscape 2D Japanese rhythm game title screen BACKGROUND ART ONLY. No text, no people, no characters of any kind. A delightful summery lo-fi city pop J-pop album illustration of a sunny seaside listening spot. Vibrant cyan/sky blue, ultramarine ink, lemon yellow, white, small brilliant pink accents. Clean stylized anime cel art, confident expressive blue contour linework on foreground items, sharp sparkling highlights, graphic design compositions of colour and shadow, soft painted cloudscapes. High-end polished commercial anime game key art. No realism.
>
> IMPORTANT layout: A low aqua-painted plank picnic table in close foreground along the BOTTOM 22% at the right, in sunshine, horizontal, extends from x=45% off right edge. Leave the tabletop COMPLETELY EMPTY between x=53% and x=85% because a physical object will be placed on it later. On the extreme far right edge of the table a detailed tropical blue ramune soda float in a tall clear glass with ice cubes, a lemon slice, cherry, and diagonal red & white striped straw, lush hibiscus and leaves at the extreme right. A cute chunky yellow vintage portable cassette player with a transparent pink tape on the far left end of the table at x=48%, y=88%, with a white wired earbud cord snaking off edge. A few small stickers, shells, glints of sunlight and soft palm leaf shadows on the table.
>
> Behind the table at the right are railings, a vivid turquoise ocean with bright glimmers and small islands and a few sailing boats at the horizon line y=68%, and an infinite gradient sky from deep glorious cerulean at the top RIGHT to pale bright cyan and almost white on the LEFT. Huge luminous billowing cumulus framing the right edge. A few sparse angular confetti shapes in yellow, pink, white, music notes, sparkling star shapes in the open blue sky. On the far upper right edge a few windblown palm leaves. Keep the middle-right area open blue sky. The left 42% should be extremely simple, airy pale sky with soft clouds that fade almost to pure white and perhaps a distant contrail, for overlaying UI later. A few pink and deep blue flowers in the very bottom left corner. Continuous panorama. Absolutely NO people, NO mascots, NO faces, NO animals, NO cardboard boxes, NO sign, NO text, NO watermark, NO user interface.
