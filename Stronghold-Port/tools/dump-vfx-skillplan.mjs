// tools/dump-vfx-skillplan.mjs
//
// public/js/render/vfx/skills.js 的计划切片：hitGroups / hitOptsOf / mountPointName / anchorOf / kindOf / dirFamilies /
// skillPlan / attachUses / shotOf / planUses / attackFx / lifeOf / skillProjectile / targetsOf / buffDuration /
// enemySkillsOf / planFor / slotKey / chargeFromIndex / chargeSource / chargePlan / chargeStep / chargeKeys / targetBound。
// 用法：node tools/dump-vfx-skillplan.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxskillplan.dump.json');

const S = await import('../reference/app/public/js/render/vfx/skills.js');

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
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

// ---- 合成 index ------------------------------------------------------------------------------------------------------
const PREFABS = {
  p_loop: { looping: true, spawn: 3, follow: 5 },
  p_once: { looping: false, spawn: 1, follow: 2 },
  p_range: { looping: false, spawn: 7 },
  p_hit: {},
  p_start: { looping: true },
  p_end: {},
  p_ready: { looping: true },
  p_attack_hit: {},
  p_attack_range: { spawn: 2 },
  p_aim: {},
  p_tick: { looping: true },
  p_fam: {},
  p_fam_up: {},
  p_fam_down: {},
  p_mode: {},
  p_other: {},
  p_attach: {},
  p_sub: {},
  p_deep: {},
  p_combat: {},
  p_range_x: {},
  p_second: {},
  p_no_loop: { looping: false },
  buff_stun: {},
  p_bf_back: {},
  p_bf_front: {},
  p_bf_left: {},
  yu_skill3_range_01_source: {},
  yu_skill3_annex_01: {},
  yu_skill3_annex_02: {},
  bubble_skill_02_hit: {},
  ghost2_skill_01_hit: {},
};

const USES_PLAN = [
  { role: 'start', keys: ['p_start'], from: '_beginEffect' },
  { role: 'loop', keys: ['p_loop', 'p_once'], from: '_effects' },
  { role: 'start', keys: ['p_loop'], from: '_a', ability: 'ActiveBuffAbility', endEvent: 'ON_CAST_END' },
  { role: 'loop', keys: ['p_loop'], from: '_b', ability: 'ActiveBuffAbility' },
  { role: 'range', keys: ['p_range'], from: '_c', ability: 'PassiveAuraAbility' },
  { role: 'range', keys: ['p_range'], from: '_d', ability: 'ChannelingAttack' },
  { role: 'end', keys: ['p_end'], from: '_e' },
  { role: 'ready', keys: ['p_ready'], from: '_f' },
  { role: 'hit', keys: ['p_attack_hit'], from: 'X._hitGroups', ability: 'RangedAttack', node: 'Attack', group: 0, groups: 2 },
  { role: 'hit', keys: ['p_attack_hit'], from: 'X._hitGroups', ability: 'RangedAttack', node: 'Attack', group: 1, groups: 2 },
  { role: 'hit', keys: ['p_attack_hit'], from: 'MultiHitUberEffectEmitter._hitEffects', ability: 'RangedAttack', node: 'Attack' },
  { role: 'hit', keys: ['p_aim'], from: '_g', ability: 'RangedAttack', node: 'Attack', list: 'castTarget' },
  { role: 'start', keys: ['p_once'], from: '_h', ability: 'RangedAttack', node: 'Attack' },
  { role: 'range', keys: ['p_attack_range'], from: '_i', ability: 'RangedAttack', node: 'Attack' },
  { role: 'hit', keys: ['p_hit'], from: 'ChannelingEffectFooEmitter.x', ability: 'ChannelingAttack' },
  { role: 'hit', keys: ['p_hit'], from: '_j', ability: 'SomeBuffAbility' },
  { role: 'hit', keys: ['p_hit'], from: '_k', event: 'ON_OUTPUT_DAMAGE' },
  { role: 'trigger', keys: ['p_once'], from: '_l', event: 'ON_TAKE_DAMAGE' },
  { role: 'loop', keys: ['p_loop'], from: '_m', event: 'ON_BUFF_FINISH' },
  { role: 'start', keys: ['p_once'], from: '_n', event: 'ON_BUFF_FINISH', on: 'targets' },
  { role: 'loop', keys: ['p_loop'], from: '_o', event: 'ON_BUFF_TRIGGER', buff: 'billro_s_1[eff_cond]' },
  { role: 'hit', keys: ['p_tick'], from: '_p', event: 'ON_BUFF_TRIGGER', action: 'Damage' },
  { role: 'hit', keys: ['p_tick'], from: '_q', event: 'ON_APPLYING_MODIFIER' },
  { role: 'loop', keys: ['p_loop'], from: '_r', on: 'targets' },
  { role: 'cast', keys: ['p_once'], from: '_s', event: 'ON_ABILITY_START' },
  { role: 'other', keys: ['p_once'], from: '_t' },
  { role: 'start', keys: ['p_missing'], from: '_u' },
  { role: 'start', keys: ['p_once'], from: '_v._lineEffectKey' },
  { role: 'start', keys: ['p_once'], from: '_w._tileEffectKey' },
  { role: 'start', keys: ['p_once'], from: '_x', action: 'CreateBuffToToken' },
  { role: 'start', keys: ['p_once'], from: 'AppearSkill._overrideStartEffect' },
  { role: 'start', keys: ['p_loop'], from: '_y', by: 'name' },
  { role: 'start', keys: ['p_once'], from: 'H1', node: 'N1' },
  { role: 'start', keys: ['p_once'], from: 'H1._hookEffectAfterFirstAttack', node: 'N1' },
  { role: 'start', keys: ['p_once'], from: '_z', event: 4 },
  { role: 'start', keys: ['p_fam'], from: 'F', event: 'ON_BUFF_START' },
  { role: 'start', keys: ['p_fam_up'], from: 'F', event: 'ON_BUFF_START' },
  { role: 'start', keys: ['p_fam_down'], from: 'F', event: 'ON_BUFF_START' },
  { role: 'loop', keys: ['p_mode'], from: '_mode', mode: 'S2' },
];

