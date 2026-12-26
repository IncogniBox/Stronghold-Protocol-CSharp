// tools/smoke-studio-slot.mjs — 往槽位放文件：`POST /studio/api/plugins/<id>/slot`
// （`index.js slotAt/decodeFiles/putSlot/writeSlot` 的当前面；skins 的 mediaDraft 暂存检查还没移植）。
//
//   node tools/smoke-studio-slot.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3349]
//
// 两份同样的临时 app：原版 createStudio 跑 A、C# 跑 B，各自带钥匙；比较状态体与文件树。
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
const port = Number(argOf('--port') || 3349);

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

const b64 = (data) => Buffer.from(data).toString('base64');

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
  const sections = (id, list) => write(id, '.studio.json', JSON.stringify({ v: 1, sections: list }));
  const texas = 'char_102_texas';

  // 已有的一张画（换图时旧文件该删掉）
  write('s1', 'plugin.json', manifest({ chars: { [texas]: { avatar: 'art/char_102_texas/avatar.png' } } }));
  write('s1', 'art/char_102_texas/avatar.png', Buffer.from([1, 2, 3]));
  sections('s1', [{ template: 'art', target: 'operator:' + texas }]);

  // 空的美术槽
  write('s2', 'plugin.json', manifest());
  sections('s2', [{ template: 'art', target: 'operator:' + texas }]);

  // 语音行
  write('s3', 'plugin.json', manifest());
  sections('s3', [{ template: 'voice', target: 'operator:' + texas }]);

  // 音乐 track
  write('s4', 'plugin.json', manifest());
  sections('s4', [{ template: 'audio', target: 'music:lobby' }]);

  // 音效
  write('s5', 'plugin.json', manifest());
  sections('s5', [{ template: 'audio', target: 'sound:click' }]);

  // Spine 模型
  write('s6', 'plugin.json', manifest());
  sections('s6', [{ template: 'spine', target: 'operator:' + texas }]);
  return pluginsDir;
}

