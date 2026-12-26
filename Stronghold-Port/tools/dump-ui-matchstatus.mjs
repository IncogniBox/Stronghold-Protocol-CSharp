// tools/dump-ui-matchstatus.mjs
//
// public/js/ui/matchStatus.js 的纯逻辑对拍。
// 用法：node tools/dump-ui-matchstatus.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uimatchstatus.dump.json');
const S = await import('../reference/app/public/js/ui/matchStatus.js');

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

const CONFIG = {
  modes: { m1: { rounds: { 3: { levelMaxPlayTime: 90 }, 4: { levelMaxPlayTime: 0 } } } },
  bossOvertimeDrainPerSec: 2,
};
const PUBS = [
  { phase: 'FINAL_ASSAULT', modeId: 'm1', round: 3 },
  { phase: 'HIDDEN_CORE', modeId: 'm1', round: 4 },
  { phase: 'COMBAT', modeId: 'm1', round: 3 },
  null,
];
const DRAIN_CONFIGS = [null, {}, { bossOvertimeDrainPerSec: 0 }, { bossOvertimeDrainPerSec: 2 }, { bossOvertimeDrainPerSec: -1 }, { bossOvertimeDrainPerSec: '1' }];
const OT_CASES = [
  [{ phase: 'FINAL_ASSAULT', overtimeAt: 100000, deadline: 90000 }, 50000],
  [{ phase: 'FINAL_ASSAULT', overtimeAt: 100000, deadline: 90000 }, 69000],
  [{ phase: 'FINAL_ASSAULT', overtimeAt: 100000, deadline: 90000 }, 95000],
  [{ phase: 'FINAL_ASSAULT', overtimeAt: 100000 }, 95000],
  [{ phase: 'FINAL_ASSAULT', overtimeAt: 100000 }, 105500],
  [{ phase: 'HIDDEN_CORE', overtimeAt: '100000', deadline: 0 }, 105000],
  [{ phase: 'COMBAT', overtimeAt: 100000 }, 105000],
  [{ phase: 'FINAL_ASSAULT' }, 105000],
  [{ phase: 'FINAL_ASSAULT', overtimeAt: 0 }, 105000],
  [null, 105000],
];
const PAUSE_CASES = [
  [{ phase: 'COMBAT' }, { solo: true }],
  [{ phase: 'COMBAT' }, { solo: false }],
  [{ phase: 'COMBAT' }, { solo: true, alive: false }],
  [{ phase: 'COMBAT' }, { solo: true, done: true }],
  [{ phase: 'COMBAT', paused: true }, { solo: true, done: true }],
  [{ phase: 'PREP' }, { solo: true }],
  [null, { solo: true }],
];
const FROZEN = [
  [{ paused: true, pausedAt: 900 }, 1000, 950],
  [{ paused: true }, 1000, 950],
  [{ paused: true }, 1000, null],
  [{ paused: false }, 1000, 950],
  [null, 1000, 950],
];
const REMAINS = [[100000, 95000], [95000, 100000], [null, 1000], [0, 1000], ['x', 1000], [1000, 'x']];

const outs = {
  boss: PUBS.map((p) => S.bossLevelSeconds(p, CONFIG)),
  drain: DRAIN_CONFIGS.map((c) => S.overtimeDrainPerSec(c)),
  ot: OT_CASES.map(([p, n]) => S.overtimeState(p, n)),
  otWarn: [S.overtimeState({ phase: 'FINAL_ASSAULT', overtimeAt: 100000, deadline: 90000 }, 50000, { warnBefore: 100 }),
    S.overtimeState({ phase: 'FINAL_ASSAULT', overtimeAt: 100000 }, 105500, { perSec: 0 })],
  pause: PAUSE_CASES.map(([p, o]) => S.pauseAvailable(p, o)),
  isPaused: [{ paused: true }, { paused: 1 }, { paused: false }, null, {}].map((p) => S.isPaused(p)),
  intent: [S.pauseIntent(true), S.pauseIntent(false), S.pauseIntent(0), S.pauseIntent(null)],
  frozen: FROZEN.map(([p, n, s]) => S.frozenNow(p, n, s)),
  remain: REMAINS.map(([d, n]) => S.remainAt(d, n)),
};
const checks = [{
  name: 'uimatchstatus', out: canon(outs),
  spec: { config: CONFIG, pubs: PUBS, drainConfigs: DRAIN_CONFIGS, otCases: OT_CASES, pauseCases: PAUSE_CASES, frozen: FROZEN, remains: REMAINS },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