const MODE_ATTACH = {
  node: 'M1',
  attach: [
    { effects: ['p_range_x'] },
    { effects: ['p_loop'], onlyAttachOnDummy: 1 },
    { effects: ['p_attach'], onlyAttachOnDummy: true },
    { effects: ['MISSING_ATTACH'] },
    { effects: ['p_once', 'p_second'] },
  ],
  abilities: [{ node: 'Sub', attach: [{ effects: ['p_sub'] }], abilities: [{ node: 'Sub2', attach: [{ effects: ['p_deep'] }] }] }],
};

const IDX = {
  prefabs: PREFABS,
  projectiles: {
    proj_a: { onHit: ['x'] }, proj_b: {}, proj_c: {},
    proj_p: { onReached: [], onHit: ['HIT_X', null] },
    proj_r: { onReached: ['REACH_A'], onHit: ['hit_b'] },
    proj_part: { toTargetOnStart: ['PART_A'] },
    projectile_enemy_actoxi: { onReached: ['enemy_actoxi_idle'] },
  },
  generic: { status: { s1: 'BUFF_STUN', s2: null } },
  skills: { sk_global: { uses: [{ role: 'start', keys: ['p_once'], from: '_beginEffect' }] } },
  units: {
    op1: {
      kind: 'operator',
      skills: {
        sk_plan: {
          mode: 1,
          rootClass: 'CastSkill',
          projectiles: ['PROJ_A', 'proj_b', 'proj_missing', 'proj_c'],
          abilities: [
            { node: 'Attack', class: 'RangedAttack', projectileKey: 'proj_a' },
            { node: 'Heal', class: 'HealAttack', projectileKey: 'proj_none' },
            { node: 'Plain', class: 'RangedAttack' },
          ],
          uses: USES_PLAN,
        },
        sk_tag: {
          rootClass: 'SequenceSkill',
          rootAbility: 'AbilitySequenceGroup',
          uses: [
            { role: 'start', keys: ['p_once'], from: 'T1', ability: 'MeleeAttack', node: 'FinalAttack' },
            { role: 'end', keys: ['p_end'], from: 'T2', ability: 'MeleeAttack', node: 'NormalAttack' },
            { role: 'start', keys: ['p_once'], from: 'T3', ability: 'MeleeAttack', node: 'Other' },
          ],
        },
        sk_instant: {
          rootClass: 'ReplacementSkillX',
          uses: [{ role: 'start', keys: ['p_once'], from: 'I1', ability: 'MeleeAttack', node: 'FinalAttack' }],
        },
        sk_heal: {
          uses: [{ role: 'start', keys: ['p_once'], from: 'H1', ability: 'HealAttack', node: 'Heal' }],
        },
        sk_each: {
          uses: [{ role: 'hit', keys: ['p_hit'], from: 'X._activeBuffs' }],
        },
        sk_targets: {
          uses: [
            { role: 'loop', keys: ['buff_stun'], from: 'RangedAttack._activeBuffs', on: 'targets' },
            { role: 'loop', keys: ['buff_stun'], from: 'AuraAbility._activeBuffs', on: 'targets' },
            { role: 'loop', keys: ['p_other'], from: 'Zone._activeBuffs', on: 'targets' },
          ],
        },
        sk_passive: { rootClass: 'PassiveSkill', uses: [] },
        skchr_yu_3: {
          uses: [
            { role: 'start', keys: ['yu_skill3_range_01_source'], from: '_beginEffect' },
            { role: 'start', keys: ['yu_skill3_annex_01'], from: 'Y1' },
            { role: 'trigger', keys: ['yu_skill3_annex_02'], from: 'Y2' },
          ],
        },
        skchr_bubble_2: {
          uses: [
            { role: 'start', keys: ['bubble_skill_02_hit'], from: '_beginEffect' },
            { role: 'hit', keys: ['p_hit'], from: 'SomeAttack._activeBuffs' },
          ],
        },
        skchr_ghost2_1: {
          uses: [{ role: 'start', keys: ['ghost2_skill_01_hit'], from: '_beginEffect' }],
        },
      },
      talents: {
        tal_aura: {
          uses: [
            { on: 'targets', role: 'loop', keys: ['p_loop'] },
            { on: 'targets', role: 'loop', keys: ['p_no_loop'] },
            { on: 'targets', role: 'start', keys: ['p_once'] },
            { on: 'owner', role: 'loop', keys: ['p_tick'] },
            { on: 'targets', keys: ['P_OTHER'] },
          ],
        },
        tal_mode: { uses: [{ role: 'loop', keys: ['p_loop'] }, { role: 'start', keys: ['p_once'] }, { role: 'loop', keys: ['missing'] }] },
      },
      modes: [
        { name: 'Default', attack: { node: 'M0', attach: [{ effects: ['p_attach_dummy'] }] } },
        {
          name: 'S2',
          attack: MODE_ATTACH,
          combat: { node: 'M1c', attach: [{ effects: ['p_combat'] }] },
        },
      ],
    },
    enemy1: {
      kind: 'enemy',
      skills: {
        sk_enemy_0: { uses: [{ role: 'loop', keys: ['p_loop'], from: '_effects' }] },
        sk_enemy_1: { uses: [] },
      },
    },
    enemy_1234_dsubrl: {
      kind: 'enemy',
      talents: { AOE: { uses: [{ on: 'targets', role: 'loop', keys: ['p_loop'] }, { on: 'targets', role: 'start', keys: ['p_once'] }] } },
    },
    enemy_10116_ymgtop: {
      kind: 'enemy',
      talents: { RotateEffect: { uses: [{ role: 'loop', keys: ['p_loop'] }, { role: 'start', keys: ['p_once'] }] } },
    },
  },
};

