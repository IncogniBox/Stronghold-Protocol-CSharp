// tools/dump-vfx-wiring.mjs
//
// public/js/render/vfx/wiring.js 的纯逻辑基线：常量、狼群 buff、确定性种子、pickAttacks（index v2/v3 的组选择）
// 与 modeVariant（技能模式的分身匹配）。
// 用法：node tools/dump-vfx-wiring.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxwiring.dump.json');

const W = await import('../reference/app/public/js/render/vfx/wiring.js');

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
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

add('vfxwiring.consts', {
  castLoop: W.CAST_LOOP_S, timerHitMax: W.TIMER_HIT_MAX, chainLine: W.CHAIN_LINE_S,
}, {});

const WOLVES = [
  { v: { wolves: [1, 1] }, key: 'vigil_wolf_t_1_enhance[damage]' },
  { v: { wolves: [2, 2] }, key: 'vigil_wolf_t_1_enhance[damage]' },
  { v: { wolves: [2, 3] }, key: 'vigil_wolf_t_1_enhance[trigger_override]' },
  { v: { wolves: [2, 3] }, key: 'vigil_wolf_t_1_enhance[damage]' },
  { v: { wolves: [3, 3] }, key: 'vigil_wolf_t_1_enhance[trigger_override]' },
  { v: { wolves: [1] }, key: 'vigil_wolf_t_1_enhance[damage]' },
  { v: {}, key: 'vigil_wolf_t_1_enhance[damage]' },
  { v: { wolves: [2, 2] }, key: 'other' },
  { v: null, key: 'vigil_wolf_t_1_enhance[damage]' },
  { v: { wolves: ['2', 2] }, key: 'vigil_wolf_t_1_enhance[damage]' },
];
add('vfxwiring.wolf', { wolf: WOLVES.map((c) => W.wolfHolds(c.v, c.key)) }, { cases: WOLVES });

const SEEDS = [
  { id: 'char_1', n: 0 }, { id: 'char_1', n: 1 }, { id: 'char_1', n: 7 },
  { id: 'char_2', n: 3 }, { id: '', n: 0 }, { id: null, n: 0 },
  { id: 'char_1', n: -1 }, { id: 'char_1', n: 3.9 }, { id: '干员', n: 2 }, { id: 'char_1', n: 4294967297 },
];
add('vfxwiring.seed', { seeds: SEEDS.map((c) => W.seedOf(c.id, c.n)) }, { cases: SEEDS });

const A = (id, cls, extra = {}) => ({ id, class: cls, ...extra });
const G = (id, cls, abilities, select) => A(id, cls, select ? { abilities, select } : { abilities });

