// tools/dump-textnumber.mjs
//
// shared/plugins/textNumber.js + textPatterns.js 的对拍：计数短语表、textFinite / textCount（含官方上限）。
// 先 rememberOfficialBounds 一份合成原版表（tokens 描述里的「至多7只」「连续攻击十次」）。
// 用法：node tools/dump-textnumber.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'textnumber.dump.json');
const TN = await import('../reference/app/shared/plugins/textNumber.js');
const TP = await import('../reference/app/shared/plugins/textPatterns.js');
const OB = await import('../reference/app/shared/plugins/officialBounds.js');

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

const official = { tokens: { t1: { description: '至多7只 连续攻击十次' } } };
OB.rememberOfficialBounds(official);

const patterns = TP.TEXT_COUNT_PATTERNS.map((p) => ({ id: p.id, src: p.re.source, flags: p.re.flags }));

const NINES = '9'.repeat(400);
const mkRe = (c) => new RegExp(c.src, c.flags || '');

const finiteCases = [
  { text: null, src: '(\\d+)', fallback: 7 },
  { text: '攻击3次', src: '攻击(\\d+)次', fallback: 0 },
  { text: '连续攻击十次', src: '连续攻击(\\d+|[一二两三四五六七八九十])次', fallback: 0 },
  { text: '连续攻击99次', src: '连续攻击(\\d+|[一二两三四五六七八九十])次', fallback: 5 },
  { text: 'x', src: '攻击(\\d+)次', fallback: 5 },
  { text: 'x-5', src: 'x(-?\\d+)', fallback: 0 },
  { text: 'x' + NINES, src: 'x(\\d+)', fallback: 3 },
  { text: 'x' + NINES, src: 'x(\\d+)', fallback: 'NaN' },
  { text: 1.5, src: '(\\d+\\.\\d+)', fallback: 0 },
  { text: true, src: '(true)', fallback: 0 },
  { text: 'x0x10', src: 'x(0x10)', fallback: 0 },
  { text: '值 12.5%', src: '(\\d+(?:\\.\\d+)?)%', fallback: 1 },
  { text: '没有数字', src: '()', fallback: 2 },
];

const countCases = [
  { text: '至多99只', src: '至多(\\d+)只', fallback: 0, id: 'at-most-pack' },
  { text: '至多99只', src: '至多(\\d+)只', fallback: 0, id: 'nope' },
  { text: '至多7只', src: '至多(\\d+)只', fallback: 0, id: 'at-most-pack' },
  { text: '至多' + NINES + '只', src: '至多(\\d+)只', fallback: 0, id: 'at-most-pack' },
  { text: '至多-5只', src: '至多(-?\\d+)只', fallback: 0, id: 'at-most-pack' },
  { text: '无', src: '至多(\\d+)只', fallback: 99, id: 'at-most-pack' },
  { text: '无', src: '至多(\\d+)只', fallback: -3, id: 'at-most-pack' },
  { text: '无', src: '至多(\\d+)只', fallback: 'NaN', id: 'at-most-pack' },
  { text: '无', src: '至多(\\d+)只', fallback: 3.7, id: 'at-most-pack' },
  { text: '连续攻击十次', src: '连续攻击(\\d+|[一二两三四五六七八九十])次', fallback: 0, id: 'chain-attack' },
  { text: '至多99只', src: '至多(\\d+)只', fallback: 0, id: 'burst' },
  { text: '存在 4 名', src: '存在\\s*(\\d+)\\s*名', fallback: 2, id: 'exist-n' },
];

const finite = finiteCases.map((c) => ({
  name: JSON.stringify(c.text), text: c.text, src: c.src, flags: c.flags || '', fallback: c.fallback,
  out: canon(TN.textFinite(c.text, mkRe(c), c.fallback)),
}));
const count = countCases.map((c) => ({
  name: c.id + ' ' + JSON.stringify(c.text), text: c.text, src: c.src, flags: c.flags || '',
  fallback: c.fallback, id: c.id,
  out: canon(TN.textCount(c.text, mkRe(c), c.fallback, c.id)),
}));

const spec = { patterns, official, finite, count };
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'textnumber', spec }] }, null, 1));
console.log('wrote', OUT, 'patterns', patterns.length, 'finite', finite.length, 'count', count.length);