// 充能单元的键
const chargeKeys = [];
const addPrefab = (k, v) => { IDX.prefabs[k] = v ?? {}; chargeKeys.push(k); };
for (const n of ['02', '03', '04', '05']) addPrefab('indigo_attack_charge_' + n, { looping: true, follow: 5 });
addPrefab('indigo_attack_charge_01_start', { spawn: 5 });
for (const n of ['', '_2', '_3', '_4']) {
  addPrefab('ebnhlz_attack_charge_orange' + n, { looping: true, follow: 5 });
  addPrefab('ebnhlz_attack_buff_orange' + n, { looping: true, follow: 5 });
  addPrefab('ebnhlz_attack_start_02_orange' + n, {});
}
for (const n of ['', '_2', '_3', '_4', '_5']) {
  addPrefab('ebnhlz_attack_charge_red' + n, { looping: true, follow: 6 });
  addPrefab('ebnhlz_attack_buff_red' + n, { looping: true, follow: 6 });
  addPrefab('ebnhlz_attack_start_02_red' + n, {});
}
for (const n of ['', '_2', '_3', '_4', '_5']) {
  addPrefab('veen_telent_01_rank_01' + n, { looping: true, follow: 5 });
  addPrefab('veen_telent_01_rank_01_change' + n, {});
}
for (const n of ['', '_2', '_3', '_4']) {
  addPrefab('veen_telent_01_rank_02' + n, { looping: true, follow: 6 });
  addPrefab('veen_telent_01_rank_02_change' + n, {});
}
// chargeFromIndex 的键
addPrefab('c_loop_1', { looping: true });
addPrefab('c_loop_2', { looping: false });
addPrefab('c_cast_1', {});
addPrefab('c_cast_2', {});
addPrefab('e_loop_1', { looping: true });
addPrefab('e_cast_1', {});
addPrefab('s3_loop', { looping: true });
addPrefab('s3_cast', {});
addPrefab('m_loop_1', { looping: true });
addPrefab('m_cast_1', {});
addPrefab('g_spell', { looping: true, follow: 12 });

