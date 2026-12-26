// tools/dump-combat-metrics.mjs
//
// public/js/battle/metrics.js 的对拍：combineCombat 的多份快照合并（同名合并、类型分桶、owner 过滤、
// seconds 累加、dps/hps 与排序）。trackCombat 是浏览器侧的钩子挂载，C# 侧由 Unity 冒烟验证。
// 用法：node tools/dump-combat-metrics.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/combat-metrics.dump.json');

const origError = console.error;
console.error = () => {};
const M = await import('../reference/app/public/js/battle/metrics.js');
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

const row = (ownerId, kind, name, defId, damage, healing, types) => ({
  key: JSON.stringify([ownerId, kind, name || defId]),
  ownerId, uid: null, defId, name, kind,
  damage, healing,
  types: { phys: 0, arts: 0, true: 0, elemental: 0, ...types },
});

const records = [
  {
    seconds: 12.5,
    owners: ['p1', 'p2'],
    rows: [
      row('p1', 'op', 'alpha', 'chess_a', 100, 20, { phys: 60, arts: 40 }),
      row('p1', 'op', 'beta', 'chess_b', 70, 0, { true: 70 }),
      row('p2', 'op', 'alpha', 'chess_a2', 30, 5, { arts: 30 }),
    ],
  },
  {
    seconds: 7.5,
    owners: ['p1'],
    rows: [
      // 同玩家 + 同类型 + 同展示名：合并（定义取最新一条）
      row('p1', 'op', 'alpha', 'chess_a_new', 50, 10, { phys: 50 }),
      // 展示名为空 → 用 defId 作 key
      row('p1', 'token', '', 'tok_x', 5, 1, { elemental: 5 }),
      // owner 只出现在行里（不在 owners 列表）
      row('p3', 'op', 'gamma', 'chess_g', 10, 0, { arts: 10 }),
    ],
  },
];

const cases = [
  { name: 'all', ownerId: null },
  { name: 'p1', ownerId: 'p1' },
  { name: 'p2', ownerId: 'p2' },
  { name: 'nobody', ownerId: 'p9' },
];

add('combine', cases.map((c) => M.combineCombat(records, c.ownerId)), { records, cases });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
