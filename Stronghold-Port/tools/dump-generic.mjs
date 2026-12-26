// server/sim/content/generic.js 的对拍基线：真实 data/chess.json 的全部棋子 × 通用 kit 推导。
// 用法：node tools/dump-generic.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';
import {
  genericKind, genericSkillSpec, statTalentMods, genericTalents, genericKit,
} from '../reference/app/server/sim/content/generic.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/generic.dump.json');
const dir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dir, f), 'utf8'));
const chess = read('chess.json');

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
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

const numOrNull = (v) => (typeof v === 'number' && Number.isFinite(v) ? v : null);

/** SkillSpec 的可对拍投影（回调只记有没有）。 */
const specSnap = (sp) => {
  if (!sp) return null;
  const out = { kind: sp.kind ?? null };
  out.duration = numOrNull(sp.duration);
  out.ammo = numOrNull(sp.ammo);
  out.spCost = numOrNull(sp.spCost);
  out.spType = sp.spType ?? null;
  out.activateOnDeploy = !!sp.activateOnDeploy;
  out.trigger = typeof sp.trigger === 'string' ? sp.trigger : null;
  out.mods = sp.mods ? { ...sp.mods } : null;
  if (sp.targeting) {
    const tg = {};
    if (sp.targeting.rangeGrid) tg.rangeGrid = sp.targeting.rangeGrid;
    if (sp.targeting.rangeExtend !== undefined) tg.rangeExtend = sp.targeting.rangeExtend;
    if (sp.targeting.maxTargets !== undefined) tg.maxTargets = sp.targeting.maxTargets;
    out.targeting = Object.keys(tg).length ? tg : null;
  } else out.targeting = null;
  if (sp.attack) {
    const at = {};
    for (const k of ['atkScale', 'healScale', 'hits', 'splashRadius', 'noAttack', 'dmgType']) {
      if (sp.attack[k] !== undefined) at[k] = sp.attack[k];
    }
    at.onHit = typeof sp.attack.onHit === 'function';
    at.onEachHit = typeof sp.attack.onEachHit === 'function';
    out.attack = at;
  } else out.attack = null;
  out.onStart = typeof sp.onStart === 'function';
  out.onEnd = typeof sp.onEnd === 'function';
  out.onTick = typeof sp.onTick === 'function';
  out.counter = sp.counter ? {
    scale: sp.counter.scale, stat: sp.counter.stat, type: sp.counter.type,
    around: sp.counter.around, groundOnly: sp.counter.groundOnly, cooldown: sp.counter.cooldown,
    applyElement: typeof sp.counter.applyElement === 'function',
  } : null;
  return out;
};

// ---- 全部棋子的通用 kit ----
const ids = Object.keys(chess).sort();
const perChess = {};
const kinds = {};
const talents = {};
for (const id of ids) {
  const def = S.normalizeChess(chess[id]);
  if (!def || !def.skill) continue;
  const bb = def.skill.bb ?? {};
  perChess[id] = specSnap(genericSkillSpec(def.skill, bb, def));
  kinds[id] = genericKind(def.skill, bb);
  const t = (def.talents ?? []).map((x, i) => ({ i, mods: statTalentMods(x) }));
  if (t.length) talents[id] = t;
}
add('chess', { specs: perChess, kinds, talents }, { ids: Object.keys(perChess) });

