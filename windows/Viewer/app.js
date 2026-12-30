'use strict';
const $ = s => document.querySelector(s);
const video = $('video'), canvas = $('canvas'), stage = $('#stage'), form = $('form');
let current, resumeKey, config, retry, retries = 0, hideTimer, wake;
const statusText = text => { $('#status').textContent = text; };
function tools(show) {
  clearTimeout(hideTimer);
  $('nav').hidden = !show;
  if (show) hideTimer = setTimeout(() => tools(false), 5000);
}
async function preventSleep() {
  if (!navigator.wakeLock || document.hidden || stage.hidden) return;
  try {
    const lock = await navigator.wakeLock.request('screen');
    if (stage.hidden) lock.release(); else wake = lock;
  } catch { /* Device policy can deny a wake lock. */ }
}
document.addEventListener('visibilitychange', preventSleep);
$('#menu').onclick = () => tools($('nav').hidden);
$('#full').onclick = async () => {
  try {
    if (document.fullscreenElement) await document.exitFullscreen();
    else await stage.requestFullscreen();
  } catch { $('#full').textContent = '不支持全屏'; }
};
document.onfullscreenchange = () => { $('#full').textContent = document.fullscreenElement ? '退出全屏' : '全屏'; };

function reset(reason, reconnect = false) {
  clearTimeout(retry);
  gesture = null;
  const old = current;
  current = null;
  if (old) {
    clearInterval(old.stats);
    clearTimeout(old.timeout);
    old.ws.close();
    if (old.paint) cancelAnimationFrame(old.paint);
    old.latest?.close();
    if (old.decoder && old.decoder.state !== 'closed') old.decoder.close();
    if (old.url) URL.revokeObjectURL(old.url);
  }
  if (document.fullscreenElement) document.exitFullscreen().catch(() => {});
  wake?.release().catch(() => {});
  video.playbackRate = 1;
  video.pause();
  video.removeAttribute('src');
  video.load();
  canvas.width = 0;
  stage.hidden = true;
  $('#panel').hidden = false;
  if (reconnect && resumeKey && retries < 3) {
    const delay = 2 ** retries++;
    statusText(reason + '，' + delay + ' 秒后重连');
    retry = setTimeout(() => start(resumeKey), delay * 1000);
    return;
  }
  resumeKey = null;
  $('#cancel').hidden = true;
  form.hidden = false;
  statusText(reason);
}
$('#leave').onclick = $('#cancel').onclick = () => reset('已断开。重新连接请使用电脑最新显示的配对码。');
window.addEventListener('pagehide', () => reset('会话已关闭'));
form.onsubmit = event => {
  event.preventDefault();
  retries = 0;
  config = {mode: $('#mode').value, width: Number($('#width').value), fps: Number($('#fps').value)};
  const pin = $('#pin').value;
  $('#pin').value = '';
  config.direct = $('#playback').value === 'direct' && !!window.VideoDecoder && !!window.EncodedVideoChunk;
  if (config.mode !== 'jpeg' && !config.direct && !window.MediaSource) {
    $('#mode').value = 'jpeg';
    statusText('浏览器不支持视频流，已选择兼容模式，请重新配对。');
    return;
  }
  start(pin);
};

