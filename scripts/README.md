# 脚本

在仓库根目录执行。命令失败返回非零状态。

- python scripts/package.py 使用 Python 3.10+ 和 .NET 10 SDK 交叉发布自包含 win-x64 单文件，打包运行时声明、USB 脚本和指南。输出在 artifacts 目录，并打印 SHA-256。构建时需访问 NuGet。
- PowerShell 脚本 usb.ps1 使用系统 PATH 中的 hdc 或 adb。仅连接一台已授权 USB 设备。默认端口 47832，可使用 -Port 指定空闲端口，使用 -Touch 显式开启触控。优先使用已解压的 EXE，其次使用源码中的 dotnet run。

~~~powershell
.\scripts\usb.ps1 -Platform HarmonyOS -Display 0
.\scripts\usb.ps1 -Platform Android -Display extend
~~~

正常和异常退出均尝试清理本次映射。拔线或强制关闭窗口后，请手动核对设备映射。工具与设备兼容性需实测。

桌面预览包同时发布 desktop 和 windows 两个自包含程序，命令行脚本继续调用 ExtendScreen.Host.exe，图形界面入口为 ExtendScreen.exe。
