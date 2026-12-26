// tools/smoke-room-plugins.mjs — 房间级视觉集：`room.setPlugins` 的 cosmetic 那一半与 `room.state.content`。
//
//   node tools/smoke-room-plugins.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll]
//
// 期望值来自原版的 `createPluginRegistry` + `createVisualSets` + `createRoomSets(...).resolve(ids, { scope: 'room' })`
// （`server/plugins/roomSets.js` 的 cosmetic 分支）与 `lobby.js resolveContent` 的同一个 content 形状。断言：
//   ① `welcome.content = { vanilla: cs, plugins: 非官方插件数 }`；
//   ② `room.setPlugins ['room-extra']` ⇒ ok，`room.state.content` 与 JS 逐字段相同（requires 闭包补上 `room-art`、
//      `auto` 标记、`vs`、`bytes`、`warnings`），`cs` 仍是 vanilla 的；
//   ③ `/vs/<vs16>/overlay.json` 是这个**多插件**集（与 JS visualSet.doc 逐字段相同）；
//   ④ 换集合把房主以外的真人取消准备；同一集合再设一次什么都不改；
//   ⑤ 未知 id ⇒ PLUGIN_UNKNOWN；非 cosmetic（ui）⇒ PLUGIN_BLOCKED；空集合 ⇒ 回到 vanilla（房间帧不再带 content）。
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const appDir = path.resolve(argOf('--app') || path.join('..', 'Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64', 'app'));
const dll = path.resolve(argOf('--dll') || path.join('artifacts', 'Stronghold.Server', 'bin', 'Debug', 'net9.0', 'Stronghold.Server.dll'));
const port = Number(argOf('--port') || 3215);
const tempApp = path.resolve('artifacts', 'room-plugins-app');

const { createPluginRegistry } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'registry.js')).href);
const { createVisualSets } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'visualSet.js')).href);
const { createRoomSets } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'roomSets.js')).href);
const { computeVanillaContent } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'identity.js')).href);
const { DATA_SHIM_JS } = await import(pathToFileURL(path.join(appDir, 'server', 'http', 'static.js')).href);
const { PLUGIN_CLASSES } = await import(pathToFileURL(path.join(appDir, 'shared', 'plugins', 'manifest.js')).href);

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const canon = (v) => (v === null || typeof v !== 'object' ? JSON.stringify(v)
  : Array.isArray(v) ? `[${v.map(canon).join(',')}]`
    : `{${Object.keys(v).sort().map((k) => `${JSON.stringify(k)}:${canon(v[k])}`).join(',')}}`);

// ---- 合成 app：两个 cosmetic 插件（一个 requires 另一个）+ 一个 ui 插件（应被拒） ----
fs.rmSync(tempApp, { recursive: true, force: true });
fs.cpSync(path.resolve('artifacts', 'gates-app'), tempApp, { recursive: true });
const plugDir = path.join(tempApp, 'plugins');
fs.mkdirSync(path.join(tempApp, 'data'), { recursive: true });
fs.writeFileSync(path.join(tempApp, 'data', 'assets.json'), JSON.stringify({ version: 1, groups: {} }));
const writePlugin = (id, manifest, files) => {
  for (const [rel, bytes] of Object.entries(files)) {
    const abs = path.join(plugDir, id, ...rel.split('/'));
    fs.mkdirSync(path.dirname(abs), { recursive: true });
    fs.writeFileSync(abs, bytes);
  }
  fs.writeFileSync(path.join(plugDir, id, 'plugin.json'), JSON.stringify(manifest));
};
writePlugin('room-art', {
  manifest: 2, class: 'cosmetic', name: 'Room Art', englishName: 'Room Art', version: '1.0.0',
  app: '>=0.3.0', api: 2, permissions: ['assets.add'],
  notices: [{ id: 'n1', title: 'Hello', body: 'World' }],
  assets: { ui: { 'plugin.room': 'art/a.png' } },
}, { 'art/a.png': Buffer.from([0x89, 0x50, 0x4e, 0x47, 13, 10, 26, 10, 1, 2]) });
writePlugin('room-extra', {
  manifest: 2, class: 'cosmetic', name: 'Room Extra', englishName: 'Room Extra', version: '1.1.0',
  app: '>=0.3.0', api: 2, permissions: ['assets.add'], requires: { 'room-art': '*' },
  assets: { ui: { 'plugin.extra': 'art/b.png' } },
}, { 'art/b.png': Buffer.from([0x89, 0x50, 0x4e, 0x47, 13, 10, 26, 10, 3, 4]) });
writePlugin('room-widget', {
  manifest: 2, class: 'ui', name: 'Room Widget', englishName: 'Room Widget', version: '1.0.0',
  app: '>=0.3.0', api: 2, permissions: ['ui.frame'], entry: { client: 'ui/index.html' }, slots: ['room.panel'],
}, { 'ui/index.html': '<!doctype html><p>w' });

