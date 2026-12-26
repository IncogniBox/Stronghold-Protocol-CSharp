// tools/dump-matchcombatstart.mjs
//
// server/match/match/combat.js 的 `newBattle` / `_normalBattle` / `startCombat` / `combatDone` 对拍（第 584 批）。
// 客户端开战（`_startCombatClient`）留待下一批。
// 用法：node tools/dump-matchcombatstart.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchcombatstart.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const C = await import('../reference/app/server/match/match/combat.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({ enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'), factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json') }, 'mode_multi_hard');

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

const mkMatch = (opts = {}) => {
  const log = [];
  const timers = [];
  let seq = 0;
  const m = Object.assign(Object.create(C.MatchCombat.prototype), {
    ds: 'DS', battleContent: 'kits', log: { warn: () => {} },
    gd, round: 1, stageId: null,
    workshopKits: { k: 1 }, workshopTokenKits: null,
    bossHitLimit: 7, morphPairing: 'custom', rules: opts.rules ?? null,
    BattleClass: opts.BattleClass ?? class { constructor(o) { this.opts = o; this.finished = false; this.time = 0; this.tickCount = 0; }
      step() { this.tickCount++; this.time = this.tickCount / 30; this.finished = true; }
      forceEnd() { this.finished = true; }
      result() { return { time: this.time, perPlayer: {} }; }
      snapshot() { return { fieldId: this.fieldId, t: this.time, units: [], dp: 0, killed: 0, total: 0, resolved: 0 }; }
      drainEvents() { return []; } },
    sched: { now: () => 1000, instant: !!opts.instant },
    gameSpeed: 2, paused: false, phase: 'PREP', deadline: 0,
    clientCombat: !!opts.clientCombat,
    alive: opts.alive ?? [],
    reportError(label, e) { log.push(['reportError', label, String(e && e.message)]); },
    markPublic() { log.push(['markPublic']); },
    _defaultWatch() { log.push(['defaultWatch']); },
    dispatch(ps, hook, ev) { log.push(['dispatch', ps.playerId, hook]); },
    later(delay, fn) { const id = 't' + (++seq); timers.push({ id, delay, fn }); return id; },
    guard(fn) { fn(); },
    watchersOf() { return []; },
    sendTo() {},
    alivePlayers() { return m.alive; },
    normalGroups() {
      return m.alive.slice().sort((a, b) => a.seat - b.seat).map((ps) => [{ ps, side: 'L' }]);
    },
  });
  return { m, log, timers };
};

const optSum = (o) => ({
  keys: Object.keys(o).sort(),
  data: o.data ?? null, content: o.content ?? null, logger: o.logger ?? null, quiet: o.quiet ?? null,
  kits: o.kits ?? null, tokenKits: o.tokenKits ?? null, kitOwners: o.kitOwners ?? null,
  bossHitLimit: o.bossHitLimit ?? null, morphPairing: o.morphPairing ?? null, seed: o.seed ?? null,
});

// ---- newBattle 选项合并 --------------------------------------------------------------------------------------------
{
  const { m, log } = mkMatch({ rules: { morphPairing: 'plus' } });
  const b = m.newBattle({ fieldId: 'n:p0', kind: 'normal', seed: 42 }, { preview: false });
  put('new.0', { opts: optSum(b.opts), log });
  probes.push({ name: 'new.base' });
}
{
  const { m, log } = mkMatch({ rules: null });
  const b = m.newBattle({ fieldId: 'n:p1', kind: 'normal', kits: { own: 2 } }, { preview: true });
  put('new.1', { opts: optSum(b.opts), log });
  probes.push({ name: 'new.preview' });
}
{
  const { m, log } = mkMatch({ BattleClass: class { constructor() { throw new Error('boom'); } } });
  const b = m.newBattle({ fieldId: 'n:p2', kind: 'normal' }, {});
  put('new.err', { isDead: !!b && b.finished === true && b.errorCount === 1, reason: b.result().reason, log });
  const b2 = m.newBattle({ fieldId: 'n:p3', kind: 'normal' }, { preview: true });
  put('new.errPreview', { isDead: b2.errorCount === 1, log });
  probes.push({ name: 'new.err' });
}

// ---- startCombat（服务端跑） ---------------------------------------------------------------------------------------
const mkPs = (seat) => ({ playerId: 'p' + seat, seat, alive: true, isBot: false, left: false, connected: true,
  board: new Map(), bounties: [], battleInput: ({ side, colOffset }) => ({ side, colOffset }) });

{
  class FastBattle {
    constructor(o) { this.opts = o; this.fieldId = o.fieldId; this.kind = o.kind; this.finished = false; this.time = 0; this.tickCount = 0; this.errors = []; }
    step() { this.tickCount++; this.time = this.tickCount / 30; if (this.tickCount >= 2) this.finished = true; }
    forceEnd() { this.finished = true; }
    result() { return { time: this.time, perPlayer: { } }; }
    snapshot() { return { fieldId: this.fieldId, t: this.time, units: [], dp: 0, killed: 0, total: 0, resolved: 0 }; }
    drainEvents() { return []; }
  }
  const alive = [mkPs(0), mkPs(1), mkPs(2)];
  const { m, log, timers } = mkMatch({ instant: true, alive, BattleClass: FastBattle });
  m.wave = { timeLimit: 90 };
  let done = null;
  m.combatDone = (runner) => { done = { ticks: runner.ticks, done: runner.done, fields: runner.fields.map((f) => !!f.live) }; log.push(['combatDone']); };
  m.startCombat();
  timers[0].fn();
  put('start', {
    phase: m.phase, deadline: m.deadline,
    fields: m.fields.map((f) => ({ fieldId: f.fieldId, kind: f.kind, players: f.players, live: !!f.live })),
    runner: m.runner ? { ticks: m.runner.ticks, done: m.runner.done } : null,
    done, log,
    lastResults: m.lastResults instanceof Map ? m.lastResults.size : -1,
  });
  probes.push({ name: 'start', alive: alive.length, timeLimit: 90 });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchcombatstart: ' + items.length + ' items -> ' + OUT);


