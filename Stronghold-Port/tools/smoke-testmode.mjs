// tools/smoke-testmode.mjs — 测试房间（`server/testMode.js` + `lobby.js room.create.test / testAck`）。
//
//   node tools/smoke-testmode.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll]
//
// 脚本自己起两台服务器（都绑 127.0.0.1）：
//   * `SP_TEST_MODE=1`（端口 3161）：`welcome.testMode` 为 true；`room.create.test` 建得出测试房，
//     `room.state.test === true`；客人 / 观战者不带 `testAck` ⇒ `TEST_CONFIRM`，带了才进；测试房开得了局。
//   * 未设 `SP_TEST_MODE`（端口 3162）：`welcome` 不带 `testMode`；`room.create.test` ⇒ `TEST_DISABLED`；
//     普通房间照旧建、照旧进（没有 `test` 键）。
//   * 测试房开局后的 `g.test`：未知命令 / 非房主 / 坏参数 / 过大载荷各自命中判据；有效命令 ok 且
//     `m.public` 带 `test: true` 与 `testLog` 行；普通房间的 `g.test` ⇒ `TEST_FORBIDDEN`。
import { spawn } from 'node:child_process';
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

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
let ridSeq = 0;

const children = [];
const stopAll = () => { for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } } };
process.on('exit', stopAll);

