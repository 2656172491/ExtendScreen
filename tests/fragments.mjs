import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import vm from 'node:vm';

const src = readFileSync(new URL('../windows/Viewer/app.js',import.meta.url),'utf8');
const code = src.slice(src.indexOf('function fragments('),src.indexOf('function directReader('));
const fragments = vm.runInNewContext(code + '\nfragments');
function box(name,payload) {
  const size = Buffer.alloc(4);
  size.writeUInt32BE(payload.length+8);
  return Buffer.concat([size,Buffer.from(name),payload]);
}
const config = Buffer.from([1,77,64,32,255,225,0,0]);
const stream = Buffer.concat([
  box('ftyp',Buffer.alloc(4)), box('moov',box('avcC',config)), box('moof',Buffer.alloc(0)),
  box('mdat',Buffer.from('frame one')), box('mdat',Buffer.from('frame two'))
]);
for (let step=1; step<=stream.length; step++) {
  const state = {received:0}, frames = [];
  const feed = fragments(state, avc => assert.deepEqual(Buffer.from(avc),config),
    sample => frames.push(Buffer.from(sample).toString()));
  for(let i=0; i<stream.length; i+=step) feed(stream.subarray(i,i+step));
  assert.equal(state.received,2);
  assert.deepEqual(frames,['frame one','frame two']);
}
for(const size of [0,7,16777217]) {
  const data = Buffer.alloc(8);
  data.writeUInt32BE(size);
  assert.throws(() => fragments({},null,null)(data),/invalid fragment/);
}
console.log('MP4 split, merged and invalid box tests passed');
