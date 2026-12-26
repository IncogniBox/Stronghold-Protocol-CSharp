// tools/dump-matchcombatclient.mjs
//
// server/match/match/combat.js 的 `_startCombatClient`（客户端开战 / 观战分配）对拍（第 586 批）。
// 用法：node tools/dump-matchcombatclient.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchcombatclient.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const C = await import('../reference/app/server/match/match/combat.js');
const CC = await import('../reference/app/server/match/match/clientCombat.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
// 0.4：大战场退场（没有 shared/layout.js），一位棋手一块普通场地。

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
}, 'mode_multi_hard');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)));
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const items = [];
const probes = [];
const put = (name, value) => items.push({ name, want: canon(value) });

const mkPs = (id, seat, over = {}) => ({
  playerId: id, seat, alive: true, isBot: false, left: false, connected: true,
  board: new Map(), bounties: [], battleInput: ({ side, colOffset }) => ({ side, colOffset }), ...over,
});

const mkHost = (opts = {}) => {
  const log = [];
  const players = new Map((opts.players ?? []).map((p) => [p.playerId, p]));
  const spectators = new Map((opts.spectators ?? []).map((p) => [p.playerId, p]));
  const order = opts.players ?? [];
  const proto = Object.create(C.MatchCombat.prototype);
  Object.defineProperties(proto, Object.getOwnPropertyDescriptors(CC.MatchClientCombat.prototype));
  const m = Object.assign(Object.create(proto), {
    gd, round: 1, stageId: null, modeId: 'mode_multi_hard', seed: 42,
    data: { config: {} }, cs: null, vs: null,
    ds: 'DS', battleContent: 'kits', log: { warn: () => {} },
    workshopKits: null, bossHitLimit: undefined, morphPairing: 'official', rules: null,
    battlePrefix: 'b', _battleSeq: 0, watchers: new Map(), watchPref: new Map(opts.watchPref ?? []),
    players, spectators, order, clientCombat: true, phase: 'PREP', lastResults: new Map(), deadline: 0,
    wave: { timeLimit: 90 },
    sched: { now: () => 1000, instant: !!opts.instant },
    _clockNow() { return 1000; },
    gameSpeed: 2, paused: false,
    devExtraEnemies: [], reconTrialSpawns: [], devEnemyOverrides: null,
    reportError(label, e) { log.push(['reportError', label, String(e && e.message)]); },
    markPublic() { log.push(['markPublic']); },
    dispatch(ps, hook, ev) { log.push(['dispatch', ps.playerId, hook]); },
    sendTo(pid, msg) { log.push(['send', pid, msg.t, msg.fieldId ?? null, !!msg.watch]); return true; },
    later(delay, fn) { return 't' + delay; },
    guard(fn) { fn(); },
    watchersOf() { return []; },
    _runOnServer(f, reason) { log.push(['runOnServer', f.fieldId, reason]); },
    _spectatorSpec(f) { return f.spec; },
    normalGroups() { return m.order.filter((q) => q.alive).slice().sort((a, b) => a.seat - b.seat).map((ps) => [{ ps, side: 'L' }]); },
    alivePlayers() { return m.order.filter((q) => q.alive); },
    _viewers() {
      const out = m.order.filter((ps) => !ps.isBot && !ps.left);
      for (const s of m.spectators.values()) out.push(s);
      return out;
    },
    _watchTargetOf(ps) {
      const ok = (pid) => { const t = typeof pid === 'string' && pid !== ps.playerId ? m.players.get(pid) : null; return !!t && t.alive && !t.left; };
      const pref = m.watchPref.get(ps.playerId);
      if (ok(pref)) return pref;
      return m.order.find((q) => ok(q.playerId))?.playerId ?? null;
    },
    _watchTargetField(ps, fields) {
      const pid = m._watchTargetOf(ps);
      return pid ? fields.find((f) => Array.isArray(f.players) && f.players.includes(pid)) || null : null;
    },
  });
  return { m, log };
};

const fieldsSum = (fields) => fields.map((f) => ({
  fieldId: f.fieldId, kind: f.kind, players: f.players, mode: f.mode, authority: f.authority,
  battleId: f.battleId, hasSpec: !!f.spec, live: !!f.live,
}));
const stateSum = (m, log) => ({
  phase: m.phase, deadline: m.deadline, lastResults: m.lastResults.size,
  fields: fieldsSum(m.fields ?? []),
  watchers: m.watchers,
  log: log.filter((x) => x[0] !== 'dispatch'),
});

// ---- 两位真人 + 一位阵亡观战者 ---------------------------------------------------------------------------------------
{
  const players = [mkPs('p0', 0), mkPs('p1', 1), mkPs('p9', 9, { alive: false })];
  const { m, log } = mkHost({ players });
  m._startCombatClient();
  put('client.base', stateSum(m, log));
  probes.push({ name: 'client.base' });
}

// ---- 观战者跟随指定玩家 ----------------------------------------------------------------------------------------------
{
  const players = [mkPs('p0', 0), mkPs('p1', 1), mkPs('p9', 9, { alive: false })];
  const { m, log } = mkHost({ players, watchPref: [['p9', 'p1']] });
  m._startCombatClient();
  put('client.follow', stateSum(m, log));
  probes.push({ name: 'client.follow' });
}

// ---- 全机器人 → 交服务端 --------------------------------------------------------------------------------------------
{
  const players = [mkPs('p0', 0, { isBot: true }), mkPs('p1', 1, { isBot: true })];
  const { m, log } = mkHost({ players });
  m._startCombatClient();
  put('client.bots', stateSum(m, log));
  probes.push({ name: 'client.bots' });
}

// ---- 瞬时调度：deadline = 0 -----------------------------------------------------------------------------------------
{
  const players = [mkPs('p0', 0)];
  const { m, log } = mkHost({ players, instant: true });
  m._startCombatClient();
  put('client.instant', { deadline: m.deadline, watchers: m.watchers, log: log.filter((x) => x[0] !== 'dispatch') });
  probes.push({ name: 'client.instant' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchcombatclient: ' + items.length + ' items -> ' + OUT);




