// tools/smoke-accounts.mjs — `SP_ACCOUNTS=1` 的账号库（server/accounts.js）与 `hello` 认证（net.js onHelloMsg）。
//
//   node tools/smoke-accounts.mjs [--dll artifacts/.../Stronghold.Server.dll]
//
// 覆盖：
//   ① 没有 `auth` ⇒ `AUTH_REQUIRED`（账号开着时未认证连接不许建房）；
//   ② 注册：弱口令（< 8 位 / 控制字符）⇒ `WEAK_PASSWORD`；成功 ⇒ welcome 的 name 是账号名、playerId 形如
//      `p_<20 hex>`；`accounts.json` 只有 salt/hash 的十六进制，**没有明文口令**；
//   ③ 登录：名字按 NFC + 小写匹配（`alice` 登进 `Alice`）；错口令 ⇒ `BAD_CREDENTIALS`；对口令 ⇒ 同一 playerId、
//      `resumed: true`、顶掉旧连接（4001）；重名注册 ⇒ `NAME_TAKEN`；
//   ④ 同一条连接重复 hello：不再要口令（`resumed: false`、token 不变），换名字 ⇒ `BAD_CREDENTIALS`；
//   ⑤ `/api/records/account/<NAME>`：没有账号库 ⇒ `NOT_ENABLED`；有库但没打过 ⇒ `RECORD_NOT_FOUND`；
//      有战绩 ⇒ 只回本人的一行（无 `id`、无购卡明细、`purchases: null`）；
//   ⑥ 重启后同一账号拿到同一 playerId（持久化）；认证限流：同一网络键 8 次失败后第 9 次 `RATE`。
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
const tempApp = path.resolve('artifacts', 'accounts-app');
const stateDir = path.resolve('artifacts', 'accounts-state');
const stateDir2 = path.resolve('artifacts', 'accounts-state-2');
const stateDir3 = path.resolve('artifacts', 'accounts-state-3');

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

// ---- 合成 app：gates-app 的代码面 + 空数据面（账号库与玩法数据无关）-------------------------------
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
for (const dir of [stateDir, stateDir2, stateDir3]) fs.rmSync(dir, { recursive: true, force: true });

function startServer(port, state, { accounts = false } = {}) {
  const env = { ...process.env };
  if (accounts) env.SP_ACCOUNTS = '1'; else delete env.SP_ACCOUNTS;
  const child = spawn('dotnet', [dll, '--app', tempApp, '--host', '127.0.0.1', '--port', String(port), '--state', state],
    { stdio: ['ignore', 'pipe', 'pipe'], env });
  const logs = { out: '', err: '' };
  child.stdout.on('data', (d) => { logs.out += String(d); });
  child.stderr.on('data', (d) => { logs.err += String(d); });
  const exited = new Promise((res) => child.on('exit', (code) => res(code)));
  return { child, logs, stop: async () => { try { child.kill(); } catch { /* 已退出 */ } await exited; } };
}
async function waitUp(port) {
  for (let i = 0; i < 160; i++) {
    await sleep(500);
    try { if ((await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).ok) return true; } catch { /* 还没起来 */ }
  }
  return false;
}

let ridSeq = 0;
class Client {
  constructor() { this.frames = []; this.closed = null; }
  static async open(port) {
    const c = new Client();
    c.ws = new WebSocket(`ws://127.0.0.1:${port}/ws`);
    await new Promise((res, rej) => {
      const t = setTimeout(() => rej(new Error('连接超时（服务器没起？）')), 120000);
      c.ws.onopen = () => { clearTimeout(t); res(); };
      c.ws.onerror = () => rej(new Error('连接失败'));
    });
    c.ws.onmessage = (ev) => c.frames.push(JSON.parse(String(ev.data)));
    c.ws.onclose = (ev) => { c.closed = { code: ev.code, reason: ev.reason }; };
    return c;
  }
  /** 发一条（或第 N 条）`hello`，按 rid 等 welcome / error。 */
  async hello(fields) {
    const rid = ++ridSeq;
    this.frames.length = 0;
    this.ws.send(JSON.stringify({ t: 'hello', rid, ...fields }));
    const deadline = Date.now() + 60000;
    while (Date.now() < deadline) {
      const m = this.frames.find((x) => x.rid === rid && (x.t === 'welcome' || x.t === 'error'));
      if (m) return m;
      await sleep(10);
    }
    throw new Error('hello 超时');
  }
  close() { try { this.ws.close(); } catch { /* 已关 */ } }
}

async function getJson(port, route) {
  const res = await fetch(`http://127.0.0.1:${port}${route}`, { cache: 'no-store' });
  let body = null;
  try { body = await res.json(); } catch { /* 非 JSON */ }
  return { status: res.status, body };
}

