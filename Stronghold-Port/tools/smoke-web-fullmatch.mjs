// tools/smoke-web-fullmatch.mjs — Web 版（原版前端 + C# 服务器）的整局冒烟。
//
// 它连的是**已经在跑的**服务器（`src/Stronghold.Server`），不是自己起一个：
//
//   dotnet run --project src\Stronghold.Server -- --app <Forge 发行包> --port 3000
//   node tools/smoke-web-fullmatch.mjs --port 3000 --app <Forge 发行包>
//
// 覆盖的路径：hello → room.create（dev，单人）→ room.start → INFO_CHECK → BATTLE_CHECK → ROUND_START →
// PREP → COMBAT → SETTLE → RESULT，并在第 2 回合的 PREP 用 `g.dev {action:'lp', lp:1}` 把 LP 压到 1
// （dev 房才有这一格；它让「第一次漏怪」直接淘汰，从而不必等满 14 回合）。
//
// 断言：`welcome.devAllowed`（本地端）、`m.result`（失败）、结算帧带 players、
// `records.mine` 回来的本人档（`ownSeat` / 昵称 / 购卡明细）、`GET /api/records/<CODE>` 的公开档。
//
// 非 dev 房（策略起草 / 机变两个交互阶段）另有一条更长的实机路径，见 HANDOFF 的「完整一局」一节。
import { readFileSync } from 'node:fs';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const port = argOf('--port') || process.env.SP_PORT || '3000';
const appDir = argOf('--app') || process.env.SP_APP_DIR;
if (!appDir) {
  console.error('需要 --app <Forge 发行包目录>（读 bands.json 用）');
  process.exit(2);
}

const log = (...a) => console.log('[' + new Date().toISOString().slice(11, 19) + ']', ...a);
const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok, detail });
  log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};

const bandsRaw = JSON.parse(readFileSync(`${appDir}/data/bands.json`, 'utf8'));
const bands = Array.isArray(bandsRaw) ? bandsRaw : Object.values(bandsRaw);

const ws = await new Promise((resolve, reject) => {
  const socket = new WebSocket(`ws://127.0.0.1:${port}/ws`);
  const timer = setTimeout(() => reject(new Error('连接超时（服务器没起？）')), 8000);
  socket.onopen = () => { clearTimeout(timer); resolve(socket); };
  socket.onerror = () => reject(new Error('连接失败'));
});

let me = null;
let room = null;
let pub = {};
let lastTag = null;
let result = null;
let latest = null;
let started = false;
let devSent = false;
const sent = new Set();

ws.onmessage = (ev) => {
  const m = JSON.parse(String(ev.data));
  if (m.t === 'welcome') {
    me = m.playerId;
    // 装了工坊包的服务器要求客户端回声 `welcome.mods.digest`（`lobby.js checkModSet`）。
    const mods = m.mods?.digest;
    check('welcome 带 devAllowed（本地端）', m.devAllowed === true, m.devAllowed);
    ws.send(JSON.stringify({ t: 'room.create', mode: 'solo', difficulty: 'NORMAL', dev: true, ...(mods ? { mods } : {}) }));
    return;
  }
  if (m.t === 'room.state') {
    room = m;
    if (!started) { started = true; ws.send(JSON.stringify({ t: 'room.start' })); }
    return;
  }
  if (m.t === 'error') { log('ERROR', m.code, m.detail || ''); return; }
  if (m.t === 'records.latest') { latest = m.record; return; }
  if (m.t === 'm.result') {
    result = m;
    log('m.result victory=' + m.victory + ' reason=' + m.reason + ' rounds=' + m.roundsPassed);
    return;
  }
  if (m.t !== 'm.public') return;
  // 增量帧：`{ t, delta: true, ...改动字段 }`（delta 只是标志位）
  if (m.delta) {
    for (const [k, v] of Object.entries(m)) {
      if (k === 't' || k === 'delta' || k === 'players' || k === 'fields' || k === 'serverNow' || k === 'rid') continue;
      if (v === null) delete pub[k]; else pub[k] = v;
    }
  } else pub = m;
  const tag = pub.phase + ':' + pub.round;
  if (tag !== lastTag) { lastTag = tag; log('phase', pub.phase, 'round=' + pub.round); }
  drive();
};

