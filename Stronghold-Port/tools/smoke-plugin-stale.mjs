// tools/smoke-plugin-stale.mjs — 房间持有的集合里，插件的文件在磁盘上变了：房主收到「重新应用」提醒（一次）。
//
//   node tools/smoke-plugin-stale.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll]
//
// 覆盖 `lobby.js pluginsChanged` / `tellPluginsChanged` 与 `contentSets.js` 的 onScan stale 检测：
//   ① 房间持有内容集时改写插件的文件（`/plugins/index.json` 触发重扫）⇒ 房主收到一条 `m.toast`
//      （kind `warn`，msgid + 中文 text + params.names = 插件 id，与 `shared/i18n.js wireMessage` 同形）；
//   ② 日志一行 `[lobby] <code> plugins changed on disk: <ids> — the host is asked to apply them again`；
//   ③ 同一代集合只提醒一次（再扫一次不再发第二帧）；`room.state.content` 不被静默改掉（集合仍是原来那一份）。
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
const port = Number(argOf('--port') || 3223);
const tempApp = path.resolve('artifacts', 'plugin-stale-app');

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const emptyData = () => ({
  config: { modes: {}, economy: {}, unite: { templates: {} } },
  chess: {}, bonds: {}, garrisons: {}, items: { item_test: { id: 'item_test', effectId: 'effect_test' } },
  bands: {}, effects: { effect_test: { effectId: 'effect_test' } },
  choices: { cards: { bounty: [] }, pools: {} },
  enemies: {}, factions: { entries: {} }, waves: {}, stages: {}, bosses: {}, tokens: {},
  backups: { units: {}, tokens: {}, diy: { slots: {}, operators: {}, ownedPool: [] } },
  assets: { version: 1, groups: {} },
});

fs.rmSync(tempApp, { recursive: true, force: true });
fs.cpSync(path.resolve('artifacts', 'gates-app'), tempApp, { recursive: true });
fs.rmSync(path.join(tempApp, 'workshop'), { recursive: true, force: true });
const dataDir = path.join(tempApp, 'data');
fs.rmSync(dataDir, { recursive: true, force: true });
fs.mkdirSync(dataDir, { recursive: true });
for (const [name, doc] of Object.entries(emptyData()))
  fs.writeFileSync(path.join(dataDir, name + '.json'), JSON.stringify(doc));

const plugDir = path.join(tempApp, 'plugins', 'stale-pack');
fs.rmSync(path.join(tempApp, 'plugins'), { recursive: true, force: true });
fs.mkdirSync(path.join(plugDir, 'dsl'), { recursive: true });
const dslFile = path.join(plugDir, 'dsl', 'prep.json');
const dsl = {
  dsl: 1,
  meta: { key: 'effect:stale-pack:one', on: [{ when: 'roundStart', do: [{ funds: { amount: 1 } }] }] },
};
fs.writeFileSync(dslFile, JSON.stringify(dsl));
fs.writeFileSync(path.join(plugDir, 'plugin.json'), JSON.stringify({
  manifest: 2, id: 'stale-pack', class: 'content', name: 'Stale Pack', englishName: 'Stale Pack',
  version: '1.0.0', app: '>=0.3.0', api: 2, scope: ['room'], permissions: ['dsl'],
  dsl: ['dsl/prep.json'],
}));

// 改写同一个文件（字节变了、内容仍然合法）——内容集的哈希随之变化。
const rewriteDsl = () => fs.writeFileSync(dslFile, JSON.stringify(dsl, null, 2) + '\n');

// 第二个插件：cosmetic（视觉集那一半也走同一条「房主提醒」）。
const artDir = path.join(tempApp, 'plugins', 'art-pack');
fs.mkdirSync(path.join(artDir, 'art'), { recursive: true });
const artFile = path.join(artDir, 'art', 'a.png');
const artBytes = (n) => Buffer.from([0x89, 0x50, 0x4e, 0x47, 13, 10, 26, 10, n]);
fs.writeFileSync(artFile, artBytes(1));
fs.writeFileSync(path.join(artDir, 'plugin.json'), JSON.stringify({
  manifest: 2, id: 'art-pack', class: 'cosmetic', name: 'Art Pack', englishName: 'Art Pack',
  version: '1.0.0', app: '>=0.3.0', api: 2, permissions: ['assets.add'],
  assets: { ui: { 'plugin.staleart': 'art/a.png' } },
}));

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

const TOAST_ID = '房间插件「{names}」的文件在服务器上变了，请在插件面板中点「重新应用」';