const GROUPS = [
  {
    abilities: [
      {
        modes: ['Default', 'S1'], mountPointForProjectiles: [5, 6], maxChargeTimes: 2, mergeSize: 4,
        emitters: [
          {
            isExEffectEmitter: false,
            chargeEffectGroups: [[{ effects: ['c_loop_1'], startEvent: 4 }], [{ effects: ['c_loop_2'], startEvent: 'ON_SPELL_ON' }]],
            chargeCastGroups: [[{ effects: ['c_cast_1'], startEvent: 2 }], [{ effects: ['c_cast_2'] }]],
            mergedChargeEffectGroups: [[{ effects: ['m_loop_1'], startEvent: 4 }]],
            mergedChargeCastGroups: [[{ effects: ['m_cast_1'], startEvent: 2 }]],
            exMounts: [10],
          },
          {
            isExEffectEmitter: true,
            chargeEffectGroups: [[{ effects: ['e_loop_1'], startEvent: 4 }]],
            chargeCastGroups: [[{ effects: ['e_cast_1'] }]],
          },
        ],
        projectileKey: 'P_A', exProjectileKey: 'P_EX', mergeProjectileKey: 'P_MG',
      },
      {
        forceExCharge: true, modes: ['S3'], exMounts: [7],
        emitters: [{ isExEffectEmitter: true, chargeEffectGroups: [[{ effects: ['s3_loop'], startEvent: 4 }]], chargeCastGroups: [[{ effects: ['s3_cast'] }]] }],
        projectileKey: 'P_S3',
      },
    ],
    emitters: [{ isExEffectEmitter: false, chargeEffectGroups: [[{ effects: ['g_spell', 'g_spell'], startEvent: 4 }]], chargeCastGroups: [] }],
    maxChargeTimes: 3,
  },
];
// 没有挂点表 → 回落到循环 prefab 的 FollowMountPoint
const GROUPS2 = [{
  abilities: [{ modes: ['Default'], emitters: [{ chargeEffectGroups: [[{ effects: ['g_spell'], startEvent: 4 }]] }] }],
  emitters: [],
}];

IDX.projectiles.p_a = {};
IDX.projectiles.p_ex = {};
IDX.projectiles.p_mg = {};
IDX.projectiles.p_s3 = {};
IDX.units.char_469_indigo = { kind: 'operator', skills: {} };
IDX.units.char_4046_ebnhlz = { kind: 'operator', skills: {} };
IDX.units.char_4226_veen = { kind: 'operator', skills: {} };
IDX.units.chargev2 = { kind: 'operator', skills: {}, charge: GROUPS };
IDX.units.chargev2b = { kind: 'operator', skills: {}, charge: GROUPS2 };
IDX.units.chargeobj = {
  kind: 'operator',
  skills: {},
  charge: { cap: 1, slots: [{ spell: ['p_loop'], cast: ['p_once'] }], projectiles: { Default: 'PROJ_A' } },
};

// ---- 命中组 / 挂点 / 锚点 / 类别 -------------------------------------------------------------------------------------
const GROUP_CASES = [
  [{ key: 'a', group: 0, groups: 2 }, { key: 'b', group: 1 }, { key: 'c', group: 1 }],
  [{ key: 'a', group: 2, groups: 3 }],
  [{ key: 'a' }, { key: 'b_range' }, { key: 'c' }],
  [],
  [{ key: 'a', group: -1, groups: 1 }],
  [{ key: 'a', group: 0 }, { key: 'b' }],
];
add('vxsp.hitGroups', { groups: GROUP_CASES.map((rows) => S.hitGroups(rows)) }, { cases: GROUP_CASES });

const OPT_CASES = [
  [{ group: 0, useLoopHitEffect: 1 }, { oncePerTarget: true }],
  [{ group: 0, useLoopHitEffect: true, useRandomHitEffect: 0 }],
  [{ useRandomHitEffect: 1, keepBaseHitEffect: 1 }],
  [],
];
add('vxsp.hitOpts', { opts: OPT_CASES.map((rows) => S.hitOptsOf(rows)) }, { cases: OPT_CASES });

const MOUNT_CASES = [-1, 0, 3, 4, 7, 9, 10, 12, 29, 30, 3.5, 'x', null];
add('vxsp.mountName', { names: MOUNT_CASES.map((t) => S.mountPointName(t)) }, { cases: MOUNT_CASES });

