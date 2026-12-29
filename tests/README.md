# TCP 回环测试

先按 [主机说明](../windows/README.md) 启动服务。在仓库根目录的第二个终端运行 Python 3 标准库测试。

~~~powershell
python tests/handshake.py 127.0.0.1 47831
~~~

预期 6 组测试通过。覆盖分片、长度边界、无效输入、版本错误、并发与超时、三次重连。仅用于专用测试服务。
