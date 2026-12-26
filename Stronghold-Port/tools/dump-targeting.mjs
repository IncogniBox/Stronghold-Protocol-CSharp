// targeting.js 的对拍基线：合成单位 + 假 battle（只实现 remainingDistance）。
// 用法：node tools/dump-targeting.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as T from '../reference/app/server/sim/targeting.js';
import * as B from '../reference/app/server/sim/buffs.js';
import { Unit } from '../reference/app/server/sim/units.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/targeting.dump.json');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Set) return '{"__set":[' + [...v].map(String).sort().map((x) => JSON.stringify(x)).join(',') + ']}';
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const mkU = (o = {}) => {
  const u = new Unit({
    id: o.id ?? 1, side: o.side ?? 'enemy', kind: o.kind ?? (o.side === 'ally' ? 'op' : 'enemy'),
    def: o.def ?? { id: 'u', name: 'U', dmgType: 'phys', rank: 'NORMAL' },
    defId: 'u', x: o.x ?? 3, y: o.y ?? 3, dir: o.dir ?? 'RIGHT', motion: o.motion,
    base: {
      maxHp: 1000, atk: 100, def: 50, res: 10, aspd: 100, bat: 1.2, blockCnt: 1, moveSpeed: 1,
      massLevel: 2, spRecovery: 1, rangeRadius: 0, tauntLevel: 0, ...(o.base || {}),
    },
  });
  u.deployed = o.deployed !== false;
  if (o.hp !== undefined) u.hp = o.hp;
  if (o.isBoss) u.isBoss = true;
  u.spawnSeq = o.spawnSeq ?? 0;
  u.aggroSeq = o.aggroSeq ?? 0;
  u.deploySeq = o.deploySeq ?? 0;
  if (o.buffs) for (const b of o.buffs) u.buffs.push(B.makeBuff(b));
  if (o.flags) u.buffs.push(B.makeBuff({ key: 'f', flags: o.flags }));
  u.markDirty();
  if (o.hidden) u.hidden = true;
  if (o.alive === false) u.alive = false;
  if (o.profile) u.profile = o.profile;
  if (o.trait) u.trait = o.trait;
  return u;
};

// ---- absoluteRangeKeys ----
const grids = [
  [[0, 0], [0, 1], [1, 0]],
  [[0, 0], [0, 1], [0, 2], [-1, 0], [-1, 1]],
  [[1, 0], [1, 1], [1, 2], [2, 2]],
  [1, 'x', [[1, 'a']], [1.5, 2], [2, 3, 4], null, { a: 1 }, [0.0, 1.0]],
];
const absCases = [];
const extVals = [0, 1, 2, 100, -1, 'NaN', 'Inf'];
for (let gi = 0; gi < grids.length; gi++) {
  for (const dir of ['RIGHT', 'UP', 'LEFT', 'DOWN', 'bogus']) {
    for (const ext of extVals) {
      const extend = ext === 'NaN' ? NaN : ext === 'Inf' ? Infinity : ext;
      absCases.push({
        grid: grids[gi], r: 3, c: 4, dir, extend: ext,
        out: T.absoluteRangeKeys(grids[gi], 3, 4, dir, extend),
      });
    }
  }
}
for (const [r, c] of [[3.2, 4.8], [3, 4], [0, 0], [10, 15], [11, 4], [-1, 4], [3, -1], [3.0, 4.0]]) {
  absCases.push({ grid: grids[0], r, c, dir: 'RIGHT', extend: 0, out: T.absoluteRangeKeys(grids[0], r, c, 'RIGHT', 0) });
}
absCases.push({ grid: null, r: 3, c: 4, dir: 'RIGHT', extend: 0, out: T.absoluteRangeKeys(null, 3, 4, 'RIGHT', 0) });
absCases.push({ grid: 'x', r: 3, c: 4, dir: 'RIGHT', extend: 0, out: T.absoluteRangeKeys('x', 3, 4, 'RIGHT', 0) });