function drive() {
  const phase = pub.phase;
  const round = pub.round;
  if (phase !== 'PREP') sent.delete('ready:' + round);
  if (phase === 'INFO_CHECK') {
    const tag = 'info:' + round;
    if (!sent.has(tag)) { sent.add(tag); ws.send(JSON.stringify({ t: 'g.infoReady', setupRevision: pub.setupRevision ?? 0 })); }
    return;
  }
  if (phase === 'BAND_DRAFT') {
    const draft = pub.draft;
    if (!draft || draft.turn !== me) return;
    const tag = 'band:' + round;
    if (sent.has(tag)) return;
    sent.add(tag);
    const taken = new Set(Object.values(draft.picks || {}));
    const band = bands.find((b) => !taken.has(b.bandId) && (b.modeTypeList || []).includes('SINGLE'));
    ws.send(JSON.stringify(band ? { t: 'g.band', bandId: band.bandId } : { t: 'g.bandSkip' }));
    return;
  }
  if (phase === 'SP_DRAFT') {
    const sp = pub.sp;
    if (!sp || sp.turn !== me) return;
    const tag = 'sp:' + round;
    if (sent.has(tag)) return;
    sent.add(tag);
    ws.send(JSON.stringify({ t: 'g.choice', idx: 0 }));
    return;
  }
  if (phase === 'PREP') {
    if (!devSent && round >= 2) {
      devSent = true;
      ws.send(JSON.stringify({ t: 'g.dev', action: 'lp', lp: 1 }));
    }
    const tag = 'ready:' + round;
    if (!sent.has(tag)) { sent.add(tag); ws.send(JSON.stringify({ t: 'g.ready', ready: true })); }
  }
}

ws.send(JSON.stringify({ t: 'hello', name: '整局冒烟' }));

const finished = await new Promise((resolve) => {
  const timer = setInterval(() => { if (result) { clearInterval(timer); resolve(true); } }, 200);
  setTimeout(() => { clearInterval(timer); resolve(false); }, 420000);
});

check('收到 m.result（完整结算）', !!result, result && { victory: result.victory, reason: result.reason });
check('结算为失败（LP 见底）', result && result.victory === false, result && result.victory);
check('结算帧带 players', !!result && Array.isArray(result.players) && result.players.length === 1,
  result && (result.players || []).length);

ws.send(JSON.stringify({ t: 'records.mine' }));
await new Promise((r) => setTimeout(r, 800));
check('records.mine 回最近一局', !!latest && latest.code === (room && room.code), latest && latest.code);
check('records.latest 是本人档（昵称 + ownSeat + 购卡明细）', !!latest && latest.ownSeat === 0
  && latest.players?.[0]?.nameHidden === false && latest.players?.[0]?.purchases != null,
latest && { ownSeat: latest.ownSeat });

try {
  const res = await fetch(`http://127.0.0.1:${port}/api/records/${room && room.code}`);
  const body = await res.json();
  check('/api/records/<CODE> 200', res.status === 200, res.status);
  check('/api/records 是公开档（隐藏昵称、无购卡明细）',
    !!body && body.players?.[0]?.nameHidden === true && body.players?.[0]?.purchases === null,
    body && body.players?.[0] && { name: body.players[0].name, purchases: body.players[0].purchases });
} catch (e) {
  check('/api/records/<CODE> 200', false, String(e));
}

ws.close();
const failed = results.filter((r) => !r.ok).length;
log(failed === 0 ? `ALL PASS (${results.length})` : `FAILED ${failed}/${results.length}`, 'code=' + (room && room.code));
process.exit(failed === 0 && finished ? 0 : 1);
