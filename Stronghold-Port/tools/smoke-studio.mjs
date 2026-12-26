// tools/smoke-studio.mjs — 插件工坊的**入口与闸门**（`server/studio/paths.js` + `gate.js` + `index.js` 的 `handle` /
// `servePage`）。Studio 的 37 条 API 路由已全部移植，本套件仍以页面 / 入口语义与 `info` 字节对拍为主。
//
//   node tools/smoke-studio.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3317]
//
// 期望值取自原版代码：进程内 `import()` `gate.js` 的 `studioAllowed` / `studioMode` / `extraHosts` 与 `paths.js` 的
// `isStudioPath`，用同一个假请求（对端 127.0.0.1 + 同一组头）算出「该不该放行」，再要求 C# 的状态与它一致：
//   闸门放行 + 逐字拼写 ⇒ 页面 200（`/studio` 本身是 301）；其余一律那张 404 页。
// 覆盖：四种服务（默认 lan / SP_STUDIO=local / SP_STUDIO=off / SP_STUDIO_HOSTS）× 页面文件、HEAD、301、
// Host 名字矩阵、八个转发头矩阵、拼写矩阵（大小写 / 双斜杠 / 百分号编码 / `..`）。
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
const port = Number(argOf('--port') || 3317);
const pageDir = path.join(appDir, 'public', 'studio');

const { studioAllowed, studioMode, extraHosts } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'gate.js')).href);
const { isStudioPath } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'paths.js')).href);

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

/** 起一台 C# 服务器；`envs` 只作用于这个子进程。 */
async function start(p, envs = {}) {
  const child = spawn('dotnet', [dll, '--app', appDir, '--host', '127.0.0.1', '--port', String(p)], {
    stdio: ['ignore', 'pipe', 'pipe'],
    env: { ...process.env, ...envs },
  });
  child.data = '';
  child.stdout.on('data', (d) => { child.data += String(d); });
  child.stderr.on('data', (d) => { child.data += String(d); });
  child.exited = new Promise((res) => child.on('exit', (code) => res(code)));
  for (let i = 0; i < 160; i++) {
    await sleep(400);
    try { if ((await fetch(`http://127.0.0.1:${p}/healthz`, { cache: 'no-store' })).ok) return child; } catch { /* 还没起来 */ }
  }
  throw new Error('服务器没起来: ' + child.data.slice(-400));
}

/** 裸请求：`headers` 里给的 Host 会覆盖默认的那一条。 */
function request(p, rawPath, { method = 'GET', headers = {} } = {}) {
  return new Promise((resolve, reject) => {
    const req = http.request({ host: '127.0.0.1', port: p, method, path: rawPath, headers: { 'Accept-Encoding': 'identity', ...headers } },
      (res) => {
        const chunks = [];
        res.on('data', (d) => chunks.push(d));
        res.on('end', () => resolve({ status: res.statusCode, headers: res.headers, body: Buffer.concat(chunks) }));
      });
    req.setTimeout(15000, () => req.destroy(new Error('timeout')));
    req.on('error', reject);
    req.end();
  });
}

/** node 的 `req.headers` 是小写键名：喂给原版闸门的假请求也要小写。 */
const lowerKeys = (h) => Object.fromEntries(Object.entries(h).map(([k, v]) => [k.toLowerCase(), v]));

/** 原版闸门的判定：对端 127.0.0.1 + 同一组头（Host 缺省是 127.0.0.1:port）。 */
const allowedByJs = (envs, headers, p) => studioAllowed(
  { socket: { remoteAddress: '127.0.0.1' }, headers: { host: `127.0.0.1:${p}`, ...lowerKeys(headers) } },
  { mode: studioMode(envs), hosts: extraHosts(envs) }).ok;

