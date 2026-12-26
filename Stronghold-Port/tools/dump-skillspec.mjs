// tools/dump-skillspec.mjs
//
// shared/plugins/skillSpec.js 的对拍：导出的键表 / 四份模式，以及 matchesSchema / validateSkillSpec
// 的边界矩阵。这是 0.4 shared/plugins 下唯一没有直接基线的模块（其余模块由各自夹具覆盖）。
// 用法：node tools/dump-skillspec.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/shared/plugins/skillSpec.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/skillspec.dump.json');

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
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const props = S.SKILL_SPEC_SCHEMA.properties;
const SCHEMAS = {
  grid: S.GRID_SCHEMA,
  mods: S.MODS_SCHEMA,
  flags: props.flags,
  trigger: props.trigger,
  targeting: props.targeting,
  attack: props.attack,
  skillSpec: S.SKILL_SPEC_SCHEMA,
};

// ---- matchesSchema 边界矩阵 ----
const CASES = [
  // GRID_SCHEMA：1024 项、每项 [-64,64] 的两个整数
  ['grid', [[0, 0], [1, -64], [2, 64]]],
  ['grid', []],
  ['grid', [[0]]],
  ['grid', [[0, 0, 0]]],
  ['grid', [[0, 65]]],
  ['grid', [[0, -65]]],
  ['grid', [[0, 1.5]]],
  ['grid', [[0, '1']]],
  ['grid', 'x'],
  ['grid', null],
  ['grid', {}],

  // MODS_SCHEMA：闭键、±1e9 的有限数
  ['mods', {}],
  ['mods', { atkFlat: 5 }],
  ['mods', { atkFlat: -1e9 }],
  ['mods', { atkFlat: 1e9 + 1 }],
  ['mods', { atkFlat: '5' }],
  ['mods', { atkFlat: 1.5 }],
  ['mods', { nope: 1 }],
  ['mods', JSON.parse('{"__proto__":1}')],
  ['mods', JSON.parse('{"toString":"x"}')],
  ['mods', null],
  ['mods', []],

  // flags：闭键、布尔
  ['flags', {}],
  ['flags', { stun: true }],
  ['flags', { stun: 1 }],
  ['flags', { nope: true }],
  ['flags', null],

  // trigger：规则字符串或带 rule 的对象
  ['trigger', 'DEFAULT'],
  ['trigger', 'MANUAL'],
  ['trigger', 'NOPE'],
  ['trigger', { rule: 'DEFAULT' }],
  ['trigger', { rule: 'DEFAULT', grid: [[0, 0]], allies: true, enemies: false, hpAtMost: 0.5 }],
  ['trigger', { rule: 'DEFAULT', hpAtMost: 1.5 }],
  ['trigger', { rule: 'DEFAULT', extra: 1 }],
  ['trigger', { rule: 'NOPE' }],
  ['trigger', { grid: [[0, 0]] }],
  ['trigger', null],
  ['trigger', 5],

  // targeting
  ['targeting', {}],
  ['targeting', { maxTargets: 1 }],
  ['targeting', { maxTargets: 0 }],
  ['targeting', { maxTargets: 100 }],
  ['targeting', { maxTargets: 101 }],
  ['targeting', { priority: 'boss' }],
  ['targeting', { priority: 'nope' }],
  ['targeting', { rangeGrid: [[0, 0]] }],
  ['targeting', { rangeExtend: 64 }],
  ['targeting', { rangeExtend: 65 }],
  ['targeting', { allInRange: true }],
  ['targeting', { allInRange: 1 }],

  // attack
  ['attack', {}],
  ['attack', { dmgType: 'phys' }],
  ['attack', { dmgType: 'nope' }],
  ['attack', { hits: 1 }],
  ['attack', { hits: 0 }],
  ['attack', { chain: { count: 2, falloff: 0.5, radius: 1, sluggish: 1 } }],
  ['attack', { chain: { count: 2, falloff: 1.5 } }],
  ['attack', { heal: { mode: 'multi', count: 2 } }],
  ['attack', { heal: { mode: 'nope' } }],
  ['attack', { onHitStatus: { key: 'stun', duration: 1 } }],
  ['attack', { onHitStatus: { key: 'stun' } }],
  ['attack', { onHitStatus: { key: 'nope', duration: 1 } }],
  ['attack', { onHitStatus: { key: 'stun', duration: 1, value: -5 } }],
  ['attack', { projectile: 'beam' }],
  ['attack', { projectile: 'nope' }],

  // skillSpec：kind 必填、additionalProperties=false
  ['skillSpec', { kind: 'duration' }],
  ['skillSpec', { kind: 'nope' }],
  ['skillSpec', {}],
  ['skillSpec', { kind: 'duration', duration: 1 }],
  ['skillSpec', { kind: 'duration', duration: -1 }],
  ['skillSpec', { kind: 'duration', ammo: 1 }],
  ['skillSpec', { kind: 'duration', ammo: 0 }],
  ['skillSpec', { kind: 'duration', activateOnDeploy: true }],
  ['skillSpec', { kind: 'duration', activateOnDeploy: 1 }],
  ['skillSpec', { kind: 'duration', mods: { atkFlat: 1 } }],
  ['skillSpec', { kind: 'duration', mods: { nope: 1 } }],
  ['skillSpec', { kind: 'duration', flags: { stun: true } }],
  ['skillSpec', { kind: 'duration', targeting: { maxTargets: 1 } }],
  ['skillSpec', { kind: 'duration', attack: { dmgType: 'arts' } }],
  ['skillSpec', { kind: 'duration', trigger: 'DEFAULT' }],
  ['skillSpec', { kind: 'duration', trigger: { rule: 'ALWAYS' } }],
  ['skillSpec', { kind: 'duration', extra: 1 }],
];

