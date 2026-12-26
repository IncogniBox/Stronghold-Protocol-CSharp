// tools/dump-vfx-skillfx.mjs
//
// public/js/render/vfx/skillfx.js 的纯函数切片：常量 / formMode / uniq / later / fitsAttack / pickGroup / castPhase。
// 用法：node tools/dump-vfx-skillfx.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxskillfx.dump.json');

const S = await import('../reference/app/public/js/render/vfx/skillfx.js');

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

add('vxsf.consts', {
  cast: S.SKILL_CAST_S, cover: S.COVER_AFTER_S, aura: S.AURA_HOLD_S,
  flash: [...S.FLASH].sort(),
}, {});

const FORM_CASES = [
  { unit: { modes: [{ name: 'Default' }, { name: 'Stone' }, { name: 'Fly' }, { name: 'Reborn' }] }, form: 'stone' },
  { unit: { modes: [{ name: 'Default' }, { name: 'Stone' }, { name: 'Fly' }, { name: 'Reborn' }] }, form: 'stone', map: { stone: 'Fly' } },
  { unit: { modes: [{ name: 'Default' }, { name: 'Stone' }, { name: 'Fly' }, { name: 'Reborn' }] }, form: 'form2' },
  { unit: { modes: [{ name: 'Default' }, { name: 'Stone' }, { name: 'Fly' }, { name: 'Reborn' }] }, form: 'form2', map: { form2: 'Fly' } },
  { unit: { modes: [{ name: 'Default' }, { name: 'Stone' }] }, form: 'form2' },
  { unit: { modes: [{ name: 'Default' }, { name: 'Husk' }] }, form: 'husk' },
  { unit: { modes: [] }, form: 'stone' },
  { unit: { modes: [{ name: 'Stone' }] }, form: '' },
  { unit: { modes: [{ name: 'Stone' }] }, form: 5 },
  { unit: null, form: 'stone' },
  { unit: { modes: [{ name: 'Stone' }, null, { name: 3 }] }, form: 'stone' },
  { unit: { modes: [{ name: 'Default' }, { name: 'Stone' }] }, form: 'stone', map: { stone: 'nope' } },
  { unit: { modes: [{ name: 'Default' }, { name: 'Stone' }] }, form: 'stone', map: { stone: 5 } },
];
add('vxsf.formMode', { modes: FORM_CASES.map((c) => S.formMode(c.unit, c.form, c.map ?? null)) }, { cases: FORM_CASES });

const UNIQ_CASES = [
  [{ key: 'a' }, { key: 'b' }, { key: 'a' }, { key: 'c' }, { key: 'b' }],
  [{ key: 'a' }],
  [],
  null,
  [{ key: null }, { key: null }, { key: 'a' }],
];
add('vxsf.uniq', { lists: UNIQ_CASES.map((l) => S.uniq(l)) }, { cases: UNIQ_CASES });

const LATER_CASES = [{ time: 5, s: 2 }, { time: 5, s: -3 }, { time: 0, s: 0.5 }, { time: 1.5, s: 2.25 }];
add('vxsf.later', {
  timers: LATER_CASES.map((c) => { const ofx = { time: c.time }; S.later(ofx, c.s, () => {}); return ofx.timers.map((t) => t.at); }),
}, { cases: LATER_CASES });

const FIT_CASES = [
  { ability: 'MeleeAttack' }, { ability: 'RangedAttack' }, { ability: 'HealAttack' }, { ability: 'RangedHealAttack' },
  { ability: 'ChannelingAttack' }, { ability: 'MeleeAttack', heal: true }, { ability: 'HealAttack', heal: true },
  { ability: 'RangedAttack', ranged: true }, { ability: 'MeleeAttack', ranged: true }, { ability: 'Buff' },
  { ability: null }, { ability: 5 }, { ability: 'Attack', heal: true, ranged: true },
];
add('vxsf.fitsAttack', { fits: FIT_CASES.map((c) => S.fitsAttack(c.ability, { heal: !!c.heal, ranged: !!c.ranged })) }, { cases: FIT_CASES });

const G = (n) => Array.from({ length: n }, (_, i) => [{ key: 'g' + i }]);
const GROUP_CASES = [
  { groups: G(3), k: 0 }, { groups: G(3), k: 1 }, { groups: G(3), k: 5 }, { groups: G(3), k: -1 },
  { groups: G(3), k: 5, opts: { loop: 1 } }, { groups: G(3), k: 4, opts: { loop: true } },
  { groups: G(3), k: 1, opts: { once: 1 } }, { groups: G(3), k: 0, opts: { once: 1 } },
  { groups: G(4), k: 7, opts: { random: 1 }, seed: 12345 }, { groups: G(4), k: 7, opts: { random: 1 }, seed: 0 },
  { groups: G(2), k: 3, opts: { random: true, loop: true, once: true }, seed: 999 },
  { groups: [], k: 0 }, { groups: null, k: 0 },
  { groups: [null, [{ key: 'x' }]], k: 0 }, { groups: [null, [{ key: 'x' }]], k: 1 },
];
add('vxsf.pickGroup', {
  picks: GROUP_CASES.map((c) => S.pickGroup(c.groups, c.k, c.opts ?? {}, c.seed ?? 0)),
}, { cases: GROUP_CASES.map((c) => ({ ...c, opts: c.opts ?? {} , seed: c.seed ?? 0 })) });

const PHASE_CASES = [
  { startEvent: 0 }, { startEvent: 2 }, { startEvent: 4 }, { startEvent: 'ON_CAST_START' }, { startEvent: 'ON_SPELL_ON' },
  { event: 'ON_ABILITY_START' }, { event: 'ON_BEFORE_ATTACK' }, {}, { startEvent: null, event: null },
  { startEvent: 7, event: 'ON_ABILITY_START' }, null,
];
add('vxsf.castPhase', { phases: PHASE_CASES.map((e) => S.castPhase(e)) }, { cases: PHASE_CASES });

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'checks', checks.length);
