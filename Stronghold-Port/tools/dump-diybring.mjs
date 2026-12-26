// shared/diyBring.js（上游 0.4）的对拍基线：纯逻辑夹具，不依赖 data。
// 用法：node tools/dump-diybring.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/diybring.dump.json');
// audit-040 把夹具复制到 %TEMP% 后靠 SP_UPSTREAM_040 指上游；本地直接跑回落 `../../上游/v0.4.2`。
const UPC = process.env.SP_UPSTREAM_040 || resolve(ROOT, '../../上游/v0.4.2');
const {
  diyBringLimitsOf, diyBringCap, checkDiyBring, defaultDiyBring, botPickDiy,
} = await import(pathToFileURL(resolve(UPC, 'shared/diyBring.js')).href);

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

// ---- 夹具：5 档三个槽、6 档两个槽；s5c 被禁 ------------------------------------------------
const roster = {
  s5a: { charId: 'charlie' }, s5b: { charId: 'bravo' }, s5c: { charId: 'alpha' },
  s6a: { charId: 'zulu' }, s6b: { charId: 'yankee' },
};
const tierMap = { s5a: 5, s5b: 5, s5c: 5, s6a: 6, s6b: 6 };
const tierOf = (id) => (tierMap[id] ?? null);
const slotOrder = ['s5a', 's5b', 's5c', 's6a', 's6b'];
const limits = { 5: 2, 6: 1 };
const banned = ['s5c'];

// ---- diyBringLimitsOf：两道闸门 --------------------------------------------------------------
const limitConfigs = [
  {},
  { timers: { enterSteps: [{ step: 'CUSTOM_CHECK', time: 30 }] }, diyBringLimits: { 5: 2, 6: 2 } },
  { timers: { enterSteps: [{ step: 'BAND_CHECK' }] }, diyBringLimits: { 5: 2 } },
  { timers: { enterSteps: [{ step: 'CUSTOM_CHECK' }] }, diyBringLimits: { 5: 2, 7: 0, x: 1, '-1': 3, '1.5': 2, 99: 2 } },
  { timers: { enterSteps: [{ step: 'CUSTOM_CHECK' }] }, diyBringLimits: { x: 1 } },
  { timers: { enterSteps: [{ step: 'CUSTOM_CHECK' }] }, diyBringLimits: { 5: 13, 6: -1, '07': 1 } },
  { timers: { enterSteps: [{ step: 'CUSTOM_CHECK' }] }, diyBringLimits: [1, 2] },
];
const limitRows = limitConfigs.map((config) => ({ config, out: canon(diyBringLimitsOf(config)) }));

// ---- diyBringCap -----------------------------------------------------------------------------
const capRows = [5, 6, 7, null, 5.5, '5'].map((tier) => ({ tier, out: canon(diyBringCap(limits, tier)) }));
const capNullRows = [{ limits: null, tier: 5 }, { limits, tier: 5 }].map((x) => ({ ...x, out: canon(diyBringCap(x.limits, x.tier)) }));

// ---- checkDiyBring ---------------------------------------------------------------------------
const checkCases = [
  [],
  ['s5a'],
  ['s5a', 's6a'],
  ['s5a', 's5b', 's6a'],
  ['s5a', 's5b', 's6a', 's6b'],
  ['s5a', 's5b', 's5c'],
  ['s5a', 's5a'],
  ['zz'],
  [5],
  Array(13).fill('s5a'),
];
const checkRows = checkCases.map((slots) => ({ slots, out: canon(checkDiyBring(slots, { roster, banned, limits, tierOf })) }));

// ---- defaultDiyBring -------------------------------------------------------------------------
const defaultRows = [
  { slotIds: slotOrder, limits, banned },
  { slotIds: [...slotOrder].reverse(), limits, banned },
  { slotIds: slotOrder, limits: { 5: 1, 6: 2 }, banned: [] },
  { slotIds: slotOrder, limits: { 5: 2, 6: 1 }, banned: ['s5b'] },
].map((x) => ({ ...x, out: canon(defaultDiyBring(x.slotIds, { roster, banned: x.banned, limits: x.limits, tierOf })) }));

// ---- botPickDiy：按活跃盟约数、charId、槽 id 排序 --------------------------------------------
const counts = { s5a: 3, s5b: 1, s5c: 3, s6a: 0, s6b: 0 };
const rank = (id) => ({ count: counts[id] ?? 0, charId: roster[id]?.charId ?? '' });
const botRows = [
  { slotIds: slotOrder, limits, banned: [] },
  { slotIds: slotOrder, limits: { 5: 2, 6: 2 }, banned: ['s5c'] },
  { slotIds: slotOrder, limits: { 5: 1, 6: 1 }, banned: [] },
].map((x) => ({ ...x, out: canon(botPickDiy(x.slotIds, { roster, banned: x.banned, limits: x.limits, tierOf, rank })) }));

const dump = {
  roster,
  tierMap,
  counts,
  slotOrder,
  limits,
  banned,
  limitRows,
  capRows,
  capNullRows,
  checkRows,
  defaultRows,
  botRows,
};

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify(dump), 'utf8');
console.log('wrote', OUT, 'limits', limitRows.length, 'cap', capRows.length + capNullRows.length,
  'checks', checkRows.length, 'default', defaultRows.length, 'bot', botRows.length);
