// tools/dump-matchfields.mjs
//
// server/match/fields.js 的客户端结果校验对拍：`specBounds` / `uniteBillBounds` / `validateClientResult` /
// `syntheticResult` / `maxTicksPerInterval`。夹具（spec / raw）写进 dump 的 probes，C# 侧读同一份。
// 用法：node tools/dump-matchfields.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchfields.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const F = await import('../reference/app/server/match/fields.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
const OT = await import('../reference/app/server/match/operatorTraits.js');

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
const visible = gd.visibleChess;
const c1 = visible[0];
const c2 = visible[1];
const c3 = visible[2];
const bond = gd.bondIds[0];
const bond2 = gd.bondIds[1];
const item = (gd.shopItemsByTier[1] || [])[0] || Object.keys(data.items)[0];
const token = Object.keys(data.tokens).sort()[0];
const enemies = Object.keys(data.enemies).sort();
const [e1, e2, e3] = enemies;
// 一个真的提到别的敌人键的记录（召唤 / 分裂）
let pair = null;
for (const [k, rec] of Object.entries(data.enemies)) {
  const text = JSON.stringify(rec);
  for (const m of text.match(/enemy_[A-Za-z0-9_]+/g) || []) {
    if (m !== k && data.enemies[m]) { pair = { parent: k, child: m }; break; }
  }
  if (pair) break;
}
pair = pair || { parent: e1, child: e2 };

const toPairs = (m) => [...m.entries()].map(([k, v]) => [k, v])
  .sort((a, b) => (String(a[0]) < String(b[0]) ? -1 : String(a[0]) > String(b[0]) ? 1 : 0));
const num = (v) => (v === Infinity ? 'Infinity' : v);
const boundsObj = (B) => ({
  keyCounts: toPairs(B.keyCounts), keySourceCounts: toPairs(B.keySourceCounts),
  derivedSourceCounts: toPairs(B.derivedSourceCounts),
  uncountedKeys: [...B.uncountedKeys].sort(), derived: [...B.derived].sort(),
  spawnCount: B.spawnCount, bountyCoins: B.bountyCoins, sources: [...B.sources].sort(),
  players: [...B.players.entries()].sort((a, b) => (a[0] < b[0] ? -1 : 1)).map(([pid, p]) => ({
    pid, chess: toPairs(p.chess), all: toPairs(p.all), names: toPairs(p.names),
    defIds: [...p.defIds].sort(), bonds: p.bonds == null ? null : [...p.bonds].sort(),
    startLayers: toPairs(p.startLayers), layerAllow: toPairs(p.layerAllow).map(([k, v]) => [k, num(v)]),
  })),
  maxTotal: B.maxTotal, layerCap: B.layerCap, maxTime: B.maxTime,
});

const mkUnits = (id) => [{ uid: 1, kind: 'chess', chessId: id, items: [item] }];
const specA = {
  kind: 'normal', modeId: 'mode_multi_hard', round: 3, timeLimit: 0,
  spawns: [
    { enemyKey: e1, count: 3, mods: { hpMul: 1.2 }, tag: 'normal' },
    { enemyKey: e2, count: 2, countInTotal: false, sourcePlayerId: 'p1', bounty: { coins: 2 } },
    { enemyKey: e3, count: 1, tag: 'boss', mods: { bountyCoins: 3 } },
  ],
  players: [
    { playerId: 'p1', units: mkUnits(c1), bonds: { [bond]: { layers: 5 } } },
    { playerId: 'p2', units: [{ uid: 2, kind: 'token', tokenId: token, ownerUid: 1 }], bonds: {} },
  ],
};
const specLayersOff = {
  kind: 'normal', modeId: 'mode_multi_hard', round: 2,
  flags: { layerGainsEnabled: false },
  spawns: [{ enemyKey: e1, count: 2 }],
  players: [{ playerId: 'p1', units: mkUnits(c1), bonds: { [bond]: { layers: 1 } } }],
};
const specUnite = {
  kind: 'unite', modeId: 'mode_multi_hard', round: 4, timeLimit: 120,
  spawns: [
    { enemyKey: pair.parent, count: 2, sourcePlayerId: 'p2' },
    { enemyKey: e1, count: 1, sourcePlayerId: 'p1' },
  ],
  players: [
    { playerId: 'p1', units: mkUnits(c1), bonds: {} },
    { playerId: 'p2', units: mkUnits(c2), bonds: {} },
  ],
};
const specBoss = {
  kind: 'boss', modeId: 'mode_multi_hard', round: 14,
  spawns: [{ enemyKey: e1, count: 2, tag: 'boss' }, { enemyKey: e2, count: 1, tag: 'part' }],
  players: [
    { playerId: 'p1', units: mkUnits(c3), bonds: {} },
    { playerId: 'p2', units: mkUnits(c2), bonds: {} },
  ],
};
const specEmpty = { spawns: [], players: [] };
const specs = [specA, specLayersOff, specUnite, specBoss, specEmpty];

