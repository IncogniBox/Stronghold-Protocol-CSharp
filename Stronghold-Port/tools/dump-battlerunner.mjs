// tools/dump-battlerunner.mjs
//
// battle/runner.js 的纯助手对拍：keepsState / compactHeld / ticksPerFrameCap / uniteLeftMark 与那几组常量。
// runner.js 本身 import net / store / sim 加载器，Node 里起不来，所以判据按源码逐字抄一份
// （fxForm 也按 shared/protocol.js 的判据写）。
// 用法：node tools/dump-battlerunner.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/battlerunner.dump.json');

const fxForm = (e) => {
  if (!Array.isArray(e) || e.length < 5 || e[0] !== 'fx') return undefined;
  const x = e[4];
  if (!x || typeof x !== 'object' || x.id === undefined || !Object.hasOwn(x, 'form')) return undefined;
  return x.form;
};

const CATCHUP_TICKS = 240;
const HELD_MAX = 3000;
const EV_SLICE = 15;
const RATE_MIN = 0.5;
const RATE_MAX = 4;
const RATE_STEPS = [1, 2, 3, 4];
const LOST_RESULT_CODES = ['DISCONNECTED', 'OFFLINE', 'TIMEOUT'];
const STATE_EV = new Set(['spawn', 'die', 'deploy', 'status', 'skill', 'leak']);

const keepsState = (x) => Array.isArray(x) && (STATE_EV.has(x[0]) || fxForm(x) !== undefined);

const compactHeld = (list) => {
  const last = new Map();
  list.forEach((x, i) => {
    if (x[0] === 'status') last.set(`s:${x[1]}:${x[2]}`, i);
    else if (x[0] === 'skill') last.set(`k:${x[1]}`, i);
  });
  return list.filter((x, i) => (x[0] === 'status' ? last.get(`s:${x[1]}:${x[2]}`) === i : x[0] === 'skill' ? last.get(`k:${x[1]}`) === i : true));
};

const ticksPerFrameCap = (speed) => Math.max(8, Math.ceil((Number(speed) || 2) * 4));
const uniteLeftMark = (b) => `${Number(b.killed) || 0}:${Number(b.leakedCount) || 0}:${Number(b.total) || 0}:${Array.isArray(b.enemies) ? b.enemies.length : 0}:${b.finished ? 1 : 0}`;

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const EVENTS = [
  ['spawn', 1], ['die'], ['deploy'], ['status', 1, 'stun'], ['skill', 1], ['leak', 1], ['atk'], ['dmg', 1], ['heal'],
  ['cast'], ['fx', 1, 2, 3, { id: 'e', form: 'f' }], ['fx', 1, 2, 3, { id: 'e' }], ['fx', 1, 2, 3], [], 'spawn', null,
];

const HELD = [
  ['status', 1, 'stun', true], ['skill', 1, 's1'], ['status', 1, 'stun', false], ['spawn', 7], ['status', 2, 'burn', true],
  ['skill', 1, 's2'], ['status', 1, 'stun', true], ['leak', 3], ['skill', 2, 's1'], ['fx', 1, 2, 3, { id: 'e', form: 'f' }],
  ['status', 2, 'burn', false], ['die', 7],
];

const SPEEDS = [null, 0, 1, 2, 3, 3.7, '3', '', true, 'x'];

const MARKS = [
  { killed: 3, leakedCount: 2, total: 10, enemies: [1, 2, 3, 4, 5], finished: false },
  { killed: 0, leakedCount: 0, total: 0, enemies: [], finished: true },
  { killed: '4', leakedCount: null, total: undefined, enemies: null, finished: 1 },
  { killed: 1.5, leakedCount: 2.5, total: 3.5, enemies: [1], finished: 0 },
];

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

const out = {
  constants: { CATCHUP_TICKS, HELD_MAX, EV_SLICE, RATE_MIN, RATE_MAX, RATE_STEPS, LOST_RESULT_CODES },
  keepsState: EVENTS.map(keepsState),
  compactHeld: compactHeld(HELD),
  caps: SPEEDS.map(ticksPerFrameCap),
  marks: MARKS.map(uniteLeftMark),
};

const spec = { events: EVENTS, held: HELD, speeds: SPEEDS, marks: MARKS };
const checks = [{ name: 'battlerunner', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