try {
  check('服务器起来', up === true, err.slice(-600));
  if (up) {
    const host = await Client.connect('StaleHost');
    const created = await host.request({ t: 'room.create', mode: 'solo', difficulty: 'NORMAL' });
    const state0 = await host.waitFor('room.state', (s) => s.code);
    check('建房 ok', created.t === 'ok', created);
    const setRes = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'stale-pack' }] });
    const state1 = await host.waitFor('room.state', (s) => s?.content?.vanilla === false);
    check('房间持有内容集', setRes.t === 'ok' && !!state1.content.cs, { setRes, content: state1.content });

    // `registry.refresh` 一秒最多重扫一次：等过这一秒，再改写插件文件、由 /plugins/index.json 触发重扫。
    await sleep(1200);
    rewriteDsl();
    host.frames.length = 0;
    const toastP = host.waitFor('m.toast', (m) => m.kind === 'warn' && (m.msgid === TOAST_ID || m.text === TOAST_ID.replace('{names}', 'stale-pack')), 15000)
      .catch(() => null);
    await fetch(`http://127.0.0.1:${port}/plugins/index.json`, { cache: 'no-store' }).then((r) => r.arrayBuffer());
    const toast = await toastP;
    check('房主收到一次 m.toast（kind warn，msgid + text + params）', !!toast, { frames: host.frames.filter((f) => f.t === 'm.toast') });
    if (toast) {
      check('toast 的 msgid 与 JS 同一条', toast.msgid === TOAST_ID, toast);
      check('toast 的中文 text（names = 插件 id）', toast.text === TOAST_ID.replace('{names}', 'stale-pack'), toast.text);
      check('toast 带 params.names（wireMessage 同形）', toast.params && toast.params.names === 'stale-pack', toast.params);
    }
    const line = `[lobby] ${state0.code} plugins changed on disk: stale-pack — the host is asked to apply them again`;
    check('日志行与 JS 同一条', (out + err).includes(line), (out + err).split(/\r?\n/).filter((l) => l.includes('plugins changed')));
    check('room.state.content 没被静默改掉（集合仍是原来那一份）',
      host.frames.filter((f) => f.t === 'room.state' && f.content).every((f) => f.content.cs === state1.content.cs),
      host.frames.filter((f) => f.t === 'room.state' && f.content).map((f) => f.content.cs));

    // 同一代集合只提醒一次：文件再变、再扫一遍也不再发第二帧。
    fs.writeFileSync(dslFile, JSON.stringify(dsl, null, 4) + '\n');
    await sleep(1200);
    host.frames.length = 0;
    await fetch(`http://127.0.0.1:${port}/plugins/index.json`, { cache: 'no-store' }).then((r) => r.arrayBuffer());
    await sleep(800);
    check('同一代集合不再提醒（第二帧不发）', host.frames.filter((f) => f.t === 'm.toast').length === 0,
      host.frames.filter((f) => f.t === 'm.toast'));

    // ---- 视觉集那一半：cosmetic 插件在磁盘上变了 ⇒ PackIndex 的 held set 与同一条房主提醒 ----
    const setArt = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'art-pack' }] });
    const artState = await host.waitFor('room.state', (s) => s?.content?.vs && s.content.vanilla === true);
    check('视觉集房间：cs 是 vanilla、vs 是这套美术', setArt.t === 'ok' && !!artState.content.vs, { setArt, content: artState.content });
    const vs16 = artState.content.vs.slice(0, 16);
    await sleep(1200);
    fs.writeFileSync(artFile, artBytes(2));
    host.frames.length = 0;
    const artToastP = host.waitFor('m.toast', (m) => m.kind === 'warn' && m.params?.names === 'art-pack', 15000)
      .catch(() => null);
    await fetch(`http://127.0.0.1:${port}/plugins/index.json`, { cache: 'no-store' }).then((r) => r.arrayBuffer());
    const artToast = await artToastP;
    check('视觉集变了：房主收到一次 m.toast（names = art-pack）', !!artToast,
      host.frames.filter((f) => f.t === 'm.toast'));
    const vtell = `[plugins] set ${vs16} in use: art-pack changed on disk — its rooms are asked to apply their plugins again`;
    check('视觉集变了的日志行与 JS 同一条', (out + err).includes(vtell),
      (out + err).split(/\r?\n/).filter((l) => l.includes('in use:')));

    host.close();
  }
} finally {
  await stop();
  fs.rmSync(tempApp, { recursive: true, force: true });
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
