// tools/dump-matchclientcombat.mjs
//
// server/match/match/clientCombat.js 的**纯记录 / 时钟 / 授权 / 开战消息**对拍（第 571 批）：
// _ccField / _fieldElapsed / _authorityFor / _startMsg / _fieldByBattle。
// _launch / _assignClient / _runOnServer / 计时器与 b.progress / b.result 路由不在这一批。
// 用法：node tools/dump-matchclientcombat.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchclientcombat.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const CC = await import('../reference/app/server/match/match/clientCombat.js');
const RP = await import('../reference/app/server/match/match/reports.js');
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
const probes = { cc: [], elapsed: [], authority: [], start: [], byBattle: [] };
const put = (name, value) => items.push({ name, want: canon(value) });

const BASE_SPAWNS = [
  { enemyKey: 'enemy_1422_lrsldr', time: 1, count: 2.7, routeIndex: 0 },
  { enemyKey: 'enemy_1422_lrsldr', time: 2, count: 0, routeIndex: 0 },
  { enemyKey: 'enemy_1422_lrsldr', time: 3, count: 1, tag: 'boss' },
  { enemyKey: 'enemy_1422_lrsldr', time: 4, count: 1, tag: 'part' },
  { enemyKey: 'enemy_1422_lrsldr', time: 5, count: 1, countInTotal: false },
  { enemyKey: 'enemy_1005_yokai', time: 6, count: 3, interval: 1, routeIndex: 1 },
];
const BASE_OPTS = {
  seed: 123, kind: 'normal', modeId: 'mode_multi_hard', round: 4, stageId: 'act1autochess_m01',
  rect: { r0: 9, r1: 12, c0: 0, c1: 10 }, timeLimit: 60,
  players: [{ playerId: 'p0', units: [] }],
  spawns: BASE_SPAWNS, routes: [], flags: { layerGainsEnabled: true }, enemyOverrides: {}, waveId: 'w1',
};

const mkHost = (c) => Object.assign(Object.create(CC.MatchClientCombat.prototype), {
  gd,
  battlePrefix: c.battlePrefix || 'M1',
  round: c.round === undefined ? 4 : c.round,
  _battleSeq: c.seq0 === undefined ? 0 : c.seq0,
  battleContent: c.content || 'full',
  workshopKitModules: c.kits || [],
  workshopBattleModules: c.wbattle || [],
  mods: c.mods,
  rules: c.rules || null,
  morphPairing: c.morphPairing === undefined ? 'official' : c.morphPairing,
  cs: c.cs,
  vs: c.vs,
  data: { config: {} },
  sched: { now: () => (c.now === undefined ? 100000 : c.now) },
  _clockNow() { return c.clock === undefined ? 110000 : c.clock; },
  gameSpeed: c.speed === undefined ? 2 : c.speed,
  players: new Map(Object.entries(c.players || {}).map(([id, p]) => [id, { playerId: id, ...p }])),
  spectators: new Set(c.spectators || []),
  _spectatorSpec(f) { return { ...f.spec, spectator: true }; },
});

// ---- _ccField -----------------------------------------------------------------------------------------------------
const CC_CASES = [
  { fieldId: 'n:p0', kind: 'normal', players: ['p0'], opts: BASE_OPTS },
  { fieldId: 'n:p_0+p_1', kind: 'normal', players: ['p0', 'p1'], opts: { ...BASE_OPTS, players: [{ playerId: 'p0' }, { playerId: 'p1' }] } },
  { fieldId: 'n:' + 'x'.repeat(70), kind: 'normal', players: ['p0'], opts: BASE_OPTS },
  {
    fieldId: 'n:b', kind: 'boss', players: ['p0', 'p1'], boss: { poolHp: 1000, poolMax: 1000 },
    opts: { ...BASE_OPTS, kind: 'boss', timeLimit: null },
  },
  {
    fieldId: 'n:w', kind: 'normal', players: ['p0'], seq0: 7, cs: 'abcdef0123456789', vs: '0011223344556677',
    mods: { tag: 'x' }, morphPairing: 'plus', rules: { options: { morphPairing: 'official' } },
    kits: [{ id: 'k1', pack: 'p', url: 'u' }], wbattle: [{ id: 'b1', url: 'u2' }], opts: BASE_OPTS,
  },
];

