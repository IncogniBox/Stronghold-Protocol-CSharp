// skills.js 的对拍基线：真 SkillRuntime + 合成 Unit + 假 battle。
// 用法：node tools/dump-skills.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import { SkillRuntime } from '../reference/app/server/sim/skills.js';
import * as T from '../reference/app/server/sim/targeting.js';
import * as B from '../reference/app/server/sim/buffs.js';
import { Unit } from '../reference/app/server/sim/units.js';
import { COLS } from '../reference/app/server/sim/constants.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/skills.dump.json');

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

const checks = [];
const add = (name, v) => checks.push({ name, out: canon(v) });

// ---- 合成单位 ----
const mkUnit = (o = {}) => {
  const u = new Unit({
    id: o.id ?? 1, side: o.side ?? 'ally', kind: o.kind ?? (o.side === 'enemy' ? 'enemy' : 'op'),
    def: o.def ?? { id: 'u', name: 'U', dmgType: 'phys', rank: 'NORMAL' },
    defId: 'u', x: o.x ?? 3, y: o.y ?? 3, dir: o.dir ?? 'RIGHT', motion: o.motion,
    base: {
      maxHp: 1000, atk: 100, def: 50, res: 10, aspd: 100, bat: 1.2, blockCnt: 1, moveSpeed: 1,
      massLevel: 2, spRecovery: 1, rangeRadius: 0, tauntLevel: 0, ...(o.base || {}),
    },
  });
  u.deployed = o.deployed !== false;
  if (o.hp !== undefined) u.hp = o.hp;
  if (o.profile) u.profile = o.profile;
  if (o.tileR !== undefined) u.tileR = o.tileR;
  if (o.tileC !== undefined) u.tileC = o.tileC;
  if (o.rangeKeys) {
    u.rangeKeys = o.rangeKeys;
    u.baseRangeKeys = o.baseRangeKeys ?? o.rangeKeys;
    u.rangeKeySet = new Set(o.rangeKeys);
  }
  if (o.aggroSeq !== undefined) u.aggroSeq = o.aggroSeq;
  if (o.deploySeq !== undefined) u.deploySeq = o.deploySeq;
  u.markDirty();
  return u;
};

