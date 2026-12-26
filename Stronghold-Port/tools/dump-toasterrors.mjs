// tools/dump-toasterrors.mjs
//
// public/js/ui/toasts.js 的 describeError 对拍：假 ERR_TEXT（真表）、恒等 N_、简单插值 t、假 catalog / pluginName。
// 用法：node tools/dump-toasterrors.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/toasterrors.dump.json');
const TOASTS = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/toasts.js'), 'utf8');
const CONSTS = readFileSync(resolve(ROOT, 'reference/app/shared/constants.js'), 'utf8');

const grab = (src, name) => {
  const key = 'function ' + name + '(';
  const at = src.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length - 1, depth = 0;
  for (; i < src.length; i++) {
    if (src[i] === '(') depth++;
    else if (src[i] === ')' && --depth === 0) { i++; break; }
  }
  const open = src.indexOf('{', i);
  let d2 = 0;
  for (let j = open; j < src.length; j++) {
    if (src[j] === '{') d2++;
    else if (src[j] === '}' && --d2 === 0) return src.slice(at, j + 1);
  }
  throw new Error('unbalanced ' + name);
};
const grabConstObject = (src, prefix) => {
  const at = src.indexOf(prefix);
  if (at < 0) throw new Error('missing ' + prefix);
  const open = src.indexOf('{', at);
  let d = 0;
  for (let j = open; j < src.length; j++) {
    if (src[j] === '{') d++;
    else if (src[j] === '}' && --d === 0) return src.slice(at, j + 1) + ';';
  }
  throw new Error('unbalanced ' + prefix);
};

const ERR_TEXT = new Function('N_', grabConstObject(CONSTS, 'export const ERR_TEXT').replace('export ', '') + '\nreturn ERR_TEXT;')((s) => s);
const t = (id, prms) => String(id).replace(/\{(\w+)\}/g, (m, k) => (prms && k in prms ? String(prms[k]) : m));
const describeError = new Function('t', 'ERR_TEXT', 'N_', 'catalog', 'pluginName',
  grab(TOASTS, 'describeError') + '\nreturn describeError;')(
  t, ERR_TEXT, (s) => s,
  { get: () => ({ plugins: [{ id: 'acme-pack', name: 'Acme' }] }) },
  (p) => p.name);

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') {
    const buf = new ArrayBuffer(8), f = new Float64Array(buf), u = new BigUint64Array(buf);
    f[0] = v;
    return '0x' + u[0].toString(16).padStart(16, '0');
  }
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const CASES = [
  null, '', 'BAD_TILE', 'XYZ', 0, false, {},
  { code: 'NO_FUNDS' },
  { code: 'PLUGIN_RULE_CONFLICT', detail: 'PLUGIN_RULE_CONFLICT shopBias: acme-pack and missing-plugin set shop.bias' },
  { code: 'PLUGIN_RULE_CONFLICT', detail: 'PLUGIN_RULE_CONFLICT nope: acme-pack and missing-plugin set x' },
  { code: 'PLUGIN_RULE_CONFLICT', detail: 'bad detail' },
  { code: 'PLUGIN_RULE_CONFLICT', detail: 'PLUGIN_RULE_CONFLICT unequip: ab and cd set ' },
  { message: 'boom' },
  { msg: 'msg text' },
  { code: 'UNKNOWN', message: 'm' },
  { code: 'NO_FUNDS', message: 'm' },
  { code: 0, msg: 'fallback msg' },
  { code: '', message: '' },
];

const outs = CASES.map((e) => describeError(e));
const checks = [{ name: 'toasterrors', out: canon(outs), spec: { cases: CASES } }];
mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
