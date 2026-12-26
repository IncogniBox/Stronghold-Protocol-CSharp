// tools/dump-matchunitestart.mjs
//
// server/match/match/unitePhase.js 的 `startUnite`（单人计划 / 服务端跑）对拍（第 594 批）。
// 用法：node tools/dump-matchunitestart.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchunitestart.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const U = await import('../reference/app/server/match/match/unitePhase.js');
const C = await import('../reference/app/server/match/match/combat.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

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

class FakeBattle {
  constructor() { this.finished = false; this.steps = 0; this.time = 0; }
  step() { this.steps++; this.time = this.steps / 30; if (this.steps >= 3) this.finished = true; }
  forceEnd() { this.finished = true; }
  result() { return { time: 0.1, perPlayer: { p0: { killed: 3, leaked: [], perfect: true } } }; }
  snapshot() { return { fieldId: 'u', t: this.time, units: [], dp: 0, killed: this.steps, total: 0, resolved: 0 }; }
  drainEvents() { return []; }
}

const mkPlayer = (id) => ({
  playerId: id, name: 'N' + id, isBot: false, alive: true, board: new Map(),
  battleInput(o) { return { side: o.side, colOffset: o.colOffset, reached: !!o.reached }; },
});

const mkPlan = (helpers) => ({
  squad: null, helpers, leakers: [],
  leaked: [{ enemyKey: 'enemy_1000_gopro_2', sourcePlayerId: 'p0' }],
  notReentered: new Map(), relayFrom: null,
});

const mkMatch = (opts = {}) => {
  const log = [];
  const timers = [];
  const m = Object.assign(Object.create(U.MatchUnite.prototype), {
    gd, stageId: null, modeId: 'mode_multi_hard', round: 1, seed: 4242,
    _sanitizeSpawns: C.MatchCombat.prototype._sanitizeSpawns,
    wave: { timeLimit: 45, overrides: { a: 1 } },
    bossHitLimit: null, lastResults: new Map(),
    phase: 'COMBAT', unitePlan: null, unitePlans: undefined,
    fields: [], deadline: 0, runner: null, _uniteLeftKey: null,
    sched: { now: () => 1000, instant: true, setInterval: () => 'i1', clearInterval() {} },
    gameSpeed: 2, paused: false, clientCombat: !!opts.clientCombat,
    guard(fn) { fn(); },
    reportError(label, e) { log.push(['reportError', label, String(e && e.message)]); },
    watchersOf() { return []; },
    sendTo() {},
    order: opts.order ?? [],
    later(ms, fn) { const id = 't' + (timers.length + 1); timers.push({ id, ms, fn }); return id; },
    scaled(ms) { return Math.round(ms / 2); },
    _defaultWatch() { log.push(['defaultWatch']); },
    markPublic() { log.push(['markPublic']); },
    tickerText(text, priority) { log.push(['ticker', text, priority]); },
    watchers: new Map(),
    _viewers() { return opts.order ?? []; },
    _ccField({ fieldId, kind, players }) {
      log.push(['ccField', fieldId, kind]);
      return {
        cc: true, fieldId, kind, players: players.slice(), spec: { fieldId }, battle: null, live: true,
        done: false, result: null, resultSource: null, progress: { left: null },
      };
    },
    _launch(fields) { log.push(['launch', fields.length]); m.fields = fields; },
    _sendStart(pid, f, o) { log.push(['sendStart', pid, f.fieldId, !!(o && o.watch)]); },
    _stopClientCombat() { log.push(['stopClientCombat']); },
    dispatch(ps, hook, ev) { log.push(['dispatch', ps.playerId, hook, ev.side ?? null]); },
    newBattle(o) { log.push(['newBattle', optSum(o)]); return new FakeBattle(); },
    _collectSimErrors(f, res) { log.push(['collect', f.fieldId, res.perPlayer.p0 ? res.perPlayer.p0.killed : null]); },
    settle(plan, res) { log.push(['settle', plan.helpers.map((p) => p.playerId), res && res.perPlayer.p0 ? res.perPlayer.p0.killed : null]); },
    alivePlayers() { return opts.order ?? []; },
  });
  return { m, log, timers };
};

const optSum = (o) => ({
  seed: o.seed, kind: o.kind, modeId: o.modeId, round: o.round, stageId: o.stageId ?? null,
  rect: o.rect, timeLimit: o.timeLimit, players: o.players, spawns: o.spawns, routes: o.routes,
  flags: o.flags, enemyOverrides: o.enemyOverrides, waveId: o.waveId ?? null, fieldId: o.fieldId,
  bossHitLimit: o.bossHitLimit ?? null,
});

const state = (m, log, timers) => ({
  log, timers: timers.map((t) => [t.id, t.ms]), phase: m.phase,
  plan: m.unitePlan ? m.unitePlan.helpers.map((p) => p.playerId) : null,
  leftKey: m._uniteLeftKey ?? null, deadline: m.deadline,
  fields: (m.fields ?? []).map((f) => ({
    fieldId: f.fieldId, kind: f.kind, players: f.players, live: !!f.live,
    battle: !!f.battle, steps: f.battle ? f.battle.steps : null,
  })),
  runner: m.runner ? { ticks: m.runner.ticks, done: !!m.runner.done } : null,
});

// ---- 两名帮手（服务端跑） ------------------------------------------------------------------------------------------
{
  const p0 = mkPlayer('p0');
  const p1 = mkPlayer('p1');
  const { m, log, timers } = mkMatch({ order: [p0, p1] });
  m.startUnite(mkPlan([p0, p1]));
  const started = state(m, log, timers);
  timers[0].fn();          // FieldRunner 的瞬时回调
  const afterRun = state(m, log, timers);
  timers[1].fn();          // COMBAT_END 之后的 settle
  put('start.duo', { started, afterRun, afterSettle: state(m, log, timers) });
  probes.push({ name: 'start.duo' });
}

// ---- 单人（一名帮手） ----------------------------------------------------------------------------------------------
{
  const p0 = mkPlayer('p0');
  const { m, log, timers } = mkMatch({ order: [p0] });
  m.startUnite(mkPlan([p0]));
  const started = state(m, log, timers);
  timers[0].fn();
  timers[1].fn();
  put('start.solo', { started, afterSettle: state(m, log, timers) });
  probes.push({ name: 'start.solo' });
}

// ---- 客户端战斗分支（交给 _startUniteClient） ----------------------------------------------------------------------
{
  const p0 = mkPlayer('p0');
  const { m, log, timers } = mkMatch({ order: [p0], clientCombat: true });
  m.startUnite(mkPlan([p0]));
  put('start.client', state(m, log, timers));
  probes.push({ name: 'start.client' });
}

// ---- _finishUniteClient：客户端战果有存活漏怪（不复算） -------------------------------------------------------------
{
  const p0 = mkPlayer('p0');
  const { m, log, timers } = mkMatch({ order: [p0], clientCombat: true });
  m.startUnite(mkPlan([p0]));
  m.fields = [{
    cc: true, fieldId: 'u', players: ['p0'], spec: { fieldId: 'u' }, battle: null, live: true, done: true,
    result: { time: 1, perPlayer: { p0: { leaked: [{ counted: true, sourcePlayerId: 'p0' }] } } },
    resultSource: 'client', progress: { left: { p0: 1 } },
  }];
  m._finishUniteClient();
  const after = state(m, log, timers);
  timers[0].fn();
  put('finish.client', { after, afterSettle: state(m, log, timers) });
  probes.push({ name: 'finish.client' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchunitestart: ' + items.length + ' items -> ' + OUT);