// ---- 假 battle ----
function makeBattle(o = {}) {
  const events = [], buffs = [], emitted = [];
  const enemies = o.enemies ?? [];
  const allies = o.allies ?? [];
  const allyTargets = new Set(o.allyTargets ?? []);
  const tileOf = (u) => u.tileR * COLS + u.tileC;
  const battle = {
    time: o.time ?? 0,
    enemies,
    allyUnits: allies,
    _hooks: o.hooks ?? {},
    _allyTargets: allyTargets,
    _ev(e) { events.push(e); },
    emit(n, c) {
      events.push(['emit', n]);
      emitted.push([n, c?.amount ?? null]);
      if (n === 'spGain' && o.spGainMul != null) c.amount *= o.spGainMul;
      if (n === 'spGain' && o.spGainAdd != null) c.amount += o.spGainAdd;
    },
    _safe(fn, label) { try { return fn(); } catch { events.push(['safeErr', label]); return undefined; } },
    addBuff(u, d) {
      buffs.push([u.id, d.key, d.mods ?? null, d.flags ?? null, d.tags ?? null]);
      u.buffs.push(B.makeBuff(d));
      u.markDirty();
      return u.buffs[u.buffs.length - 1];
    },
    removeBuff(u, key) {
      const i = u.buffs.findIndex((x) => x.key === key);
      if (i >= 0) { u.buffs.splice(i, 1); u.markDirty(); }
      buffs.push([u.id, 'rm', key]);
    },
    _refreshRange(u) { events.push(['range', u.id]); },
    after(delay, fn, opt) { events.push(['after', delay, opt?.owner?.id ?? null]); },
    enemiesInKeys(keys, attacker, profile) {
      const out = [];
      if (!keys) return out;
      const set = keys instanceof Set ? keys : new Set(keys);
      for (const e of enemies) {
        if (!e.alive || !e.deployed || e.hidden) continue;
        if (!set.has(tileOf(e))) continue;
        if (!T.canTargetEnemy(attacker, e, profile)) continue;
        out.push(e);
      }
      return out;
    },
    anyEnemyInKeys(keys) {
      if (!keys) return false;
      const set = keys instanceof Set ? keys : new Set(keys);
      return enemies.some((e) => e.alive && e.deployed && set.has(tileOf(e)));
    },
    allyTargetsInKeys(keys, attacker) {
      if (!allyTargets.size || !keys || allyTargets.has(attacker)) return [];
      const set = keys instanceof Set ? keys : new Set(keys);
      return [...allyTargets].filter((a) => a.alive && a.deployed && !a.hidden && set.has(tileOf(a)));
    },
    injuredAlliesInKeys(keys, healer, includeElement = false) {
      const out = [];
      if (!keys) return out;
      const set = keys instanceof Set ? keys : new Set(keys);
      for (const a of allies) {
        if (!a.alive || !a.deployed || a.hidden || a.kind === 'device') continue;
        if (!set.has(tileOf(a))) continue;
        if (a !== healer && a.s.flags.noHeal) continue;
        const injured = a.hp < a.s.maxHp - 1e-6;
        const elem = includeElement && (a.elem.burn + a.elem.neural + a.elem.necrosis + a.elem.apoptosis + a.elem.erosion) > 0;
        if (injured || elem) out.push(a);
      }
      out.sort((a, b) => a.hpRatio - b.hpRatio || a.deploySeq - b.deploySeq);
      return out;
    },
    blockedTargets(u, profile) { return u.blocking.filter((e) => e.alive && T.canTargetEnemy(u, e, profile)); },
    rangeChanged(u) { return !!(o.rangeChanged && o.rangeChanged.has(u.id)); },
    record() { return { events, buffs, emitted }; },
  };
  return battle;
}

const ctorSnap = (sk) => canon({
  id: sk.id, name: sk.name, kind: sk.kind, duration: sk.duration, ammo: sk.ammo,
  baseSpCost: sk.baseSpCost, initSp: sk.initSp, maxCharges: sk.maxCharges, spType: sk.spType,
  rule: sk.rule, triggerGrid: sk.triggerGrid, triggerAllies: sk.triggerAllies, triggerEnemies: sk.triggerEnemies,
  triggerHpAtMost: sk.triggerHpAtMost, healSkill: sk.healSkill, manual: sk.manual, noSkill: sk.noSkill,
  spCost: sk.spCost, spTotal: sk.spTotal, ready: sk.ready, isTimed: sk.isTimed, allyTargetsOk: sk.allyTargetsOk,
});
const stateSnap = (sk) => canon({
  sp: sk.sp, charges: sk.charges, spCost: sk.spCost, spTotal: sk.spTotal, ready: sk.ready,
  active: sk.active, timeLeft: sk.timeLeft, ammoLeft: sk.ammoLeft, ammoMax: sk.ammoMax,
  pending: sk.pending, activations: sk.activations, opReadyAt: sk.opReadyAt, nextCastAt: sk.nextCastAt,
  rule: sk.rule,
});

