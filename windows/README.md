# Windows 主机

安装 .NET 10 SDK，在仓库根目录执行以下命令。先使用回环地址测试，两端联调时改为本机 Wi-Fi 或 USB 网卡 IPv4。端口参数在画面模式下默认 47832。

~~~powershell
dotnet build windows -warnaserror
dotnet run --project windows -- list
dotnet run --project windows -- screen 127.0.0.1 0 47832
~~~

无参数启动进入交互菜单。编号 0 是测试图，其他编号按 list 输出选择，主屏禁用。只有初始单屏布局才可使用 extend。命令末尾显式加 --touch 才允许触控，需先给出端口。运行时保持终端在前台可操作。

默认路径是 HTTPS / WSS。真实共享需在电脑确认。Windows 无 FFmpeg 时改用内置 JPEG。驱动、屏幕布局、证书核对见 [上手指南](../docs/quickstart.md)。

## 旧版纯握手诊断

~~~powershell
dotnet run --project windows -- 127.0.0.1 47831
~~~

该模式仅在隔离环境验证明文 JSON 握手，不支持视频。不要将视频请求发送到此端口。