const DESC_CASES = [
  { nodes: [{ behaviours: [{ class: 'ParticleEffect', fields: { _spawnLocation: 4, _isLoop: 1 } }, { class: 'FollowMountPoint', fields: { _mountPointType: 12 } }] }] },
  { desc: { nodes: [{ behaviours: [{ class: 'ParticleEffect', fields: { _spawnLocation: 99 } }, { class: 'ProjectileEffect' }, { class: 'FollowMountPoint', enabled: false, fields: { _mountPointType: 3 } }] }] } },
  { nodes: [{ behaviours: [{ class: 'EmptyEffect', fields: { _isLoop: 0 } }] }] },
  { nodes: [{ behaviours: [] }], stats: { looping: true } },
  {},
  null,
  { nodes: 'x' },
  { nodes: [{ behaviours: [null, { class: 'ParticleEffect' }, { class: 'ProjectileEffect' }] }], stats: { looping: false } },
];
add('vxsp.anchor', { anchors: DESC_CASES.map((d) => S.anchorOf(d)) }, { cases: DESC_CASES });

const KIND_CASES = [
  { rec: { skillType: 'PASSIVE' }, rootClass: 'ReplacementSkillX' },
  { rec: { skillType: 'MANUAL', duration: 5 }, rootClass: 'ReplacementSkillX' },
  { rec: null, rootClass: 'PassiveSkill' },
  { rec: null, rootClass: 'CastSkill' },
  { rec: { durationType: 'AMMO', duration: 0 } },
  { rec: { duration: 3 } },
  { rec: { duration: '2' } },
  { rec: {} },
  { rec: null },
];
// kindOf 不导出：由 skillPlan 的 kind 覆盖（见 PLAN_SKILLS）。

// ---- 朝向族 ----------------------------------------------------------------------------------------------------------
const DIR_CASES = [
  null,
  [{ role: 'start', keys: ['p_fam'], from: 'F' }],
  [
    { role: 'start', keys: ['p_fam_up'], from: 'F', event: 'ON_BUFF_START' },
    { role: 'start', keys: ['p_fam_down'], from: 'F', event: 'ON_BUFF_START' },
    { role: 'start', keys: ['p_fam'], from: 'F', event: 'ON_BUFF_START' },
    { role: 'start', keys: ['p_other'], from: 'G', event: 'ON_BUFF_START' },
  ],
  [
    { role: 'start', keys: ['p_bf_back'], from: 'B' },
    { role: 'start', keys: ['p_bf_front'], from: 'B' },
    { role: 'start', keys: ['p_bf_left'], from: 'B' },
  ],
  [
    { role: 'start', keys: ['p_fam_up'], from: 'H', ability: 'A' },
    { role: 'start', keys: ['p_fam_down'], from: 'H', ability: 'A' },
    { role: 'start', keys: ['p_fam_up'], from: 'I', slots: [null, null] },
    { role: 'start', keys: ['p_fam_down'], from: 'I', slots: ['k', null] },
    { role: 'start', keys: ['p_fam_up', 'p_fam_down'], from: 'J' },
  ],
];
add('vxsp.dirFamilies', { uses: DIR_CASES.map((u) => S.dirFamilies(u)) }, { cases: DIR_CASES });

// ---- 射出点 / attach -------------------------------------------------------------------------------------------------
const SHOT_CASES = [
  { mount: 'MUZZLE', additionalTimes: 3, additionalProjectile: 'PROJ_A', triggerDelta: 5 },
  { mount: 'SPECIAL_6', mountGroup: { mounts: ['FOOT', 'BOGUS', 5], loop: 'RANDOM' }, additionalTimes: 20 },
  { mount: null, additionalProjectiles: ['proj_a', 'proj_missing'], triggerDelta: 0 },
  { mount: 'FOOT' },
  { mount: 'HEAD', additionalProjectile: ['proj_b'], additionalTimes: 1 },
  { mount: 'SPECIAL_12', additionalProjectile: ['proj_a', 'proj_b'], additionalTimes: 2, triggerDelta: 1.5 },
  null,
];
add('vxsp.shot', { shots: SHOT_CASES.map((ab) => S.shotOf(ab, IDX.projectiles)) }, { idx: IDX, cases: SHOT_CASES });

