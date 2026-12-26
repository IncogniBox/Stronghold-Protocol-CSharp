// server/sim/professions.js 的对拍基线：真实 data/chess.json + tokens.json 的每个 def，加一批 TUNE / 边缘用例。
// 用法：node tools/dump-professions.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';
import { resolveProfile, KNOWN_SUBPROFESSIONS } from '../reference/app/server/sim/professions.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/professions.dump.json');
const dataDir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dataDir, f), 'utf8'));
const chess = read('chess.json');
const tokens = read('tokens.json');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'function') return '"fn"';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

// resolveProfile 只读这些字段；raw 里只留 reaperrange TUNE 用到的 trait.rangeGrid。
const slim = (d) => {
  const o = {
    type: d.type, id: d.id, charId: d.charId, profession: d.profession, subProf: d.subProf,
    attackKind: d.attackKind, dmgType: d.dmgType, projectile: d.projectile, canHitFly: d.canHitFly,
    targetPriority: d.targetPriority, splashRadius: d.splashRadius,
    stats: d.stats ? { atk: d.stats.atk } : undefined,
    trait: d.trait, traitBb: d.traitBb,
    raw: { charId: d.charId, trait: { rangeGrid: d.raw?.trait?.rangeGrid ?? null } },
  };
  for (const k of Object.keys(o)) if (o[k] === undefined) delete o[k];
  return o;
};

const checks = [];
const add = (name, def, kit = null) => checks.push({ name, def: slim(def), kit, out: canon(resolveProfile(def, kit)) });

for (const id of Object.keys(chess).sort()) {
  if (id.startsWith('recon_')) continue;
  add('chess.' + id, S.normalizeChess(chess[id]));
}
for (const id of Object.keys(tokens).sort()) add('token.' + id, S.normalizeToken(id, tokens[id]));

// 每个已知子职业各跑一次（职业取真实数据里该子职业出现的第一个，没有就用 WARRIOR）
const profOf = {};
for (const id of Object.keys(chess).sort()) {
  const d = S.normalizeChess(chess[id]);
  if (d.subProf && !profOf[d.subProf]) profOf[d.subProf] = d.profession;
}
for (const sub of [...KNOWN_SUBPROFESSIONS].sort()) {
  add('sub.' + sub, {
    type: 'chess', profession: profOf[sub] || 'WARRIOR', subProf: sub, attackKind: null,
    stats: { atk: 100 }, trait: '', traitBb: {},
  });
}

