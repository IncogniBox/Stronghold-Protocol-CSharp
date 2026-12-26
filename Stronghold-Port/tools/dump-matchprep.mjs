// tools/dump-matchprep.mjs
//
// server/match/match/prep.js 的**决定 / 收尾**对拍（第 572 批）：
// prepDeadlineSeconds / onReadyChanged / maybeEndPrep / prepDeadline / endPrep。
// enterPrep / scheduleBotPrep（机器人分片）不在这一批。
// 用法：node tools/dump-matchprep.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchprep.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const P = await import('../reference/app/server/match/match/prep.js');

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
const probes = { seconds: [], ready: [], maybe: [], deadline: [], end: [], enter: [] };
const put = (name, value) => items.push({ name, want: canon(value) });

const mkGd = (c) => ({
  prepTime() { return c.declared === undefined ? null : c.declared; },
  timer() { return c.timer === undefined ? 25 : c.timer; },
  bossRound: c.bossRound === undefined ? 14 : c.bossRound,
  hiddenRound: c.hiddenRound === undefined ? null : c.hiddenRound,
});

const mkPs = (p, log) => ({
  playerId: p.id,
  ready: !!p.ready,
  alive: p.alive !== false,
  activated: p.activated || 0,
  bandId: null,
  command: null,
  gd: { band: () => null },
  m: { round: 4 },
  shop: { level: 1 },
  stats: { gold: 0 },
  bonds: {},
  get botControlled() { return !!p.bot; },
  activatedLayers() { return this.activated; },
  checkItemMerges() { log.push(['itemMerges', this.playerId]); },
  recompute() { log.push(['recompute', this.playerId]); },
  resolveTemp() { log.push(['resolveTemp', this.playerId]); },
  autoPickCommands() { log.push(['autoPickCommands', this.playerId]); },
  endPrep() { log.push(['endPrep', this.playerId]); this.ready = true; },
  dirty() { log.push(['dirty', this.playerId]); },
});

const mkMatch = (c, log) => {
  const pss = (c.alive || []).map((p) => mkPs(p, log));
  const m = Object.assign(Object.create(P.MatchPrep.prototype), {
    gd: mkGd(c),
    phase: c.phase,
    sp: c.sp === undefined ? null : c.sp,
    round: c.round === undefined ? 4 : c.round,
    isSolo: !!c.isSolo,
    prepFallbackGuard: !!c.fallback,
    devBossRound: c.devBossRound === undefined ? null : c.devBossRound,
    _prepEndQueued: !!c.queued,
    hiddenLayerSum: 0,
    alivePlayers() { return pss; },
    setDeadline(sec) { log.push(['setDeadline', sec === undefined ? null : sec]); },
    later(ms, fn) {
      log.push(['later', ms]);
      if (c.run === 'now') fn();
      else if (c.run === 'afterUnready') {
        for (const p of pss) if (p.playerId === 'p1') p.ready = false;
        fn();
      }
    },
    markPublic() { log.push(['markPublic']); },
    scheduleBotPrep(ps, i) { log.push(['scheduleBotPrep', ps.playerId, i]); },
    autoPickPersonalChoice(ps, mode) { log.push([ 'autoPick', ps.playerId, mode]); },
    dispatch(ps, hook, ev) { log.push([hook, ps.playerId, ev.round]); },
    _cancelRehearsal() { log.push(['cancelRehearsal']); },
    startFinalAssault(hidden) { log.push(['startFinalAssault', hidden]); },
    startCombat() { log.push(['startCombat']); },
  });
  return { m, pss };
};

// ---- onReadyChanged / maybeEndPrep ----
const READY = [
  { phase: 'PREP', alive: [{ id: 'p0', ready: true }, { id: 'p1', ready: true }], run: 'now' },
  { phase: 'PREP', alive: [{ id: 'p0', ready: true }, { id: 'p1', ready: true }], run: 'never' },
  { phase: 'PREP', alive: [{ id: 'p0', ready: true }, { id: 'p1', ready: false }], run: 'now' },
  { phase: 'PREP', alive: [], run: 'now' },
  { phase: 'COMBAT', alive: [{ id: 'p0', ready: true }], run: 'now' },
  { phase: 'PREP', queued: true, alive: [{ id: 'p0', ready: true }], run: 'now' },
  { phase: 'PREP', alive: [{ id: 'p0', ready: true }, { id: 'p1', ready: true }], run: 'afterUnready' },
];
READY.forEach((c, i) => {
  const log = [];
  const { m, pss } = mkMatch(c, log);
  m.onReadyChanged(pss[0] || { playerId: 'p0', ready: true });
  put('ready.' + i, {
    log,
    queued: !!(m._prepEndQueued),
    ready: pss.map((p) => [p.playerId, p.ready]),
  });
  probes.ready.push(c);
});

// ---- prepDeadline --------------------------------------------------------------------------------------------------
const DEADLINE = [
  { phase: 'PREP', alive: [{ id: 'p0', ready: true }, { id: 'p1', ready: false }] },
  { phase: 'PREP', alive: [{ id: 'p0', ready: false }] },
  { phase: 'COMBAT', alive: [{ id: 'p0', ready: false }] },
];
DEADLINE.forEach((c, i) => {
  const log = [];
  const { m, pss } = mkMatch(c, log);
  m.prepDeadline();
  put('deadline.' + i, { log, ready: pss.map((p) => [p.playerId, p.ready]) });
  probes.deadline.push(c);
});

// ---- endPrep -------------------------------------------------------------------------------------------------------
const END = [
  { phase: 'PREP', round: 14, bossRound: 14, alive: [{ id: 'p0', activated: 3 }, { id: 'p1', activated: 4 }] },
  { phase: 'PREP', round: 5, devBossRound: 5, alive: [{ id: 'p0', activated: 2 }] },
  { phase: 'PREP', round: 6, hiddenRound: 6, alive: [{ id: 'p0', activated: 1 }] },
  { phase: 'PREP', round: 4, alive: [{ id: 'p0' }, { id: 'p1' }] },
  { phase: 'COMBAT', round: 4, alive: [{ id: 'p0' }] },
];
END.forEach((c, i) => {
  const log = [];
  const { m } = mkMatch(c, log);
  m.endPrep();
  put('end.' + i, { log, hiddenLayerSum: m.hiddenLayerSum });
  probes.end.push(c);
});

// ---- enterPrep -----------------------------------------------------------------------------------------------------
const ENTER = [
  {
    phase: 'COMBAT', sp: { stale: 1 }, declared: 30, run: 'now',
    alive: [{ id: 'p0', ready: true }, { id: 'p1', bot: true }, { id: 'p2', bot: true, ready: true }],
  },
  { phase: 'COMBAT', declared: null, fallback: true, timer: 25, run: 'now', alive: [] },
];
ENTER.forEach((c, i) => {
  const log = [];
  const { m, pss } = mkMatch(c, log);
  m.enterPrep();
  put('enter.' + i, {
    log,
    phase: m.phase,
    sp: m.sp,
    ready: pss.map((p) => [p.playerId, p.ready]),
  });
  probes.enter.push(c);
});

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchprep: ' + items.length + ' items -> ' + OUT);