const ATTACH_CASES = [
  null,
  IDX.units.op1.modes[1],
  IDX.units.op1.modes[0],
  { node: 'same', attach: [{ effects: ['p_attach'] }] },
  { attack: { node: 'x', attach: [{ effects: ['p_attach'] }] }, combat: { node: 'y', attach: [{ effects: ['p_combat'] }] } },
];
ATTACH_CASES[3].combat = ATTACH_CASES[3].attack;
add('vxsp.attach', { attaches: ATTACH_CASES.map((m) => S.attachUses(m)) }, { cases: ATTACH_CASES });

// ---- planUses -------------------------------------------------------------------------------------------------------
const PLAN_CASES = [
  { label: 'default', uses: USES_PLAN },
  { label: 'mode-s2', uses: USES_PLAN, mode: 'S2' },
  { label: 'mode-all', uses: USES_PLAN, mode: null },
];
add('vxsp.planUses', {
  plans: PLAN_CASES.map((c) => S.planUses(IDX, S.emptyPlan(null, null), c.uses, c.mode === undefined ? {} : { mode: c.mode })),
}, { idx: IDX, cases: PLAN_CASES });

// ---- skillPlan -------------------------------------------------------------------------------------------------------
const DESCS = {
  p_loop: { nodes: [{ behaviours: [{ class: 'ParticleEffect', fields: { _spawnLocation: 4, _isLoop: 1 } }, { class: 'FollowMountPoint', fields: { _mountPointType: 12 } }] }] },
  p_once: { desc: { nodes: [{ behaviours: [{ class: 'ParticleEffect', fields: { _spawnLocation: 99 } }, { class: 'ProjectileEffect' }, { class: 'FollowMountPoint', enabled: false, fields: { _mountPointType: 3 } }] }] } },
  p_hit: { nodes: [{ behaviours: [{ class: 'EmptyEffect', fields: { _isLoop: 0 } }] }] },
  p_range: { nodes: [{ behaviours: [] }], stats: { looping: true } },
  p_other: {},
};

const PLAN_SKILLS = [
  { label: 'plan', unitKey: 'op1', skillId: 'sk_plan', rec: { skillType: 'MANUAL', duration: 5 } },
  { label: 'plan-descs', unitKey: 'op1', skillId: 'sk_plan', rec: { skillType: 'MANUAL', duration: 5 }, descs: DESCS },
  { label: 'tag', unitKey: 'op1', skillId: 'sk_tag', rec: { durationType: 'AMMO' } },
  { label: 'instant', unitKey: 'op1', skillId: 'sk_instant', rec: { duration: 5 } },
  { label: 'passive', unitKey: 'op1', skillId: 'sk_passive' },
  { label: 'yu3', unitKey: 'op1', skillId: 'skchr_yu_3' },
  { label: 'bubble', unitKey: 'op1', skillId: 'skchr_bubble_2' },
  { label: 'ghost2', unitKey: 'op1', skillId: 'skchr_ghost2_1' },
  { label: 'global', unitKey: null, skillId: 'sk_global' },
  { label: 'missing', unitKey: 'op1', skillId: 'nope' },
];
add('vxsp.skillPlan', {
  plans: PLAN_SKILLS.map((c) => S.skillPlan(IDX, c.unitKey, c.skillId, {
    rec: c.rec, describe: c.descs ? (k) => c.descs[k] : undefined,
  })),
}, { idx: IDX, cases: PLAN_SKILLS });

// ---- attackFx / targetsOf / skillProjectile / buffDuration / enemySkills / planFor / slotKey --------------------------
const FX_CASES = [
  { unitKey: 'op1', skillId: 'sk_plan', ranged: true },
  { unitKey: 'op1', skillId: 'sk_tag' },
  { unitKey: 'op1', skillId: 'sk_heal', heal: true },
  { unitKey: 'op1', skillId: 'sk_instant' },
  { unitKey: 'op1', skillId: 'sk_each' },
  { unitKey: 'op1', skillId: 'sk_targets' },
];
add('vxsp.attackFx', {
  fxs: FX_CASES.map((c) => S.attackFx(S.skillPlan(IDX, c.unitKey, c.skillId), { heal: !!c.heal, ranged: !!c.ranged })),
}, { idx: IDX, cases: FX_CASES });

add('vxsp.targets', {
  targets: FX_CASES.map((c) => S.targetsOf(IDX, S.skillPlan(IDX, c.unitKey, c.skillId))),
}, { idx: IDX, cases: FX_CASES });

