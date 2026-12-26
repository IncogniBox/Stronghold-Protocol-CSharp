// tools/smoke-limits.mjs — 每网络键上限（`net.js clientAddress / admission`、`lobby.js` 的房量 / 对局量）。
//
//   node tools/smoke-limits.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll]
//
// 脚本自己起服务器（`SP_MAX_CONNECTIONS_PER_ADDR=4`、`SP_MAX_ROOMS_PER_ADDR=2`、`SP_MAX_MATCHES_PER_ADDR=1`、
// `SP_MAX_ROOMS=8`）。客户端用发行包自带的 `ws`，靠 `CF-Connecting-IP` 换网络键；不带这个头的是本地端，
// **从不**按网络限流（`clientAddress` 的 key = null）。
//
// 断言：
//   ① 本地端（无转发头）不受每网络房量限制：3 间房都能建；
//   ② 连接上限：同一个键 4 条 socket 放行，第 5 条在升级时被 429 拒绝；
//   ③ 房量上限：同一个键 2 间房 ok，第 3 间 ⇒ RATE `too many rooms from your network`；
//      「只带我一个真人」的旧房在换房时不算名额（leaving 调整）；
//   ④ 对局上限：同一个键已经有一局在跑 ⇒ 再开局 ⇒ RATE `too many running matches from your network`；
//   ⑤ 进程房量：`maxRooms` 满后建房 ⇒ INTERNAL `too many rooms`。
import { spawn } from 'node:child_process';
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
const port = Number(argOf('--port') || 3151);
const base = `http://127.0.0.1:${port}`;
const wsUrl = `ws://127.0.0.1:${port}/ws`;

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
let ridSeq = 0;

const wsMod = await import(pathToFileURL(path.join(appDir, 'node_modules', 'ws', 'index.js')).href);
const WS = wsMod.WebSocket || wsMod.default?.WebSocket || wsMod.default;

// ---- 起被测服务器 ---------------------------------------------------------------------------
const child = spawn('dotnet', [dll, '--app', appDir, '--port', String(port)], {
  stdio: ['ignore', 'pipe', 'pipe'],
  env: {
    ...process.env,
    SP_MAX_CONNECTIONS_PER_ADDR: '4',
    SP_MAX_ROOMS_PER_ADDR: '2',
    SP_MAX_MATCHES_PER_ADDR: '1',
    SP_MAX_ROOMS: '8',
    SP_GRACE_MS: '1000',
  },
});
let out = '';
let err = '';
child.stdout.on('data', (d) => { out += String(d); });
child.stderr.on('data', (d) => { err += String(d); });
const stop = () => { try { child.kill(); } catch { /* 已经退出 */ } };
process.on('exit', stop);

