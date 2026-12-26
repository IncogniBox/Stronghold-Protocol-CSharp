// tools/smoke-scripts.mjs — script / trusted 类的读取与服主信任闸门（`trusted.js` 的 readScripts / applyTrust）。
//
//   node tools/smoke-scripts.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll]
//
// 期望值来自原版 `createPluginRegistry(dirs, { scriptHost, scriptMode })` 对**同一个合成 app** 的结果。
// 四个场景（每个一台服务器）：
//   A. 未设置 `SP_PLUGIN_SCRIPTS`：脚本 / 受信任类全部 `disabled {code: PLUGIN_SCRIPTS_DISABLED}`；
//      坏入口的跳过行与 JS `report().skipped` 逐字相同；`/plugins/index.json` 与 JS `pluginIndex` 逐字段相同。
//   B. `=sandbox`：锁有效的 script 类 `loaded`（execution `sandbox`、sandboxable、hash = 锁哈希），没锁的是
//      `PLUGIN_TRUST_PIN`，trusted 类仍是 DISABLED；`room.setPlugins` 选它 ⇒ `PLUGIN_BLOCKED`（没有 C# 原生 mod）。
//   C. `=trusted`：`plugins/config.json trusted` 钉住锁哈希 —— script-good 加载（execution `trusted`），
//      trusted-pinned 的 pin 写错 ⇒ `PLUGIN_TRUST_PIN`。
//   D. `=trusted` + 监听 `0.0.0.0`：公网监听一律 `PLUGIN_TRUST_PUBLIC`（先于 pin 判定）。
import { spawn } from 'node:child_process';
import { createHash } from 'node:crypto';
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
const port = Number(argOf('--port') || 3231);
const tempApp = path.resolve('artifacts', 'scripts-app');

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const canon = (v) => (v === null || typeof v !== 'object' ? JSON.stringify(v)
  : Array.isArray(v) ? `[${v.map(canon).join(',')}]`
    : `{${Object.keys(v).sort().map((k) => `${JSON.stringify(k)}:${canon(v[k])}`).join(',')}}`);
const sha = (b) => createHash('sha256').update(b).digest('hex');

// ---- 合成 app ----
fs.rmSync(tempApp, { recursive: true, force: true });
fs.cpSync(path.resolve('artifacts', 'gates-app'), tempApp, { recursive: true });
fs.rmSync(path.join(tempApp, 'workshop'), { recursive: true, force: true });
const dataDir = path.join(tempApp, 'data');
fs.rmSync(dataDir, { recursive: true, force: true });
fs.mkdirSync(dataDir, { recursive: true });
const emptyData = {
  config: { modes: {}, economy: {}, unite: { templates: {} } },
  chess: {}, bonds: {}, garrisons: {}, items: { item_test: { id: 'item_test', effectId: 'effect_test' } },
  bands: {}, effects: { effect_test: { effectId: 'effect_test' } },
  choices: { cards: { bounty: [] }, pools: {} },
  enemies: {}, factions: { entries: {} }, waves: {}, stages: {}, bosses: {}, tokens: {},
  backups: { units: {}, tokens: {}, diy: { slots: {}, operators: {}, ownedPool: [] } },
  assets: { version: 1, groups: {} },
};
for (const [name, doc] of Object.entries(emptyData))
  fs.writeFileSync(path.join(dataDir, name + '.json'), JSON.stringify(doc));

const pluginsDir = path.join(tempApp, 'plugins');
fs.rmSync(pluginsDir, { recursive: true, force: true });
fs.mkdirSync(pluginsDir, { recursive: true });

const writePlugin = (id, manifest, files) => {
  const dir = path.join(pluginsDir, id);
  fs.mkdirSync(dir, { recursive: true });
  for (const [rel, text] of Object.entries(files)) {
    const abs = path.join(dir, ...rel.split('/'));
    fs.mkdirSync(path.dirname(abs), { recursive: true });
    fs.writeFileSync(abs, text);
  }
  fs.writeFileSync(path.join(dir, 'plugin.json'), JSON.stringify(manifest));
  return dir;
};
const lockDir = (dir) => {
  const manifest = JSON.parse(fs.readFileSync(path.join(dir, 'plugin.json'), 'utf8'));
  const files = {};
  const walk = (d, rel) => {
    for (const e of fs.readdirSync(d, { withFileTypes: true })) {
      const r = rel ? `${rel}/${e.name}` : e.name;
      if (e.isDirectory()) { walk(path.join(d, e.name), r); continue; }
      if (r === 'plugin.lock.json') continue;
      const b = fs.readFileSync(path.join(d, e.name));
      files[r] = { sha256: sha(b), bytes: b.length };
    }
  };
  walk(dir, '');
  fs.writeFileSync(path.join(dir, 'plugin.lock.json'),
    JSON.stringify({ lock: 1, id: manifest.id, version: manifest.version, files }));
  return sha(fs.readFileSync(path.join(dir, 'plugin.lock.json')));
};