// ---- tileKeyOf ----
const tileKeys = [[3, 3], [3.5, 4.5], [3.49, 4.51], [3.51, 4.49], [0, 0], [-0.6, 3], [10.4, 15.4], [10.6, 15.6], [3, 15.9]]
  .map(([x, y]) => ({ x, y, out: T.tileKeyOf(mkU({ x, y })) }));

// ---- enemyStealthed ----
const stealthCases = [
  { name: 'plain', o: {} },
  { name: 'stealth', o: { buffs: [{ key: 's', flags: { stealth: true } }] } },
  { name: 'reveal', o: { buffs: [{ key: 's', flags: { stealth: true } }], flags: { reveal: true } } },
  { name: 'blocked', o: { buffs: [{ key: 's', flags: { stealth: true } }], blocked: true } },
  { name: 'off', o: { buffs: [{ key: 's', flags: { stealth: true } }, { key: 'stealthOff:s', flags: { stealthOff: true } }] } },
  { name: 'oneOn', o: { buffs: [{ key: 's', flags: { stealth: true } }, { key: 't', flags: { stealth: true } }, { key: 'stealthOff:s', flags: { stealthOff: true } }] } },
  { name: 'offFlagOnly', o: { buffs: [{ key: 'x', flags: { stealthOff: true } }] } },
  { name: 'stealthOffNoFlag', o: { buffs: [{ key: 's', flags: { stealth: true } }, { key: 'stealthOff:s', flags: {} }] } },
].map((c) => {
  const e = mkU({ id: 1, side: 'enemy', ...c.o });
  if (c.o.blocked) e.blockedBy = mkU({ id: 2, side: 'ally' });
  return { name: c.name, out: T.enemyStealthed(e) };
});

// ---- canTargetEnemy ----
const enemyProfiles = [
  null,
  { hitSleep: true },
  { canHitFly: true },
  { groundOnly: true },
  { dollHitsFly: true },
  { skipEnemy: true },
  { canHitFly: true, groundOnly: true },
];
const tgtEnemy = [];
const pushEnemyCase = (name, eOpts, traitOpts) => {
  for (let pi = 0; pi < enemyProfiles.length; pi++) {
    const p = enemyProfiles[pi];
    const profile = p && { ...p };
    if (profile && profile.skipEnemy) profile.skipEnemy = (u) => u.id === 1;
    const e = mkU({ id: 1, side: 'enemy', ...eOpts });
    const a = mkU({ id: 100, side: 'ally', profile, trait: traitOpts || {} });
    tgtEnemy.push({ name: name + '/' + pi, out: T.canTargetEnemy(a, e, profile) });
  }
};
pushEnemyCase('base', {});
pushEnemyCase('dead', { alive: false });
pushEnemyCase('hidden', { hidden: true });
pushEnemyCase('notDeployed', { deployed: false });
pushEnemyCase('untargetable', { flags: { untargetable: true } });
pushEnemyCase('sleep', { flags: { sleep: true } });
pushEnemyCase('stealth', { buffs: [{ key: 's', flags: { stealth: true } }] });
pushEnemyCase('stealthReveal', { buffs: [{ key: 's', flags: { stealth: true } }], flags: { reveal: true } });
pushEnemyCase('fly', { motion: 'FLY' });
pushEnemyCase('flyDoll', { motion: 'FLY' }, { doll: true });
pushEnemyCase('dollFalse', { motion: 'FLY' }, { doll: false });
pushEnemyCase('groundFlyFlag', { flags: { float: true } });

