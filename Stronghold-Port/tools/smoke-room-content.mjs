// tools/smoke-room-content.mjs — 玩法插件：`room.setPlugins` 的 content 那一半、`/cs/<cs16>/…` 与 `room.contentReady`。
//
//   node tools/smoke-room-content.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll]
//
// 期望值来自原版 `createPluginRegistry` + `createContentSets` + `createRoomSets` 对**同一个 app 目录**的结果：
// `/cs/` 的每个文件逐字节、`room.state.content` 逐字段。断言：
//   ① 只声明 dsl 的内容插件被读成 loaded；`welcome.content.plugins` 计入它；
//   ② `room.setPlugins` ⇒ `room.state.content`（cs 是内容集的、dataBytes / plugins 与 JS 相同）；
//   ③ `/cs/<cs16>/index.json`、`data/dsl.json`、`bounds/official.json` 与 JS `contentSetFiles` 逐字节相同；
//   ④ 内容集被房间持有（`/healthz.content.sets` 1），同一集合再设一次不变，空集合释放回 0；
//   ⑤ 玩法房间：`room.ready` 在页面报 `room.contentReady` 之前是 CONTENT_NOT_READY，之后成功（seats[].content = ready）。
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
const port = Number(argOf('--port') || 3218);
const tempApp = path.resolve('artifacts', 'room-content-app');

const { createPluginRegistry } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'registry.js')).href);
const { computeVanillaContent } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'identity.js')).href);
const { createContentSets } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'contentSets.js')).href);
const { contentSetFiles } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'contentSet.js')).href);
const { createVisualSets } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'visualSet.js')).href);
const { createRoomSets } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'roomSets.js')).href);
const { KITTED_CHARS } = await import(pathToFileURL(path.join(appDir, 'server', 'sim', 'content', 'kits', 'index.js')).href);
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

// ---- 合成 app：安装本身的代码面 + 替换成自洽的最小数据面 + 一个 dsl-only 内容插件 ----
fs.rmSync(tempApp, { recursive: true, force: true });
fs.cpSync(appDir, tempApp, { recursive: true });
// 安装带的工坊包会要求客户端先确认模组集合：这一条测的是内容集，清掉。
fs.rmSync(path.join(tempApp, 'workshop'), { recursive: true, force: true });
fs.rmSync(path.join(tempApp, 'packs'), { recursive: true, force: true });
fs.rmSync(path.join(tempApp, 'mods'), { recursive: true, force: true });
// 自洽的最小数据集：发行包自带的 data/ 引用了 workshop 包才有的敌人 / 模块，C1 的 `validateData` 会拒绝任何内容集
// （upstream 在同一个安装上同样拒绝）。这里用一张空但合法的数据面，让内容集这一层本身可对拍。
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
for (const [name, doc] of Object.entries(emptyData)) {
  fs.writeFileSync(path.join(dataDir, name + '.json'), JSON.stringify(doc));
}

const plugDir = path.join(tempApp, 'plugins', 'room-pack');
fs.mkdirSync(path.join(plugDir, 'dsl'), { recursive: true });
fs.writeFileSync(path.join(plugDir, 'dsl', 'prep.json'), JSON.stringify({
  dsl: 1,
  meta: { key: 'effect:room-pack:one', on: [{ when: 'roundStart', do: [{ funds: { amount: 1 } }] }] },
}));
fs.writeFileSync(path.join(plugDir, 'plugin.json'), JSON.stringify({
  manifest: 2, id: 'room-pack', class: 'content', name: 'Room Pack', englishName: 'Room Pack',
  version: '1.0.0', app: '>=0.3.0', api: 2, scope: ['room'], permissions: ['dsl'],
  dsl: ['dsl/prep.json'],
}));

