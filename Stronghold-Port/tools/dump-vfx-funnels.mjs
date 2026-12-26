// tools/dump-vfx-funnels.mjs
//
// public/js/render/vfx/funnels.js 的基线：投射物命中分组、浮游单元计划的每个字段、预载键、攻击前浮几枚；
// 外加它依赖的 skills.mountPointType / eventNum 与 skillfx.castPhase。
// 用法：node tools/dump-vfx-funnels.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vxffunnels.dump.json');

const F = await import('../reference/app/public/js/render/vfx/funnels.js');
const S = await import('../reference/app/public/js/render/vfx/skills.js');
const X = await import('../reference/app/public/js/render/vfx/skillfx.js');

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
  if (v instanceof Set) return canon({ __set: [...v] });
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

// ---- skills.js / skillfx.js 的小公共部分 ----
const MOUNTS = ['FOOT', 'HIT', 'MUZZLE', 'HEAD', 'UI', 'SPECIAL_0', 'SPECIAL_1', 'GROUND', 'SPECIAL_2', 'SPECIAL_3',
  'SPECIAL_4', 'SPECIAL_23', 'SPECIAL_24', 'SPECIAL_03', 'special_1', '', null];
add('vxff.mounts', { mounts: MOUNTS.map((m) => S.mountPointType(m)) }, { mounts: MOUNTS });

const EVENTS = ['ON_ATTACHED', 'ON_CAST_START', 'ON_SPELL_ON', 'ON_OVERLOAD', 'UNKNOWN', null, 2, 7, 3.5];
add('vxff.events', { events: EVENTS.map((e) => S.eventNum(e)) }, { events: EVENTS });

const PHASES = [
  { startEvent: 'ON_CAST_START' }, { startEvent: 'ON_SPELL_ON' }, { startEvent: 0 }, { startEvent: 'ON_ATTACHED' },
  { startEvent: null, event: 'ON_ABILITY_START' }, { event: 'ON_CAST_START' }, {}, { startEvent: 99 },
];
add('vxff.phases', { phases: PHASES.map((e) => X.castPhase(e)) }, { phases: PHASES });

// ---- funnels.js ----
const IDX = {
  prefabs: { idleA: { follow: 1 }, idleB: { follow: 2 }, idleC: {}, idleBad: { follow: '1' } },
  projectiles: {
    p1: {
      main: 'Main_FX', onHit: ['hit_a', null, 'Hit_B'],
      behaviours: [
        { class: 'SequenceEffectBehaviour', fields: {
          _effectGroups: [{ effectsWhenHit: ['g1', 'g2'] }, { effectsWhenHit: [] }, { effectsWhenHit: ['g3', null] }],
          _enableOverloadEffect: true, _overloadGroups: [{ effectsWhenHit: ['og1'] }],
        } },
        { class: 'AttachToTarget', fields: { _delayAfterReached: true, _delayTime: 0.5 } },
      ],
      effects: ['pe1'],
    },
    p2: {
      main: 'm2', movement: true, effects: ['pe2'],
      behaviours: [
        { class: 'AdvancedMovement', fields: { _useDynamicSpeed: true, _speed: 2, _deltaSpeedPerSec: 3, _finalSpeed: 6, _awayFromSourceAsDirection: true } },
        { class: 'HoveringInPlaceMovement', fields: { _radius: 1.5, _speed: 0.4 } },
        { class: 'XMovementSwitchController', fields: { _randomOffsetMax: [0.75, 0.2], _traceTargetBuff: { overrideEffectKey: 'Trace_FX' } } },
      ],
    },
    p2_attach: {
      onHit: ['att_hit'],
      behaviours: [
        { class: 'AttachToTarget', fields: { _delayAfterReached: false } },
        { class: 'Other', fields: { _actionController: { _extraBuffsInTheEnd: [{ overrideEffectKey: 'Latch_FX' }] } } },
      ],
      effects: ['att_pe'],
    },
    body: { main: 'Body', effects: ['body_pe'] },
    'p3_attach': { onHit: ['x'] },
  },
  units: {
    u1: {
      modes: [
        { name: 'S2', attack: { class: 'MultiFunnelsNormalAttack', projectileKey: 'Body', abilities: [
          { node: 'a1', mount: 'SPECIAL_1', projectileKey: 'p1', emitters: [{ class: 'FunnelEffectEmitter',
            idleEffect: ['IdleA'], useIdleBackEffect: true, idleBackEffect: ['idleC'], useOverloadEffect: true,
            overloadIdleEffect: ['OgIdle'], appearEffect: ['Ap'], disappearEffect: ['Dis'] }] },
          { node: 'a2', mount: 'SPECIAL_2', projectileKey: 'nope' },
        ] } },
        { name: 'S3', attack: { class: 'NormalAttack', abilities: [] } },
      ],
      abilities: [
        { name: 'shot', class: 'MultiFunnelNormalAttack', node: 'g1', modes: [], mount: 'SPECIAL_0', projectileKey: 'P3',
          abilities: [{ class: 'MultiFunnelNormalAttack', mount: 'SPECIAL_1', projectileKey: 'p2' }],
          uses: [
            { list: 'cast', keys: ['Cast_A', null], startEvent: 'ON_CAST_START' },
            { list: 'cast', keys: ['cast_b'], oneshot: false },
            { list: 'other', keys: ['skip'] },
          ] },
        { name: 'idle', kind: 'general', when: 'passive', class: 'PassiveBuffAbility', node: 'IdleNode', modes: ['S2'],
          uses: [{ on: 'owner', role: 'loop', keys: ['idleA', 'idleBad', 'idleA'] }] },
        { name: 'dis', kind: 'general', when: 'passive', class: 'Whitw2Skill3FunnelRangedAttack', node: 'dn', modes: ['S3'],
          projectiles: ['p2', 'p2_attach', 'p3_attach', 'missing'],
          uses: [{ on: 'owner', role: 'loop', keys: ['start_fx'], life: { type: 'LIMITED', time: 2.5 } },
            { on: 'owner', role: 'start', keys: ['start2'] }, { on: 'enemy', role: 'loop', keys: ['skip2'] }] },
      ],
      skills: {
        s1: { abilities: [{ class: 'MultiFunnelNormalAttack', mount: 'SPECIAL_2', projectileKey: 'p1' }] },
        s2: { abilities: [{ class: 'NormalAttack', projectileKey: 'p1' }] },
        s3: { abilities: [{ class: 'MultiFunnelNormalAttack', mount: 'HEAD', projectileKey: 'missing' }] },
      },
    },
    u2: { modes: [], abilities: [{ name: 'shot2', class: 'MultiFunnelNormalAttack', abilities: [{ class: 'MultiFunnelNormalAttack', projectileKey: 'body' }] }] },
    u3: { abilities: [{ name: 'dis2', class: 'FunnelRangedAttack', projectiles: ['q'] }] },
    u4: { modes: [{ name: 'Default', attack: { class: 'NormalAttack' } }], abilities: [] },
  },
};
const planOut = (p) => p && ({ ...p, idleNodes: [...p.idleNodes] });
const UNIT_KEYS = ['u1', 'u2', 'u3', 'u4', 'nope', null];
add('vxff.plan', {
  plans: UNIT_KEYS.map((k) => planOut(F.funnelPlan(IDX, k))),
}, { idx: IDX, unitKeys: UNIT_KEYS });

