// tools/dump-ui-richtext.mjs
//
// public/js/ui/richText.js 的纯逻辑对拍（富文本解析、占位符、装备/盟约文本）。
// 用法：node tools/dump-ui-richtext.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uirichtext.dump.json');
const R = await import('../reference/app/public/js/ui/richText.js');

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

const TEXTS = [
  null, '', 'plain', 'a\nb', 'a\\nb', 'a\r\nb', 'a\rb',
  '<@ba.vup>+15%</>', '<$ba.stun>晕眩</> 停顿', '<@autochess.dgreen>3<@ba.kw>x</>y</>',
  '</> stray', '<获得时>x', '<在场6名不同【炎】干员>', 'a<@ba.vup>b</><@ba.vup>c</>',
  '<@ba.vup>unclosed', '<@' + 'x'.repeat(49) + '>', '<@ba.vup>x</>tail', '\n\n', '<$eb.key>x</>',
];
const CLS = [['ba.vup', false], ['ba.vup', true], ['ba.nope', false], [null, false], ['eb.key', false], ['x', true],
  ['ba.vdown', false], ['ba.rem', false], ['ba.acrem', false], ['ba.kw', false], ['ba.talpu', false],
  ['autochess.gray', false], ['autochess.dgreen', false], ['autochess.green', false], ['autochess.red', false],
  ['autochess.yellow', false], ['eb.danger', false]];

const PLACE = [
  [15, '0%'], [0.155, '0%'], [0.1234, '0.0%'], [0.1234, '0.00%'], [3.14159, '0.0000%'],
  [3.14159, '0.000000%'], [2.5, '0'], [-2.5, '0'], [-0.0, '0.0'], [-0.04, '0.0'], ['3', '0'],
  [null, '0'], [true, '0'], [NaN, '0'], ['abc', '0'], [12.345, '0.00'], [1.005, '0.00'],
  [7, 'x'], [7, 'x%'], [7, 5], [0.5, '0'], [1234567.891, '0.0000%'],
];
const FILL = [
  ['{0}', [5]], ['{0:0%}', [0.15]], ['{0:0.0%}', [0.1555]], ['{0} {1}', [1, 2]],
  ['{0} {5}', [1]], ['{0}', [null]], ['{0}', ['x']], ['{0:0}', [3.7], ['0.00']],
  ['{0:0.00}{1:0%}', [1.005, 0.5]], ['{10}', Array.from({ length: 11 }, (_, i) => i)],
  ['{} {a} {-1}', [1]], ['{0:x}', [2.5]], ['{0:abcdefghijklm}', [3]], [null, [1]],
  ['x{0}y{1:0}y', [0.25, 0.75, 9]],
];
const BONDS = [
  null, {},
  {
    effectDescRaw: '每层 +{0:0%}，最多 {1:0%}', descRaw: '基础 {0:0%}', desc: '备用',
    effectDescParams: [{ index: 0, base: 'atk_up', perStack: 'atk_up_per', format: '0%' },
      { index: 1, base: 'cap', format: '0%' }],
    bb: { atk_up: 0.01, atk_up_per: 0.005, cap: 0.8 },
  },
  {
    effectDescRaw: '概率 {0:0%}', effectDescParams: [{ index: 0, base: 'base_prob', perStack: 'prob_per' }],
    bb: { base_prob: 0.5, prob_per: 0.01 },
  },
  {
    effectDescRaw: '额外 {0}', effectDescParams: [{ index: 0, base: 'extra', perStep: 'per_layer' }],
    bb: { extra: 1, per_layer: 50 },
  },
  {
    effectDescRaw: '额外 {0} {1}', effectDescParams: [{ index: 0, base: 'extra', perStep: 'missing' },
      { index: 1, base: 'extra', perStack: null }],
    bb: { extra: 2 },
  },
  {
    effectDescRaw: '{0} {2}', effectDescParams: [{ index: 0, base: 'a' }, { index: 1, base: 'b' }, { index: '2', base: 'c' }],
    bb: { a: 1, b: 2, c: 3 },
  },
  { effectDesc: '无参数 {0}', desc: '说明 {0}', effectDescParams: [], bb: {} },
  { effectDescRaw: '上界 {0:0%}', effectDescParams: [{ index: 0, base: 'p', perStack: 'pp', cap: 'cap' }], bb: { p: 1.5, pp: 0.01, cap: 1.2 } },
  { effectDescRaw: '字符串 {0:0%}', effectDescParams: [{ index: 0, base: 's' }], bb: { s: '0.25' } },
];

const outs = {
  className: CLS.map(([c, t]) => R.rtClassName(c, t)),
  parsed: TEXTS.map((t) => R.parseRichText(t)),
  plain: TEXTS.map((t) => R.richTextPlain(t)),
  placeholder: PLACE.map(([v, f]) => R.formatPlaceholder(v, f)),
  fill: FILL.map(([s, vals, fmts]) => R.fillPlaceholders(s, vals, fmts)),
  bondEffect: [[0, 10, 200].map((l) => R.formatBondEffect(BONDS[2], l)), [0, 10, 100].map((l) => R.formatBondEffect(BONDS[3], l)),
    [0, 49, 100].map((l) => R.formatBondEffect(BONDS[4], l)), [-5, '5'].map((l) => R.formatBondEffect(BONDS[4], l)),
    R.formatBondEffect(BONDS[5], 3), R.formatBondEffect(BONDS[6], 3), R.formatBondEffect(BONDS[7], 1),
    R.formatBondEffect(BONDS[8], 100), R.formatBondEffect(BONDS[9], 4), R.formatBondEffect(null, 1),
    R.formatBondEffect({}, 1)],
};

const checks = [{
  name: 'richtext', out: canon(outs),
  spec: {
    texts: TEXTS, cls: CLS,
    // NaN 无法过 JSON：按字符串 "NaN" 给（Number("NaN") 仍是 NaN，行为一致）
    place: PLACE.map(([v, f]) => [typeof v === 'number' && !Number.isFinite(v) ? 'NaN' : v, f]),
    fill: FILL, bonds: BONDS,
  },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