const GOOD_SRC = "import { register } from 'sp:sdk@1';\nexport function setup(sp) { sp.register({ key: 'probe' }); }\nvoid register;\n";
const BAD_SRC = 'eval("1");\n';

const good = writePlugin('script-good', {
  manifest: 2, id: 'script-good', class: 'script', name: 'Script Good', englishName: 'Script Good',
  version: '1.0.0', app: '>=0.3.0', api: 2, scope: ['room'], permissions: ['sim.code'], entry: { sim: 'sim.js' },
}, { 'sim.js': GOOD_SRC });
const goodLock = lockDir(good);

writePlugin('script-bad', {
  manifest: 2, id: 'script-bad', class: 'script', name: 'Script Bad', englishName: 'Script Bad',
  version: '1.0.0', app: '>=0.3.0', api: 2, scope: ['room'], permissions: ['sim.code'], entry: { sim: 'sim.js' },
}, { 'sim.js': BAD_SRC });

writePlugin('script-nolock', {
  manifest: 2, id: 'script-nolock', class: 'script', name: 'Script No Lock', englishName: 'Script No Lock',
  version: '1.0.0', app: '>=0.3.0', api: 2, scope: ['room'], permissions: ['sim.code'], entry: { sim: 'sim.js' },
}, { 'sim.js': GOOD_SRC });

const trusted = writePlugin('trusted-pinned', {
  manifest: 2, id: 'trusted-pinned', class: 'trusted', name: 'Trusted Pinned', englishName: 'Trusted Pinned',
  version: '1.0.0', app: '>=0.3.0', api: 2, scope: ['server'], permissions: ['trusted.server'],
  entry: { server: 'server.js' },
}, { 'server.js': GOOD_SRC });
const trustedLock = lockDir(trusted);

// C / D 的 pin：script-good 对，trusted-pinned 故意写错（C 里看 PIN，D 里公网闸门先于 pin）。
fs.writeFileSync(path.join(pluginsDir, 'config.json'), JSON.stringify({
  trusted: { 'script-good': goodLock, 'trusted-pinned': '0'.repeat(64) },
}));

// ---- 原版期望值 ----
const { createPluginRegistry } = await import(pathToFileURL(path.join(tempApp, 'server', 'plugins', 'registry.js')).href);
const { computeVanillaContent } = await import(pathToFileURL(path.join(tempApp, 'server', 'plugins', 'identity.js')).href);
const { DATA_SHIM_JS } = await import(pathToFileURL(path.join(tempApp, 'server', 'http', 'static.js')).href);
const content = computeVanillaContent({
  simDir: path.join(tempApp, 'server', 'sim'), sharedDir: path.join(tempApp, 'shared'),
  dataDir: path.join(tempApp, 'data'), shim: DATA_SHIM_JS, log: { warn() {} },
});
const REFUSAL_TEXT = {
  PLUGIN_SCRIPTS_DISABLED: '服主没有启用脚本插件',
  PLUGIN_TRUST_PUBLIC: '公网监听默认禁止受信任插件',
  PLUGIN_TRUST_PIN: '插件锁文件无效、文件已改变或受信任哈希不符',
};
const jsScan = (scriptHost, scriptMode) => {
  const registry = createPluginRegistry({
    publicDir: path.join(tempApp, 'public'), dataDir: path.join(tempApp, 'data'),
    packsDir: path.join(tempApp, 'packs'), pluginsDir: path.join(tempApp, 'plugins'),
  }, { scriptHost, scriptMode, log: { info() {}, warn() {}, error() {} } });
  registry.refresh(true);
  const scripts = registry.plugins().filter((p) => p.class === 'script' || p.class === 'trusted');
  const line = scripts.length
    ? '[plugins] scripts: ' + scripts.map((p) => `${p.id}: ${p.disabled ? REFUSAL_TEXT[p.disabled.code] : 'loaded'}`).join('; ')
    : null;
  return {
    registry, scriptsLine: line, skipped: registry.report().skipped,
    index: registry.pluginIndex({ vanilla: content.cs }),
    unofficial: registry.plugins().filter((p) => p.class !== 'lang').length,
  };
};