// ---- JS 期望值 ----
const registry = createPluginRegistry({
  publicDir: path.join(tempApp, 'public'), dataDir: path.join(tempApp, 'data'),
  packsDir: path.join(tempApp, 'packs'), pluginsDir: path.join(tempApp, 'plugins'),
}, { log: { info() {}, warn() {}, error() {} } });
registry.refresh(true);
const content = computeVanillaContent({
  simDir: path.join(tempApp, 'server', 'sim'), sharedDir: path.join(tempApp, 'shared'),
  dataDir: path.join(tempApp, 'data'), shim: DATA_SHIM_JS, log: { warn() {} },
});
const sets = createVisualSets({ registry, log: { info() {}, warn() {}, error() {}, debug() {} } });
const roomSets = createRoomSets({ registry, visual: sets, contents: null, policy: null });
const expectedResolve = roomSets.resolve(['room-extra'], { scope: 'room' });
const expectedContent = expectedResolve.ok ? {
  cs: content.cs, vanilla: true, vs: expectedResolve.set.vs, plugins: expectedResolve.set.plugins,
  warnings: expectedResolve.set.warnings, bytes: expectedResolve.set.bytes,
} : null;
const unofficial = registry.plugins().filter((p) => PLUGIN_CLASSES[p.class]?.unofficial).length;
const hasNotices = registry.plugins().some((p) => p.status === 'loaded' && (p.manifest?.notices?.length || 0) > 0);
const expectedWelcomeContent = {
  vanilla: content.cs,
  ...(unofficial > 0 ? { plugins: unofficial } : {}),
  ...(hasNotices ? { notices: true } : {}),
};

// ---- 服务器 ----
const child = spawn('dotnet', [dll, '--app', tempApp, '--port', String(port)], { stdio: ['ignore', 'pipe', 'pipe'] });
let out = '';
let err = '';
child.stdout.on('data', (d) => { out += String(d); });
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
  constructor() { this.frames = []; this.waiters = []; }
  static async connect(name) {
    const c = new Client();
    c.ws = new WebSocket(`ws://127.0.0.1:${port}/ws`);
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
  waitFor(t, match = () => true, ms = 5000) {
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
    const deadline = Date.now() + 8000;
    while (Date.now() < deadline) {
      const m = this.frames.find((x) => (x.t === 'ok' || x.t === 'error') && x.rid === rid);
      if (m) return m;
      await sleep(10);
    }
    throw new Error(`request ${msg.t} 超时`);
  }
  close() { try { this.ws.close(); } catch { /* 已关 */ } }
}

