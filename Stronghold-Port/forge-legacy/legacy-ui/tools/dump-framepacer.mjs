// tools/dump-framepacer.mjs
//
// public/js/render/framePacer.js 的逐位基线：给定回调时间戳序列，记录每一次「是否出画面」与帧间隔。
// C# 复算同一序列必须完全一致（含 null）。
// 用法：node tools/dump-framepacer.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/framepacer.dump.json');

const origError = console.error;
console.error = () => {};
const { FramePacer } = await import('../reference/app/public/js/render/framePacer.js');
console.error = origError;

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
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

/** 生成时间戳序列（确定性）：period 毫秒等间隔，可插入停顿。 */
function stamps(period, count, stalls = []) {
  const out = [];
  let ts = 0;
  for (let i = 0; i < count; i++) {
    if (i > 0) ts += period;
    const st = stalls.find((s) => s.at === i);
    if (st) ts += st.ms;
    out.push(ts);
  }
  return out;
}

/** 交替间隔（模拟抖动显示器）。 */
function jitterStamps(count, periods) {
  const out = [];
  let ts = 0;
  for (let i = 0; i < count; i++) {
    if (i > 0) ts += periods[(i - 1) % periods.length];
    out.push(ts);
  }
  return out;
}

function run(targetFps, tsList) {
  const fp = new FramePacer(targetFps);
  return tsList.map((ts) => {
    const dt = fp.frame(ts);
    return dt == null ? null : dt;
  });
}

const cases = [
  ['fps60_on60', 60, stamps(1000 / 60, 200)],
  ['fps60_on120', 60, stamps(1000 / 120, 200)],
  ['fps60_on144', 60, stamps(1000 / 144, 200)],
  ['fps30_on60', 30, stamps(1000 / 60, 200)],
  ['follow_screen', 0, stamps(1000 / 60, 120)],
  ['fps60_stall', 60, stamps(1000 / 60, 200, [{ at: 50, ms: 250 }, { at: 120, ms: 4000 }])],
  ['fps120_on60', 120, stamps(1000 / 60, 120)],
  ['fps60_jitter117', 60, jitterStamps(200, [8, 9])],
  ['fps60_jitter60', 60, jitterStamps(200, [16, 17])],
  ['fps30_on144', 30, stamps(1000 / 144, 200)],
];

for (const [name, fps, tsList] of cases) {
  add('pacer.' + name, run(fps, tsList), { fps, ts: tsList });
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
