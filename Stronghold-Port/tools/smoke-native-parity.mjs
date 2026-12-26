// tools/smoke-native-parity.mjs — 同一份工坊脚本：JS 脚本 vs C# 原生 mod 的**逐字节**对拍。
//
//   node tools/smoke-native-parity.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll]
//
// 两边装同一个插件 `script-demo`（官方 `plugins/_template/script`）：
//   · JS 侧：`server/studio/trial` 在 trialChild 里真的执行 `sim/index.js`（sp:kits.register …）；
//   · C# 侧：`<app>/mods/script-demo` 里是逐条镜像的 C# 原生 mod（tools/native-mod-mirror）。
// 对同一个试玩请求（dummy / 5 秒 / 模板守御）比较两边的应答体：逐字节相同才算通过。
//
// 本机限制的绕法（只影响测试环境，判据仍是逐字节）：
//   · 脚本 setup 的探针墙钟默认 5 秒（`scriptPreflight.js`），这里把 `SP_SCRIPT_PROBE_MS` 放到 60 秒；
//   · 试玩自身 20 秒墙钟（`studio/trial.js`）在 JS 副本里放宽到 120 秒（server/ 复制一份再改这一个常量）。
import { spawn } from 'node:child_process';
import { createHash } from 'node:crypto';
import fs from 'node:fs';
import http from 'node:http';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const root = path.resolve(import.meta.dirname, '..');
const appDir = path.resolve(argOf('--app') || path.join('..', 'Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64', 'app'));
const dll = path.resolve(argOf('--dll')
  || path.join(root, 'artifacts', 'Stronghold.Server', 'bin', 'Debug', 'net9.0', 'Stronghold.Server.dll'));
const sha256 = (buf) => createHash('sha256').update(buf).digest('hex');
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
// 原版脚本 setup 的探针墙钟默认 5 秒（`scriptPreflight.js` 的 SP_SCRIPT_PROBE_MS，500–60000）：这台机器冷启动
// 超过它，基线本身就跑不出来。放宽到 60 秒只影响测试环境，判据仍是逐字节。
process.env.SP_SCRIPT_PROBE_MS = process.env.SP_SCRIPT_PROBE_MS || '60000';

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const diffAt = (a, b) => {
  if (a.equals(b)) return -1;
  const n = Math.min(a.length, b.length);
  for (let i = 0; i < n; i++) if (a[i] !== b[i]) return i;
  return n;
};
const showAt = (buf, at) => (at < 0 ? '' : buf.subarray(Math.max(0, at - 160), at + 240).toString('utf8'));

// ① 编译镜像 mod
const mirror = path.join(root, 'tools', 'native-mod-mirror');
const build = spawn('dotnet', ['build', path.join(mirror, 'NativeModMirror.csproj'), '-c', 'Debug'], { stdio: 'ignore' });
await new Promise((r) => build.on('exit', r));
const mirrorDll = path.join(root, 'artifacts', 'native-mod-mirror', 'bin', 'NativeModMirror.dll');
check('镜像 mod 编译产物存在', fs.existsSync(mirrorDll), { mirrorDll });