try {
  check('服务器起来', up === true, err.slice(-400));
  if (up) {
    // `/healthz.content`（`routes.js healthReport` 的 content 格）：原版 cs、房间持有的内容集数，以及非官方插件数与公告位。
    const health = await (await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).json();
    const expectedHealthContent = {
      vanilla: content.cs, sets: 0,
      ...(unofficial > 0 ? { plugins: unofficial } : {}),
      ...(hasNotices ? { notices: true } : {}),
    };
    check('/healthz.content = { vanilla, sets, plugins?, notices? } 与 JS 逐字段相同',
      canon(health.content) === canon(expectedHealthContent),
      { cs: health.content, js: expectedHealthContent });
    const host = await Client.connect('SetHost');
    check('welcome.content = { vanilla, plugins: 非官方计数 }',
      canon(host.welcome.content) === canon(expectedWelcomeContent),
      { cs: host.welcome.content, js: expectedWelcomeContent });

    const modsDigest = host.welcome.mods?.digest;
    const created = await host.request({ t: 'room.create', mode: 'coop', difficulty: 'NORMAL', ...(modsDigest ? { mods: modsDigest } : {}) });
    if (created.t !== 'ok') console.log('  room.create:', JSON.stringify(created));
    const state0 = await host.waitFor('room.state', (s) => s.code);
    check('建房 ok 且 vanilla 房间帧不带 content', created.t === 'ok' && !('content' in state0),
      { created, keys: Object.keys(state0) });

    const guest = await Client.connect('SetGuest');
    const joined = await guest.request({ t: 'room.join', code: state0.code, ...(modsDigest ? { mods: modsDigest, consent: true } : {}) });
    await guest.request({ t: 'room.ready', ready: true });
    check('客人进房并准备', joined.t === 'ok', joined);

    const set = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'room-extra' }] });
    const state1 = await host.waitFor('room.state', (s) => s && s.content && s.content.vs);
    check('setPlugins 点名一个 requires 另一个的 cosmetic 插件 ⇒ ok', set.t === 'ok', set);
    check('room.state.content 与 JS roomSets.resolve + lobby 形状逐字段相同',
      canon(state1.content) === canon(JSON.parse(JSON.stringify(expectedContent))),
      { cs: state1.content, js: expectedContent });
    const ids1 = state1.content?.plugins?.map((p) => p.id);
    check('requires 闭包补上了 room-art（auto），顺序与 JS 相同',
      JSON.stringify(ids1) === JSON.stringify(expectedContent.plugins.map((p) => p.id)), ids1);
    check('换集合把房主以外的真人取消准备', state1.seats?.[1]?.ready === false, state1.seats?.[1]);

    const vs16 = state1.content.vs.slice(0, 16);
    const jsDoc = await sets.doc(vs16);
    const docRes = await fetch(`http://127.0.0.1:${port}/vs/${vs16}/overlay.json`);
    const docGot = await docRes.json();
    check('/vs/<vs16>/overlay.json 是这个多插件集（与 JS visualSet.doc 逐字段相同）',
      !!jsDoc && canon(docGot) === canon(JSON.parse(jsDoc.body.toString('utf8'))),
      { cs: docGot, js: jsDoc ? JSON.parse(jsDoc.body.toString('utf8')) : null });

    const again = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'room-extra' }] });
    check('同一集合再设一次 ⇒ ok（什么都不改）', again.t === 'ok', again);

    const unknown = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'nope' }] });
    check('未知 id ⇒ PLUGIN_UNKNOWN（含 JS 的原话）',
      unknown.t === 'error' && unknown.code === 'PLUGIN_UNKNOWN' && unknown.detail === 'nope is not installed', unknown);

    const uiTry = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'room-widget' }] });
    check('非 cosmetic（ui）⇒ PLUGIN_BLOCKED（含 JS 的原话）',
      uiTry.t === 'error' && uiTry.code === 'PLUGIN_BLOCKED'
      && uiTry.detail === 'room-widget is not a cosmetic or content plugin of scope room this version loads', uiTry);

    const cleared = await host.request({ t: 'room.setPlugins', plugins: [] });
    const state2 = await host.waitFor('room.state', (s) => s && !('content' in s));
    check('空集合 ⇒ 回到 vanilla（房间帧不再带 content）', cleared.t === 'ok' && !('content' in state2), state2);
    guest.close();
    host.close();
  }
} finally {
  await stop();
  fs.rmSync(tempApp, { recursive: true, force: true });
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
