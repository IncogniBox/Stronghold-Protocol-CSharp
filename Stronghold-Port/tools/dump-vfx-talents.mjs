// tools/dump-vfx-talents.mjs
//
// public/js/render/vfx/talents.js：nodeUses / activeTalentKeys / talentBindings / triggerKinds / formModes /
// toggleOn / bindingKeys / bindable。
// 用法：node tools/dump-vfx-talents.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxtalents.dump.json');

const T = await import('../reference/app/public/js/render/vfx/talents.js');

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

const IDX = {
  prefabs: {
    p_once: {}, p_loop: { looping: true }, p_hit: {}, p_tick: { looping: true }, p_start: { looping: true },
    p_mid: {}, p_end: {},
  },
  projectiles: {},
  units: {
    opT: {
      kind: 'operator',
      talentKeys: {
        trait: ['t_trait', 'x', 5],
        base: { '0': ['tal_a'], '1': ['tal_b'], '2': ['tal_mod'] },
        modules: { mod_x: { '0': ['tal_a'], '1': ['tal_c'] } },
      },
      modes: [{ name: 'Default' }, { name: 'Stand' }, { name: 'Husk' }, { name: 'Revived' }],
      talents: {
        tal_a: {
          bb: 'tal_a',
          nodes: [
            { node: 'N1', class: 'PassiveBuffAbility', ability: 'A', when: 'passive' },
            { node: 'N1', class: 'AppearTalent', ability: 'B' },
            { node: 'N2', class: 'RebornTalent', reborn: { mode: 'Husk' }, triggers: [{ event: 'ON_BEFORE_TRY_SET_HP_ZERO' }], switchMode: [{ mode: 'Stand' }, { mode: 'Nope' }] },
            { node: 'N2', same: 2, mode: 'S2' },
            { node: 'N3', class: 'X', skills: [0, 2] },
          ],
          uses: [
            { node: 'N1', keys: ['p_once'], from: 'A._buffs' },
            { node: 'N1', ability: 'B', keys: ['p_loop'], from: 'X._buffs' },
            { node: 'N1', keys: ['p_hit'], from: 'AppearTalent._buffs' },
            { node: 'N2', keys: ['p_once'], from: 'RebornTalent._buffs' },
            { node: 'N2', mode: 'S2', keys: ['p_hit'], from: 'RebornTalent._buffs' },
            { node: 'N3', keys: ['p_start'], from: 'X' },
            { node: 'N9', keys: ['p_end'], from: 'X' },
          ],
          abilities: [{ node: 'AT', class: 'Attack', uses: [{ node: 'AT', keys: ['p_mid'], from: 'Attack._buffs' }] }],
        },
        tal_b: {
          nodes: [{ node: 'M1', class: 'Aura' }],
          uses: [{ node: 'M1', keys: ['p_tick'], from: 'Aura._buffs' }],
        },
        tal_mod: { nodes: [{ node: 'D1', class: 'Y' }], uses: [{ node: 'D1', keys: ['p_once'], from: 'Y' }] },
        tal_c: { nodes: [{ node: 'C1', class: 'Z' }], uses: [{ node: 'C1', keys: ['p_loop'], from: 'Z' }] },
      },
      abilities: [
        { name: 'ab1', class: 'Attack', kind: 'common', uses: [{ keys: ['p_once'], from: 'X' }], triggers: [{ event: 'ON_SKILL_START' }] },
        { class: 'Second', kind: 'general', modes: ['S1'], uses: [] },
      ],
    },
    enemy1: {
      kind: 'enemy',
      talents: { e_tal: { bb: 'e', nodes: [{ node: 'E1', class: 'Aura' }], uses: [{ node: 'E1', keys: ['p_tick'], from: 'Aura._buffs' }] } },
    },
    noKeys: {
      kind: 'operator',
      talents: { k_tal: { nodes: [{ node: 'K1', class: 'Aura' }], uses: [{ node: 'K1', keys: ['p_once'], from: 'Aura' }] } },
    },
    huskUnit: {
      kind: 'operator',
      modes: [{ name: 'Husk' }, { name: 'Revived' }, { name: 'Stand' }],
      talents: {
        h_tal: {
          nodes: [
            { node: 'H1', class: 'ManualTriggerRebornTalent', mode: 'Husk', reborn: { mode: 'Revived' } },
            { node: 'H2', class: 'RebornTalent', reborn: { mode: 'Nope' } },
          ],
        },
      },
    },
  },
};

