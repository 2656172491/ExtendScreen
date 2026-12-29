# Android 平板

本预览版使用 [共享浏览器接收端](../windows/Viewer/index.html)，无需安装 APK。主机在本地提供全部资源，无外部脚本。请通过电脑显示的 HTTPS 地址访问，直接打开仓库中的 HTML 无法连接。

浏览器需支持 WebSocket 和 createImageBitmap（JPEG）或 MediaSource AVC（H.264）。平板横屏后点击右上角菜单选择全屏。允许触控时，单击模拟鼠标左键，上下滑动模拟滚轮。浏览器决定是否使用硬件解码。

USB 可使用网络共享或 ADB reverse。参见 [连接步骤](../docs/quickstart.md)。独立 Kotlin / MediaCodec 客户端尚未实现。
