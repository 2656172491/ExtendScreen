# ExtendScreen

把平板用作 Windows 11 的独立扩展屏。在笔记本上写代码时，可把浏览器或文档拖到平板上，两块屏幕分别显示不同内容。

**当前状态**　已有 .NET 握手服务和 [鸿蒙客户端原型](harmonyos/README.md)，协议回环测试已通过，鸿蒙编译及真机测试待完成，尚不能显示桌面。先在 HarmonyOS 5.x 上验证 Wi-Fi 连接，再实现视频传输和扩展桌面。USB 与 Android 客户端均在计划内。

## 从这里开始

~~~powershell
git clone https://github.com/2656172491/ExtendScreen.git
Set-Location ExtendScreen
git switch feat/wifi-handshake
~~~

先读 [Codex 开发规范](AGENTS.md) 和 [开发进度](docs/progress.md)。首个任务只验证两端能否建立连接并交换显示参数。

| 设计资料 | 主要内容 |
| --- | --- |
| [需求](docs/requirements.md) | 设备、办公场景和验收条件 |
| [架构](docs/architecture.md) | 平台分工与画面传输 |
| [通信协议](docs/protocol.md) | 首次握手示例和异常处理 |
| [路线图](docs/roadmap.md) | 各版本交付目标 |
| [技术决策](docs/decisions.md) | 选型原因和待验证问题 |

## 仓库结构

[Windows 主机](windows/README.md) · [鸿蒙客户端](harmonyos/README.md) · [Android 客户端](android/README.md) · [驱动](driver/README.md) · [共享模块](shared/README.md) · [脚本](scripts/README.md) · [测试](tests/README.md)

计划开源，许可证待定。
