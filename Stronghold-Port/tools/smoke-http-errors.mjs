// tools/smoke-http-errors.mjs — HTTP 错误面契约（`server/http/common.js sendError` + `routes.js` 的三道门 +
// `static.js` / `media.js` 的 404 / 403 / 405）。
//
//   node tools/smoke-http-errors.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3315]
//
// 期望值不是手写的常量：本套件在**进程内**用原版的 `createRequestHandler` + `createStaticHandler` 起一台
// node:http 服务器（端口 = --port + 1），把**同一批请求**同时打给原版处理器与 C#，逐条比较：
//   状态 / `Content-Type` / `Cache-Control` / `Content-Length` / `Allow` / 体字节。
// 覆盖：404（回显路径 / 超过 200 字符不回显）、媒体缺失 404、`/p/`、`/packs/`、`/vs/`、
// `/sim/` 的 404、非升级的 `/ws`、HEAD（只发头）、POST ⇒ 405 + `Allow: GET, HEAD`、地址 > 4096 ⇒ 414。
// **工坊路径不在这里比**：C# 已有 studio（页面 / 301 / 闸门），而这台进程内的原版处理器没挂 studio —— 那条契约
// 由 `tools/smoke-studio.mjs` 按原版 `paths.js` / `gate.js` 判定。
// 另有一条只在 C# 侧断言的 HEAD `/healthz`（`sendJson` 的 HEAD 也带 Content-Length）与错误页不被压缩。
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
const port = Number(argOf('--port') || 3315);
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

/** 原版处理器：`server/http/routes.js` 的 request listener（安全头 + 三道门 + 静态面），进程内起一台服务器。 */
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

/** 裸请求：`path` 原样作为 request-target 写出（可以是超长路径 / 绝对形式地址）。 */
function request(target, { method = 'GET', headers = {} } = {}) {
  return new Promise((resolve, reject) => {
    const req = http.request({
      host: '127.0.0.1', port: target.port, method, path: target.path,
      headers: { 'Accept-Encoding': 'identity', ...headers },
    }, (res) => {
      const chunks = [];
      res.on('data', (d) => chunks.push(d));
      res.on('end', () => resolve({
        status: res.statusCode,
        headers: res.headers,
        body: Buffer.concat(chunks),
      }));
    });
    req.setTimeout(15000, () => req.destroy(new Error('timeout')));
    req.on('error', reject);
    req.end();
  });
}