// ---- canTargetAlly / area / aura / evadesGround ----
const tgtAlly = [];
const pushAllyCase = (name, aOpts, srcOpts, ranged) => {
  const a = mkU({ id: 2, side: 'ally', ...aOpts });
  const src = srcOpts === null ? null : mkU({ id: 1, side: 'enemy', ...srcOpts });
  if (aOpts.blocked) src.blockedBy = a;
  tgtAlly.push({
    name, ranged,
    out: src ? T.canTargetAlly(src, a, ranged) : null,
    area: T.areaSelectable(src, a),
    aura: T.auraSelectable(src, a),
    evade: T.evadesGround(src, a),
  });
};
pushAllyCase('base', {}, {}, false);
pushAllyCase('baseRanged', {}, {}, true);
pushAllyCase('dead', { alive: false }, {}, true);
pushAllyCase('notDeployed', { deployed: false }, {}, true);
pushAllyCase('hidden', { hidden: true }, {}, true);
pushAllyCase('device', { kind: 'device' }, {}, true);
pushAllyCase('untargetable', { flags: { untargetable: true } }, {}, true);
pushAllyCase('sleep', { flags: { sleep: true } }, {}, true);
pushAllyCase('stealthRanged', { flags: { stealth: true } }, {}, true);
pushAllyCase('stealthRangedBlocked', { flags: { stealth: true }, blocked: true }, {}, true);
pushAllyCase('stealthRangedBlockedFree', { flags: { stealth: true }, blocked: true }, { profile: { blockFree: true } }, true);
pushAllyCase('stealthMelee', { flags: { stealth: true } }, {}, false);
pushAllyCase('camouRanged', { flags: { camou: true } }, {}, true);
pushAllyCase('camouRangedBlocked', { flags: { camou: true }, blocked: true }, {}, true);
pushAllyCase('liftoffGround', { flags: { liftoff: true } }, { motion: 'GROUND' }, true);
pushAllyCase('liftoffFlyer', { flags: { liftoff: true } }, { motion: 'FLY' }, true);
pushAllyCase('liftoffFloat', { flags: { liftoff: true } }, { flags: { float: true } }, true);
pushAllyCase('liftoffAllySrc', { flags: { liftoff: true } }, { side: 'ally' }, true);
pushAllyCase('invulnerable', { flags: { invulnerable: true } }, {}, true);
pushAllyCase('nullSrc', { flags: { liftoff: true } }, null, true);

// ---- sortEnemyTargets ----
const candSpecs = [
  { id: 11, x: 3, y: 3, fly: false, def: 10, hp: 1000, atk: 500, taunt: 0, spawnSeq: 4, dist: 9, blocked: true, boss: false, rank: 'NORMAL', burst: false, weight: 1, rangeRadius: 0, applyWay: 'MELEE' },
  { id: 12, x: 3, y: 3, fly: true, def: 80, hp: 300, atk: 100, taunt: 0, spawnSeq: 1, dist: 2, blocked: false, boss: false, rank: 'ELITE', burst: false, weight: 3, rangeRadius: 2, applyWay: 'RANGED' },
  { id: 13, x: 3, y: 3, fly: false, def: 200, hp: 150, atk: 900, taunt: 2, spawnSeq: 2, dist: 2, blocked: false, boss: true, rank: 'BOSS', burst: true, weight: 5, rangeRadius: 3, applyWay: 'RANGED' },
  { id: 14, x: 3, y: 3, fly: false, def: 50, hp: 1000, atk: 50, taunt: 0, spawnSeq: 3, dist: 0, blocked: false, boss: false, rank: 'NORMAL', burst: false, weight: 0, rangeRadius: 0, applyWay: 'MELEE' },
  { id: 15, x: 6, y: 3, fly: false, def: 0, hp: 800, atk: 10, taunt: 1, spawnSeq: 5, dist: 0, blocked: false, boss: false, rank: 'NORMAL', burst: true, weight: 2, rangeRadius: 1, applyWay: 'RANGED' },
  { id: 16, x: 3, y: 3, fly: true, def: 120, hp: 1000, atk: 200, taunt: 0, spawnSeq: 2, dist: 1, blocked: false, boss: false, rank: 'NORMAL', burst: false, weight: 4, rangeRadius: 0, applyWay: undefined },
];
const mkCands = (attacker) => candSpecs.map((s) => {
  const e = mkU({
    id: s.id, side: 'enemy', x: s.x, y: s.y, motion: s.fly ? 'FLY' : undefined,
    def: { id: 'e' + s.id, name: 'E', dmgType: 'phys', rank: s.rank, applyWay: s.applyWay },
    base: { maxHp: 1000, def: s.def, atk: s.atk, massLevel: s.weight, rangeRadius: s.rangeRadius, tauntLevel: s.taunt },
    hp: s.hp, isBoss: s.boss, spawnSeq: s.spawnSeq,
  });
  if (s.burst) { e.buffs.push(B.makeBuff({ key: 'b', flags: { burstLock: true } })); e.markDirty(); }
  if (s.blocked) e.blockedBy = attacker;
  return e;
});
const distMap = new Map(candSpecs.map((s) => [s.id, s.dist]));
const battle = { remainingDistance: (e) => distMap.get(e.id) ?? 0 };
const attacker = mkU({ id: 100, side: 'ally', x: 2, y: 2 });
const priorities = ['fly', 'lowDef', 'highDef', 'ranged', 'lowestHp', 'highestHp', 'lowestHpRatio', 'highestAtk', 'boss', 'elite', 'notBurst', 'ground', 'heaviest', 'nearest', 'farthest', null, '', 'bogus'];
const sortEnemy = priorities.map((p) => ({
  priority: p,
  ids: T.sortEnemyTargets(battle, attacker, mkCands(attacker), p).map((e) => e.id),
}));