const children = [];
try {
  // ---- 默认（lan）--------------------------------------------------------------------
  const p1 = port;
  children.push(await start(p1));
  const expectAllowed = allowedByJs({ SP_STUDIO: undefined, SP_STUDIO_HOSTS: undefined }, {}, p1);
  check('默认模式对本机放行（原版闸门同判）', expectAllowed === true, expectAllowed);

  const pages = [['/studio/', 'index.html', 'text/html; charset=utf-8'],
    ['/studio/studio.css', 'studio.css', 'text/css; charset=utf-8'],
    ['/studio/js/api.js', 'js/api.js', 'text/javascript; charset=utf-8'],
    ['/studio/console.html', 'console.html', 'text/html; charset=utf-8']];
  for (const [url, file, type] of pages) {
    const r = await request(p1, url);
    const bytes = fs.readFileSync(path.join(pageDir, file));
    check(`${url} ⇒ 200 且与磁盘上的页面文件逐字节相同`,
      r.status === 200 && r.body.equals(bytes), { status: r.status, len: r.body.length, want: bytes.length });
    check(`${url} 的 Content-Type / Cache-Control / X-Frame-Options / CSP`,
      r.headers['content-type'] === type && r.headers['cache-control'] === 'no-cache'
        && r.headers['x-frame-options'] === 'DENY'
        && r.headers['content-security-policy'] === "frame-ancestors 'none'",
      { type: r.headers['content-type'], cache: r.headers['cache-control'],
        xfo: r.headers['x-frame-options'], csp: r.headers['content-security-policy'] });
  }

  const headPage = await request(p1, '/studio/', { method: 'HEAD' });
  const indexLen = fs.readFileSync(path.join(pageDir, 'index.html')).length;
  check('HEAD /studio/：只发头、Content-Length 是页面长度',
    headPage.status === 200 && headPage.body.length === 0 && Number(headPage.headers['content-length']) === indexLen,
    { status: headPage.status, len: headPage.body.length, cl: headPage.headers['content-length'], want: indexLen });

  const redirect = await request(p1, '/studio');
  check('`/studio` ⇒ 301 `/studio/`（no-cache、空体）',
    redirect.status === 301 && redirect.headers.location === '/studio/'
      && redirect.headers['cache-control'] === 'no-cache' && redirect.body.length === 0,
    { status: redirect.status, location: redirect.headers.location, cache: redirect.headers['cache-control'] });
  const redirectQ = await request(p1, '/studio?a=b&c=1');
  check('`/studio?...` 的 301 带上原查询串', redirectQ.status === 301 && redirectQ.headers.location === '/studio/?a=b&c=1',
    { status: redirectQ.status, location: redirectQ.headers.location });

  for (const [url, why] of [['/studio/nope.js', '页面文件不在'], ['/studio/index.txt', '类型不在白名单'],
    ['/studio/../index.html', '页面路径不许点段']]) {
    const r = await request(p1, url);
    check(`${url} ⇒ 404 页（${why}）`, r.status === 404 && r.body.toString('utf8').includes('<h1>404</h1>'),
      { status: r.status, body: r.body.toString('utf8').slice(0, 80) });
  }
  const echo = await request(p1, '/STUDIO/index.html');
  check('另一个大小写：404 页并回显原始路径',
    echo.status === 404 && echo.body.includes(Buffer.from('/STUDIO/index.html')),
    { status: echo.status, body: echo.body.toString('utf8').slice(0, 200) });

  // ---- 拼写矩阵：全部按原版 isStudioPath + 逐字拼写判定 ------------------------------
  const spellings = ['/studio/', '/studio', '/STUDIO/index.html', '//studio/index.html', '/%73tudio/index.html',
    '/studio./index.html', '/Studio/Studio.css'];
  for (const s of spellings) {
    const studioPath = isStudioPath(s);
    const exact = s === '/studio' || s.startsWith('/studio/');
    const want = !studioPath || !exact ? 404 : (s === '/studio' ? 301 : s === '/studio/' ? 200 : 404);
    const r = await request(p1, s);
    check(`拼写 ${s} ⇒ ${want}（原版 isStudioPath=${studioPath}、逐字=${exact}）`, r.status === want,
      { status: r.status, want });
  }

  // ---- Host 名字矩阵 ------------------------------------------------------------------
  const hosts = [{ host: 'evil.example.com' }, { host: 'mymachine' }, { host: 'studio.lan' },
    { host: 'studio.home.arpa' }, { host: 'box.internal' }, { host: `10.0.0.5:${p1}` },
    { host: `localhost:${p1}` }, { host: '8.8.8.8' }, { host: 'dotted.name.example' }];
  for (const h of hosts) {
    const allowed = allowedByJs({}, h, p1);
    const r = await request(p1, '/studio/', { headers: { Host: h.host } });
    const want = allowed ? 200 : 404;
    check(`Host ${h.host} ⇒ ${want}（原版闸门 ${allowed ? '放行' : '拒绝'}）`, r.status === want,
      { status: r.status, want });
  }

  // ---- 转发头矩阵（一条公开地址就拒绝，读不出来也拒绝）--------------------------------
  const forwards = [{ 'X-Forwarded-For': '8.8.8.8' }, { 'X-Forwarded-For': '127.0.0.1' },
    { 'X-Forwarded-For': '10.0.0.1, 8.8.8.8' }, { 'X-Real-IP': '8.8.8.8' },
    { 'CF-Connecting-IP': '10.1.2.3' }, { 'True-Client-IP': '192.168.1.1' },
    { Forwarded: 'for=8.8.8.8' }, { Forwarded: 'for=unknown' }, { Forwarded: 'proto=https' },
    { 'X-Client-IP': '172.16.0.9' }, { 'X-Cluster-Client-IP': '203.0.113.7' }, { 'Fastly-Client-IP': '198.51.100.2' }];
  for (const h of forwards) {
    const allowed = allowedByJs({}, h, p1);
    const r = await request(p1, '/studio/', { headers: h });
    const want = allowed ? 200 : 404;
    check(`转发头 ${JSON.stringify(h)} ⇒ ${want}（原版闸门 ${allowed ? '放行' : '拒绝'}）`, r.status === want,
      { status: r.status, want });
  }

  // ---- SP_STUDIO=local：只认回环 ------------------------------------------------------
  const p2 = port + 1;
  const localEnv = { SP_STUDIO: 'local' };
  children.push(await start(p2, localEnv));
  for (const h of [{ host: `127.0.0.1:${p2}` }, { host: `192.168.1.10:${p2}` }, { host: 'localhost' }]) {
    const allowed = allowedByJs(localEnv, h, p2);
    const r = await request(p2, '/studio/', { headers: { Host: h.host } });
    const want = allowed ? 200 : 404;
    check(`SP_STUDIO=local + Host ${h.host} ⇒ ${want}（原版闸门 ${allowed ? '放行' : '拒绝'}）`, r.status === want,
      { status: r.status, want });
  }

  // ---- SP_STUDIO=off：整块关掉 --------------------------------------------------------
  const p3 = port + 2;
  children.push(await start(p3, { SP_STUDIO: 'off' }));
  const off = await request(p3, '/studio/');
  check('SP_STUDIO=off：连本机也 404 页', off.status === 404 && off.body.toString('utf8').includes('<h1>404</h1>'),
    off.status);

  // ---- SP_STUDIO_HOSTS：额外允许的名字 ------------------------------------------------
  const p4 = port + 3;
  const hostsEnv = { SP_STUDIO_HOSTS: 'mydesk.example, Other.Example' };
  children.push(await start(p4, hostsEnv));
  for (const h of [{ host: 'mydesk.example' }, { host: 'other.example' }, { host: 'third.example' }]) {
    const allowed = allowedByJs(hostsEnv, h, p4);
    const r = await request(p4, '/studio/', { headers: { Host: h.host } });
    const want = allowed ? 200 : 404;
    check(`SP_STUDIO_HOSTS + Host ${h.host} ⇒ ${want}`, r.status === want, { status: r.status, want });
  }
  // ---- key.js：钥匙文件 + 启动横幅的那一行 -------------------------------------------
  // 用一台**临时 app**（public / server / shared 是指向真实安装的 junction，data 是空的）：
  // 钥匙落在它自己的 `plugins/.studio-key`，不碰参考安装。
  const keyApp = path.resolve('artifacts', 'studio-key-app');
  fs.rmSync(keyApp, { recursive: true, force: true });
  fs.mkdirSync(keyApp, { recursive: true });
  for (const name of ['public', 'server', 'shared'])
    fs.symlinkSync(path.join(appDir, name), path.join(keyApp, name), 'junction');
  fs.mkdirSync(path.join(keyApp, 'data'), { recursive: true });
  const startKeyApp = async (p, envs) => {
    const child = spawn('dotnet', [dll, '--app', keyApp, '--host', '127.0.0.1', '--port', String(p)], {
      stdio: ['ignore', 'pipe', 'pipe'],
      env: { ...process.env, ...envs },
    });
    child.data = '';
    child.stdout.on('data', (d) => { child.data += String(d); });
    child.stderr.on('data', (d) => { child.data += String(d); });
    child.exited = new Promise((res) => child.on('exit', (code) => res(code)));
    for (let i = 0; i < 160; i++) {
      await sleep(400);
      try { if ((await fetch(`http://127.0.0.1:${p}/healthz`, { cache: 'no-store' })).ok) break; } catch { /* 还没起来 */ }
    }
    // 横幅在监听之后打：等最后一行出现再读
    for (let i = 0; i < 60 && !child.data.includes('  Internet:'); i++) await sleep(100);
    children.push(child);
    return child;
  };
  const keyFile = path.join(keyApp, 'plugins', '.studio-key');
  const p5 = port + 4;
  const first = await startKeyApp(p5, {});
  const firstLine = (first.data.split(/\r?\n/).find((l) => l.startsWith('  Studio:  '))) || '';
  const firstUrl = (firstLine.match(/^  Studio:  (\S+)/) || [])[1] || '';
  const firstKey = fs.existsSync(keyFile) ? fs.readFileSync(keyFile, 'utf8') : '';
  check('默认模式：横幅有 Studio 行，地址 = Local + /studio/#key=<钥匙>',
    firstUrl === `http://127.0.0.1:${p5}/studio/#key=${firstKey.trim()}` && /^[A-Za-z0-9_-]{22,64}$/.test(firstKey.trim()),
    { firstUrl, key: firstKey.trim() });
  check('钥匙文件逐字是「钥匙 + 换行」', firstKey === firstKey.trim() + '\n', JSON.stringify(firstKey.slice(0, 30)));
  try { first.kill(); } catch { /* 已退出 */ }
  await first.exited;

  const second = await startKeyApp(p5, {});
  const secondLine = (second.data.split(/\r?\n/).find((l) => l.startsWith('  Studio:  '))) || '';
  check('重启后同一把钥匙（`plugins/.studio-key` 持久）',
    secondLine.includes('#key=' + firstKey.trim()), secondLine);
  try { second.kill(); } catch { /* 已退出 */ }
  await second.exited;

  // off：连钥匙文件都不造，横幅也没有 Studio 行
  const offApp = path.resolve('artifacts', 'studio-off-app');
  fs.rmSync(offApp, { recursive: true, force: true });
  fs.mkdirSync(offApp, { recursive: true });
  for (const name of ['public', 'server', 'shared'])
    fs.symlinkSync(path.join(appDir, name), path.join(offApp, name), 'junction');
  fs.mkdirSync(path.join(offApp, 'data'), { recursive: true });
  const p6 = port + 5;
  const offChild = spawn('dotnet', [dll, '--app', offApp, '--host', '127.0.0.1', '--port', String(p6)], {
    stdio: ['ignore', 'pipe', 'pipe'],
    env: { ...process.env, SP_STUDIO: 'off' },
  });
  let offData = '';
  offChild.stdout.on('data', (d) => { offData += String(d); });
  offChild.stderr.on('data', (d) => { offData += String(d); });
  children.push(offChild);
  for (let i = 0; i < 160; i++) {
    await sleep(400);
    try { if ((await fetch(`http://127.0.0.1:${p6}/healthz`, { cache: 'no-store' })).ok) break; } catch { /* 还没起来 */ }
  }
  for (let i = 0; i < 60 && !offData.includes('  Internet:'); i++) await sleep(100);
  check('SP_STUDIO=off：横幅没有 Studio 行',
    !offData.split(/\r?\n/).some((l) => l.startsWith('  Studio:  ')), offData.split(/\r?\n/).filter((l) => l.includes('Studio')));
  check('SP_STUDIO=off：不创建 plugins/.studio-key',
    !fs.existsSync(path.join(offApp, 'plugins', '.studio-key')), path.join(offApp, 'plugins', '.studio-key'));

  // ---- GET /studio/api/info：与原版 createStudio（同一 app 目录、假 registry）逐字节对拍 ----------
  const { createStudio } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'index.js')).href);
  const jsStudio = createStudio({
    publicDir: path.join(appDir, 'public'),
    pluginsDir: path.join(keyApp, 'plugins'),
    dataDir: path.join(keyApp, 'data'),
    // `activate()` 会读 registry 的 plugins()/report()/rescan()（带钥匙的第一个请求）：给个空壳即可。
    registry: { plugins: () => [], report: () => ({ skipped: [], warnings: [] }), rescan() {} },
    mode: 'lan',
    log: { info() {}, warn() {}, error() {} },
  });
  const jsApiPort = port + 6;
  const jsApi = http.createServer((req, res) => {
    const i = req.url.indexOf('?');
    const raw = i >= 0 ? req.url.slice(0, i) : req.url;
    const q = i >= 0 ? req.url.slice(i + 1) : '';
    jsStudio.handle(req, res, raw, q).catch(() => res.destroy());
  });
  await new Promise((r) => jsApi.listen(jsApiPort, '127.0.0.1', r));
  const apiPort = port + 7;
  const apiChild = await startKeyApp(apiPort, {});
  const apiKey = fs.readFileSync(keyFile, 'utf8').trim();
  try {
    const infoCases = [
      ['无钥匙（missing）', {}],
      ['错钥匙（wrong）', { 'X-SP-Studio': 'not-the-key' }],
      ['对钥匙（ok，watching 变 true）', { 'X-SP-Studio': apiKey }],
      ['再请求一次（ok）', { 'X-SP-Studio': apiKey }],
    ];
    for (const [name, headers] of infoCases) {
      const a = await request(jsApiPort, '/studio/api/info', { headers });
      const b = await request(apiPort, '/studio/api/info', { headers });
      check(`/studio/api/info ${name}：状态 / 头相同`,
        a.status === b.status && a.headers['content-type'] === b.headers['content-type']
          && a.headers['cache-control'] === b.headers['cache-control']
          && a.headers['content-length'] === b.headers['content-length'],
        { js: { s: a.status, t: a.headers['content-type'], c: a.headers['cache-control'], l: a.headers['content-length'] },
          cs: { s: b.status, t: b.headers['content-type'], c: b.headers['cache-control'], l: b.headers['content-length'] } });
      check(`/studio/api/info ${name}：体逐字节相同（${a.body.length} 字节）`, a.body.equals(b.body),
        { js: a.body.toString('utf8'), cs: b.body.toString('utf8') });
    }
    const headInfo = await request(apiPort, '/studio/api/info', { method: 'HEAD', headers: { 'X-SP-Studio': apiKey } });
    const getInfo = await request(apiPort, '/studio/api/info', { headers: { 'X-SP-Studio': apiKey } });
    check('info 的 HEAD：无体、Content-Length = GET 体长',
      headInfo.status === 200 && headInfo.body.length === 0
        && Number(headInfo.headers['content-length']) === getInfo.body.length,
      { status: headInfo.status, cl: headInfo.headers['content-length'], get: getInfo.body.length });
    const jsPost = await request(jsApiPort, '/studio/api/info', { method: 'POST' });
    const csPost = await request(apiPort, '/studio/api/info', { method: 'POST' });
    check('POST /studio/api/info ⇒ 两边都是 404 页（原版 read 才算）',
      jsPost.status === 404 && csPost.status === 404 && csPost.body.equals(jsPost.body),
      { js: jsPost.status, cs: csPost.status });
    const jsNope = await request(jsApiPort, '/studio/api/nope');
    const csNope = await request(apiPort, '/studio/api/nope');
    check('未移植的 API 路由 ⇒ 两边都是 404 页',
      jsNope.status === 404 && csNope.status === 404 && csNope.body.equals(jsNope.body),
      { js: jsNope.status, cs: csNope.status });

    // SP_STUDIO=local 那一台：info.mode 与 JS studioMode 同值
    const localInfo = JSON.parse((await request(p2, '/studio/api/info')).body.toString('utf8'));
    check('SP_STUDIO=local ⇒ info.mode = "local"', localInfo.mode === studioMode({ SP_STUDIO: 'local' }),
      localInfo.mode);
    check('local 那台的 watching 仍是 false（没用过）', localInfo.watching === false, localInfo.watching);
  } finally {
    jsStudio.close();
    await new Promise((r) => jsApi.close(r));
  }
} finally {
  for (const child of children) { try { child.kill(); } catch { /* 已退出 */ } }
  for (const child of children) await child.exited;
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