const PASSWORD = 'correct horse battery';
const srvA = startServer(3271, stateDir, { accounts: true });
let playerId = null;
try {
  check('账号开着：服务器起来', await waitUp(3271), srvA.logs.err.slice(-600));
  check('启动日志说出账号库（[accounts] enabled (SP_ACCOUNTS)）',
    srvA.logs.out.includes('[accounts] enabled (SP_ACCOUNTS)'), srvA.logs.out.split(/\r?\n/).filter((l) => l.includes('[accounts]')));

  const anon = await Client.open(3271);
  const noAuth = await anon.hello({ name: 'Anon' });
  check('没有 auth ⇒ AUTH_REQUIRED（不建会话、不发 welcome）',
    noAuth.t === 'error' && noAuth.code === 'AUTH_REQUIRED', noAuth);
  anon.close();

  const short = await Client.open(3271);
  const weak = await short.hello({ name: 'Alice', auth: 'register', password: 'short' });
  check('注册弱口令（< 8 位）⇒ WEAK_PASSWORD', weak.t === 'error' && weak.code === 'WEAK_PASSWORD', weak);
  const ctrl = await short.hello({ name: 'Alice', auth: 'register', password: 'long\npassword' });
  check('注册口令带控制字符 ⇒ WEAK_PASSWORD', ctrl.t === 'error' && ctrl.code === 'WEAK_PASSWORD', ctrl);
  short.close();

  const reg = await Client.open(3271);
  const registered = await reg.hello({ name: 'Alice', auth: 'register', password: PASSWORD });
  playerId = registered.playerId;
  check('注册成功 ⇒ welcome，name 是账号名', registered.t === 'welcome' && registered.name === 'Alice', registered);
  check('账号 playerId 形如 p_<20 hex>（稳定身份）',
    /^p_[0-9a-f]{20}$/.test(playerId || '') && registered.playerId === playerId, { playerId, welcome: registered.playerId });

  const dbFile = path.join(stateDir, 'accounts.json');
  const dbText = fs.existsSync(dbFile) ? fs.readFileSync(dbFile, 'utf8') : '';
  const db = dbText ? JSON.parse(dbText) : null;
  check('accounts.json 落盘：version 1、一条 Alice、salt 32 / hash 64 位小写十六进制',
    db && db.version === 1 && db.accounts?.length === 1 && db.accounts[0].name === 'Alice'
      && db.accounts[0].playerId === playerId
      && /^[0-9a-f]{32}$/.test(db.accounts[0].salt) && /^[0-9a-f]{64}$/.test(db.accounts[0].hash), db);
  check('口令库没有明文口令（也不回显）', dbText.length > 0 && !dbText.includes(PASSWORD), dbText.slice(0, 120));

  const login = await Client.open(3271);
  const wrongPass = await login.hello({ name: 'alice', auth: 'login', password: 'wrong password 1' });
  check('登录名按 NFC + 小写匹配（alice），错口令 ⇒ BAD_CREDENTIALS',
    wrongPass.t === 'error' && wrongPass.code === 'BAD_CREDENTIALS', wrongPass);
  const ok = await login.hello({ name: 'alice', auth: 'login', password: PASSWORD });
  check('登录成功 ⇒ 同一 playerId、resumed: true、name 是注册时的写法（Alice）',
    ok.t === 'welcome' && ok.playerId === playerId && ok.resumed === true && ok.name === 'Alice', ok);
  let oldClose = reg.closed;
  for (let i = 0; i < 300 && !oldClose; i++) { await sleep(20); oldClose = reg.closed; }
  check('旧连接被顶掉（4001 session replaced）', oldClose?.code === 4001, oldClose);

  const dup = await Client.open(3271);
  const taken = await dup.hello({ name: 'Alice', auth: 'register', password: 'another password' });
  check('重名注册 ⇒ NAME_TAKEN', taken.t === 'error' && taken.code === 'NAME_TAKEN', taken);
  dup.close();

  const repeat = await login.hello({ name: 'Alice' });
  check('同一条连接重复 hello：不再要口令（resumed: false，token 不变）',
    repeat.t === 'welcome' && repeat.resumed === false && repeat.token === ok.token && repeat.name === 'Alice', repeat);
  const rename = await login.hello({ name: 'Bob' });
  check('已认证连接重复 hello 换名字 ⇒ BAD_CREDENTIALS（名字永远是账号名）',
    rename.t === 'error' && rename.code === 'BAD_CREDENTIALS', rename);

  const none = await getJson(3271, '/api/records/account/Alice');
  check('有账号库、没打过 ⇒ 404 RECORD_NOT_FOUND（不是 NOT_ENABLED）',
    none.status === 404 && none.body?.error === 'RECORD_NOT_FOUND', none);
  login.close();
} finally {
  await srvA.stop();
}