const children = [];
try {
  const appJs = path.resolve('artifacts', 'studio-slot-js');
  const appCs = path.resolve('artifacts', 'studio-slot-cs');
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

  const slot = async (label, id, body, { withKey = true, compareTree = false } = {}) => {
    const payload = Buffer.from(JSON.stringify(body));
    const a = await request({ port: jsPort, path: `/studio/api/plugins/${id}/slot` },
      { method: 'POST', headers: withKey ? { 'X-SP-Studio': jsKey } : {}, body: payload });
    const b = await request({ port: csPort, path: `/studio/api/plugins/${id}/slot` },
      { method: 'POST', headers: withKey ? { 'X-SP-Studio': csKey } : {}, body: payload });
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
    if (compareTree) {
      check(`${label} 后两边文件树相同`,
        JSON.stringify(tree(path.join(appJs, 'plugins'))) === JSON.stringify(tree(path.join(appCs, 'plugins'))), {});
    }
  };

  const texas = 'char_102_texas';
  const artAt = ['chars', texas, 'avatar'];
  const voiceAt = ['audio', 'voice', texas, 'start'];
  const trackAt = ['audio', 'bgm', 'lobby'];
  const soundAt = ['audio', 'sfx', 'ui', 'click'];
  const spineAt = ['chars', texas, 'spine', 'front'];

  if (up && jsKey && csKey) {
    // ---- 美术：换图（旧文件删掉）、新槽 ----
    await slot('art 换图（.png → .jpg，旧文件删掉）', 's1',
      { at: artAt, files: [{ name: 'avatar.jpg', data: b64([9, 8, 7, 6]) }] }, { compareTree: true });
    await slot('art 新槽（名字带斜杠，取 basename）', 's2',
      { at: artAt, files: [{ name: 'pic/avatar.png', data: 'QUJD' }] }, { compareTree: true });
    await slot('art 坏扩展名（.gif → FILE_KIND）', 's2',
      { at: artAt, files: [{ name: 'a.gif', data: 'QUJD' }] });
    await slot('art 两个文件（只收一个）', 's2',
      { at: artAt, files: [{ name: 'a.png', data: 'QUJD' }, { name: 'b.png', data: 'REVG' }] });
    await slot('base64 宽松（= 收尾、别的字符跳过）', 's2',
      { at: artAt, files: [{ name: 'avatar.png', data: 'QQ!!QQ' }] }, { compareTree: true });

    // ---- 请求形状 ----
    await slot('没有 at', 's2', { files: [{ name: 'a.png', data: 'QUJD' }] });
    await slot('at 不是字符串', 's2', { at: [1], files: [{ name: 'a.png', data: 'QUJD' }] });
    await slot('at 是空的', 's2', { at: [], files: [{ name: 'a.png', data: 'QUJD' }] });
    await slot('不是工坊改的地方', 's2', { at: ['nope', 'x'], files: [{ name: 'a.png', data: 'QUJD' }] });
    await slot('整条记录不是一处', 's2', { at: ['chars', texas], files: [{ name: 'a.png', data: 'QUJD' }] });
    await slot('没有文件', 's2', { at: artAt, files: [] });
    await slot('25 个文件（太多）', 's2',
      { at: artAt, files: Array.from({ length: 25 }, (_, i) => ({ name: `a${i}.png`, data: 'QUJD' })) });
    await slot('文件名是空', 's2', { at: artAt, files: [{ name: 'x/', data: 'QUJD' }] });
    await slot('文件名太长', 's2', { at: artAt, files: [{ name: 'a'.repeat(121) + '.png', data: 'QUJD' }] });

    // ---- 语音行（audioList）：两条、追加、16 条上限 ----
    await slot('voice 两句', 's3',
      { at: voiceAt, files: [{ name: 'a.mp3', data: 'QUJD' }, { name: 'b.ogg', data: 'REVG' }] }, { compareTree: true });
    await slot('voice 追加一句', 's3',
      { at: voiceAt, files: [{ name: 'c.mp3', data: 'R0hJ' }], mode: 'append' }, { compareTree: true });
    await slot('voice 坏扩展名（.wav → FILE_KIND）', 's3',
      { at: voiceAt, files: [{ name: 'd.wav', data: 'QUJD' }] });
    await slot('voice 一次 17 句（超过 16）', 's3',
      { at: ['audio', 'voice', texas, 'select'], files: Array.from({ length: 17 }, (_, i) => ({ name: `s${i}.mp3`, data: 'QUJD' })) });

    // ---- 音乐 track ----
    await slot('track 先来 intro（还没有 loop → 400）', 's4',
      { at: trackAt, files: [{ name: 'intro.ogg', data: 'QUJD', role: 'intro' }] });
    await slot('track loop', 's4', { at: trackAt, files: [{ name: 'loop.mp3', data: 'QUJD' }] }, { compareTree: true });
    await slot('track 加 intro（loop 留着）', 's4',
      { at: trackAt, files: [{ name: 'i.ogg', data: 'REVG', role: 'intro' }] }, { compareTree: true });
    await slot('track 两个文件没角色（名字里没有 intro → 400）', 's4',
      { at: trackAt, files: [{ name: 'x.mp3', data: 'QUJD' }, { name: 'y.ogg', data: 'REVG' }] });
    await slot('track 两个文件没角色（一个有 intro 名）', 's4',
      { at: trackAt, files: [{ name: 'boss.mp3', data: 'QQ==' }, { name: 'intro_boss.ogg', data: 'QUJD' }] }, { compareTree: true });
    await slot('track 三个文件（最多 loop + intro）', 's4',
      { at: trackAt, files: [{ name: 'a.mp3', data: 'QUJD' }, { name: 'b.mp3', data: 'QUJD' }, { name: 'c.mp3', data: 'QUJD' }] });

    // ---- 音效 ----
    await slot('sound 单个文件', 's5', { at: soundAt, files: [{ name: 'click.ogg', data: 'QUJD' }] }, { compareTree: true });

    // ---- Spine ----
    await slot('spine 单独 .skel（新模型 → 400）', 's6',
      { at: spineAt, files: [{ name: 'm.skel', data: 'QUJD' }] });
    const atlas = 'p.png\nsize: 8, 8\nformat: RGBA8888\n\n';
    await slot('spine 骨架 + 图集 + 页', 's6',
      { at: spineAt, files: [{ name: 'm.skel', data: 'QUJD' }, { name: 'm.atlas', data: b64(atlas) }, { name: 'p.png', data: 'REVG' }] },
      { compareTree: true });
    await slot('spine 只传页（骨架与图集留着）', 's6',
      { at: spineAt, files: [{ name: 'q.png', data: 'R0hJ' }] }, { compareTree: true });
    await slot('spine 只换骨架（同一个模型）', 's6',
      { at: spineAt, files: [{ name: 'new.skel', data: 'QUJD' }] }, { compareTree: true });
    await slot('spine 两个 .skel（一次一个模型）', 's6',
      { at: ['chars', 'char_108_silent', 'spine', 'front'],
        files: [{ name: 'a.skel', data: 'QUJD' }, { name: 'b.skel', data: 'REVG' }, { name: 'a.atlas', data: b64(atlas) }] });
    await slot('spine 没有骨架也没有图集（FILE_KIND）', 's6',
      { at: ['chars', 'char_108_silent', 'spine', 'front'], files: [{ name: 'x.png', data: 'QUJD' }] });
    await slot('spine 图集里的页名带斜杠（FILE_NAME）', 's6',
      { at: spineAt, files: [{ name: 'bad.atlas', data: b64('bad/page.png\nsize: 4, 4\n\n') }] });

    // ---- 钥匙 ----
    await slot('没有钥匙（404 页）', 's2', { at: artAt, files: [{ name: 'a.png', data: 'QUJD' }] }, { withKey: false });
  }

  jsStudio.close();
  await new Promise((r) => jsServer.close(r));
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
