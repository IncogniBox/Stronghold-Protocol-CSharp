// tools/dump-matchsettle.mjs
//
// server/match/match/settle.js 的回合结算对拍（第 602 批）：
// settle / _charDamageTickers / eliminateBroken / afterSettle。
// 用法：node tools/dump-matchsettle.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchsettle.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const P = await import('../reference/app/server/match/match/settle.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const DATA = {
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'),
};
const gd = new GameData(DATA, 'mode_multi_hard');
const bondId = Object.keys(read('bonds.json'))[0];

process.env.SP_BOT_EMOTES = '0';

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
  if (v instanceof Map) return canon(Object.fromEntries(v));
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const items = [];
const probes = [];
const put = (name, value) => items.push({ name, want: canon(value) });

let log = [];

const mkPs = (id, over = {}) => ({
  playerId: id, name: '博士' + id, alive: true, isBot: false, lp: 10, seat: 0,
  pendingFunds: 0, creditedKills: 0, layers: {}, pendingLayerGains: null,
  bounties: [], board: new Map(), hand: [], temp: [],
  stats: {
    lpLost: 0, leaks: 0, kills: 0, dmgDealt: 0, healing: 0, perfectRounds: 0,
    fundsGained: 0, unitStats: new Map(),
  },
  recompute() { log.push(['recompute', id]); },
  dirty() {},
  eliminate(r) { log.push(['eliminate', id, r]); },
  ...over,
});

const mkHost = (opts = {}) => {
  log = [];
  const order = opts.order ?? [];
  const lastResults = new Map(opts.lastResults ?? []);
  const m = Object.assign(Object.create(P.MatchSettle.prototype), {
    gd: opts.gd ?? gd, phase: null, runner: {}, round: opts.round ?? 4,
    soloUntimed: !!opts.soloUntimed, order, lastResults,
    uniteResultView: null, fields: [], watchers: { clear() { log.push(['watchersClear']); } },
    alivePlayers() { return order.filter((p) => p.alive); },
    _stopClientCombat() { log.push(['stopClientCombat']); },
    markPublic() { log.push(['markPublic']); },
    tickerText(text, priority) { log.push(['tickerText', text, priority]); },
    toast(ps, kind, text) { log.push(['toast', ps.playerId, kind, text]); },
    tickerFor(kind, params, extra) { log.push(['ticker', kind, params, extra]); },
    dispatch(ps, hook, ev) {
      if (hook === 'onLayers') log.push(['onLayers', ps.playerId, ev.bondId, ev.from, ev.to, ev.reason]);
      else if (hook === 'onBattleResult') log.push(['onBattleResult', ps.playerId, ev.lpLoss, ev.perfect]);
      else log.push(['dispatch', ps.playerId, hook]);
    },
    setDeadline(seconds, fn, o) { log.push(['deadline', seconds, !!(o && o.silent)]); },
    // 终局与下一回合都打桩（finish 另批；startRound 属于回合开始那一批）
    finish(opts2) { log.push(['finish', !!opts2.victory, opts2.reason ?? null]); },
    startRound(r) { log.push(['startRound', r]); },
  });
  return { m, log, lastResults };
};

const statsView = (ps) => ({
  lpLost: ps.stats.lpLost, leaks: ps.stats.leaks, kills: ps.stats.kills,
  dmgDealt: ps.stats.dmgDealt, healing: ps.stats.healing, perfectRounds: ps.stats.perfectRounds,
  fundsGained: ps.stats.fundsGained, unitStats: ps.stats.unitStats,
});

const state = (m) => ({
  log: log.map((x) => x),
  phase: m.phase, runner: m.runner ?? null,
  uniteResultView: m.uniteResultView,
  ps: (m.order ?? []).map((p) => ({
    id: p.playerId, lp: p.lp, stats: statsView(p), creditedKills: p.creditedKills,
    pendingFunds: p.pendingFunds, layers: p.layers,
    bounties: p.bounties.map((b) => b.roundsLeft), pendingLayerGains: p.pendingLayerGains,
  })),
});

const leaked = (n, sourceOf) => Array.from({ length: n }, () => ({ counted: true, sourcePlayerId: sourceOf }));
const result = (over = {}) => ({
  leaked: [], perfect: true, coins: 0, layerGains: {}, killed: 0, damageDealt: 0,
  healingDone: 0, unitStats: [], ...over,
});

// ---- plain：按自家漏怪扣生命（counted=false 不计） ---------------------------------------------------------
{
  const p0 = mkPs('p0', { lp: 10 });
  const p1 = mkPs('p1', { lp: 10 });
  const { m } = mkHost({ order: [p0, p1], lastResults: [
    ['p0', result({ leaked: [{ counted: true }, { counted: true }, { counted: false }], killed: 2, damageDealt: 120, coins: 3 })],
    ['p1', result({})],
  ] });
  m.settle(null, null);
  put('plain', state(m));
  probes.push({ name: 'plain' });
}