const PROJ_PLANS = [
  S.skillPlan(IDX, 'op1', 'sk_plan'),
  S.skillPlan(IDX, 'op1', 'sk_tag'),
  { projectiles: ['proj_a'] },
  { projectiles: [] },
  { projectiles: ['proj_a', 'skchr_x_3_s3', 'x_sk3_ab', 'proj_s3_long'], skillId: 'skchr_x_3' },
  { projectiles: ['proj_a', 'proj_s4'], skillId: 'skchr_x' },
  null,
];
add('vxsp.projectile', { keys: PROJ_PLANS.map((p) => S.skillProjectile(IDX, p)) }, { idx: IDX, plans: PROJ_PLANS });

const DUR_CASES = [
  { bb: { duration: 3 } }, { bb: { x_duration: 2 } }, { bb: { max_duration: 9 } }, { bb: { 'a.duration': 1.5 } },
  { bb: {} }, null, { bb: { duration: -1, a_duration: 2 } }, { bb: { duration: '3' } },
  { bb: { duration: 0, duration_x: 4 } },
];
add('vxsp.buffDuration', { durations: DUR_CASES.map((c) => S.buffDuration(c)) }, { cases: DUR_CASES });

const ENEMY_CASE = { unitKey: 'enemy1', rec: { skills: [{ prefabKey: 'sk_enemy_0' }, { prefabKey: 'missing' }, { prefabKey: 'sk_enemy_1' }] } };
add('vxsp.enemySkills', {
  lists: [S.enemySkillsOf(IDX, ENEMY_CASE.unitKey, ENEMY_CASE.rec), S.enemySkillsOf(IDX, null, ENEMY_CASE.rec)],
}, { idx: IDX, cases: [ENEMY_CASE, { unitKey: null, rec: ENEMY_CASE.rec }] });

const FOR_CASES = [
  { info: { skillIndex: 0 }, rec: { skills: [{ index: 0, skillId: 'sk_plan', skillType: 'MANUAL', duration: 5 }] }, unitKey: 'op1' },
  { info: { side: 'enemy' }, rec: { skills: [{ prefabKey: 'sk_enemy_0' }] }, unitKey: 'enemy1' },
  { info: {}, rec: null, unitKey: 'char_469_indigo' },
  { info: {}, rec: null, unitKey: 'chargev2' },
];
add('vxsp.planFor', {
  fors: FOR_CASES.map((c) => S.planFor(IDX, { info: c.info, rec: c.rec, unitKey: c.unitKey })),
}, { idx: IDX, cases: FOR_CASES });

const SLOT_CASES = [
  { entry: { slots: ['u', 'r', 'd', 'l'], key: 'k' }, dir: 'UP' },
  { entry: { slots: ['u', 'r', 'd', 'l'], key: 'k' }, dir: 'LEFT' },
  { entry: { slots: [null, 'r', null, null], key: 'k', directionType: 1 }, dir: 'LEFT' },
  { entry: { slots: [null, 'r', null, null], key: 'k', directionType: 1 }, dir: 'UP' },
  { entry: { slots: [null, null, 'd', null], key: 'k', directionType: 2 }, dir: 'LEFT' },
  { entry: { slots: [null, null, 'd', null], key: 'k', directionType: 2 }, dir: 'UP' },
  { entry: { key: 'k' }, dir: 'UP' },
  { entry: { slots: [null, null, null, null], key: 'k' }, dir: 'DOWN' },
  { entry: { slots: ['u'], key: 'k', directionType: 1 }, dir: 'RIGHT' },
  { entry: { slots: ['u', 'r', 'd', 'l'], key: 'k' }, dir: 'NOPE' },
];
add('vxsp.slotKey', { keys: SLOT_CASES.map((c) => S.slotKey(c.entry, c.dir)) }, { cases: SLOT_CASES });

// ---- 充能 -----------------------------------------------------------------------------------------------------------
add('vxsp.chargeFromIndex', {
  sources: [S.chargeFromIndex(GROUPS, IDX.prefabs), S.chargeFromIndex(GROUPS2, IDX.prefabs), S.chargeFromIndex([], IDX.prefabs), S.chargeFromIndex(null, IDX.prefabs)],
}, { idx: IDX, groups: GROUPS, groups2: GROUPS2 });

const SRC_CASES = ['char_469_indigo', 'char_4046_ebnhlz', 'char_4226_veen', 'chargev2', 'chargev2b', 'chargeobj', 'op1', 'nobody'];
add('vxsp.chargeSource', {
  sources: SRC_CASES.map((u) => S.chargeSource(IDX, u)),
}, { idx: IDX, cases: SRC_CASES });

const CHARGE_UNITS = ['char_469_indigo', 'char_4046_ebnhlz', 'char_4226_veen', 'chargev2', 'chargev2b', 'chargeobj', 'op1', 'nobody'];
add('vxsp.chargePlan', { plans: CHARGE_UNITS.map((u) => S.chargePlan(IDX, u)) }, { idx: IDX, cases: CHARGE_UNITS });

