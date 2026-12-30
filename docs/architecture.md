# 当前实现

## 主机

.NET 10 控制台使用 ASP.NET Core Kestrel 在选定 IPv4 上提供 HTTPS 页面和同源 WSS。页面嵌入程序集。每次启动生成临时证书与 PIN。只允许一个画面会话。真实屏幕每次共享前须在主机按 Y。

- Displays 通过 EnumDisplayMonitors 获取屏幕标识、边界和主屏标记。0 为测试图，不采集桌面。
- 显式编号绑定当前非主显示器。extend 先用 QueryDisplayConfig 保存单屏配置，再用 SetDisplayConfig 请求 Windows 启用已存在的显示目标，断开时尝试恢复。不会安装或创建驱动。
- Capture 以指定区域启动 FFmpeg gdigrab，优先 NVENC，未输出就退出时尝试 libx264。H.264 以逐帧分片 MP4 发送。WindowsJpeg 使用 GDI+ 采集、缩放和编码，限制 15 fps。
- 发送、控制和屏幕检查并行运行，任一结束即取消会话。屏幕可用性按 200 ms 轮询，切换布局前必须先停止共享，避免过渡期间截到其他区域。
- 输入仅支持显式授权后的点击和滚轮。浏览器过滤黑边，主机按选定区域及虚拟桌面原点转换为 SendInput 绝对坐标。

## 平板

鸿蒙和 Android 浏览器访问同一页面。H.264 优先通过 WebCodecs 逐帧解码，待解队列达到 6 帧时丢弃积压并等待下一 IDR。每次绘制只使用最新帧。标准模式使用 MediaSource，缓冲超过 110 ms 时轻微加速，超过 200 ms 时尝试跳到距末尾 65 ms 的位置。JPEG 使用 createImageBitmap，解码忙时仅保留最新待解帧。页面显示播放帧率和接收码率，没有测量端到端输入延迟。

## 边界

USB 复用相同网络协议，经设备网络共享或 hdc / adb 端口映射。Native AVCodec、MediaCodec、独立驱动与 D3D11 零拷贝仍为后续方向。退回桌面、锁屏、混合 DPI 和设备断电需要实测。
