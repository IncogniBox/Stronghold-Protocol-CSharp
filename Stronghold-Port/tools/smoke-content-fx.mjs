// tools/smoke-content-fx.mjs — 内容插件自带 `assets`（干员美术 + 编译效果 `fx`）的那条路。
//
//   node tools/smoke-content-fx.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll]
//
// 期望值来自原版：`createPluginRegistry`（`readFxManifest` / `readVisual` 的 `readFxAssets`）+ `createContentSets` +
// `createVisualSets` + `createRoomSets(...).resolve(ids,{scope:'room'})`。断言：
//   ① `/plugins/index.json` 里的这个内容插件与 JS 相同（`vs` / `artBytes` 来自它自己的视觉快照）；
//   ② `room.setPlugins` ⇒ `room.state.content`（`cs` 是内容集的、`vs` 是同一个内容插件的视觉集）与 JS 逐字段相同；
//   ③ `/vs/<vs16>/overlay.json` 与 JS `visualSet.doc` 逐字段相同，且那条 `fx` 写（`{ at: ['fx', id], effects }`）
//      在 `writes` 里、`fx/index.json` 在组成文件表里。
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
const port = Number(argOf('--port') || 3241);
const tempApp = path.resolve('artifacts', 'content-fx-app');

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const canon = (v) => (v === null || typeof v !== 'object' ? JSON.stringify(v)
  : Array.isArray(v) ? `[${v.map(canon).join(',')}]`
    : `{${Object.keys(v).sort().map((k) => `${JSON.stringify(k)}:${canon(v[k])}`).join(',')}}`);

// ---- 合成 app：gates-app 的代码面 + 空但合法的数据面 ----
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

const plugDir = path.join(tempApp, 'plugins', 'fx-content');
fs.rmSync(path.join(tempApp, 'plugins'), { recursive: true, force: true });
fs.mkdirSync(path.join(plugDir, 'art'), { recursive: true });
fs.mkdirSync(path.join(plugDir, 'fx'), { recursive: true });
// [ASSUMED] 最小的合法 PNG 头（与 smoke-room-plugins 的素材夹具同一份字节）。
fs.writeFileSync(path.join(plugDir, 'art', 'a.png'), Buffer.from([0x89, 0x50, 0x4e, 0x47, 13, 10, 26, 10, 1, 2]));
fs.writeFileSync(path.join(plugDir, 'fx', 'index.json'), JSON.stringify({
  format: 'fx-index', version: 3, units: {}, skills: {}, prefabs: {}, textures: {},
}));
fs.writeFileSync(path.join(plugDir, 'plugin.json'), JSON.stringify({
  manifest: 2, id: 'fx-content', class: 'content', name: 'FX Content', englishName: 'FX Content',
  version: '1.0.0', app: '>=0.3.0', api: 2, scope: ['room'], permissions: ['assets.add'],
  assets: { ui: { 'plugin.fxart': 'art/a.png' }, fx: { index: 'fx/index.json' } },
}));

// ---- 原版期望值 ----
const { createPluginRegistry } = await import(pathToFileURL(path.join(tempApp, 'server', 'plugins', 'registry.js')).href);
const { computeVanillaContent } = await import(pathToFileURL(path.join(tempApp, 'server', 'plugins', 'identity.js')).href);
const { createContentSets } = await import(pathToFileURL(path.join(tempApp, 'server', 'plugins', 'contentSets.js')).href);
const { createVisualSets } = await import(pathToFileURL(path.join(tempApp, 'server', 'plugins', 'visualSet.js')).href);
const { createRoomSets } = await import(pathToFileURL(path.join(tempApp, 'server', 'plugins', 'roomSets.js')).href);
const { KITTED_CHARS } = await import(pathToFileURL(path.join(tempApp, 'server', 'sim', 'content', 'kits', 'index.js')).href);
const { DATA_SHIM_JS } = await import(pathToFileURL(path.join(tempApp, 'server', 'http', 'static.js')).href);
const silent = { info() {}, warn() {}, error() {}, debug() {} };
const registry = createPluginRegistry({
  publicDir: path.join(tempApp, 'public'), dataDir: path.join(tempApp, 'data'),
  packsDir: path.join(tempApp, 'packs'), pluginsDir: path.join(tempApp, 'plugins'),
}, { log: silent });
registry.refresh(true);
const content = computeVanillaContent({
  simDir: path.join(tempApp, 'server', 'sim'), sharedDir: path.join(tempApp, 'shared'),
  dataDir: path.join(tempApp, 'data'), shim: DATA_SHIM_JS, log: { warn() {} },
});
const contents = createContentSets({
  registry,
  vanillaData: { config: JSON.parse(fs.readFileSync(path.join(tempApp, 'data', 'config.json'), 'utf8')) },
  log: silent,
});
const visuals = createVisualSets({ registry, log: silent });
const roomSets = createRoomSets({ registry, visual: visuals, contents, policy: null });
const roomResolved = roomSets.resolve(['fx-content'], { scope: 'room' });
if (!roomResolved.ok) throw new Error('JS roomSets 失败: ' + JSON.stringify(roomResolved));
const rset = roomResolved.set;
const KITTED = new Set(KITTED_CHARS);
const extraKitted = Array.isArray(rset.kitted)
  ? rset.kitted.filter((id) => typeof id === 'string' && !KITTED.has(id)).slice(0, 200) : [];