const PROJ_CASES = ['p1', 'p2', 'body', 'missing', 'p2_attach', 'p3_attach'];
add('vxff.hits', { hits: PROJ_CASES.map((k) => (k === 'missing' ? F.projectileHits(undefined) : F.projectileHits(IDX.projectiles[k]))) }, { projs: IDX.projectiles, keys: PROJ_CASES });

{
  const plans = UNIT_KEYS.map((k) => F.funnelPlan(IDX, k));
  add('vxff.keys', {
    keys: plans.map((p) => (p ? F.planKeys(p, IDX.projectiles) : null)),
  }, { idx: IDX, unitKeys: UNIT_KEYS });
}

const SKILLS = [
  { desc: '被动效果：浮游单元+1' },
  { desc: '被动效果: 浮游单元 + 3' },
  { desc: '主动效果：浮游单元+2' },
  { desc: '' }, { desc: null }, null,
];
const COUNTS = [0, 1, 2, 3, 5, 2.9, -1];
add('vxff.count', { counts: SKILLS.map((s) => COUNTS.map((n) => F.initialCount(s, n))) }, { skills: SKILLS, counts: COUNTS });

// ---- skills.js：emptyPlan / planKeys ----
const EMPTY_CASES = [{ unitKey: 'u1', skillId: 'sk1' }, { unitKey: null, skillId: null }, { unitKey: 'u2', skillId: 'CHARGED' }];
add('vxff.emptyplan', { plans: EMPTY_CASES.map((c) => S.emptyPlan(c.unitKey, c.skillId)) }, { cases: EMPTY_CASES });

const PLAN = {
  start: [{ key: 's1', slots: ['s1a', null, 's1b'] }, { key: 's2' }, { key: 's1', slots: ['s1a'] }],
  loop: [{ key: 'l1', slots: [''] }, { slots: ['l2'] }],
  end: [], ready: [{ key: 'r1' }], range: [{ key: 'r2' }], trigger: [{ key: 't1' }], targets: [{ key: 'tg1' }],
  attacks: [
    { cast: [{ key: 'ac1' }], range: [{ key: 'ar1', slots: ['ars'] }], aim: [{ key: 'aa1' }], hit: [[{ key: 'h1' }], [{ key: 'h2', slots: ['h2s'] }]] },
    { cast: [], range: [], aim: null, hit: [] },
  ],
  each: { cast: [{ key: 'ec1' }], hit: [[{ key: 'eh1' }], []] },
  pulse: [{ key: 'pu1' }], cond: [{ key: 'co1' }, { key: 's1' }],
};
const PLAN_CASES = [S.emptyPlan('u1', 'sk1'), PLAN, { start: [], each: null, attacks: null }, null];
add('vxff.plankeys', { keys: PLAN_CASES.map((p) => S.planKeys(p)) }, { plans: PLAN_CASES });

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'checks', checks.length);
