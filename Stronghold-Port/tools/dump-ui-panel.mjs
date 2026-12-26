// tools/dump-ui-panel.mjs
//
// public/js/ui/gameLogic/panel.js 的纯逻辑对拍。
// 用法：node tools/dump-ui-panel.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uipanel.dump.json');
const P = await import('../reference/app/public/js/ui/gameLogic/panel.js');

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

const rect = (l, r, t, b) => ({ left: l, right: r, top: t, bottom: b });
const slotsFor = (vp, rem) => P.panelSlots(vp, rem);

const SLOT_CASES = [
  [null, 100, false], [{ width: 1920, height: 1080 }, 16, false], [{ width: 1920, height: 1080 }, 16, true],
  [{ width: 800, height: 600, left: 12, top: 34 }, 12.5, false], [{ width: 0, height: -5 }, 0, true],
  [{ width: '800', height: '600' }, -2, false], [{ width: 360, height: 200 }, 16, true],
];
const SIDES = [
  [null, null, 16],
  [rect(0, 100, 0, 100), null, 16],
  [null, { width: 1920, height: 1080 }, 16],
  [rect(0, 10, 0, 10), { width: 1920, height: 1080 }, 16],
  [rect(10, 400, 10, 400), { width: 1920, height: 1080 }, 16],
  [rect(1500, 2000, 10, 300), { width: 1920, height: 1080 }, 16],
  [rect(10, 1800, 10, 400), { width: 1920, height: 1080 }, 16],
];
const PLACE_CASES = [
  [null, null, 100, null],
  [null, { width: 1920, height: 1080 }, 16, 'left'],
  [null, { width: 1920, height: 1080 }, 16, 'right'],
  [rect(0, 10, 0, 10), { width: 1920, height: 1080 }, 16, null],
  [rect(80, 200, 30, 200), { width: 1920, height: 1080 }, 16, 'left'],
  [rect(80, 200, 30, 200), { width: 1920, height: 1080 }, 16, 'right'],
  [rect(0, 1900, 0, 1080), { width: 1920, height: 1080 }, 16, 'left'],
  [rect(1400, 1900, 20, 200), { width: 1920, height: 1080 }, 16, 'waiting'],
];

const outs = {
  slotCases: SLOT_CASES.map(([vp, rem, shop]) => P.panelSlots(vp, rem, { shopOpen: shop })),
  sides: SIDES.map(([uf, vp, rem]) => P.panelSide(uf, vp ? P.panelSlots(vp, rem) : null)),
  places: PLACE_CASES.map(([uf, vp, rem, card]) => P.bondPopupPlace(uf, vp, rem, card)),
};
const checks = [{ name: 'uipanel', out: canon(outs), spec: { slotCases: SLOT_CASES, sides: SIDES, placeCases: PLACE_CASES } }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