const REC_CASES = [
  { label: 'base', rec: { talents: [{ index: 0 }, { index: 1 }, { index: 2, fromModule: true }], module: { id: 'mod_x' } } },
  { label: 'module-off', rec: { talents: [{ index: 0 }, { index: 2, fromModule: true }], module: { id: 'mod_x', active: false } } },
  { label: 'no-active', rec: null },
  { label: 'trait-only', rec: { talents: [{ index: 7 }, { index: 'x' }, null] } },
];
const active = (u, rec) => { const s = T.activeTalentKeys(IDX, u, { rec }); return s ? [...s].sort() : null; };
const ACTIVE_CASES = REC_CASES.map((c) => ({ unitKey: 'opT', rec: c.rec })).concat([
  { unitKey: 'enemy1', rec: { talents: [{ index: 0 }] } },
  { unitKey: 'noKeys', rec: { talents: [{ index: 0 }] } },
  { unitKey: null, rec: { talents: [] } },
]);
add('vxt.active', {
  lists: ACTIVE_CASES.map((c) => active(c.unitKey, c.rec)),
}, { idx: IDX, cases: ACTIVE_CASES });

const NODE_KEYS = [
  { t: 'tal_a', i: 0 }, { t: 'tal_a', i: 1 }, { t: 'tal_a', i: 2 }, { t: 'tal_a', i: 3 }, { t: 'tal_a', i: 4 },
  { t: 'tal_a', i: 9 }, { t: 'nope', i: 0 },
];
add('vxt.nodeUses', {
  uses: NODE_KEYS.map((c) => T.nodeUses(IDX.units.opT.talents[c.t], c.i)),
}, { idx: IDX, unitKey: 'opT', cases: NODE_KEYS });

const TAL_CASES = [
  { label: 'op-base', unitKey: 'opT', info: { skillIndex: 0 }, rec: { talents: [{ index: 0 }, { index: 1 }, { index: 2, fromModule: true }], module: { id: 'mod_x' } } },
  { label: 'op-skill2', unitKey: 'opT', info: { diy: { skillIndex: 2 } }, rec: { talents: [{ index: 0 }, { index: 1 }] } },
  { label: 'op-norec', unitKey: 'opT', info: {}, rec: null },
  { label: 'enemy', unitKey: 'enemy1', info: {}, rec: null },
  { label: 'nokeys', unitKey: 'noKeys', info: {}, rec: {} },
  { label: 'nosuch-unit', unitKey: 'zzz', info: {}, rec: null },
  { label: 'mapped', unitKey: 'opT', info: {}, rec: { fx: { unit: 'opT' }, skills: [{ index: 0, skillId: 'skchr_opT_2' }] } },
];
add('vxt.bindings', {
  lists: TAL_CASES.map((c) => T.talentBindings(IDX, c.unitKey, { info: c.info, rec: c.rec })),
}, { idx: IDX, cases: TAL_CASES });

const TRIGGER_CASES = [
  { triggers: [{ event: 'ON_BEFORE_TRY_SET_HP_ZERO' }] },
  { triggers: [{ event: 'ON_BUFF_FINISH', template: 'xi_standin_b' }, { event: 'ON_BUFF_FINISH', buff: 'STANDIN' }] },
  { triggers: [{ event: 'ON_SKILL_START' }, { event: 'ON_OWNER_BORN' }, { event: 'ON_ATTACK' }] },
  { triggers: [] },
  { triggers: [null, 5, { event: 'ON_SKILL_START' }] },
  null,
];
add('vxt.triggerKinds', { kinds: TRIGGER_CASES.map((b) => T.triggerKinds(b)) }, { cases: TRIGGER_CASES });