const PICK = [
  { label: 'single', a: A('a', 'NormalAttack'), kind: {} },
  { label: 'parallel-main', a: G('g', 'ParallelAttackGroup', [A('b', 'NormalAttack'), A('c', 'RangedAttack')], { method: 'parallel', main: 1 }), kind: {} },
  { label: 'parallel-class', a: G('g', 'ParallelAttackGroup', [A('b', 'NormalAttack'), A('c', 'Heal')]), kind: {} },
  { label: 'sequence', a: G('g', 'AttackGroup', [A('b', 'NormalAttack'), A('c', 'NormalAttack')], { method: 'sequence' }), kind: {} },
  { label: 'funnel', a: G('g', 'MultiFunnelRemoteAttack', [A('b', 'NormalAttack')]), kind: {} },
  { label: 'loop', a: G('g', 'RandomAttackGroup', [A('b', 'NormalAttack'), A('c', 'NormalAttack')], { method: 'loop' }), kind: {}, nth: 3 },
  { label: 'heal', a: G('g', 'RandomAttackGroup', [A('b', 'NormalAttack'), A('c', 'HealAttack')], { method: 'first' }), kind: { heal: true } },
  { label: 'ranged', a: G('g', 'RandomAttackGroup', [A('b', 'NormalAttack'), A('c', 'RangedAttack')], { method: 'first' }), kind: { ranged: true } },
  { label: 'blocked', a: G('g', 'AttackGroup', [
    A('b', 'NormalAttack', { node: 'X/BlockedRangedAttack' }),
    A('c', 'NormalAttack', { node: 'NormalAttack' })], { method: 'first' }), kind: { blocked: true } },
  { label: 'not-blocked', a: G('g', 'AttackGroup', [
    A('b', 'NormalAttack', { node: 'X/BlockedRangedAttack' }),
    A('c', 'NormalAttack', { node: 'NormalAttack' })], { method: 'first' }), kind: {} },
  { label: 'burst-skip', a: G('g', 'AttackGroup', [
    A('b', 'NormalAttack'), A('c', 'NormalAttack')], { method: 'loop', burst: 0 }), kind: {}, nth: 1 },
  { label: 'nested-depth', a: (() => {
    let inner = A('leaf', 'NormalAttack');
    for (let i = 0; i < 6; i++) inner = G('g' + i, 'AttackGroup', [inner], { method: 'first' });
    return inner;
  })(), kind: {} },
];
{
  // random + diffFromLast：同一个 mem 连续 5 次
  const group = G('gr', 'RandomAttackGroup', [A('a1', 'NormalAttack'), A('a2', 'NormalAttack'), A('a3', 'NormalAttack'), A('a4', 'NormalAttack')],
    { method: 'random', diffFromLast: true });
  const mem = new Map();
  const calls = [];
  for (let k = 0; k < 5; k++) {
    const seed = W.seedOf('char_1', k);
    calls.push({ seed, nth: k, picked: W.pickAttacks(group, {}, seed, 0, k, mem).map((x) => x.id) });
  }
  PICK.push({ label: 'random-diff', a: group, kind: {}, memCalls: calls });
}
{
  const cases = PICK.map((c) => {
    if (c.memCalls) {
      const mem = new Map();
      const calls = c.memCalls.map((call) => ({
        seed: call.seed, nth: call.nth,
        picked: W.pickAttacks(c.a, c.kind, call.seed, 0, call.nth, mem).map((x) => x.id),
      }));
      return { label: c.label, a: c.a, kind: c.kind, calls, mem: Object.fromEntries([...mem.entries()].map(([d, i]) => [d.id, i])) };
    }
    const seed = W.seedOf('char_1', c.nth || 0);
    return { label: c.label, a: c.a, kind: c.kind, calls: [{ seed, nth: c.nth || 0, picked: W.pickAttacks(c.a, c.kind, seed, 0, c.nth || 0, null).map((x) => x.id) }] };
  });
  add('vfxwiring.pick', { cases: cases.map((c) => ({ label: c.label, calls: c.calls, mem: c.mem })) }, { cases });
}

const MODES = [
  { name: 'Default', attack: {} }, { name: 'S2', attack: {} }, { name: 'S2[Down]', attack: {} },
  { name: 'S2(U)', attack: {} }, { name: 'S2(LR)', attack: {} }, { name: 'S3[D]', attack: {} },
  { name: 'S3[UP]', combat: {} }, { name: 'S2+[DOWN]', attack: {} }, { name: 'S4', combat: {} }, { name: 'S5', attack: null },
];
const MODE_CASES = [
  { name: 'S2', facing: 'DOWN', variantsOnly: false },
  { name: 'S2', facing: 'UP', variantsOnly: false },
  { name: 'S2', facing: 'LEFT', variantsOnly: false },
  { name: 'S2', facing: 'DOWN', variantsOnly: true },
  { name: 'S3', facing: 'DOWN', variantsOnly: false },
  { name: 'S3', facing: 'UP', variantsOnly: false },
  { name: 'S2+', facing: 'DOWN', variantsOnly: false },
  { name: 'S4', facing: 'RIGHT', variantsOnly: false },
  { name: 'S5', facing: 'DOWN', variantsOnly: false },
  { name: 'S9', facing: 'DOWN', variantsOnly: false },
  { name: 'Default', facing: 'DOWN', variantsOnly: true },
];
add('vfxwiring.mode', {
  modes: MODE_CASES.map((c) => {
    const m = W.modeVariant(MODES, c.name, c.facing, c.variantsOnly);
    return { name: c.name, facing: c.facing, variantsOnly: c.variantsOnly, out: m ? m.name : null };
  }),
}, { modes: MODES, cases: MODE_CASES });

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'checks', checks.length);
