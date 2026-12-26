// tools/smoke-static-cache.mjs — 静态文件的条件请求 / Range 契约（`server/http/files.js serveFile` 那一整段头）。
//
//   node tools/smoke-static-cache.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3326]
//
// 期望值不是手写常量：进程内用原版 `createRequestHandler` + `createStaticHandler`（同一个 app 目录）起一台
// node:http 服务器（端口 = 主端口 + 1），把**同一条请求**同时打给原版与 C#，逐项比较：
//   状态 / ETag / Last-Modified / Cache-Control / Accept-Ranges / Vary / Content-Type / Content-Range /
//   Content-Length / 体字节。
// 覆盖：强 ETag 的形状、`Last-Modified`、`Accept-Ranges`、`Vary`（可压缩类型即使在 identity 下也有）；
// If-None-Match 304、If-Modified-Since 304、INM 优先于 IMS；Range（前缀 / 后缀 / 开放 / 越界 416 / 多段忽略 /
// 倒序忽略）、If-Range（ETag 命中与不命中、日期命中与不命中）、HEAD 忽略 Range。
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
const port = Number(argOf('--port') || 3326);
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
      headers: { 'Accept-Encoding': 'identity', ...headers },
    }, (res) => {
      const chunks = [];
      res.on('data', (d) => chunks.push(d));
      res.on('end', () => resolve({ status: res.statusCode, headers: res.headers, body: Buffer.concat(chunks) }));
    });
    req.setTimeout(15000, () => req.destroy(new Error('timeout')));
    req.on('error', reject);
    req.end();
  });
}

const HEADERS = ['etag', 'last-modified', 'cache-control', 'accept-ranges', 'vary', 'content-type',
  'content-range', 'content-length', 'content-encoding'];

/** 同一条请求双打，逐项比较（原版是真值）。 */
async function compare(name, rawPath, opts = {}, wantStatus = null) {
  let a, b;
  try { a = await request({ port: jsPort, path: rawPath }, opts); } catch (e) { a = { error: String(e.message) }; }
  try { b = await request({ port, path: rawPath }, opts); } catch (e) { b = { error: String(e.message) }; }
  if (a.error || b.error) {
    check(`${name}：两边都能应答`, false, { js: a.error, cs: b.error });
    return [null, null];
  }
  check(`${name}：状态 ${a.status}`, a.status === b.status && (wantStatus == null || b.status === wantStatus),
    { js: a.status, cs: b.status });
  const diff = {};
  for (const h of HEADERS) {
    const x = a.headers[h] ?? null, y = b.headers[h] ?? null;
    if (x !== y) diff[h] = { js: x, cs: y };
  }
  check(`${name}：头相同（${HEADERS.length} 项）`, Object.keys(diff).length === 0, diff);
  check(`${name}：体逐字节相同（${a.body.length} 字节）`, a.body.equals(b.body),
    { jsLen: a.body.length, csLen: b.body.length });
  return [a, b];
}

const FILE = '/sim/rng.js';

