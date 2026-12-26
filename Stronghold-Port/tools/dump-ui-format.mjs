// tools/dump-ui-format.mjs
//
// public/js/ui/gameLogic/format.js 的纯逻辑对拍。
// 用法：node tools/dump-ui-format.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uiformat.dump.json');
const F = await import('../reference/app/public/js/ui/gameLogic/format.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()]);
  if (v instanceof Set) return canon([...v]);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const SNAPS = [
  null,
  { killed: 3, resolved: 5, total: 9, dp: 12, boss: { hp: 40, max: 100 } },
  { killed: 0, total: 4, boss: { hp: 7, maxHp: 20 } },
  { killed: '2', total: 'x', boss: { hp: 'x', max: 10 } },
  { total: 4, boss: 5 },
];
const BOSSHP = [null, { hp: 50, max: 200 }, { hp: 3, maxHp: 4 }, { hp: 1, max: 0 }, { hp: 1 }, { hp: 'x', max: 3 }];
const FRACS = [null, 0, 0.005, 0.0004, 0.03, 0.099, 0.1, 0.105, 0.999, 1, 1.5];
const FLAGS = [[0, 1], [1, 1], [5, 4], [3, 5], [null, 2], ['7', 2], ['x', 1], [0.5, 8]];
const INTERVALS = [[100, 100], [100], [0.8, 128], [0, 100], [-1, 100], ['x', 100], [100, 0], [100, 'x']];
const NUMS = [0, 999, 12345, 99999, 100000, 250000, 1500000, 12345678, 123456789, 1e9, 2.5e12, -12345, -1500000, 'NaN', 'x', null, '1234.6'];
const GRIDS = [
  null,
  [],
  [[0, 0], [1, 0], [0, 1], [-1, -1]],
  [[0, 0], [0, 1], [0, 1], [2, -3]],
  [[0, 0], [0.5, 1.5], ['x', 2], [3]],
];

const outs = {
  status: F.STATUS_META,
  snap: SNAPS.map((s) => F.snapHud(s)),
  frac: BOSSHP.map((b) => F.bossFrac(b)),
  pct: FRACS.map((f) => F.bossPctText(f)),
  flag: FLAGS.map(([fl, bit]) => F.hasFlag(fl, bit)),
  interval: INTERVALS.map(([b, a]) => F.attackInterval(b, a)),
  num: NUMS.map((v) => F.fmtNum(v)),
  box: GRIDS.map((g) => F.rangeGridBox(g)),
  boxMirror: GRIDS.map((g) => F.rangeGridBox(g, true)),
};
const checks = [{
  name: 'uiformat', out: canon(outs),
  spec: { snaps: SNAPS, bossHp: BOSSHP, fracs: FRACS, flags: FLAGS, intervals: INTERVALS, nums: NUMS, grids: GRIDS },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
