// tools/smoke-studio-remove.mjs — 删除插件：`POST /studio/api/plugins/remove`
// （`server/studio/index.js` 的 `removePlugins` + `install.js movePluginAside`）。
//
//   node tools/smoke-studio-remove.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3344]
//
// 两份同样的临时 app：原版 createStudio 跑 A、C# 跑 B，各自带钥匙。应答里的 `_removed/<id>-<UTC 时间>` 归一后比较；
// 之后比较插件目录的集合与挪走的文件内容。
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
const port = Number(argOf('--port') || 3344);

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
const tree = (dir, prefix = '') => {
  const out = {};
  for (const n of fs.readdirSync(dir).sort()) {
    if (n.startsWith('.')) continue;
    const abs = path.join(dir, n);
    const rel = prefix + n;
    const st = fs.lstatSync(abs);
    if (st.isDirectory()) Object.assign(out, tree(abs, rel + '/'));
    else if (st.isFile()) out[rel] = sha(fs.readFileSync(abs));
  }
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
  for (const id of ['aaa', 'bbb']) {
    write(id, 'plugin.json', JSON.stringify({ ...base, class: 'cosmetic', scope: ['room'], permissions: ['assets.override'], assets: {} }));
    write(id, 'notes.md', '# ' + id);
  }
  fs.mkdirSync(path.join(pluginsDir, '_template'), { recursive: true });
  fs.symlinkSync(path.join(pluginsDir, 'bbb'), path.join(pluginsDir, 'lnk'), 'junction');
  return pluginsDir;
}

const children = [];
try {
  const appJs = path.resolve('artifacts', 'studio-remove-js');
  const appCs = path.resolve('artifacts', 'studio-remove-cs');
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

  const norm = (text) => {
    const obj = JSON.parse(text);
    for (const r of obj.removed || []) if (typeof r.to === 'string') r.to = r.to.replace(/^(.*)-\d{8}-\d{6}-\d{3}$/, '$1-<stamp>');
    return JSON.stringify(obj);
  };

  const remove = async (label, body, { withKey = true } = {}) => {
    const payload = Buffer.from(JSON.stringify(body));
    const a = await request({ port: jsPort, path: '/studio/api/plugins/remove' },
      { method: 'POST', headers: withKey ? { 'X-SP-Studio': jsKey } : {}, body: payload });
    const b = await request({ port: csPort, path: '/studio/api/plugins/remove' },
      { method: 'POST', headers: withKey ? { 'X-SP-Studio': csKey } : {}, body: payload });
    const ok = a.status === b.status
      && (a.status === 200 ? norm(a.body.toString('utf8')) === norm(b.body.toString('utf8')) : a.body.equals(b.body));
    check(`${label}：${a.status} + 体${a.status === 200 ? '（时间戳归一）' : '逐字节'}相同`, ok,
      { status: [a.status, b.status], js: a.body.toString('utf8').slice(0, 400), cs: b.body.toString('utf8').slice(0, 400) });
  };

  if (up && jsKey && csKey) {
    await remove('删 aaa 与重复的 aaa', { ids: ['aaa', 'aaa'] });
    const gone = !fs.existsSync(path.join(appCs, 'plugins', 'aaa')) && !fs.existsSync(path.join(appJs, 'plugins', 'aaa'));
    const moved = fs.readdirSync(path.join(appJs, 'plugins', '_removed')).length === 1
      && fs.readdirSync(path.join(appCs, 'plugins', '_removed')).length === 1;
    check('两边的 aaa 都挪进了 _removed/', gone && moved, {
      gone, js: fs.readdirSync(path.join(appJs, 'plugins', '_removed')), cs: fs.readdirSync(path.join(appCs, 'plugins', '_removed')),
    });
    const movedJs = fs.readdirSync(path.join(appJs, 'plugins', '_removed'))[0];
    const movedCs = fs.readdirSync(path.join(appCs, 'plugins', '_removed'))[0];
    check('挪走的文件夹里文件相同', JSON.stringify(tree(path.join(appJs, 'plugins', '_removed', movedJs)))
      === JSON.stringify(tree(path.join(appCs, 'plugins', '_removed', movedCs))), {});

    await remove('不存在的 id', { ids: ['zzz'] });
    await remove('符号链接的插件', { ids: ['lnk'] });
    await remove('_ 模板（不是插件 id）', { ids: ['_template'] });
    await remove('大写 id', { ids: ['AAA'] });
    await remove('ids 不是数组', { ids: 'aaa' });
    await remove('ids 为空', { ids: [] });
    await remove('ids 超过 100 个', { ids: Array.from({ length: 101 }, (_, i) => 'p' + i) });
    await remove('没有钥匙', { ids: ['bbb'] }, { withKey: false });
  }

  jsStudio.close();
  await new Promise((r) => jsServer.close(r));
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
