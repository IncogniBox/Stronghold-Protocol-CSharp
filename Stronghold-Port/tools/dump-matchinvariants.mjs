// tools/dump-matchinvariants.mjs
//
// server/match/invariants.js 的对拍：用真实数据 + 合成棋手/池，覆盖 invariants 的每一类违规与一份干净基线。
// 每份 case 的棋手状态序列化进 probes，C# 侧按同一份重建（避免两边各自造夹具跑偏）。
// 用法：node tools/dump-matchinvariants.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchinvariants.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { GameData } = await import('../reference/app/server/match/gamedata.js');
const { SharedPool, SharedItemPool } = await import('../reference/app/server/match/pool.js');
const { computeBonds } = await import('../reference/app/server/match/bondsMeta.js');
const { collectViolations } = await import('../reference/app/server/match/invariants.js');

const FILES = [
  'config', 'tuning', 'chess', 'bonds', 'bands', 'garrisons', 'items', 'effects', 'choices',
  'enemies', 'factions', 'waves', 'stages', 'bosses', 'tokens', 'backups', 'support',
];
const data = {};
for (const f of FILES) data[f] = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f + '.json'), 'utf8'));

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (typeof v === 'function') return '"fn"';
  if (v instanceof Map) return canon([...v.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)));
  if (v instanceof Set) return canon([...v].sort());
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const got = {};
const put = (name, value) => { got[name] = canon(value); };

const gd = new GameData(data, 'mode_multi_hard');
const chessA = gd.visibleChess[0];
const chessB = gd.visibleChess[1];
const chessC = gd.visibleChess[2];
const itemA = (gd.shopItemsByTier[1] || [])[0] || Object.keys(data.items).sort()[0];
const bondA = gd.bondIds[0];
const MAP_OBJ = { '10,4': 'melee', '10,5': 'ranged', '11,4': 'melee', '11,5': 'ranged' };
const MAP = new Map(Object.entries(MAP_OBJ));

const pc = (id, uid, extra = {}) => ({
  kind: 'chess', id, uid, dir: 'RIGHT', items: [], poolCopies: 1, ...extra,
});
const ic = (id, uid) => ({ kind: 'item', id, uid });

function mkShop() {
  return {
    level: 1, upgradePrice: 5, freeRefreshes: 0,
    layout: { chess: 3, item: 1 },
    slots: [
      { kind: 'chess', id: chessA, basePrice: gd.chessPrice(chessA) },
      { kind: 'chess', id: chessB, basePrice: gd.chessPrice(chessB) },
      { kind: 'chess', id: chessC, basePrice: gd.chessPrice(chessC) },
      { kind: 'item', id: itemA, basePrice: 2 },
    ],
  };
}

function mkPlayer(o = {}) {
  const hand = Array(gd.benchSize).fill(null);
  hand[0] = pc(chessA, 1);
  const ps = {
    playerId: 'p1', gd: null, seat: 0, funds: 10, pendingFunds: 0, lp: 20, alive: true,
    bandId: 'band_bldsk', ready: false, left: false, eliminatedRound: null,
    hand, temp: Array(gd.tempSize).fill(null), board: new Map(), shop: mkShop(),
    layers: {}, bonds: {}, offers: [], bounties: [], personalChoice: null, diyStock: null,
    deployCap: gd.deployCap, m: null,
    ...o,
  };
  return ps;
}

function mkMatch(players, o = {}) {
  const m = {
    gd, phase: 'PREP', round: 3, teamLp: null, bossPool: null, players: new Map(players.map((p) => [p.playerId, p])),
    benchSize: null, variant: false, rules: null, behaviour: null, reconPools: null,
    fields: [], order: [...players], bannedChess: [], deployMapFor: () => MAP, deployFieldOf: () => 'normal',
    deployLayoutOf: () => null, itemPool: null, pool: null,
    ...o,
  };
  m.pool = new SharedPool(gd, { banned: m.bannedChess, support: m.supportSupply || [] });
  for (const t of o.poolTakes || []) m.pool.take(t[0], t[1]);
  m.__takes = o.poolTakes || [];
  m.itemPool = new SharedItemPool(gd, () => [...m.players.values()]);
  for (const p of players) { p.m = m; p.bonds = computeBonds(gd, p); }
  return m;
}

const cases = [];
function addCase(name, build) {
  cases.push({ name, ...build() });
}

addCase('valid', () => {
  const p1 = mkPlayer();
  const m = mkMatch([p1], { poolTakes: [[chessA, 1]] });
  return { m, players: [p1], map: MAP };
});

addCase('funds', () => {  const p1 = mkPlayer({ funds: -1 });
  const m = mkMatch([p1], { poolTakes: [[chessA, 1]] });
  return { m, players: [p1], map: MAP };
});

addCase('hand9', () => {
  const p1 = mkPlayer();
  p1.hand = p1.hand.slice(0, 9);
  const m = mkMatch([p1], { poolTakes: [[chessA, 1]] });
  return { m, players: [p1], map: MAP };
});

