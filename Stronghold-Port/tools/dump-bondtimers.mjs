// tools/dump-bondtimers.mjs
//
// 0.4 `server/sim/content/bonds/timers.js` 的 `bondTimerView` 对拍：盟约计时行（层数 / 下一次到期，向上取整 0.1s）。
// 假单位 + 真模块；窗口项的时长从上游 bondRecord / buffParams 解析出来，一并写进 spec 供 C# 使用。
// 用法：node tools/dump-bondtimers.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/bondtimers.dump.json');

const T = await import('../reference/app/server/sim/content/bonds/timers.js');
const S = await import('../reference/app/server/sim/content/support/index.js');

const windowDuration = S.num(
  S.buffParams(S.bondRecord('siracusaShip'), 'act2autochess_bond_eff_siracusa')?.end_duration, 0);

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

const U = (over = {}) => ({ alive: true, deployed: true, hidden: false, side: 'ally', buffs: [], mem: {}, ...over });
const CASES = [
  { name: 'twoSargon', unit: U({ buffs: [{ key: 'bond:sargon', timeLeft: 2.04 }, { key: 'bond:sargon', timeLeft: 4.5 }] }), time: 0 },
  { name: 'mixed', unit: U({ buffs: [
    { key: 'bond:sargon', timeLeft: 1e-10 }, { key: 'bond:siracusa', timeLeft: 3.33 },
    { key: 'bond:siracusa:stealth', timeLeft: 5 }, { key: 'other', timeLeft: 9 },
    { key: 'bond:sargon', timeLeft: NaN }, { key: 'bond:sargon', timeLeft: Infinity },
    { key: 'bond:sargon', timeLeft: -2 },
  ] }), time: 1 },
  { name: 'window', unit: U({ mem: { siraStealthEnd: 10 } }), time: 10.5 },
  { name: 'windowEdge', unit: U({ mem: { siraStealthEnd: 0 } }), time: windowDuration },
  { name: 'windowJust', unit: U({ mem: { siraStealthEnd: 0 } }), time: windowDuration - 0.05 },
  { name: 'windowMissing', unit: U({ mem: {} }), time: 5 },
  { name: 'windowString', unit: U({ mem: { siraStealthEnd: 'x' } }), time: 5 },
  { name: 'windowNaN', unit: U({ mem: { siraStealthEnd: NaN } }), time: 5 },
  { name: 'dead', unit: U({ alive: false, buffs: [{ key: 'bond:sargon', timeLeft: 2 }] }), time: 1 },
  { name: 'undeployed', unit: U({ deployed: false }), time: 1 },
  { name: 'hidden', unit: U({ hidden: true }), time: 1 },
  { name: 'enemy', unit: U({ side: 'enemy' }), time: 1 },
  { name: 'all', unit: U({
    buffs: [{ key: 'bond:sargon', timeLeft: 2.04 }],
    mem: { siraStealthEnd: 100 },
  }), time: 90.5 },
];

// spec：把 NaN / ±Infinity 编码成字符串，C# 侧再还原。
const encNum = (n) => (Number.isNaN(n) ? 'NaN' : n === Infinity ? 'Infinity' : n === -Infinity ? '-Infinity' : n);
const encUnit = (u) => ({
  ...u,
  buffs: u.buffs.map((b) => ({ key: b.key, timeLeft: encNum(b.timeLeft) })),
  mem: Object.fromEntries(Object.entries(u.mem).map(([k, v]) => [k, typeof v === 'number' ? encNum(v) : v])),
});

const rows = CASES.map((c) => ({ name: c.name, out: T.bondTimerView(c.unit, c.time) }));
const spec = { windowDuration, cases: CASES.map((c) => ({ name: c.name, unit: encUnit(c.unit), time: c.time })) };
const out = { rows: rows.map((r) => ({ name: r.name, out: r.out })) };

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'bondtimers', spec, out: canon(out) }] }, null, 1));
console.log('wrote', OUT, 'cases', CASES.length, 'windowDuration', windowDuration);
