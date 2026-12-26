// tools/smoke-studio-preview.mjs — 插件此刻的素材合成：`GET /studio/api/plugins/<id>/preview`
// （`preview.js createPreviews.preview`：覆盖的 ops（文件 URL / 引用 / 清掉 / 文本 / track / Spine 片段数据）与 issues）。
//
//   node tools/smoke-studio-preview.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3354]
//
// 两份同样的临时 app（各自钥匙）：原版 createStudio 跑 A、C# 跑 B，比较应答体。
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
const port = Number(argOf('--port') || 3354);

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
  const base = { manifest: 2, name: { zh: '甲' }, version: '1.0.0', app: '>=0.3.0 <0.4.0', api: 2,
    class: 'cosmetic', scope: ['room'], permissions: ['assets.add', 'assets.override'] };
  const manifest = (assets) => JSON.stringify({ ...base, assets });
  const texas = 'char_102_texas';

  // 一张画（file → URL）
  write('pv1', 'plugin.json', manifest({ chars: { [texas]: { avatar: 'art/avatar.png' } } }));
  write('pv1', 'art/avatar.png', Buffer.from([1, 2, 3, 4]));

  // 引用安装里的画（ref → from）
  write('pv2', 'plugin.json', manifest({ chars: { [texas]: { avatar: { ref: texas } } } }));

  // 语音列表 / 音乐 track / 音效引用
  write('pv3', 'plugin.json', manifest({ audio: {
    voice: { [texas]: { start: ['voice/a.mp3', 'voice/b.ogg'] } },
    bgm: { lobby: { loop: 'music/loop.mp3', intro: 'music/intro.ogg' } },
    sfx: { ui: { click: { ref: 'click' } } },
  } }));
  write('pv3', 'voice/a.mp3', Buffer.from([9]));
  write('pv3', 'voice/b.ogg', Buffer.from([8, 8]));
  write('pv3', 'music/loop.mp3', Buffer.from([7, 7, 7]));
  write('pv3', 'music/intro.ogg', Buffer.from([6]));

  // 文本（皮肤的名字与系列）+ 一张图
  write('pv4', 'plugin.json', manifest({ chars: { [texas]: { skins: { skin_a: {
    name: '皮肤甲', group: '系列乙', avatar: 'skins/a.png' } } } } }));
  write('pv4', 'skins/a.png', Buffer.from([5, 4, 3]));

  // 真骨架（没有锁 → 现读骨架）
  const name = 'char_110_deepcl';
  for (const ext of ['skel', 'atlas', 'png']) {
    write('pv5', `spine/${name}/${name}.${ext}`,
      fs.readFileSync(path.join(appDir, 'public', 'assets', 'local', 'spine', 'char', name, 'front', `${name}.${ext}`)));
  }
  const model = (n) => ({ skel: `spine/${n}/${n}.skel`, atlas: `spine/${n}/${n}.atlas`, textures: [`spine/${n}/${n}.png`] });
  write('pv5', 'plugin.json', manifest({ chars: { [name]: { spine: { front: model(name) } } } }));

  // 敌人：写 spine 会顺带清掉 spineLocal（implied clear）
  const en = 'enemy_1305_mhslim';
  for (const ext of ['skel', 'atlas', 'png']) {
    write('pv6', `spine/${en}/${en}.${ext}`,
      fs.readFileSync(path.join(appDir, 'public', 'assets', 'local', 'spine', 'enemy', en, `${en}.${ext}`)));
  }
  write('pv6', 'old.skel', Buffer.from([1]));
  write('pv6', 'plugin.json', manifest({ enemies: { [en]: { spineLocal: 'old.skel', spine: model(en) } } }));

  // 坏 JSON
  write('pv7', 'plugin.json', '{ nope');

  // 内联编译效果（assets.fx）：一条 { at:['fx', id], value } 写，images 换成 URL
  const fxPng = fs.readFileSync(path.join(appDir, 'public', 'assets', 'local', 'scene', 'tex', 'TX_MyMap_Glow.png'));
  write('pv8', 'plugin.json', manifest({
    chars: { [texas]: { avatar: 'art/a.png' } },
    fx: { flipbooks: { fb: { image: 'fx/fb.png', frames: 1, cols: 1, fps: 10 } } },
  }));
  write('pv8', 'art/a.png', Buffer.from([1, 2, 3, 4]));
  write('pv8', 'fx/fb.png', fxPng);

  // 效果形状问题：翻页图不在包里 → 一条 PLUGIN_PART_SHAPE，普通素材照旧
  write('pv9', 'plugin.json', manifest({
    chars: { [texas]: { avatar: 'art/a.png' } },
    fx: { flipbooks: { fb: { image: 'fx/missing.png', frames: 1, cols: 1, fps: 10 } } },
  }));
  write('pv9', 'art/a.png', Buffer.from([1, 2, 3, 4]));
  return pluginsDir;
}

const children = [];
try {
  const appJs = path.resolve('artifacts', 'studio-preview-js');
  const appCs = path.resolve('artifacts', 'studio-preview-cs');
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
    for (const i of o.issues || []) {
      if (i && i.code === 'PLUGIN_JSON') {
        i.text = 'X';
        if (i.params) i.params.detail = 'X';
      }
    }
    return JSON.stringify(o);
  };

  const get = async (label, id, { parserText = false } = {}) => {
    const p = `/studio/api/plugins/${id}/preview`;
    const a = await request({ port: jsPort, path: p });
    const b = await request({ port: csPort, path: p });
    const ok = a.status === b.status && (parserText ? norm(a) === norm(b) : a.body.equals(b.body));
    let at = -1;
    if (!ok) {
      const n = Math.min(a.body.length, b.body.length);
      for (let i = 0; i < n; i++) if (a.body[i] !== b.body[i]) { at = i; break; }
      if (at < 0 && a.body.length !== b.body.length) at = n;
    }
    check(`${label}：${a.status} + 体${parserText ? '（解析器文案归一）' : '逐字节'}相同`, ok,
      { status: [a.status, b.status], diff: at,
        js: at < 0 ? a.body.toString('utf8').slice(0, 700) : a.body.subarray(Math.max(0, at - 200), at + 400).toString('utf8'),
        cs: at < 0 ? b.body.toString('utf8').slice(0, 700) : b.body.subarray(Math.max(0, at - 200), at + 400).toString('utf8') });
  };

  if (up && jsKey && csKey) {
    await get('一张画：file → URL（sha8）', 'pv1');
    await get('引用安装里的画：ref → from', 'pv2');
    await get('语音列表 / track / 音效引用', 'pv3');
    await get('文本与图片（皮肤的名字与系列）', 'pv4');
    await get('真骨架（没有锁：现读骨架）', 'pv5');
    await get('敌人：写 spine 顺带清 spineLocal', 'pv6');
    await get('坏 JSON', 'pv7', { parserText: true });
    await get('内联效果：fx 翻页图 + 图片 URL', 'pv8');
    await get('效果形状问题（翻页图缺失）', 'pv9');
    await get('不存在的插件', 'nope');
    // 先打包 pv5 再预览：这时走锁里的片段数据（与现读结果相同）
    await request({ port: jsPort, path: '/studio/api/plugins/pv5/pack' }, { method: 'POST', headers: { 'X-SP-Studio': jsKey } });
    await request({ port: csPort, path: '/studio/api/plugins/pv5/pack' }, { method: 'POST', headers: { 'X-SP-Studio': csKey } });
    await get('真骨架（有锁：用锁里的片段数据）', 'pv5');
  }

  jsStudio.close();
  await new Promise((r) => jsServer.close(r));
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
