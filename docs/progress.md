# 预览版验收记录

## 已验证

- Linux 上 .NET SDK 10.0.405 构建通过，零警告。自包含 win-x64 发布成功，使用 scripts/package.py 检查 ZIP 完整性和 PE 文件头。尚未在 Windows 启动。
- 旧握手协议通过 6 组 Python 测试和 Node.js 三轮握手。
- HostChecks 通过负坐标、多屏映射、主屏拒绝、采集参数与非法地址检查。
- session.py 通过来源、大小、独占、触控未授权和断线恢复检查。修复释放期间过早返回忙的问题。
- viewer.py 在 Linux Chromium 上完成配对、动态 JPEG、H.264 播放、旧码失效和无 NVIDIA 时回退到 libx264。测试源 1400×920。测试浏览器使用隔离的证书配置，未验证平板是否接受本机证书。
- usb.py 验证 PowerShell 调用参数、模拟设备映射和异常清理。没有接入真实 USB 设备。完整复测命令见 [测试说明](../tests/README.md)。

## 真机验收清单

按 [快速上手](quickstart.md) 逐项验证，并记录系统版本、分辨率、运行时长及失败步骤。

- [ ] Windows 11、Ryzen 7 5800H、RTX 3060 Laptop，无 FFmpeg 时启动内置测试图。
- [ ] MatePad 11.5″S 柔光版（HarmonyOS 5.x）与 Android 浏览器完成证书指纹核对和三轮配对。
- [ ] 签名驱动提供独立副屏，主屏与副屏显示不同窗口。测试负坐标、混合 DPI、鼠标位置、锁屏和布局恢复。
- [ ] 检查 NVENC、2800×1840 60 fps、长时间文字清晰度、延迟、发热和断线恢复。
- [ ] 关闭 Wi-Fi 验证 USB，拔线后确认进程与映射释放。
- [ ] 验证触控黑边排除及授权，DevEco Studio 编译鸿蒙入口。

尚未完成独立原生视频解码、驱动一体化安装、正式签名与开源许可选择。发布前不得把上述预览结果当成真机验收。

## 低延迟预览

用户报告旧版测试图在 RTX 3060 与 MatePad 上可使用 NVENC，1400×920、30 fps、约 4.5 Mbps。实际拖动时约 21 fps，体感延迟超过一秒。

本次执行 dotnet build windows -warnaserror、dotnet run --project tests/HostChecks、node tests/fragments.mjs 和 python tests/viewer.py。Linux Chromium 合成源下 H.264 逐帧及标准模式均观察到收到 30、显示 30 fps。未在 Windows、NVENC 或 MatePad 上测试新包。需按快速上手指南对比两种播放方式，并分别记录接收与显示帧率。

## 原版恢复与主机诊断

低延迟版的真机反馈为 Wi-Fi 下统计归零，原因待确认。默认浏览器资源已与原预览版逐文件核对。dotnet build windows -warnaserror、dotnet run --project tests/HostChecks 和两种模式的 python tests/viewer.py 均通过。Linux Chromium 回环用 libx264 验证，诊断输出随动态测试图更新。尚需验证 Windows NVENC 与 MatePad。先对照原版和诊断模式，再按需对照快速缩放。

## Windows 桌面控制面板预览

已加入地址选择、屏幕刷新、配对指纹、主机授权、两秒采样、最近 30 秒统计复制、托盘和偏好保存。dotnet build desktop -r win-x64 -warnaserror 交叉编译通过。dotnet run --project tests/HostChecks 验证相同端口连续启停两次、配对码轮换和页面读取。python tests/viewer.py 通过。python tests/session.py 首次在重连步骤超时，单独复跑通过，尚未确认超时原因。见 [桌面验收清单](../desktop/README.md)。Windows 实机界面、NVENC 和平板拖动延迟未验证。
