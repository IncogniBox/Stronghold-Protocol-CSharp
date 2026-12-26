// tools/dump-hudlogic.mjs
//
// public/js/ui/hud.js 的纯助手对拍：capsuleFxKind / missTip / pendingLoss / ownLeaks / uniteRemaining / liveLp /
// pendingTip / tempInfo / TEMP_RULE / tempReadyReason。hud.js 顶层导入大量 UI 与 runner，这里按名字截函数 +
// 两行模块级常量，把 PHASE / t / N_ 注入。
// 用法：node tools/dump-hudlogic.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/hudlogic.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/hud.js'), 'utf8');
const { PHASE } = await import('../reference/app/shared/constants.js');
const { t, N_ } = await import('../reference/app/shared/i18n.js');
// 0.4 的 tempInfo / tempReadyReason 读 `data.get('config')` 的 `version.rules.equipHand`
// （规程装备栏：改看 `priv.stashCount`）；默认数据没有这一格，另造一份开着它的配置做分支用例。
const CONFIG = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data/config.json'), 'utf8'));
const EQUIP_CONFIG = { version: { rules: { equipHand: true } } };

const grab = (name) => {
  const key = 'function ' + name + '(';
  const at = SRC.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length - 1, depth = 0;
  for (; i < SRC.length; i++) {
    if (SRC[i] === '(') depth++;
    else if (SRC[i] === ')' && --depth === 0) { i++; break; }
  }
  const open = SRC.indexOf('{', i);
  let d2 = 0;
  for (let j = open; j < SRC.length; j++) {
    if (SRC[j] === '{') d2++;
    else if (SRC[j] === '}' && --d2 === 0) return SRC.slice(at, j + 1);
  }
  throw new Error('unbalanced ' + name);
};
const leakLine = SRC.split('\n').find((l) => l.startsWith('const LEAK_PHASES ='));
const tempLine = SRC.split('\n').find((l) => l.startsWith('export const TEMP_RULE ='));

const H = new Function('PHASE', 't', 'N_', 'data',
  [leakLine.replace(/^const /, 'const '), tempLine.replace(/^export /, ''),
    grab('capsuleFxKind'), grab('missTip'), grab('pendingLoss'), grab('ownLeaks'), grab('uniteRemaining'),
    grab('liveLp'), grab('pendingTip'), grab('tempInfo'), grab('tempReadyReason')].join('\n') +
  '\nreturn { capsuleFxKind, missTip, pendingLoss, ownLeaks, uniteRemaining, liveLp, pendingTip, tempInfo, tempReadyReason, TEMP_RULE };')(
  PHASE, t, N_, { get: (k) => (k === 'config' ? CONFIG : null) });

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

const PHASES = [null, 'ROUND_START', 'COMBAT', 'UNITE', 'PREP', 'SP_DRAFT', 'SETTLE', 'RESULT', 'weird'];
const PREVS = [null, 'ROUND_START', 'PREP'];
const MISSES = [[0], [3], [3, '甲'], [-1], [2, ''], ['4'], [2.7], [null]];
const LOSS = [[0], [3], [15], [3, 5], [3, 0], [3, '2'], [-2], ['x'], [7, null], [null]];
const LEAKS = [[0, 0], [2, 5], [5, 2], [null, 3], [2, null], ['4', 1], [-1, -2], [1.9, 3.7]];
const UNITE = [[0, 0], [0, 5], [5, 0], [null, 3], [3, null], [2.7, 4], [null, null], ['2', 1], [-1, 2]];
const BASES = [null, { round: 1, lp: 10, statsLeaks: 0 }, { round: 2, lp: 8, statsLeaks: 1 }];
const STATES = [
  { phase: 'COMBAT', round: 1, lp: 10, leaks: 0 },
  { phase: 'COMBAT', round: 1, lp: 10, leaks: 3 },
  { phase: 'COMBAT', round: 2, lp: 8, statsLeaks: 1, leaks: 2 },
  { phase: 'UNITE', round: 1, lp: 10, uniteLeft: 4 },
  { phase: 'UNITE', round: 1, lp: 10, uniteLeft: 0 },
  { phase: 'UNITE', round: 1, lp: 10 },
  { phase: 'COMBAT', round: 1, lp: 10, alive: false, leaks: 3 },
  { phase: 'PREP', round: 1, lp: 10, leaks: 3 },
  { phase: 'COMBAT', round: 1, lp: 'x' },
  { phase: 'COMBAT', round: 1, lp: 10, leaks: 20, cap: 5 },
  { phase: 'UNITE', round: 2, lp: 10, statsLeaks: 2, uniteLeft: 3 },
];
const TIPS = [
  [10, 0], [10, 3], [10, 12], [10, 3, { unite: true }], [10, 3, { unite: true, left: 6 }],
  [10, 3, { unite: true, left: 12, cap: 10 }], [10, 3, { cap: 3 }], [null, 3], [10, '2'],
];
const PRIVS = [
  null, {}, { temp: [] }, { temp: [{ kind: 'item' }] },
  { temp: [{ kind: 'chess' }, { kind: 'item' }, null, 'x'] },
  { temp: 'x' },
];

const outs = {
  tempRule: H.TEMP_RULE,
  capsule: PHASES.flatMap((p) => PREVS.map((prev) => H.capsuleFxKind(p, prev))),
  miss: MISSES.map(([n, name]) => H.missTip(n, name)),
  loss: LOSS.map(([l, c]) => (c === undefined ? H.pendingLoss(l) : H.pendingLoss(l, c))),
  own: LEAKS.map(([a, b]) => H.ownLeaks(a, b)),
  unite: UNITE.map(([a, b]) => H.uniteRemaining(a, b)),
  live: BASES.flatMap((b) => STATES.map((s) => H.liveLp(b, s))),
  tips: TIPS.map(([lp, p, o]) => (o === undefined ? H.pendingTip(lp, p) : H.pendingTip(lp, p, o))),
  temp: PRIVS.map((p) => H.tempInfo(p)),
  tempEquip: PRIVS.map((p) => H.tempInfo(p, EQUIP_CONFIG)),
  ready: PRIVS.map((p) => H.tempReadyReason(p)),
  readyEquip: PRIVS.map((p) => H.tempReadyReason(p, EQUIP_CONFIG)),
};

const checks = [{
  name: 'hudlogic',
  out: canon(outs),
  spec: { phases: PHASES, prevs: PREVS, misses: MISSES, loss: LOSS, leaks: LEAKS, unite: UNITE,
    bases: BASES, states: STATES, tips: TIPS, privs: PRIVS, config: CONFIG, equipConfig: EQUIP_CONFIG },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