// ---- 合成用例：文本规则 ----
const bb = (o) => ({ ...o });
const sk = (o) => ({
  id: o.id ?? 'sk_test', name: '测试', skillType: o.skillType ?? 'MANUAL',
  durationType: o.durationType ?? 'NONE', duration: o.duration ?? 0,
  spCost: o.spCost ?? 10, maxCharges: o.maxCharges ?? 1,
  description: o.desc ?? '', rangeGrid: o.rangeGrid ?? null, bb: o.bb ?? {},
});
const defx = (o) => ({
  dmgType: o.dmgType ?? 'phys', profession: o.profession ?? 'WARRIOR', subProf: o.subProf ?? null,
});
const cases = [
  // 立即造成伤害的 burst
  { sk: sk({ desc: '立即对攻击范围内的所有敌人造成相当于攻击力300%的物理伤害', bb: { atk_scale: 3 }, duration: 15 }), def: defx({}) },
  // 技能结束时造成
  { sk: sk({ desc: '技能结束时对攻击范围内所有敌人造成攻击力200%的法术伤害', bb: { atk_scale: 2 }, duration: 20 }), def: defx({}) },
  // 停止攻击
  { sk: sk({ desc: '停止攻击，防御力+80%，法术抗性+30', bb: { def: 0.8, magic_resistance: 30 }, duration: 25 }), def: defx({}) },
  // 命中附带眩晕 + 元素损伤
  { sk: sk({ desc: '攻击附带凋亡损伤，每次攻击造成攻击力150%的伤害并使目标晕眩', bb: { 'attack@atk_scale': 1.5, 'attack@stun': 1.5, ep_damage_ratio: 0.2 }, duration: 10 }), def: defx({}) },
  // 反弹伤害
  { sk: sk({ desc: '受到攻击时对目标造成相当于防御力200%的物理伤害', bb: { atk_scale: 2 }, duration: 12 }), def: defx({}) },
  // 屏障
  { sk: sk({ desc: '立即获得相当于生命上限50%的屏障，屏障会在持续时间内衰减', bb: { shield_max_hp_ratio: 0.5 }, duration: 15 }), def: defx({}) },
  // 流失生命 / 恢复生命
  { sk: sk({ desc: '立即流失50%当前生命，攻击力+100%', bb: { hp_ratio: 0.5, atk: 1 }, duration: 10 }), def: defx({}) },
  // 部署费用
  { sk: sk({ desc: '立即获得10点部署费用', bb: { cost: 10 }, skillType: 'AUTO', duration: -1 }), def: defx({}) },
  // 位移（推 / 拉）
  { sk: sk({ desc: '攻击造成攻击力120%的伤害并把目标推开', bb: { 'attack@atk_scale': 1.2, force: 2 }, duration: 8 }), def: defx({ subProf: 'pusher' }) },
  { sk: sk({ desc: '攻击造成攻击力120%的伤害并把目标拖拽至面前', bb: { 'attack@atk_scale': 1.2, force: 1 }, duration: 8 }), def: defx({ subProf: 'hookmaster' }) },
  // 治疗友方（非医疗）
  { sk: sk({ desc: '攻击力+50%，每次攻击恢复一名友方单位的生命', bb: { atk: 0.5, heal_scale: 0.8 }, duration: 15 }), def: defx({}) },
  // 目标减益（光环）
  { sk: sk({ desc: '攻击范围内的敌人防御力-40%', bb: { def: -0.4 }, duration: 20 }), def: defx({}) },
  // 部署后限时被动
  { sk: sk({ desc: '部署后攻击力+65%，在14秒内持续', bb: { atk: 0.65, duration: 14 }, skillType: 'PASSIVE', duration: 0 }), def: defx({}) },
  // 弹药
  { sk: sk({ desc: '攻击力+30%，攻击变为连射', bb: { atk: 0.3, times: 3, trigger_time: 6 }, durationType: 'AMMO' }), def: defx({}) },
  // 常驻被动
  { sk: sk({ desc: '攻击力+10%', bb: { atk: 0.1 }, skillType: 'PASSIVE', spCost: 0, duration: 0 }), def: defx({}) },
];
add('cases', cases.map((c) => specSnap(genericSkillSpec(c.sk, c.sk.bb, c.def))), {
  cases: cases.map((c) => ({ sk: c.sk, def: c.def })),
});

// ---- statTalentMods / genericTalents ----
const talentCases = [
  { description: '攻击力+8%', bb: { atk: 0.08 } },
  { description: '防御力+10%', bb: { def: 0.1 } },
  { description: '攻击速度+9', bb: { attack_speed: 9 } },
  { description: '生命上限+200', bb: { max_hp: 200 } },
  { description: '攻击力+8%，防御力+10%', bb: { atk: 0.08, def: 0.1 } },
  { description: '攻击力+8%', bb: { atk: 0.1 } },
  { description: '攻击力+8%', bb: { atk: 0.08, def: 0.1 } },
  { description: '攻击时造成额外伤害', bb: { atk: 0.08 } },
  { description: '', bb: { atk: 0.08 } },
];
add('talents.stats', talentCases.map((t) => statTalentMods(t)), { talents: talentCases });
const defWithTalents = { talents: talentCases };
add('talents.kit', {
  count: genericTalents(defWithTalents).length,
  keys: genericTalents(defWithTalents).map((t) => typeof t.install),
}, { talents: talentCases });

// ---- genericKit 的形状 ----
const kitDef = S.normalizeChess(chess[ids.find((id) => chestHasSkill(id)) ?? ids[0]]) ?? null;
function chestHasSkill(id) { return !!(chess[id] && chess[id].skills); }
const kitShape = (k) => ({
  generic: !!k.generic, hasSkill: !!k.skill, talentCount: (k.talents ?? []).length,
  hasInstall: typeof k.install === 'function',
  kind: k.skill ? k.skill.kind : null,
});
add('kit.shape', {
  withDef: kitShape(genericKit(kitDef.skill.bb ?? {}, chess[ids[0]], kitDef)),
  noSkill: kitShape(genericKit({}, { skills: [] }, null)),
}, { firstId: ids[0] });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
