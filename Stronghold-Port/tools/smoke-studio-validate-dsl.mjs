// tools/smoke-studio-validate-dsl.mjs — DSL 校验：`POST /studio/api/validate-dsl`
// （`index.js api` + `authoring.js validate` + `shared/plugins/officialBounds.js rememberOfficialBounds`）。
//
//   node tools/smoke-studio-validate-dsl.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3350]
//
// 两份同样的临时 app（data 是同一个 junction）：原版 createStudio 跑 A、C# 跑 B，各自带钥匙；比较应答体与状态码。
// `{ draft }`（向导整份草稿的生成 + 暂存检查）还没移植，不在这里。
import { spawn } from 'node:child_process';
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
const appDir = path.resolve(argOf('--app') || path.join('..', 'Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64', 'app'));
const dll = path.resolve(argOf('--dll') || path.join('artifacts', 'Stronghold.Server', 'bin', 'Debug', 'net9.0', 'Stronghold.Server.dll'));
const port = Number(argOf('--port') || 3350);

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
    req.setTimeout(20000, () => req.destroy(new Error('timeout')));
    req.on('error', reject);
    if (body != null) req.write(body);
    req.end();
  });
}

function makeApp(root) {
  fs.rmSync(root, { recursive: true, force: true });
  fs.mkdirSync(root, { recursive: true });
  for (const name of ['public', 'data', 'packs']) {
    const target = path.join(appDir, name);
    if (fs.existsSync(target)) fs.symlinkSync(target, path.join(root, name), 'junction');
  }
  fs.mkdirSync(path.join(root, 'plugins'), { recursive: true });
}

const children = [];
try {
  const appJs = path.resolve('artifacts', 'studio-validate-dsl-js');
  const appCs = path.resolve('artifacts', 'studio-validate-dsl-cs');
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
  check('服务器起来（两把钥匙）', up && !!jsKey && !!csKey, { up, jsKey: !!jsKey, csKey: !!csKey, err: err.slice(-300) });

  const validate = async (label, bodyRaw, { key = 'ok' } = {}) => {
    const payload = Buffer.from(typeof bodyRaw === 'string' ? bodyRaw : JSON.stringify(bodyRaw));
    const jsHeaders = key === 'ok' ? { 'X-SP-Studio': jsKey } : key === 'wrong' ? { 'X-SP-Studio': 'nope' } : {};
    const csHeaders = key === 'ok' ? { 'X-SP-Studio': csKey } : key === 'wrong' ? { 'X-SP-Studio': 'nope' } : {};
    const a = await request({ port: jsPort, path: '/studio/api/validate-dsl' }, { method: 'POST', headers: jsHeaders, body: payload });
    const b = await request({ port: csPort, path: '/studio/api/validate-dsl' }, { method: 'POST', headers: csHeaders, body: payload });
    let at = -1;
    if (!a.body.equals(b.body)) {
      const n = Math.min(a.body.length, b.body.length);
      for (let i = 0; i < n; i++) if (a.body[i] !== b.body[i]) { at = i; break; }
      if (at < 0 && a.body.length !== b.body.length) at = n;
    }
    check(`${label}：${a.status} + 体逐字节相同`, a.status === b.status && a.body.equals(b.body),
      { status: [a.status, b.status], diff: at,
        js: at < 0 ? '' : a.body.subarray(Math.max(0, at - 200), at + 300).toString('utf8'),
        cs: at < 0 ? '' : b.body.subarray(Math.max(0, at - 200), at + 300).toString('utf8') });
  };

  const api = (p, body, key, portNo) => request({ port: portNo, path: p },
    { method: 'POST', headers: { 'X-SP-Studio': key }, body: Buffer.from(JSON.stringify(body)) });

  if (up && jsKey && csKey) {
    // 先建一份 numbers 插件：草稿的「已有文件夹 → 暂存副本检查」分支要用它。
    const pluginBody = { template: 'numbers', id: 'draft-num', name: '草稿校验', target: 'operator:char_102_texas' };
    const ca = await api('/studio/api/plugins', pluginBody, jsKey, jsPort);
    const cb = await api('/studio/api/plugins', pluginBody, csKey, csPort);
    check(`建插件（草稿用）：两边都 201`, ca.status === 201 && cb.status === 201, { js: ca.status, cs: cb.status });

    await validate('最小的规格（dsl:1）', { spec: { dsl: 1 } });
    await validate('没有 spec', {});
    await validate('spec 是数组', { spec: [1] });
    await validate('版本不对（dsl:2）', { spec: { dsl: 2 } });
    await validate('没有版本', { spec: {} });
    await validate('pluginId 不合法', { spec: { dsl: 1, pluginId: 'Bad ID!' } });
    await validate('budget 是 0', { spec: { dsl: 1, budget: 0 } });
    await validate('budget 不是整数', { spec: { dsl: 1, budget: 1.5 } });
    await validate('budget 超过上限', { spec: { dsl: 1, budget: 10000001 } });
    await validate('未知字段', { spec: { dsl: 1, wat: 1 } });
    await validate('原型键（__proto__）', '{"spec":{"dsl":1,"__proto__":{"x":1}}}');
    await validate('skills 不是对象', { spec: { dsl: 1, skills: [] } });
    await validate('talents 不是数组', { spec: { dsl: 1, talents: {} } });
    await validate('skill 是空的', { spec: { dsl: 1, skill: {} } });
    await validate('skill 里有未知动作', { spec: { dsl: 1, skill: { ops: [{ do: 'nope' }] } } });
    await validate('meta 不是对象', { spec: { dsl: 1, meta: 1 } });
    await validate('体不是 JSON', 'not json');
    await validate('体是数组', '[1,2]');
    await validate('钥匙不对（403）', { spec: { dsl: 1 } }, { key: 'wrong' });
    await validate('没有钥匙（404 页）', { spec: { dsl: 1 } }, { key: 'none' });

    // ---- `{ draft }`：向导整份草稿的生成 + 暂存检查 ------------------------------------------
    await validate('草稿：还没有这个文件夹（只生成）', { draft: {
      id: 'draft-new', template: 'numbers', target: 'operator:char_102_texas', options: {} } });
    await validate('草稿：没有 options', { draft: {
      id: 'draft-new', template: 'numbers', target: 'operator:char_102_texas' } });
    await validate('草稿：不认识的模板', { draft: { id: 'draft-new', template: 'tpl-nope', options: {} } });
    await validate('草稿：已有文件夹（暂存副本检查）', { draft: {
      id: 'draft-num', template: 'numbers', target: 'operator:char_102_texas',
      options: { edits: [{ key: '["chess","char_102_texas",["stats","maxHp"]]', value: 2000 }] } } });
    await validate('草稿：已有文件夹但不是这个模板', { draft: {
      id: 'draft-num', template: 'art', target: 'operator:char_102_texas', options: {} } });
    await validate('草稿：已有文件夹 + 过期 revision', { draft: {
      id: 'draft-num', template: 'numbers', target: 'operator:char_102_texas', options: {},
      revision: '0'.repeat(64) } });
    await validate('草稿：不认识的一格', { draft: {
      id: 'draft-num', template: 'numbers', target: 'operator:char_102_texas',
      options: { edits: [{ key: 'nope', value: 1 }] } } });
    await validate('草稿：presentation 模板只生成（theme）', { draft: {
      id: 'draft-theme', template: 'theme', options: {} } });
  }

  jsStudio.close();
  await new Promise((r) => jsServer.close(r));
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
