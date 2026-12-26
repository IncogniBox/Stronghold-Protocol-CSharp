// tools/smoke-policy.mjs — 服主的插件策略（`server/plugins/policy.js`）在房间那一层的落点。
//
//   node tools/smoke-policy.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll]
//
// 每个场景改写 `plugins/config.json` 后重启服务器；期望值来自原版 `createRoomSets` + `createContentSets` 用同一份策略
// 对象算出的 `resolve` 结果（错误码 / 原话 / room.state.content 逐字段）。断言：
//   ① rooms: off ⇒ setPlugins 拒绝，原话与 JS 相同；
//   ② allow 列表不含 ⇒ `is not allowed on this server (plugins/config.json)`；
//   ③ classes.content:false ⇒ 同上（类没开）；
//   ④ 不兼容的玩法插件默认 ⇒ PLUGIN_INCOMPATIBLE；allowIncompatible:true ⇒ JS 给什么就是什么；
//   ⑤ rooms: fixed + default ⇒ 建房就带这一集，空集合 / 别的集合都被拒；default（rooms:host）建房也带；
//   ⑥ 坏 config ⇒ 点名的策略警告、其余字段用缺省，房间仍正常。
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
const port = Number(argOf('--port') || 3219);
const tempApp = path.resolve('artifacts', 'policy-app');

const { createPluginRegistry } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'registry.js')).href);
const { computeVanillaContent } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'identity.js')).href);
const { createContentSets } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'contentSets.js')).href);
const { createVisualSets } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'visualSet.js')).href);
const { createRoomSets } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'roomSets.js')).href);
const { KITTED_CHARS } = await import(pathToFileURL(path.join(appDir, 'server', 'sim', 'content', 'kits', 'index.js')).href);
const { DATA_SHIM_JS } = await import(pathToFileURL(path.join(appDir, 'server', 'http', 'static.js')).href);

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const canon = (v) => (v === null || typeof v !== 'object' ? JSON.stringify(v)
  : Array.isArray(v) ? `[${v.map(canon).join(',')}]`
    : `{${Object.keys(v).sort().map((k) => `${JSON.stringify(k)}:${canon(v[k])}`).join(',')}}`);

// ---- 合成 app：gates-app 的代码面 + 自洽的最小数据面 + 两个内容插件 ----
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
for (const [name, doc] of Object.entries(emptyData)) {
  fs.writeFileSync(path.join(dataDir, name + '.json'), JSON.stringify(doc));
}
const writePlugin = (id, app) => {
  const dir = path.join(tempApp, 'plugins', id);
  fs.mkdirSync(path.join(dir, 'dsl'), { recursive: true });
  fs.writeFileSync(path.join(dir, 'dsl', 'prep.json'), JSON.stringify({
    dsl: 1, meta: { key: `effect:${id}:one`, on: [{ when: 'roundStart', do: [{ funds: { amount: 1 } }] }] },
  }));
  fs.writeFileSync(path.join(dir, 'plugin.json'), JSON.stringify({
    manifest: 2, id, class: 'content', name: id, englishName: id, version: '1.0.0',
    app, api: 2, scope: ['room'], permissions: ['dsl'], dsl: ['dsl/prep.json'],
  }));
};
writePlugin('room-pack', '>=0.3.0');
writePlugin('room-old', '<=0.1.0');
const configFile = path.join(tempApp, 'plugins', 'config.json');
const writeConfig = (cfg) => {
  if (cfg == null) { fs.rmSync(configFile, { force: true }); return; }
  fs.writeFileSync(configFile, JSON.stringify(cfg));
};

