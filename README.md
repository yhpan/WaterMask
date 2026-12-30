# WaterMask · EXIF 照片水印与边框工坊

参考 **Copicseal** 打造的 Windows 本地绿色便携照片水印与边框工具。基于 **.NET 10 WPF + Windows 原生 WIC / DirectWrite / DirectX 管线**构建，零第三方库膨胀，整体绿色版体积仅约 **392 KB**。

## 核心特性

1. **自动识别 EXIF 参数（Windows 原生 WIC 高速解析）**
   - 自动读取相机品牌（Make）、型号（Model）、镜头（LensModel）、焦距、光圈、快门速度、ISO、拍摄时间与旋转方向（Orientation `1..8` 自动摆正）。
   - 支持手动编辑任意 EXIF 参数或补充自定义署名。
   - 支持自定义参数模板变量：`{Make}` `{Model}` `{Camera}` `{Lens}` `{Focal}` `{Aperture}` `{Shutter}` `{ISO}` `{Date}` `{DateTime}` `{Custom}`。

2. **6 套 Copicseal 风格内置模板**
   - **经典白底边框 (`ClassicBottomBar`)**：极简画廊白框 + 品牌矢量徽标 + 曝光参数铭牌。
   - **毛玻璃悬浮框 (`BlurCard`)**：原图高斯模糊底衬 + 圆角阴影悬浮主图。
   - **拍立得复古框 (`PolaroidVintage`)**：复古暖白拍立得留白排版。
   - **暗黑胶片框 (`DarkCinema`)**：深色影院质感边框与微细内框线。
   - **无框内嵌角标 (`InnerOverlay`)**：支持半透明底框与阴影文字，九宫格定位。
   - **复古时间戳 (`RetroStamp`)**：经典胶片/石英日期与曝光参数印记。

3. **高度自由的水印样式与位置自定义**
   - **九宫格锚点 + 水平/垂直微调滑块 + 预览画布直接拖拽移动位置**。
   - 支持画布比例切换（原图自适应 / `1:1` / `4:5` / `3:4` / `16:9`）、信息栏上下位置切换、边框边距、圆角、阴影、模糊半径、字体、字号、透明度与内置调色盘。
   - 内置矢量相机品牌 Logo（Sony / Canon / Nikon / Fujifilm / Leica / Hasselblad / Apple / Lumix / Olympus / DJI / Xiaomi / Ricoh / Pentax / Sigma / Huawei 等），并支持导入自定义 PNG/图片 Logo。

4. **绿色便携 & 批量高画质导出**
   - 无需安装，不写注册表，预设方案保存在同目录 `presets.json`。
   - 支持拖拽照片/文件夹导入，实时 WYSIWYG 预览，单张/批量导出 JPEG 或无损 PNG。

## 绿色版目录

- 可直接运行：[WaterMask_Portable\WaterMask.exe](WaterMask_Portable/WaterMask.exe)
- 运行环境要求：Windows 10 / 11（需系统已安装 .NET 10 Desktop Runtime；当前开发机已自带）。
- 若需打包给完全没有安装 .NET 运行时的其他电脑使用，可在联网环境执行：
  `dotnet publish WaterMask.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o WaterMask_Standalone`
