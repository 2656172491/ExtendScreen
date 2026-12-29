# TCP 回环测试

先按 [主机说明](../windows/README.md) 启动服务。在仓库根目录的第二个终端运行 Python 3 标准库测试。

~~~powershell
python tests/handshake.py 127.0.0.1 47831
~~~

预期 6 组测试通过。覆盖分片、长度边界、无效输入、版本错误、并发与超时、三次重连。仅用于专用测试服务。

## 客户端协议测试

保持回环主机运行，使用 Node.js 24 执行 `node tests/client.mjs 47831`。脚本直接读取 Protocol.ets，移除类型注解，验证地址、端口、分段回复、版本和长度限制，再用 Node TCP 连接主机三次。此测试不覆盖 ArkUI 或 NetworkKit。