const expectedContent = {
  cs: rset.cs,
  vanilla: rset.cs === content.cs,
  ...(rset.vs ? { vs: rset.vs } : {}),
  plugins: rset.plugins,
  warnings: rset.warnings,
  bytes: rset.bytes,
  ...(rset.cs !== content.cs ? {
    dataBytes: rset.dataBytes,
    modes: rset.modes,
    ...(extraKitted.length ? { kittedExtra: extraKitted } : {}),
    ...(rset.rules ? { rules: rset.rules } : {}),
  } : {}),
};
const expectedIndex = registry.pluginIndex({ vanilla: content.cs });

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

try {
  check('服务器起来', up === true, err.slice(-600));
  check('JS 夹具读成 loaded（内容插件带 assets + fx）',
    registry.plugins().some((p) => p.id === 'fx-content' && p.status === 'loaded' && p.visual && p.content),
    registry.report().skipped);
  if (up) {
    const index = await (await fetch(`http://127.0.0.1:${port}/plugins/index.json`, { cache: 'no-store' })).json();
    check('/plugins/index.json 与 JS pluginIndex 逐字段相同（含 vs / artBytes）', canon(index) === canon(expectedIndex),
      { got: index.plugins?.find((p) => p.id === 'fx-content'), js: expectedIndex.plugins?.find((p) => p.id === 'fx-content') });

    const host = await Client.connect('FxHost');
    const created = await host.request({ t: 'room.create', mode: 'solo', difficulty: 'NORMAL' });
    await host.waitFor('room.state', (s) => s.code);
    check('建房 ok', created.t === 'ok', created);
    const setRes = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'fx-content' }] });
    check('room.setPlugins 内容插件（带美术 / fx）⇒ ok', setRes.t === 'ok', setRes);
    if (setRes.t === 'ok') {
      const state = await host.waitFor('room.state', (s) => s?.content?.vanilla === false);
      check('room.state.content 与 JS roomSets + lobby 形状逐字段相同', canon(state.content) === canon(expectedContent),
        { cs: state.content, js: expectedContent });
      check('内容插件的视觉集进了房间（vs 非空且与 JS 相同）', !!state.content?.vs && state.content.vs === rset.vs,
        { vs: state.content?.vs, js: rset.vs });

      const vs16 = rset.vs.slice(0, 16);
      const jsDoc = await visuals.doc(vs16);
      const docGot = await (await fetch(`http://127.0.0.1:${port}/vs/${vs16}/overlay.json`)).json();
      check('/vs/<vs16>/overlay.json 与 JS visualSet.doc 逐字段相同',
        !!jsDoc && canon(docGot) === canon(JSON.parse(jsDoc.body.toString('utf8'))),
        { cs: docGot, js: jsDoc ? JSON.parse(jsDoc.body.toString('utf8')) : null });
      const writes = docGot?.writes || [];
      const fxWrite = writes.find((w) => w.id === 'fx-content');
      check('overlay 的 writes 里有那条 fx 写（{ at: ["fx", id], effects }）',
        !!fxWrite && fxWrite.ops?.some((o) => JSON.stringify(o.at) === JSON.stringify(['fx', 'fx-content'])
          && o.effects && o.effects.index && o.effects.index.format === 'fx-index'),
        fxWrite);
      check('overlay 的组成文件表里有 fx/index.json',
        !!docGot?.visual?.overlays?.[0]?.files?.['fx/index.json'], docGot?.visual?.overlays?.[0]?.files);
    }
    host.close();
  }
} finally {
  await stop();
  fs.rmSync(tempApp, { recursive: true, force: true });
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
