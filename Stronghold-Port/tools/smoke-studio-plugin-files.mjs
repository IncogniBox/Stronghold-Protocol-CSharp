// tools/smoke-studio-plugin-files.mjs — 插件文件夹里的文件：
//   GET/HEAD /studio/api/plugins/<id>/(files/<path> | f/<hash8>/<path>)
// （`server/studio/index.js` 的 `servePluginFile` + `files.js` 的 `root/resolve/stat` + `http/files.js serveFile`）。
//
//   node tools/smoke-studio-plugin-files.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3338]
//
// 期望值来自原版：同一个临时 app 上进程内起原版 `createStudio().handle`（假 registry），同一个请求打给它和 C#，
// 比较状态、这些头（Content-Type / Cache-Control / ETag / Last-Modified / Content-Length / Vary / sandbox 头）
// 与体字节；压缩响应只比解压后的字节。
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import http from 'node:http';
import path from 'node:path';
import zlib from 'node:zlib';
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
const port = Number(argOf('--port') || 3338);

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

function request(target, { method = 'GET', headers = {} } = {}) {
  return new Promise((resolve, reject) => {
    const req = http.request({ host: '127.0.0.1', port: target.port, method, path: target.path,
      headers: { 'Accept-Encoding': 'identity', ...headers } }, (res) => {
      const chunks = [];
      res.on('data', (d) => chunks.push(d));
      res.on('end', () => resolve({ status: res.statusCode, headers: res.headers, body: Buffer.concat(chunks) }));
    });
    req.setTimeout(20000, () => req.destroy(new Error('timeout')));
    req.on('error', reject);
    req.end();
  });
}

const HEADERS = ['content-type', 'cache-control', 'etag', 'last-modified', 'content-length', 'vary',
  'x-frame-options', 'content-security-policy', 'cross-origin-resource-policy', 'content-encoding'];
const pick = (h, exclude = []) => Object.fromEntries(HEADERS.filter((k) => !exclude.includes(k))
  .map((k) => [k, h[k] === undefined ? null : h[k]]));

