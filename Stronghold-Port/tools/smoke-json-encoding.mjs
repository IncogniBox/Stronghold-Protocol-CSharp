// tools/smoke-json-encoding.mjs — 「字节缓冲 / JSON」那一层的压缩策略：
//   * `common.js sendJson` 与那些 `writeHead` 直出（`/healthz`、`/api/*`、`/packs/index.json`、`/plugins/index.json`、
//     `/mods/*` 的清单与文件、`/data.js`…）在 JS 里**从不压缩** ⇒ C# 也不许压；
//   * `files.js serveBuffer`（`/data/assets.json` 这类素材视图）**要压缩**，ETag 带 `-br` / `-gz` 后缀，`Vary` 恒在。
//
//   node tools/smoke-json-encoding.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3328]
//
// 期望值来自原版：进程内 `createRequestHandler` + `createStaticHandler`（同一个 app 目录）起 node:http
// （端口 = 主端口 + 1），同一条请求双打，比较状态 / 头 / 体。
import { spawn } from 'node:child_process';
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
const port = Number(argOf('--port') || 3328);
const jsPort = port + 1;

const noop = () => {};
const log = { info: noop, warn: noop, error: noop, debug: noop };
const { createRequestHandler } = await import(pathToFileURL(path.join(appDir, 'server', 'http', 'routes.js')).href);
const { createStaticHandler } = await import(pathToFileURL(path.join(appDir, 'server', 'http', 'static.js')).href);

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const serveStatic = createStaticHandler({
  publicDir: path.join(appDir, 'public'),
  dataDir: path.join(appDir, 'data'),
  sharedDir: path.join(appDir, 'shared'),
  simDir: path.join(appDir, 'server', 'sim'),
  log,
});
const jsHandler = createRequestHandler({ serveStatic, health: {}, log, publicDir: path.join(appDir, 'public') });
const jsServer = http.createServer(jsHandler);

const child = spawn('dotnet', [dll, '--app', appDir, '--host', '127.0.0.1', '--port', String(port)],
  { stdio: ['ignore', 'pipe', 'pipe'] });
let err = '';
child.stderr.on('data', (d) => { err += String(d); });
const exited = new Promise((res) => child.on('exit', (code) => res(code)));

function request(target, { method = 'GET', headers = {} } = {}) {
  return new Promise((resolve, reject) => {
    const req = http.request({
      host: '127.0.0.1', port: target.port, method, path: target.path,
      headers: { 'Accept-Encoding': 'gzip, br', ...headers },
    }, (res) => {
      const chunks = [];
      res.on('data', (d) => chunks.push(d));
      res.on('end', () => resolve({ status: res.statusCode, headers: res.headers, body: Buffer.concat(chunks) }));
    });
    req.setTimeout(20000, () => req.destroy(new Error('timeout')));
    req.on('error', reject);
    req.end();
  });
}

try {
  await new Promise((res) => jsServer.listen(jsPort, '127.0.0.1', res));
  let up = false;
  for (let i = 0; i < 160 && !up; i++) {
    await sleep(400);
    try { up = (await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
  }
  check('服务器起来', up, err.slice(-600));
  if (up) {
    // ---- sendJson / writeHead 直出：一律不压缩 -----------------------------------------
    // `/healthz`、`/api/rooms`、`/mods/*` 需要真实的 lobby / mods 装配，这台进程内的原版处理器没有它们
    // （会 500 / 404），所以这几条只在 C# 侧断言「没有 Content-Encoding」—— 原版那一条由源码钉死
    // （`common.js sendJson` 与 `mods.js handleFile` 都是 writeHead 直出，从不压缩）。
    for (const p of ['/healthz', '/api/rooms', '/mods/catalog.json', '/mods/panels.json']) {
      const b = await request({ port, path: p });
      check(`${p}：C# 不压缩（没有 Content-Encoding）`,
        b.status === 200 && (b.headers['content-encoding'] ?? null) === null,
        { status: b.status, enc: b.headers['content-encoding'] ?? null });
    }
    const rawPaths = ['/packs/index.json', '/plugins/index.json', '/data.js'];
    for (const p of rawPaths) {
      const a = await request({ port: jsPort, path: p });
      const b = await request({ port, path: p });
      check(`${p}：两边都是 200 且**没有** Content-Encoding`,
        a.status === 200 && b.status === 200
          && (a.headers['content-encoding'] ?? null) === null && (b.headers['content-encoding'] ?? null) === null,
        { js: a.status, cs: b.status, jsEnc: a.headers['content-encoding'] ?? null, csEnc: b.headers['content-encoding'] ?? null });
      check(`${p}：Content-Type / Cache-Control 相同`,
        (a.headers['content-type'] ?? null) === (b.headers['content-type'] ?? null)
          && (a.headers['cache-control'] ?? null) === (b.headers['cache-control'] ?? null),
        { js: [a.headers['content-type'], a.headers['cache-control']],
          cs: [b.headers['content-type'], b.headers['cache-control']] });
      if (p === '/api/rooms' || p === '/packs/index.json' || p === '/data.js') {
        check(`${p}：体逐字节相同`, a.body.equals(b.body), { js: a.body.length, cs: b.body.length });
      }
    }

    // ---- serveBuffer（素材视图）：压缩 + 带后缀的 ETag ---------------------------------
    // 视图要等素材索引就绪；视图的 ETag 是 `"<16 hex>"`（文件名不是），普通文件的 ETag 里带 `-`。
    let view = null;
    for (let i = 0; i < 40 && !view; i++) {
      const r = await request({ port, path: '/data/assets.json' }, { headers: { 'Accept-Encoding': 'identity' } });
      const tag = r.headers.etag || '';
      if (r.status === 200 && /^"[0-9a-f]{16}"$/.test(tag)) view = { identity: r, tag };
      else await sleep(500);
    }
    check('/data/assets.json 的素材视图就绪（ETag 是内容哈希）', !!view, view);
    if (view) {
      const gz = await request({ port, path: '/data/assets.json' }, { headers: { 'Accept-Encoding': 'gzip' } });
      check('视图 + gzip：Content-Encoding: gzip、ETag 带 -gz、Vary 恒在',
        gz.headers['content-encoding'] === 'gzip'
          && (gz.headers.etag || '').endsWith('-gz"')
          && (gz.headers.vary || '').toLowerCase() === 'accept-encoding',
        { enc: gz.headers['content-encoding'], etag: gz.headers.etag, vary: gz.headers.vary });
      check('视图 + gzip：Content-Length = 实际发出的字节数',
        Number(gz.headers['content-length']) === gz.body.length,
        { cl: gz.headers['content-length'], len: gz.body.length });
      const zlib = await import('node:zlib');
      check('视图 + gzip：解压后与 identity 那份逐字节相同',
        zlib.gunzipSync(gz.body).equals(view.identity.body),
        { gz: gz.body.length, identity: view.identity.body.length });
      const back = await request({ port, path: '/data/assets.json' },
        { headers: { 'Accept-Encoding': 'gzip', 'If-None-Match': gz.headers.etag } });
      check('视图 + gzip 的 ETag 回请求 ⇒ 304 且不带 Content-Encoding',
        back.status === 304 && (back.headers['content-encoding'] ?? null) === null, back.status);
      check('视图的 identity ETag = gzip ETag 去掉 -gz', gz.headers.etag === view.tag.slice(0, -1) + '-gz"',
        { identity: view.tag, gzip: gz.headers.etag });
    }
  }
} finally {
  try { jsServer.close(); } catch { /* 已关闭 */ }
  try { child.kill(); } catch { /* 已退出 */ }
  await exited;
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
