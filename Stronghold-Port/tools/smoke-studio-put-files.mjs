// tools/smoke-studio-put-files.mjs — 整份文件上传：`PUT /studio/api/plugins/<id>/files/*`
// （`index.js` 的 PUT 分支 + `mediaDraft.js editMediaDraft` + `candidate.js` + `check.js` + `gameplayCheck.js`
// 的严格检查 + `mediaValidation.js validatePng`），以及 skins 槽位走同一套候选。
//
//   node tools/smoke-studio-put-files.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3351]
//
// 两份同样的临时 app（各自钥匙）：原版 createStudio 跑 A、C# 跑 B，比较应答体、文件树（含上传字节）。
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
const port = Number(argOf('--port') || 3351);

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

const PNG1 = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==', 'base64');
const PNG2 = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=', 'base64');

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
  const manifest = (assets = {}) => JSON.stringify({ manifest: 2, name: { zh: '甲' }, version: '1.0.0',
    app: '>=0.3.0 <0.4.0', api: 2, class: 'cosmetic', scope: ['room'], permissions: ['assets.override'], assets });
  const texas = 'char_102_texas';

  // 干净的装饰插件：上传 png / 换图 / 坏类型
  write('p1', 'plugin.json', manifest());
  // 覆盖 plugin.json
  write('p2', 'plugin.json', manifest());
  // 本来就有清单问题（未知字段）：上传带不来新问题 → 允许（live 与候选同一份问题）
  write('p3', 'plugin.json', JSON.stringify({ manifest: 2, name: { zh: '甲' }, version: '1.0.0',
    app: '>=0.3.0 <0.4.0', api: 2, class: 'cosmetic', scope: ['room'], permissions: ['assets.override'],
    assets: {}, wat: 1 }));
  // skins 槽位：斗篷的皮肤记录（name/group/avatar 齐全），换一张图
  write('p4', 'plugin.json', manifest({ chars: { [texas]: { skins: { skin_a: {
    name: '甲', group: '甲', avatar: 'skins/char_102_texas/736b696e5f61/avatar.png' } } } } }));
  write('p4', 'skins/char_102_texas/736b696e5f61/avatar.png', Buffer.from([1, 2, 3]));
  // 真骨架（发行包本地 spine）：PUT .skel 时严格检查会写锁并提交
  const name = 'char_110_deepcl';
  for (const ext of ['skel', 'atlas', 'png']) {
    write('ps', `spine/${name}/${name}.${ext}`,
      fs.readFileSync(path.join(appDir, 'public', 'assets', 'local', 'spine', 'char', name, 'front', `${name}.${ext}`)));
  }
  write('ps', 'plugin.json', JSON.stringify({ manifest: 2, name: { zh: '辛' }, version: '1.0.0',
    app: '>=0.3.0 <0.4.0', api: 2, class: 'cosmetic', scope: ['room'],
    permissions: ['assets.add', 'assets.override'],
    assets: { chars: { [name]: { spine: { front: {
      skel: `spine/${name}/${name}.skel`, atlas: `spine/${name}/${name}.atlas`,
      textures: [`spine/${name}/${name}.png`] } } } } } }));
  return pluginsDir;
}