function start(key) {
  form.hidden = true;
  $('#cancel').hidden = false;
  statusText('正在连接，分享副屏时请在电脑上按 Y 确认。');
  const ws = new WebSocket('wss://' + location.host + '/view');
  const s = current = {ws, bytes:0, frames:0, received:0, last:0, shown:false};
  ws.binaryType = 'arraybuffer';
  s.timeout = setTimeout(() => { if (current === s) reset('连接超时，请检查电脑并重新配对。'); }, 42000);
  ws.onopen = () => { if (s === current) ws.send(JSON.stringify({...config, key})); };
  ws.onclose = e => {
    if (s !== current) return;
    const errors = {4003:'配对码无效，请使用最新配对码',4004:'电脑拒绝了共享',4009:'已有设备正在连接'};
    reset(errors[e.code] || '连接中断，请检查网络、显示器和编码器', !errors[e.code] || e.code === 4009);
  };
  ws.onmessage = e => {
    if (s !== current) return;
    try {
      if (typeof e.data === 'string') {
        const msg = JSON.parse(e.data);
        if (msg.resume) {
          resumeKey = msg.resume;
          statusText('已配对，正在等待首帧…');
          clearTimeout(s.timeout);
          s.timeout = setTimeout(() => {
            if (s === current) reset('未收到画面。请检查 FFmpeg 或改用兼容模式。');
          }, 18000);
          return;
        }
        s.info = msg;
        s.jpeg = msg.encoder === 'mjpeg';
        s.direct = !s.jpeg && config.direct;
        canvas.hidden = !(s.jpeg || s.direct);
        video.hidden = !canvas.hidden;
        if (s.jpeg) s.feed = jpegReader(s);
        else if (s.direct) s.feed = directReader(s);
        else {
          const count = fragments(s, () => {}, () => {});
          const movie = movieReader(s);
          s.feed = data => { count(data); movie(data); };
        }
        return;
      }
      s.bytes += e.data.byteLength;
      s.feed(new Uint8Array(e.data));
    } catch { reset('解码失败，请切换至 JPEG 兼容模式。'); }
  };
}

function show(s) {
  if (s !== current || s.shown) return;
  s.shown = true;
  clearTimeout(s.timeout);
  $('#panel').hidden = true;
  stage.hidden = false;
  tools(true);
  preventSleep();
  const info = s.info;
  const title = info.width + '×' + info.height + ' · ' + info.encoder + (s.jpeg ? '' : s.direct ? ' · 逐帧' : ' · 标准') + (info.touch ? ' · 可触控' : '');
  $('#stats').textContent = title;
  let time = performance.now(), idle = 0, stable = 0;
  s.bytes = 0;
  let previous = s.received;
  const count = () => {
    if (s.jpeg || s.direct) return s.frames;
    const q = video.getVideoPlaybackQuality?.();
    return q ? q.totalVideoFrames-q.droppedVideoFrames : undefined;
  };
  s.last = count();
  s.stats = setInterval(() => {
    const now = performance.now(), elapsed = now - time, frames = count();
    const fps = frames === undefined ? '' : ' · 显示 ' + Math.round((frames-s.last)*1000/elapsed) + ' fps';
    const received = ' · 收到 ' + Math.round((s.received-previous)*1000/elapsed);
    previous = s.received;
    const depth = s.direct ? ' · 待解 ' + s.decoder.decodeQueueSize : s.jpeg ? '' :
      ' · 缓冲 ' + Math.round((s.lag || 0)*1000) + ' ms';
    $('#stats').textContent = title + received + fps + depth + ' · ' + (s.bytes*0.008/elapsed).toFixed(1) + ' Mbps';
    idle = s.bytes ? 0 : idle + 1;
    if (++stable > 10) retries = 0;
    time = now;
    s.last = frames;
    s.bytes = 0;
    if (idle >= 7) reset('数据中断', true);
  }, 1000);
}

