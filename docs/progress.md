# 开发进度

## v0.1 主机端原型

已实现 TCP 监听、握手校验、确认和断线处理。在 Linux 上用 .NET SDK 10.0.405 执行 `dotnet build windows -warnaserror`，零警告、零错误。启动服务后执行 `python3 tests/handshake.py 127.0.0.1 47831`，6 组测试通过。

## v0.1 鸿蒙客户端原型

已添加 ArkTS 工程、地址与端口输入、屏幕尺寸上报、握手反馈、取消及手动重连。在 Linux 上运行 Node.js 24 的 `node tests/client.mjs 47831`，协议检查和三轮 .NET 回环握手通过。Python 主机测试复测 6 组通过。工程配置已检查 JSON 语法。

## 待验证

1. 在 Windows 11 复测 [主机程序](../windows/README.md)。
2. 在 DevEco Studio 编译、签名并验证 [鸿蒙客户端](../harmonyos/README.md)。当前环境缺少 HarmonyOS SDK 和 Hvigor。
3. 在同一 Wi-Fi 下用 MatePad 进行三轮连接、断开和重连，核对两端状态。Android 兼容性尚未验证。

目前没有画面传输、虚拟显示器或 USB 支持。

## 平板浏览器接收端

在 feat/tablet-stream 上加入 HTTPS、WebSocket、测试图、按副屏坐标采集、触控开关和断线恢复。Linux Chromium 回环通过 JPEG、H.264 软件编码和 NVENC 不可用时的自动回退。仅代表合成测试图，尚未验证 Windows 和平板实机。此阶段不分发驱动。

## Windows 独立兼容模式与 USB

增加系统 GDI+ JPEG 编码、临时扩展与布局恢复、HDC/ADB 反向端口映射。使用 PowerShell 7.4.6 和模拟工具执行 python tests/usb.py，正常退出、主机报错清理和映射冲突保护通过。未连接真实 USB 设备。Windows 专属功能仅完成编译。
