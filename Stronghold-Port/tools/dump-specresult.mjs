// tools/dump-specresult.mjs
//
// sim/spec.js 尾部三个导出：resultDigest（JSON 字节 + FNV 哈希）、compactResult（b.result 线上形状）、
// fitResult（按帧预算裁剪）。用例含非法键 / NaN / 极端数值 / 超过 4 名玩家 / marks / unspawned。
// 用法：node tools/dump-specresult.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/specresult.dump.json');
const S = await import('../reference/app/server/sim/spec.js');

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

const mkFull = () => ({
  reason: 'cleared',
  time: 61.23456,
  killed: 8,
  total: 10,
  errors: 2,
  resolved: 9,
  perPlayer: {
    p1: {
      killed: 3.7, total: 5, perfect: true, coins: 12.34567,
      layerGains: { yanShip: 1.23456, visiShip: 0, 'bad key!': 3, deputShip: 20000 },
      leaked: [
        {
          enemyKey: 'e1', lpr: 12.5, counted: false, uniteRuntime: true, sourcePlayerId: 'p2', tag: 'T',
          mods: { z: 1e-7, y: 1e21, s: 'ok', b: true, n: null, bad: NaN, longkey_0123456789012345678901234567890123456789: 1 },
        },
        { enemyKey: 'bad key!' },
        { enemyKey: 'e2', lpr: -5, mods: { x: 1 } },
      ],
      damageDealt: 100.6, bossDamage: -5.5, healingDone: 7.4, deaths: 1.9,
      unitsEnd: [
        { uid: 0, defId: 'bad key!', hpPct: 2, sp: 1e9, skillActive: 1, alive: false },
        { uid: 2.5, defId: 'chess_a', hpPct: -1, sp: -3 },
        { uid: 3, defId: 'chess_b', hpPct: 0.5, sp: 12.34567, skillActive: true, alive: true },
        null,
      ],
      unitStats: [
        { uid: 3, defId: 'chess_b', kind: 'operator', dmg: -3, kills: 2.9, heal: 10.5, taken: 4.4, attacks: 4.7 },
        { uid: 4, defId: 'bad key!', kind: 123 },
        null,
      ],
      marks: { a: 'x', b: 2, c: null, d: { deep: 1 } },
      resolved: 4.6,
    },
    p2: { killed: 1, total: 2, leaked: [], unitsEnd: [], unitStats: [] },
    p3: { killed: 0, total: 2 },
    p4: { killed: 2, total: 3 },
    p5: { killed: 9, total: 9 },
  },
  unspawned: [
    { enemyKey: 'e9', time: 12.5, sourcePlayerId: 'p1', tag: 'x' },
    { enemyKey: 'bad key!', time: 1e7 },
    { time: 1 },
  ],
});

const mkWeird = () => ({ reason: 'nope', time: '42.5', killed: '7', total: null, perPlayer: { p1: { killed: '3', coins: '1.5', layerGains: null, leaked: 'x', unitsEnd: 'y', unitStats: 'z' } } });

const run = (label, res) => ({
  label,
  digest: S.resultDigest(res),
  compact: S.compactResult(res),
  fit200: S.fitResult(S.compactResult(res), { budget: 200 }),
  fit800: S.fitResult(S.compactResult(res), { budget: 800, battleId: 'b1' }),
  fitBoss: S.fitResult(S.compactResult(res), { budget: 200, bossLike: true }),
});

add('spec.digest', [
  run('full', mkFull()),
  run('weird', mkWeird()),
  run('null', null),
  run('empty', {}),
], {});

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
