// tools/dump-identity.mjs
//
// shared/plugins/identity.js 的纯逻辑对拍（canonicalJson / simHashOf / contentHash）。
// 用法：node tools/dump-identity.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/identity.dump.json');
const I = await import('../reference/app/shared/plugins/identity.js');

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
const attempt = (fn) => { try { return { ok: fn() }; } catch (e) { return { error: String(e.message) }; } };

const CANON = [
  null, 5, -0, 0, 1.5, -2.25, 1e21, 'a"b', '中', '', true, false,
  [], [1, 'x', null, true], { b: 1, a: 2 }, { a: { z: 1, y: [2] } },
  { '中文': 1, a: 2 }, { '': 1, '-': 2 }, { arr: [true, { k: null }] },
];
const SIM = [
  { b: 'h2', a: 'h1' }, {}, [['b', 'h2'], ['a', 'h1']], [['a', '1'], ['a', '2']], { z: 1 },
];
const PARTS = [
  {}, { app: '0.3.0', sim: 'abc', data: { x: '1' } },
  { app: '0.3.0', sim: 'abc', data: { x: '1', y: '2' }, plugins: [{ id: 'p', version: '1', files: { a: 'h' } }],
    settings: { p: { k: 1 } } },
  { app: 'a', sim: 's', data: {}, i18n: { en: 'h', fr: { sha256: 'k' }, x: 5, y: {} } },
  { app: 'a', sim: 's', data: {}, i18n: [] },
  { app: 'a', sim: 's', data: {}, rules: {} },
  { app: 'a', sim: 's', data: {}, rules: { 'shopBias': 'bondBias' } },
  { app: 'a', sim: 's', data: {}, rules: [] },
];

const outs = {
  version: I.CONTENT_HASH_VERSION, urlDigits: I.CS_URL_DIGITS, shortDigits: I.CS_SHORT_DIGITS,
  isHash: ['a'.repeat(64), 'A'.repeat(64), 'a'.repeat(63), null, 5].map((x) => I.isContentHash(x)),
  urlPart: ['a'.repeat(64), 'short', null].map((x) => I.csUrlPart(x)),
  canon: CANON.map((x) => attempt(() => I.canonicalJson(x))),
  sim: SIM.map((x) => attempt(() => I.simHashOf(x))),
  input: PARTS.map((p) => I.contentHashInput(p)),
  hash: PARTS.map((p) => I.contentHashOf(p)),
};

const checks = [{
  name: 'identity', out: canon(outs),
  spec: { canon: CANON, sim: SIM, parts: PARTS },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