// ---- 1. 构造矩阵 ----
{
  const u = mkUnit();
  const def = { id: 'd', name: 'D', duration: 5, spCost: 10, initSp: 2, maxCharges: 2, spType: 'attack', skillType: 'AUTO', trigger: { rule: 'SP_FULL' } };
  add('ctor.null-spec-null-def', ctorSnap(new SkillRuntime(makeBattle(), u, null, null)));
  add('ctor.null-spec-def', ctorSnap(new SkillRuntime(makeBattle(), u, def, null)));
  add('ctor.empty-spec-def', ctorSnap(new SkillRuntime(makeBattle(), u, def, {})));
  add('ctor.duration', ctorSnap(new SkillRuntime(makeBattle(), u, def, {
    id: 's1', name: 'S1', kind: 'duration', duration: '5', spCost: '20', initSp: 1, charges: 3,
    spType: 'hurt', trigger: 'search', mods: { atkFlat: 10 },
  })));
  add('ctor.ammo', ctorSnap(new SkillRuntime(makeBattle(), u, { duration: 1 }, { kind: 'ammo', ammo: 3.7, duration: 8 })));
  add('ctor.passive', ctorSnap(new SkillRuntime(makeBattle(), u, def, { kind: 'passive', spCost: 5 })));
  add('ctor.toggle', ctorSnap(new SkillRuntime(makeBattle(), u, null, { kind: 'toggle' })));
  add('ctor.trigger-obj', ctorSnap(new SkillRuntime(makeBattle(), u, null, {
    trigger: { rule: 'custom_range_2', grid: [[0, 0], [0, 1]], allies: true, enemies: true, hpAtMost: 0.5 },
  })));
  add('ctor.always', ctorSnap(new SkillRuntime(makeBattle(), u, null, { trigger: 'always' })));
  add('ctor.manual-rule', ctorSnap(new SkillRuntime(makeBattle(), u, null, { trigger: 'manual' })));
  add('ctor.bogus-rule', ctorSnap(new SkillRuntime(makeBattle(), u, null, { trigger: 'bogus' })));
  add('ctor.heal-profile', ctorSnap(new SkillRuntime(makeBattle(), mkUnit({ profile: { dmgType: 'heal', heal: {} } }), null, {})));
  add('ctor.heal-spec', ctorSnap(new SkillRuntime(makeBattle(), u, null, { heal: true })));
  add('ctor.ally-targets', ctorSnap(new SkillRuntime(makeBattle(), u, null, { attack: {}, allyTargets: true })));
  add('ctor.ally-targets-attack', ctorSnap(new SkillRuntime(makeBattle(), u, null, { attack: {} })));
  add('ctor.ally-targets-duration', ctorSnap(new SkillRuntime(makeBattle(), u, null, { kind: 'duration' })));
  add('ctor.ally-targets-passive', ctorSnap(new SkillRuntime(makeBattle(), u, null, { kind: 'passive', attack: {} })));
}