const baseRaw = (o = {}) => ({
  reason: 'cleared', time: 10,
  perPlayer: {
    p1: {
      killed: 2, total: 3, leaked: [{ enemyKey: e1, counted: true }, { enemyKey: e2, counted: false }], perfect: false,
      layerGains: { [bond]: 1 }, coins: 2, damageDealt: 100.5, bossDamage: 10, healingDone: 5, deaths: 1,
      unitsEnd: [{ uid: 1, hpPct: 0.5, sp: 10, skillActive: true, alive: true }],
      unitStats: [{ uid: 1, dmg: 50, kills: 1, heal: 2, taken: 3, attacks: 4 }, { uid: 99, defId: token, dmg: 1 }],
      creditedKills: 1, marks: { a: 1, b: 'x', c: true, d: null, e: {} }, resolved: 2,
    },
    p2: { killed: 1, total: 1, leaked: [], perfect: true, layerGains: {}, coins: 1, damageDealt: 1 },
  },
  resolved: 2, errors: 1,
  ...o,
});
const cloneRaw = (mut) => { const r = JSON.parse(JSON.stringify(baseRaw())); mut(r); return r; };

const cases = [];
const addCase = (specIdx, raw) => cases.push({ spec: specIdx, raw });
addCase(0, baseRaw());
addCase(0, (() => { const r = JSON.parse(JSON.stringify(baseRaw())); delete r.resolved; delete r.perPlayer.p1.resolved; delete r.perPlayer.p2.resolved; return r; })());
addCase(0, cloneRaw((r) => { r.perPlayer.p3 = { killed: 0, total: 0, leaked: [], perfect: true, layerGains: {}, coins: 0 }; }));
addCase(0, cloneRaw((r) => { r.perPlayer.p1.killed = 100000; }));
addCase(0, cloneRaw((r) => { r.reason = 'nope'; }));
addCase(0, cloneRaw((r) => { r.time = 9999; }));
addCase(0, cloneRaw((r) => { r.perPlayer.p1.leaked = [{ enemyKey: 'enemy_nope' }]; }));
addCase(0, cloneRaw((r) => { r.perPlayer.p1.leaked = Array.from({ length: 4 }, () => ({ enemyKey: e1 })); }));
addCase(0, cloneRaw((r) => { r.perPlayer.p1.leaked = [{ enemyKey: e1, counted: false }]; }));
addCase(0, cloneRaw((r) => { r.perPlayer.p1.leaked = []; }));
addCase(0, cloneRaw((r) => { r.perPlayer.p1.layerGains = { [bond]: 1e6 }; }));
addCase(0, cloneRaw((r) => { r.perPlayer.p1.layerGains = { [bond2]: 1 }; }));
addCase(0, cloneRaw((r) => { r.perPlayer.p1.coins = 999; }));
addCase(0, cloneRaw((r) => { r.perPlayer.p1.unitsEnd[0].hpPct = 1.5; }));
addCase(0, cloneRaw((r) => { r.perPlayer.p1.marks = { ['k'.repeat(40)]: 1, ok: 2 }; }));
addCase(1, cloneRaw((r) => { r.perPlayer = { p1: { killed: 1, total: 1, leaked: [], perfect: true, layerGains: { [bond]: 1 }, coins: 0 } }; }));
addCase(2, {
  reason: 'cleared', time: 60,
  perPlayer: {
    p1: { killed: 1, total: 2, leaked: [], perfect: true, layerGains: {}, coins: 0 },
    p2: { killed: 1, total: 1, leaked: [{ enemyKey: pair.child, sourcePlayerId: 'p2' }], perfect: false, layerGains: {}, coins: 0 },
  },
  unspawned: [{ enemyKey: e1, sourcePlayerId: 'p1', tag: 'normal', time: 5 }],
});
addCase(2, {
  reason: 'cleared', time: 60,
  perPlayer: {
    p1: { killed: 1, total: 2, leaked: [], perfect: true, layerGains: {}, coins: 0 },
    p2: { killed: 1, total: 1, leaked: [{ enemyKey: pair.child, sourcePlayerId: 'p2', uniteRuntime: true }], perfect: false, layerGains: {}, coins: 0 },
  },
});
addCase(2, {
  reason: 'cleared', time: 60,
  perPlayer: {
    p1: { killed: 1, total: 2, leaked: [{ enemyKey: e1, sourcePlayerId: 'p2' }], perfect: false, layerGains: {}, coins: 0 },
    p2: { killed: 1, total: 1, leaked: [], perfect: true, layerGains: {}, coins: 0 },
  },
});
addCase(3, {
  reason: 'timeout', time: 400,
  perPlayer: {
    p1: { killed: 0, total: 2, leaked: [{ enemyKey: e1, counted: false, boss: true }], perfect: false, layerGains: {}, coins: 0 },
    p2: { killed: 0, total: 1, leaked: [], perfect: true, layerGains: {}, coins: 0 },
  },
});
addCase(0, { reason: 'cleared', time: 10 });

