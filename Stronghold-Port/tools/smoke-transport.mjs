// tools/smoke-transport.mjs — `pack.json.server.transport` 的进程级收敛与 `welcome.transport`。
//
//   node tools/make-transport-app.mjs
//   node tools/smoke-transport.mjs [--dll artifacts/.../Stronghold.Server.dll]
//
// 断言：
//   ① `transport-app`（alpha-off / mid-on / zeta-on 都声明）：包 id 小的 `alpha-off` 赢，另外两条各一行
//      「被忽略」日志（与 `transportPolicy` 逐字相同）；`welcome.transport` 是**生效值** ——
//      `{ deflate:false, params:null, maxPayload:65536, threshold:null }`；
//   ② `transport-on-app`（solo-on 声明 deflate:true）：本服务器不实现 permessage-deflate，启动日志点名
//      「requested … not available」，`welcome.transport` 如实报 `deflate:false`；
//   ③ 没有包声明 transport 的 app（gates-app）：`welcome` **不带** `transport` 格。
import { spawn } from 'node:child_process';
import path from 'node:path';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const dll = path.resolve(argOf('--dll') || path.join('artifacts', 'Stronghold.Server', 'bin', 'Debug', 'net9.0', 'Stronghold.Server.dll'));

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const children = [];
const stopAll = () => { for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } } };
process.on('exit', stopAll);

async function startServer(appDir, port) {
  const child = spawn('dotnet', [dll, '--app', path.resolve(appDir), '--port', String(port)], {
    stdio: ['ignore', 'pipe', 'pipe'],
  });
  children.push(child);
  let out = '';
  let err = '';
  child.stdout.on('data', (d) => { out += String(d); });
  child.stderr.on('data', (d) => { err += String(d); });
  let up = false;
  for (let i = 0; i < 120 && !up; i++) {
    await sleep(500);
    try { up = (await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
  }
  return { up, out: () => out, err: () => err };
}

async function welcomeOf(port, name) {
  const ws = new WebSocket(`ws://127.0.0.1:${port}/ws`);
  const frames = [];
  ws.onmessage = (ev) => frames.push(JSON.parse(String(ev.data)));
  await new Promise((res, rej) => {
    const t = setTimeout(() => rej(new Error('连接超时')), 30000);
    ws.onopen = () => { clearTimeout(t); res(); };
    ws.onerror = () => rej(new Error('连接失败'));
  });
  ws.send(JSON.stringify({ t: 'hello', name }));
  let welcome = null;
  for (let i = 0; i < 300 && !welcome; i++) {
    await sleep(50);
    welcome = frames.find((m) => m.t === 'welcome') || null;
  }
  try { ws.close(); } catch { /* 已关 */ }
  return welcome;
}

const EXPECTED_OFF = { deflate: false, params: null, maxPayload: 65536, threshold: null };

// ---- ① transport-app：alpha-off 赢 ---------------------------------------------------------
{
  const port = 3181;
  const srv = await startServer('artifacts/transport-app', port);
  check('transport-app 服务器起来了', srv.up, { err: srv.err().slice(-300) });
  if (srv.up) {
    const welcome = await welcomeOf(port, 'TransportOff');
    check('welcome.transport = 生效值（deflate:false / params:null / maxPayload:65536 / threshold:null）',
      JSON.stringify(welcome?.transport) === JSON.stringify(EXPECTED_OFF), welcome?.transport);
    for (const loser of ['mid-on', 'zeta-on']) {
      const line = `[workshop] server.transport declared by "${loser}" is ignored: "alpha-off" declares it too and the smaller pack id wins (DESIGN §28.3)`;
      check(`启动日志点名 ${loser} 被 alpha-off 盖住`, srv.err().split('\n').some((l) => l.trimEnd() === line), srv.err().slice(-400));
    }
    const offLine = '[workshop] server.transport: "alpha-off" declares deflate: false — per-message deflate stays off (that is also the engine default; the declaration is named so the choice is visible)';
    check('启动日志点名 deflate:false 的生效值', srv.out().split('\n').some((l) => l.trimEnd() === offLine), srv.out().slice(-300));
  }
}

// ---- ② transport-on-app：声明 deflate:true，但本服务器不压缩 --------------------------------
{
  const port = 3182;
  const srv = await startServer('artifacts/transport-on-app', port);
  check('transport-on-app 服务器起来了', srv.up, { err: srv.err().slice(-300) });
  if (srv.up) {
    const welcome = await welcomeOf(port, 'TransportOn');
    check('solo-on 声明 deflate:true ⇒ welcome.transport 仍如实报 deflate:false（生效值）',
      JSON.stringify(welcome?.transport) === JSON.stringify(EXPECTED_OFF), welcome?.transport);
    check('启动日志点名「requested … not available」',
      /\[workshop\] server\.transport: per-message deflate requested by "solo-on" is not available on this server/
        .test(srv.out()), srv.out().slice(-400));
  }
}

// ---- ③ 没有包声明 transport 的 app：welcome 不带这一格 -------------------------------------
{
  const port = 3183;
  const srv = await startServer('artifacts/gates-app', port);
  check('gates-app 服务器起来了（对照组）', srv.up, { err: srv.err().slice(-300) });
  if (srv.up) {
    const welcome = await welcomeOf(port, 'TransportNone');
    check('没有包声明 server.transport ⇒ welcome 不带 transport 键',
      !!welcome && !('transport' in welcome), welcome && Object.keys(welcome));
  }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
stopAll();
process.exit(failed.length ? 1 : 0);