/** 同一条请求打给两边，逐项比较（原版是真值，C# 是被测）。 */
async function compare(name, rawPath, opts = {}, wantStatus = null) {
  let a, b;
  try { a = await request({ port: jsPort, path: rawPath }, opts); } catch (e) { a = { error: String(e.message) }; }
  try { b = await request({ port, path: rawPath }, opts); } catch (e) { b = { error: String(e.message) }; }
  if (a.error || b.error) {
    check(`${name}：两边都能应答`, false, { js: a.error, cs: b.error });
    return null;
  }
  check(`${name}：状态 ${wantStatus == null ? '相同' : wantStatus}（原版 ${a.status}）`,
    a.status === b.status && (wantStatus == null || b.status === wantStatus), { js: a.status, cs: b.status });
  for (const h of ['content-type', 'cache-control', 'content-length', 'allow', 'content-encoding']) {
    check(`${name}：${h} 相同`, (a.headers[h] ?? null) === (b.headers[h] ?? null),
      { js: a.headers[h] ?? null, cs: b.headers[h] ?? null });
  }
  check(`${name}：体逐字节相同（${a.body.length} 字节）`, a.body.equals(b.body), {
    jsLen: a.body.length, csLen: b.body.length,
    js: a.body.toString('utf8').slice(0, 200), cs: b.body.toString('utf8').slice(0, 200),
  });
  return b;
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
    // ---- 404 页 ------------------------------------------------------------------------
    const notFound = await compare('未知路径 404（回显路径）', '/nope-nothing-here', {}, 404);
    check('404 页是原版模板（<h1>404</h1> + 返回首页）',
      !!notFound && notFound.body.toString('utf8').startsWith('<!doctype html><html lang="zh-CN">')
        && notFound.body.includes(Buffer.from('<h1>404</h1>'))
        && notFound.body.includes(Buffer.from('返回首页 · Back to home')),
      notFound && notFound.body.toString('utf8').slice(0, 160));
    const echoed = await compare('未知路径 404（200 字符刚好回显）', '/' + 'a'.repeat(199), {}, 404);
    check('200 字符的路径回显在 detail 里',
      !!echoed && echoed.body.includes(Buffer.from('opacity:.6')), echoed && echoed.body.toString('utf8').slice(-260));
    const notEchoed = await compare('未知路径 404（201 字符不回显）', '/' + 'a'.repeat(200), {}, 404);
    check('超过 200 字符的路径没有 detail',
      !!notEchoed && !notEchoed.body.includes(Buffer.from('opacity:.6')), notEchoed && notEchoed.body.toString('utf8').slice(-220));

    await compare('深层目录缺失 404', '/no-such-dir/thing.js', {}, 404);
    await compare('媒体缺失 404', '/media/bgm/no-such-track', {}, 404);
    await compare('插件文件 404', '/p/nope/00000000/none.js', {}, 404);
    await compare('语言包文件 404', '/packs/nope/none.json', {}, 404);
    await compare('视觉集 404', '/vs/0000000000000000/overlay.json', {}, 404);
    await compare('Node-only 的模拟文件 404', '/sim/nodedata.js', {}, 404);
    await compare('非升级的 /ws 落回静态面', '/ws', {}, 404);

    // ---- 403（禁止访问）：穿越段 --------------------------------------------------------
    // `..` 会被客户端归一化，所以用编码后的 `%2e%2e`（原版 decode 之后判段是 `..` ⇒ 403）。Kestrel 会把
    // `%2e%2e` 归一化掉，所以 C# 侧按**原始** request-target 再解一次（`StaticSite.DecodedRawPath`）。
    await compare('穿越段 403', '/data/%2e%2e/secret.json', {}, 403);

    // ---- 400：地址解析不了 -------------------------------------------------------------
    await compare('非法百分号编码 ⇒ 400', '/%zz', {}, 400);
    await compare('绝对形式的地址按路径服务', 'http://127.0.0.1:' + port + '/nope', {}, 404);

    // ---- HEAD：只发头，但带 Content-Length --------------------------------------------
    const head404 = await compare('HEAD 未知路径', '/nope-nothing-here', { method: 'HEAD' }, 404);
    check('HEAD 404 没有体、Content-Length 是那份页的长度',
      !!head404 && head404.body.length === 0 && Number(head404.headers['content-length']) > 0, head404 && head404.headers);
    const head200 = await request({ port, path: '/nope-nothing-here' }, {});
    const getLen = Number(head200.headers['content-length']);
    check('HEAD 的 Content-Length 与 GET 的体长一致',
      !!head404 && Number(head404.headers['content-length']) === getLen, { head: head404 && head404.headers['content-length'], get: getLen });

    // ---- 405：Allow: GET, HEAD --------------------------------------------------------
    await compare('POST /healthz ⇒ 405', '/healthz', { method: 'POST' }, 405);
    await compare('POST 未知路径 ⇒ 405', '/nope', { method: 'POST' }, 405);
    await compare('DELETE /data.js ⇒ 405', '/data.js', { method: 'DELETE' }, 405);

    // ---- 414：地址长于 4096 -----------------------------------------------------------
    await compare('地址 4096 字符（不超限）⇒ 404', '/' + 'a'.repeat(4095), {}, 404);
    await compare('地址 4097 字符 ⇒ 414', '/' + 'a'.repeat(4096), {}, 414);

    // ---- HEAD /healthz（C# 侧；`sendJson` 的 HEAD 也带 Content-Length）------------------
    const healthGet = await request({ port, path: '/healthz' });
    const healthHead = await request({ port, path: '/healthz' }, { method: 'HEAD' });
    check('HEAD /healthz 没有体、Content-Length = GET 体长',
      healthHead.status === 200 && healthHead.body.length === 0
        && Number(healthHead.headers['content-length']) === healthGet.body.length,
      { status: healthHead.status, head: healthHead.headers['content-length'], get: healthGet.body.length });
    check('HEAD /healthz 也是 application/json + no-store',
      healthHead.headers['content-type'] === 'application/json; charset=utf-8'
        && healthHead.headers['cache-control'] === 'no-store', healthHead.headers);

    // ---- 错误页不压缩（原版 sendError 直接 writeHead，绕过 files.js 的压缩）-------------
    const gz = await request({ port, path: '/nope-nothing-here' }, { headers: { 'Accept-Encoding': 'gzip, br' } });
    check('错误页不被压缩（没有 Content-Encoding）', gz.headers['content-encoding'] == null, gz.headers['content-encoding'] ?? null);

    // ---- 安全头仍在（与 common.js setSecurityHeaders 一致）------------------------------
    const sec = await request({ port, path: '/nope-nothing-here' });
    check('错误页也带 nosniff / referrer',
      sec.headers['x-content-type-options'] === 'nosniff' && sec.headers['referrer-policy'] === 'same-origin',
      { nosniff: sec.headers['x-content-type-options'], referrer: sec.headers['referrer-policy'] });
  }
} finally {
  try { jsServer.close(); } catch { /* 已关闭 */ }
  try { child.kill(); } catch { /* 已退出 */ }
  await exited;
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
