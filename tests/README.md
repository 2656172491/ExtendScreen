# TCP 回环测试

先按 [主机说明](../windows/README.md) 启动服务。在仓库根目录的第二个终端运行 Python 3 标准库测试。

~~~powershell
python tests/handshake.py 127.0.0.1 47831
~~~

预期 6 组测试通过。覆盖分片、长度边界、无效输入、版本错误、并发与超时、三次重连。仅用于专用测试服务。

## 客户端协议测试

保持回环主机运行，使用 Node.js 24 执行 `node tests/client.mjs 47831`。脚本直接读取 Protocol.ets，移除类型注解，验证地址、端口、分段回复、版本和长度限制，再用 Node TCP 连接主机三次。此测试不覆盖 ArkUI 或 NetworkKit。

## 视频与主机回归

在仓库根目录执行。已验证的测试环境为 Linux、.NET 10、FFmpeg 7.1.6、Python 3.12、Playwright 1.62.0、websockets 16、Node.js 24 和 PowerShell 7.4.6。主机检查需要在 PATH 中提供 FFmpeg。测试工具按各自上游许可使用，不纳入便携包。

~~~sh
dotnet build windows -warnaserror
dotnet run --project tests/HostChecks
python -m pip install playwright==1.62.0 websockets==16.0
python -m playwright install chromium
python tests/session.py
python tests/viewer.py
python tests/usb.py
~~~

- HostChecks 检查负坐标、边界、主屏保护、启动参数和无效地址。不会注入输入。
- session.py 只连接测试进程的回环端口，检查来源、消息大小、独占、权限及恢复。
- viewer.py 使用独立浏览器环境接收动态测试图，测试错误 PIN、旧码失效、画面更新与视频持续播放。浏览器需支持 H.264，可通过 CHROMIUM 指定本机可执行文件。只在隔离测试进程中容许临时证书；正式客户端不应绕开证书核对。
- usb.py 在类 Unix 环境使用 pwsh 和临时模拟命令，检查转发参数、冲突保护、清理流程，不代表硬件可用。

默认模式运行一次 viewer.py，再设置 EXTENDSCREEN_STATS=1 运行一次。检查 H.264 播放和主机统计均持续更新。HostChecks 在未设置实验环境变量时运行，检查默认参数和快速缩放的差异。