addCase('tempWhileHandFree', () => {
  const p1 = mkPlayer();
  p1.temp = p1.temp.slice();
  p1.temp[0] = pc(chessA, 2);
  const m = mkMatch([p1], { poolTakes: [[chessA, 2]] });
  return { m, players: [p1], map: MAP };
});

addCase('shopLevel', () => {
  const p1 = mkPlayer();
  p1.shop = { ...p1.shop, level: 0 };
  const m = mkMatch([p1], { poolTakes: [[chessA, 1]] });
  return { m, players: [p1], map: MAP };
});

addCase('staleBonds', () => {
  const p1 = mkPlayer();
  const m = mkMatch([p1], { poolTakes: [[chessA, 1]] });
  p1.bonds = {};
  return { m, players: [p1], map: MAP };
});

addCase('dupUid', () => {
  const p1 = mkPlayer();
  p1.board = new Map([['10,4', pc(chessA, 1)]]);
  const m = mkMatch([p1], { poolTakes: [[chessA, 2]] });
  return { m, players: [p1], map: MAP };
});

addCase('unknownChess', () => {
  const p1 = mkPlayer();
  p1.hand = p1.hand.slice();
  p1.hand[1] = pc('chess_does_not_exist', 3);
  const m = mkMatch([p1], { poolTakes: [[chessA, 1]] });
  return { m, players: [p1], map: MAP };
});

addCase('poolUntaken', () => {
  const p1 = mkPlayer();
  const m = mkMatch([p1], {});
  return { m, players: [p1], map: MAP };
});

addCase('bannedShop', () => {
  const p1 = mkPlayer();
  p1.shop = mkShop();
  p1.shop.slots[1] = { kind: 'chess', id: chessB, basePrice: gd.chessPrice(chessB) };
  const m = mkMatch([p1], { poolTakes: [[chessA, 1]], bannedChess: [chessB] });
  return { m, players: [p1], map: MAP };
});

addCase('eliminatedKeeps', () => {
  const p1 = mkPlayer({ alive: false, funds: 0, pendingFunds: 0 });
  p1.shop = { ...p1.shop, slots: [], layout: null };
  const m = mkMatch([p1], { poolTakes: [[chessA, 1]] });
  return { m, players: [p1], map: MAP };
});

addCase('personalChoice', () => {
  const p1 = mkPlayer();
  p1.personalChoice = { round: 2, cards: [{ effectId: 'x' }, { effectId: 'y' }] };
  const m = mkMatch([p1], { poolTakes: [[chessA, 1]] });
  return { m, players: [p1], map: MAP };
});

addCase('combatFields', () => {
  const p1 = mkPlayer();
  const p2 = mkPlayer({ playerId: 'p2', seat: 1, hand: Array(gd.benchSize).fill(null), shop: { ...mkShop(), slots: [], layout: null } });
  const m = mkMatch([p1, p2], { poolTakes: [[chessA, 1]], phase: 'COMBAT', fields: [{ fieldId: 'n:p1' }] });
  return { m, players: [p1, p2], map: MAP };
});

addCase('layers', () => {
  const p1 = mkPlayer();
  p1.layers = { [bondA]: 1000 };
  const m = mkMatch([p1], { poolTakes: [[chessA, 1]] });
  return { m, players: [p1], map: MAP };
});

addCase('bossPool', () => {
  const p1 = mkPlayer();
  const m = mkMatch([p1], { poolTakes: [[chessA, 1]], bossPool: { hp: 5, maxHp: 3 } });
  return { m, players: [p1], map: MAP };
});

// ---- 序列化（C# 侧按同一份重建）----------------------------------------------------------------------------------
const ser = (ps) => ({
  playerId: ps.playerId, seat: ps.seat, funds: ps.funds, pendingFunds: ps.pendingFunds, lp: ps.lp,
  alive: ps.alive, bandId: ps.bandId, ready: ps.ready, left: ps.left,
  hand: ps.hand, temp: ps.temp,
  board: [...ps.board.entries()].map(([k, p]) => [k, p]),
  shop: ps.shop, layers: ps.layers, bonds: ps.bonds,
  offers: ps.offers, bounties: ps.bounties, personalChoice: ps.personalChoice,
});

const probeCases = [];
cases.forEach((c, i) => {
  const violations = collectViolations(c.m);
  put('case.' + i + '.' + c.name, violations);
  probeCases.push({
    name: c.name,
    phase: c.m.phase, round: c.m.round, teamLp: c.m.teamLp ?? null, variant: c.m.variant,
    bossPool: c.m.bossPool ?? null, bannedChess: c.m.bannedChess || [],
    fields: (c.m.fields || []).map((f) => f.fieldId),
    players: c.players.map(ser),
    poolTakes: (c.m && c.m.__takes) || [],
    map: Object.fromEntries(c.map),
  });
});

writeFileSync(OUT, JSON.stringify({ items: Object.entries(got).map(([name, want]) => ({ name, want })), probes: { cases: probeCases } }, null, 1));
console.log('matchinvariants: ' + Object.keys(got).length + ' items -> ' + OUT);