const children = [];
try {
  const appJs = path.resolve('artifacts', 'studio-put-js');
  const appCs = path.resolve('artifacts', 'studio-put-cs');
  makeApp(appJs);
  makeApp(appCs);

  const { createPluginRegistry } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'registry.js')).href);
  const { createStudio } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'index.js')).href);
  // 一个内容插件（numbers 模板生成的合法补丁）：严格检查会走 `buildContentSet({checkDataOnly})` 那条路。
  const { TEMPLATES, createPlugin } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'templates', 'index.js')).href);
  const { createTargetIndex } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'targets.js')).href);
  const targets = createTargetIndex(path.join(appDir, 'data'))().targets;
  const numbers = createPlugin(TEMPLATES.find((t) => t.id === 'numbers'), {
    id: 'c1', name: '甲', target: targets.find((t) => t.kind === 'operator' && t.key === 'char_102_texas'),
    publicDir: path.join(appDir, 'public'),
  });
  for (const root of [appJs, appCs]) {
    const write = (rel, data) => {
      const abs = path.join(root, 'plugins', 'c1', ...rel.split('/'));
      fs.mkdirSync(path.dirname(abs), { recursive: true });
      fs.writeFileSync(abs, data);
    };
    write('plugin.json', JSON.stringify(numbers.manifest));
    for (const [rel, data] of Object.entries(numbers.files)) write(rel, data);
  }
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

  const compare = (label, a, b) => {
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

  const put = async (label, id, rel, body, { key = 'ok', compareTree = false } = {}) => {
    const payload = Buffer.isBuffer(body) ? body : Buffer.from(JSON.stringify(body));
    const jsHeaders = key === 'ok' ? { 'X-SP-Studio': jsKey, 'Content-Type': 'application/octet-stream' } : key === 'wrong' ? { 'X-SP-Studio': 'nope' } : {};
    const csHeaders = key === 'ok' ? { 'X-SP-Studio': csKey, 'Content-Type': 'application/octet-stream' } : key === 'wrong' ? { 'X-SP-Studio': 'nope' } : {};
    const a = await request({ port: jsPort, path: `/studio/api/plugins/${id}/files/${rel}` }, { method: 'PUT', headers: jsHeaders, body: payload });
    const b = await request({ port: csPort, path: `/studio/api/plugins/${id}/files/${rel}` }, { method: 'PUT', headers: csHeaders, body: payload });
    compare(label, a, b);
    if (compareTree) check(`${label} 后两边文件树相同`,
      JSON.stringify(tree(path.join(appJs, 'plugins'))) === JSON.stringify(tree(path.join(appCs, 'plugins'))), {});
  };

  const slot = async (label, id, body, { compareTree = false } = {}) => {
    const payload = Buffer.from(JSON.stringify(body));
    const a = await request({ port: jsPort, path: `/studio/api/plugins/${id}/slot` },
      { method: 'POST', headers: { 'X-SP-Studio': jsKey }, body: payload });
    const b = await request({ port: csPort, path: `/studio/api/plugins/${id}/slot` },
      { method: 'POST', headers: { 'X-SP-Studio': csKey }, body: payload });
    compare(label, a, b);
    if (compareTree) check(`${label} 后两边文件树相同`,
      JSON.stringify(tree(path.join(appJs, 'plugins'))) === JSON.stringify(tree(path.join(appCs, 'plugins'))), {});
  };

  if (up && jsKey && csKey) {
    await put('上传一张合法 PNG', 'p1', 'art/pic.png', PNG1, { compareTree: true });
    await put('再换一张（另一张合法 PNG）', 'p1', 'art/pic.png', PNG2, { compareTree: true });
    await put('坏 PNG（不是 PNG）', 'p1', 'art/bad.png', Buffer.from('not a png'));
    await put('坏 PNG（截断）', 'p1', 'art/trunc.png', PNG1.subarray(0, 24));
    await put('不允许的文件类型（.html）', 'p1', 'page.html', Buffer.from('<h1>x</h1>'));
    await put('路径要留在插件文件夹里（..）', 'p1', '..%2Fescape.png', PNG1);
    await put('不存在的插件', 'nope', 'art/pic.png', PNG1);
    await put('覆盖 plugin.json', 'p2', 'plugin.json',
      { manifest: 2, name: { zh: '乙' }, version: '1.0.0', app: '>=0.3.0 <0.4.0', api: 2, class: 'cosmetic', scope: ['room'], permissions: ['assets.override'], assets: {} },
      { compareTree: true });
    await put('本来就有坏 JSON：上传不带新问题 → 允许', 'p3', 'art/ok.png', PNG1, { compareTree: true });
    await put('内容插件：把补丁原样传回（checkDataOnly 跑通）', 'c1', 'data/patch.json',
      Buffer.from(numbers.files['data/patch.json']), { compareTree: true });
    const badPatch = JSON.parse(String(numbers.files['data/patch.json']));
    badPatch.ops[0].value = 99999999;
    await put('内容插件：超出上限的补丁值', 'c1', 'data/patch.json', JSON.stringify(badPatch));
    await put('钥匙不对（403）', 'p1', 'art/pic.png', PNG1, { key: 'wrong' });
    await put('没有钥匙（404 页）', 'p1', 'art/pic.png', PNG1, { key: 'none' });

    // skins 槽位走同一套候选（严格检查 + 提交）
    await slot('skins 槽位换图（候选 + 严格检查）', 'p4',
      { at: ['chars', 'char_102_texas', 'skins', 'skin_a', 'avatar'],
        files: [{ name: 'avatar.png', data: PNG1.toString('base64') }] }, { compareTree: true });
    await slot('skins 槽位坏 PNG（候选里被拒）', 'p4',
      { at: ['chars', 'char_102_texas', 'skins', 'skin_a', 'avatar'],
        files: [{ name: 'avatar.png', data: Buffer.from('nope').toString('base64') }] });

    // 真骨架：PUT .skel → 严格检查解析骨架、写 plugin.lock.json、再提交（文件树里就含锁的字节）
    const skelRel = 'spine/char_110_deepcl/char_110_deepcl.skel';
    const skelBytes = fs.readFileSync(path.join(appJs, 'plugins', 'ps', ...skelRel.split('/')));
    await put('真骨架：PUT .skel（严格检查写锁并提交）', 'ps', skelRel, skelBytes, { compareTree: true });
  }

  jsStudio.close();
  await new Promise((r) => jsServer.close(r));
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);

