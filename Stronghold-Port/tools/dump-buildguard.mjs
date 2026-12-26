// tools/dump-buildguard.mjs
//
// public/js/ui/buildGuard.js 的对拍：用注入的 fetch / reload / inMatch / 计时器驱动 startBuildGuard，逐次记录
// check() 的 status / build / known / stale，并核对 reload 与 onStale 的次数。模块无依赖，直接导入原文件。
// 用法：node tools/dump-buildguard.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/buildguard.dump.json');
const B = await import('../reference/app/public/js/ui/buildGuard.js');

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

const runGuard = async (script, matches) => {
  let i = 0;
  const reloads = [];
  const staleCalls = [];
  const g = B.startBuildGuard({
    fetchFn: async () => {
      const v = script[i++];
      if (v === '#throw') throw new Error('boom');
      if (v === '#bad') return { ok: false };
      if (v === '#nofield') return { ok: true, json: async () => ({}) };
      if (v === '#num') return { ok: true, json: async () => ({ build: 7 }) };
      return { ok: true, json: async () => ({ build: v }) };
    },
    reload: () => reloads.push(1),
    inMatch: () => !!matches.shift(),
    setInterval: () => 0,
    clearInterval: () => {},
    setTimeout: () => 0,
    clearTimeout: () => {},
    onStale: (info) => staleCalls.push({ build: info.build, known: info.known, waiting: info.waiting }),
  });
  await new Promise((r) => setImmediate(r));
  await new Promise((r) => setImmediate(r));
  const steps = [];
  for (let k = 0; k < script.length - 1; k++) {
    const r = await g.check();
    steps.push({ status: r.status, build: r.build ?? null, known: g.known(), stale: g.stale() });
    if (r.status === 'stopped') break;
  }
  return { steps, reloads: reloads.length, staleCalls, stale: g.stale(), known: g.known() };
};

const CASES = [
  [['b1', 'b1', 'b2', 'b2', 'b3'], []],
  [['b1', 'b2', 'b2', 'b2'], [true, false]],
  [['#bad', 'b1', '#throw', 'b2', 'x', 'b3', 'b3'], []],
  [['b1', 'b2', 'b3', 'b2', 'b2'], []],
  [['#bad', '#bad'], []],
  [['b1', '#nofield', 'b1'], []],
  [['b1', '#num', 'b1'], []],
  [['b1', 'b2', 'b2'], [true]],
];

const results = [];
for (const [script, matches] of CASES) results.push(await runGuard(script, matches.slice()));

const outs = {
  constants: [B.BUILD_CHECK_MS, B.BUILD_FETCH_TIMEOUT_MS, B.BUILD_CONFIRMATIONS],
  runs: results,
};

const checks = [{
  name: 'buildguard',
  out: canon(outs),
  spec: { cases: CASES },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
