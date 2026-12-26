// tools/smoke-studio-write.mjs — 工坊的写路由（第一批）：`PUT /studio/api/plugins/<id>/manifest` 与
// `DELETE /studio/api/plugins/<id>/files/<path>`（`index.js` 的 mayChange / manifest / files 分支 + `files.js` 的
// write / remove）。
//
//   node tools/smoke-studio-write.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3340]
//
// 两份同样的临时 app（public/data/packs 是 junction，plugins/ 各自一份）：原版 createStudio 跑 A，C# 跑 B。
// 每个请求带各自的钥匙，比较状态 / 体，并在操作后比较两边的文件树（rel → sha256）。
import { spawn } from 'node:child_process';
import crypto from 'node:crypto';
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
const port = Number(argOf('--port') || 3340);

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

const sha = (b) => crypto.createHash('sha256').update(b).digest('hex');
const tree = (dir) => {
  const out = {};
  const walk = (d, prefix) => {
    for (const n of fs.readdirSync(d).sort()) {
      if (n.startsWith('.')) continue;
      const abs = path.join(d, n);
      const rel = prefix + n;
      const st = fs.lstatSync(abs);
      if (st.isDirectory()) walk(abs, rel + '/');
      else if (st.isFile()) out[rel] = sha(fs.readFileSync(abs));
    }
  };
  walk(dir, '');
  return out;
};

function makeApp(root) {
  fs.rmSync(root, { recursive: true, force: true });
  fs.mkdirSync(root, { recursive: true });
  for (const name of ['public', 'data', 'packs']) {
    const target = path.join(appDir, name);
    if (fs.existsSync(target)) fs.symlinkSync(target, path.join(root, name), 'junction');
  }
  const pluginsDir = path.join(root, 'plugins');
  const write = (id, rel, data) => {
    const abs = path.join(pluginsDir, id, ...rel.split('/'));
    fs.mkdirSync(path.dirname(abs), { recursive: true });
    fs.writeFileSync(abs, data);
  };
  const base = { manifest: 2, name: { zh: '甲' }, version: '1.0.0', app: '>=0.3.0 <0.4.0', api: 2 };
  write('aaa', 'plugin.json', JSON.stringify({ ...base, class: 'cosmetic', scope: ['room'], permissions: ['assets.override'], assets: {} }));
  write('aaa', 'art/del.png', Buffer.from([1, 2, 3, 4]));
  write('aaa', 'art/deep/x.png', Buffer.from([5, 6, 7]));
  write('bbb', 'plugin.json', JSON.stringify({ ...base, class: 'cosmetic', scope: ['room'], permissions: ['assets.override'], assets: {} }));
  fs.symlinkSync(path.join(appDir, 'public'), path.join(pluginsDir, 'bbb', 'linkdir'), 'junction');
  return pluginsDir;
}

