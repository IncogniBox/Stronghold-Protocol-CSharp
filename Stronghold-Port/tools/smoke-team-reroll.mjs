// tools/smoke-team-reroll.mjs — `room.rerollSetup` / `room.cancelReroll`（INFO_CHECK 的整局重抽，
// `match/setupVote.js`）的端到端覆盖。
//
//   node tools/smoke-team-reroll.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll]
//
// 单人局 `room.start` 后停在 INFO_CHECK，重抽 ⇒ `setupRevision + 1` 且仍在 INFO_CHECK，
// 没有投票时 `room.cancelReroll` ⇒ WRONG_PHASE，旧 revision 重抽 ⇒ BAD_TARGET「setup revision changed」。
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
const port = Number(argOf('--port') || 3261);
const tempApp = path.resolve('artifacts', 'team-app');

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

// ---- 合成 app（第一部分）----
fs.rmSync(tempApp, { recursive: true, force: true });
fs.cpSync(path.resolve('artifacts', 'gates-app'), tempApp, { recursive: true });
fs.rmSync(path.join(tempApp, 'workshop'), { recursive: true, force: true });
const dataDir = path.join(tempApp, 'data');
fs.rmSync(dataDir, { recursive: true, force: true });
fs.mkdirSync(dataDir, { recursive: true });
const emptyData = {
  config: { modes: {}, economy: {}, unite: { templates: {} } },
  chess: {}, bonds: {}, garrisons: {}, items: {}, bands: {}, effects: {},
  choices: { cards: { bounty: [] }, pools: {} },
  enemies: {}, factions: { entries: {} }, waves: {}, stages: {}, bosses: {}, tokens: {},
  backups: { units: {}, tokens: {}, diy: { slots: {}, operators: {}, ownedPool: [] } },
  assets: { version: 1, groups: {} },
};
for (const [name, doc] of Object.entries(emptyData))
  fs.writeFileSync(path.join(dataDir, name + '.json'), JSON.stringify(doc));

function startServer(app, p) {
  const child = spawn('dotnet', [dll, '--app', app, '--host', '127.0.0.1', '--port', String(p)], { stdio: ['ignore', 'pipe', 'pipe'] });
  const logs = { out: '', err: '' };
  child.stdout.on('data', (d) => { logs.out += String(d); });
  child.stderr.on('data', (d) => { logs.err += String(d); });
  const exited = new Promise((res) => child.on('exit', (code) => res(code)));
  return { child, logs, stop: async () => { try { child.kill(); } catch { /* 已退出 */ } await exited; } };
}
async function waitUp(p) {
  for (let i = 0; i < 160; i++) {
    await sleep(500);
    try { if ((await fetch(`http://127.0.0.1:${p}/healthz`, { cache: 'no-store' })).ok) return true; } catch { /* 还没起来 */ }
  }
  return false;
}

let ridSeq = 0;
class Client {
  constructor() { this.frames = []; this.waiters = []; }
  static async connect(p, name) {
    const c = new Client();
    c.ws = new WebSocket(`ws://127.0.0.1:${p}/ws`);
    await new Promise((res, rej) => {
      const t = setTimeout(() => rej(new Error('连接超时（服务器没起？）')), 120000);
      c.ws.onopen = () => { clearTimeout(t); res(); };
      c.ws.onerror = () => rej(new Error('连接失败'));
    });
    c.ws.onmessage = (ev) => {
      const m = JSON.parse(String(ev.data));
      c.frames.push(m);
      for (const w of c.waiters.slice()) if (w.match(m)) { c.waiters.splice(c.waiters.indexOf(w), 1); w.res(m); }
    };
    c.ws.send(JSON.stringify({ t: 'hello', name }));
    c.welcome = await c.waitFor('welcome', () => true, 180000);
    return c;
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
  async request(msg) {
    const rid = ++ridSeq;
    this.frames.length = 0;
    this.ws.send(JSON.stringify({ ...msg, rid }));
    const deadline = Date.now() + 20000;
    while (Date.now() < deadline) {
      const m = this.frames.find((x) => (x.t === 'ok' || x.t === 'error') && x.rid === rid);
      if (m) return m;
      await sleep(10);
    }
    throw new Error(`request ${msg.t} 超时`);
  }
  close() { try { this.ws.close(); } catch { /* 已关 */ } }
}

// ---- 第二部分：INFO_CHECK 的整局重抽（真实安装）----
const rerollPort = port + 1;
const srv2 = startServer(appDir, rerollPort);
try {
  check('真实安装：服务器起来', await waitUp(rerollPort), srv2.logs.err.slice(-600));
  const host = await Client.connect(rerollPort, 'RerollHost');
  // 装了工坊包的服务器要求客户端回声 `welcome.mods.digest`（`lobby.js checkModSet`）。
  const modsDigest = host.welcome.mods?.digest;
  const created = await host.request({ t: 'room.create', mode: 'solo', difficulty: 'NORMAL', ...(modsDigest ? { mods: modsDigest } : {}) });
  if (created.t !== 'ok') console.log('  room.create:', JSON.stringify(created));
  const state = await host.waitFor('room.state', (s) => s.code).catch(() => null);
  check('单人房建房 ok', created.t === 'ok' && !!state, { created, state });
  const started = await host.request({ t: 'room.start' });
  check('开局 ok', started.t === 'ok', started);
  const info = await host.waitFor('m.public', (m) => m.phase === 'INFO_CHECK', 60000);
  const rev = info.setupRevision ?? 0;
  check('INFO_CHECK 帧带 setupRevision', typeof rev === 'number', { phase: info.phase, rev });
  const reroll = await host.request({ t: 'room.rerollSetup', setupRevision: rev });
  check('单人房重抽 ⇒ 当场生效（ok）', reroll.t === 'ok', reroll);
  const after = await host.waitFor('m.public', (m) => (m.setupRevision ?? -1) === rev + 1, 20000)
    .catch(() => null);
  // 增量帧只带改过的字段：`phase` 没变时不出现在帧里（缺席 = 仍是 INFO_CHECK）。
  check('重抽后 setupRevision + 1 且仍在 INFO_CHECK',
    !!after && after.setupRevision === rev + 1 && (after.phase === undefined || after.phase === 'INFO_CHECK'),
    { after: after && { phase: after.phase, setupRevision: after.setupRevision } });
  const cancel = await host.request({ t: 'room.cancelReroll', voteId: 1 });
  check('没有投票时撤销 ⇒ WRONG_PHASE', cancel.t === 'error' && cancel.code === 'WRONG_PHASE', cancel);
  const stale = await host.request({ t: 'room.rerollSetup', setupRevision: rev });
  check('旧 revision 重抽 ⇒ BAD_TARGET「setup revision changed」',
    stale.t === 'error' && stale.code === 'BAD_TARGET' && stale.detail === 'setup revision changed', stale);
  host.close();
} finally {
  await srv2.stop();
  fs.rmSync(tempApp, { recursive: true, force: true });
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
