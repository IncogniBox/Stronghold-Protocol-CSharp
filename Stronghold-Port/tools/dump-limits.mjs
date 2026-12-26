// tools/dump-limits.mjs
//
// shared/plugins/limits.js 的对拍：常量 / dataBound / boundedCount / isStepKey。
// 用法：node tools/dump-limits.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'limits.dump.json');
const L = await import('../reference/app/shared/plugins/limits.js');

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

const constants = canon({
  PLUGIN_SPAWN_ENTRIES: L.PLUGIN_SPAWN_ENTRIES,
  PLUGIN_SPAWN_TOTAL: L.PLUGIN_SPAWN_TOTAL,
  PLUGIN_ACTION_UNITS: L.PLUGIN_ACTION_UNITS,
  PLUGIN_OFFER_SLOTS: L.PLUGIN_OFFER_SLOTS,
  PLUGIN_OFFERS_MAX_WINDOW_SEC: L.PLUGIN_OFFERS_MAX_WINDOW_SEC,
  PLUGIN_OFFERS_PER_PLUGIN: L.PLUGIN_OFFERS_PER_PLUGIN,
  PLUGIN_TIMES_MAX: L.PLUGIN_TIMES_MAX,
  PLUGIN_GAIN_COUNT_MAX: L.PLUGIN_GAIN_COUNT_MAX,
  PLUGIN_GAIN_COUNT_KEYS: L.PLUGIN_GAIN_COUNT_KEYS,
  PLUGIN_BOUND_FACTOR: L.PLUGIN_BOUND_FACTOR,
  PLUGIN_BOUND_FLOOR: L.PLUGIN_BOUND_FLOOR,
});

const boundValues = [null, 0, 1, 5, 5.5, 6.4, 64, 100, -1, -100, '5', ' 5 ', 'abc', '', true, false, 'Infinity', {}];
const bounds = boundValues.map((v) => ({ v: v === undefined ? null : v, out: canon(L.dataBound(v)) }));

const countCases = [
  [5, 10, 0], [-5, 10, 0], [15, 10, 0], [2.5, 10, 0], ['5', 10, 0], ['abc', 10, 7], [null, 10, 7],
  [true, 10, 7], [false, 10, 7], [{}, 10, 7], [[], 10, 7], [[5], 10, 7], ['', 10, 7], [1e9, 10, 0],
];
const counts = countCases.map(([value, max, fallback]) => ({
  value, max, fallback, out: canon(L.boundedCount(value, max, fallback)),
}));

const keyCases = [
  'interval', 'a.interval', 'a@interval', 'interval2', 'xinterval', '.interval', 'interval.', 'INTERVAL',
  'cost', 'a.cost', 'a@cost', 'cost2', 'xcost', '.cost', 'cost.', 'costly', 'coin_cnt', 'coin_cnt2',
  'period', 'a.period', 'a@period', 'periods', '', null, 5, true,
].map((key) => ({ key: key === undefined ? null : key, out: canon(L.isStepKey(key)) }));

const out = { constants, bounds, counts, keys: keyCases };
const checks = [{ name: 'limits', out: canon(out), spec: out }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(out).length);