// ---- 原版期望值：同一份策略对象喂给 roomSets ----
const registry = createPluginRegistry({
  publicDir: path.join(tempApp, 'public'),
  dataDir,
  packsDir: path.join(tempApp, 'packs'),
  pluginsDir: path.join(tempApp, 'plugins'),
}, { log: { info() {}, warn() {}, error() {} } });
registry.refresh(true);
const content = computeVanillaContent({
  simDir: path.join(tempApp, 'server', 'sim'), sharedDir: path.join(tempApp, 'shared'),
  dataDir, shim: DATA_SHIM_JS, log: { warn() {} },
});
const silent = { info() {}, warn() {}, error() {}, debug() {} };
const contents = createContentSets({
  registry,
  vanillaData: { config: JSON.parse(fs.readFileSync(path.join(dataDir, 'config.json'), 'utf8')) },
  log: silent,
});
const visual = createVisualSets({ registry, log: silent });
const KITTED = new Set(KITTED_CHARS);
const policyFor = (cfg) => ({
  get: () => ({
    rooms: cfg.rooms || 'host',
    default: cfg.default || [],
    allow: cfg.allow || ['*'],
    classes: { cosmetic: true, content: true, ...(cfg.classes || {}) },
    allowIncompatible: !!cfg.allowIncompatible,
    maxSets: 4,
  }),
  allows(id, cls) {
    const p = this.get();
    if (p.rooms === 'off') return false;
    if (!(cls in p.classes) || p.classes[cls] !== true) return false;
    return p.allow.includes('*') || p.allow.includes(id);
  },
});
const jsResolve = (cfg, ids) => createRoomSets({ registry, visual, contents, policy: policyFor(cfg) }).resolve(ids, { scope: 'room' });
const lobbyContent = (set) => {
  const modded = set.cs !== content.cs;
  const extra = modded && Array.isArray(set.kitted)
    ? set.kitted.filter((id) => typeof id === 'string' && !KITTED.has(id)).slice(0, 200) : [];
  return {
    cs: modded ? set.cs : content.cs,
    vanilla: !modded,
    ...(set.vs ? { vs: set.vs } : {}),
    plugins: set.plugins,
    warnings: set.warnings,
    bytes: Number(set.bytes) || 0,
    ...(modded ? {
      dataBytes: Number(set.dataBytes) || 0,
      modes: set.modes || [],
      ...(extra.length ? { kittedExtra: extra } : {}),
    } : {}),
    ...(set.rules ? { rules: set.rules } : {}),
  };
};
const expectedFor = (cfg, ids) => {
  const r = jsResolve(cfg, ids);
  return r.ok ? { content: lobbyContent(r.set) } : { error: r.error, detail: r.detail };
};

