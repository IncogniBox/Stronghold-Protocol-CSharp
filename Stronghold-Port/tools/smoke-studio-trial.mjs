// tools/smoke-studio-trial.mjs — 作者试玩：`POST /studio/api/trial`
// （`server/studio/trial.js` + `trialChild.js` + `trialRunner.js` + `trialScenario.js`）。
//
//   node tools/smoke-studio-trial.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3394]
//
// 两份同样的临时 app（各自钥匙、各自 data 副本并补占位敌人）：原版 createStudio 跑 A、C# 跑 B。
// 两边先用 `POST /studio/api/plugins` 建同一份 `numbers` 插件，再对同一个 body 调试玩：
//   ① 应答体逐字节相同（vanilla / plugin 两场真实 Battle 的快照、事件、结果）；
//   ② dummy / duel / wave 三种场景；
//   ③ 非法请求（坏 id / 坏场景 / 坏秒数 / 不认识的目标）的错误体逐字节相同。
import { fork, spawn } from 'node:child_process';
import fs from 'node:fs';
import http from 'node:http';
import os from 'node:os';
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
const port = Number(argOf('--port') || 3394);
// `--only <子串>`：只跑名字里含这个子串的用例（迭代单条演练时省掉原版 Node 子进程的冷启动）。
const only = argOf('--only');

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

function request(target, { method = 'GET', headers = {}, body = null } = {}) {
  return new Promise((resolve, reject) => {
    const req = http.request({ host: '127.0.0.1', port: target.port, method, path: target.path,
      headers: { 'Accept-Encoding': 'identity', ...headers } }, (res) => {
      const chunks = [];
      res.on('data', (d) => chunks.push(d));
      res.on('end', () => resolve({ status: res.statusCode, headers: res.headers, body: Buffer.concat(chunks) }));
    });
    req.setTimeout(120000, () => req.destroy(new Error('timeout')));
    req.on('error', reject);
    if (body != null) req.write(body);
    req.end();
  });
}