// The host sends one AVC sample per MP4 fragment, no B frames or audio.
// Reassemble boxes independently of WebSocket packet boundaries.
function fragments(s, onConfig, onFrame) {
  const header = new Uint8Array(8);
  let box, used = 0, size = 0;
  function complete() {
    const type = String.fromCharCode(...header.subarray(4));
    if (type === 'moov') {
      const view = new DataView(box.buffer);
      for (let i=4; i+9 < size; i++) {
        if (view.getUint32(i) !== 0x61766343 || box[i+4] !== 1) continue;
        const end = i-4 + view.getUint32(i-4);
        if (end > size || end < i+11) continue;
        onConfig(box.slice(i+4,end));
        return;
      }
      throw Error('missing AVC configuration');
    }
    if (type === 'mdat') {
      s.received++;
      onFrame(box.subarray(8));
    }
  }
  return data => {
    let start = 0;
    while (start < data.length) {
      if (used < 8) {
        const take = Math.min(8-used, data.length-start);
        header.set(data.subarray(start,start+take),used);
        used += take;
        start += take;
        if (used < 8) return;
        size = new DataView(header.buffer).getUint32(0);
        if (size < 8 || size > 16777216) throw Error('invalid fragment size');
        box = new Uint8Array(size);
        box.set(header);
      }
      const take = Math.min(size-used,data.length-start);
      box.set(data.subarray(start,start+take),used);
      start += take;
      used += take;
      if (used === size) {
        complete();
        box = null;
        used = 0;
      }
    }
  };
}

function directReader(s) {
  const ctx = canvas.getContext('2d', {alpha:false, desynchronized:true});
  canvas.width = s.info.width;
  canvas.height = s.info.height;
  let config, lengthBytes, needKey = true, serial = 0;
  const fail = () => {
    if (s !== current) return;
    $('#playback').value = 'mse';
    reset('当前设备无法逐帧解码，已切换到标准播放。请使用最新 PIN。');
  };
  const decoder = s.decoder = new VideoDecoder({
    error:fail,
    output:frame => {
      try {
        if (s !== current) return;
        s.latest?.close();
        s.latest = frame;
        if (!s.paint) s.paint = requestAnimationFrame(() => {
          s.paint = 0;
          const newest = s.latest;
          s.latest = null;
          try {
            if (s !== current) return;
            ctx.drawImage(newest,0,0,canvas.width,canvas.height);
            s.frames++;
            show(s);
          } catch { fail(); }
          finally { newest.close(); }
        });
      } finally { if (s !== current) frame.close(); }
    }
  });
  return fragments(s, description => {
    lengthBytes = (description[4] & 3)+1;
    const profile = Array.from(description.slice(1,4), n => n.toString(16).padStart(2,'0')).join('');
    config = {codec:'avc1.'+profile,description,optimizeForLatency:true};
    decoder.configure(config);
  }, data => {
    if (!config) throw Error('missing config');
    let key = false;
    for (let i=0; i<data.length;) {
      if (i+lengthBytes >= data.length) throw Error('short NAL');
      let n=0;
      for (let j=0; j<lengthBytes; j++) n=n*256+data[i++];
      if (!n || i+n > data.length) throw Error('bad NAL');
      if ((data[i]&31) === 5) key = true;
      i += n;
    }
    // Dropping a reference frame requires resuming at the next IDR.
    if (decoder.decodeQueueSize >= 6) {
      decoder.reset();
      decoder.configure(config);
      needKey = true;
    }
    if (needKey && !key) return;
    needKey = false;
    decoder.decode(new EncodedVideoChunk({type:key?'key':'delta',
      timestamp:Math.round(serial++*1000000/s.info.fps),data}));
  });
}

