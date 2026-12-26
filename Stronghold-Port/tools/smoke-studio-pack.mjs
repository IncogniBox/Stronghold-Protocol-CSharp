// tools/smoke-studio-pack.mjs — 打包：`POST /studio/api/plugins/<id>/pack`（`pack.js packPlugin` 的文件那一半）。
//
//   node tools/smoke-studio-pack.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3346]
//
// 两份同样的临时 app：原版 createStudio 跑 A、C# 跑 B，各自带钥匙；比较状态体（含 `pack`）与 `plugin.lock.json` 字节。
// 含真骨架（`public/assets/local/spine/` 的干员正面与敌人）：锁里的 anims / animations / events / hits / bounds 也要逐字节相同。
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
const port = Number(argOf('--port') || 3346);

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
  const pluginsDir = path.join(root, 'plugins');
  const write = (id, rel, data) => {
    const abs = path.join(pluginsDir, id, ...rel.split('/'));
    fs.mkdirSync(path.dirname(abs), { recursive: true });
    fs.writeFileSync(abs, data);
  };
  const base = { manifest: 2, name: { zh: '甲' }, version: '1.0.0', app: '>=0.3.0 <0.4.0', api: 2 };
  write('aaa', 'plugin.json', JSON.stringify({ ...base, class: 'cosmetic', scope: ['room'], permissions: ['assets.override'], assets: {} }));
  write('aaa', 'art/pic.png', Buffer.from([1, 2, 3, 4, 5]));
  write('aaa', 'notes.md', '# 说明\n');
  // 坏清单：不写锁
  write('bbb', 'plugin.json', '{ nope');
  // 真骨架：干员的正面模型（chars → 三个技能槽）与一个敌人模型（enemies → 带编号的技能片段）
  const copyModel = (id, localDir, name, assets) => {
    for (const ext of ['skel', 'atlas', 'png']) {
      write(id, `spine/${name}/${name}.${ext}`,
        fs.readFileSync(path.join(appDir, 'public', 'assets', 'local', 'spine', localDir, name + '.' + ext)));
    }
    write(id, 'plugin.json', JSON.stringify({ ...base, class: 'cosmetic', scope: ['room'],
      permissions: ['assets.add', 'assets.override'], assets }));
  };
  const model = (name) => ({
    skel: `spine/${name}/${name}.skel`, atlas: `spine/${name}/${name}.atlas`, textures: [`spine/${name}/${name}.png`],
  });
  copyModel('sp1', path.join('char', 'char_110_deepcl', 'front'), 'char_110_deepcl', {
    chars: { char_110_deepcl: { spine: { front: model('char_110_deepcl') } } },
  });
  copyModel('sp2', path.join('enemy', 'enemy_1305_mhslim'), 'enemy_1305_mhslim', {
    enemies: { enemy_1305_mhslim: { spine: model('enemy_1305_mhslim') } },
  });
  return pluginsDir;
}

const children = [];
try {
  const appJs = path.resolve('artifacts', 'studio-pack-js');
  const appCs = path.resolve('artifacts', 'studio-pack-cs');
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

  const norm = (r) => {
    const o = JSON.parse(r.body.toString('utf8'));
    const mask = (arr) => {
      for (const i of arr || []) {
        if (i && i.code === 'PLUGIN_JSON') {
          i.text = 'X';
          if (i.params) i.params.detail = 'X';
        }
      }
    };
    mask(o.check?.issues);
    mask(o.pack?.issues);
    return JSON.stringify(o);
  };

  const pack = async (label, id, { withKey = true, parserText = false } = {}) => {
    const p = `/studio/api/plugins/${id}/pack`;
    const a = await request({ port: jsPort, path: p }, { method: 'POST', headers: withKey ? { 'X-SP-Studio': jsKey } : {} });
    const b = await request({ port: csPort, path: p }, { method: 'POST', headers: withKey ? { 'X-SP-Studio': csKey } : {} });
    const ok = a.status === b.status && (parserText ? norm(a) === norm(b) : a.body.equals(b.body));
    let at = -1;
    if (!ok && !parserText) {
      const n = Math.min(a.body.length, b.body.length);
      for (let i = 0; i < n; i++) if (a.body[i] !== b.body[i]) { at = i; break; }
      if (at < 0 && a.body.length !== b.body.length) at = n;
    }
    const packOf = (r) => { try { return JSON.parse(r.body.toString('utf8')).pack; } catch { return null; } };
    check(`${label}：${a.status} + 体${parserText ? '（解析器文案归一）' : '逐字节'}相同`, ok,
      { status: [a.status, b.status], diff: at,
        js: at < 0 ? packOf(a) : a.body.subarray(Math.max(0, at - 300), at + 500).toString('utf8'),
        cs: at < 0 ? packOf(b) : b.body.subarray(Math.max(0, at - 300), at + 500).toString('utf8') });
  };

  const lockOf = (root, id) => {
    const p = path.join(root, 'plugins', id, 'plugin.lock.json');
    return fs.existsSync(p) ? fs.readFileSync(p, 'utf8') : null;
  };

  if (up && jsKey && csKey) {
    await pack('pack（cosmetic，无 Spine）', 'aaa');
    const lockJs = lockOf(appJs, 'aaa');
    const lockCs = lockOf(appCs, 'aaa');
    check('plugin.lock.json 逐字节相同（两空格 + 换行）', lockJs !== null && lockJs === lockCs, {
      js: String(lockJs).slice(0, 400), cs: String(lockCs).slice(0, 400),
    });
    await pack('再 pack 一次（幂等）', 'aaa');
    await pack('真骨架：干员正面（chars，三技能槽）', 'sp1');
    const lockSp1Js = lockOf(appJs, 'sp1');
    const lockSp1Cs = lockOf(appCs, 'sp1');
    check('sp1 的 plugin.lock.json 逐字节相同（spine 片段数据）', lockSp1Js !== null && lockSp1Js === lockSp1Cs, {
      js: String(lockSp1Js).slice(0, 600), cs: String(lockSp1Cs).slice(0, 600),
    });
    await pack('真骨架：敌人（enemies，编号技能）', 'sp2');
    const lockSp2Js = lockOf(appJs, 'sp2');
    const lockSp2Cs = lockOf(appCs, 'sp2');
    check('sp2 的 plugin.lock.json 逐字节相同（spine 片段数据）', lockSp2Js !== null && lockSp2Js === lockSp2Cs, {
      js: String(lockSp2Js).slice(0, 600), cs: String(lockSp2Cs).slice(0, 600),
    });
    await pack('坏清单：不写锁', 'bbb', { parserText: true });
    await pack('没有钥匙', 'aaa', { withKey: false });
  }

  jsStudio.close();
  await new Promise((r) => jsServer.close(r));
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