try {
  await new Promise((res) => jsServer.listen(jsPort, '127.0.0.1', res));
  let up = false;
  for (let i = 0; i < 160 && !up; i++) {
    await sleep(400);
    try { up = (await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
  }
  check('服务器起来', up, err.slice(-600));
  if (up) {
    // ---- 基本头 ------------------------------------------------------------------------
    const [plain, plainCs] = await compare('普通静态文件（identity）', FILE, {}, 200);
    const st = fs.statSync(path.join(appDir, 'server', 'sim', 'rng.js'));
    const wantTag = `"${st.size.toString(16)}-${Math.floor(st.mtimeMs).toString(16)}"`;
    check('ETag 是强校验器 "size-mtimeMs"（与磁盘 stat 算出来的同一条）',
      !!plain && plain.headers.etag === wantTag && !plain.headers.etag.startsWith('W/'),
      { got: plain && plain.headers.etag, want: wantTag });
    check('Last-Modified 存在（RFC 1123）', !!plain && /^[A-Z][a-z]{2}, \d{2} [A-Z][a-z]{2} \d{4} \d{2}:\d{2}:\d{2} GMT$/.test(plain.headers['last-modified'] || ''),
      plain && plain.headers['last-modified']);
    check('Accept-Ranges: bytes', !!plain && plain.headers['accept-ranges'] === 'bytes', plain && plain.headers['accept-ranges']);
    check('可压缩类型即使 identity 也带 Vary: Accept-Encoding',
      !!plain && (plain.headers.vary || '').toLowerCase() === 'accept-encoding', plain && plain.headers.vary);
    check('没有 Content-Encoding', !!plainCs && plainCs.headers['content-encoding'] == null, plainCs && plainCs.headers['content-encoding']);

    const tag = plain && plain.headers.etag;
    const lm = plain && plain.headers['last-modified'];

    // ---- 条件请求 ----------------------------------------------------------------------
    await compare('If-None-Match 命中 ⇒ 304', FILE, { headers: { 'If-None-Match': tag } }, 304);
    await compare('If-None-Match 不命中 ⇒ 200', FILE, { headers: { 'If-None-Match': '"nope"' } }, 200);
    await compare('If-Modified-Since（等于 Last-Modified）⇒ 304', FILE, { headers: { 'If-Modified-Since': lm } }, 304);
    await compare('If-Modified-Since（更早）⇒ 200', FILE, { headers: { 'If-Modified-Since': 'Thu, 01 Jan 1970 00:00:00 GMT' } }, 200);
    // INM 优先：INM 不命中 + IMS 命中 ⇒ 200（原版先看 INM）
    await compare('INM 不命中 + IMS 命中 ⇒ 200（INM 优先）', FILE,
      { headers: { 'If-None-Match': '"nope"', 'If-Modified-Since': lm } }, 200);
    // 弱标签也命中（弱比较）
    await compare('If-None-Match 的弱形式也命中 ⇒ 304', FILE,
      { headers: { 'If-None-Match': 'W/' + tag } }, 304);

    // ---- Range -------------------------------------------------------------------------
    const [head10] = await compare('Range: bytes=0-9 ⇒ 206', FILE, { headers: { Range: 'bytes=0-9' } }, 206);
    const full = fs.readFileSync(path.join(appDir, 'server', 'sim', 'rng.js'));
    check('206 的体 = 文件前 10 字节', !!head10 && head10.body.equals(full.subarray(0, 10)), head10 && head10.body.length);
    const [tail10] = await compare('Range: bytes=-10 ⇒ 206（后缀）', FILE, { headers: { Range: 'bytes=-10' } }, 206);
    check('后缀 206 的体 = 文件后 10 字节', !!tail10 && tail10.body.equals(full.subarray(-10)), tail10 && tail10.body.length);
    await compare('Range: bytes=10- ⇒ 206（开放）', FILE, { headers: { Range: 'bytes=10-' } }, 206);
    const [unsat] = await compare('Range 越界 ⇒ 416', FILE, { headers: { Range: 'bytes=999999-' } }, 416);
    check('416 的 Content-Range = bytes */<size>', !!unsat && unsat.headers['content-range'] === `bytes */${full.length}`,
      unsat && unsat.headers['content-range']);
    check('416 不带 ETag / Cache-Control / Last-Modified / Vary',
      !!unsat && unsat.headers.etag == null && unsat.headers['cache-control'] == null
        && unsat.headers['last-modified'] == null && unsat.headers.vary == null,
      unsat && { etag: unsat.headers.etag, cache: unsat.headers['cache-control'],
        lm: unsat.headers['last-modified'], vary: unsat.headers.vary });
    await compare('多段 Range ⇒ 200（忽略）', FILE, { headers: { Range: 'bytes=0-1,3-4' } }, 200);
    await compare('倒序 Range（b<a）⇒ 200（忽略）', FILE, { headers: { Range: 'bytes=9-2' } }, 200);
    await compare('畸形 Range ⇒ 200（忽略）', FILE, { headers: { Range: 'items=0-9' } }, 200);
    await compare('HEAD 忽略 Range ⇒ 200 无体', FILE, { method: 'HEAD', headers: { Range: 'bytes=0-9' } }, 200);

    // ---- If-Range ----------------------------------------------------------------------
    await compare('If-Range（ETag 命中）+ Range ⇒ 206', FILE,
      { headers: { 'If-Range': tag, Range: 'bytes=0-9' } }, 206);
    await compare('If-Range（ETag 不命中）+ Range ⇒ 200 整份', FILE,
      { headers: { 'If-Range': '"nope"', Range: 'bytes=0-9' } }, 200);
    await compare('If-Range（Last-Modified 命中）+ Range ⇒ 206', FILE,
      { headers: { 'If-Range': lm, Range: 'bytes=0-9' } }, 206);
    await compare('If-Range（Last-Modified 不命中）+ Range ⇒ 200', FILE,
      { headers: { 'If-Range': 'Thu, 01 Jan 1970 00:00:00 GMT', Range: 'bytes=0-9' } }, 200);

    // ---- 压缩（`files.js pickEncoding` / `-br`·`-gz` ETag / 压缩后的 Content-Length）------------------
    // 压缩后的**字节**由 zlib / brotli 的实现决定（两边不可能逐字节相同）：这里比的是协议面 —— 选哪个编码、
    // ETag（含后缀）、头、以及「解压之后」的字节。
    const zlib = await import('node:zlib');
    const decode = (body, enc) => (enc === 'br' ? zlib.brotliDecompressSync(body)
      : enc === 'gzip' ? zlib.gunzipSync(body) : body);

    async function compareEncoded(name, url, filePath, accept, wantEncoding) {
      const a = await request({ port: jsPort, path: url }, { headers: { 'Accept-Encoding': accept } });
      const b = await request({ port, path: url }, { headers: { 'Accept-Encoding': accept } });
      const sameHeaders = ['content-type', 'cache-control', 'vary', 'content-encoding', 'etag', 'last-modified', 'accept-ranges']
        .filter((h) => (a.headers[h] ?? null) !== (b.headers[h] ?? null));
      check(`${name}：状态与头相同（Accept-Encoding: ${accept}）`,
        a.status === 200 && b.status === 200 && sameHeaders.length === 0,
        { js: a.status, cs: b.status, diff: sameHeaders.map((h) => [h, a.headers[h] ?? null, b.headers[h] ?? null]),
          jsEnc: a.headers['content-encoding'], csEnc: b.headers['content-encoding'],
          jsTag: a.headers.etag, csTag: b.headers.etag, jsAr: a.headers['accept-ranges'], csAr: b.headers['accept-ranges'] });
      check(`${name}：两边都选了 ${wantEncoding ?? 'identity'}`,
        (a.headers['content-encoding'] ?? null) === wantEncoding
          && (b.headers['content-encoding'] ?? null) === wantEncoding,
        { js: a.headers['content-encoding'] ?? null, cs: b.headers['content-encoding'] ?? null });
      const raw = fs.readFileSync(filePath);
      const dj = decode(a.body, a.headers['content-encoding']);
      const dc = decode(b.body, b.headers['content-encoding']);
      check(`${name}：解压后与磁盘文件逐字节相同`, dj.equals(raw) && dc.equals(raw),
        { js: dj.length, cs: dc.length, file: raw.length });
      if (wantEncoding) {
        check(`${name}：两边都带 Content-Length（压缩后的字节数）`,
          a.headers['content-length'] != null && b.headers['content-length'] != null,
          { js: a.headers['content-length'] ?? null, cs: b.headers['content-length'] ?? null });
        check(`${name}：C# 的 Content-Length = 实际发出的字节数`,
          Number(b.headers['content-length']) === b.body.length,
          { cl: b.headers['content-length'], len: b.body.length });
      }
      return b;
    }

    const rngFile = path.join(appDir, 'server', 'sim', 'rng.js');
    const tinyFile = path.join(appDir, 'public', 'js', 'bootLegacy.js');
    const gzBody = await compareEncoded('gzip', FILE, rngFile, 'gzip', 'gzip');
    await compareEncoded('br', FILE, rngFile, 'br', 'br');
    await compareEncoded('浏览器那条 gzip, deflate, br', FILE, rngFile, 'gzip, deflate, br', 'br');
    await compareEncoded('br 的 q 比 gzip 低', FILE, rngFile, 'gzip;q=0.5, br;q=0.4', 'gzip');
    await compareEncoded('单独的 * 只给 gzip', FILE, rngFile, '*', 'gzip');
    await compareEncoded('x-gzip 也算 gzip', FILE, rngFile, 'x-gzip', 'gzip');
    await compareEncoded('两个 q=0 ⇒ identity', FILE, rngFile, 'br;q=0, gzip;q=0', null);
    await compareEncoded('只接受 identity', FILE, rngFile, 'identity', null);
    await compareEncoded('gzip;q=0 ⇒ identity', FILE, rngFile, 'gzip;q=0', null);
    await compareEncoded('小于 512 字节的文件不压缩', '/js/bootLegacy.js', tinyFile, 'gzip, br', null);

    // gzip 的 ETag 带 -gz，且能拿它 304
    const gzTag = gzBody && gzBody.headers.etag;
    check('gzip 的 ETag 带 -gz 后缀', typeof gzTag === 'string' && gzTag.endsWith('-gz"'), gzTag);
    const js304 = await request({ port: jsPort, path: FILE },
      { headers: { 'Accept-Encoding': 'gzip', 'If-None-Match': gzTag } });
    const cs304 = await request({ port, path: FILE },
      { headers: { 'Accept-Encoding': 'gzip', 'If-None-Match': gzTag } });
    check('gzip 的 ETag 回请求 ⇒ 两边都 304', js304.status === 304 && cs304.status === 304,
      { js: js304.status, cs: cs304.status });
    check('304 不带 Content-Encoding', (js304.headers['content-encoding'] ?? null) === (cs304.headers['content-encoding'] ?? null),
      { js: js304.headers['content-encoding'] ?? null, cs: cs304.headers['content-encoding'] ?? null });

    // HEAD + gzip：无体，但 Content-Length = GET 的压缩后长度
    const headGz = await request({ port, path: FILE }, { method: 'HEAD', headers: { 'Accept-Encoding': 'gzip' } });
    check('HEAD + gzip：无体、Content-Length = GET 的压缩后长度',
      headGz.status === 200 && headGz.body.length === 0
        && Number(headGz.headers['content-length']) === (gzBody ? gzBody.body.length : -1),
      { status: headGz.status, cl: headGz.headers['content-length'], get: gzBody && gzBody.body.length });

    // 带 Range 的 GET 仍是 identity（既有 compare 会把 9 个头与体一起比）
    await compare('Range + Accept-Encoding: gzip ⇒ 仍是不压缩的 206', FILE,
      { headers: { Range: 'bytes=0-9', 'Accept-Encoding': 'gzip' } }, 206);
  }
} finally {
  try { jsServer.close(); } catch { /* 已关闭 */ }
  try { child.kill(); } catch { /* 已退出 */ }
  await exited;
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
