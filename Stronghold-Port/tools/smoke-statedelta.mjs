// tools/smoke-statedelta.mjs — `server/stateTransport.js` 的运行时验证（0.4 可选 m.public 增量）。
//
//   node tools/smoke-statedelta.mjs --app <Forge 发行包> [--dll artifacts/.../Stronghold.Server.dll] [--port 3222]
//
// 覆盖：
//   ① hello 声明 `delta:1` 的连接：所有 m.public 都包成 `m.state`（首个 `full`、后续 `patch`/`full`，seq 单调）；
//   ② patch 的 `base` 等于上一帧 seq，且按路径套用到上一份状态不报错；
//   ③ m.private 仍按原格式整帧发送（0.4 只压 m.public）；
//   ④ 不声明 delta 的连接继续收原始 `m.public`，且永远收不到 `m.state`。
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const appDir = path.resolve(argOf('--app') || path.join('..', 'Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64', 'app'));
const dll = path.resolve(argOf('--dll') || path.join('artifacts', 'Stronghold.Server', 'bin', 'Debug', 'net9.0', 'Stronghold.Server.dll'));
const port = Number(argOf('--port') || 3222);

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const bandsRaw = JSON.parse(fs.readFileSync(path.join(appDir, 'data', 'bands.json'), 'utf8'));
const bands = Array.isArray(bandsRaw) ? bandsRaw : Object.values(bandsRaw);

// 最小 applyStatePatch：只为在运行时验证 patch 形状与 base 链（纯函数本身已由 statedelta 对拍覆盖）。
function applyPatch(base, ops) {
  const update = (node, p, i, op) => {
    const key = p[i];
    const copy = Array.isArray(node) ? node.slice() : { ...node };
    if (i + 1 < p.length) copy[key] = update(node[key], p, i + 1, op);
    else if (op.length === 1) delete copy[key];
    else copy[key] = op[1];
    return copy;
  };
  let next = base;
  for (const op of ops) next = update(next, op[0], 0, op);
  return next;
}

