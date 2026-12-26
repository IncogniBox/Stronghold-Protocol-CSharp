// tools/smoke-shutdown.mjs — 优雅停机（`server/http/boot.js` 的 SIGINT 路径）。
//
//   node tools/smoke-shutdown.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3208]
//
// 真用户路径：控制台里按 Ctrl+C。测试用一台**独立控制台**里的 PowerShell 驱动：它 `-NoNewWindow` 起服务器
// （与驱动共享那个新控制台），等烟雾测试建好房间放下 `go.flag` 后，在同一控制台发 `CTRL_C_EVENT` ——
// 服务器收到 Ctrl+C 后必须：
//   ① 给房间里的每个成员（含观战者路径）发 `room.closed { reason: 'shutdown' }`；
//   ② 每条 socket 以 1001（server shutdown）关闭、随后进程退出（不是被 terminate 的 1006）；
//   ③ 日志里 `[SIGINT] shutting down…`，且没有 `forced exit`。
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
const appDir = path.resolve(argOf('--app') || path.join('..', 'Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64', 'app'));
const dll = path.resolve(argOf('--dll') || path.join('artifacts', 'Stronghold.Server', 'bin', 'Debug', 'net9.0', 'Stronghold.Server.dll'));
const port = Number(argOf('--port') || 3208);

const work = path.resolve('artifacts', 'shutdown-app');
const outLog = path.join(work, 'server.out.log');
const errLog = path.join(work, 'server.err.log');
const driver = path.join(work, 'driver.ps1');
const goFlag = path.join(work, 'go.flag');

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

fs.rmSync(work, { recursive: true, force: true });
fs.mkdirSync(work, { recursive: true });

// 驱动脚本：起服务器 → 等 go.flag → 在同一控制台发 CTRL_C_EVENT。
fs.writeFileSync(driver, `$ErrorActionPreference = 'Continue'
$srv = Start-Process dotnet -ArgumentList '${dll}','--app','${appDir}','--port','${port}' -PassThru -NoNewWindow -RedirectStandardOutput '${outLog}' -RedirectStandardError '${errLog}'
for ($i = 0; $i -lt 600; $i++) {
  Start-Sleep -Milliseconds 250
  if (Test-Path '${goFlag}') { break }
  if (-not (Get-Process -Id $srv.Id -ErrorAction SilentlyContinue)) { break }
}
Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public static class CtlSend { [DllImport("kernel32.dll")] public static extern bool GenerateConsoleCtrlEvent(uint s, uint g); }'
[CtlSend]::GenerateConsoleCtrlEvent(0, 0) | Out-Null
Start-Sleep -Seconds 1
`, 'utf8');

// 独立控制台：Start-Process 起驱动（Node 自己不在那个控制台里，不会被 Ctrl+C 波及）。
const launcher = spawn('powershell', ['-NoProfile', '-Command',
  `Start-Process powershell -ArgumentList '-NoProfile','-ExecutionPolicy','Bypass','-File','${driver}' -WindowStyle Minimized`],
{ stdio: 'ignore' });