// ---- 服务器 ----
function startServer(p, { host = '127.0.0.1', scripts = null } = {}) {
  const env = { ...process.env };
  if (scripts == null) delete env.SP_PLUGIN_SCRIPTS; else env.SP_PLUGIN_SCRIPTS = scripts;
  const child = spawn('dotnet', [dll, '--app', tempApp, '--host', host, '--port', String(p)], { stdio: ['ignore', 'pipe', 'pipe'], env });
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

const allLog = (srv) => srv.logs.out + srv.logs.err;

// 一台服务器一张断言表：`/plugins/index.json`、`[plugins] scripts:` 行、跳过行、`/healthz.content.plugins`。
async function runScenario(name, { host = '127.0.0.1', scripts = null }, p) {
  const js = jsScan(host, scripts);
  const srv = startServer(p, { host, scripts });
  try {
    check(`${name}: 服务器起来`, await waitUp(p), srv.logs.err.slice(-600));
    const log = allLog(srv);
    check(`${name}: [plugins] scripts 行与 JS 逐字相同`,
      js.scriptsLine != null && log.split(/\r?\n/).includes(js.scriptsLine),
      { want: js.scriptsLine, got: log.split(/\r?\n/).filter((l) => l.startsWith('[plugins] scripts')) });
    const index = await (await fetch(`http://127.0.0.1:${p}/plugins/index.json`, { cache: 'no-store' })).json();
    check(`${name}: /plugins/index.json 与 JS pluginIndex 逐字段相同`, canon(index) === canon(js.index),
      { got: index.plugins?.map((x) => [x.id, x.status, x.disabled, x.execution, x.sandboxable]), js: js.index.plugins?.map((x) => [x.id, x.status, x.disabled, x.execution, x.sandboxable]) });
    for (const skip of js.skipped) {
      const line = `[plugins] ${skip.where} skipped: ${skip.problems.join('; ')}`;
      check(`${name}: 跳过行与 JS 相同（${skip.where}）`, log.includes(line), { expect: line });
    }
    const health = await (await fetch(`http://127.0.0.1:${p}/healthz`, { cache: 'no-store' })).json();
    check(`${name}: /healthz.content.plugins = JS 非官方计数`,
      health.content?.plugins === js.unofficial, { got: health.content, js: js.unofficial });
    return { srv, js };
  } catch (e) {
    await srv.stop();
    throw e;
  }
}

try {
  check('合成 app 的 JS 期望值就绪',
    fs.existsSync(path.join(tempApp, 'server', 'plugins', 'trusted.js')) && goodLock !== trustedLock);

  const a = await runScenario('A(未启用)', {}, port);
  await a.srv.stop();

  const b = await runScenario('B(sandbox)', { scripts: 'sandbox' }, port + 1);
  if (await waitUp(port + 1)) {
    const host = await Client.connect(port + 1, 'ScriptHost');
    const created = await host.request({ t: 'room.create', mode: 'solo', difficulty: 'NORMAL' });
    const state = await host.waitFor('room.state', (s) => s.code);
    check('B: 建房 ok', created.t === 'ok', created);
    const res = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'script-good' }] });
    check('B: 房间选脚本插件 ⇒ PLUGIN_BLOCKED（没有 C# 原生 mod）',
  res.t === 'error' && res.code === 'PLUGIN_BLOCKED' && /no C# native mod/.test(res.detail || ''),
      { res, code: state?.code });
    host.close();
  }
  await b.srv.stop();

  const c = await runScenario('C(trusted+pin)', { scripts: 'trusted' }, port + 2);
  await c.srv.stop();

  const d = await runScenario('D(公网监听)', { host: '0.0.0.0', scripts: 'trusted' }, port + 3);
  await d.srv.stop();
} finally {
  fs.rmSync(tempApp, { recursive: true, force: true });
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
