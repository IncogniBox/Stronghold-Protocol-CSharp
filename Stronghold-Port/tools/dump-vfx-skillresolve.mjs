// tools/dump-vfx-skillresolve.mjs
//
// public/js/render/vfx/skills.js 的解析切片：unitKeyOf、skillIdsOf、tokenSkillRecord、skillRecordOf、resolveSkill。
// 用法：node tools/dump-vfx-skillresolve.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxskillresolve.dump.json');

const S = await import(pathToFileURL(resolve(ROOT, '..', '..', '上游', 'v0.4.2',
  'public/js/render/vfx/skills.js')).href);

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
const clone = (v) => JSON.parse(JSON.stringify(v));

const IDX = {
  units: {
    char_1: { kind: 'operator', skills: { sk_a: { skillId: 'sk_a', index: 0 }, sk_b: { skillId: 'sk_b', index: 1 } } },
    char_2: { kind: 'operator', skills: { sk_c: { skillId: 'sk_c' } } },
    'char_2_a': { kind: 'token', skills: { sktok_only: { skillId: 'sktok_only' } } },
    char_enemy: { kind: 'enemy', skills: {} },
    'plugin:my-mod:unit1': { kind: 'operator', skills: { 'sk_p': { skillId: 'sk_p' } } },
    char_3: { kind: 'token', skills: { a: {}, b: {} } },
  },
  skills: { sk_global: { skillId: 'sk_global' } },
  pluginUnits: { char_pm: 'plugin:my-mod:unit1' },
};

const CANDS = [
  { label: 'array', cands: ['nope', 'char_2_a', null, 5] },
  { label: 'suffix', cands: ['char_2_1'] },
  { label: 'single', cands: 'char_1' },
  { label: 'none', cands: ['zzz'] },
  { label: 'empty', cands: null },
];
add('vxsr.unitKey', { keys: CANDS.map((c) => S.unitKeyOf(IDX, c.cands)) }, { idx: IDX, cases: CANDS });

const SRECS = [
  { prefabId: 'SK_A', skillId: 'sk_a[2]' },
  { prefabId: null, skillId: 'Sk_B' },
  { prefabId: 'sk_a[2]', skillId: 'sk_a' },
  { skillId: null },
  null,
];
add('vxsr.ids', { ids: SRECS.map((r) => S.skillIdsOf(r)) }, { recs: SRECS });

const TOKEN_REC = {
  variants: {
    owner1: { skill: { skillType: 'MANUAL', index: 1, skillId: 'sktok_1', duration: 5 }, bySkill: { '2': { skill: { skillType: 'MANUAL', index: 2, skillId: 'sktok_2' } } } },
    owner2: { skill: { skillType: 'MANUAL', index: 1, skillId: 'sktok_1', duration: 7 } },
  },
  skill: { skillId: 'sktok_1', duration: 9 },
};
const SKILL_RECS = [
  { label: 'token-index', rec: TOKEN_REC, index: 2 },
  { label: 'token-noidx', rec: TOKEN_REC },
  { label: 'token-miss', rec: { variants: { o: { skill: { skillType: 'MANUAL', index: 0, skillId: 'other' } } }, skill: { skillId: 'sktok_1' } }, index: 1 },
  { label: 'list', rec: { skills: [{ index: 0, skillId: 'a' }, { index: 1, skillId: 'b' }] }, index: 1 },
  { label: 'skill', rec: { skill: { index: 2, skillId: 'c' } }, index: 2 },
  { label: 'skill-noindex', rec: { skill: { skillId: 'c' } }, index: 0 },
  { label: 'default', rec: { skills: [{ index: 0 }, { index: 1, isDefault: true }] } },
  { label: 'none', rec: null, index: 0 },
];
add('vxsr.records', {
  records: SKILL_RECS.map((c) => S.skillRecordOf(c.rec, c.index)),
  tokens: SKILL_RECS.slice(0, 3).map((c) => S.tokenSkillRecord(c.rec, c.index)),
}, { cases: SKILL_RECS });

const RESOLVES = [
  { label: 'by-fx-unit', rec: { fx: { unit: 'char_1' }, skills: [{ index: 0, skillId: 'sk_a' }] }, info: {} },
  { label: 'by-fx-unit-index', rec: { fx: { unit: 'char_1' }, skills: [{ index: 1, prefabId: 'sk_b' }] }, info: { diy: { skillIndex: 1 } } },
  { label: 'plugin-unit', rec: { charId: 'char_pm' }, info: {} },
  { label: 'explicit-key', rec: null, info: {}, unitKey: 'char_2' },
  { label: 'candidates', rec: { charId: 'char_2' }, info: { diy: { charId: 'char_2' } } },
  { label: 'no-unit', rec: null, info: {} },
  { label: 'mapping-slot', rec: { fx: { unit: 'char_1', skills: { '0': 'sk_global' } }, skills: [{ index: 0 }] }, info: {} },
  { label: 'mapping-id', rec: { fx: { unit: 'char_1', skills: { sk_b: 'sk_b' } }, skills: [{ index: 5, skillId: 'sk_b' }] }, info: {} },
  { label: 'token-skill', rec: null, info: { tokenSkill: 'sktok_only' }, unitKey: 'char_2_a' },
  { label: 'record-id', rec: { skills: [{ index: 0, skillId: 'sk_c' }] }, info: {}, unitKey: 'char_2' },
  { label: 'name', rec: null, info: { diy: { skillIndex: 0 } }, unitKey: 'char_2' },
  { label: 'token-only', rec: null, info: {}, unitKey: 'char_2_a' },
  { label: 'token-many', rec: null, info: {}, unitKey: 'char_3' },
  { label: 'enemy', rec: null, info: {}, unitKey: 'char_enemy' },
  { label: 'not-in-index', rec: { skills: [{ index: 0, skillId: 'sk_missing' }] }, info: {}, unitKey: 'char_2' },
  { label: 'no-skill', rec: null, info: {}, unitKey: 'char_2' },
];
add('vxsr.resolve', {
  resolves: RESOLVES.map((c) => S.resolveSkill(IDX, { info: c.info, rec: c.rec, unitKey: c.unitKey ?? null, skillIndex: c.skillIndex })),
}, { idx: IDX, cases: RESOLVES });

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'checks', checks.length);
