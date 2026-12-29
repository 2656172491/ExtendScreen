# 开发进度

## v0.1 主机端原型

已实现 TCP 监听、握手校验、确认和断线处理。在 Linux 上用 .NET SDK 10.0.405 执行 `dotnet build windows -warnaserror`，零警告、零错误。启动服务后执行 `python3 tests/handshake.py 127.0.0.1 47831`，6 组测试通过。

## 待验证

1. 在 Windows 11 复测 [主机程序](../windows/README.md)。
2. 用 ArkTS 实现鸿蒙客户端，提供地址输入、连接按钮、显示尺寸上报和状态提示。
3. 在同一 Wi-Fi 下用 MatePad 进行三轮连接、断开和重连，核对两端状态。Android 兼容性尚未验证。

目前没有画面传输、虚拟显示器或 USB 支持。
