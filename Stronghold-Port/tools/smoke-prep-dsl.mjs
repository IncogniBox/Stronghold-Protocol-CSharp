// tools/smoke-prep-dsl.mjs — 真实对局里的内容集备战规格（`server/match/host/entry.js` 的 installPrepDsl / grantPrepDsl）。
//
//   node tools/smoke-prep-dsl.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3271]
//
// 做法（A/B，同一台服务器、同一份数据）：
//   ① 用 `POST /studio/api/plugins` 建一个 bond 模板插件（默认 prep = roundStart 时 +1 资金，写进 dsl/bond.json）；
//   ② 单人房**不带**插件开一局，等到第 1 回合 PREP 的 `m.private`，读资金 F0；
//   ③ 另一间单人房 `room.setPlugins` 选它、`room.contentReady` 后开局，同样读 F1；
//   ④ 断言 F1 - F0 === 1（备战规格确实注册进了这一局的注册表，并作为 prep-only 引用发给了玩家）。
// 插件在战斗侧还带一个 +25% 攻击的 deploy 天赋，但不影响第 1 回合开局的资金，A/B 只差那 1 点。
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import http from 'node:http';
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
const port = Number(argOf('--port') || 3271);
const tempApp = path.resolve('artifacts', 'prep-dsl-app');

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

// 与试玩 smoke 同一份合成 app：public / server / shared / tools 走链接，data 复制并补占位敌人
//（发行包的 factions 点名了缺失的敌人，内容集检查会报 PLUGIN_DATA_REFERENCE）。
function makeApp(root) {
  fs.rmSync(root, { recursive: true, force: true });
  fs.mkdirSync(root, { recursive: true });
  for (const name of ['public', 'packs', 'server', 'shared', 'tools']) {
    const target = path.join(appDir, name);
    if (fs.existsSync(target)) fs.symlinkSync(target, path.join(root, name), 'junction');
  }
  fs.cpSync(path.join(appDir, 'data'), path.join(root, 'data'), { recursive: true });
  try {
    const enemiesFile = path.join(root, 'data', 'enemies.json');
    const enemies = JSON.parse(fs.readFileSync(enemiesFile, 'utf8'));
    const factions = JSON.parse(fs.readFileSync(path.join(root, 'data', 'factions.json'), 'utf8'));
    const stub = enemies.enemy_1000_gopro_2;
    for (const e of Object.values(factions.entries || {})) {
      for (const ref of [e.key, ...(e.N || []).map((x) => x.key), ...(e.E || []).map((x) => x.key)]) {
        if (!enemies[ref] && stub) enemies[ref] = { ...stub, key: ref, name: 'stub enemy' };
      }
    }
    fs.writeFileSync(enemiesFile, JSON.stringify(enemies));
  } catch { /* 不是这个形状就不补 */ }
  fs.cpSync(path.join(appDir, 'plugins', '_template'), path.join(root, 'plugins', '_template'), { recursive: true });
  return path.join(root, 'plugins');
}

function post(portNo, p, body, key) {
  return new Promise((resolve, reject) => {
    const data = Buffer.from(JSON.stringify(body));
    const req = http.request({ host: '127.0.0.1', port: portNo, method: 'POST', path: p,
      headers: { 'Content-Type': 'application/json', 'X-SP-Studio': key, 'Content-Length': data.length } }, (res) => {
      const chunks = [];
      res.on('data', (d) => chunks.push(d));
      res.on('end', () => resolve({ status: res.statusCode, body: Buffer.concat(chunks) }));
    });
    req.on('error', reject);
    req.write(data);
    req.end();
  });
}

