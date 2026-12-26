// tools/smoke-studio-edit.mjs — 工坊的表单写路由：`POST …/meta`、`…/sections`、`…/ref`、`…/clear`
// （`server/studio/edit.js` 的 openPlugin / editMeta / setSlot / clearSlot + `index.js` 的四个分支）。
//
//   node tools/smoke-studio-edit.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3342]
//
// 两份同样的临时 app：原版 createStudio 跑 A、C# 跑 B，各自带钥匙；比较状态体、文件树 sha256 与侧记字节。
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
const port = Number(argOf('--port') || 3342);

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
  write('aaa', 'plugin.json', JSON.stringify({
    ...base, class: 'cosmetic', scope: ['room'], permissions: ['assets.override'],
    assets: { chars: { char_102_texas: { avatar: 'art/char_102_texas/avatar.png', portrait: 'art/char_102_texas/portrait.png' } } },
  }));
  write('aaa', 'art/char_102_texas/avatar.png', Buffer.from([1, 2, 3]));
  write('aaa', 'art/char_102_texas/portrait.png', Buffer.from([4, 5, 6]));
  return pluginsDir;
}

const children = [];
try {
  const appJs = path.resolve('artifacts', 'studio-edit-js');
  const appCs = path.resolve('artifacts', 'studio-edit-cs');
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

  const post = async (label, sub, body, { withKey = true, compareTree = false } = {}) => {
    const payload = Buffer.from(typeof body === 'string' ? body : JSON.stringify(body));
    const a = await request({ port: jsPort, path: `/studio/api/plugins/aaa/${sub}` },
      { method: 'POST', headers: withKey ? { 'X-SP-Studio': jsKey, 'Content-Type': 'application/json' } : {}, body: payload });
    const b = await request({ port: csPort, path: `/studio/api/plugins/aaa/${sub}` },
      { method: 'POST', headers: withKey ? { 'X-SP-Studio': csKey, 'Content-Type': 'application/json' } : {}, body: payload });
    const ok = a.status === b.status && a.body.equals(b.body);
    check(`${label}：${a.status} + 体逐字节相同`, ok,
      { status: [a.status, b.status], js: a.body.toString('utf8').slice(0, 500), cs: b.body.toString('utf8').slice(0, 500) });
    if (compareTree) {
      const ta = JSON.stringify(tree(path.join(appJs, 'plugins')));
      const tb = JSON.stringify(tree(path.join(appCs, 'plugins')));
      check(`${label} 后两边文件树相同`, ta === tb, { js: ta.slice(0, 400), cs: tb.slice(0, 400) });
    }
  };

  if (up && jsKey && csKey) {
    await post('meta 有效字段', 'meta', {
      fields: { name: '新名', description: '说明文本', version: '2.0.0', authors: ['甲', '乙'], license: 'MIT', credits: '致谢', homepage: 'https://example.com', scope: ['room'] },
      lang: 'zh',
    }, { compareTree: true });
    await post('meta 坏版本', 'meta', { fields: { version: 'nope' } });
    await post('meta 不在表单里的字段', 'meta', { fields: { wat: 1 } });
    await post('meta 空 scope', 'meta', { fields: { scope: [] } });
    await post('meta 体是数组', 'meta', '[1,2]');
    await post('meta 体不是 JSON', 'meta', '{ nope', { withKey: true });
    await post('没有钥匙', 'meta', { fields: {} }, { withKey: false });

    await post('sections（过滤掉不存在的模板）', 'sections', {
      sections: [
        { template: 'art', target: 'operator:char_102_texas' },
        { template: 'nope', target: 'operator:char_102_texas' },
        { template: 'art', target: 'operator:char_999_nope' },
      ],
    });
    const sideJs = fs.readFileSync(path.join(appJs, 'plugins', 'aaa', '.studio.json'), 'utf8');
    const sideCs = fs.readFileSync(path.join(appCs, 'plugins', 'aaa', '.studio.json'), 'utf8');
    check('侧记字节相同（两空格 + 换行）', sideJs === sideCs && sideJs === JSON.stringify(JSON.parse(sideJs), null, 2) + '\n',
      { js: sideJs.slice(0, 200), cs: sideCs.slice(0, 200) });

    await post('ref（槽位改为引用安装里的画）', 'ref',
      { at: ['chars', 'char_102_texas', 'avatar'], ref: 'char_102_texas' }, { compareTree: true });
    await post('clear（清掉另一个槽位）', 'clear',
      { at: ['chars', 'char_102_texas', 'portrait'] }, { compareTree: true });
    await post('clear 的 at 太短', 'clear', { at: ['chars'] });
  }

  jsStudio.close();
  await new Promise((r) => jsServer.close(r));
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