// ---- 战绩面：种一条记录（账号自己的 playerId），重启后仍能查到 ------------------------------------
const record = {
  v: 1, id: 'r-accounts-1', code: 'HADE', matchNo: 1, finishedAt: 1700000000000,
  mode: 'solo', difficulty: 'NORMAL', victory: true, roundsPassed: 5, durationMs: 123456,
  players: [{
    playerId, seat: 0, name: 'Alice', isBot: false, victory: true, roundsPassed: 5, damageSharePct: 100,
    stats: {
      dmgDealt: 100, bossDamage: 0, kills: 3, activatedLayers: 1, buys: 2, refreshes: 1, merges: 0,
      itemsEquipped: 0, gold: 10, perfectRounds: 0, leaks: 0, lpLost: 0,
    },
    bonds: [{ bondId: 'b1', name: '盟约', layers: 2, active: true }],
    purchases: [{ kind: 'chess', id: 'c1', name: '棋子', count: 1, spent: 3, byRound: { 1: 1 } }],
  }],
};
fs.writeFileSync(path.join(stateDir, 'match-records.jsonl'), JSON.stringify(record) + '\n');

const srvA2 = startServer(3271, stateDir, { accounts: true });
try {
  check('重启（同一 state）：服务器起来', await waitUp(3271), srvA2.logs.err.slice(-600));
  const back = await Client.open(3271);
  const relogin = await back.hello({ name: 'Alice', auth: 'login', password: PASSWORD });
  check('重启后登录：同一 playerId（账号的稳定身份跨会话/跨进程）',
    relogin.t === 'welcome' && relogin.playerId === playerId, { relogin, playerId });
  const mine = await getJson(3271, '/api/records/account/ALICE');
  check('战绩：/api/records/account/ALICE ⇒ 200（名字大小写同一套键）',
    mine.status === 200 && mine.body?.code === 'HADE' && mine.body?.ownSeat === 0, mine);
  check('账号面只有本人一行：无 id、无购卡明细（purchases: null）、名字可见',
    mine.body && mine.body.id === undefined && mine.body.players?.length === 1
      && mine.body.players[0].name === 'Alice' && mine.body.players[0].purchases === null
      && mine.body.players[0].nameHidden === false, mine.body);
  const stranger = await getJson(3271, '/api/records/account/Nobody');
  check('没有这个账号 ⇒ 404 RECORD_NOT_FOUND', stranger.status === 404 && stranger.body?.error === 'RECORD_NOT_FOUND', stranger);
  const unicodeName = await getJson(3271, '/api/records/account/' + encodeURIComponent('阿丽丝'));
  check('非 ASCII 名字（Kestrel 解一次码）⇒ 404 RECORD_NOT_FOUND（不是 400/500）',
    unicodeName.status === 404 && unicodeName.body?.error === 'RECORD_NOT_FOUND', unicodeName);
  const tooLong = await getJson(3271, '/api/records/account/' + 'x'.repeat(65));
  check('名字超过 64 码点 ⇒ 与「没打过」同答复（404 RECORD_NOT_FOUND）',
    tooLong.status === 404 && tooLong.body?.error === 'RECORD_NOT_FOUND', tooLong);
  back.close();
} finally {
  await srvA2.stop();
}

// ---- 没开 SP_ACCOUNTS：握手逐字节不变，账号路 404 NOT_ENABLED ----------------------------------
const srvB = startServer(3272, stateDir2, { accounts: false });
try {
  check('没开账号：服务器起来', await waitUp(3272), srvB.logs.err.slice(-600));
  const plain = await Client.open(3272);
  const plainHello = await plain.hello({ name: 'NoAccount' });
  check('没开账号：不带 auth 也照常 welcome（握手从前的路）',
    plainHello.t === 'welcome' && plainHello.name === 'NoAccount' && plainHello.resumed === false, plainHello);
  const off = await getJson(3272, '/api/records/account/Alice');
  check('没开账号：/api/records/account/<NAME> ⇒ 404 NOT_ENABLED（功能不存在）',
    off.status === 404 && off.body?.error === 'NOT_ENABLED', off);
  plain.close();
} finally {
  await srvB.stop();
}

// ---- 认证限流：同一网络键 8 次失败后第 9 次 RATE -----------------------------------------------
const srvC = startServer(3273, stateDir3, { accounts: true });
try {
  check('限流实例：服务器起来', await waitUp(3273), srvC.logs.err.slice(-600));
  const spam = await Client.open(3273);
  const codes = [];
  for (let i = 0; i < 9; i++) {
    const res = await spam.hello({ name: 'Ghost', auth: 'login', password: 'whatever 123' });
    codes.push(res.code ?? res.t);
  }
  check('前 8 次是 BAD_CREDENTIALS（桶满 8）', codes.slice(0, 8).every((c) => c === 'BAD_CREDENTIALS'), codes);
  check('第 9 次 ⇒ RATE（按客户端网络键限流）', codes[8] === 'RATE', codes);
  spam.close();
} finally {
  await srvC.stop();
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