const children = [];
try {
  // 临时 app：public/data/packs 是 junction，plugins/ 是自己的
  const tmpApp = path.resolve('artifacts', 'studio-plugin-files-app');
  fs.rmSync(tmpApp, { recursive: true, force: true });
  fs.mkdirSync(tmpApp, { recursive: true });
  for (const name of ['public', 'data', 'packs']) {
    const target = path.join(appDir, name);
    if (fs.existsSync(target)) fs.symlinkSync(target, path.join(tmpApp, name), 'junction');
  }
  const pluginsDir = path.join(tmpApp, 'plugins');
  const write = (id, rel, data) => {
    const abs = path.join(pluginsDir, id, ...rel.split('/'));
    fs.mkdirSync(path.dirname(abs), { recursive: true });
    fs.writeFileSync(abs, data);
  };
  // 2000 字节：超过压缩阈值（512）
  const png = Buffer.alloc(2000);
  for (let i = 0; i < png.length; i++) png[i] = (i * 37) % 256;
  for (const id of ['aaa', 'bbb', 'ccc']) fs.mkdirSync(path.join(pluginsDir, id), { recursive: true });
  write('aaa', 'avatar.png', png);
  write('aaa', 'notes.md', '# 说明\n\n中文内容。\n'.repeat(40));
  write('aaa', 'model.skel', Buffer.from([1, 2, 3, 4, 5]));
  write('aaa', 'data.json', JSON.stringify({ hello: '世界' }, null, 2));
  write('aaa', 'plugin.lock.json', JSON.stringify({ lock: 1 }));
  write('aaa', 'page.html', '<h1>no</h1>');
  write('aaa', 'run.js', 'console.log(1)');
  write('aaa', 'p ic.png', png.subarray(0, 100));
  write('aaa', 'sub/pic.png', png.subarray(0, 120));
  write('bbb', 'inner.txt', 'inner');
  // ccc/linkdir：指向 app/public 的 junction（路径中段是链接 ⇒ 403）
  fs.symlinkSync(path.join(appDir, 'public'), path.join(pluginsDir, 'ccc', 'linkdir'), 'junction');

  const registry = {
    plugins: () => [], report: () => ({ skipped: [], warnings: [] }), rescan() {},
    vanillaAssets: () => ({ manifest: null, sha256: null }), plugin: () => null, pluginIndex: () => ({ plugins: [] }),
  };
  const { createStudio } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'index.js')).href);
  const jsStudio = createStudio({
    publicDir: path.join(tmpApp, 'public'), pluginsDir, dataDir: path.join(tmpApp, 'data'),
    registry, mode: 'lan', log: { info() {}, warn() {}, error() {} },
  });
  const jsPort = port;
  const jsServer = http.createServer((req, res) => {
    const i = req.url.indexOf('?');
    const raw = i >= 0 ? req.url.slice(0, i) : req.url;
    const q = i >= 0 ? req.url.slice(i + 1) : '';
    jsStudio.handle(req, res, raw, q).catch(() => res.destroy());
  });
  await new Promise((r) => jsServer.listen(jsPort, '127.0.0.1', r));

  const csPort = port + 1;
  const child = spawn('dotnet', [dll, '--app', tmpApp, '--host', '127.0.0.1', '--port', String(csPort)],
    { stdio: ['ignore', 'pipe', 'pipe'] });
  children.push(child);
  let err = '';
  child.stderr.on('data', (d) => { err += String(d); });
  let up = false;
  for (let i = 0; i < 160 && !up; i++) {
    await sleep(400);
    try { up = (await fetch(`http://127.0.0.1:${csPort}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
  }
  check('服务器起来', up, err.slice(-600));

  const same = async (label, p, opts = {}, { decompress = false } = {}) => {
    const a = await request({ port: jsPort, path: p }, opts);
    const b = await request({ port: csPort, path: p }, opts);
    // 压缩后的字节由 zlib / brotli 的实现决定：Content-Length 不比，其余协议头 + 解压后的体比。
    const exclude = decompress ? ['content-length'] : [];
    const okStatus = a.status === b.status;
    const okHeads = JSON.stringify(pick(a.headers, exclude)) === JSON.stringify(pick(b.headers, exclude));
    let okBody = a.body.equals(b.body);
    if (decompress) {
      const un = (r) => {
        if (r.headers['content-encoding'] === 'gzip') return zlib.gunzipSync(r.body);
        if (r.headers['content-encoding'] === 'br') return zlib.brotliDecompressSync(r.body);
        return r.body;
      };
      okBody = un(a).equals(un(b));
    }
    check(`${label}：${a.status} + 头 + 体${decompress ? '（解压后）' : ''} 相同`,
      okStatus && okHeads && okBody,
      { status: [a.status, b.status], js: pick(a.headers), cs: pick(b.headers),
        len: [a.body.length, b.body.length], body: okBody ? null : [a.body.toString('utf8').slice(0, 200), b.body.toString('utf8').slice(0, 200)] });
  };

  if (up) {
    await same('identity：avatar.png', '/studio/api/plugins/aaa/files/avatar.png');
    await same('identity：notes.md（中文 / 可压缩但不压）', '/studio/api/plugins/aaa/files/notes.md');
    await same('identity：model.skel（MIME 之外的类型但 .skel 放行）', '/studio/api/plugins/aaa/files/model.skel');
    await same('identity：data.json', '/studio/api/plugins/aaa/files/data.json');
    await same('identity：plugin.lock.json（.json 也放行）', '/studio/api/plugins/aaa/files/plugin.lock.json');
    await same('identity：sub/pic.png', '/studio/api/plugins/aaa/files/sub/pic.png');
    await same('identity：文件名带空格（%20）', '/studio/api/plugins/aaa/files/p%20ic.png');
    await same('identity：f/<hash8>/<path> 忽略哈希段', '/studio/api/plugins/aaa/f/0123abcd/avatar.png');
    await same('Range：bytes=0-9', '/studio/api/plugins/aaa/files/avatar.png', { headers: { Range: 'bytes=0-9' } });
    await same('HEAD：无体、与 GET 同样的头', '/studio/api/plugins/aaa/files/avatar.png', { method: 'HEAD' });
    await same('gzip：协议头相同、解压后相同', '/studio/api/plugins/aaa/files/notes.md',
      { headers: { 'Accept-Encoding': 'gzip' } }, { decompress: true });
    await same('br：协议头相同、解压后相同', '/studio/api/plugins/aaa/files/notes.md',
      { headers: { 'Accept-Encoding': 'br, gzip' } }, { decompress: true });

    await same('不放行：page.html（.html 不是工坊写的类型）', '/studio/api/plugins/aaa/files/page.html');
    await same('不放行：run.js（.js）', '/studio/api/plugins/aaa/files/run.js');
    await same('文件不在：nope.png', '/studio/api/plugins/aaa/files/nope.png');
    await same('路径中段是链接：ccc/linkdir/inner.txt', '/studio/api/plugins/ccc/files/linkdir/inner.txt');
    await same('大写 id：PLUGIN_ID 400', '/studio/api/plugins/AAA/files/avatar.png');
    await same('不存在的插件：PLUGIN_UNKNOWN 404', '/studio/api/plugins/zzz/files/avatar.png');
    await same('超长 id：参数截 40', '/studio/api/plugins/' + 'a'.repeat(50) + '/files/inner.txt');
  }

  jsStudio.close();
  await new Promise((r) => jsServer.close(r));
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
