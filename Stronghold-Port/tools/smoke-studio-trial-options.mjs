// tools/smoke-studio-trial-options.mjs — 试玩选项：`GET /studio/api/trial-options`
// （`server/studio/trialOptions.js` 的 `trialOptions` + `server/studio/gameData.js` 的 `readStudioData`）。
//
//   node tools/smoke-studio-trial-options.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3334]
//
// 期望值就是原版：进程内 `import()` `trialOptions.js`，对同一个 `app/data` 调 `JSON.stringify(trialOptions(dataDir))`；
// 要求 C# 的**体逐字节相同**（键序 / 数组顺序 / 中文全算）。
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
const port = Number(argOf('--port') || 3334);

const { trialOptions } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'trialOptions.js')).href);

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const child = spawn('dotnet', [dll, '--app', appDir, '--host', '127.0.0.1', '--port', String(port)],
  { stdio: ['ignore', 'pipe', 'pipe'] });
let err = '';
child.stderr.on('data', (d) => { err += String(d); });
const exited = new Promise((res) => child.on('exit', (code) => res(code)));

function request(target, { method = 'GET' } = {}) {
  return new Promise((resolve, reject) => {
    const req = http.request({ host: '127.0.0.1', port: target.port, method, path: target.path,
      headers: { 'Accept-Encoding': 'identity' } }, (res) => {
      const chunks = [];
      res.on('data', (d) => chunks.push(d));
      res.on('end', () => resolve({ status: res.statusCode, headers: res.headers, body: Buffer.concat(chunks) }));
    });
    req.setTimeout(15000, () => req.destroy(new Error('timeout')));
    req.on('error', reject);
    req.end();
  });
}

try {
  let up = false;
  for (let i = 0; i < 160 && !up; i++) {
    await sleep(400);
    try { up = (await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
  }
  check('服务器起来', up, err.slice(-600));
  if (up) {
    const want = JSON.stringify(trialOptions(path.join(appDir, 'data')));
    const wantObj = JSON.parse(want);
    const r = await request({ port, path: '/studio/api/trial-options' });
    check(`200 + 体逐字节相同（${Buffer.byteLength(want)} 字节；${wantObj.operators.length} 干员 / ${wantObj.waves.length} 波次 / ${wantObj.golden.length} golden）`,
      r.status === 200 && r.body.toString('utf8') === want,
      { status: r.status, want: want.slice(0, 400), got: r.body.toString('utf8').slice(0, 400) });

    // 缓存：第二次请求还要是同一份字节（原版按 dataDir 缓存）。
    const again = await request({ port, path: '/studio/api/trial-options' });
    check('第二次请求：同样的体（缓存）', again.status === 200 && again.body.equals(r.body),
      { status: again.status, a: again.body.length, b: r.body.length });

    const head = await request({ port, path: '/studio/api/trial-options' }, { method: 'HEAD' });
    check('HEAD：无体、Content-Length = GET 体长、json + no-store',
      head.status === 200 && head.body.length === 0
        && Number(head.headers['content-length']) === r.body.length
        && head.headers['content-type'] === 'application/json; charset=utf-8'
        && head.headers['cache-control'] === 'no-store',
      { status: head.status, cl: head.headers['content-length'], get: r.body.length, ct: head.headers['content-type'] });

    // 名字里的特殊字符 / 顺序：直接拿原版头两项核对（体已经逐字节比过了，这里只是把语义说清楚）。
    check('operators 第一项与原版相同', JSON.stringify(wantObj.operators[0]) === JSON.stringify(JSON.parse(r.body.toString('utf8')).operators[0]),
      { want: wantObj.operators[0], got: JSON.parse(r.body.toString('utf8')).operators[0] });
  }
} finally {
  try { child.kill(); } catch { /* 已退出 */ }
  await exited;
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
