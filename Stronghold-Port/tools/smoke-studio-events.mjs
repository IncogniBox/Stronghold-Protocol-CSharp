// tools/smoke-studio-events.mjs — 热重载：`GET /studio/api/events` + `watch.js`
//
//   node tools/smoke-studio-events.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3361]
//
// 两份同样的临时 app：原版 createStudio 跑 A、C# 跑 B。先用带钥匙的 `/info` 激活（开始看 plugins/），
// 再各开一条 SSE；在两边各自的 plugins/ 里新建 / 改 / 删一个插件文件夹，比较 hello 与每条 change 的 data（逐字节）。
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
const port = Number(argOf('--port') || 3361);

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

/** 一条 SSE：收集 `{event, data}`；注释行（`: keep-alive`）忽略。 */
function openSse(portNum) {
  return new Promise((resolve, reject) => {
    const req = http.get({ host: '127.0.0.1', port: portNum, path: '/studio/api/events',
      headers: { 'Accept-Encoding': 'identity' } }, (res) => {
      const state = { status: res.statusCode, headers: res.headers, events: [], buf: '', closed: false };
      res.setEncoding('utf8');
      res.on('data', (chunk) => {
        state.buf += chunk;
        let at;
        while ((at = state.buf.indexOf('\n\n')) >= 0) {
          const block = state.buf.slice(0, at);
          state.buf = state.buf.slice(at + 2);
          let event = 'message';
          const data = [];
          for (const line of block.split('\n')) {
            if (line.startsWith(':')) continue;
            if (line.startsWith('event:')) event = line.slice(6).trim();
            else if (line.startsWith('data:')) data.push(line.slice(5).trimStart());
          }
          if (data.length) state.events.push({ event, data: data.join('\n') });
        }
      });
      res.on('close', () => { state.closed = true; });
      state.req = req;
      resolve(state);
    });
    req.on('error', reject);
  });
}

async function waitEvent(state, name, timeoutMs) {
  const started = Date.now();
  while (Date.now() - started < timeoutMs) {
    const hit = state.events.find((e) => e.event === name);
    if (hit) return hit;
    await sleep(25);
  }
  return null;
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

const manifestText = (version) => JSON.stringify({
  manifest: 2, id: 'live-one', name: { zh: '热重载', en: 'Hot reload' }, version, app: '>=0.3.0 <0.4.0',
  api: 1, class: 'content', scope: ['room'], sourceLang: 'zh', license: 'CC0-1.0',
});
const writePlugin = (root, version) => {
  const dir = path.join(root, 'plugins', 'live-one');
  fs.mkdirSync(dir, { recursive: true });
  fs.writeFileSync(path.join(dir, 'plugin.json'), manifestText(version));
};
const removePlugin = (root) => fs.rmSync(path.join(root, 'plugins', 'live-one'), { recursive: true, force: true });

const children = [];
try {
  const appJs = path.resolve('artifacts', 'studio-events-js');
  const appCs = path.resolve('artifacts', 'studio-events-cs');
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

  if (up && jsKey && csKey) {
    // 激活：带钥匙的 /info（两边都开始看 plugins/）
    const infoA = await request({ port: jsPort, path: '/studio/api/info' }, { headers: { 'X-SP-Studio': jsKey } });
    const infoB = await request({ port: csPort, path: '/studio/api/info' }, { headers: { 'X-SP-Studio': csKey } });
    const watchingA = JSON.parse(infoA.body.toString('utf8')).watching;
    const watchingB = JSON.parse(infoB.body.toString('utf8')).watching;
    check('激活后 /info 的 watching 为 true（两边）', watchingA === true && watchingB === true, { watchingA, watchingB });

    // HEAD /events：同样的头，无正文
    const headA = await request({ port: jsPort, path: '/studio/api/events' }, { method: 'HEAD' });
    const headB = await request({ port: csPort, path: '/studio/api/events' }, { method: 'HEAD' });
    check('HEAD /events：200 + 同一个 Content-Type + 空正文', headA.status === 200 && headB.status === 200
      && headA.headers['content-type'] === headB.headers['content-type']
      && headA.body.length === 0 && headB.body.length === 0,
      { a: [headA.status, headA.headers['content-type'], headA.body.length],
        b: [headB.status, headB.headers['content-type'], headB.body.length] });

    const sseA = await openSse(jsPort);
    const sseB = await openSse(csPort);
    const helloA = await waitEvent(sseA, 'hello', 5000);
    const helloB = await waitEvent(sseB, 'hello', 5000);
    check('hello 帧逐字节相同', !!helloA && !!helloB && helloA.data === helloB.data,
      { a: helloA, b: helloB });

    // 新建插件目录 → change(ids=[live-one])
    writePlugin(appJs, '1.0.0');
    writePlugin(appCs, '1.0.0');
    let changeA = await waitEvent(sseA, 'change', 8000);
    let changeB = await waitEvent(sseB, 'change', 8000);
    check('新建后 change 帧逐字节相同', !!changeA && !!changeB && changeA.data === changeB.data,
      { a: changeA, b: changeB });

    // 改版本 → 又一条 change
    sseA.events.length = 0;
    sseB.events.length = 0;
    writePlugin(appJs, '1.0.1');
    writePlugin(appCs, '1.0.1');
    changeA = await waitEvent(sseA, 'change', 8000);
    changeB = await waitEvent(sseB, 'change', 8000);
    check('改版本后 change 帧逐字节相同', !!changeA && !!changeB && changeA.data === changeB.data,
      { a: changeA, b: changeB });

    // 删除 → 又一条 change
    sseA.events.length = 0;
    sseB.events.length = 0;
    removePlugin(appJs);
    removePlugin(appCs);
    changeA = await waitEvent(sseA, 'change', 8000);
    changeB = await waitEvent(sseB, 'change', 8000);
    check('删除后 change 帧逐字节相同', !!changeA && !!changeB && changeA.data === changeB.data,
      { a: changeA, b: changeB });

    sseA.req.destroy();
    sseB.req.destroy();
  }

  jsStudio.close();
  await new Promise((r) => jsServer.close(r));
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