// ---- 2. SP ----
{
  const u = mkUnit();
  const sk = new SkillRuntime(makeBattle(), u, null, { spCost: 10, initSp: 4 });
  add('sp.init', stateSnap(sk));
  sk.reset();
  add('sp.reset-init', stateSnap(sk));
  add('sp.gain-3', [sk.gainSp(3), stateSnap(sk)]);
  add('sp.gain-7-charge', [sk.gainSp(7), stateSnap(sk)]);
  add('sp.gain-25-cap', [sk.gainSp(25), stateSnap(sk)]);
  add('sp.gain-0', [sk.gainSp(0), stateSnap(sk)]);
}
{
  const u = mkUnit();
  const sk = new SkillRuntime(makeBattle(), u, null, { spCost: 10, charges: 3 });
  sk.reset();
  for (let i = 0; i < 2; i++) sk.gainSp(10);
  add('sp.multi-2', stateSnap(sk));
  sk.gainSp(10);
  add('sp.multi-3', stateSnap(sk));
  sk.gainSp(10);
  add('sp.multi-full', stateSnap(sk));
}
{
  const u = mkUnit();
  u.buffs.push(B.makeBuff({ key: 'ns', flags: { noSp: true } })); u.markDirty();
  const sk = new SkillRuntime(makeBattle(), u, null, { spCost: 10 });
  sk.reset();
  add('sp.noSp-flag', [sk.gainSp(5), stateSnap(sk)]);
  add('sp.noSp-init-ok', [sk.gainSp(5, 'init', true, true), stateSnap(sk)]);
}
{
  const u = mkUnit();
  const b = makeBattle({ hooks: { spGain: true }, spGainMul: 2 });
  const sk = new SkillRuntime(b, u, null, { spCost: 10 });
  sk.reset();
  add('sp.hook-double', [sk.gainSp(3), stateSnap(sk), b.record()]);
}
{
  const u = mkUnit();
  const b = makeBattle({ hooks: { spGain: true }, spGainAdd: -5 });
  const sk = new SkillRuntime(b, u, null, { spCost: 10 });
  sk.reset();
  add('sp.hook-zero', [sk.gainSp(3), stateSnap(sk), b.record()]);
}
{
  const u = mkUnit();
  const sk = new SkillRuntime(makeBattle(), u, null, { kind: 'duration', spCost: 10 });
  sk.reset(); sk.gainSp(10);
  sk.activate('manual');
  add('sp.active-timed-block', [sk.gainSp(5), stateSnap(sk)]);
  add('sp.spTotal-active', sk.spTotal);
}
{
  const u = mkUnit();
  const sk = new SkillRuntime(makeBattle(), u, null, { spCost: 10, initSp: 7 });
  sk.reset();
  add('sp.setSpTotal-25', [sk.setSpTotal(25), stateSnap(sk)]);
  add('sp.setSpTotal-nan', [sk.setSpTotal(NaN), stateSnap(sk)]);
}
{
  const u = mkUnit();
  const sk = new SkillRuntime(makeBattle(), u, null, { spCost: 10 });
  sk.reset(); sk.gainSp(25);
  sk.spCostMul = 2;
  add('sp.costMul-2', stateSnap(sk));
  sk.spCostMul = 0;
  add('sp.costMul-0', stateSnap(sk));
  sk.spCostMul = -1;
  add('sp.costMul-neg', [sk.spCostMul, stateSnap(sk)]);
}
{
  const u = mkUnit();
  const sk = new SkillRuntime(makeBattle(), u, null, { spCost: 0 });
  sk.reset();
  add('sp.free', stateSnap(sk));
  add('sp.free-gain', [sk.gainSp(5), stateSnap(sk)]);
}
{
  const u = mkUnit();
  const sk = new SkillRuntime(makeBattle(), u, null, { spType: 'hurt' });
  sk.reset();
  sk.onDamaged();
  add('sp.hurt', stateSnap(sk));
}
{
  const u = mkUnit();
  const sk = new SkillRuntime(makeBattle(), u, null, { spType: 'attack' });
  sk.reset();
  sk.onAttackPerformed([], false, false);
  add('sp.attack', stateSnap(sk));
}

