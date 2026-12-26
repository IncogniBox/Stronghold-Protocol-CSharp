// tools/dump-officialboundssnap.mjs
//
// shared/plugins/officialBounds.js 的快照出入口对拍：forget / export / installOfficialBounds / applyContentBounds
// 与它们背后的 officialBbMax / officialFieldMax / officialPositiveMin / officialBbRange。
// 这个模块可以直接 import（顶层只有常量），所以判据用**真函数**；每个用例之间用 forget 复位。
// 用法：node tools/dump-officialboundssnap.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import {
  forgetOfficialBounds, officialBoundsReady, exportOfficialBounds, installOfficialBounds, applyContentBounds,
  officialBbMax, officialFieldMax, officialPositiveMin, officialBbRange,
} from '../reference/app/shared/plugins/officialBounds.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'officialboundssnap.dump.json');

const SNAP = {
  v: 1,
  bb: { atk: 100, hp: 0, bad: -1, nan: null, bigger: 250 },
  fields: { range: 3 },
  bbMin: { atk: 5 },
  fieldMin: { range: 1 },
  text: { p1: 40 },
};

const CASES = [
  { name: 'not-installed', op: 'none' },
  { name: 'install-ok', op: 'install', snap: SNAP },
  { name: 'install-empty', op: 'install', snap: {} },
  { name: 'install-null', op: 'install', snap: null },
  { name: 'install-wrong-version', op: 'install', snap: { v: 2, bb: { atk: 100 } } },
  { name: 'apply-ok', op: 'apply', set: { bounds: SNAP } },
  { name: 'apply-missing', op: 'apply', set: {} },
  { name: 'apply-wrong-version', op: 'apply', set: { bounds: { v: 0 } } },
  { name: 'forget-then-ready', op: 'install-forget', snap: SNAP },
  { name: 'export-empty', op: 'export', snap: null },
  { name: 'export-installed', op: 'export', snap: SNAP },
];

const mapOf = (obj) => {
  const out = new Map();
  if (!obj || typeof obj !== 'object') return out;
  for (const [k, v] of Object.entries(obj)) if (typeof v === 'number' && Number.isFinite(v) && v >= 0) out.set(k, v);
  return out;
};

const probe = () => ({
  ready: officialBoundsReady(),
  bbAtk: officialBbMax('atk'),
  bbBad: officialBbMax('bad'),
  bbMissing: officialBbMax('nope'),
  field: officialFieldMax('range'),
  posMin: officialPositiveMin('atk'),
  range: officialBbRange('atk'),
  rangeTime: officialBbRange('attackInterval'),
});

const out = CASES.map((c) => {
  forgetOfficialBounds();
  if (c.op === 'install') installOfficialBounds(c.snap);
  else if (c.op === 'apply') applyContentBounds(c.set);
  else if (c.op === 'install-forget') { installOfficialBounds(c.snap); forgetOfficialBounds(); }
  const exported = c.op === 'export' ? exportOfficialBounds(c.snap ? { ...c.snap, bb: mapOf(c.snap.bb), fields: mapOf(c.snap.fields), bbMin: mapOf(c.snap.bbMin), fieldMin: mapOf(c.snap.fieldMin), text: mapOf(c.snap.text) } : null) : null;
  return { probe: probe(), exported };
});
forgetOfficialBounds();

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

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [{ name: 'officialboundssnap', spec: { cases: CASES, snap: SNAP }, out: canon(out) }],
}, null, 1));
console.log('wrote', OUT);
