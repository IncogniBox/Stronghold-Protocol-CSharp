// tools/smoke-studio-zip.mjs — 下载插件文件夹：`GET/HEAD /studio/api/plugins/<id>/zip`
// （`index.js` + `pack.js zipPlugin` + `zip.js zipFiles`）。
//
//   node tools/smoke-studio-zip.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3363]
//
// 两份同样的临时 app：原版 createStudio 跑 A、C# 跑 B。
// 注意：.NET 与 Node 的 zlib 解压算法相同但压缩字节不同，所以**体不逐字节比**；比状态 / 头 / 文件名，
// 再用原版的 `unzipFiles` 把两边的 zip 解开，逐条比条目名与内容（这才是真正的等价性）。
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
const port = Number(argOf('--port') || 3363);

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
    req.setTimeout(30000, () => req.destroy(new Error('timeout')));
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

const manifest = (id, version) => JSON.stringify({
  manifest: 2, id, name: { zh: '打包', en: 'Zip' }, version, app: '>=0.3.0 <0.4.0',
  api: 1, class: 'content', scope: ['room'], sourceLang: 'zh', license: 'CC0-1.0',
});

function seedPlugin(root, id, version) {
  const dir = path.join(root, 'plugins', id);
  fs.mkdirSync(path.join(dir, 'data'), { recursive: true });
  fs.mkdirSync(path.join(dir, 'img'), { recursive: true });
  fs.mkdirSync(path.join(dir, 'audio'), { recursive: true });
  fs.writeFileSync(path.join(dir, 'plugin.json'), manifest(id, version));
  fs.writeFileSync(path.join(dir, 'README.md'), '# ' + id + '\n' + 'x'.repeat(500));
  fs.writeFileSync(path.join(dir, 'data', 'a.json'), JSON.stringify({ entries: [{ id: 'a', n: 1 }] }));
  // 已压缩类型：zipFiles 原样存放
  const png = Buffer.concat([Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]), Buffer.alloc(200, 7)]);
  fs.writeFileSync(path.join(dir, 'img', 'pic.png'), png);
  fs.writeFileSync(path.join(dir, 'audio', 'tone.mp3'), Buffer.alloc(300, 3));
  // 链接：不跟随、不进 zip
  const target = path.join(root, '_zip-target');
  fs.mkdirSync(target, { recursive: true });
  fs.writeFileSync(path.join(target, 'secret.txt'), 'never zipped');
  fs.symlinkSync(target, path.join(dir, 'link-dir'), 'junction');
}

const children = [];
try {
  const appJs = path.resolve('artifacts', 'studio-zip-js');
  const appCs = path.resolve('artifacts', 'studio-zip-cs');
  makeApp(appJs);
  makeApp(appCs);

  const { unzipFiles } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'zip.js')).href);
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

  if (up && jsKey && csKey) {
    seedPlugin(appJs, 'zip-one', '1.2.3');
    seedPlugin(appCs, 'zip-one', '1.2.3');
    // 版本读不出来 → 0.0.0
    for (const root of [appJs, appCs]) {
      const dir = path.join(root, 'plugins', 'zip-bad');
      fs.mkdirSync(dir, { recursive: true });
      fs.writeFileSync(path.join(dir, 'plugin.json'), '{"version":"1/2/3"}');
      fs.writeFileSync(path.join(dir, 'x.txt'), 'x');
    }

    const get = (which, id) => request({ port: which === 'js' ? jsPort : csPort, path: '/studio/api/plugins/' + id + '/zip' });
    const head = (which, id) => request({ port: which === 'js' ? jsPort : csPort, path: '/studio/api/plugins/' + id + '/zip' }, { method: 'HEAD' });

    const a = await get('js', 'zip-one');
    const b = await get('cs', 'zip-one');
    check('zip-one：200 + Content-Type 相同', a.status === 200 && b.status === 200
      && a.headers['content-type'] === b.headers['content-type'], { a: [a.status, a.headers['content-type']], b: [b.status, b.headers['content-type']] });
    check('zip-one：Content-Disposition 相同（文件名 - 版本.zip）',
      a.headers['content-disposition'] === b.headers['content-disposition']
      && /zip-one-1\.2\.3\.zip/.test(a.headers['content-disposition'] || ''),
      { a: a.headers['content-disposition'], b: b.headers['content-disposition'] });
    let ua = null, ub = null, unzipError = null;
    try { ua = unzipFiles(a.body); ub = unzipFiles(b.body); } catch (e) { unzipError = String(e && e.message); }
    check('zip-one：两边都是合法 zip', !!ua && !!ub, { unzipError });
    if (ua && ub) {
      const ea = ua.map((x) => x.name + ':' + x.data.length + ':' + crypto.createHash('sha256').update(x.data).digest('hex'));
      const eb = ub.map((x) => x.name + ':' + x.data.length + ':' + crypto.createHash('sha256').update(x.data).digest('hex'));
      check('zip-one：条目名 / 内容相同（解压后逐条）', ea.join('\n') === eb.join('\n'), { a: ea, b: eb });
      check('zip-one：条目按名字排序', ua.map((x) => x.name).join('\n') === [...ua.map((x) => x.name)].sort().join('\n'),
        { names: ua.map((x) => x.name) });
      check('zip-one：不长出链接 / 点文件', !ua.some((x) => x.name.includes('link-dir') || x.name.includes('secret')), { names: ua.map((x) => x.name) });
    }

    const ah = await head('js', 'zip-one');
    const bh = await head('cs', 'zip-one');
    check('HEAD zip：200 + 同一 Content-Type + 空正文',
      ah.status === 200 && bh.status === 200 && ah.headers['content-type'] === bh.headers['content-type']
      && ah.body.length === 0 && bh.body.length === 0,
      { a: [ah.status, ah.headers['content-type'], ah.body.length], b: [bh.status, bh.headers['content-type'], bh.body.length] });

    const ca = await get('js', 'zip-bad');
    const cb = await get('cs', 'zip-bad');
    check('版本非法 → 文件名用 0.0.0',
      ca.status === 200 && cb.status === 200 && ca.headers['content-disposition'] === cb.headers['content-disposition']
      && /zip-bad-0\.0\.0\.zip/.test(ca.headers['content-disposition'] || ''),
      { a: ca.headers['content-disposition'], b: cb.headers['content-disposition'] });

    const ma = await get('js', 'no-such-zip');
    const mb = await get('cs', 'no-such-zip');
    let at = -1;
    if (!ma.body.equals(mb.body)) {
      const n = Math.min(ma.body.length, mb.body.length);
      for (let i = 0; i < n; i++) if (ma.body[i] !== mb.body[i]) { at = i; break; }
      if (at < 0 && ma.body.length !== mb.body.length) at = n;
    }
    check('不存在的插件：' + ma.status + ' + 体逐字节相同', ma.status === mb.status && ma.body.equals(mb.body),
      { status: [ma.status, mb.status], diff: at, js: ma.body.toString('utf8').slice(0, 300), cs: mb.body.toString('utf8').slice(0, 300) });
  }

  jsStudio.close();
  await new Promise((r) => jsServer.close(r));
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