function makeApp(root) {
  fs.rmSync(root, { recursive: true, force: true });
  fs.mkdirSync(root, { recursive: true });
  // `server` / `shared` / `tools` 也要并进来：内容集的 `sim` 摘要读的就是这些源码文件（原版 computeVanillaContent）。
  for (const name of ['public', 'packs', 'server', 'shared', 'tools']) {
    const target = path.join(appDir, name);
    if (fs.existsSync(target)) fs.symlinkSync(target, path.join(root, name), 'junction');
  }
  fs.cpSync(path.join(appDir, 'data'), path.join(root, 'data'), { recursive: true });
  // 发行包 factions 点名了缺失的敌人（原版同样报 PLUGIN_DATA_REFERENCE）：补同形状占位敌人，只为让成功分支跑起来。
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

const diffAt = (a, b) => {
  if (a.equals(b)) return -1;
  const n = Math.min(a.length, b.length);
  for (let i = 0; i < n; i++) if (a[i] !== b[i]) return i;
  return n;
};
const showAt = (buf, at, back = 240, fwd = 340) =>
  at < 0 ? '' : buf.subarray(Math.max(0, at - back), at + fwd).toString('utf8');

const children = [];
try {
  const appJs = path.resolve('artifacts', 'studio-trial-js');
  const appCs = path.resolve('artifacts', 'studio-trial-cs');
  makeApp(appJs);
  makeApp(appCs);

  const { createPluginRegistry } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'registry.js')).href);
  const { createStudio } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'index.js')).href);
  const registryJs = createPluginRegistry({
    publicDir: path.join(appJs, 'public'), dataDir: path.join(appJs, 'data'),
    packsDir: path.join(appJs, 'packs'), pluginsDir: path.join(appJs, 'plugins'),
  }, { log: { info() {}, warn() {} } });
  const jsStudio = createStudio({
    publicDir: path.join(appJs, 'public'), pluginsDir: path.join(appJs, 'plugins'),
    dataDir: path.join(appJs, 'data'), registry: registryJs, mode: 'lan',
    log: { info() {}, warn() {}, error() {} },
  });
  const jsPort = port;
  const jsServer = http.createServer((req, res) => {
    const i = req.url.indexOf('?');
    const raw = i >= 0 ? req.url.slice(0, i) : req.url;
    const q = i >= 0 ? req.url.slice(i + 1) : '';
    jsStudio.handle(req, res, raw, q).catch(() => res.destroy());
  });
  await new Promise((r) => jsServer.listen(jsPort, '127.0.0.1', r));
  const jsKey = jsStudio.key;

  const csPort = port + 1;
  const child = spawn('dotnet', [dll, '--app', appCs, '--host', '127.0.0.1', '--port', String(csPort)],
    { stdio: ['ignore', 'pipe', 'pipe'] });
  children.push(child);
  let err = '';
  child.stderr.on('data', (d) => { err += String(d); });
  let up = false;
  for (let i = 0; i < 160 && !up; i++) {
    await sleep(400);
    try { up = (await fetch(`http://127.0.0.1:${csPort}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
  }
  const csKeyFile = path.join(appCs, 'plugins', '.studio-key');
  for (let i = 0; i < 40 && !fs.existsSync(csKeyFile); i++) await sleep(100);
  const csKey = fs.existsSync(csKeyFile) ? fs.readFileSync(csKeyFile, 'utf8').trim() : '';
  check('服务器起来（两把钥匙）', up && !!jsKey && !!csKey, { up, jsKey: !!jsKey, csKey: !!csKey, err: err.slice(-400) });

  const post = async (p, body, key, portNo) => request({ port: portNo, path: p },
    { method: 'POST', headers: { 'X-SP-Studio': key }, body: Buffer.from(JSON.stringify(body)) });

  if (up && jsKey && csKey) {
    // 同一份 numbers 插件（默认编辑第一格 → 值不变，vanilla 与 mod 的战斗应当相同）。
    const pluginBody = { template: 'numbers', id: 'trial-numbers', name: '试玩数值', target: 'operator:char_102_texas' };
    const ca = await post('/studio/api/plugins', pluginBody, jsKey, jsPort);
    const cb = await post('/studio/api/plugins', pluginBody, csKey, csPort);
    check('建插件：两边都 201', ca.status === 201 && cb.status === 201, { js: ca.status, cs: cb.status });

    // fx 模板：生成的 assets.fx 翻页书会进试玩的 fxAssets / renderRecords。
    const fxBody = { template: 'fx', id: 'trial-fx', name: '特效试玩', target: 'operator:char_102_texas' };
    const fa = await post('/studio/api/plugins', fxBody, jsKey, jsPort);
    const fb = await post('/studio/api/plugins', fxBody, csKey, csPort);
    check('建 fx 插件：两边都 201', fa.status === 201 && fb.status === 201, { js: fa.status, cs: fb.status });

    // 玩法模板：演练（bond / trait / item / rules）。
    for (const body of [
      { template: 'bond', id: 'trial-bond', name: '盟约试玩' },
      { template: 'trait', id: 'trial-trait', name: '特性试玩', target: 'operator:char_102_texas' },
      { template: 'item', id: 'trial-item', name: '道具试玩', target: 'item:trap_1041_acarm041' },
      { template: 'rules', id: 'trial-rules', name: '规则试玩' },
    ]) {
      const a = await post('/studio/api/plugins', body, jsKey, jsPort);
      const b = await post('/studio/api/plugins', body, csKey, csPort);
      check(`建 ${body.template} 插件：两边都 201`, a.status === 201 && b.status === 201, { js: a.status, cs: b.status });
    }

    // 原版每次比较都 fork 两个 Node 子进程；本机冷启动稳定在 15–16 秒，离它写死的 20 秒上限很近，
    // 机器一忙就 504。计时器不是语义：重试 HTTP 两次，仍 504 就**直接调用原版的 trialChild.js**
    //（同一个子进程、同一份 registry/contentDirs/allowedScripts），拿到它本该回给 HTTP 的那条消息。
    // 这不改变被测的原版代码，只绕开它的 20 秒墙钟；C# 侧仍然是走完整 HTTP 路由的。
    const directTrial = (body) => new Promise((resolve, reject) => {
      const temporary = body.draft ? fs.mkdtempSync(path.join(os.tmpdir(), 'sp-studio-trial-smoke-')) : null;
      const allowedScripts = registryJs.plugins()
        .filter((p) => p.status === 'loaded' && p.script)
        .map((p) => ({ id: p.id, hash: p.script.lockHash, execution: p.script.execution }));
      const child = fork(path.join(appDir, 'server', 'studio', 'trialChild.js'), [], {
        execArgv: ['--max-old-space-size=512'], serialization: 'json',
        stdio: ['ignore', 'ignore', 'ignore', 'ipc'],
      });
      const timer = setTimeout(() => { try { child.kill('SIGKILL'); } catch { /* 已退出 */ } reject(new Error('direct trial timed out')); }, 120000);
      child.once('message', (message) => { clearTimeout(timer); resolve(message); });
      child.once('error', (e) => { clearTimeout(timer); reject(e); });
      child.once('exit', () => { clearTimeout(timer); reject(new Error('direct trial exited')); });
      child.send({ dirs: registryJs.contentDirs, request: body, allowedScripts, temporary, heapMb: 512 });
    });

    const jsTrial = async (body) => {
      for (let i = 0; i < 2; i++) {
        const r = await post('/studio/api/trial', body, jsKey, jsPort);
        if (r.status !== 504) return r;
      }
      const message = await directTrial(body);
      return { status: 200, body: Buffer.from(JSON.stringify(message)) };
    };

    const trial = async (label, body, { expectOk = true, exact = true, httpStatus = 200 } = {}) => {
      if (only && !label.includes(only)) return null;
      const a = await jsTrial(body);
      const b = await post('/studio/api/trial', body, csKey, csPort);
      const at = diffAt(a.body, b.body);
      const parsed = (() => { try { return JSON.parse(b.body.toString('utf8')); } catch { return null; } })();
      const same = a.status === b.status && at < 0;
      check(`${label}：${a.status} + 体逐字节相同`, same,
        { status: [a.status, b.status], diff: at, js: showAt(a.body, at), cs: showAt(b.body, at) });
      // C# 侧内部异常只在 stderr 里；逐字节对不上时把它带出来，省一次手动复现。
      if (!same && err.trim()) console.log('  cs stderr:\n' + err.trim().split('\n').slice(-24).join('\n'));
      check(`${label}：状态与 ok 一致`,
        a.status === httpStatus
          && (httpStatus >= 400 ? typeof parsed?.error === 'string' : parsed?.ok === expectOk),
        { status: a.status, ok: parsed?.ok, error: parsed?.error });
      if (expectOk && exact && parsed?.ok) {
        check(`${label}：两场都有 frames / events / comparison`,
          Array.isArray(parsed.vanilla?.frames) && parsed.vanilla.frames.length > 0
            && Array.isArray(parsed.plugin?.frames) && parsed.plugin.frames.length > 0
            && typeof parsed.comparison?.damage === 'number',
          { vanilla: parsed.vanilla?.frames?.length, plugin: parsed.plugin?.frames?.length, comparison: parsed.comparison });
      }
      return parsed;
    };

    // 原版每次比较都 fork 一个新进程；第一次冷启动在本机会超过 20 秒上限。先烤一次（结果不比）。
    if (!only) await post('/studio/api/trial', { id: 'trial-numbers', scenario: 'dummy', seconds: 1 }, jsKey, jsPort);

    await trial('dummy 4 秒', { id: 'trial-numbers', scenario: 'dummy', seconds: 4, operator: 'char_102_texas' });
    await trial('duel 3 秒', { id: 'trial-numbers', scenario: 'duel', seconds: 3, operator: 'char_102_texas' });
    await trial('wave 3 秒', { id: 'trial-numbers', scenario: 'wave', seconds: 3, wave: 'act1autochess_01' });
    // golden 语料（tools/golden.mjs 的 scenariosOf）：生成对拍见 reference/parity/golden.dump.json（267 项）；
    // 这里各跑一整场，钉住 场景 → spec → Battle 的整链路（roster / 首领场地 / 自选编队）。
    // bonds / standins 两族的场景与 spec 也已逐字节相同，但整场战斗仍暴露出既有的引擎漂移（另案修），
    // 所以先不进本套件的判据。
    await trial('golden roster-001', { id: 'trial-numbers', scenario: 'golden:roster:roster-001' }, { exact: false });
    await trial('golden boss-boss_1-pair', { id: 'trial-numbers', scenario: 'golden:fields:boss-boss_1-pair' }, { exact: false });
    await trial('golden diy-001', { id: 'trial-numbers', scenario: 'golden:diy:diy-001' }, { exact: false });
    await trial('golden bond-visiShip-high', { id: 'trial-numbers', scenario: 'golden:bonds:bond-visiShip-high' }, { exact: false });
    await trial('golden standin-01', { id: 'trial-numbers', scenario: 'golden:standins:standin-01' }, { exact: false });
    await trial('草稿（向导生成物）dummy 3 秒', { id: 'trial-numbers', scenario: 'dummy', seconds: 3,
      draft: { template: 'numbers', target: 'operator:char_102_texas', options: {} } });
    const fxTrial = await trial('fx 插件：fxAssets / renderRecords', { id: 'trial-fx', scenario: 'dummy', seconds: 2 },
      { exact: false });
    if (!only || 'fx 插件'.includes(only))
      check('fx 插件：plugin 带 fxAssets / renderRecords',
        !!fxTrial?.plugin?.fxAssets?.['trial-fx'] && !!fxTrial?.plugin?.renderRecords?.chess,
        { fxAssets: Object.keys(fxTrial?.plugin?.fxAssets || {}), render: Object.keys(fxTrial?.plugin?.renderRecords || {}) });

    await trial('bond 演练', { id: 'trial-bond', scenario: 'dummy', seconds: 2 });
    await trial('trait 演练', { id: 'trial-trait', scenario: 'dummy', seconds: 2 });
    await trial('item 演练', { id: 'trial-item', scenario: 'dummy', seconds: 2 });
    await trial('rules 演练', { id: 'trial-rules', scenario: 'dummy', seconds: 2 });
    await trial('草稿：不允许的模板', { id: 'trial-numbers', scenario: 'dummy', draft: { template: 'ui' } }, { expectOk: false });
    await trial('坏场景', { id: 'trial-numbers', scenario: 'nope' }, { expectOk: false });
    await trial('坏秒数', { id: 'trial-numbers', scenario: 'dummy', seconds: 0 }, { expectOk: false });
    await trial('不认识的目标', { id: 'trial-numbers', scenario: 'dummy', operator: 'nope' }, { expectOk: false });
    await trial('坏 id（HTTP 400）', { id: 'Bad_ID', scenario: 'dummy' }, { expectOk: false, httpStatus: 400 });
  }
} finally {
  try { children.forEach((c) => c.kill()); } catch { /* 已退出 */ }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