let ridSeq = 0;
class Client {
  constructor() { this.frames = []; this.waiters = []; }
  static async connect(name) {
    const c = new Client();
    c.ws = new WebSocket(`ws://127.0.0.1:${port}/ws`);
    await new Promise((res, rej) => {
      const t = setTimeout(() => rej(new Error('连接超时')), 120000);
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
  waitFor(t, match = () => true, ms = 15000) {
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

const publicValue = (m, key) => (m && m[key] !== undefined ? m[key] : m && m.delta ? m.delta[key] : undefined);
const fundsOf = (m) => {
  if (!m) return null;
  if (typeof m.funds === 'number') return m.funds;
  if (m.delta && typeof m.delta.funds === 'number') return m.delta.funds;
  return null;
};

// 等到第 1 回合 PREP，再从之后的 m.private 里取资金（开局的 roundStart 已经跑过）。
async function fundsAtFirstPrep(c) {
  try {
    // INFO_CHECK 不会自己走：玩家确认这次开局（`g.infoReady` 要带当前 setupRevision）。
    const info = await c.waitFor('m.public', (m) => publicValue(m, 'phase') === 'INFO_CHECK', 30000);
    const ack = await c.request({ t: 'g.infoReady', setupRevision: publicValue(info, 'setupRevision') ?? 0 });
    if (ack.t !== 'ok') check('g.infoReady', false, ack);
    const next = await c.waitFor('m.public',
      (m) => ['PREP', 'BAND_DRAFT', 'RECON'].includes(publicValue(m, 'phase')), 30000);
    if (publicValue(next, 'phase') === 'BAND_DRAFT') {
      // 单人房是无限时的起草：玩家自己挑一条策略（band）；按数据里的 id 逐个试，第一个接受的就成。
      const bands = JSON.parse(fs.readFileSync(path.join(tempApp, 'data', 'bands.json'), 'utf8'));
      let picked = null;
      for (const id of Object.keys(bands).sort().slice(0, 24)) {
        const r = await c.request({ t: 'g.band', bandId: id });
        if (r.t === 'ok') { picked = id; break; }
      }
      check('策略起草：挑到一条 band', !!picked, { picked });
    }
    await c.waitFor('m.public', (m) => publicValue(m, 'phase') === 'PREP'
      && (publicValue(m, 'round') === undefined || publicValue(m, 'round') === 1), 30000);
  } catch (e) {
    console.log('  frames:', JSON.stringify(c.frames.filter((m) => m.t === 'm.public')
      .map((m) => ({ phase: publicValue(m, 'phase'), round: publicValue(m, 'round'), t: m.t })).slice(-6)));
    console.log('  all t:', JSON.stringify(c.frames.map((m) => m.t).slice(-15)));
    console.log('  raw:', JSON.stringify(c.frames).slice(0, 1000));
    throw e;
  }
  await sleep(600);
  let funds = null;
  for (const f of c.frames) if (f.t === 'm.private') { const v = fundsOf(f); if (v != null) funds = v; }
  if (funds == null) {
    const f = await c.waitFor('m.private', (m) => fundsOf(m) != null, 10000);
    funds = fundsOf(f);
  }
  return funds;
}

let child = null;
let err = '';
try {
  const plugins = makeApp(tempApp);
  child = spawn('dotnet', [dll, '--app', tempApp, '--host', '127.0.0.1', '--port', String(port)], { stdio: ['ignore', 'pipe', 'pipe'] });
  child.stderr.on('data', (d) => { err += String(d); });
  let up = false;
  for (let i = 0; i < 160 && !up; i++) {
    await sleep(400);
    try { up = (await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
  }
  const keyFile = path.join(plugins, '.studio-key');
  for (let i = 0; i < 40 && !fs.existsSync(keyFile); i++) await sleep(100);
  const key = fs.existsSync(keyFile) ? fs.readFileSync(keyFile, 'utf8').trim() : '';
  check('服务器起来（工坊钥匙在手）', up && !!key, { up, key: !!key, err: err.slice(-400) });

  if (up && key) {
    // `meta` 模板直接给一份没有 guard 的备战规格：每回合 roundStart +1 资金。
    const spec = { dsl: 1, pluginId: 'prep-bonus',
      meta: { key: 'effect:prep-bonus:round', on: [{ when: 'roundStart', do: [{ funds: { amount: 1 } }] }] } };
    const made = await post(port, '/studio/api/plugins',
      { template: 'meta', id: 'prep-bonus', name: '预拨', options: { dsl: spec } }, key);
    const manifest = JSON.parse(fs.readFileSync(path.join(plugins, 'prep-bonus', 'plugin.json'), 'utf8'));
    const dsl = JSON.parse(fs.readFileSync(path.join(plugins, 'prep-bonus', 'dsl', 'meta.json'), 'utf8'));
    check('建 meta 插件：201 且带 dsl/meta.json 的 roundStart 资金',
      made.status === 201 && !!manifest && dsl?.meta?.key === 'effect:prep-bonus:round', { status: made.status, dsl });

    // ---- ② 不带插件的单人房 ----
    const plainHost = await Client.connect('PrepPlain');
    const plainCreated = await plainHost.request({ t: 'room.create', mode: 'solo', difficulty: 'NORMAL' });
    const plainState = await plainHost.waitFor('room.state', (s) => s.code);
    check('建 vanilla 单人房', plainCreated.t === 'ok' && !!plainState.code, plainCreated);
    const plainStarted = await plainHost.request({ t: 'room.start' });
    check('vanilla 房开得了局', plainStarted.t === 'ok', plainStarted);
    const f0 = await fundsAtFirstPrep(plainHost);
    check('vanilla 第 1 回合 PREP 能读到资金', typeof f0 === 'number', { funds: f0 });
    plainHost.close();

    // ---- ③ 选了插件的单人房 ----
    const host = await Client.connect('PrepModded');
    const made2 = await host.request({ t: 'room.create', mode: 'solo', difficulty: 'NORMAL' });
    const st0 = await host.waitFor('room.state', (s) => s.code);
    check('建插件单人房', made2.t === 'ok' && !!st0.code, made2);
    const setRes = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'prep-bonus' }] });
    const st1 = await host.waitFor('room.state', (s) => s.content && s.content.cs, 30000);
    check('room.setPlugins 选上插件并组出内容集', setRes.t === 'ok' && !!st1.content?.cs, { setRes, content: st1.content });
    const ready = await host.request({ t: 'room.contentReady', cs: st1.content.cs });
    check('room.contentReady', ready.t === 'ok', ready);
    const started = await host.request({ t: 'room.start' });
    check('插件房开得了局', started.t === 'ok', started);
    const f1 = await fundsAtFirstPrep(host);
    check('插件房第 1 回合 PREP 能读到资金', typeof f1 === 'number', { funds: f1 });
    check('备战规格生效：roundStart 多给 1 资金', typeof f0 === 'number' && typeof f1 === 'number' && f1 - f0 === 1,
      { vanilla: f0, modded: f1 });
    host.close();
  }
} finally {
  try { child?.kill(); } catch { /* 已退出 */ }
  fs.rmSync(tempApp, { recursive: true, force: true });
}

const failed = results.filter((r) => !r.ok);
if (failed.length && err.trim()) console.log('  srv stderr:\n' + err.trim().split('\n').slice(-12).join('\n'));
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