const FORM_CASES = ['opT', 'huskUnit', 'enemy1', 'nobody', null];
add('vxt.formModes', { forms: FORM_CASES.map((u) => T.formModes(IDX, u)) }, { idx: IDX, cases: FORM_CASES });

const TOGGLE_CASES = [
  { b: { toggle: [{ class: 'HpRatioToggleChecker', minHpRatio: 0.2, maxHpRatio: 0.8 }] }, v: { flags: 0, hp: 0.5, maxHp: 1 }, mem: {}, now: 0 },
  { b: { toggle: [{ class: 'HpRatioToggleChecker', minHpRatio: 0.2, maxHpRatio: 0.8 }] }, v: { flags: 0, hp: 0.1, maxHp: 1 }, mem: {}, now: 0 },
  { b: { toggle: [{ class: 'HpRatioToggleChecker', minHpRatio: 0.2, maxHpRatio: 0.8, useLTForMax: 1 }] }, v: { flags: 0, hp: 0.8, maxHp: 1 }, mem: {}, now: 0 },
  { b: { toggle: [{ class: 'HpRatioToggleChecker', maxHpRatio: 0.5 }] }, v: { flags: 0, hp: 0.5, maxHp: 1 }, mem: {}, now: 0 },
  { b: { toggle: [{ class: 'HpRatioToggleChecker' }] }, v: { flags: 0, hp: 0.9, maxHp: 1 }, mem: {}, now: 0 },
  { b: { toggle: [{ class: 'HpRatioToggleChecker' }] }, v: { flags: 0, hp: 0.9, maxHp: 1 }, mem: {}, now: 0, bbs: { bb: { hp_ratio: 0.5 }, prefix: null } },
  { b: { toggle: [{ class: 'HpRatioToggleChecker', loadMinHpRatioFromBlackboard: 1 }] }, v: { flags: 0, hp: 0.6, maxHp: 1 }, mem: {}, now: 0, bbs: { bb: { 'p.hp_ratio': 0.7 }, prefix: 'P' } },
  { b: { toggle: [{ class: 'HpRatioToggleChecker' }] }, v: { flags: 0, hp: 0.5, maxHp: 0 }, mem: {}, now: 0 },
  { b: { toggle: [{ class: 'HpRatioToggleChecker' }] }, v: { flags: 0 }, mem: {}, now: 0 },
  { b: { toggle: [{ class: 'BlockedToggleChecker', blockMinCnt: 1 }] }, v: { flags: 1 }, mem: {}, now: 0 },
  { b: { toggle: [{ class: 'BlockedToggleChecker', blockMinCnt: 1 }] }, v: { flags: 0 }, mem: {}, now: 0 },
  { b: { toggle: [{ class: 'BlockedToggleChecker', blockMaxCnt: 0 }] }, v: { flags: 0 }, mem: {}, now: 0 },
  { b: { toggle: [{ class: 'BlockedToggleChecker', blockMaxCnt: 0 }] }, v: { flags: 1 }, mem: {}, now: 0 },
  { b: { toggle: [{ class: 'BlockedToggleChecker' }] }, v: { flags: 3 }, mem: {}, now: 0 },
  { b: { key: 'invisible_state', toggle: [{ class: 'AdvancedCompoundToggleChecker' }] }, v: { flags: 8 }, mem: {}, now: 0 },
  { b: { key: 'invisible_state', toggle: [{ class: 'AdvancedCompoundToggleChecker' }] }, v: { flags: 0 }, mem: {}, now: 0 },
  { b: { plan: { loop: [{ key: 'common_invisible' }] }, toggle: [{ class: 'AdvancedCompoundToggleChecker' }] }, v: { flags: 8 }, mem: {}, now: 0 },
  { b: { toggle: [{ class: 'AdvancedCompoundToggleChecker' }] }, v: { flags: 0 }, mem: {}, now: 0 },
  { b: { toggle: [{ class: 'AdvancedCompoundToggleChecker', disableWhenBlocked: 1, restoreDelay: 2 }] }, v: { flags: 1 }, mem: {}, now: 5 },
  { b: { toggle: [{ class: 'AdvancedCompoundToggleChecker', disableWhenBlocked: 1, restoreDelay: 2 }] }, v: { flags: 0 }, mem: { blockedAt: 4 }, now: 5 },
  { b: { toggle: [{ class: 'AdvancedCompoundToggleChecker', disableWhenBlocked: 1 }] }, v: { flags: 0 }, mem: { blockedAt: -10 }, now: 5 },
  { b: { toggle: [{ class: 'AdvancedCompoundToggleChecker', disableWhenMoving: 1 }] }, v: { flags: 0 }, mem: {}, now: 0 },
  { b: { toggle: [] }, v: { flags: 0 }, mem: {}, now: 0 },
  { b: { toggle: [null] }, v: { flags: 0 }, mem: {}, now: 0 },
  { b: { toggle: [{ class: 'Unknown' }] }, v: { flags: 0 }, mem: {}, now: 0 },
  { b: { toggle: [{ class: 'HpRatioToggleChecker', minHpRatio: 0.2 }, { class: 'BlockedToggleChecker', blockMinCnt: 1 }] }, v: { flags: 1, hp: 0.5, maxHp: 1 }, mem: {}, now: 0 },
];
add('vxt.toggle', {
  toggles: TOGGLE_CASES.map((c) => {
    const mem = JSON.parse(JSON.stringify(c.mem));
    const r = T.toggleOn(c.b, c.v, mem, c.now, c.bbs ?? null);
    return { r, mem };
  }),
}, { cases: TOGGLE_CASES });