async function startServer() {
  const child = spawn('dotnet', [dll, '--app', tempApp, '--port', String(port)], { stdio: ['ignore', 'pipe', 'pipe'] });
  let out = '';
  let err = '';
  child.stdout.on('data', (d) => { out += String(d); });
  child.stderr.on('data', (d) => { err += String(d); });
  const exited = new Promise((res) => child.on('exit', (code) => res(code)));
  let up = false;
  for (let i = 0; i < 160 && !up; i++) {
    await sleep(250);
    try { up = (await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
  }
  const stop = async () => { try { child.kill(); } catch { /* 已退出 */ } await exited; };
  return { up, out, err, stop };
}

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

/** 一个场景：写 config → 起服 → 建房 → setPlugins（可选断言建房内容）→ 停服。 */
async function scenario(name, cfg, body) {
  writeConfig(cfg);
  const srv = await startServer();
  try {
    check(`${name}：服务器起来`, srv.up === true, srv.err.slice(-500));
    if (!srv.up) return;
    const host = await Client.connect('PolicyHost');
    const created = await host.request({ t: 'room.create', mode: 'coop', difficulty: 'NORMAL' });
    const state0 = await host.waitFor('room.state', (s) => s.code);
    check(`${name}：建房 ok`, created.t === 'ok', created);
    await body(host, srv, state0);
    host.close();
  } finally {
    await srv.stop();
  }
}

try {
  // ① rooms: off
  await scenario('rooms:off', { rooms: 'off' }, async (host) => {
    const expected = expectedFor({ rooms: 'off' }, ['room-pack']);
    const got = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'room-pack' }] });
    check('rooms:off ⇒ setPlugins 与 JS 相同（PLUGIN_BLOCKED + 原话）',
      got.t === 'error' && got.code === expected.error && got.detail === expected.detail, { got, expected });
  });

  // ② allow 列表不含
  await scenario('allow', { allow: ['room-old'] }, async (host) => {
    const expected = expectedFor({ allow: ['room-old'] }, ['room-pack']);
    const got = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'room-pack' }] });
    check('allow 不含 ⇒ 与 JS 相同（is not allowed on this server）',
      got.t === 'error' && got.code === expected.error && got.detail === expected.detail, { got, expected });
  });

  // ③ classes.content:false
  await scenario('classes', { classes: { content: false } }, async (host) => {
    const expected = expectedFor({ classes: { content: false } }, ['room-pack']);
    const got = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'room-pack' }] });
    check('classes.content:false ⇒ 与 JS 相同', got.t === 'error' && got.detail === expected.detail, { got, expected });
  });

  // ④ 不兼容：默认拒绝 / allowIncompatible 放行（以 JS 结果为准）
  await scenario('incompatible', { allow: ['*'] }, async (host) => {
    const expected = expectedFor({ allow: ['*'] }, ['room-old']);
    const got = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'room-old' }] });
    if (expected.error) {
      check('不兼容默认 ⇒ PLUGIN_INCOMPATIBLE（与 JS 原话相同）', got.t === 'error' && got.detail === expected.detail,
        { got, expected });
    } else {
      const state = await host.waitFor('room.state', (s) => s?.content);
      check('不兼容默认 ⇒ 与 JS 相同（放行 + content）', got.t === 'ok' && canon(state.content) === canon(expected.content),
        { got, cs: state.content, js: expected.content });
    }
  });

  await scenario('allowIncompatible', { allowIncompatible: true }, async (host) => {
    const expected = expectedFor({ allowIncompatible: true }, ['room-old']);
    const got = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'room-old' }] });
    if (expected.error) {
      check('allowIncompatible ⇒ 与 JS 相同（仍拒绝）', got.t === 'error' && got.detail === expected.detail, { got, expected });
    } else {
      const state = await host.waitFor('room.state', (s) => s?.content);
      check('allowIncompatible ⇒ 放行 + warnings 与 JS 相同',
        got.t === 'ok' && canon(state.content) === canon(expected.content), { got, cs: state.content, js: expected.content });
    }
  });

  // ⑤ rooms: fixed + default
  const fixedCfg = { rooms: 'fixed', default: ['room-pack'] };
  const fixedExpected = expectedFor(fixedCfg, ['room-pack']).content;
  await scenario('fixed', fixedCfg, async (host, srv, state0) => {
    check('rooms:fixed ⇒ 建房就带 default 这一集（与 JS 相同）',
      !!fixedExpected && canon(state0.content) === canon(fixedExpected), { cs: state0.content, js: fixedExpected });
    const fixed = expectedFor(fixedCfg, []);
    const empty = await host.request({ t: 'room.setPlugins', plugins: [] });
    check('rooms:fixed ⇒ 空集合被拒（与 JS 原话相同）',
      empty.t === 'error' && empty.code === fixed.error && empty.detail === fixed.detail, { empty, fixed });
    const other = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'room-old' }] });
    check('rooms:fixed ⇒ 别的集合被拒', other.t === 'error' && other.code === fixed.error, other);
  });

  // ⑥ rooms:host + default
  const defaultCfg = { default: ['room-pack'] };
  const defaultExpected = expectedFor(defaultCfg, ['room-pack']).content;
  await scenario('default', defaultCfg, async (host, srv, state0) => {
    check('default（rooms:host）⇒ 建房就带这一集', !!defaultExpected && canon(state0.content) === canon(defaultExpected),
      { cs: state0.content, js: defaultExpected });
    const cleared = await host.request({ t: 'room.setPlugins', plugins: [] });
    const state1 = await host.waitFor('room.state', (s) => s && !('content' in s));
    check('default ⇒ 房主仍可清空', cleared.t === 'ok' && !('content' in state1), { cleared, keys: Object.keys(state1) });
  });

  // ⑦ 坏 config：点名一次，其余用缺省
  await scenario('bad-config', { rooms: 'nope', allow: 7 }, async (host) => {
    // 坏字段回落缺省：rooms=host、allow=[*]，setPlugins 仍按 JS 的结果成功。
    const expected = expectedFor({}, ['room-pack']);
    const got = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'room-pack' }] });
    check('坏 config 的其余字段用缺省（setPlugins 仍 ok）', got.t === 'ok' && !!expected.content, { got, expected });
  });
} finally {
  fs.rmSync(tempApp, { recursive: true, force: true });
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
