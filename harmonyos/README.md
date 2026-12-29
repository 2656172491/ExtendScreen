# HarmonyOS 5 平板

推荐先在 MatePad 系统浏览器中按 [连接步骤](../docs/quickstart.md) 验证。USB 调试直连可使用 HDC 脚本，成功映射后平板访问 https://127.0.0.1:47832/ 。

## 可选 ArkTS 工程

使用 DevEco Studio 打开 harmonyos 目录，准备 HarmonyOS 5.0.0（API 12）SDK，同步工程并在本机配置调试签名。签名信息不要提交。尚未完成 HAP 编译或设备验证。

- 打开扩展屏：用校验后的 IPv4 和端口调用系统浏览器。视频由共享网页解码，尚未实现 Native AVCodec。
- 使用 USB 地址：填写回环地址，需要先运行 HDC 映射。
- 进入握手诊断：使用 NetworkKit 连接 47831，读取显示尺寸并向 [旧版诊断服务](../windows/README.md) 发送 hello。确认后断开并重连三轮。

如果无法唤起浏览器，可手动输入主机显示的完整地址。请勿跳过证书指纹核对。
