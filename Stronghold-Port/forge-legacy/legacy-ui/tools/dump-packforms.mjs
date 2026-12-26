// tools/dump-packforms.mjs
//
// shared/packForms.js 的对拍：常量 / 包增量安装（含第一方优先与包 id 排序）/ 合并入口 formsFor /
// roles 与 clip 循环的形状判定。
// 用法：node tools/dump-packforms.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'packforms.dump.json');
const P = await import('../reference/app/shared/packForms.js');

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
  if (v instanceof Set) return '{' + JSON.stringify('__set') + ':[' + [...v].sort().map(canon).join(',') + ']}';
  if (v instanceof RegExp) return '{' + JSON.stringify('__re') + ':' + canon(v.source + '/' + v.flags) + '}';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const jsonSafe = (v) => (v === undefined ? v : JSON.parse(JSON.stringify(v)));

const constants = {
  PACK_FORMS_KEY: P.PACK_FORMS_KEY,
  FORM_TABLES: P.FORM_TABLES,
  FORM_KIND_RE: P.FORM_KIND_RE,
  FORM_ROLE_KEYS: P.FORM_ROLE_KEYS,
  FORM_SPEC_KEYS: P.FORM_SPEC_KEYS,
  FORM_LOOP_KEYS: P.FORM_LOOP_KEYS,
};

const INSTALL_CASES = [
  { name: 'null', decl: null },
  { name: 'empty', decl: {} },
  { name: 'plain', decl: { spine_a: { walk: { change: 'c1', roles: { idle: 'i' } } } } },
  { name: 'wrapped', decl: { spine_a: { walk: { pack: 'pack_b', form: { change: 'x', roles: { idle: 'i' } } } } } },
  { name: 'mixed-order', decl: { spine_a: {
    z: { pack: 'b', form: { roles: { idle: 'ib' } } },
    a: { pack: 'a', form: { roles: { idle: 'ia' } } },
    m: { roles: { idle: 'im' } },
  } } },
  { name: 'first-party-overlap', decl: { enemy_1040_bombd: {
    bombed: { pack: 'p', form: { roles: { idle: 'i' } } },
    extra: { pack: 'p', form: { roles: { idle: 'j' } } },
  } } },
  { name: 'non-object-forms', decl: { spine_a: 'x', spine_b: null, spine_c: { walk: null } } },
  { name: 'pack-empty', decl: { spine_a: { walk: { pack: '', form: { roles: { idle: 'i' } } } } } },
  { name: 'pack-non-string', decl: { spine_a: { walk: { pack: 5, form: { roles: { idle: 'i' } } } } } },
  { name: 'spec-is-form', decl: { spine_a: { walk: { form: { roles: { idle: 'i' } } } } } },
];
const install = INSTALL_CASES.map((c) => {
  const decl = jsonSafe(c.decl);
  P.resetPackForms();
  const res = P.installPackForms(decl);
  const installed = P.installedPackForms();
  P.resetPackForms();
  return { name: c.name, decl, dropped: res.dropped, installed };
});

const FIRST = {
  spine_a: { walk: { roles: { idle: 'first' } }, run: { roles: { idle: 'run' } } },
};
const FORMS_CASES = [
  { name: 'no-decl-no-first', decl: null, first: null, spine: 'spine_a' },
  { name: 'decl-only', decl: { spine_a: { walk: { roles: { idle: 'p' } } } }, first: null, spine: 'spine_a' },
  { name: 'first-only', decl: null, first: FIRST, spine: 'spine_a' },
  { name: 'merge', decl: { spine_a: { jump: { roles: { idle: 'p' } } } }, first: FIRST, spine: 'spine_a' },
  { name: 'overlap-first-wins', decl: { spine_a: { walk: { roles: { idle: 'p' } } } }, first: FIRST, spine: 'spine_a' },
  { name: 'neither', decl: { spine_b: { walk: {} } }, first: FIRST, spine: 'spine_c' },
  { name: 'null-spine', decl: { spine_a: { walk: { roles: { idle: 'p' } } } }, first: FIRST, spine: null },
  { name: 'empty-spine', decl: { '': { walk: { roles: { idle: 'p' } } } }, first: FIRST, spine: '' },
  { name: 'numeric-spine', decl: { 5: { walk: { roles: { idle: 'p' } } } }, first: { 5: { walk: {} } }, spine: 5 },
];
const forms = FORMS_CASES.map((c) => {
  const decl = jsonSafe(c.decl), first = jsonSafe(c.first);
  P.resetPackForms();
  if (decl) P.installPackForms(decl);
  const out = P.formsFor(first, c.spine);
  P.resetPackForms();
  return { name: c.name, decl, first, spine: c.spine, out: out === undefined ? null : out, undefinedOut: out === undefined };
});

const ROLE_CASES = [
  null, 'x', [], {},
  { idle: 'i' },
  { idle: 'i', deploy: null },
  { idle: '' },
  { idle: 5 },
  { nope: 'x' },
  { idle: { begin: 'b', loop: 'l', end: 'e' } },
  { idle: { begin: 'b', via: 'v' } },
  { idle: {} },
  { idle: { begin: '', loop: 'l' } },
  { idle: { nope: 'x' } },
  { idle: { begin: null, loop: null } },
  { idle: null, move: null },
  { idle: { begin: 'b' }, move: 'm', die: { end: null } },
];
const roleCases = ROLE_CASES.map((roles) => ({ roles, out: P.checkFormRoles(roles) }));

const LOOP_CASES = [
  null, 'x', [], {},
  { begin: 'b' },
  { begin: null },
  { begin: 'b', loop: 'l', end: 'e', via: 'v' },
  { begin: 'b', nope: 'x' },
  { begin: '' },
  { begin: 5 },
  { begin: null, end: 'e' },
];
const loopCases = LOOP_CASES.map((v) => ({ v, where: 'roles.idle', out: P.checkLoopClip(v, 'roles.idle') }));

const spec = { constants, install, forms, roleCases, loopCases };
const outs = {
  constants: canon(constants), install: canon(install), forms: canon(forms),
  roleCases: canon(roleCases), loopCases: canon(loopCases),
};
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'packforms', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'install', install.length, 'forms', forms.length, 'outlen', canon(spec).length);
