# ExtendScreen

把 Android 或 HarmonyOS 平板用作 Windows 11 的第二块屏幕。可以在电脑上写代码，同时把浏览器或文档拖到平板。画面在本地网络内传输。

**开发预览版** · 已在 Linux 和 Chromium 上测试动态画面。Windows 副屏采集、触控和 MatePad 实机仍待验收。Windows 主机依赖已有的第二显示目标，单屏电脑需要另装 [虚拟显示驱动](driver/README.md)。

## 第一次运行

详细操作见 [快速上手](docs/quickstart.md)。Windows 11 x64 预览包解压后双击 ExtendScreen.exe 打开图形界面。ExtendScreen.Host.exe 保留命令行模式。源码可用 .NET 10 SDK 启动。

~~~powershell
git clone -b dev https://github.com/2656172491/ExtendScreen.git
Set-Location ExtendScreen
dotnet run --project windows
~~~

1. 选择本机 Wi-Fi 地址和编号 0，先测试动态画面。
2. 平板浏览器打开电脑显示的 HTTPS 地址，核对证书指纹后输入 PIN。优先尝试 JPEG。
3. 测试成功后重启主机，选择独立副屏编号。平板发起配对后在电脑按 Y 确认。

| 使用场景 | 入口 |
| --- | --- |
| Wi-Fi 或 USB、H.264、触控 | [操作指南](docs/quickstart.md) |
| Android 与鸿蒙平板 | [浏览器模式](android/README.md) · [鸿蒙工程](harmonyos/README.md) |
| 构建便携包、USB 映射 | [脚本](scripts/README.md) |
| 接口与设计 | [架构](docs/architecture.md) · [协议](docs/protocol.md) · [技术决策](docs/decisions.md) |
| 验收与开发 | [需求](docs/requirements.md) · [进度](docs/progress.md) · [测试](tests/README.md) · [路线图](docs/roadmap.md) · [协作规范](AGENTS.md) |

[第三方依赖](docs/dependencies.md) 各自适用其许可证。项目开源许可证待维护者选定。
