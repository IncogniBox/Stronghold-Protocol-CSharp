// tools/dump-matchbossstart.mjs
//
// server/match/match/bossRounds.js 的 `startFinalAssault` 对拍（第 591 批）。
// 客户端战斗分支（`_startFinalClient` 打桩）：服务端 FieldRunner 分支留给后续批次。
// 用法：node tools/dump-matchbossstart.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbossstart.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const B = await import('../reference/app/server/match/match/bossRounds.js');
const C = await import('../reference/app/server/match/match/combat.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
const { createRng, deriveSeed } = await import('../reference/app/server/sim/rng.js');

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
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const items = [];
const probes = [];
const put = (name, value) => items.push({ name, want: canon(value) });

const mkPlayer = (id, seat, over = {}) => ({
  playerId: id, seat, name: 'N' + id, lp: 5, isBot: false, left: false, bounties: [],
  battleInput(o) { return { side: o.side, colOffset: o.colOffset }; },
  ...over,
});

const mkMatch = (opts = {}) => {
  const log = [];
  const timers = [];
  const alive = opts.alive ?? [];
  const m = Object.assign(Object.create(B.MatchBoss.prototype), {
    gd, stageId: null, modeId: 'mode_multi_hard', round: 1, seed: 4242,
    bossId: 'boss_1', hiddenBossId: 'boss_2',
    isSolo: alive.length <= 1,
    rngWaves: createRng(deriveSeed(4242, 'waves')),
    factions: [],
    order: alive,
    players: new Map(alive.map((p) => [p.playerId, p])),
    bossPairs: null, bossWaves: null,
    bossPool: null, teamLp: null, overtimeApplied: 7, deadline: 0, overtimeAt: 0, _lastPoolAt: 0,
    bossOvertimeStartReal: 0,
    phase: 'PREP', lastResults: new Map(),
    clientCombat: true,
    sched: { now: () => 1000, instant: !!opts.instant },
    gameSpeed: 2,
    dev: false, devBossOverrides: null,
    reconChannel: null, shpArea1Pool: null, shpPool: null, amaPool: null,
    _openTeamLp: B.MatchBoss.prototype._openTeamLp,
    _sanitizeSpawns: C.MatchCombat.prototype._sanitizeSpawns,
    alivePlayers() { return alive; },
    reconTrialBossFor() { return null; },
    reconBossWaveFor(r, wave) { return wave; },
    dispatch(ps, hook, ev) { log.push(['dispatch', ps.playerId, hook, ev.side ?? null, ev.mid ?? null]); },
    tickerFor(kind, names, o) { log.push(['ticker', kind, names, o.playerId, o.param]); },
    markPublic() { log.push(['markPublic']); },
    broadcast(msg) { log.push(['broadcast', msg.hp, msg.max, msg.teamLp ?? null]); },
    _defaultWatch() { log.push(['defaultWatch']); },
    watchers: new Map(),
    _authorityFor() { return 'p0'; },
    _ccField({ fieldId, kind, players, opts, boss }) {
      log.push(['ccField', fieldId, boss.poolHp, boss.poolMax]);
      return {
        cc: true, fieldId, kind, players: players.slice(), battleId: 'b.' + fieldId,
        spec: { fieldId }, battle: null, live: true, done: false, mode: null, authority: null,
        bossAcked: 0, bossBy: {}, lpAcked: 0, lpCum: 0,
      };
    },
    _launch(recs) { log.push(['launch', recs.length]); },
    _watchBossFields(recs) { log.push(['watch', recs.length]); },
    finish(r) { log.push(['finish', r.victory, r.reason]); },
    later(ms, fn) { const id = 't' + (timers.length + 1); timers.push({ id, ms, fn }); return id; },
  });
  return { m, log, timers };
};

const sharedSum = (p) => p == null ? null : { max: p.maxHp ?? null, hp: p.hp ?? null };
const fieldSum = (f) => {
  const o = f.opts ?? {};
  return {
    fieldId: f.fieldId, kind: f.kind, players: f.players, live: !!f.live, battle: f.battle ?? null,
    opts: {
      seed: o.seed, kind: o.kind, modeId: o.modeId, round: o.round, stageId: o.stageId ?? null,
      rect: o.rect, area: o.area ?? null, timeLimit: o.timeLimit, players: o.players,
      spawns: o.spawns, routes: o.routes, sharedMax: o.sharedBoss ? o.sharedBoss.maxHp : null,
      sharedHp: o.sharedBoss ? o.sharedBoss.hp : null,
      flags: o.flags, fieldId: o.fieldId, enemyOverrides: o.enemyOverrides, waveId: o.waveId ?? null,
      bossId: o.bossId, recon: !!o.reconChannel,
    },
  };
};

const state = (m, log, timers) => ({
  log, phase: m.phase, teamLp: m.teamLp ?? null, lastResults: m.lastResults.size,
  bossPairs: m.bossPairs, pool: sharedSum(m.bossPool), deadline: m.deadline, overtimeAt: m.overtimeAt,
  bossStartAt: m._bossStartAt ?? null, bossClockOn: !!m._bossClockOn, bossClock: m._bossClock ?? null,
  overtimeStart: m.bossOvertimeStartReal, overtimeApplied: m.overtimeApplied,
  fields: (m.fields ?? []).map(fieldSum),
  timers: timers.map((t) => t.id),
});

// ---- 双人（一块场地，两名棋手） ------------------------------------------------------------------------------------
{
  const p0 = mkPlayer('p0', 0);
  const p1 = mkPlayer('p1', 1);
  const { m, log, timers } = mkMatch({ alive: [p0, p1] });
  m.startFinalAssault(false);
  put('start.duo', state(m, log, timers));
  probes.push({ name: 'start.duo' });
}

// ---- 单人 ----------------------------------------------------------------------------------------------------------
{
  const p0 = mkPlayer('p0', 0);
  const { m, log, timers } = mkMatch({ alive: [p0] });
  m.startFinalAssault(false);
  put('start.solo', state(m, log, timers));
  probes.push({ name: 'start.solo' });
}

// ---- 四人（两块场地，第 2 块带 area） ------------------------------------------------------------------------------
{
  const ps = [0, 1, 2, 3].map((i) => mkPlayer('p' + i, i));
  const { m, log, timers } = mkMatch({ alive: ps });
  m.startFinalAssault(false);
  put('start.four', state(m, log, timers));
  probes.push({ name: 'start.four' });
}

// ---- 隐秘核心（不合并队伍 LP） -------------------------------------------------------------------------------------
{
  const p0 = mkPlayer('p0', 0);
  const p1 = mkPlayer('p1', 1);
  const { m, log, timers } = mkMatch({ alive: [p0, p1] });
  m.startFinalAssault(true);
  put('start.hidden', state(m, log, timers));
  probes.push({ name: 'start.hidden' });
}

// ---- 全员出局 ------------------------------------------------------------------------------------------------------
{
  const { m, log, timers } = mkMatch({ alive: [] });
  m.startFinalAssault(false);
  put('start.eliminated', state(m, log, timers));
  probes.push({ name: 'start.eliminated' });
}

// ---- 瞬时调度（deadline / overtimeAt 全 0） ------------------------------------------------------------------------
{
  const p0 = mkPlayer('p0', 0);
  const { m, log, timers } = mkMatch({ alive: [p0], instant: true });
  m.startFinalAssault(false);
  put('start.instant', state(m, log, timers));
  probes.push({ name: 'start.instant' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbossstart: ' + items.length + ' items -> ' + OUT);
