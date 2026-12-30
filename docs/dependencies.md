# 构建和运行依赖

| 组件 | 用途与来源 | 分发 |
| --- | --- | --- |
| .NET SDK 10 / ASP.NET Core | https://dotnet.microsoft.com/ ，构建验证 SDK 10.0.405 | Windows 预览包带运行时，许可及第三方声明见 notices |
| System.Drawing.Common 10.0.16 | NuGet 官方包，Windows JPEG 与 GDI+，MIT | 包含运行依赖 Microsoft.Win32.SystemEvents 10.0.16，相关声明见 notices |
| FFmpeg | https://ffmpeg.org/ ，可选 H.264 编码，许可随具体构建而变化 | 不捆绑，用户独立安装，测试使用 Linux FFmpeg |
| Virtual Display Driver | 见 driver/README.md，第三方虚拟显示目标 | 不捆绑，按上游条款 |
| HDC / ADB | DevEco Studio / Android SDK Platform Tools，可选 USB 映射 | 不捆绑 |
| Python、Node、PowerShell、Chromium | 开发测试使用，依赖见 tests/README.md | 不捆绑 |

预览版代码和二进制尚未指定项目开源许可证。发布前需要维护者选定许可并复查依赖。第三方组件按各自许可证使用。

图形界面随附 Windows Desktop Runtime 10 的 WPF 和 Windows Forms 托盘组件，许可见 notices 目录。
