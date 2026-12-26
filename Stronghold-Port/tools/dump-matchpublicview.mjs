// tools/dump-matchpublicview.mjs
//
// server/match/match/views.js 的 `publicView()` 整帧对拍（第 574 批）。
// 行视图（publicPlayerView）与场地行（publicFieldView）此前已经对拍过，这里只测整帧组装。
// 用法：node tools/dump-matchpublicview.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchpublicview.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const V = await import('../reference/app/server/match/match/views.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const data = {
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  tokens: read('tokens.json'), chess: read('chess.json'), choices: read('choices.json'),
  items: read('items.json'), bands: read('bands.json'),
};
const gd = new GameData(data, 'mode_multi_hard');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Set) return canon([...v].sort());
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const items = [];
const probes = { view: [] };
const put = (name, value) => items.push({ name, want: canon(value) });

const mkPs = (p, g) => ({
  playerId: p.id, seat: p.seat === undefined ? 0 : p.seat,
  name: p.name === undefined ? 'P' + p.id : p.name,
  isBot: !!p.bot, connected: p.connected !== false, left: !!p.left, alive: p.alive !== false,
  infoReady: !!p.infoReady, ready: !!p.ready,
  lp: p.lp === undefined ? 20 : p.lp, bandId: p.bandId === undefined ? 'band_a' : p.bandId,
  shop: { level: p.level === undefined ? 3 : p.level },
  stats: { perfectStreak: p.perfectStreak === undefined ? 0 : p.perfectStreak },
  deployCount: p.units || 0, autoplay: !!p.autoplay, team: p.team === undefined ? 1 : p.team,
  skins: p.skins || {},
  bonds: {}, layers: {}, effects: [], hand: [], temp: [], board: new Map(),
  gd: g,
  bondsView() { return {}; },
});

const mkMatch = (c) => {
  const g = gd;
  const players = (c.players || []).map((p) => mkPs(p, c.playerGd === false ? gd : g));
  const fields = c.fields || [];
  // helpers / leakers 在 JS 里是 PlayerState 本体（includes 按引用比）
  const mapPlan = (plan) => plan && {
    helpers: plan.helpers.map((x) => players.find((p) => p.playerId === x.playerId)),
    leakers: plan.leakers.map((x) => players.find((p) => p.playerId === x.playerId)),
  };
  return Object.assign(Object.create(V.MatchViews.prototype), {
    gd: g, phase: c.phase, round: c.round === undefined ? 4 : c.round,
    dev: !!c.dev, deadline: c.deadline === undefined ? 0 : c.deadline,
    sched: { now: () => (c.now === undefined ? 1000 : c.now) },
    modeId: g.modeId, difficulty: c.difficulty || 'HARD', stageId: 'act1autochess_m01',
    setupRevision: c.setupRevision === undefined ? 0 : c.setupRevision,
    setupVote: c.setupVote || null,
    factions: c.factions || ['FLY', 'TIMES'],
    disabledBonds: c.disabledBonds || [], staticInactiveBonds: c.staticInactiveBonds || [],
    bannedChess: c.bannedChess || [], removedBonds: c.removedBonds || [],
    bossId: 'boss_x', hiddenBossId: c.hiddenBossId || null,
    devBossRound: c.devBossRound === undefined ? null : c.devBossRound,
    bossWaves: c.bossWaves || null, bossPairs: c.bossPairs || null,
    clientCombat: !!c.clientCombat, paused: !!c.paused,
    devRoundKind: c.devRoundKind === undefined ? null : c.devRoundKind,
    order: players, fields,
    offers: c.offers || [],
    teamLp: c.teamLp === undefined ? null : c.teamLp,
    overtimeAt: c.overtimeAt === undefined ? null : c.overtimeAt,
    bossPool: c.bossPool || null,
    draft: c.draft || null, sp: c.sp || null,
    unitePlan: mapPlan(c.unitePlan), uniteResultView: c.uniteResultView || null,
    test: !!c.test, testActions: c.testActions || 0, testTimers: c.testTimers !== false,
    testLog: c.testLog || [], startedAt: c.startedAt === undefined ? 0 : c.startedAt,
    itemPool: { canGain: (id) => (c.canGain || []).includes(id) },
    lastResults: new Map(c.lastResults || []),
    _fieldElapsed() { return c.elapsed === undefined ? 3 : c.elapsed; },
    _uniteLeft(ps) { return c.uniteLeft && c.uniteLeft[ps.playerId] != null ? c.uniteLeft[ps.playerId] : null; },
    draftTurn() { return c.draftTurn === undefined ? null : c.draftTurn; },
    bandTurnMs() { return 50000; },
    spTurn() { return c.spTurn === undefined ? null : c.spTurn; },
    offerViews() { return c.offerViews || []; },
  });
};