// ---- cap：一回合最多扣 lpCapPerRound ----------------------------------------------------------------------
{
  const p0 = mkPs('p0', { lp: 20 });
  const { m } = mkHost({ order: [p0], lastResults: [['p0', result({ leaked: leaked(15, 'p0') })]] });
  m.settle(null, null);
  put('cap', state(m));
  probes.push({ name: 'cap' });
}

// ---- unite：联防漏怪者按存活数、其余按自家漏怪；结果视图带 through / losses --------------------------------
{
  const p0 = mkPs('p0', { lp: 10 });
  const p1 = mkPs('p1', { lp: 10 });
  const plan = { squad: 1, helpers: [p1], leakers: [p0], leaked: [], notReentered: new Map(), relayFrom: null };
  const uniteResult = {
    synthetic: false,
    perPlayer: {
      p0: { leaked: leaked(3, 'p0'), coins: 2, killed: 1, damageDealt: 40, unitStats: [] },
      p1: { leaked: [], coins: 0, killed: 0, damageDealt: 0, unitStats: [] },
    },
  };
  const { m } = mkHost({ order: [p0, p1], lastResults: [
    ['p0', result({ leaked: leaked(4, 'p0'), coins: 1 })],
    ['p1', result({ leaked: leaked(5, 'p1') })],
  ] });
  m.settle(plan, uniteResult);
  put('unite', state(m));
  probes.push({ name: 'unite' });
}

// ---- syntheticUnite：没跑起来的联防不抹损失（仍按自家漏怪） ----------------------------------------------
{
  const p0 = mkPs('p0', { lp: 10 });
  const plan = { squad: 1, helpers: [], leakers: [p0], leaked: [], notReentered: new Map(), relayFrom: null };
  const { m } = mkHost({ order: [p0], lastResults: [['p0', result({ leaked: leaked(4, 'p0') })]] });
  m.settle(plan, { synthetic: true, perPlayer: {} });
  put('syntheticUnite', state(m));
  probes.push({ name: 'syntheticUnite' });
}

// ---- layersBounty：层数增益封顶 + 完美赏金 + 赏金回合递减 ------------------------------------------------
{
  const p0 = mkPs('p0', {
    lp: 10, layers: { [bondId]: 998 },
    bounties: [{ card: { payout: 'perfect', coin: 3 }, roundsLeft: 2 }, { card: { payout: 'x', coin: 9 }, roundsLeft: 1 }],
  });
  const { m } = mkHost({ order: [p0], lastResults: [['p0', result({
    layerGains: { [bondId]: 2.4, bond_missing_zz: 5 }, coins: 1,
  })]] });
  m.settle(null, null);
  put('layersBounty', state(m));
  probes.push({ name: 'layersBounty', bondId });
}

// ---- eliminate：生命归零者淘汰并播报 -----------------------------------------------------------------------
{
  const p0 = mkPs('p0', { lp: 1 });
  const { m } = mkHost({ order: [p0], lastResults: [['p0', result({ leaked: leaked(2, 'p0') })]] });
  m.settle(null, null);
  put('eliminate', state(m));
  probes.push({ name: 'eliminate' });
}

// ---- afterSettleEnd：没人活着 → 终局 -----------------------------------------------------------------------
{
  const { m } = mkHost({ order: [mkPs('p0', { alive: false })] });
  m.afterSettle();
  put('afterSettleEnd', state(m));
  probes.push({ name: 'afterSettleEnd' });
}

// ---- afterSettleNext：还有人就开下一回合 -------------------------------------------------------------------
{
  const { m } = mkHost({ order: [mkPs('p0')], round: 4 });
  m.afterSettle();
  put('afterSettleNext', state(m));
  probes.push({ name: 'afterSettleNext' });
}

// ---- charDamage：每位上场单位按最高档播一次，召唤物按种类去重 ----------------------------------------------
{
  const board = new Map([['0,0', { uid: 1 }], ['1,0', { uid: 2 }]]);
  const p0 = mkPs('p0', { board });
  const { m } = mkHost({ order: [p0], lastResults: [['p0', result({
    unitStats: [
      { uid: 1, defId: 'c1', name: '甲', dmg: 600000, kills: 1, heal: 0 },
      { uid: 1, defId: 'c1', name: '甲', dmg: 300000, kills: 0, heal: 0 },
      { uid: 2, defId: 'c2', name: '乙', dmg: 210000, kills: 0, heal: 0 },
      { defId: 'tok', dmg: 1100000, kills: 0, heal: 0 },
      { defId: 'tok', dmg: 900000, kills: 0, heal: 0 },
    ],
  })]] });
  m.settle(null, null);
  put('charDamage', state(m));
  probes.push({ name: 'charDamage' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchsettle: ' + items.length + ' items -> ' + OUT);