// ---- sortAllyTargets / aggroCmp ----
const allySpecs = [
  { id: 21, taunt: 0, aggroSeq: 3, deploySeq: 3 },
  { id: 22, taunt: 2, aggroSeq: 1, deploySeq: 1 },
  { id: 23, taunt: 2, aggroSeq: 5, deploySeq: 4 },
  { id: 24, taunt: 0, aggroSeq: 0, deploySeq: 2 },
  { id: 25, taunt: 1, aggroSeq: 0, deploySeq: 6 },
];
const mkAllies = () => allySpecs.map((s) => mkU({
  id: s.id, side: 'ally', base: { tauntLevel: s.taunt }, aggroSeq: s.aggroSeq, deploySeq: s.deploySeq,
}));
const allySorts = [];
for (const blockedId of [null, 21, 24]) {
  for (const blockFree of [false, true]) {
    const enemy = mkU({ id: 1, side: 'enemy', profile: blockFree ? { blockFree: true } : null });
    const all = mkAllies();
    if (blockedId !== null) enemy.blockedBy = all.find((a) => a.id === blockedId);
    allySorts.push({ blockedId, blockFree, ids: T.sortAllyTargets(enemy, all).map((a) => a.id) });
  }
}
const aggroPairs = [];
{
  const all = mkAllies();
  for (const a of all) for (const b of all) aggroPairs.push({ a: a.id, b: b.id, v: T.aggroCmp(a, b) });
}

const dump = {
  abs: absCases,
  tileKeys,
  stealthOffKey: T.stealthOffKey('burn'),
  stealthCases,
  tgtEnemy,
  tgtAlly,
  sortEnemy,
  allySorts,
  aggroPairs,
  absCanon: absCases.map((c) => canon(c.out)),
  tileCanon: tileKeys.map((c) => canon(c.out)),
  stealthCanon: stealthCases.map((c) => canon(c.out)),
  enemyCanon: tgtEnemy.map((c) => canon(c.out)),
  allyCanon: tgtAlly.map((c) => canon([c.out, c.area, c.aura, c.evade])),
  sortCanon: sortEnemy.map((c) => canon(c.ids)),
  allySortCanon: allySorts.map((c) => canon(c.ids)),
  aggroCanon: aggroPairs.map((c) => canon(c.v)),
};
mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify(dump), 'utf8');
console.log('wrote', OUT, 'abs', absCases.length, 'enemy', tgtEnemy.length, 'ally', tgtAlly.length);
