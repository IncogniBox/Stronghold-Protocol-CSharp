// tools/dump-bossplates.mjs
//
// public/js/ui/bossPlates.js 的纯逻辑对拍：时长常量 / bossRoundOver / endPlateOf / finalPlateRows / finalRowsY /
// bossIconOf。模块顶层导入 UI 组件与 data，用 detailpanel-stub-loader.mjs 兜住（sortedPlayers 取自原 gameLogic.js）。
// 用法：node --experimental-loader ./tools/detailpanel-stub-loader.mjs tools/dump-bossplates.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/bossplates.dump.json');
const B = await import('../reference/app/public/js/ui/bossPlates.js');
const { stubData } = await import('./stub-ui-detailpanel.mjs');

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

stubData.tables.bosses = {
  b1: { enemyKey: 'enemy_a' },
  b2: {},
};
stubData.tables.enemies = { enemy_b: { x: 1 } };
stubData.tables.assets = { enemies: { enemy_a: { icon: '/e/a.png' }, enemy_b: { icon: '/e/b.png' } } };

const PUBS = [
  null, {},
  { bossHp: null },
  { bossHp: { hp: 0 } },
  { bossHp: { hp: -3 } },
  { bossHp: { hp: '2' } },
  { bossHp: { hp: 5 }, deadline: 0, fields: [{ live: false }, { live: false }] },
  { bossHp: { hp: 5 }, deadline: 10, fields: [{ live: false }] },
  { bossHp: { hp: 5 }, fields: [] },
  { bossHp: { hp: 5 }, fields: [{ live: true }] },
  { bossHp: { hp: 5 }, fields: [{}] },
  { players: [{ playerId: 'p1', alive: false }, { playerId: 'p2', alive: false }] },
  { players: [{ playerId: 'p1', alive: false }, { playerId: 'p2' }] },
  { players: [] },
];
const PHASES = ['HIDDEN_CORE', 'FINAL_ASSAULT', 'SETTLE', 'COMBAT', null];
const ROW_PUBS = [
  { players: [] },
  { players: [{ playerId: 'b', seat: 1, lp: 5 }, { playerId: 'a', seat: 0, lp: 3 }] },
  { players: [{ playerId: 'a', seat: 0, lp: '7' }, { playerId: 'b', seat: 1 }], teamLp: 20 },
  { players: [{ playerId: 'a', seat: 0, alive: false, lp: 9 }, { playerId: 'b', seat: 1, lp: 0 }] },
  { players: [{ playerId: 'a', seat: 0, lp: -4 }], teamLp: '40' },
  { players: [{ playerId: 'a', seat: 0, lp: 1.5 }], teamLp: -2 },
];
const NS = [0, 1, 2, 4, 5, 6, 10, -1, 2.7, null, '3', 1e3];
const BOSSES = ['b1', 'b2', 'enemy_b', 'nope', '', null];

const outs = {
  ms: [B.FINAL_PLATE_MS, B.CORE_PLATE_MS, B.END_PLATE_MS],
  over: PUBS.map((p) => B.bossRoundOver(p)),
  end: PHASES.flatMap((ph) => PUBS.map((p) => B.endPlateOf(ph, p))),
  rows: ROW_PUBS.map((p) => B.finalPlateRows(p)),
  ys: NS.map((n) => B.finalRowsY(n)),
  icons: BOSSES.map((id) => B.bossIconOf(id)),
};

const checks = [{
  name: 'bossplates',
  out: canon(outs),
  spec: { tables: { bosses: stubData.tables.bosses, enemies: stubData.tables.enemies, assets: stubData.tables.assets }, pubs: PUBS, phases: PHASES, rowPubs: ROW_PUBS, ns: NS, bosses: BOSSES },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