// TUNE 的文本 / 黑板分支
add('tune.chainhealer.text', {
  type: 'chess', profession: 'MEDIC', subProf: 'chainhealer', attackKind: 'heal', stats: { atk: 100 },
  trait: '在3个友方单位间跳跃，治疗量降低25%', traitBb: {},
});
add('tune.chainhealer.bb', {
  type: 'chess', profession: 'MEDIC', subProf: 'chainhealer', attackKind: 'heal', stats: { atk: 100 },
  trait: '在2个友方单位间跳跃', traitBb: { 'attack@chain.max_target': 4, 'attack@chain.atk_scale': 0.7 },
});
add('tune.ringhealer.text', {
  type: 'chess', profession: 'MEDIC', subProf: 'ringhealer', attackKind: 'heal', stats: { atk: 100 },
  trait: '同时恢复三个友方单位的生命', traitBb: {},
});
add('tune.chain.text', {
  type: 'chess', profession: 'CASTER', subProf: 'chain', attackKind: 'ranged', stats: { atk: 100 },
  trait: '在4个敌人间跳跃，伤害降低15%', traitBb: {},
});
add('tune.chain.bb', {
  type: 'chess', profession: 'CASTER', subProf: 'chain', attackKind: 'ranged', stats: { atk: 100 },
  trait: '', traitBb: { 'attack@max_target': 5, 'attack@sluggish': 0.3, 'attack@chain.atk_scale': 0.8 },
});
add('tune.bombarder.bb', {
  type: 'chess', profession: 'SNIPER', subProf: 'bombarder', attackKind: 'ranged', stats: { atk: 100 },
  trait: '', traitBb: { 'attack@append_atk_scale': 0.3, 'attack@times': 3 },
});
add('tune.splashcaster.greyy', {
  type: 'chess', profession: 'CASTER', subProf: 'splashcaster', attackKind: 'ranged',
  charId: 'char_253_greyy', stats: { atk: 100 }, trait: '', traitBb: {},
});
add('tune.splashcaster.other', {
  type: 'chess', profession: 'CASTER', subProf: 'splashcaster', attackKind: 'ranged',
  charId: 'char_000_none', stats: { atk: 100 }, trait: '', traitBb: {},
});
add('tune.reaperrange.grid', {
  type: 'chess', profession: 'SNIPER', subProf: 'reaperrange', attackKind: 'ranged', stats: { atk: 100 },
  trait: '', traitBb: { atk_scale: 1.8 }, raw: { trait: { rangeGrid: [[0, 1], [0, 2]] } },
});
add('tune.underminer.bb', {
  type: 'chess', profession: 'SUPPORT', subProf: 'underminer', attackKind: 'ranged', stats: { atk: 100 },
  trait: '', traitBb: { atk: -0.2, duration: 2.5 },
});
add('tune.hunter.bb', {
  type: 'chess', profession: 'SNIPER', subProf: 'hunter', attackKind: 'ranged', stats: { atk: 100 },
  trait: '', traitBb: { value: 6, atk_scale: 1.4 },
});
add('tune.merchant.bb', {
  type: 'chess', profession: 'SPECIAL', subProf: 'merchant', attackKind: 'melee', stats: { atk: 100 },
  trait: '', traitBb: { interval: 5, cost: -2 },
});
add('tune.funnel.bb', {
  type: 'chess', profession: 'CASTER', subProf: 'funnel', attackKind: 'ranged', stats: { atk: 100 },
  trait: '', traitBb: { init_atk_scale: 0.3, delta_atk_scale: 0.2, max_atk_scale: 1.5 },
});

// kit.trait 覆盖 + 边缘形态
add('kit.rangeAoe', { type: 'chess', profession: 'CASTER', subProf: 'primcaster', attackKind: 'ranged', stats: { atk: 100 }, trait: '', traitBb: {} },
  { rangeAoe: true });
add('kit.overrides', { type: 'chess', profession: 'WARRIOR', subProf: 'fighter', attackKind: 'melee', stats: { atk: 100 }, trait: '', traitBb: {} },
  { attack: 'ranged', dmgType: 'arts', canHitFly: true, splashRadius: 2, noAttack: true, hits: 3 });
add('edge.unknownProfession', { type: 'chess', profession: 'NOPE', subProf: 'nope', stats: { atk: 50 } });
add('edge.noSub', { type: 'chess', profession: 'MEDIC', attackKind: 'heal', stats: { atk: 100 }, trait: '', traitBb: {} });
add('edge.tokenAtk0', { type: 'token', profession: 'MEDIC', attackKind: 'heal', stats: { atk: 0 }, trait: '', traitBb: {} });
add('edge.attackNone', { type: 'chess', profession: 'WARRIOR', subProf: 'phalanx', attackKind: 'none', stats: { atk: 100 }, trait: '', traitBb: {} });
add('edge.fortress', { type: 'chess', profession: 'TANK', subProf: 'fortress', attackKind: 'ranged', stats: { atk: 100 }, trait: '', traitBb: {} });
add('edge.healNoAttack', { type: 'chess', profession: 'SUPPORT', subProf: 'bard', attackKind: 'heal', stats: { atk: 100 }, trait: '', traitBb: {} });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ known: KNOWN_SUBPROFESSIONS, checks }, null, 0), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