function makeApp(dir, { withMod, copyServer = false }) {
  fs.rmSync(dir, { recursive: true, force: true });
  fs.mkdirSync(dir, { recursive: true });
  for (const name of ['public', 'packs', 'server', 'shared', 'tools', 'node_modules']) {
    const target = path.join(appDir, name);
    if (!fs.existsSync(target)) continue;
    if (name === 'server' && copyServer) {
      // JS 基线要放宽试玩自己的 20 秒墙钟（`studio/trial.js` 的 TRIAL_LIMITS.timeoutMs）：这台机器上脚本冷启动
      // 偶发超过它。只改测试副本里这一个常量，引擎与脚本执行路径都是原版。
      fs.cpSync(target, path.join(dir, 'server'), { recursive: true });
      const tj = path.join(dir, 'server', 'studio', 'trial.js');
      fs.writeFileSync(tj, fs.readFileSync(tj, 'utf8').replace('timeoutMs: 20000', 'timeoutMs: 120000'));
    } else {
      fs.symlinkSync(target, path.join(dir, name), 'junction');
    }
  }
  // ESM 解析（`acorn` 等）要 app 根的清单与 node_modules。
  const pkg = path.join(appDir, 'package.json');
  if (fs.existsSync(pkg)) fs.copyFileSync(pkg, path.join(dir, 'package.json'));
  fs.cpSync(path.join(appDir, 'data'), path.join(dir, 'data'), { recursive: true });
  try { // factions 点名的缺失敌人：补占位（与 smoke-studio-trial 同一做法）。
    const enemiesFile = path.join(dir, 'data', 'enemies.json');
    const enemies = JSON.parse(fs.readFileSync(enemiesFile, 'utf8'));
    const factions = JSON.parse(fs.readFileSync(path.join(dir, 'data', 'factions.json'), 'utf8'));
    const stub = enemies.enemy_1000_gopro_2;
    for (const e of Object.values(factions.entries || {})) {
      for (const ref of [e.key, ...(e.N || []).map((x) => x.key), ...(e.E || []).map((x) => x.key)]) {
        if (!enemies[ref] && stub) enemies[ref] = { ...stub, key: ref, name: 'stub enemy' };
      }
    }
    fs.writeFileSync(enemiesFile, JSON.stringify(enemies));
  } catch { /* 不是这个形状就不补 */ }
  fs.mkdirSync(path.join(dir, 'plugins'), { recursive: true });
  const plug = path.join(dir, 'plugins', 'script-demo');
  fs.cpSync(path.join(appDir, 'plugins', '_template', 'script'), plug, { recursive: true });
  // 锁覆盖插件目录里每个文件；config.json 的 pin = 锁文件哈希。
  const files = {};
  (function walk(d, rel = '') {
    for (const e of fs.readdirSync(d, { withFileTypes: true })) {
      const abs = path.join(d, e.name);
      const r = rel ? rel + '/' + e.name : e.name;
      if (e.isDirectory()) walk(abs, r);
      else if (r !== 'plugin.lock.json') {
        const b = fs.readFileSync(abs);
        files[r] = { bytes: b.length, sha256: sha256(b) };
      }
    }
  })(plug);
  const manifest = JSON.parse(fs.readFileSync(path.join(plug, 'plugin.json'), 'utf8'));
  const lockPath = path.join(plug, 'plugin.lock.json');
  fs.writeFileSync(lockPath, JSON.stringify({ lock: 1, id: manifest.id, version: manifest.version, files }, null, 2));
  fs.writeFileSync(path.join(dir, 'plugins', 'config.json'),
    JSON.stringify({ trusted: { 'script-demo': sha256(fs.readFileSync(lockPath)) } }, null, 2));
  if (withMod) {
    const mod = path.join(dir, 'mods', 'script-demo');
    fs.mkdirSync(mod, { recursive: true });
    fs.copyFileSync(mirrorDll, path.join(mod, 'NativeModMirror.dll'));
    fs.writeFileSync(path.join(mod, 'mod.json'),
      JSON.stringify({ entry: 'NativeModMirror.dll', permissions: ['sim.code'] }, null, 2));
    fs.writeFileSync(path.join(mod, 'mod.lock.json'), JSON.stringify({ lock: 1, id: 'script-demo',
      files: { 'NativeModMirror.dll': { bytes: fs.statSync(mirrorDll).size, sha256: sha256(fs.readFileSync(mirrorDll)) } } }, null, 2));
  }
  return { plug, configPin: fs.readFileSync(lockPath).length };
}

const appJs = path.join(root, 'artifacts', 'native-parity-js');
const appCs = path.join(root, 'artifacts', 'native-parity-cs');
makeApp(appJs, { withMod: false, copyServer: true });
makeApp(appCs, { withMod: true });

