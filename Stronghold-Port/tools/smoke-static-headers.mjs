// tools/smoke-static-headers.mjs — 静态面两条**按路径**的规矩：
//   * `public/js/battle/simWorker.js` 用模拟 Worker 自己的 CSP（SES 的 `'unsafe-eval'`），200 / 206 / 304 都带；
//   * `public/studio/**` 永远不是静态文件（JS 由 studio 处理器按键回答；本端口没有 studio ⇒ 404）。
//
//   node tools/smoke-static-headers.mjs [--dll artifacts/.../Stronghold.Server.dll]
//
// 期望值取自原版 `server/http/csp.js SIM_WORKER_CSP` 与 `static.js`（2026-11-27 用原版服务器实测：
// `/js/battle/simWorker.js` 的 CSP 逐字是 `default-src 'none'; script-src 'self' 'unsafe-eval'; connect-src 'none'`；
// `/studio/index.html`、`/studio/`、`/STUDIO/index.html`、`/studio./index.html` 对非本地客户端一律 404）。
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const dll = path.resolve(argOf('--dll') || path.join('artifacts', 'Stronghold.Server', 'bin', 'Debug', 'net9.0', 'Stronghold.Server.dll'));
const port = Number(argOf('--port') || 3311);
const tempApp = path.resolve('artifacts', 'static-headers-app');

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

// ---- 合成 app：gates-app 的代码面（public 是到真实安装的 junction）+ 空数据面 -------------------
fs.rmSync(tempApp, { recursive: true, force: true });
fs.cpSync(path.resolve('artifacts', 'gates-app'), tempApp, { recursive: true });
fs.rmSync(path.join(tempApp, 'workshop'), { recursive: true, force: true });
fs.rmSync(path.join(tempApp, 'plugins'), { recursive: true, force: true });
const dataDir = path.join(tempApp, 'data');
fs.rmSync(dataDir, { recursive: true, force: true });
fs.mkdirSync(dataDir, { recursive: true });
const emptyData = {
  config: { modes: {}, economy: {}, unite: { templates: {} } },
  chess: {}, bonds: {}, garrisons: {}, items: {}, bands: {}, effects: {},
  choices: { cards: { bounty: [] }, pools: {} },
  enemies: {}, factions: { entries: {} }, waves: {}, stages: {}, bosses: {}, tokens: {},
  backups: { units: {}, tokens: {}, diy: { slots: {}, operators: {}, ownedPool: [] } },
  assets: { version: 1, groups: {} },
};
for (const [name, doc] of Object.entries(emptyData))
  fs.writeFileSync(path.join(dataDir, name + '.json'), JSON.stringify(doc));

const SIM_WORKER_CSP = "default-src 'none'; script-src 'self' 'unsafe-eval'; connect-src 'none'";
const child = spawn('dotnet', [dll, '--app', tempApp, '--host', '127.0.0.1', '--port', String(port)],
  { stdio: ['ignore', 'pipe', 'pipe'] });
let err = '';
child.stderr.on('data', (d) => { err += String(d); });
const exited = new Promise((res) => child.on('exit', (code) => res(code)));

async function req(route, { method = 'GET', headers = {} } = {}) {
  const res = await fetch(`http://127.0.0.1:${port}${route}`, { method, headers, cache: 'no-store', redirect: 'manual' });
  return { status: res.status, headers: res.headers, text: method === 'HEAD' ? '' : await res.text() };
}

try {
  let up = false;
  for (let i = 0; i < 160 && !up; i++) {
    await sleep(400);
    try { up = (await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
  }
  check('服务器起来', up, err.slice(-600));
  if (up) {
    const worker = await req('/js/battle/simWorker.js');
    check('模拟 Worker 用 SIM_WORKER_CSP（逐字）',
      worker.status === 200 && worker.headers.get('content-security-policy') === SIM_WORKER_CSP,
      { status: worker.status, csp: worker.headers.get('content-security-policy') });
    check('模拟 Worker 的 Content-Type 是 text/javascript',
      (worker.headers.get('content-type') || '').startsWith('text/javascript'), worker.headers.get('content-type'));

    const control = await req('/sim/rng.js');
    check('普通静态文件仍是站点 CSP（不是 Worker 那份）',
      control.status === 200
        && (control.headers.get('content-security-policy') || '').includes("default-src 'self'")
        && !(control.headers.get('content-security-policy') || '').includes("connect-src 'none'"),
      { status: control.status, csp: (control.headers.get('content-security-policy') || '').slice(0, 60) });

    const etag = worker.headers.get('etag');
    const notModified = await req('/js/battle/simWorker.js', { headers: { 'If-None-Match': etag || '' } });
    check('模拟 Worker 的 304 也带 SIM_WORKER_CSP',
      !!etag && notModified.status === 304 && notModified.headers.get('content-security-policy') === SIM_WORKER_CSP,
      { etag, status: notModified.status, csp: notModified.headers.get('content-security-policy') });

    const head = await req('/js/battle/simWorker.js', { method: 'HEAD' });
    check('模拟 Worker 的 HEAD 也带 SIM_WORKER_CSP',
      head.status === 200 && head.headers.get('content-security-policy') === SIM_WORKER_CSP, head.status);

    // 工坊的闸门只对本机 / 局域网放行（`server/studio/gate.js`），所以「非本地客户端」用一条转发头来模拟：
    // 闸门拒绝后回的是那张 404 页 —— 工坊的页面永远不经过静态挂载。
    for (const route of ['/studio/index.html', '/studio/', '/STUDIO/index.html', '/studio./index.html']) {
      const res = await req(route, { headers: { 'X-Forwarded-For': '8.8.8.8' } });
      check(`工坊路径对非本地客户端 ⇒ 404（${route}）`, res.status === 404, res.status);
    }
    const studioCss = await req('/studio/studio.css', { headers: { 'X-Forwarded-For': '8.8.8.8' } });
    check('工作台目录里的样式表对非本地客户端也一样 404', studioCss.status === 404, studioCss.status);

    const nodedata = await req('/sim/nodedata.js');
    check('Node-only 的 /sim/nodedata.js ⇒ 404', nodedata.status === 404, nodedata.status);
    const simJson = await req('/sim/rng.json');
    check('/sim/ 只服务 .js（其余扩展名 404）', simJson.status === 404, simJson.status);
  }
} finally {
  try { child.kill(); } catch { /* 已退出 */ }
  await exited;
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
