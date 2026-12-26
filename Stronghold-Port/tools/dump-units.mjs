// buffs.js / units.js 的对拍基线：合成 buff 集合 + 合成单位。
// 用法：node tools/dump-units.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as B from '../reference/app/server/sim/buffs.js';
import { Unit } from '../reference/app/server/sim/units.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/units.dump.json');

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

const modsList = [
  { key: 'a', stacks: 2, mods: { atkFlat: 10, atkPct: 0.2, atkFinal: 5, aspd: 15, batPct: -0.2, defPct: 0.3, resFlat: 8, hpPct: 0.5 } },
  { key: 'b', stacks: 3, mods: { atkMul: 1.1, defMul: 2, hpMul: 1.05, moveMul: 0.5, dmgDealtMul: 1.2, physTakenMul: 0.8 } },
  { key: 'c', stacks: 1, mods: { dodgePhys: 0.3, dodgeArts: 0.2 }, flags: { stealth: true, taunt: true } },
  { key: 'd', stacks: 2, mods: { dodgePhys: 0.5 }, shield: 120, shieldHits: 2 },
  { key: 'e', stacks: 2, mods: { rangeExtend: 2, blockCnt: 1, massFlat: -1, taunt: 2 }, persist: true, duration: Infinity },
  { key: 'f', stacks: 1, mods: { rangeExtend: 1 }, persist: true, duration: 5 },
  { key: 'g', stacks: 1, mods: { spRecoveryFlat: 0.5, spRecoveryMul: 2, spCostFlat: -3, redeployMul: 0.7, hpRegenRatio: 0.01, maxTargets: 3 } },
];

const agg = B.aggregateMods(modsList.map((m) => ({ ...m, mods: m.mods, flags: m.flags ?? null, shield: m.shield ?? 0, persist: !!m.persist, duration: m.duration ?? Infinity, stacks: m.stacks })));

const statuses = {};
for (const [k, t] of Object.entries(B.STATUS)) {
  statuses[k] = {
    flags: t.flags ?? null,
    mods: typeof t.mods === 'function' ? [t.mods(), t.mods(0.7), t.mods(-1)] : (t.mods ?? null),
    enemyOnlyMods: t.enemyOnlyMods ?? null, immune: t.immune ?? null, valued: t.valued ?? null,
    palsy: !!t.palsy, resist: !!t.resist, attract: !!t.attract,
    buffInterval: t.buff?.interval ?? null,
  };
}

const makeCases = [
  { key: 'x', duration: 5, stacks: 2, maxStacks: 4, refresh: 'extend', mods: { atkFlat: 3 }, flags: { stun: true }, tags: ['t'] },
  { key: 'y' },
  { key: 'z', duration: '7', shield: 50, shieldHits: 1, persist: 1, visible: 1, status: 'stun' },
  {},
].map((b) => { const m = B.makeBuff(b); return { key: m.key, duration: m.duration, timeLeft: m.timeLeft, stacks: m.stacks, maxStacks: m.maxStacks, refresh: m.refresh, mods: m.mods, flags: m.flags, interval: m.interval, shield: m.shield, shieldHits: m.shieldHits, persist: m.persist, status: m.status, visible: m.visible }; });

const baseUnit = (extra = {}) => ({
  id: 7, side: 'ally', kind: 'op', def: { id: 'chess_x', name: 'X', dmgType: 'arts', rank: 'NORMAL' }, defId: 'chess_x',
  name: 'X', x: 3.5, y: 4.25, dir: 'UP',
  base: { maxHp: 1000, atk: 100, def: 50, res: 10, aspd: 100, bat: 1.2, blockCnt: 1, moveSpeed: 1, massLevel: 2, spRecovery: 1, tauntLevel: 0, hpRecoveryPerSec: 0 },
  ...extra,
});
const mkUnit = (init) => new Unit(init);
const unitDump = (u) => ({
  s: u.s, facing: u.facing, fwd: u.fwd, canAct: u.canAct, isFlying: u.isFlying, hpRatio: u.hpRatio,
  statusFlags: u.statusFlags, gaugeMax: u.gaugeMax, dmgType: u.dmgType, weight: u.weight, spMax: u.spMax, sp: u.sp,
  kindFlags: [u.isOp(), u.isEnemy(), u.isAlly()], tile: [u.tileR, u.tileC, u.homeR, u.homeC], dir: u.dir,
});

const units = [];
{
  const u = mkUnit(baseUnit());
  units.push({ name: 'plain', out: canon(unitDump(u)) });
  for (const m of modsList) u.buffs.push(B.makeBuff({ ...m, duration: m.duration ?? Infinity }));
  u.markDirty();
  units.push({ name: 'buffed', out: canon(unitDump(u)), hpAfter: u.hp });
  // maxHp 变化保比例：先设 hp 到一半，再加 hpPct buff
  u.hp = u.s.maxHp * 0.5;
  u.buffs.push(B.makeBuff({ key: 'hp2', mods: { hpPct: 0.5 } }));
  u.markDirty();
  units.push({ name: 'ratio', s: canon(u.s), hp: u.hp });
}
{
  const e = mkUnit(baseUnit({ side: 'enemy', kind: 'enemy', def: { id: 'enemy_x', rank: 'BOSS', dmgType: 'phys' }, defId: 'enemy_x', motion: 'FLY' }));
  units.push({ name: 'enemy', out: canon(unitDump(e)) });
  e.buffs.push(B.makeBuff({ key: 's', flags: { stealth: true } }));
  e.markDirty();
  units.push({ name: 'enemyStealth', flags: e.statusFlags });
  e.blockedBy = mkUnit(baseUnit({ id: 8 }));
  units.push({ name: 'enemyBlocked', flags: e.statusFlags });
}
{
  const u = mkUnit(baseUnit({ dir: undefined, facing: -1, tileR: 9, tileC: 2 }));
  units.push({ name: 'facing', dir: u.dir, facing: u.facing, tile: [u.tileR, u.tileC] });
}

const dump = {
  keys: { ADD: B.ADD_KEYS, MUL: B.MUL_KEYS, FLAG: B.FLAG_KEYS, RESIST: [...B.RESIST_STATUSES].sort(), VISIBLE: [...B.VISIBLE_STATUS].sort() },
  agg: canon(agg),
  statuses: canon(statuses),
  makeBuff: canon(makeCases),
  units,
};
mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify(dump), 'utf8');
console.log('wrote', OUT);