// ---- 原版期望值 ----
const infoLogs = [];
const registry = createPluginRegistry({
  publicDir: path.join(tempApp, 'public'),
  dataDir: path.join(tempApp, 'data'),
  packsDir: path.join(tempApp, 'packs'),
  pluginsDir: path.join(tempApp, 'plugins'),
}, { log: { info: (m) => infoLogs.push(String(m)), warn() {}, error() {} } });
registry.refresh(true);
const content = computeVanillaContent({
  simDir: path.join(tempApp, 'server', 'sim'), sharedDir: path.join(tempApp, 'shared'),
  dataDir: path.join(tempApp, 'data'), shim: DATA_SHIM_JS, log: { warn() {} },
});
const silent = { info() {}, warn() {}, error() {}, debug() {} };
const contents = createContentSets({
  registry,
  vanillaData: { config: JSON.parse(fs.readFileSync(path.join(tempApp, 'data', 'config.json'), 'utf8')) },
  log: silent,
});
const resolved = contents.resolve(['room-pack']);
if (!resolved.ok) throw new Error('JS 内容集构建失败: ' + JSON.stringify(resolved));
const set = resolved.set;
const cs16 = set.cs.slice(0, 16);
// `/cs/<cs16>/<rel>` 真正送出的字节（`contentSets.file`：index.json、data/…、bounds/…）。
const jsBody = (rel) => {
  const f = contents.file(cs16, rel);
  return f ? f.body.toString('utf8') : null;
};
void contentSetFiles;
const visual = createVisualSets({ registry, log: silent });
const roomSets = createRoomSets({ registry, visual, contents, policy: null });
const roomResolved = roomSets.resolve(['room-pack'], { scope: 'room' });
if (!roomResolved.ok) throw new Error('JS roomSets 失败: ' + JSON.stringify(roomResolved));
const modded = set.cs !== content.cs;
const KITTED = new Set(KITTED_CHARS);
const extraKitted = modded && Array.isArray(set.kitted)
  ? set.kitted.filter((id) => typeof id === 'string' && !KITTED.has(id)).slice(0, 200) : [];
const expectedContent = {
  cs: modded ? set.cs : content.cs,
  vanilla: !modded,
  plugins: roomResolved.set.plugins,
  warnings: roomResolved.set.warnings,
  bytes: roomResolved.set.bytes,
  ...(modded ? {
    dataBytes: roomResolved.set.dataBytes,
    modes: roomResolved.set.modes,
    ...(extraKitted.length ? { kittedExtra: extraKitted } : {}),
  } : {}),
};
const unofficial = registry.plugins().filter((p) => PLUGIN_CLASSES[p.class]?.unofficial).length;
const expectedWelcome = { vanilla: content.cs, ...(unofficial > 0 ? { plugins: unofficial } : {}) };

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
    const deadline = Date.now() + 15000;
    while (Date.now() < deadline) {
      const m = this.frames.find((x) => (x.t === 'ok' || x.t === 'error') && x.rid === rid);
      if (m) return m;
      await sleep(10);
    }
    throw new Error(`request ${msg.t} 超时`);
  }
  close() { try { this.ws.close(); } catch { /* 已关 */ } }
}

const healthSets = async () => (await (await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).json()).content?.sets;

