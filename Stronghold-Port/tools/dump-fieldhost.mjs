// tools/dump-fieldhost.mjs
//
// public/js/ui/fieldHost.js 的相机避让几何对拍：HUD_REM / hudPadding / hudBands / cornerBand。
// 原实现直接量 DOM，这里用假 document / getComputedStyle 注入同一批数值。
// 用法：node tools/dump-fieldhost.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/fieldhost.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/fieldHost.js'), 'utf8');

const grab = (name) => {
  const key = 'function ' + name + '(';
  const at = SRC.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length - 1, depth = 0;
  for (; i < SRC.length; i++) {
    if (SRC[i] === '(') depth++;
    else if (SRC[i] === ')' && --depth === 0) { i++; break; }
  }
  const open = SRC.indexOf('{', i);
  let d2 = 0;
  for (let j = open; j < SRC.length; j++) {
    if (SRC[j] === '{') d2++;
    else if (SRC[j] === '}' && --d2 === 0) return SRC.slice(at, j + 1);
  }
  throw new Error('unbalanced ' + name);
};
const lines = SRC.split('\n');
const a = lines.findIndex((l) => l.startsWith('export const HUD_REM'));
const b = lines.findIndex((l, i) => i >= a && l.trim() === '});');
const remBlock = lines.slice(a, b + 1).join('\n').replace(/^export /, '');

const FH = new Function('document', 'getComputedStyle',
  [remBlock, grab('hudPadding'), grab('cornerBand'), grab('hudBands')].join('\n') +
  '\nreturn { HUD_REM, hudPadding, hudBands, cornerBand };');

const fakeDom = (d = {}) => {
  const root = { classList: { contains: (c) => !!d.coarse && c === 'sp-coarse' } };
  const document = {
    documentElement: root,
    querySelector: (sel) => {
      if (sel === '.gm__field') return { getBoundingClientRect: () => ({ top: d.oy || 0 }) };
      if (sel === '.gm__hud') return { getBoundingClientRect: () => ({ top: d.hudTop || 0, bottom: d.hudBottom || 0 }) };
      return null;
    },
    querySelectorAll: () => (d.buttons || []).map((r) => ({ getBoundingClientRect: () => r })),
  };
  const getComputedStyle = (el) => ({
    fontSize: `${d.rem ?? 100}px`,
    getPropertyValue: (p) => (p === '--tap-min' ? String(d.tapMin ?? 0) : ''),
  });
  return { document, getComputedStyle };
};

const DOMS = [
  {},
  { rem: 40 },
  { rem: 120, oy: 40, hudTop: 60, hudBottom: 700 },
  { oy: 20, hudTop: 0, hudBottom: 500, coarse: true, tapMin: 44 },
  { buttons: [{ top: 980, height: 34 }], hudBottom: 1000 },
  { buttons: [{ top: 980, height: 34 }, { top: 940, height: 34 }], coarse: true, tapMin: 44, hudBottom: 1010 },
  { buttons: [{ top: 1000, height: 0 }] },
];
const KINDS = ['prep', 'bossPrep', 'boss', 'hidden', 'unite', 'normal', 'pen', null];
const SIZES = [{ width: 1920, height: 1080 }, { width: 756, height: 366 }, { width: 0, height: 0 }];
const SHOP_CASES = [null, true, false];
const pads = [];
const bands = [];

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

for (const d of DOMS) {
  const { document, getComputedStyle } = fakeDom(d);
  const F = FH(document, getComputedStyle);
  const bandsThis = [];
  for (const kind of KINDS) {
    for (const s of SIZES) {
      pads.push(F.hudPadding(kind, s));
      for (const shop of SHOP_CASES) bandsThis.push(F.hudBands(kind, s, shop === null ? null : { shop }));
    }
  }
  bands.push(bandsThis);
}
const rem = FH(fakeDom({}).document, fakeDom({}).getComputedStyle).HUD_REM;

const checks = [{
  name: 'fieldhost',
  out: canon({ rem, pads, bands }),
  spec: { doms: DOMS, kinds: KINDS, sizes: SIZES, shops: SHOP_CASES },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