let up = false;
for (let i = 0; i < 120 && !up; i++) {
  await sleep(500);
  try { up = (await fetch(`${base}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
}
check('服务器起来了（/healthz 200）', up, { out: out.slice(-300), err: err.slice(-300) });
if (!up) { stop(); process.exit(1); }

const healthz = async () => (await (await fetch(`${base}/healthz`, { cache: 'no-store' })).json());
const waitRooms = async (want, ms = 5000) => {
  const deadline = Date.now() + ms;
  while (Date.now() < deadline) {
    if ((await healthz()).rooms === want) return true;
    await sleep(100);
  }
  return false;
};

class Client {
  constructor(sock) { this.sock = sock; this.frames = []; this.waiters = []; }
  static connect(name, ip) {
    return new Promise((resolve, reject) => {
      const sock = new WS(wsUrl, ip ? { headers: { 'cf-connecting-ip': ip } } : {});
      const c = new Client(sock);
      sock.on('message', (data) => {
        const m = JSON.parse(String(data));
        c.frames.push(m);
        for (const w of c.waiters.slice()) if (w.match(m)) { c.waiters.splice(c.waiters.indexOf(w), 1); w.res(m); }
      });
      sock.on('unexpected-response', (req, res) => {
        try { res.destroy(); } catch { /* ignore */ }
        reject(Object.assign(new Error('HTTP ' + res.statusCode), { status: res.statusCode }));
      });
      sock.on('error', (e) => reject(e));
      sock.on('open', async () => {
        try {
          sock.send(JSON.stringify({ t: 'hello', name }));
          c.welcome = await c.waitFor('welcome', () => true, 30000);
          resolve(c);
        } catch (e) { reject(e); }
      });
    });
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
    this.sock.send(JSON.stringify({ ...msg, rid }));
    const deadline = Date.now() + 8000;
    while (Date.now() < deadline) {
      const m = this.frames.find((x) => (x.t === 'ok' || x.t === 'error') && x.rid === rid);
      if (m) return m;
      await sleep(10);
    }
    throw new Error(`request ${msg.t} 超时`);
  }
  close() { try { this.sock.close(); } catch { /* 已关 */ } }
}

const anyWelcome = await Client.connect('Rid');
const mods = anyWelcome.welcome.mods?.digest || null;
const withMods = (msg) => (mods ? { ...msg, mods } : msg);
anyWelcome.close();
await sleep(200);

// ---- ① 本地端（无转发头）不受每网络房量限制 ------------------------------------------------
{
  const locals = [];
  let ok = 0;
  for (let i = 0; i < 3; i++) {
    const c = await Client.connect('Local' + i);
    locals.push(c);
    const r = await c.request(withMods({ t: 'room.create', mode: 'coop', difficulty: 'NORMAL' }));
    if (r.t === 'ok') ok++;
  }
  check('本地端没有网络键 ⇒ 建 3 间房都放行（每网络上限 2 不生效）', ok === 3, ok);
  for (const c of locals) { await c.request({ t: 'room.leave' }); c.close(); }
  check('三间房都释放（/healthz.rooms=0）', await waitRooms(0), (await healthz()).rooms);
}

// ---- ② 连接上限（maxConnectionsPerAddr = 4）------------------------------------------------
const K1 = '198.51.100.11';
let status5 = null;
{
  const held = [];
  for (let i = 0; i < 4; i++) held.push(await Client.connect('Conn' + i, K1));
  check('同一个网络键 4 条 socket 都能连上', held.every((c) => c.welcome?.playerId), held.length);
  try {
    await Client.connect('Conn5', K1);
  } catch (e) {
    status5 = e.status || null;
  }
  check('第 5 条 socket 在升级时被 429（Too Many Requests）', status5 === 429, status5);
  for (const c of held) c.close();
  await sleep(300);
}

// ---- ③ 房量上限（maxRoomsPerAddr = 2）------------------------------------------------------
const K2 = '198.51.100.12';
{
  const c1 = await Client.connect('RoomC1', K2);
  const c2 = await Client.connect('RoomC2', K2);
  const r1 = await c1.request(withMods({ t: 'room.create', mode: 'coop', difficulty: 'NORMAL' }));
  const r2 = await c2.request(withMods({ t: 'room.create', mode: 'coop', difficulty: 'NORMAL' }));
  check('同一个网络键建 2 间房都 ok', r1.t === 'ok' && r2.t === 'ok', { r1, r2 });

  const c3 = await Client.connect('RoomC3', K2);
  const r3 = await c3.request(withMods({ t: 'room.create', mode: 'coop', difficulty: 'NORMAL' }));
  check('第 3 间 ⇒ RATE + too many rooms from your network',
    r3.t === 'error' && r3.code === 'RATE' && /too many rooms from your network/.test(r3.detail || ''), r3);

  // leaving 调整：c1 是它那间房里唯一的真人，换房时旧房随这次建房消失，不占名额。
  const again = await c1.request(withMods({ t: 'room.create', mode: 'coop', difficulty: 'NORMAL' }));
  check('换房（旧房只有我一个真人）不撞房量上限', again.t === 'ok', again);
  const c4 = await Client.connect('RoomC4', K2);
  const r4 = await c4.request(withMods({ t: 'room.create', mode: 'coop', difficulty: 'NORMAL' }));
  check('换房之后仍只有 2 个名额 ⇒ 再建 ⇒ RATE',
    r4.t === 'error' && r4.code === 'RATE' && /too many rooms from your network/.test(r4.detail || ''), r4);

  for (const c of [c1, c2, c3, c4]) { await c.request({ t: 'room.leave' }); c.close(); }
  check('房量用例的房间都释放（/healthz.rooms=0）', await waitRooms(0), (await healthz()).rooms);
}

// ---- ④ 对局上限（maxMatchesPerAddr = 1）----------------------------------------------------
const K3 = '198.51.100.13';
{
  const m1 = await Client.connect('MatchC1', K3);
  const created1 = await m1.request(withMods({ t: 'room.create', mode: 'solo', difficulty: 'NORMAL' }));
  const started1 = await m1.request({ t: 'room.start' });
  check('第一个单人局开起来', created1.t === 'ok' && started1.t === 'ok', { created1, started1 });
  await sleep(500); // 让 StartMatch 真的把 matchKey 落到房间上（回复先于引擎调用）

  const m2 = await Client.connect('MatchC2', K3);
  const created2 = await m2.request(withMods({ t: 'room.create', mode: 'solo', difficulty: 'NORMAL' }));
  const started2 = await m2.request({ t: 'room.start' });
  check('同一个网络键第二局 ⇒ RATE + too many running matches from your network',
    created2.t === 'ok' && started2.t === 'error' && started2.code === 'RATE'
    && /too many running matches from your network/.test(started2.detail || ''), started2);

  for (const c of [m1, m2]) { await c.request({ t: 'room.leave' }); c.close(); }
  check('对局用例的房间都释放（/healthz.rooms=0）', await waitRooms(0), (await healthz()).rooms);
}

// ---- ⑤ 进程房量（maxRooms = 8）------------------------------------------------------------
{
  const held = [];
  let ok = 0;
  for (let i = 0; i < 8; i++) {
    const c = await Client.connect('Cap' + i, `203.0.113.${i + 1}`);
    held.push(c);
    const r = await c.request(withMods({ t: 'room.create', mode: 'coop', difficulty: 'NORMAL' }));
    if (r.t === 'ok') ok++;
  }
  check('8 间房（maxRooms=8）都建得起来', ok === 8, ok);
  const extra = await Client.connect('CapExtra', '203.0.113.99');
  held.push(extra);
  const refused = await extra.request(withMods({ t: 'room.create', mode: 'coop', difficulty: 'NORMAL' }));
  check('第 9 间 ⇒ INTERNAL + too many rooms',
    refused.t === 'error' && refused.code === 'INTERNAL' && /too many rooms/.test(refused.detail || ''), refused);
  for (const c of held) { try { await c.request({ t: 'room.leave' }); } catch { /* 没房间 */ } c.close(); }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
stop();
process.exit(failed.length ? 1 : 0);