const healthz = async () => (await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store', timeout: 3000 })).json();
let up = false;
for (let i = 0; i < 160 && !up; i++) {
  await sleep(500);
  try { up = (await healthz()).ok === true; } catch { up = false; }
}
check('服务器起来了（独立控制台）', up, { out: fs.existsSync(outLog) ? fs.readFileSync(outLog, 'utf8').slice(-400) : '', err: fs.existsSync(errLog) ? fs.readFileSync(errLog, 'utf8').slice(-400) : '' });
if (!up) { fs.rmSync(work, { recursive: true, force: true }); process.exit(1); }

// ---- 一个极小客户端：hello / room.create / room.join，记录帧与关闭码 -------------------------
class Client {
  constructor(name) { this.name = name; this.frames = []; this.waiters = []; this.closeCode = null; }
  async connect() {
    this.ws = new WebSocket(`ws://127.0.0.1:${port}/ws`);
    this.ws.addEventListener('message', (ev) => {
      const msg = JSON.parse(String(ev.data));
      this.frames.push(msg);
      for (const w of this.waiters.slice()) {
        if (w.pred(msg)) { this.waiters.splice(this.waiters.indexOf(w), 1); w.resolve(msg); }
      }
    });
    this.ws.addEventListener('close', (ev) => { this.closeCode = ev.code; });
    await new Promise((res, rej) => {
      const t = setTimeout(() => rej(new Error('连接超时')), 30000);
      this.ws.addEventListener('open', () => { clearTimeout(t); res(); });
      this.ws.addEventListener('error', () => rej(new Error('连接失败')));
    });
    this.send({ t: 'hello', name: this.name });
    this.welcome = await this.waitFor('welcome');
    return this;
  }
  send(msg) { this.ws.send(JSON.stringify(msg)); }
  async request(msg) {
    const rid = `r${++Client.seq}`;
    this.send({ ...msg, rid });
    const reply = await this.waitFor((m) => m.rid === rid && (m.t === 'ok' || m.t === 'error'), 15000);
    if (reply.t === 'error') throw new Error(`${msg.t}: ${reply.code} ${reply.detail || ''}`);
    return reply;
  }
  waitFor(t, timeout = 15000) {
    const pred = typeof t === 'string' ? (m) => m.t === t : t;
    const hit = this.frames.find(pred);
    if (hit) return Promise.resolve(hit);
    return new Promise((resolve, reject) => {
      const w = { pred, resolve };
      this.waiters.push(w);
      setTimeout(() => {
        const i = this.waiters.indexOf(w);
        if (i >= 0) { this.waiters.splice(i, 1); reject(new Error(`waitFor 超时`)); }
      }, timeout);
    });
  }
  close() { try { this.ws.close(); } catch { /* 已断 */ } }
}
Client.seq = 0;

const host = await new Client('ShutdownHost').connect();
const mods = host.welcome.mods?.digest;
await host.request({ t: 'room.create', mode: 'coop', difficulty: 'NORMAL', ...(mods ? { mods } : {}) });
const state = await host.waitFor('room.state', 10000);
const guest = await new Client('ShutdownGuest').connect();
await guest.request({ t: 'room.join', code: state.code, ...(mods ? { mods } : {}), consent: true });
await host.waitFor((m) => m.t === 'room.state' && m.seats && m.seats[1] && m.seats[1].playerId === guest.welcome.playerId, 10000);
check('两名玩家在一间 coop 房里', true);

// ---- 让驱动发 Ctrl+C ------------------------------------------------------------------
fs.writeFileSync(goFlag, 'go');
const closedHost = await host.waitFor('room.closed', 15000).catch(() => null);
const closedGuest = await guest.waitFor('room.closed', 15000).catch(() => null);
check('房主收到 room.closed { shutdown }', closedHost?.reason === 'shutdown', closedHost);
check('客人收到 room.closed { shutdown }', closedGuest?.reason === 'shutdown', closedGuest);

// 关闭码 1001（server shutdown）：进程被硬杀会是 1006。
for (let i = 0; i < 100 && (host.closeCode === null || guest.closeCode === null); i++) await sleep(100);
check('两条 socket 都以 1001 关闭', host.closeCode === 1001 && guest.closeCode === 1001, { host: host.closeCode, guest: guest.closeCode });

// ---- 进程退出与日志 --------------------------------------------------------------------
let alive = true;
for (let i = 0; i < 100 && alive; i++) {
  await sleep(100);
  try { await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store', timeout: 1000, signal: AbortSignal.timeout(800) }); alive = true; } catch { alive = false; }
}
check('服务器进程已退出（≤10s）', alive === false, { alive });
const out = fs.existsSync(outLog) ? fs.readFileSync(outLog, 'utf8') : '';
const err = fs.existsSync(errLog) ? fs.readFileSync(errLog, 'utf8') : '';
check('日志有 [SIGINT] shutting down…', out.includes('[SIGINT] shutting down…') || err.includes('[SIGINT] shutting down…'), (out + err).slice(-300));
check('没有 forced exit（第一次信号就停住了）', !(out + err).includes('forced exit'), null);

host.close();
guest.close();
fs.rmSync(work, { recursive: true, force: true });
const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
