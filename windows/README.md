# Windows 主机握手原型

在仓库根目录使用 .NET 10 SDK 执行以下命令。

~~~powershell
dotnet build windows -warnaserror
dotnet run --no-build --project windows -- 127.0.0.1 47831
~~~

保持终端打开，在另一个终端执行 [测试](../tests/README.md)。Ctrl+C 停止。局域网联调时将回环地址替换为电脑的 Wi-Fi IPv4 地址，客户端连接同一地址和端口。仅限隔离测试网络，当前无认证和加密，不传输画面。

最多同时接入 8 个连接。每个连接仅允许一条 hello，确认后等待断开，额外数据会关闭连接。