CC_CASES.forEach((c, i) => {
  const m = mkHost(c);
  const f = m._ccField({ fieldId: c.fieldId, kind: c.kind, players: c.players.slice(), opts: c.opts, boss: c.boss || null });
  put('cc.' + i, { ...f, demoted: [...f.demoted].sort() });
  probes.cc.push({
    case: i, fieldId: c.fieldId, kind: c.kind, players: c.players, opts: c.opts, boss: c.boss || null,
    battlePrefix: c.battlePrefix || 'M1', round: c.round === undefined ? 4 : c.round,
    seq0: c.seq0 === undefined ? 0 : c.seq0, content: c.content || 'full',
    kits: c.kits || null, wbattle: c.wbattle || null, mods: c.mods || null,
    morphPairing: c.morphPairing || null, rules: c.rules || null, cs: c.cs || null, vs: c.vs || null,
    now: c.now === undefined ? 100000 : c.now,
  });

  // _fieldByBattle：这一条 + 一条别人的
  const other = m._ccField({ fieldId: 'n:other', kind: 'normal', players: ['p9'], opts: BASE_OPTS });
  m.fields = [f, other];
  put('byBattle.' + i, !!RP.MatchReports.prototype._fieldByBattle.call(m, f.battleId));
  put('byBattle.' + i + '.miss', RP.MatchReports.prototype._fieldByBattle.call(m, 'nope'));
  probes.byBattle.push({ case: i });
});

// ---- _fieldElapsed ------------------------------------------------------------------------------------------------
const ELAPSED = [
  { startAt: 100000, clock: 110000, speed: 2, spec: { timeLimit: 60 }, done: false },
  { startAt: 100000, clock: 200000, speed: 2, spec: { timeLimit: 60 }, done: false },
  { startAt: 100000, clock: 200000, speed: 2, spec: { timeLimit: 0 }, done: false },
  { startAt: 100000, clock: 200000, speed: 2, spec: { timeLimit: 60 }, endGt: 5, done: false },
  { startAt: 100000, clock: 200000, speed: 2, spec: { timeLimit: 60 }, endGt: 5, done: true, result: { time: 7.5 } },
  { startAt: 100000, clock: 200000, speed: 2, spec: null, done: true, result: {} },
];
ELAPSED.forEach((c, i) => {
  const m = mkHost({ clock: c.clock, speed: c.speed });
  const f = { startAt: c.startAt, spec: c.spec, endGt: c.endGt === undefined ? null : c.endGt, done: c.done, result: c.result || null };
  put('elapsed.' + i, m._fieldElapsed(f));
  probes.elapsed.push(c);
});

// ---- _authorityFor ------------------------------------------------------------------------------------------------
const AUTHORITY = [
  {
    players: { p0: { seat: 3, connected: true }, p1: { seat: 1, connected: true }, p2: { seat: 2, connected: false } },
    field: { players: ['p0', 'p1', 'p2'], spec: { flags: {} } },
  },
  {
    players: { p0: { seat: 3, connected: true }, p1: { seat: 1, connected: true } },
    field: { players: ['p0', 'p1'], spec: { flags: {} } }, exclude: 'p1',
  },
  {
    players: { p0: { seat: 3, connected: true }, p1: { seat: 1, connected: true } },
    field: { players: ['p0', 'p1'], spec: { flags: {} }, demoted: ['p1'] },
  },
  {
    players: { p0: { seat: 3, connected: true }, p1: { seat: 1, connected: true, isBot: true } },
    field: { players: ['p0', 'p1'], spec: { flags: {} } },
  },
  {
    players: { p0: { seat: 3, connected: true }, p1: { seat: 1, connected: true, left: true } },
    field: { players: ['p0', 'p1'], spec: { flags: {} } },
  },
  {
    players: { p0: { seat: 3, connected: false } },
    field: { players: ['p0', 'p9'], spec: { flags: {} } },
  },
];
AUTHORITY.forEach((c, i) => {
  const m = mkHost({ players: c.players });
  const f = { ...c.field, demoted: new Set(c.field.demoted || []) };
  put('authority.' + i, m._authorityFor(f, c.exclude || null));
  probes.authority.push({
    players: c.players, players2: c.field.players, flags: c.field.flags || {}, demoted: c.field.demoted || null,
    exclude: c.exclude || null,
  });
});

// ---- _startMsg ----------------------------------------------------------------------------------------------------
const START = [
  { mode: null, authority: null, pid: 'p0', watch: false, clock: 110000 },
  { mode: 'client', authority: 'p0', pid: 'p0', watch: false, clock: 110000 },
  { mode: 'client', authority: 'p0', pid: 'p0', watch: true, clock: 110000 },
  { mode: 'client', authority: 'p0', pid: 'p1', watch: false, clock: 110000 },
  { mode: 'client', authority: 'p0', pid: 'p0', watch: false, clock: 125000, spectators: ['p0'] },
  { mode: 'client', authority: 'p0', pid: 'p0', watch: false, done: true, clock: 110000 },
];
START.forEach((c, i) => {
  const m = mkHost({ now: 100000, clock: c.clock, spectators: c.spectators || [] });
  const f = {
    battleId: 'M1.4.1', fieldId: 'n:p0', kind: 'normal', spec: { timeLimit: 60 }, players: ['p0'],
    startAt: 100000, mode: c.mode, authority: c.authority, done: !!c.done, endGt: null,
  };
  put('start.' + i, m._startMsg(f, c.pid, { watch: c.watch }));
  probes.start.push(c);
});

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchclientcombat: ' + items.length + ' items -> ' + OUT);
