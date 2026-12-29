# Windows 虚拟副屏

这个版本复用已安装的显示驱动。没有第二个显示目标时，不能仅靠推流把主屏变成两个独立桌面。

1. 优先使用现有独立显示器做验证。需要纯虚拟副屏时，可参考 Virtual Display Driver 项目维护者的安装说明和发布页。
   - https://github.com/VirtualDrivers/Virtual-Display-Driver
   - https://github.com/VirtualDrivers/Virtual-Display-Driver/releases
2. 仅选适用 Windows 11 x64 的正式签名版本，核对发布者与驱动签名，按上游说明创建一块显示器。不要启用测试签名或禁用安全启动。此项目没有下载、安装或捆绑驱动。
3. Win+P 选择扩展，在显示设置中把副屏放在内屏右边。先尝试 1400×920，如该模式不可用，使用驱动提供的相近比例。Windows 缩放可从 125% 开始。
4. 用主机 list 命令确认非主屏的设备名、坐标和尺寸。运行期间不要更改布局。若出现黑屏、混合 DPI 偏移或采集错误，立即 Ctrl+C 停止并复核显示模式。
5. 手动模式使用完成后，可在 Windows 设置中断开虚拟屏；需要彻底卸载时用驱动提供的卸载流程。主机不删除系统驱动。

临时扩展模式调用 QueryDisplayConfig 和 SetDisplayConfig，仅启用 Windows 已识别的显示目标。多屏、克隆或没有唯一副屏时不适用。恢复依赖设备连接状态，进程被强制结束时无法保证恢复。