const PCARDS = [
  { idx: 0, kind: 'tactic', id: 'ch_a', name: 'A', desc: 'a', tier: 1 },
  { idx: 1, kind: 'item', id: 'item_a', name: 'B', desc: 'b', tier: 2 },
];

const CASES = [
  { phase: 'PREP', players: [{ id: 'p0', ready: true }, { id: 'p1', bot: true }] },
  { phase: 'INFO_CHECK', players: [{ id: 'p0', infoReady: true }, { id: 'p1' }] },
  {
    phase: 'COMBAT', clientCombat: true,
    players: [{ id: 'p0', lp: -3, bandId: 'band_b', units: 4 }, { id: 'p1', bot: true, alive: false }],
    fields: [{
      cc: true, fieldId: 'n:p0', kind: 'normal', players: ['p0'], live: false, done: true,
      result: { perPlayer: { p0: { killed: 3, total: 5, resolved: 4, leaked: [{ enemyKey: 'e' }] } }, resolved: 4, synthetic: false },
      progress: { killed: 1, total: 6, resolved: null },
    }],
    lastResults: [['p0', { leaked: [{ enemyKey: 'e' }, { enemyKey: 'e', counted: false }], perfect: false }]],
  },
  {
    phase: 'COMBAT',
    players: [{ id: 'p0' }],
    fields: [{ cc: false, fieldId: 'n:p0', kind: 'normal', players: ['p0'], live: true, battle: { total: 10, killed: 2, resolved: 2, finished: false } }],
  },
  {
    phase: 'COMBAT', clientCombat: true,
    players: [{ id: 'p0' }],
    fields: [{
      cc: true, fieldId: 'n:p0', kind: 'normal', players: ['p0'], live: true, mode: 'server',
      progress: { killed: 0, total: 10, resolved: null },
      timeline: [[0, 0, 10, 0], [2, 3, 10, 3]],
    }],
  },
  {
    phase: 'UNITE',
    players: [{ id: 'p0', seat: 1 }, { id: 'p1', seat: 2 }],
    unitePlan: { helpers: [{ playerId: 'p0' }], leakers: [{ playerId: 'p1' }] },
    uniteLeft: { p1: 3 },
    fields: [],
  },
  {
    phase: 'SETTLE',
    players: [{ id: 'p0' }],
    uniteResultView: { through: 2, helpers: ['p0'], leakers: ['p1'], losses: { p0: 0, p1: 2 } },
  },
  {
    phase: 'BAND_DRAFT', deadline: 123,
    players: [{ id: 'p0' }, { id: 'p1', bot: true }],
    setupVote: { id: 7, proposerId: 'p0', voters: ['p0', 'p1'], agreed: new Set(['p1']) },
    factions: ['FLY', 'TIMES', 'ELEMENT'],
    disabledBonds: ['bond_b', 'bond_a'], staticInactiveBonds: ['bond_a', 'bond_c'],
    bannedChess: ['char_x'], removedBonds: ['bond_z', 'bond_y'],
    draft: { order: ['p1', 'p0'], picks: { p1: 'band_b' }, skipsLeft: { p1: 1 }, turnDeadline: 456, untimed: false },
    draftTurn: 'p0',
    offers: [{ a: 1 }], offerViews: [{ slot: 'x' }],
    teamLp: 37.6,
  },
  {
    phase: 'SP_DRAFT',
    players: [{ id: 'p0' }, { id: 'p1' }],
    sp: {
      family: 'fam', name: '机变', desc: 'd', eventId: 'ev',
      cards: PCARDS, order: ['p0', 'p1'], picks: {}, taken: {}, untimed: false,
    },
    spTurn: 'p0', canGain: ['item_a'],
  },
  {
    phase: 'FINAL_ASSAULT',
    players: [{ id: 'p0' }],
    overtimeAt: 9999, bossPool: { hp: 123.4, maxHp: 500.6 }, hiddenBossId: 'hidden_x',
    round: 14,
  },
  {
    phase: 'PREP', dev: true, devRoundKind: 'BOSS', devBossRound: 9, round: 3,
    players: [{ id: 'p0' }],
    bossWaves: [{ players: ['p0', 'p1'] }],
  },
  {
    phase: 'PREP', bossPairs: [['p0', 'p1']], round: 15,
    players: [{ id: 'p0' }, { id: 'p1' }],
  },
  {
    phase: 'PREP', test: true, testActions: 3, testTimers: false, startedAt: 5000,
    players: [{ id: 'p0' }],
    testLog: [
      { seq: 1, playerId: 'p0', cmd: 'funds', args: { x: 1 }, at: 5200, ok: true },
      { seq: 2, playerId: 'p0', cmd: 'round', args: [], at: 4000, ok: false, code: 'BAD', detail: 'why' },
      { seq: 3, playerId: 'p0', cmd: 'lp', args: [], at: 5600, ok: false },
    ],
  },
];

