// tools/dump-garrisonupgrades.mjs
//
// shared/garrisonUpgrades.js 的对拍：升级特质的持久计数 key 与下一次触发的增量（max_count 封顶增量）。
// 用法：node tools/dump-garrisonupgrades.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/garrisonupgrades.dump.json');

const U = await import('../reference/app/shared/garrisonUpgrades.js');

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
  const keys = Object.keys(v).filter((k) => v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const KEYS = [
  { g: { effectKey: 'SERVER_ADD_BOND_UPGRADE_LAYER' }, baseId: 'b1' },
  { g: { effectKey: 'SERVER_GAIN_FREE_REFRESH_UPGRADE_COUNT' }, baseId: 'char_x' },
  { g: { effectKey: 'OTHER' }, baseId: 'b1' },
  { g: {}, baseId: 'b1' },
  { g: null, baseId: 'b1' },
  { g: { effectKey: 'SERVER_ADD_BOND_UPGRADE_LAYER' }, baseId: null },
  { g: { effectKey: 'SERVER_ADD_BOND_UPGRADE_LAYER' }, baseId: '' },
];

const GIFTS = [
  { bb: { count: 2, delta_count: 1, n: 3 }, fired: 0 },
  { bb: { count: 2, delta_count: 1, n: 3 }, fired: 2 },
  { bb: { count: 2, delta_count: 1, n: 3 }, fired: 3 },
  { bb: { count: 2, delta_count: 1, n: 3 }, fired: 9 },
  { bb: { count: '2', delta_count: '1', n: '3' }, fired: '4' },
  { bb: { count: 2, delta_count: 1, n: 0 }, fired: 2.9 },
  { bb: { count: 2, delta_count: 1, n: 3, max_count: 5 }, fired: 30 },
  { bb: { count: 2, delta_count: 1, n: 3, max_count: '5' }, fired: 30 },
  { bb: { count: 2, delta_count: 1, n: 3, max_count: -1 }, fired: 2 },
  { bb: { count: -3, delta_count: 4, n: 1 }, fired: 1 },
  { bb: {}, fired: 1 },
  { bb: { count: 1, delta_count: 1, n: 2 }, fired: -4 },
  { bb: { count: 1, delta_count: 1, n: 2 }, fired: 2.5 },
  { bb: { count: 1, delta_count: 1, n: 2 }, fired: 'x' },
];

const keys = KEYS.map((c) => ({ g: c.g, baseId: c.baseId, out: U.garrisonUpgradeKey(c.g, c.baseId) }));
const gifts = GIFTS.map((c) => ({ bb: c.bb, fired: c.fired, out: U.nextGarrisonUpgrade(c.bb, { fired: c.fired }) }));

const out = { keys, gifts };
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [{ name: 'garrisonupgrades', spec: { keys: KEYS, gifts: GIFTS }, out: canon(out) }],
}, null, 1));
console.log('wrote', OUT, 'keys', keys.length, 'gifts', gifts.length);
