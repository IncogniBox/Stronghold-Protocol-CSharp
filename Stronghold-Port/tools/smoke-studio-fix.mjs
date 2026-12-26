// tools/smoke-studio-fix.mjs — 一键修复：`POST /studio/api/plugins/<id>/fix`
// （`index.js fix` + `edit.js FIXES` + `pack.js moveOut/pack` 的当前面）。
//
//   node tools/smoke-studio-fix.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3348]
//
// 两份同样的临时 app：原版 createStudio 跑 A、C# 跑 B，各自带钥匙；比较状态体（含 `fixed`）与文件树。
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
const port = Number(argOf('--port') || 3348);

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
  const base = { name: { zh: '甲' }, version: '1.0.0', app: '>=0.3.0 <0.4.0', api: 2 };
  // 缺 version + 未知字段
  write('a1', 'plugin.json', JSON.stringify({ manifest: 2, ...base, version: undefined, class: 'cosmetic', scope: ['room'], permissions: ['assets.override'], assets: {}, wat: 1 }));
  // 权限未用（dropPermission）
  write('a2', 'plugin.json', JSON.stringify({ manifest: 2, ...base, class: 'cosmetic', scope: ['room'], permissions: ['assets.override'], assets: {} }));
  // 覆盖层里的一处写（dropAsset）
  write('a3', 'plugin.json', JSON.stringify({ manifest: 2, ...base, class: 'cosmetic', scope: ['room'], permissions: ['assets.override'],
    assets: { chars: { char_102_texas: { avatar: 'art/char_102_texas/avatar.png' } } } }));
  write('a3', 'art/char_102_texas/avatar.png', Buffer.from([1, 2, 3]));
  // Spine 模型：textures 空（setTextures 修）
  write('a4', 'plugin.json', JSON.stringify({ manifest: 2, ...base, class: 'cosmetic', scope: ['room'], permissions: ['assets.override'],
    assets: { chars: { char_102_texas: { spine: { skel: 'spine/char_102_texas/a.skel', atlas: 'spine/char_102_texas/a.atlas', textures: [] } } } } }));
  write('a4', 'spine/char_102_texas/a.skel', Buffer.from([7, 7, 7, 7]));
  write('a4', 'spine/char_102_texas/a.atlas', 'a.png\nsize: 4,4\nformat: RGBA8888\nregion1\nbounds: 0,0,1,1\n\n');
  // 不允许的文件类型（moveOut）
  write('a5', 'plugin.json', JSON.stringify({ manifest: 2, ...base, class: 'cosmetic', scope: ['room'], permissions: ['assets.override'], assets: {} }));
  write('a5', 'page.html', '<h1>x</h1>');
  // pack 修
  write('a6', 'plugin.json', JSON.stringify({ manifest: 2, ...base, class: 'cosmetic', scope: ['room'], permissions: ['assets.override'], assets: {} }));
  return pluginsDir;
}

const children = [];
try {
  const appJs = path.resolve('artifacts', 'studio-fix-js');
  const appCs = path.resolve('artifacts', 'studio-fix-cs');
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

  const fix = async (label, id, body, { withKey = true, compareTree = false } = {}) => {
    const payload = Buffer.from(JSON.stringify(body));
    const a = await request({ port: jsPort, path: `/studio/api/plugins/${id}/fix` },
      { method: 'POST', headers: withKey ? { 'X-SP-Studio': jsKey } : {}, body: payload });
    const b = await request({ port: csPort, path: `/studio/api/plugins/${id}/fix` },
      { method: 'POST', headers: withKey ? { 'X-SP-Studio': csKey } : {}, body: payload });
    check(`${label}：${a.status} + 体逐字节相同`, a.status === b.status && a.body.equals(b.body),
      { status: [a.status, b.status], js: a.body.toString('utf8').slice(0, 600), cs: b.body.toString('utf8').slice(0, 600) });
    if (compareTree) {
      check(`${label} 后两边文件树相同`,
        JSON.stringify(tree(path.join(appJs, 'plugins'))) === JSON.stringify(tree(path.join(appCs, 'plugins'))), {});
    }
  };

  if (up && jsKey && csKey) {
    await fix('setVersion（PLUGIN_VERSION）', 'a1', { code: 'PLUGIN_VERSION' }, { compareTree: true });
    await fix('dropField（PLUGIN_FIELD_UNKNOWN，at=["wat"]）', 'a1', { code: 'PLUGIN_FIELD_UNKNOWN', at: ['wat'] }, { compareTree: true });
    await fix('addPermission（PLUGIN_PERMISSION_MISSING need=assets.add）', 'a1', { code: 'PLUGIN_PERMISSION_MISSING', params: { need: 'assets.add' } }, { compareTree: true });
    await fix('dropPermission（PLUGIN_PERMISSION_UNUSED permission=assets.override）', 'a2', { code: 'PLUGIN_PERMISSION_UNUSED', params: { permission: 'assets.override' } }, { compareTree: true });
    await fix('dropAsset（PLUGIN_ASSET_IGNORED at=[assets,chars,char_102_texas,avatar]）', 'a3',
      { code: 'PLUGIN_ASSET_IGNORED', at: ['assets', 'chars', 'char_102_texas', 'avatar'] }, { compareTree: true });
    await fix('setTextures（PLUGIN_SPINE_PAGES file=spine/char_102_texas/a.atlas）', 'a4',
      { code: 'PLUGIN_SPINE_PAGES', file: 'spine/char_102_texas/a.atlas' });
    await fix('moveOut（PLUGIN_FILE_TYPE file=page.html）', 'a5',
      { code: 'PLUGIN_FILE_TYPE', file: 'page.html' }, { compareTree: true });
    await fix('pack 修（PLUGIN_LOCK_STALE）', 'a6', { code: 'PLUGIN_LOCK_STALE' }, { compareTree: true });
    await fix('没有这个错误码', 'a1', { code: 'ZZZ' });
    await fix('没有钥匙', 'a1', { code: 'PLUGIN_VERSION' }, { withKey: false });
  }

  jsStudio.close();
  await new Promise((r) => jsServer.close(r));
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