CASES.forEach((c, i) => {
  const m = mkMatch(c);
  put('view.' + i, m.publicView());
  probes.view.push({
    phase: c.phase, round: c.round === undefined ? 4 : c.round, dev: !!c.dev,
    deadline: c.deadline === undefined ? 0 : c.deadline, now: c.now === undefined ? 1000 : c.now,
    difficulty: c.difficulty || 'HARD', setupRevision: c.setupRevision === undefined ? 0 : c.setupRevision,
    setupVote: c.setupVote ? { id: c.setupVote.id, proposerId: c.setupVote.proposerId, voters: c.setupVote.voters, agreed: [...c.setupVote.agreed] } : null,
    factions: c.factions || ['FLY', 'TIMES'],
    disabledBonds: c.disabledBonds || [], staticInactiveBonds: c.staticInactiveBonds || [],
    bannedChess: c.bannedChess || [], removedBonds: c.removedBonds || [],
    hiddenBossId: c.hiddenBossId || null, devBossRound: c.devBossRound === undefined ? null : c.devBossRound,
    bossWaves: c.bossWaves || null, bossPairs: c.bossPairs || null,
    clientCombat: !!c.clientCombat, paused: !!c.paused,
    devRoundKind: c.devRoundKind === undefined ? null : c.devRoundKind,
    players: c.players || [], fields: c.fields || [],
    offers: c.offers || [], offerViews: c.offerViews || [],
    teamLp: c.teamLp === undefined ? null : c.teamLp,
    overtimeAt: c.overtimeAt === undefined ? null : c.overtimeAt,
    bossPool: c.bossPool || null,
    draft: c.draft || null, draftTurn: c.draftTurn === undefined ? null : c.draftTurn,
    sp: c.sp || null, spTurn: c.spTurn === undefined ? null : c.spTurn, canGain: c.canGain || [],
    unitePlan: c.unitePlan || null, uniteLeft: c.uniteLeft || null,
    uniteResultView: c.uniteResultView || null,
    test: !!c.test, testActions: c.testActions || 0, testTimers: c.testTimers !== false,
    testLog: c.testLog || [], startedAt: c.startedAt === undefined ? 0 : c.startedAt,
    elapsed: c.elapsed === undefined ? 3 : c.elapsed,
    lastResults: c.lastResults || [],
  });
});

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchpublicview: ' + items.length + ' items -> ' + OUT);