// ---- 服务器 ----
const child = spawn('dotnet', [dll, '--app', appDir, '--port', String(port)], { stdio: ['ignore', 'pipe', 'pipe'] });
let err = '';
child.stderr.on('data', (d) => { err += String(d); });
const exited = new Promise((res) => child.on('exit', (code) => res(code)));
let up = false;
for (let i = 0; i < 160 && !up; i++) {
  await sleep(500);
  try { up = (await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
}
const stop = async () => { try { child.kill(); } catch { /* 已退出 */ } await exited; };

let ridSeq = 0;
class Client {
  constructor(name, delta) {
    this.name = name;
    this.delta = delta;
    this.frames = [];
    this.waiters = [];
    this.me = null;
    this.room = null;
    this.started = false;
    this.sent = new Set();
    // 增量侧统计
    this.stateSeq = [];
    this.states = new Map();
    this.full = 0;
    this.patch = 0;
    this.badPatch = null;
    this.rawPublic = 0;
    this.rawPrivate = 0;
  }
  async connect() {
    this.ws = new WebSocket(`ws://127.0.0.1:${port}/ws`);
    await new Promise((res, rej) => {
      const timer = setTimeout(() => rej(new Error('连接超时（服务器没起？）')), 120000);
      this.ws.onopen = () => { clearTimeout(timer); res(); };
      this.ws.onerror = () => rej(new Error('连接失败'));
    });
    this.ws.onmessage = (ev) => {
      const m = JSON.parse(String(ev.data));
      this.frames.push(m);
      this.track(m);
      for (const w of this.waiters.slice()) if (w.match(m)) { this.waiters.splice(this.waiters.indexOf(w), 1); w.res(m); }
    };
    this.ws.send(JSON.stringify({ t: 'hello', name: this.name, ...(this.delta ? { delta: 1 } : {}) }));
    this.welcome = await this.waitFor('welcome', () => true, 180000);
    return this;
  }
  track(m) {
    if (m.t === 'm.public') {
      this.rawPublic++;
      this.consumePublic(m);
    } else if (m.t === 'm.private') {
      this.rawPrivate++;
    } else if (m.t === 'm.state') {
      if (m.kind !== 'm.public') {
        this.badPatch = this.badPatch || { why: 'kind', kind: m.kind };
        return;
      }
      const seq = m.seq;
      const prev = this.stateSeq.length ? this.stateSeq[this.stateSeq.length - 1] : null;
      if (typeof seq !== 'number' || (prev != null && seq <= prev)) {
        this.badPatch = this.badPatch || { why: 'seq', seq, prev };
        return;
      }
      this.stateSeq.push(seq);
      if (m.full && typeof m.full === 'object') {
        this.full++;
        this.states.set(seq, m.full);
        this.consumePublic(m.full);
      } else if (Array.isArray(m.patch)) {
        this.patch++;
        const base = this.states.get(m.base);
        if (base == null) {
          this.badPatch = this.badPatch || { why: 'missing base', base: m.base, seq };
          return;
        }
        try { this.states.set(seq, applyPatch(base, m.patch)); } catch (e) {
          this.badPatch = this.badPatch || { why: 'apply', error: String(e) };
          return;
        }
        const view = this.states.get(seq);
        this.consumePublic(view);
      } else {
        this.badPatch = this.badPatch || { why: 'shape', keys: Object.keys(m) };
      }
    }
  }
  consumePublic(pub) {
    if (!pub) return;
    if (pub.phase === 'PREP') this.sent.delete('ready:' + pub.round);
    this.drive(pub);
  }
  drive(pub) {
    const phase = pub.phase;
    const round = pub.round;
    if (phase === 'INFO_CHECK') {
      const tag = 'info:' + round;
      if (!this.sent.has(tag)) { this.sent.add(tag); this.send({ t: 'g.infoReady', setupRevision: pub.setupRevision ?? 0 }); }
      return;
    }
    if (phase === 'BAND_DRAFT') {
      const draft = pub.draft;
      if (!draft || draft.turn !== this.me || this.sent.has('band:' + round)) return;
      this.sent.add('band:' + round);
      const taken = new Set(Object.values(draft.picks || {}));
      const band = bands.find((b) => !taken.has(b.bandId) && (b.modeTypeList || []).includes('SINGLE'));
      this.send(band ? { t: 'g.band', bandId: band.bandId } : { t: 'g.bandSkip' });
      return;
    }
    if (phase === 'SP_DRAFT') {
      const sp = pub.sp;
      if (!sp || sp.turn !== this.me || this.sent.has('sp:' + round)) return;
      this.sent.add('sp:' + round);
      this.send({ t: 'g.choice', idx: 0 });
      return;
    }
    if (phase === 'PREP' && !this.sent.has('ready:' + round)) {
      this.sent.add('ready:' + round);
      this.send({ t: 'g.ready', ready: true });
    }
  }
  send(msg) { try { this.ws.send(JSON.stringify(msg)); } catch { /* 已关 */ } }
  async request(msg) {
    const rid = ++ridSeq;
    this.frames.length = 0;
    this.send({ ...msg, rid });
    const deadline = Date.now() + 15000;
    while (Date.now() < deadline) {
      const m = this.frames.find((x) => (x.t === 'ok' || x.t === 'error') && x.rid === rid);
      if (m) return m;
      await sleep(10);
    }
    throw new Error(`request ${msg.t} 超时`);
  }
  waitFor(t, match = () => true, ms = 8000) {
    const hit = this.frames.find((m) => m.t === t && match(m));
    if (hit) return Promise.resolve(hit);
    return new Promise((res, rej) => {
      const w = { match: (m) => m.t === t && match(m), res };
      this.waiters.push(w);
      setTimeout(() => {
        const i = this.waiters.indexOf(w);
        if (i >= 0) { this.waiters.splice(i, 1); rej(new Error(`waitFor ${t} 超时`)); }
      }, ms);
    });
  }
  close() { try { this.ws.close(); } catch { /* 已关 */ } }
}

// 建立单人房并开局；m.public 的处理在 Client.track 里。
async function startSolo(c, rounds) {
  const welcome = c.welcome;
  c.me = welcome.playerId;
  const digest = welcome.mods?.digest;
  const created = await c.request({ t: 'room.create', mode: 'solo', difficulty: 'NORMAL', dev: true, ...(digest ? { mods: { digest } } : {}) });
  const rs = await c.waitFor('room.state', (s) => s.code, 8000);
  c.room = rs.code;
  const started = await c.request({ t: 'room.start' });
  if (started.t === 'error') console.log('room.start:', JSON.stringify(started));
  return created;
}

async function waitPublic(c, ms) {
  const deadline = Date.now() + ms;
  while (Date.now() < deadline) {
    if (c.rawPublic + c.full + c.patch > 0) return true;
    await sleep(50);
  }
  return false;
}

try {
  check('服务器起来', up === true, err.slice(-600));
  if (up) {
    // ---- ① delta 连接 ----
    const dc = await new Client('增量客户端', true).connect();
    await startSolo(dc);
    const gotFrames = await waitPublic(dc, 20000);
    // 多等一会儿，让 PREP 的 deadline 等小改动产生 patch；最多 25 秒或 8 帧。
    const deadline = Date.now() + 25000;
    while (Date.now() < deadline && dc.stateSeq.length < 8) {
      if (dc.patch > 0 && dc.full >= 1 && dc.stateSeq.length >= 4) break;
      await sleep(100);
    }
    check('delta 连接收到 m.public 状态（m.state）', gotFrames, { state: dc.stateSeq.length });
    check('m.state 全部是 kind=m.public 且 seq 单调递增', dc.badPatch == null, dc.badPatch);
    check('首帧是 full', dc.full >= 1, { full: dc.full, patch: dc.patch });
    check('后续出现过 patch（base 可套用）', dc.patch >= 1, { full: dc.full, patch: dc.patch });
    check('delta 连接收不到原始 m.public', dc.rawPublic === 0, { rawPublic: dc.rawPublic });
    check('m.private 仍按原格式整帧发送', dc.rawPrivate >= 1, { rawPrivate: dc.rawPrivate });
    dc.close();
    await sleep(300);

    // ---- ② 不协商 delta 的连接 ----
    const pc = await new Client('普通客户端', false).connect();
    await startSolo(pc);
    const gotPlain = await waitPublic(pc, 20000);
    await sleep(1200);
    check('普通连接收到原始 m.public', gotPlain && pc.rawPublic >= 1, { rawPublic: pc.rawPublic });
    check('普通连接永远收不到 m.state', pc.full + pc.patch + pc.stateSeq.length === 0,
      { state: pc.stateSeq.length });
    check('普通连接也收到 m.private', pc.rawPrivate >= 1, { rawPrivate: pc.rawPrivate });
    pc.close();
  }
} finally {
  await stop();
}

const failed = results.filter((r) => !r.ok).length;
console.log(failed === 0 ? `ALL PASS (${results.length})` : `FAILED ${failed}/${results.length}`);
process.exit(failed === 0 ? 0 : 1);
