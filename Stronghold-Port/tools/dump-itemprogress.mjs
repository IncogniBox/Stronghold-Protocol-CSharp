// tools/dump-itemprogress.mjs
//
// 0.4 server/match/itemProgress.js 的对拍：itemProgress / equippedItemProgress。
// 只认数字计数器（数字字符串不算）；params.count 缺失 / 非数字按 8，最小 1。
// 用法：node tools/dump-itemprogress.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/itemprogress.dump.json');

const IP = await import('../reference/app/server/match/itemProgress.js');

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
  const keys = Object.keys(v).filter((k) => v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const BOND = { key: 'sell_char_count_gain_equip_owner_bond' };
const ORIG = { key: 'sell_char_count_gain_equip_owner_original' };
const ITEMS = {
  i1: { buffs: [BOND], params: { count: 3 } },
  i2: { buffs: [{ key: 'other' }] },
  i3: { buffs: [ORIG], params: { count: 0 } },
  i4: { buffs: [BOND], params: { count: '3' } },
  i5: { buffs: [BOND], params: { count: 3.9 } },
  i6: { buffs: [BOND], params: {} },
  i7: { buffs: [BOND], params: { count: -2 } },
};
const mkPs = (counters) => ({ gd: { item: (id) => ITEMS[id] ?? null }, counters });

const CASES = [
  { name: 'numeric', item: { uid: 'u1', id: 'i1' }, counters: { 'pack:u1': 5.7 } },
  { name: 'stringCount', item: { uid: 'u1', id: 'i1' }, counters: { 'pack:u1': '5' } },
  { name: 'negativeCount', item: { uid: 'u1', id: 'i1' }, counters: { 'pack:u1': -3 } },
  { name: 'missingCount', item: { uid: 'u1', id: 'i1' }, counters: {} },
  { name: 'noBuff', item: { uid: 'u2', id: 'i2' }, counters: { 'pack:u2': 4 } },
  { name: 'missingItem', item: { uid: 'u3', id: 'none' }, counters: { 'pack:u3': 4 } },
  { name: 'zeroTotal', item: { uid: 'u4', id: 'i3' }, counters: { 'pack:u4': 2 } },
  { name: 'stringTotal', item: { uid: 'u5', id: 'i4' }, counters: { 'pack:u5': 2 } },
  { name: 'fractionalTotal', item: { uid: 'u6', id: 'i5' }, counters: { 'pack:u6': 2 } },
  { name: 'missingTotal', item: { uid: 'u7', id: 'i6' }, counters: { 'pack:u7': 2 } },
  { name: 'negativeTotal', item: { uid: 'u8', id: 'i7' }, counters: { 'pack:u8': 2 } },
  { name: 'uidNumber', item: { uid: 9, id: 'i1' }, counters: { 'pack:9': 2 } },
];

const EQUIPPED = [
  { name: 'mixed', piece: { items: [{ uid: 'u1', id: 'i1' }, { uid: 'u2', id: 'i2' }, { uid: 'u3', id: 'i3' }, { uid: 'u4', id: 'none' }] },
    counters: { 'pack:u1': 2, 'pack:u2': 5, 'pack:u3': '3' } },
  { name: 'empty', piece: { items: [] }, counters: {} },
  { name: 'noItems', piece: {}, counters: {} },
  { name: 'stringCounter', piece: { items: [{ uid: 'u1', id: 'i1' }] }, counters: { 'pack:u1': '3' } },
];

const singles = CASES.map((c) => ({ name: c.name, out: IP.itemProgress(mkPs(c.counters), c.item) ?? null }));
const equipped = EQUIPPED.map((c) => ({ name: c.name, out: IP.equippedItemProgress(mkPs(c.counters), c.piece) ?? null }));

const spec = { items: ITEMS, singles: CASES, equipped: EQUIPPED };
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'itemprogress', spec, out: canon({ singles, equipped }) }] }, null, 1));
console.log('wrote', OUT, 'singles', singles.length, 'equipped', equipped.length);