function movieReader(s) {
  const source = new MediaSource();
  let track, queue = [], pending = 0;
  const fail = () => { if (current === s) reset('浏览器无法播放 H.264，请改用 JPEG 兼容模式。'); };
  function pump() {
    if (current !== s || source.readyState !== 'open' || track?.updating) return;
    try {
      if (!track) {
        const head = new Uint8Array(pending);
        let offset = 0;
        for (const data of queue) { head.set(data,offset); offset += data.length; }
        // Read profile, constraints and level from the encoder's AVC configuration box.
        let i = 4;
        while (i+8 <= head.length && !(head[i]===97 && head[i+1]===118 && head[i+2]===99 && head[i+3]===67)) i++;
        if (i+8 > head.length) { if (pending > 65536) fail(); return; }
        const profile = Array.from(head.slice(i+5,i+8), n => n.toString(16).padStart(2,'0')).join('');
        track = source.addSourceBuffer('video/mp4; codecs="avc1.' + profile + '"');
        track.onerror = fail;
        track.onupdateend = pump;
      }
      const b = track.buffered;
      if (b.length) {
        const end = b.end(b.length-1);
        s.lag = Math.max(0,end-video.currentTime);
        if (s.lag > .20 && !video.seeking && performance.now()-(s.lastSeek || 0) > 450) {
          s.lastSeek = performance.now();
          video.currentTime = Math.max(b.start(b.length-1),end-.065);
        }
        const speed = s.lag > .11 ? 1.08 : 1;
        if (video.playbackRate !== speed) video.playbackRate = speed;
        if (video.currentTime - b.start(0) > 6) { track.remove(0,video.currentTime-2); return; }
      }
      if (queue.length) {
        const next = queue.shift();
        pending -= next.length;
        track.appendBuffer(next);
      }
    } catch { fail(); }
  }
  source.onsourceopen = pump;
  video.onplaying = () => show(s);
  video.onerror = fail;
  video.src = s.url = URL.createObjectURL(source);
  video.play().catch(fail);
  return data => {
    pending += data.length;
    if (pending > 8388608) return reset('视频缓冲积压', true);
    queue.push(data);
    pump();
  };
}

function jpegReader(s) {
  const ctx = canvas.getContext('2d');
  canvas.width = s.info.width;
  canvas.height = s.info.height;
  let parts = [], prev = -1, total = 0, latest, drawing = false;
  async function render() {
    if (drawing) return;
    drawing = true;
    try {
      while (latest && current === s) {
        const frame = latest;
        latest = null;
        const image = await createImageBitmap(frame);
        if (current === s) {
          ctx.drawImage(image,0,0);
          s.frames++;
          show(s);
        }
        image.close();
      }
    } catch { if (current === s) reset('无法解码 JPEG 画面'); }
    finally { drawing = false; }
  }
  return data => {
    let start = 0;
    for (let i = 0; i < data.length; i++) {
      if (prev === 255 && data[i] === 217) {
        s.received++;
        parts.push(data.subarray(start,i+1));
        latest = new Blob(parts,{type:'image/jpeg'});
        render();
        parts = [];
        total = 0;
        start = i+1;
      }
      prev = data[i];
    }
    if (start < data.length) parts.push(data.subarray(start));
    total += data.length-start;
    if (total > 16777216) throw Error('oversize');
  };
}

let gesture;
function point(e) {
  const {width,height} = current.info;
  const scale = Math.min(stage.clientWidth/width, stage.clientHeight/height);
  const x = .5 + (e.clientX-stage.clientWidth/2)/(width*scale);
  const y = .5 + (e.clientY-stage.clientHeight/2)/(height*scale);
  if (x>=0 && x<=1 && y>=0 && y<=1) return {x,y};
}
stage.onpointerdown = e => {
  gesture = null;
  if (!current?.info.touch || !e.isPrimary || !e.target.matches('video,canvas')) return;
  const start = point(e);
  if (start) gesture = {id:e.pointerId,x:e.clientX,y:e.clientY,start,scroll:false};
};
stage.onpointermove = e => {
  if (!gesture || e.pointerId !== gesture.id || !current?.info.touch) return;
  const dy = e.clientY - gesture.y;
  if (Math.abs(dy) >= 40) {
    gesture.scroll = true;
    gesture.y = e.clientY;
    current.ws.send(JSON.stringify({...gesture.start,kind:dy>0?'up':'down'}));
  }
};
stage.onpointerup = e => {
  if (gesture && current?.info.touch && e.pointerId === gesture.id && !gesture.scroll &&
      Math.hypot(e.clientX-gesture.x,e.clientY-gesture.y)<10 && point(e))
    current.ws.send(JSON.stringify({...gesture.start,kind:'tap'}));
  gesture = null;
};
stage.onpointercancel = () => { gesture = null; };