const BIND_OPT = {
  info: {},
  rec: { talents: [{ index: 0 }, { index: 1 }, { index: 2, fromModule: true }], module: { id: 'mod_x' } },
};
const BIND = T.talentBindings(IDX, 'opT', BIND_OPT);
const EXTRAS = [
  null,
  { plan: null },
  { when: 'toggle', plan: { start: [], loop: [], end: [], range: [], attacks: [], targets: [], unmapped: [], toggle: [] } },
  { when: 'attack', plan: { start: [{}], loop: [], end: [], range: [], attacks: [], targets: [], unmapped: [] } },
  { when: null, plan: { start: [{}], loop: [], end: [], range: [], attacks: [], targets: [], unmapped: [], triggers: [] } },
  { when: null, plan: { start: [], loop: [], end: [], range: [], attacks: [], targets: [{ key: 't' }], unmapped: [] } },
  { when: null, plan: { start: [], loop: [], end: [], range: [], attacks: [], targets: [], unmapped: [{ key: 'u' }] } },
  { when: null, plan: { start: [], loop: [], end: [], range: [], attacks: [], targets: [], unmapped: [] } },
  { when: 'reborn', plan: { start: [], loop: [], end: [], range: [], attacks: [{ cast: [], range: [], hit: [[{}]] }], targets: [], unmapped: [] } },
];
const BIND_CASES = {
  keys: BIND.map((b) => T.bindingKeys(b)),
  bindable: BIND.map((b) => T.bindable(b)),
  extra: EXTRAS.map((b) => T.bindable(b)).concat([T.bindingKeys(null)]),
};
add('vxt.bindingKeys', BIND_CASES, {
  idx: IDX, unitKey: 'opT', info: BIND_OPT.info, rec: BIND_OPT.rec, extras: EXTRAS,
});

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'checks', checks.length);
