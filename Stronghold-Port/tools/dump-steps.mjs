// tools/dump-steps.mjs
//
// shared/plugins/steps.js 的对拍：STEP_TICK / STEP_PER_TICK / stepOf / burstLimit / isStepKey。
// 用法：node tools/dump-steps.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'steps.dump.json');
const S = await import('../reference/app/shared/plugins/steps.js');
const OB = await import('../reference/app/shared/plugins/officialBounds.js');

// 与 C# 侧一致的最小官方快照：只有 PositiveMin 用到的表。
OB.installOfficialBounds({
  v: 1, bb: {}, fields: {}, bbMin: { interval: 0.03, atk_interval: 0.025, cost: 0.5 }, fieldMin: {}, text: {},
});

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

const constants = canon({ STEP_TICK: S.STEP_TICK, STEP_PER_TICK: S.STEP_PER_TICK });

const keyCases = [
  'interval', 'a.interval', 'a@interval', 'interval2', 'xinterval', '.interval', 'interval.', 'INTERVAL',
  'cost', 'a.cost', 'a@cost', 'cost2', 'xcost', '.cost', 'cost.', 'costly', 'coin_cnt', 'coin_cnt2',
  'period', 'a.period', 'a@period', 'periods', '', null, 5, true,
].map((key) => ({ key: key ?? null, out: canon(S.isStepKey(key)) }));

const values = [
  0, -1, 0.1, 0.03, 0.0299, 0.025, 0.02, 0.01, 0.003, 1 / 30, 0.00333, 2, 1e9,
  '0', '-1', '0.02', '0x10', ' 0.02 ', 'abc', '', '  ', 'Infinity', '-Infinity', true, false, null, [], [5],
  {},
];
const stepKeys = ['interval', 'atk_interval', 'cost', 'unknown'];
const steps = [];
for (const key of stepKeys) {
  for (const value of values) {
    steps.push({
      key, value: value === undefined ? null : value, hasFallback: false, fallback: null,
      out: canon(S.stepOf(key, value)),
    });
  }
}
const fallbacks = [[0.5, true], ['0.2', true], ['x', true], [null, true], [{}, true]];
const nanValues = ['abc', {}, [1, 2]];
for (const value of nanValues) {
  for (const [fb, has] of fallbacks) {
    steps.push({
      key: 'interval', value, hasFallback: has, fallback: fb,
      out: canon(has ? S.stepOf('interval', value, fb) : S.stepOf('interval', value)),
    });
  }
  steps.push({ key: 'interval', value, hasFallback: false, fallback: null, out: canon(S.stepOf('interval', value)) });
}

const burstValues = [null, 0, 5, 10, -1, 6.4, 64, 1000, '5', 'abc', true, false, 'Infinity', {}];
const bursts = burstValues.map((v) => ({
  value: v ?? null, out: canon(S.burstLimit(v)),
}));

const out = { constants, stepKeys: keyCases, steps, bursts };
const checks = [{ name: 'steps', out: canon(out), spec: out }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(out).length);
