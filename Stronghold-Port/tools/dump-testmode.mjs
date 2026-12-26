// tools/dump-testmode.mjs
//
// shared/testMode.js 的对拍：常量 / isTestCommand / guardTestMessage / parseTestArgs。
// 用法：node tools/dump-testmode.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'testmode.dump.json');
const T = await import('../reference/app/shared/testMode.js');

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

const constants = {
  TEST_FUNDS_MAX: T.TEST_FUNDS_MAX,
  TEST_LP_MAX: T.TEST_LP_MAX,
  TEST_TEAM_LP_MAX: T.TEST_TEAM_LP_MAX,
  TEST_LAYERS_MAX: T.TEST_LAYERS_MAX,
  TEST_SHOP_SLOTS_MAX: T.TEST_SHOP_SLOTS_MAX,
  TEST_ROUND_MAX: T.TEST_ROUND_MAX,
  TEST_RATE_COUNT: T.TEST_RATE_COUNT,
  TEST_RATE_WINDOW_MS: T.TEST_RATE_WINDOW_MS,
  TEST_LOG_CAP: T.TEST_LOG_CAP,
  TEST_PUBLIC_LOG: T.TEST_PUBLIC_LOG,
  TEST_COMMANDS: T.TEST_COMMANDS,
  TEST_PHASES: T.TEST_PHASES,
};

const isCmd = [null, '', 'funds', 'nope', 5, 'FUNDS'].map((v) => ({ v, out: T.isTestCommand(v) }));

const LONG = 'x'.repeat(65);
const GUARD_CASES = [
  null, 'x', {}, { t: 'g.ping' },
  { t: 'g.test' },
  { t: 'g.test', cmd: 'funds', args: { amount: 5 } },
  { t: 'g.test', cmd: 'nope', args: {} },
  { t: 'g.test', cmd: 5 },
  { t: 'g.test', cmd: LONG },
  { t: 'g.test', cmd: 'funds', oversize: 'BAD_TARGET' },
  { t: 'g.test', cmd: 'nope', oversize: 'BAD_MSG' },
  { t: 'g.test', cmd: 'funds', args: { s: LONG } },
  { t: 'g.test', cmd: 'funds', args: { a: { b: { c: { d: { e: { f: 1 } } } } } } },
  { t: 'g.test', cmd: 'funds', args: new Array(17).fill(1) },
  { t: 'g.test', cmd: 'funds', args: { a: 1, b: 2, c: 3, d: 4, e: 5, f: 6, g: 7, h: 8, i: 9 } },
  { t: 'g.test', cmd: 'funds', args: {}, extra: 1 },
  { t: 'g.test', cmd: 'funds', args: {}, rid: 1 },
  { t: 'g.test', cmd: 'funds', args: {}, rid: 1, oversize: 'x' },
  { t: 'g.test', cmd: null },
  { t: 'g.test', cmd: 'funds', args: { a: 1, b: 2, c: 3, d: 4, e: 5, f: 6, g: 7, h: 8 } },
  { t: 'g.test', cmd: 'funds', args: { [LONG]: 1 } },
  { t: 'g.test', cmd: 'funds', args: [1, 2, 3] },
];
const guard = GUARD_CASES.map((msg) => ({ msg, out: T.guardTestMessage(msg) }));

const PARSE_CASES = [
  ['nope', undefined],
  ['funds', undefined], ['funds', {}], ['funds', { amount: 0 }], ['funds', { amount: 99999 }],
  ['funds', { amount: 100000 }], ['funds', { amount: -1 }], ['funds', { amount: 1.5 }], ['funds', { amount: '5' }],
  ['funds', { other: 1 }], ['funds', 'x'], ['funds', null], ['funds', { amount: 1, x: 2 }],
  ['chess', { id: 'c1' }], ['chess', { id: '' }], ['chess', { id: '__proto__' }], ['chess', { id: 'a'.repeat(65) }],
  ['chess', { id: '中文' }], ['chess', { id: 5 }], ['chess', {}],
  ['item', { id: 'i_1' }], ['bounty', { enemyKey: 'e_1' }], ['bounty', { id: 'e_1' }],
  ['token', { id: 't', ownerUid: 1 }], ['token', { id: 't', ownerUid: 0 }], ['token', { id: 't' }],
  ['token', { id: 't', ownerUid: 2147483648 }], ['token', { id: 't', ownerUid: 2147483647 }],
  ['lp', { value: 0 }], ['lp', { value: 999 }], ['lp', { value: 1000 }],
  ['hp', { value: 1e9 }], ['hp', { value: 1e9 + 1 }],
  ['teamLp', { value: 9999 }], ['teamLp', { value: 10000 }],
  ['round', { round: 1 }], ['round', { round: 99 }], ['round', { round: 100 }], ['round', { round: 0 }],
  ['phase', { name: 'advance' }], ['phase', { name: 'nope' }], ['phase', { name: 1 }],
  ['shop', { slots: [{ kind: 'chess', id: 'c' }] }],
  ['shop', { slots: [{ kind: 'item', id: 'i' }] }],
  ['shop', { slots: [] }],
  ['shop', { slots: new Array(13).fill({ kind: 'chess', id: 'c' }) }],
  ['shop', { slots: [{ kind: 'x', id: 'c' }] }],
  ['shop', { slots: [{ kind: 'chess', id: '' }] }],
  ['shop', { slots: [{ kind: 'chess', id: 'c', extra: 1 }] }],
  ['shop', { slots: [{ kind: 'chess' }] }],
  ['shop', { slots: ['x'] }],
  ['shop', { slots: 'x' }],
  ['timers', { on: true }], ['timers', { on: false }], ['timers', { on: 1 }], ['timers', {}],
  ['bond', { id: 'b', layers: 0 }], ['bond', { id: 'b', layers: 999 }], ['bond', { id: 'b', layers: 1000 }],
  ['bond', { id: 'b', layers: 1, count: 99 }], ['bond', { id: 'b', layers: 1, count: 100 }], ['bond', { id: 'b' }],
  ['strategy', { id: 's' }], ['strategy', { id: 's', resetLp: true }], ['strategy', { id: 's', resetLp: 1 }],
  ['strategy', {}],
  ['level', undefined], ['level', {}], ['level', { x: 1 }],
  ['choice', { idx: 0 }], ['choice', { idx: 5 }], ['choice', { idx: 6 }], ['choice', { idx: 1, choiceId: 'c' }],
  ['choice', { idx: 1, choiceId: '' }], ['choice', { idx: -1 }], ['choice', 'x'],
];
const parse = PARSE_CASES.map(([cmd, args]) => ({
  cmd, args: args === undefined ? null : args, hasArgs: args !== undefined,
  out: T.parseTestArgs(cmd, args),
}));

const spec = { constants, isCmd, guard, parse };
const outs = { constants: canon(constants), isCmd: canon(isCmd), guard: canon(guard), parse: canon(parse) };
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'testmode', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'guard', guard.length, 'parse', parse.length, 'outlen', canon(spec).length);