// ---- 3. activate / end ----
{
  const u = mkUnit();
  const b = makeBattle();
  const sk = new SkillRuntime(b, u, null, { spCost: 10, initSp: 10, attack: { dmgType: 'phys' } });
  u.skill = sk;
  sk.reset();
  add('act.ready', stateSnap(sk));
  add('act.activate', [sk.activate('manual'), stateSnap(sk), canon(sk.attackOverride()), b.record()]);
  add('act.after-attack', [sk.onAttackPerformed([], true, false), stateSnap(sk), sk.attackOverride(), b.record()]);
}
{
  const u = mkUnit();
  const b = makeBattle();
  const sk = new SkillRuntime(b, u, null, { spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  add('act.instant-noattack', [sk.activate(), stateSnap(sk), b.record()]);
}
{
  const u = mkUnit();
  const b = makeBattle({ time: 2 });
  const sk = new SkillRuntime(b, u, null, { kind: 'duration', duration: 5, spCost: 10, initSp: 10, mods: { atkFlat: 7 }, flags: { taunt: true } });
  u.skill = sk;
  sk.reset();
  add('act.duration', [sk.activate(), stateSnap(sk), sk.attackOverride(), sk.targetingOverride(), b.record()]);
  sk.tick(2);
  add('act.duration-tick-2', stateSnap(sk));
  sk.tick(3);
  add('act.duration-end', [stateSnap(sk), b.record()]);
}
{
  const u = mkUnit();
  const b = makeBattle();
  const sk = new SkillRuntime(b, u, null, { kind: 'ammo', ammo: 2, duration: 5, spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  sk.activate();
  add('act.ammo-start', stateSnap(sk));
  sk.addAmmo(2);
  add('act.ammo-add', stateSnap(sk));
  sk.onAttackPerformed([], false, true);
  add('act.ammo-noammo', stateSnap(sk));
  sk.onAttackPerformed([], false, false);
  add('act.ammo-1', stateSnap(sk));
  sk.onAttackPerformed([], false, false);
  add('act.ammo-end', [stateSnap(sk), b.record()]);
}
{
  const u = mkUnit();
  const b = makeBattle();
  const sk = new SkillRuntime(b, u, null, { kind: 'toggle', spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  sk.activate();
  add('act.toggle', stateSnap(sk));
  sk.tick(100);
  add('act.toggle-tick', stateSnap(sk));
}
{
  const u = mkUnit();
  const b = makeBattle({ time: 1 });
  const sk = new SkillRuntime(b, u, null, { kind: 'passive', duration: 0 });
  u.skill = sk;
  sk.reset();
  add('act.passive', [stateSnap(sk), b.record(), u.skillAnimUntil]);
}
{
  const u = mkUnit();
  const b = makeBattle();
  const sk = new SkillRuntime(b, u, null, { kind: 'duration', duration: 0.001, spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  sk.activate();
  sk.tick(0.0005);
  add('act.min-duration', stateSnap(sk));
}
{
  const u = mkUnit();
  const b = makeBattle();
  const sk = new SkillRuntime(b, u, null, { spCost: 10, initSp: 0 });
  u.skill = sk;
  sk.reset();
  add('act.not-ready', [sk.activate(), stateSnap(sk)]);
  sk.gainSp(10);
  add('act.silence', [(() => { u.buffs.push(B.makeBuff({ key: 'si', flags: { silence: true } })); u.markDirty(); return sk.activate(); })(), stateSnap(sk)]);
}
{
  const u = mkUnit();
  const b = makeBattle();
  const sk = new SkillRuntime(b, u, null, { spCost: 10, initSp: 10, attack: {} });
  u.skill = sk;
  sk.reset();
  add('act.free', [sk.activate('manual', { free: true }), stateSnap(sk)]);
}
{
  const u = mkUnit();
  const b = makeBattle({ hooks: { skillStart: true, skillEnd: true } });
  const sk = new SkillRuntime(b, u, null, { spCost: 10, initSp: 10, attack: {} });
  u.skill = sk;
  sk.reset();
  sk.activate();
  sk.onAttackPerformed([], true);
  add('act.hooks', b.record());
}
{
  // onEnd 重新激活：end 不应再移除 mods / 发 skillEnd
  const u = mkUnit();
  const b = makeBattle({ hooks: { skillEnd: true } });
  const sk = new SkillRuntime(b, u, null, {
    kind: 'duration', duration: 1, spCost: 10, initSp: 10, mods: { atkFlat: 3 },
    onEnd: (ctx) => { if (ctx.reason === 'duration') ctx.skill.activate('manual', { free: true }); },
  });
  u.skill = sk;
  sk.reset();
  sk.activate();
  sk.tick(1.5);
  add('act.end-reactivate', [stateSnap(sk), b.record()]);
}
{
  // end 中 passive 只有 death 能结束
  const u = mkUnit();
  const b = makeBattle();
  const sk = new SkillRuntime(b, u, null, { kind: 'passive' });
  u.skill = sk;
  sk.reset();
  sk.end('manual');
  add('act.passive-end-manual', stateSnap(sk));
  sk.end('death');
  add('act.passive-end-death', stateSnap(sk));
}

// ---- 4. tick 规则 ----
{
  const u = mkUnit({ id: 1, x: 3, y: 3, rangeKeys: [3 * COLS + 5] });
  const e = mkUnit({ id: 10, side: 'enemy', x: 5, y: 3 });
  const b = makeBattle({ enemies: [e] });
  const sk = new SkillRuntime(b, u, null, { spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  sk.tick(0.1);
  add('tick.default-about-attack', [sk.onAboutToAttack(), stateSnap(sk), b.record()]);
}
{
  const u = mkUnit({ id: 1, x: 3, y: 3, rangeKeys: [3 * COLS + 5] });
  const e = mkUnit({ id: 10, side: 'enemy', x: 5, y: 3 });
  const b = makeBattle({ enemies: [e] });
  const sk = new SkillRuntime(b, u, null, { trigger: 'SP_FULL', spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  sk.tick(0.1);
  add('tick.sp-full', [stateSnap(sk), b.record()]);
}
{
  const u = mkUnit({ id: 1, x: 3, y: 3, rangeKeys: [3 * COLS + 5] });
  const e = mkUnit({ id: 10, side: 'enemy', x: 5, y: 3 });
  const b = makeBattle({ enemies: [e] });
  const sk = new SkillRuntime(b, u, null, { trigger: 'SEARCH', spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  sk.tick(0.1);
  add('tick.search', [stateSnap(sk), b.record()]);
}
{
  const u = mkUnit({ id: 1, x: 3, y: 3 });
  const e = mkUnit({ id: 10, side: 'enemy', x: 5, y: 3, flags: { untargetable: true } });
  // 不可选中也能满足 SKILL_RANGE（anyEnemyInKeys）
  e.buffs.push(B.makeBuff({ key: 'u', flags: { untargetable: true } })); e.markDirty();
  const b = makeBattle({ enemies: [e] });
  const sk = new SkillRuntime(b, u, null, { trigger: { rule: 'SKILL_RANGE', grid: [[0, 0], [0, 1], [0, 2]] }, spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  sk.tick(0.1);
  add('tick.skill-range', [stateSnap(sk), b.record()]);
}
{
  const u = mkUnit({ id: 1, x: 3, y: 3 });
  const e = mkUnit({ id: 10, side: 'enemy', x: 5, y: 3 });
  const b = makeBattle({ enemies: [e] });
  const sk = new SkillRuntime(b, u, null, { trigger: { rule: 'CUSTOM_RANGE', grid: [[0, 0], [0, 1], [0, 2]] }, spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  sk.tick(0.1);
  add('tick.custom-range', [stateSnap(sk), b.record()]);
}
{
  const u = mkUnit({ id: 1, x: 3, y: 3 });
  const e = mkUnit({ id: 10, side: 'enemy', x: 8, y: 3 });
  const b = makeBattle({ enemies: [e] });
  const sk = new SkillRuntime(b, u, null, { trigger: 'GDGLOW_SKILL_2', spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  sk.tick(0.1);
  add('tick.gdglow', [stateSnap(sk), b.record()]);
}
{
  const u = mkUnit({ id: 1, x: 3, y: 3, base: { rangeRadius: 1 }, rangeKeys: [3 * COLS + 5] });
  u.buffs.push(B.makeBuff({ key: 're', mods: { rangeExtend: 1 }, persist: true, duration: Infinity }));
  u.markDirty();
  const e = mkUnit({ id: 10, side: 'enemy', x: 6, y: 3 });
  const b = makeBattle({ enemies: [e] });
  const sk = new SkillRuntime(b, u, null, { trigger: { rule: 'ACTIVE_RANGE', grid: [[0, 0], [0, 1], [0, 2]] }, spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  sk.tick(0.1);
  add('tick.active-range', [stateSnap(sk), b.record()]);
}
{
  const u = mkUnit({ id: 1, x: 3, y: 3, rangeKeys: [3 * COLS + 3] });
  const a = mkUnit({ id: 20, x: 3, y: 3, hp: 400, deploySeq: 1 });
  const b = makeBattle({ allies: [a] });
  const sk = new SkillRuntime(b, u, null, { trigger: { rule: 'SKILL_RANGE', grid: [[0, 0]] , allies: true }, spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  sk.tick(0.1);
  add('tick.trigger-allies', [stateSnap(sk), b.record()]);
}
{
  const u = mkUnit({ id: 1, x: 3, y: 3 });
  const e = mkUnit({ id: 10, side: 'enemy', x: 5, y: 3 });
  u.blocking.push(e); e.blockedBy = u;
  const b = makeBattle({ enemies: [e] });
  const sk = new SkillRuntime(b, u, null, { spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  add('tick.blocked', [sk.onAboutToAttack(), stateSnap(sk), b.record()]);
}
{
  const u = mkUnit({ id: 1, x: 3, y: 3, profile: { noAttack: true }, rangeKeys: [3 * COLS + 3] });
  const e = mkUnit({ id: 10, side: 'enemy', x: 3, y: 3 });
  const b = makeBattle({ enemies: [e] });
  const sk = new SkillRuntime(b, u, null, { spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  sk.tick(0.1);
  add('tick.noAttack-default', [stateSnap(sk), b.record()]);
}
{
  const u = mkUnit({ id: 1, x: 3, y: 3, rangeKeys: [3 * COLS + 3] });
  const a = mkUnit({ id: 20, x: 3, y: 3, hp: 500, deploySeq: 1 });
  const b = makeBattle({ allies: [a] });
  const sk = new SkillRuntime(b, u, null, { spCost: 10, initSp: 10, trigger: { allies: true }, attack: {} });
  u.skill = sk;
  sk.reset();
  add('tick.ally-hp-at-most', [sk.onAboutToAttack(), stateSnap(sk), b.record()]);
  a.hp = 1000;
  sk.pending = true;
  b.time = 0.05;
  add('tick.ally-withdrawn', [(() => { sk.tick(0.1); return stateSnap(sk); })(), b.record()]);
}
{
  const u = mkUnit({ id: 1, x: 3, y: 3, rangeKeys: [3 * COLS + 5] });
  const e = mkUnit({ id: 10, side: 'enemy', x: 5, y: 3 });
  const b = makeBattle({ enemies: [e] });
  const sk = new SkillRuntime(b, u, null, { spCost: 10, initSp: 10, attack: {} });
  u.skill = sk;
  sk.reset();
  add('tick.op-cooling-first', [sk.onAboutToAttack(), stateSnap(sk)]);
  sk.pending = false;
  b.time = 1;
  add('tick.op-cooling-second', [sk.onAboutToAttack(), stateSnap(sk)]);
}
{
  const u = mkUnit({ id: 1, x: 3, y: 3, rangeKeys: [3 * COLS + 3] });
  const e = mkUnit({ id: 10, side: 'enemy', x: 3, y: 3 });
  const b = makeBattle({ enemies: [e] });
  const sk = new SkillRuntime(b, u, null, { trigger: 'TAKE_DAMAGE', spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  sk.onDamaged();
  add('tick.take-damage', [stateSnap(sk), b.record()]);
}

// ---- 5. 内容触发范围 ----
{
  const u = mkUnit({ id: 1, x: 3, y: 3, profile: { noAttack: true } });
  const e = mkUnit({ id: 10, side: 'enemy', x: 8, y: 8 });
  const b = makeBattle({ enemies: [e] });
  const sk = new SkillRuntime(b, u, null, { spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  sk.addTriggerRange(() => [[8 * COLS + 8]]);
  sk.tick(0.1);
  add('range.extra-keys', [stateSnap(sk), b.record()]);
}
{
  const u = mkUnit({ id: 1, x: 3, y: 3 });
  const e = mkUnit({ id: 10, side: 'enemy', x: 8, y: 8 });
  const b = makeBattle({ enemies: [e] });
  const sk = new SkillRuntime(b, u, null, { spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  sk.addTriggerRange(() => [[8 * COLS + 8]], { attackOnly: true });
  sk.tick(0.1);
  add('range.attack-only-tick', stateSnap(sk));
  add('range.attack-only-about', [sk.onAboutToAttack(), stateSnap(sk)]);
}
{
  const u = mkUnit({ id: 1, x: 3, y: 3, profile: { noAttack: true } });
  const ally = mkUnit({ id: 30, x: 8, y: 3, rangeKeys: [3 * COLS + 8] });
  const e = mkUnit({ id: 10, side: 'enemy', x: 8, y: 3 });
  const b = makeBattle({ enemies: [e] });
  const sk = new SkillRuntime(b, u, null, { spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  sk.addTriggerRange(() => [ally]);
  sk.tick(0.1);
  add('range.ally-unit', [stateSnap(sk), b.record()]);
}
{
  const u = mkUnit({ id: 1, x: 3, y: 3, profile: { noAttack: true } });
  const e = mkUnit({ id: 10, side: 'enemy', x: 8, y: 8 });
  const b = makeBattle({ enemies: [e] });
  const sk = new SkillRuntime(b, u, null, { spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  const off = sk.addTriggerRange(() => [{ keys: [8 * COLS + 8], profile: { canHitFly: true } }]);
  sk.tick(0.1);
  add('range.entry-profile', [stateSnap(sk), b.record()]);
  off();
  add('range.unregister', sk.triggerRanges.length);
  sk.tick(0.1);
  add('range.after-unregister', stateSnap(sk));
}
{
  // 登记的友方目标开技能
  const u = mkUnit({ id: 1, x: 3, y: 3, rangeKeys: [3 * COLS + 5] });
  const dev = mkUnit({ id: 40, x: 5, y: 3 });
  const b = makeBattle({ allyTargets: [dev] });
  const sk = new SkillRuntime(b, u, null, { spCost: 10, initSp: 10, attack: {} });
  u.skill = sk;
  sk.reset();
  add('target.ally-device', [sk.onAboutToAttack(), stateSnap(sk), b.record()]);
  add('target.allyTargetsOk', sk.allyTargetsOk);
}

// ---- 6. setTrigger / 辅助 ----
{
  const u = mkUnit({ id: 1, x: 3, y: 3, rangeKeys: [3 * COLS + 5] });
  const e = mkUnit({ id: 10, side: 'enemy', x: 5, y: 3 });
  const b = makeBattle({ enemies: [e] });
  const sk = new SkillRuntime(b, u, null, { spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  sk.setTrigger('search');
  add('misc.setTrigger', [sk.rule, sk.triggerGrid]);
  sk.tick(0.1);
  add('misc.setTrigger-tick', [stateSnap(sk), b.record()]);
}
{
  const u = mkUnit({ id: 1, x: 3, y: 3 });
  const b = makeBattle();
  const sk = new SkillRuntime(b, u, null, { spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  sk.addCharge(5);
  add('misc.addCharge', stateSnap(sk));
  sk.addAmmo(3);
  add('misc.addAmmo-inactive', stateSnap(sk));
  sk.extend(5);
  add('misc.extend-inactive', stateSnap(sk));
  sk.stop();
  add('misc.stop', [stateSnap(sk), b.record()]);
}
{
  const u = mkUnit({ id: 1, x: 3, y: 3, hp: 500 });
  const b = makeBattle({ time: 2 });
  const sk = new SkillRuntime(b, u, null, { kind: 'duration', duration: 5, spCost: 10, initSp: 10 });
  u.skill = sk;
  sk.reset();
  sk.activate();
  sk.extend(3);
  add('misc.extend-active', stateSnap(sk));
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 0), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