async function startServer(port, env) {
  const child = spawn('dotnet', [dll, '--app', appDir, '--port', String(port)], {
    stdio: ['ignore', 'pipe', 'pipe'],
    env: { ...process.env, ...env },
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

class Client {
  constructor() { this.frames = []; this.waiters = []; }
  static async connect(port, name) {
    const c = new Client();
    c.ws = new WebSocket(`ws://127.0.0.1:${port}/ws`);
    await new Promise((res, rej) => {
      const t = setTimeout(() => rej(new Error('连接超时')), 30000);
      c.ws.onopen = () => { clearTimeout(t); res(); };
      c.ws.onerror = () => rej(new Error('连接失败'));
    });
    c.ws.onmessage = (ev) => {
      const m = JSON.parse(String(ev.data));
      c.frames.push(m);
      for (const w of c.waiters.slice()) if (w.match(m)) { c.waiters.splice(c.waiters.indexOf(w), 1); w.res(m); }
    };
    c.ws.send(JSON.stringify({ t: 'hello', name }));
    c.welcome = await c.waitFor('welcome', () => true, 60000);
    return c;
  }
  waitFor(t, match = () => true, ms = 4000) {
    const hit = this.frames.find((m) => m.t === t && match(m));
    if (hit) return Promise.resolve(hit);
    return new Promise((res, rej) => {
      const w = { match: (m) => m.t === t && match(m), res };
      this.waiters.push(w);
      setTimeout(() => {
        const i = this.waiters.indexOf(w);
        if (i >= 0) { this.waiters.splice(i, 1); rej(new Error(`waitFor ${t} 超时`)); }
      }, ms);
    });
  }
  async request(msg) {
    const rid = ++ridSeq;
    this.frames.length = 0;
    this.ws.send(JSON.stringify({ ...msg, rid }));
    const deadline = Date.now() + 8000;
    while (Date.now() < deadline) {
      const m = this.frames.find((x) => (x.t === 'ok' || x.t === 'error') && x.rid === rid);
      if (m) return m;
      await sleep(10);
    }
    throw new Error(`request ${msg.t} 超时`);
  }
  close() { try { this.ws.close(); } catch { /* 已关 */ } }
}

// ---- ① 开测试模式的服务器 ----------------------------------------------------------------
const A_PORT = 3161;
const on = await startServer(A_PORT, { SP_TEST_MODE: '1' });
check('开着测试模式的服务器起来了', on.up, { err: on.err().slice(-300) });
if (!on.up) { stopAll(); process.exit(1); }

const a = await Client.connect(A_PORT, 'TestHost');
const mods = a.welcome.mods?.digest || null;
const withMods = (msg) => (mods ? { ...msg, mods } : {});
check('welcome 带 testMode: true', a.welcome.testMode === true, Object.keys(a.welcome));

const plainCreated = await a.request(withMods({ t: 'room.create', mode: 'coop', difficulty: 'NORMAL' }));
const plainState = await a.waitFor('room.state', (s) => s.code);
check('普通房间不带 test 键', plainCreated.t === 'ok' && !('test' in plainState), plainState);
await a.request({ t: 'room.leave' });

const made = await a.request(withMods({ t: 'room.create', mode: 'coop', difficulty: 'NORMAL', test: true }));
const testState = await a.waitFor('room.state', (s) => s.code);
check('room.create.test ⇒ 测试房 + room.state.test === true',
  made.t === 'ok' && testState.test === true, testState);

const guest = await Client.connect(A_PORT, 'TestGuest');
const noAck = await guest.request(withMods({ t: 'room.join', code: testState.code }));
check('测试房 join 不带 testAck ⇒ TEST_CONFIRM',
  noAck.t === 'error' && noAck.code === 'TEST_CONFIRM', noAck);
const acked = await guest.request(withMods({ t: 'room.join', code: testState.code, testAck: true }));
check('带 testAck: true ⇒ 进得去', acked.t === 'ok', acked);

const spectator = await Client.connect(A_PORT, 'TestWatcher');
const watchNoAck = await spectator.request({ t: 'room.spectate', code: testState.code });
check('测试房 spectate 不带 testAck ⇒ TEST_CONFIRM',
  watchNoAck.t === 'error' && watchNoAck.code === 'TEST_CONFIRM', watchNoAck);
const watchAcked = await spectator.request({ t: 'room.spectate', code: testState.code, testAck: true });
check('观战带 testAck: true ⇒ 进得去', watchAcked.t === 'ok', watchAcked);

await guest.request({ t: 'room.ready', ready: true });
const started = await a.request({ t: 'room.start' });
check('测试房开得了局', started.t === 'ok', started);
// 开局那一帧是整帧：`test: true` 只在整帧里（增量帧只带变化项）。
const firstPub = await a.waitFor('m.public', (m) => m.test === true, 5000);
check('测试房的 m.public 带 test 标记', firstPub.test === true, Object.keys(firstPub));

// ---- ③ 测试房里的 g.test（对局内测试命令面）-----------------------------------------------
const unknownCmd = await a.request({ t: 'g.test', cmd: 'nope' });
check('未知测试命令 ⇒ BAD_MSG', unknownCmd.t === 'error' && unknownCmd.code === 'BAD_MSG', unknownCmd);
const guestCmd = await guest.request({ t: 'g.test', cmd: 'funds', args: { amount: 10 } });
check('非房主 g.test ⇒ NOT_HOST', guestCmd.t === 'error' && guestCmd.code === 'NOT_HOST', guestCmd);
const badArg = await a.request({ t: 'g.test', cmd: 'funds', args: { amount: 'x' } });
check('参数类型不对 ⇒ BAD_TARGET', badArg.t === 'error' && badArg.code === 'BAD_TARGET', badArg);
const oversize = await a.request({ t: 'g.test', cmd: 'funds', args: { note: 'x'.repeat(100) } });
check('过大的 g.test 体 ⇒ BAD_TARGET（guardTestMessage 先换成 oversize）',
  oversize.t === 'error' && oversize.code === 'BAD_TARGET', oversize);
a.frames.length = 0;
const funds = await a.request({ t: 'g.test', cmd: 'funds', args: { amount: 100 } });
// 这一帧可能是增量帧（只带变化的键）—— testLog 在基线里，变化的行会随 delta 过来。
const testPub = await a.waitFor('m.public', (m) => {
  const log = Array.isArray(m.testLog) ? m.testLog
    : (m.delta && Array.isArray(m.delta.testLog) ? m.delta.testLog : null);
  return !!log && log.some((r) => r.cmd === 'funds' && r.ok === true);
}, 5000);
const logRows = Array.isArray(testPub.testLog) ? testPub.testLog
  : (testPub.delta && Array.isArray(testPub.delta.testLog) ? testPub.delta.testLog : []);
check('房主 g.test(funds) ⇒ ok，m.public（或其增量）带 testLog 行',
  funds.t === 'ok' && logRows.some((r) => r.cmd === 'funds' && r.ok === true), { funds, log: logRows.slice(-3) });

guest.close();
spectator.close();
a.close();

// ---- ④ 普通房间的 g.test ⇒ TEST_FORBIDDEN ------------------------------------------------
{
  const normalHost = await Client.connect(A_PORT, 'NormalHost');
  const nMods = normalHost.welcome.mods?.digest || null;
  const nCreate = await normalHost.request(nMods
    ? { t: 'room.create', mode: 'solo', difficulty: 'NORMAL', mods: nMods }
    : { t: 'room.create', mode: 'solo', difficulty: 'NORMAL' });
  const nStart = await normalHost.request({ t: 'room.start' });
  const forbidden = await normalHost.request({ t: 'g.test', cmd: 'funds', args: { amount: 1 } });
  check('普通房间的 g.test ⇒ TEST_FORBIDDEN',
    nCreate.t === 'ok' && nStart.t === 'ok' && forbidden.t === 'error' && forbidden.code === 'TEST_FORBIDDEN',
    { nCreate, nStart, forbidden });
  normalHost.close();
}

// ---- ② 关着测试模式的服务器 --------------------------------------------------------------
const B_PORT = 3162;
const off = await startServer(B_PORT, { SP_TEST_MODE: 'off' });
check('关着测试模式的服务器起来了', off.up, { err: off.err().slice(-300) });
if (off.up) {
  const b = await Client.connect(B_PORT, 'PlainHost');
  const bMods = b.welcome.mods?.digest || null;
  const withBMods = (msg) => (bMods ? { ...msg, mods: bMods } : {});
  check('welcome 不带 testMode', !('testMode' in b.welcome), Object.keys(b.welcome));
  const refused = await b.request(withBMods({ t: 'room.create', mode: 'coop', difficulty: 'NORMAL', test: true }));
  check('room.create.test ⇒ TEST_DISABLED', refused.t === 'error' && refused.code === 'TEST_DISABLED', refused);
  const normal = await b.request(withBMods({ t: 'room.create', mode: 'coop', difficulty: 'NORMAL' }));
  const normalState = await b.waitFor('room.state', (s) => s.code);
  check('普通房间照旧建得起来（不带 test 键）', normal.t === 'ok' && !('test' in normalState), normalState);
  const plainGuest = await Client.connect(B_PORT, 'PlainGuest');
  const plainJoined = await plainGuest.request(withBMods({ t: 'room.join', code: normalState.code }));
  check('普通房 join 不需要 testAck', plainJoined.t === 'ok', plainJoined);
  plainGuest.close();
  b.close();
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
stopAll();
process.exit(failed.length ? 1 : 0);