const STEP_CASES = [
  { unitKey: 'char_469_indigo', prev: 0, next: 2 },
  { unitKey: 'char_469_indigo', prev: 3, next: 1 },
  { unitKey: 'char_469_indigo', prev: '2', next: '2' },
  { unitKey: 'char_469_indigo', prev: null, next: 1 },
  { unitKey: 'char_469_indigo', prev: 9, next: 0 },
  { unitKey: 'char_4226_veen', prev: 1, next: 4 },
];
add('vxsp.chargeStep', {
  steps: STEP_CASES.map((c) => S.chargeStep(S.chargePlan(IDX, c.unitKey), c.prev, c.next)),
}, { idx: IDX, cases: STEP_CASES });

add('vxsp.chargeKeys', {
  keys: CHARGE_UNITS.map((u) => S.chargeKeys(S.chargePlan(IDX, u))),
}, { idx: IDX, cases: CHARGE_UNITS });

add('vxsp.targetBound', {
  bounds: ['skchr_bubble_2', 'skchr_ghost2_1', 'skchr_yu_3', 'SKCHR_BUBBLE_2', null, 'nope'].map((id) => [...S.targetBound(id)].sort()),
}, { cases: ['skchr_bubble_2', 'skchr_ghost2_1', 'skchr_yu_3', 'SKCHR_BUBBLE_2', null, 'nope'] });

// ---- kit fx 绑定 / 覆盖 / 敌人绑定 -----------------------------------------------------------------------------------
const COVER_CASES = [
  ['skchr_yu_3', 'firewall'], ['SKCHR_YU_3', 'firewall'], ['skchr_yu_3', 'zone'], ['skchr_glady_3', 'tornadoPulse'],
  [null, 'zone'], ['nope', 'zone'], ['skchr_billro_2', 'sandChainsCharged'], ['skchr_billro_2', 'sandChains'],
];
add('vxsb.cover', { covers: COVER_CASES.map(([s, k]) => S.coverOf(s, k)) }, { cases: COVER_CASES });

add('vxsb.boundBySkill', { obj: S.BOUND_BY_SKILL }, {});

const BIND_EFFECT_CASES = [
  { keys: ['A_B', null, 'c'] },
  { projectile: 'proj_p' },
  { projectile: 'proj_part', part: 'toTargetOnStart' },
  { projectile: 'proj_r' },
  { projectile: 'proj_p', part: 'nope' },
  { projectile: 'nope' },
  { keys: [] },
  null,
];
add('vxsb.bindingEffects', { lists: BIND_EFFECT_CASES.map((b) => S.bindingEffects(IDX, b)) }, { idx: IDX, cases: BIND_EFFECT_CASES });

add('vxsb.bindingKeys', {
  keys: ['skchr_bubble_2', 'skchr_yu_3', 'skchr_glady_3', 'SKCHR_GLADY_3', 'nope', null].map((id) => S.bindingKeys(IDX, id)),
}, { idx: IDX, cases: ['skchr_bubble_2', 'skchr_yu_3', 'skchr_glady_3', 'SKCHR_GLADY_3', 'nope', null] });

add('vxsb.enemyKinds', { kinds: S.ENEMY_FX_KINDS }, {});

const AURA_CASES = [
  { unitKey: 'op1', talent: 'tal_aura' }, { unitKey: 'op1', talent: 'nope' }, { unitKey: 'nope', talent: 'x' },
];
add('vxsb.aura', { auras: AURA_CASES.map((c) => S.auraTargets(IDX, c.unitKey, c.talent)) }, { idx: IDX, cases: AURA_CASES });

const MODE_LOOP_CASES = [
  { unitKey: 'op1', talent: 'tal_mode' }, { unitKey: 'op1', talent: 'tal_aura' }, { unitKey: 'nope', talent: 'x' },
];
add('vxsb.modeLoops', { lists: MODE_LOOP_CASES.map((c) => S.modeLoopKeys(IDX, c.unitKey, c.talent)) }, { idx: IDX, cases: MODE_LOOP_CASES });

const ENEMY_KEY_CASES = ['enemy_1234_dsubrl', 'enemy_10116_ymgtop', 'enemy_9006_actoxi', 'nope', null];
add('vxsb.enemyKeys', { lists: ENEMY_KEY_CASES.map((u) => S.enemyBindingKeys(IDX, u)) }, { idx: IDX, cases: ENEMY_KEY_CASES });

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'checks', checks.length);
