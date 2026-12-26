// tools/dump-ui.mjs
//
// shared/plugins/ui.js 的第一面对拍：常量 / 意图 / 消息校验 / 限流 / 存储 / 槽位 / 高度 / 通知 / 宿主消息。
// 用法：node tools/dump-ui.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'ui.dump.json');
const U = await import('../reference/app/shared/plugins/ui.js');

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
  UI_SLOTS: U.UI_SLOTS,
  UI_API: U.UI_API,
  UI_FRAME_CSP: U.UI_FRAME_CSP,
  UI_LIMITS: U.UI_LIMITS,
  UI_ERRORS: U.UI_ERRORS,
  UI_PLUGIN_MESSAGES: U.UI_PLUGIN_MESSAGES,
  UI_HOST_MESSAGES: U.UI_HOST_MESSAGES,
});

const intentTypes = [
  'hello', 'ping', 'room.join', 'room.', 'room.A', 'g.x', 'b.progress', 'b.snap', 'b.',
  'room.1x', 'x.hello', 'hello ', ' hello', 'g.', 'G.x', '', 5, null, true,
].map((value) => ({ value: value === undefined ? null : value, out: canon(U.isIntentType(value)) }));

let deep = { x: 1 };
for (let i = 0; i < 10; i++) deep = { a: deep };
const intentValues = [
  null, 5, 'x', [], [1, 'g.x'], {}, { a: 1 }, { 'g.play': 1 }, { t: 'b.snap' }, { t: 'g.play' },
  { t: 'b.progress' }, { t: 5 }, { x: { y: { 'room.join': 1 } } }, { ['__proto__']: 1 },
  { constructor: 1 }, { prototype: 1 }, deep, { b: { 'b.snap': 1 } },
];
const intents = intentValues.map((value) => ({ value, out: canon(U.isMatchIntent(value)) }));

const pluginMsgCases = [
  null, 5, [], 'x',
  { v: 1, t: 'ready' },
  { v: 1, t: 'ready', x: 1 },
  { v: 2, t: 'ready' },
  { t: 'ready' },
  { v: 1, t: 'slot', slot: 'hud.right' },
  { v: 1, t: 'slot', slot: 'bad.slot' },
  { v: 1, t: 'slot' },
  { v: 1, t: 'resize', height: 100 },
  { v: 1, t: 'resize', height: '100' },
  { v: 1, t: 'resize', height: null },
  { v: 1, t: 'notice', text: 'hi' },
  { v: 1, t: 'notice', text: 5 },
  { v: 1, t: 'stats', unitId: 5 },
  { v: 1, t: 'stats', unitId: 5, fieldId: 'hp' },
  { v: 1, t: 'stats', unitId: 1.5 },
  { v: 1, t: 'stats', unitId: 5, fieldId: 5 },
  { v: 1, t: 'stats', unitId: 5, fieldId: null },
  { v: 1, t: 'storage', op: 'keys' },
  { v: 1, t: 'storage', op: 'get', key: 'a' },
  { v: 1, t: 'storage', op: 'get' },
  { v: 1, t: 'storage', op: 'set', key: 'a', value: 5 },
  { v: 1, t: 'storage', op: 'set', key: 'a' },
  { v: 1, t: 'storage', op: 'delete', key: 'a' },
  { v: 1, t: 'storage', op: 'nope' },
  { v: 1, t: 'storage', op: 'keys', key: 5 },
  { v: 1, t: 'storage', op: 'get', key: 5 },
  { v: 1, t: 'ready', 'g.play': 1 },
  { v: 1, t: 'storage', op: 'set', key: 'a', value: { 'g.play': 1 } },
  { v: 1, t: 'notice', text: 'x'.repeat(9000) },
  { v: 1, t: 'notice', text: 'x'.repeat(8000) },
];
const pluginMsgs = pluginMsgCases.map((raw) => ({ raw, out: canon(U.validatePluginMessage(raw)) }));

const rateCases = [
  { rate: 20, burst: 5, ops: [
    { op: 'allow', id: 'a', now: 0 }, { op: 'allow', id: 'a', now: 0 }, { op: 'allow', id: 'a', now: 0 },
    { op: 'allow', id: 'a', now: 0 }, { op: 'allow', id: 'a', now: 0 }, { op: 'allow', id: 'a', now: 0 },
    { op: 'allow', id: 'a', now: 50 }, { op: 'allow', id: 'a', now: 50 },
    { op: 'allow', id: 'b', now: 50 }, { op: 'reset', id: 'a' }, { op: 'allow', id: 'a', now: 50 },
  ] },
  { rate: 2, burst: 1, ops: [
    { op: 'allow', id: 'x', now: 1000 }, { op: 'allow', id: 'x', now: 1500 },
    { op: 'allow', id: 'x', now: 2000 }, { op: 'allow', id: 'x', now: 5000 },
  ] },
];
const rates = rateCases.map((c) => {
  let clock = 0;
  const l = U.createRateLimiter({ rate: c.rate, burst: c.burst, now: () => clock });
  const out = [];
  for (const o of c.ops) {
    if (o.op === 'reset') { l.reset(o.id); out.push(null); }
    else { clock = o.now; out.push(l.allow(o.id)); }
  }
  return { rate: c.rate, burst: c.burst, ops: c.ops, out: canon(out) };
});

