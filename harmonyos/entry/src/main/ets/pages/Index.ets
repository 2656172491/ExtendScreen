import { socket } from '@kit.NetworkKit';
import { display } from '@kit.ArkUI';
import { hello, ReplyReader, validTarget } from '../Protocol';

@Entry
@Component
struct Index {
  @State host: string = '';
  @State port: string = '47831';
  @State status: string = '等待连接';
  @State busy: boolean = false;
  @State ready: boolean = false;
  @State size: string = '';
  private active: socket.TCPSocket | undefined = undefined;
  private timer: number = -1;

  private stop(reason: string): void {
    const previous = this.active;
    this.active = undefined;
    clearTimeout(this.timer);
    this.busy = false;
    this.ready = false;
    this.status = reason;
    if (previous) {
      previous.close().catch(() => {});
    }
  }

  aboutToDisappear(): void {
    this.stop('已断开');
  }

  private async start(): Promise<void> {
    if (this.busy) return;
    const host = this.host.trim();
    const port = this.port.trim();
    if (!validTarget(host, port)) {
      this.status = '请检查电脑 IPv4 地址和端口（1–65535）';
      return;
    }
    let attempt: socket.TCPSocket | undefined = undefined;
    try {
      const screen = display.getDefaultDisplaySync();
      this.size = screen.width + ' × ' + screen.height;
      const tcp = socket.constructTCPSocketInstance();
      attempt = tcp;
      this.active = tcp;
      this.busy = true;
      this.status = '正在连接电脑…';
      const reader = new ReplyReader();
      tcp.on('close', () => {
        if (this.active === tcp) this.stop('电脑已断开，可重新连接');
      });
      tcp.on('error', () => {
        if (this.active === tcp) this.stop('网络错误，请检查地址和局域网');
      });
      tcp.on('message', (event) => {
        if (this.active !== tcp) return;
        const result = reader.feed(new Uint8Array(event.message));
        if (result === 'pending') return;
        if (result !== 'ok') {
          this.stop(result === 'version' ? '协议版本不兼容' : '电脑回复格式异常');
          return;
        }
        clearTimeout(this.timer);
        this.ready = true;
        this.status = '握手成功 · 已连接';
      });
      this.timer = setTimeout(() => {
        if (this.active === tcp) this.stop('连接超时，请检查电脑监听地址');
      }, 6000);
      await tcp.bind({ address: '0.0.0.0', family: 1, port: 0 });
      if (this.active !== tcp) return;
      await tcp.connect({ address: { address: host, port: Number(port), family: 1 }, timeout: 5000 });
      if (this.active !== tcp) return;
      clearTimeout(this.timer);
      this.status = '正在确认显示参数…';
      this.timer = setTimeout(() => {
        if (this.active === tcp && !this.ready) this.stop('握手超时，请重试');
      }, 5000);
      await tcp.send({ data: hello(screen.width, screen.height) });
    } catch {
      if (this.active === attempt) this.stop('连接失败，请检查主机服务和网络');
    }
  }

  build() {
    Column() {
      Column({ space: 16 }) {
        Text('ExtendScreen').fontSize(32).fontWeight(FontWeight.Bold).fontColor('#152940')
        Text('在同一 Wi-Fi 下连接 Windows 电脑').fontColor('#485D72')
        TextInput({ placeholder: '电脑 IPv4 地址', text: this.host })
          .enabled(!this.busy).onChange((value: string) => { this.host = value; })
        TextInput({ placeholder: '端口', text: this.port })
          .type(InputType.Number).enabled(!this.busy).onChange((value: string) => { this.port = value; })
        Button(this.ready ? '断开连接' : (this.busy ? '取消' : '连接电脑'))
          .width('100%').backgroundColor(this.busy ? '#42556C' : '#006D63')
          .onClick(() => {
            if (this.busy) this.stop('已断开');
            else this.start();
          })
        Text(this.status).fontColor(this.ready ? '#006D63' : '#354A61')
        if (this.ready) {
          Text('已上报屏幕尺寸  ' + this.size).fontSize(14).fontColor('#354A61')
        }
        Text('测试版仅交换屏幕尺寸，不传输桌面。请使用可信网络。')
          .fontSize(13).fontColor('#52667A')
      }.width('92%').constraintSize({ maxWidth: 480 }).padding(28)
        .backgroundColor(Color.White).borderRadius(24)
    }.width('100%').height('100%').justifyContent(FlexAlign.Center).backgroundColor('#EFF4F8')
  }
}