// ② JS 侧（原版 studio 在本进程；server/ 用的是上面那份已放宽墙钟的副本）
const jsPort = 3491, csPort = 3492;
const { createPluginRegistry } = await import(pathToFileURL(path.join(appJs, 'server', 'plugins', 'registry.js')).href);
const { createStudio } = await import(pathToFileURL(path.join(appJs, 'server', 'studio', 'index.js')).href);
const registryJs = createPluginRegistry({
  publicDir: path.join(appJs, 'public'), dataDir: path.join(appJs, 'data'),
  packsDir: path.join(appJs, 'packs'), pluginsDir: path.join(appJs, 'plugins'),
}, { log: { info() {}, warn() {} }, scriptHost: '127.0.0.1', scriptMode: 'trusted' });
const jsStudio = createStudio({
  publicDir: path.join(appJs, 'public'), pluginsDir: path.join(appJs, 'plugins'),
  dataDir: path.join(appJs, 'data'), registry: registryJs, mode: 'lan',
  log: { info() {}, warn() {}, error() {} },
});
const jsServer = http.createServer((req, res) => {
  const i = req.url.indexOf('?');
  const raw = i >= 0 ? req.url.slice(0, i) : req.url;
  const q = i >= 0 ? req.url.slice(i + 1) : '';
  jsStudio.handle(req, res, raw, q).catch(() => res.destroy());
});
await new Promise((r) => jsServer.listen(jsPort, '127.0.0.1', r));
const jsKey = jsStudio.key;

// ③ C# 侧
const logFile = path.join(root, 'artifacts', 'native-parity-cs.log');
const logFd = fs.openSync(logFile, 'w');
const child = spawn('dotnet', [dll, '--app', appCs, '--host', '127.0.0.1', '--port', String(csPort)],
  { env: { ...process.env, SP_PLUGIN_SCRIPTS: 'trusted', SP_STATE_DIR: path.join(appCs, 'state') },
    stdio: ['ignore', logFd, logFd] });
let up = false;
for (let i = 0; i < 120 && !up; i++) {
  await sleep(300);
  try { up = (await fetch(`http://127.0.0.1:${csPort}/healthz`)).ok; } catch { up = false; }
}
check('两边都起来', !!jsKey && up, { jsKey: !!jsKey, up });

const post = (port, p, body, key) => new Promise((resolve, reject) => {
  const req = http.request({ host: '127.0.0.1', port, method: 'POST', path: p,
    headers: { 'X-SP-Studio': key, 'Content-Type': 'application/json' } }, (res) => {
      const chunks = [];
      res.on('data', (d) => chunks.push(d));
      res.on('end', () => resolve({ status: res.statusCode, body: Buffer.concat(chunks) }));
    });
  req.setTimeout(180000, () => req.destroy(new Error('timeout')));
  req.on('error', reject);
  req.end(JSON.stringify(body));
});

const trialBody = { id: 'script-demo', scenario: 'dummy', seconds: 5, operator: 'char_x_script_demo_guard' };
// 原版试玩的脚本 setup 有 5 秒墙钟、HTTP 有 20 秒墙钟：忙机器上会偶发超时，重试几次（判据仍是逐字节）。
let js = await post(jsPort, '/studio/api/trial', trialBody, jsKey);
for (let i = 0; i < 2 && js.status === 200 && /exceeded 5000 ms|PLUGIN_STUDIO_TRIAL_TIMEOUT/.test(js.body.toString('utf8')); i++) {
  js = await post(jsPort, '/studio/api/trial', trialBody, jsKey);
}
if (js.status === 504) js = await post(jsPort, '/studio/api/trial', trialBody, jsKey);
const cs = await post(csPort, '/studio/api/trial', trialBody, jsKey ? fs.readFileSync(path.join(appCs, 'plugins', '.studio-key'), 'utf8').trim() : '');

const at = diffAt(js.body, cs.body);
check(`JS 脚本 vs C# 原生 mod：${js.status} + 体逐字节相同`, js.status === cs.status && at < 0,
  { status: [js.status, cs.status], at, js: showAt(js.body, at), cs: showAt(cs.body, at) });

try { child.kill('SIGKILL'); } catch { /* 已退出 */ }
jsServer.close();

const pass = results.filter((r) => r.ok).length;
console.log(`\n${pass}/${results.length} 通过`);
process.exit(pass === results.length ? 0 : 1);