const noticeCases = [
  { intervalMs: 2000, ops: [
    { op: 'allow', id: 'p', text: 'a', now: 0 }, { op: 'allow', id: 'p', text: 'a', now: 100 },
    { op: 'allow', id: 'p', text: 'b', now: 200 }, { op: 'allow', id: 'p', text: 'b', now: 300 },
    { op: 'allow', id: 'p', text: 'c', now: 2000 }, { op: 'reset', id: 'p' },
    { op: 'allow', id: 'p', text: 'd', now: 2001 },
  ] },
];
const noticeRates = noticeCases.map((c) => {
  let clock = 0;
  const l = U.createNoticeLimiter({ intervalMs: c.intervalMs, now: () => clock });
  const out = [];
  for (const o of c.ops) {
    if (o.op === 'reset') { l.reset(o.id); out.push(null); }
    else { clock = o.now; out.push(l.allow(o.id, o.text)); }
  }
  return { intervalMs: c.intervalMs, ops: c.ops, out: canon(out) };
});

const keys = [
  'a', 'A.b_c-1', 'a..b', '..', '.', '', 'a b', 'a/b', 'a'.repeat(64), 'a'.repeat(65),
  '__proto__', 'prototype', 'constructor', 'x__proto__', 5, null, true,
].map((key) => ({ key: key === undefined ? null : key, out: canon(U.storageKeyOk(key)) }));

const nsKeys = [
  ['demo-plugin', 'a'], ['Demo', 'a'], ['demo-plugin', 'a..b'], ['demo-plugin', ''],
  ['demo-plugin', 'a'.repeat(65)], [5, 'a'], ['demo-plugin', 5],
].map(([id, key]) => ({ id, key, out: canon(U.namespacedStorageKey(id, key)) }));

const manyKeys = {};
for (let i = 0; i < 33; i++) manyKeys['k' + i] = '"v"';
const bigEntries = {};
for (let i = 0; i < 32; i++) bigEntries['k' + i] = JSON.stringify('x'.repeat(1100));
const storageCases = [
  { entries: {}, key: 'a', value: 1 },
  { entries: {}, key: 'a', value: { 'g.play': 1 } },
  { entries: {}, key: 'a..b', value: 1 },
  { entries: {}, key: 'a', value: 'x'.repeat(5000) },
  { entries: { a: '"old"' }, key: 'a', value: 'new' },
  { entries: manyKeys, key: 'zz', value: 1 },
  { entries: bigEntries, key: 'zz', value: 1 },
  { entries: { 'bad..key': '"x"', ok: '"y"' }, key: 'z', value: true },
];
const storages = storageCases.map((c) => ({
  entries: c.entries, key: c.key, value: c.value, out: canon(U.checkStorageWrite(c.entries, c.key, c.value)),
}));

const slotScript = [
  { op: 'request', id: 'p1', slot: 'hud.right', allowed: ['hud.right'] },
  { op: 'request', id: 'p2', slot: 'hud.right', allowed: ['hud.right'] },
  { op: 'slotOf', id: 'p1' },
  { op: 'holder', slot: 'hud.right' },
  { op: 'request', id: 'p1', slot: 'stats.tab', allowed: ['hud.right', 'stats.tab'] },
  { op: 'holder', slot: 'hud.right' },
  { op: 'slotOf', id: 'p1' },
  { op: 'release', id: 'p1' },
  { op: 'slotOf', id: 'p1' },
  { op: 'holder', slot: 'stats.tab' },
  { op: 'request', id: 'p3', slot: 'hud.right', allowed: [] },
  { op: 'request', id: 'p4', slot: 'nope', allowed: ['nope'] },
];
const slots = (() => {
  const t = U.createSlotTable();
  const out = [];
  for (const o of slotScript) {
    if (o.op === 'request') out.push(t.request(o.id, o.slot, o.allowed));
    else if (o.op === 'release') { t.release(o.id); out.push(null); }
    else if (o.op === 'slotOf') out.push(t.slotOf(o.id));
    else out.push(t.holder(o.slot));
  }
  return [{ script: slotScript, out: canon(out) }];
})();

const heights = [0, 47, 47.4, 47.5, 48, 100.6, 480, 481, 1e9, -5, '5', null, true]
  .map((n) => ({ n, out: canon(U.clampHeight(n)) }));

const noticeTexts = [null, 5, '', '  ', ' a  b ', 'a'.repeat(80), 'a'.repeat(81), 'a\n\tb', '\uFEFFx\uFEFF', ' a '.repeat(30)]
  .map((v) => ({ v, out: canon(U.clampNotice(v)) }));

const hostMsgCases = [
  { v: 1, t: 'welcome' },
  { v: 1, t: 'state' },
  { v: 1, t: 'nope' },
  { v: 2, t: 'welcome' },
  { v: 1, t: 'state', b: { 'b.progress': 1 } },
  { v: 1, t: 'state', t2: 'b.snap' },
  null, 5,
];
const hostMsgs = hostMsgCases.map((raw) => ({ raw, out: canon(U.validateHostMessage(raw)) }));

const out = {
  constants, intentTypes, intents, pluginMsgs, rates, noticeRates,
  keys, nsKeys, storages, slots, heights, notices: noticeTexts, hostMsgs,
};
const checks = [{ name: 'ui', out: canon(out), spec: out }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(out).length);