// ---- 解释器自身的分支（skillSpec 用不到、但 recordsSchema 等会用的 type / 边界）----
const SYNTH = [
  [{ type: 'string', minLength: 2, maxLength: 4 }, 'ab'],
  [{ type: 'string', minLength: 2, maxLength: 4 }, 'a'],
  [{ type: 'string', minLength: 2, maxLength: 4 }, 'abcde'],
  [{ type: 'string', pattern: '^[A-Za-z0-9_-]+$' }, 'a_b-1'],
  [{ type: 'string', pattern: '^[A-Za-z0-9_-]+$' }, 'a b'],
  [{ type: 'string', pattern: '^[A-Za-z0-9_-]+$' }, 'ab\n'],
  [{ type: 'string', pattern: '^a$' }, 'a'],
  [{ type: 'string', pattern: '^a$' }, 'a\n'],
  [{ type: 'null' }, null],
  [{ type: 'null' }, 0],
  [{ type: 'boolean' }, true],
  [{ type: 'boolean' }, 1],
  [{ type: 'integer', minimum: 0, maximum: 10 }, 5],
  [{ type: 'integer', minimum: 0, maximum: 10 }, 5.5],
  [{ type: 'integer', minimum: 0, maximum: 10 }, -1],
  [{ type: 'number', minimum: -1e9, maximum: 1e9 }, 1e9],
  [{ type: 'object', minProperties: 2 }, { a: 1, b: 2 }],
  [{ type: 'object', minProperties: 2 }, { a: 1 }],
  [{ type: 'object', additionalProperties: true, properties: { a: { type: 'number' } } }, { a: 1, b: 'x' }],
  [{ type: 'object', additionalProperties: false, properties: { a: { type: 'number' } } }, { a: 1, b: 'x' }],
  [{ type: 'object', required: ['a'] }, { a: 1 }],
  [{ type: 'object', required: ['a'] }, { b: 1 }],
  [{ anyOf: [{ type: 'string' }, { type: 'number' }] }, 'x'],
  [{ anyOf: [{ type: 'string' }, { type: 'number' }] }, 1],
  [{ anyOf: [{ type: 'string' }, { type: 'number' }] }, true],
  [{}, 'anything'],
  [{ type: 'array', minItems: 2, maxItems: 3 }, [1, 2]],
  [{ type: 'array', minItems: 2, maxItems: 3 }, [1]],
  [{ type: 'array', minItems: 2, maxItems: 3 }, [1, 2, 3, 4]],
];

// ---- validateSkillSpec：jsonProblems + 模式问题 ----
const VALIDATES = [
  [null, 'skillSpec'],
  [[], 'skillSpec'],
  ['x', 'skillSpec'],
  [{ kind: 'duration' }, 'skillSpec'],
  [{ kind: 'duration', duration: 1 }, 'a.b'],
  [{ kind: 'nope' }, 'skillSpec'],
  [{ kind: 'duration', mods: { atkFlat: 2e9 } }, 'skillSpec'],
  [{ kind: 'duration', mods: { atkFlat: 1, nope: 2 } }, 'skillSpec'],
  [{ kind: 'duration', attack: { onHitStatus: { key: 'stun' } } }, 'skillSpec'],
  [JSON.parse('{"kind":"duration","__proto__":{"x":1}}'), 'skillSpec'],
  [JSON.parse('{"kind":"duration","constructor":1}'), 'skillSpec'],
  [JSON.parse('{"kind":"duration","attack":{"dmgType":"phys","nested":{"__proto__":{}}}}'), 'skillSpec'],
];

const cases = CASES.map(([schema, val]) => ({ schema, val, out: S.matchesSchema(val, SCHEMAS[schema]) }));
const synthetic = SYNTH.map(([schema, val]) => ({ schema, val, out: S.matchesSchema(val, schema) }));
const validates = VALIDATES.map(([val, path]) => ({ val, path, out: S.validateSkillSpec(val, path) }));

const consts = {
  modKeys: S.MOD_KEYS,
  flagKeys: S.FLAG_KEYS,
  triggerRules: S.TRIGGER_RULES,
  gridSchema: S.GRID_SCHEMA,
  modsSchema: S.MODS_SCHEMA,
  skillSpecSchema: S.SKILL_SPEC_SCHEMA,
};

const checks = [{
  name: 'skillspec',
  out: canon({
    ...consts,
    cases: cases.map((c) => c.out),
    synthetic: synthetic.map((c) => c.out),
    validates: validates.map((v) => v.out),
  }),
  spec: { consts, cases, synthetic, validates },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'cases', cases.length, 'synthetic', synthetic.length, 'validates', validates.length);
