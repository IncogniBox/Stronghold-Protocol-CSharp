// tools/dump-ui-enemies.mjs
//
// public/js/ui/gameLogic/enemies.js 的纯逻辑对拍。
// 用法：node tools/dump-ui-enemies.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uienemies.dump.json');
const E = await import('../reference/app/public/js/ui/gameLogic/enemies.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()]);
  if (v instanceof Set) return canon([...v]);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const rows = [];
for (let r = 0; r < 19; r++) {
  const a = Array(21).fill('#');
  if (r >= 14) for (let c = 7; c <= 13; c++) a[c] = 'f';
  rows.push(a);
}
rows[15][7] = 'S'; rows[18][7] = 'S';
rows[16][9] = 'x'; rows[17][10] = 'y'; rows[17][11] = 'p';
const STAGE = {
  rows: rows.map((a) => a.join('')),
  tiles: {
    f: { tileKey: 'tile_floor' },
    S: { tileKey: 'tile_start' },
    x: { tileKey: 'tile_floor', bb: { previewNotAlloed: true } },
    y: { tileKey: 'tile_floor', passable: 'NONE' },
    p: { tileKey: 'tile_floor', passable: 'ALL' },
  },
  config: { enemy_place_rect: '((14,7),(18,13))' },
};

const GROUPS = [
  [
    { enemyKey: 'enemy_a', count: 3, tag: 'boss' },
    { enemyKey: 'enemy_a', count: 2, tag: 'boss' },
    { enemyKey: 'enemy_b', count: 1, tag: 'bounty' },
    { enemyKey: 'enemy_c', count: 'x' },
    { enemyKey: 'enemy_d', count: 0, tag: 'escort' },
    { enemyKey: '' },
    5,
    { enemyKey: 'enemy_e' },
    { enemyKey: 'enemy_f', count: 2.5 },
  ],
  null,
  [],
];
const ENEMIES = {
  enemy_a: { name: '甲', rank: 'ELITE', acTypes: ['A', 'B'], stats: { motion: 'FLY' } },
  enemy_b: { name: '', rank: 'BOSS', acType: 'C' },
  enemy_c: { rank: 'NORMAL', isFlyEnemy: true },
  enemy_d: { name: '丁', rank: 'RARE' },
  enemy_f: { name: '己', acTypes: 'no', acType: 'D' },
};
const getEnemy = (k) => ENEMIES[k] || null;

const PLACE = [
  { enemyKey: 'enemy_a', count: 3, gate: 'lower', t: 2, fly: true },
  { enemyKey: 'enemy_b', count: 2, gate: 'upper', t: 1, tag: 'boss' },
  { enemyKey: 'enemy_c', count: 5, gate: 'lower', t: 0.5, elite: true },
];
const PLACE2 = [
  { enemyKey: 'e1', count: 40, gate: 'lower' },
  { enemyKey: 'e2', count: 40, gate: 'upper' },
  { enemyKey: 'e3', count: 8, gate: 'lower', boss: true },
];
const PREVIEW = [
  null,
  { enemyKey: 'k1' },
  { preview: true, unit: { side: 'enemy', defId: 'd1' } },
  { unit: { preview: true, side: 'enemy', enemyKey: 'k2' } },
  { unit: { preview: true, kind: 'enemy', defId: '' } },
  { unit: { preview: true, side: 'ally', defId: 'd2' } },
  { preview: true, unit: { side: 'enemy' } },
  { enemyKey: '' },
];
const FACTIONS = [
  null,
  ['a', { type: 'b' }, { id: 'c' }, { key: 'd' }, { type: '' , id: 'e' }, 'a', 5, { type: 1, id: 'f' }],
  [],
];

const outs = {
  pen: E.PEN,
  group: GROUPS.map((g) => E.groupEnemies(g, getEnemy)),
  zoneLower: [E.penZoneTiles('lower'), E.penZoneTiles('lower', { stage: STAGE })],
  zoneUpper: [E.penZoneTiles('upper'), E.penZoneTiles('upper', { stage: STAGE, side: 'R' })],
  place: [
    E.penPlacement(PLACE, { stage: STAGE }),
    E.penPlacement(PLACE, { stage: STAGE, cap: 2 }),
    E.penPlacement(PLACE2, { cap: 4 }),
    E.penPlacement(null, { stage: STAGE }),
  ],
  preview: PREVIEW.map((p) => E.previewEnemyKey(p)),
  factions: FACTIONS.map((f) => E.factionTypes(f)),
};
const checks = [{
  name: 'uienemies', out: canon(outs),
  spec: { stage: STAGE, groups: GROUPS, enemies: ENEMIES, place: PLACE, place2: PLACE2, preview: PREVIEW, factions: FACTIONS },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