const speeds = [1, 2, 3.5, 0, null];
put('maxTicksPerInterval', speeds.map((s) => F.maxTicksPerInterval(s)));
put('constants', { MAX_TICKS_PER_INTERVAL: F.MAX_TICKS_PER_INTERVAL, INTERVAL_MS: F.INTERVAL_MS, GAME_SPEED: F.GAME_SPEED, HARD_CAP_SECONDS: F.HARD_CAP_SECONDS });
put('syntheticResult', [
  F.syntheticResult(['p1', 'p2']),
  F.syntheticResult(['p1'], { bossBy: { p1: 123.5 }, time: 4 }),
  F.syntheticResult([]),
]);

specs.forEach((s, i) => put('bounds.' + i, boundsObj(F.specBounds(s, gd))));
put('bounds.noGd', boundsObj(F.specBounds(specA, null)));
put('bounds.bare', boundsObj(F.specBounds({ spawns: [{ enemyKey: e1, count: 2.7, sourcePlayerId: 'p9' }, { enemyKey: pair.parent, count: 2, sourcePlayerId: 'p8' }] }, gd)));

put('uniteBillBounds', [
  F.uniteBillBounds(specUnite.spawns, gd),
  F.uniteBillBounds([], gd),
  F.uniteBillBounds([{ enemyKey: e1, count: 3, sourcePlayerId: 'p1' }, { enemyKey: pair.child, count: 2, sourcePlayerId: 'p1' }], gd),
]);

cases.forEach((c, i) => put('validate.' + i, F.validateClientResult(specs[c.spec], c.raw, { gd })));
put('validate.noGd', F.validateClientResult(specA, baseRaw(), { gd: null }));
put('validate.unspecified', F.validateClientResult(specBoss, cases[0].raw, { gd }));

// 合成带 operatorTrait 的记录：层允许与「必须服务端权威」的拒绝
const traitGarrison = {
  garrisonId: 'garrison_fx_trait',
  rec: {
    garrisonId: 'garrison_fx_trait', eventType: 'IN_BATTLE', effectKey: 'ADD_BOND',
    operatorTrait: {
      charId: data.chess[c1].charId, elite: false, pluginId: 'fx',
      spec: { talents: [{ layers: { bond: 'selfActive', maxPerBattle: 5 } }, { layers: { bond: bond2, amount: 2 } }] },
    },
  },
};
const dataTrait = { ...data, garrisons: { ...data.garrisons, [traitGarrison.garrisonId]: traitGarrison.rec } };
const gdTrait = new GameData(dataTrait, 'mode_multi_hard');
put('trait.allowance', [...OT.operatorTraitLayerAllowance(specA.players[0], gdTrait).entries()].sort());
put('trait.requires', [
  OT.requiresTraitLayerAuthority(specA, gdTrait),
  OT.requiresTraitLayerAuthority(specLayersOff, gdTrait),
  OT.requiresTraitLayerAuthority(specA, gd),
]);
put('trait.bounds', boundsObj(F.specBounds(specA, gdTrait)));
put('trait.validate', F.validateClientResult(specA, baseRaw(), { gd: gdTrait }));

const probes = {
  specs, cases, speeds, traitGarrison, pair,
  ids: { c1, c2, c3, bond, bond2, item, token, enemies },
  bareSpec: { spawns: [{ enemyKey: e1, count: 2.7, sourcePlayerId: 'p9' }, { enemyKey: pair.parent, count: 2, sourcePlayerId: 'p8' }] },
  uniteBillInputs: [
    specUnite.spawns,
    [],
    [{ enemyKey: e1, count: 3, sourcePlayerId: 'p1' }, { enemyKey: pair.child, count: 2, sourcePlayerId: 'p1' }],
  ],
  syntheticInputs: [
    { players: ['p1', 'p2'], bossBy: null, time: 0 },
    { players: ['p1'], bossBy: { p1: 123.5 }, time: 4 },
    { players: [], bossBy: null, time: 0 },
  ],
};
writeFileSync(OUT, JSON.stringify({ items: Object.entries(got).map(([name, want]) => ({ name, want })), probes }, null, 1));
console.log('matchfields: ' + Object.keys(got).length + ' items -> ' + OUT);
