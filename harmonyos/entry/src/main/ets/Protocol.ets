interface Hello {
  type: string;
  version: number;
  width: number;
  height: number;
}

interface Reply {
  type: string;
  version?: number;
  code?: string;
}

export function validTarget(host: string, port: string): boolean {
  const parts = host.split('.');
  if (parts.length !== 4 || Number(parts[0]) === 0 || Number(parts[0]) >= 224) return false;
  for (const part of parts) {
    if (!/^(0|[1-9][0-9]{0,2})$/.test(part) || Number(part) > 255) return false;
  }
  return /^[1-9][0-9]{0,4}$/.test(port) && Number(port) <= 65535;
}

export function hello(width: number, height: number): string {
  const msg: Hello = { type: 'hello', version: 1, width: width, height: height };
  return JSON.stringify(msg) + '\n';
}

// v1 replies use ASCII keys and values, a subset of UTF-8.
export class ReplyReader {
  private pending: string = '';
  private finished: boolean = false;

  feed(bytes: Uint8Array): string {
    if (this.finished) return 'invalid';
    for (let i = 0; i < bytes.length; i++) {
      const b = bytes[i];
      if (b === 10) {
        this.finished = true;
        if (i !== bytes.length - 1) return 'invalid';
        try {
          const msg = JSON.parse(this.pending) as Reply;
          if (msg.type === 'hello_ack' && msg.version === 1) return 'ok';
          if (msg.type === 'error' && msg.code === 'unsupported_version') return 'version';
        } catch {
          return 'invalid';
        }
        return 'invalid';
      }
      if (b > 127 || this.pending.length >= 4096) return 'invalid';
      this.pending += String.fromCharCode(b);
    }
    return 'pending';
  }
}