try {
  check('服务器起来', up === true, err.slice(-600));
  if (up) {
    const host = await Client.connect('ContentHost');
    check('welcome.content 计入内容插件', canon(host.welcome.content) === canon(expectedWelcome),
      { cs: host.welcome.content, js: expectedWelcome });
    check('开局时没有内容集', (await healthSets()) === 0, await healthSets());

    const created = await host.request({ t: 'room.create', mode: 'coop', difficulty: 'NORMAL' });
    const state0 = await host.waitFor('room.state', (s) => s.code).catch((e) => {
      console.log('room.create:', JSON.stringify(created));
      console.log('server stderr tail:', err.slice(-2000));
      throw e;
    });
    check('建房 ok', created.t === 'ok', created);

    const setRes = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'room-pack' }] });
    const state1 = await host.waitFor('room.state', (s) => s?.content?.vanilla === false);
    check('room.setPlugins 一个内容插件 ⇒ ok', setRes.t === 'ok', setRes);
    check('room.state.content 与 JS roomSets + lobby 形状逐字段相同',
      canon(state1.content) === canon(expectedContent), { cs: state1.content, js: expectedContent });
    check('内容集被这一房持有 /healthz.content.sets = 1', (await healthSets()) === 1, await healthSets());

    const indexRes = await fetch(`http://127.0.0.1:${port}/cs/${cs16}/index.json`);
    const indexBody = await indexRes.text();
    check('/cs/<cs16>/index.json 与 JS contentSetFiles 逐字节相同', indexBody === jsBody('index.json'),
      { cs: indexBody.slice(0, 300), js: jsBody('index.json')?.slice(0, 300) });
    check('/cs/<cs16>/index.json 永久缓存', (indexRes.headers.get('cache-control') || '').includes('immutable'),
      indexRes.headers.get('cache-control'));
    const dslRes = await fetch(`http://127.0.0.1:${port}/cs/${cs16}/data/dsl.json`);
    check('/cs/<cs16>/data/dsl.json 与 JS 逐字节相同', (await dslRes.text()) === jsBody('data/dsl.json'));
    const boundsRes = await fetch(`http://127.0.0.1:${port}/cs/${cs16}/bounds/official.json`);
    check('/cs/<cs16>/bounds/official.json 与 JS 逐字节相同', (await boundsRes.text()) === jsBody('bounds/official.json'));
    const missing = await fetch(`http://127.0.0.1:${port}/cs/${cs16}/nope.json`);
    check('内容集里没有的文件 ⇒ 404', missing.status === 404, missing.status);

    const again = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'room-pack' }] });
    check('同一集合再设一次 ⇒ ok（不释放 / 不重建）', again.t === 'ok' && (await healthSets()) === 1, again);

    // ⑤ 内容就绪闸门
    const guest = await Client.connect('ContentGuest');
    const joined = await guest.request({ t: 'room.join', code: state0.code });
    const guestState = await guest.waitFor('room.state', (s) => s.code === state0.code);
    check('客人进房', joined.t === 'ok', joined);
    check('玩法房间的座位帧带 content = loading', guestState.seats?.some((s) => s?.content === 'loading'), guestState.seats);
    const early = await guest.request({ t: 'room.ready', ready: true });
    check('页面没报 contentReady 之前 ready ⇒ CONTENT_NOT_READY', early.t === 'error' && early.code === 'CONTENT_NOT_READY', early);
    const readyHost = await host.request({ t: 'room.contentReady', cs: state1.content.cs });
    const readyGuest = await guest.request({ t: 'room.contentReady', cs: state1.content.cs });
    const state2 = await host.waitFor('room.state', (s) => s.seats?.filter(Boolean).every((x) => x.isBot || x.content === 'ready'));
    check('room.contentReady ⇒ ok', readyHost.t === 'ok' && readyGuest.t === 'ok', { readyHost, readyGuest });
    check('两页都报 ready 后座位帧是 ready', state2.seats?.filter((s) => s && !s.isBot).every((s) => s.content === 'ready'), state2.seats);
    const nowReady = await guest.request({ t: 'room.ready', ready: true });
    check('内容就绪后可以准备', nowReady.t === 'ok', nowReady);

    // 同一个内容集下的插件模式：没有 ⇒ BAD_TARGET（与官方模式同样的原话）
    const badMode = await host.request({ t: 'room.setMode', modeId: 'mode_x_room_pack' });
    check('内容集没有这个模式 ⇒ BAD_TARGET', badMode.t === 'error' && badMode.code === 'BAD_TARGET'
      && badMode.detail === 'not a mode of this room', badMode);

    const cleared = await host.request({ t: 'room.setPlugins', plugins: [] });
    const state3 = await host.waitFor('room.state', (s) => s && !('content' in s));
    check('空集合 ⇒ 回到 vanilla 且释放内容集', cleared.t === 'ok' && !('content' in state3) && (await healthSets()) === 0,
      { cleared, sets: await healthSets() });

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
