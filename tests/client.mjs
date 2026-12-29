import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { stripTypeScriptTypes } from 'node:module';
import { createConnection } from 'node:net';

const source = readFileSync(new URL('../harmonyos/entry/src/main/ets/Protocol.ets', import.meta.url), 'utf8');
const { hello, validTarget, ReplyReader } = await import('data:text/javascript,' + encodeURIComponent(stripTypeScriptTypes(source)));
assert(validTarget('192.168.1.4', '47831'));
for (const ip of ['0.0.0.0', '1.2.3', '1.2.3.256', '192.168.01.4']) assert(!validTarget(ip, '80'));
for (const port of ['0', '65536', '1e3']) assert(!validTarget('127.0.0.1', port));
const ack = '{"type":"hello_ack","version":1}\n';
for (let i = 1; i < ack.length; i++) {
  const reader = new ReplyReader();
  assert.equal(reader.feed(Buffer.from(ack.slice(0, i))), 'pending');
  assert.equal(reader.feed(Buffer.from(ack.slice(i))), 'ok');
}
for (const bad of [' '.repeat(4097), 'null\n', ack + ack, ack.replace('1', '2'), 'oops\n']) {
  assert.equal(new ReplyReader().feed(Buffer.from(bad)), 'invalid');
}
assert.equal(new ReplyReader().feed(Buffer.from('{"type":"error","code":"unsupported_version"}\n')), 'version');

async function handshake() {
  const s = createConnection(Number(process.argv[2] || 47831), '127.0.0.1');
  s.setTimeout(6000, () => s.destroy(new Error('timeout')));
  const reader = new ReplyReader();
  try {
    s.write(hello(2800, 1840));
    for await (const chunk of s) {
      const result = reader.feed(chunk);
      if (result === 'pending') continue;
      assert.equal(result, 'ok');
      return;
    }
    assert.fail('EOF before acknowledgement');
  } finally {
    s.destroy();
  }
}
for (let i = 0; i < 3; i++) await handshake();
console.log('Protocol checks and three loopback sessions passed');
