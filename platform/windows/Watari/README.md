# Windows 皮肤互转

[操作与格式](../../../docs/maps/skins.md#导出与互转) · [项目地图](../../../MAP.md) · [平台接入](../../../docs/maps/platforms.md)

## 来源和装配

基于 [iceyio/watari d79a48f](https://github.com/iceyio/watari/tree/d79a48f385a6babd43cae0557f240197b285bcb9/packages/convert/src/skin)。[构建脚本](../../../tools/Watari/vendor.mjs)从固定版本的 TypeScript 源码生成 [skins.js](vendor/skins.js)，包含五种格式的写入器、Malody 两个版本的读取器、长条处理和必需的依赖。保留 [Watari](vendor/Watari-LICENSE.txt) 和 [qoconv](vendor/qoconv-LICENSE.txt) 的 MIT 许可。未引入网站、第三方皮肤或谱面转换入口。

[SkinLibrary](../../../game/app/SkinLibrary.cs) 仅在 Windows x64 注入转换器，普通构建及运行不需要 Node.js 或网络。脚本随程序集加载，复用 [Mixed](../Mixed/README.md) 的 ClearScript V8 7.5.1.1，图片使用 [SkiaSharp](https://github.com/mono/SkiaSharp) 3.119.4。发行时保留 Watari 目录下的两份上游许可、SkiaSharp 许可与第三方说明，以及 Mixed 目录下的 V8 许可。

## 调用路径

- [SkinProjection](SkinProjection.cs) 和 [SkinArt](SkinArt.cs) 将已准备的 4K / 7K 局内资源转为 Watari 布局，采样图集、分拍颜色和静态图层。坐标从高 480 的舞台转换到高 768 的舞台。居中的长条尾图补齐透明留白，保持与条身的接触点。
- [SkinConverter](SkinConverter.cs) 每次请求单独创建 V8 实例。只执行内嵌的 [适配脚本](convert.js)、[二进制接口](buffers.js) 和上游模块。脚本通过 [ConversionHost](ConversionHost.cs) 读取已索引条目、提交绘图参数和写出数据。图片以编号引用，[SkinPainter](SkinPainter.cs) 在 CPU 上合成、变换和编码，单次请求结束后释放位图。
- [SkinExport](../../../src/Library/Skins/SkinExport.cs) 校验扩展名、压缩包相对路径与重复条目。最多 8192 项，未压缩内容总计不超过 160 MiB。V8 堆限制 128 MiB，脚本时限 15 秒，取消请求时中断引擎。导入 Malody 时在内存中生成中间资源，再使用现有安装和纹理预算。

## 更新上游

在项目根目录使用独立的上游检出目录。常规开发无需执行此步骤。更新时同步脚本中的版本号、此处链接、许可和格式测试。

```powershell
git clone --filter=blob:none https://github.com/iceyio/watari.git ../watari
git -C ../watari checkout --detach d79a48f385a6babd43cae0557f240197b285bcb9
npm ci --prefix tools/Watari --ignore-scripts --no-audit --no-fund
node tools/Watari/vendor.mjs ../watari
dotnet run --project tests/Watari
```

[短测](../../../tests/Watari/Program.cs)使用临时皮肤库。附加 `-- --samples <新目录>` 可保留内置皮肤的导出包。也可附加 `-- <文件.skin> ...`，在隔离副本上核对已安装的皮肤。