const children = [];
try {
  const appJs = path.resolve('artifacts', 'studio-write-js');
  const appCs = path.resolve('artifacts', 'studio-write-cs');
  makeApp(appJs);
  makeApp(appCs);

  const { createPluginRegistry } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'registry.js')).href);
  const { createStudio } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'index.js')).href);
  const mkRegistry = (pluginsDir, root) => createPluginRegistry({
    publicDir: path.join(root, 'public'), dataDir: path.join(root, 'data'),
    packsDir: path.join(root, 'packs'), pluginsDir,
  }, { log: { info() {}, warn() {} } });
  const registryJs = mkRegistry(path.join(appJs, 'plugins'), appJs);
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

  const norm = (r) => r.body.toString('utf8')
    .replace(/not valid JSON \([^"]*\)/g, 'not valid JSON (X)')
    .replace(/JSON 期望[^"]*/g, 'X')
    .replace(/Expected [^"]*/g, 'X');

  const same = async (label, p, opts, { parserText = false } = {}) => {
    const a = await request({ port: jsPort, path: p }, { ...opts, headers: { ...(opts.headers || {}), 'X-SP-Studio': jsKey } });
    const b = await request({ port: csPort, path: p }, { ...opts, headers: { ...(opts.headers || {}), 'X-SP-Studio': csKey } });
    const ok = a.status === b.status && (parserText ? norm(a) === norm(b) : a.body.equals(b.body));
    check(`${label}：${a.status} + 体${parserText ? '（解析器文案归一）' : '逐字节'}相同`, ok,
      { status: [a.status, b.status], js: a.body.toString('utf8').slice(0, 500), cs: b.body.toString('utf8').slice(0, 500) });
  };

  const sameNoKey = async (label, p, opts, keyOpt) => {
    const a = await request({ port: jsPort, path: p }, opts);
    const b = await request({ port: csPort, path: p }, opts);
    check(`${label}：${a.status} + 体逐字节相同`, a.status === b.status && a.body.equals(b.body),
      { status: [a.status, b.status], js: a.body.toString('utf8').slice(0, 300), cs: b.body.toString('utf8').slice(0, 300) });
  };

  if (up && jsKey && csKey) {
    // ---- PUT manifest ----------------------------------------------------------------
    const good = JSON.stringify({ manifest: 2, name: { zh: '乙' }, version: '1.2.3', app: '>=0.3.0 <0.4.0', api: 2,
      class: 'cosmetic', scope: ['room'], permissions: ['assets.override'], assets: {}, homepage: 'https://example.com' });
    await same('PUT manifest（有效）', '/studio/api/plugins/aaa/manifest',
      { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: Buffer.from(good) });
    check('PUT manifest 后两边的文件树相同', JSON.stringify(tree(path.join(appJs, 'plugins'))) === JSON.stringify(tree(path.join(appCs, 'plugins'))), {});
    check('plugin.json 写成了两空格缩进 + 末尾换行',
      fs.readFileSync(path.join(appCs, 'plugins', 'aaa', 'plugin.json'), 'utf8') === JSON.stringify(JSON.parse(good), null, 2) + '\n', {});

    await sameNoKey('PUT manifest（没有钥匙头）⇒ 404 页', '/studio/api/plugins/aaa/manifest',
      { method: 'PUT', body: Buffer.from(good) });
    const aWrong = await request({ port: jsPort, path: '/studio/api/plugins/aaa/manifest' },
      { method: 'PUT', headers: { 'X-SP-Studio': 'nope' }, body: Buffer.from(good) });
    const bWrong = await request({ port: csPort, path: '/studio/api/plugins/aaa/manifest' },
      { method: 'PUT', headers: { 'X-SP-Studio': 'nope' }, body: Buffer.from(good) });
    check(`PUT manifest（错钥匙）⇒ 403 PLUGIN_STUDIO_KEY（${aWrong.status}）`,
      aWrong.status === 403 && bWrong.status === 403 && aWrong.body.equals(bWrong.body),
      { js: aWrong.body.toString('utf8'), cs: bWrong.body.toString('utf8') });
    const aCross = await request({ port: jsPort, path: '/studio/api/plugins/aaa/manifest' },
      { method: 'PUT', headers: { 'X-SP-Studio': jsKey, 'Sec-Fetch-Site': 'cross-site' }, body: Buffer.from(good) });
    const bCross = await request({ port: csPort, path: '/studio/api/plugins/aaa/manifest' },
      { method: 'PUT', headers: { 'X-SP-Studio': csKey, 'Sec-Fetch-Site': 'cross-site' }, body: Buffer.from(good) });
    check(`PUT manifest（跨站）⇒ 404 页（${aCross.status}）`,
      aCross.status === 404 && bCross.status === 404 && aCross.body.equals(bCross.body),
      { js: aCross.status, cs: bCross.status });
    const aOrigin = await request({ port: jsPort, path: '/studio/api/plugins/aaa/manifest' },
      { method: 'PUT', headers: { 'X-SP-Studio': jsKey, Origin: `http://127.0.0.1:${jsPort}` }, body: Buffer.from(good) });
    const bOrigin = await request({ port: csPort, path: '/studio/api/plugins/aaa/manifest' },
      { method: 'PUT', headers: { 'X-SP-Studio': csKey, Origin: `http://127.0.0.1:${csPort}` }, body: Buffer.from(good) });
    check(`PUT manifest（同源 Origin）⇒ 200（${aOrigin.status}）`,
      aOrigin.status === 200 && bOrigin.status === 200 && aOrigin.body.equals(bOrigin.body),
      { js: aOrigin.status, cs: bOrigin.status });
    const aBadOrigin = await request({ port: jsPort, path: '/studio/api/plugins/aaa/manifest' },
      { method: 'PUT', headers: { 'X-SP-Studio': jsKey, Origin: 'http://evil.example' }, body: Buffer.from(good) });
    const bBadOrigin = await request({ port: csPort, path: '/studio/api/plugins/aaa/manifest' },
      { method: 'PUT', headers: { 'X-SP-Studio': csKey, Origin: 'http://evil.example' }, body: Buffer.from(good) });
    check(`PUT manifest（异源 Origin）⇒ 404 页（${aBadOrigin.status}）`,
      aBadOrigin.status === 404 && bBadOrigin.status === 404 && aBadOrigin.body.equals(bBadOrigin.body),
      { js: aBadOrigin.status, cs: bBadOrigin.status });

    await same('PUT manifest（坏 JSON）⇒ 400 PLUGIN_JSON', '/studio/api/plugins/aaa/manifest',
      { method: 'PUT', body: Buffer.from('{ nope') }, { parserText: true });
    await same('PUT manifest（JSON 数组）⇒ 400 PLUGIN_MANIFEST_SHAPE', '/studio/api/plugins/aaa/manifest',
      { method: 'PUT', body: Buffer.from('[1,2]') });

    // ---- DELETE files ----------------------------------------------------------------
    await same('DELETE 一个文件', '/studio/api/plugins/aaa/files/art/del.png', { method: 'DELETE' });
    await same('DELETE 深层文件（空文件夹随之删掉）', '/studio/api/plugins/aaa/files/art/deep/x.png', { method: 'DELETE' });
    check('删除后两边的文件树相同（art/ 已空并被删掉）',
      JSON.stringify(tree(path.join(appJs, 'plugins'))) === JSON.stringify(tree(path.join(appCs, 'plugins')))
        && !fs.existsSync(path.join(appCs, 'plugins', 'aaa', 'art')), {});
    await same('DELETE plugin.json ⇒ 400', '/studio/api/plugins/aaa/files/plugin.json', { method: 'DELETE' });
    await same('DELETE 不存在的文件 ⇒ 404', '/studio/api/plugins/aaa/files/nope.png', { method: 'DELETE' });
    await same('DELETE 路径中段是链接 ⇒ 403', '/studio/api/plugins/bbb/files/linkdir/inner.txt', { method: 'DELETE' });
    await sameNoKey('DELETE 没有钥匙头 ⇒ 404 页', '/studio/api/plugins/aaa/files/x.png', { method: 'DELETE' });
  }

  jsStudio.close();
  await new Promise((r) => jsServer.close(r));
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
