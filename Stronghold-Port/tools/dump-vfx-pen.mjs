// tools/dump-vfx-pen.mjs
//
// public/js/render/pen.js 的纯逻辑：penZones / penEntries / penSignature / thinPreview / layoutPen / inPen。
// 用法：node tools/dump-vfx-pen.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxpen.dump.json');
const P = await import('../reference/app/public/js/render/pen.js');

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

const rows = [];
for (let r = 0; r < 19; r++) {
  const a = Array(21).fill('#');
  if (r >= 14) for (let c = 7; c <= 13; c++) a[c] = 'f';
  rows.push(a);
}
const at = (r, c, g) => { rows[r][c] = g; };
at(15, 7, 'S'); at(18, 7, 'S');
at(16, 9, 'x');
at(17, 10, 'y'); at(17, 11, 'p');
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
const NOROWS = { config: { enemy_place_rect: '((14,7),(18,13))' } };
const SMALL = { config: { enemy_place_rect: '((1,1),(4,4))' } };

const LIST = [
  { enemyKey: 'enemy_a', count: 3, gate: 'lower', t: 2, fly: true },
  { enemyKey: 'enemy_b', count: 2, gate: 'upper', t: 1, tag: 'boss' },
  { enemyKey: 'enemy_c', count: 0, gate: 'lower', t: 0.5, elite: true },
  { enemyKey: '', count: 5 },
  'bad',
  { enemyKey: 'enemy_d', count: '4', gate: 'weird', t: '1.5' },
];
const LIST2 = [
  { enemyKey: 'e1', count: 40, gate: 'lower' },
  { enemyKey: 'e2', count: 40, gate: 'upper' },
  { enemyKey: 'e3', count: 8, gate: 'lower', boss: true },
];

const zoneSum = (z) => ({
  rect: { r0: z.rect.r0, r1: z.rect.r1, c0: z.rect.c0, c1: z.rect.c1 },
  lower: { anchor: z.lower.anchor, tiles: z.lower.tiles },
  upper: { anchor: z.upper.anchor, tiles: z.upper.tiles },
  zones: z.zones.map((q) => ({ anchor: q.anchor, tiles: q.tiles })),
});
const entrySum = (e) => ({
  enemyKey: e.enemyKey, count: e.count, gate: e.gate, t: e.t, fly: e.fly, boss: e.boss, elite: e.elite, i: e.i,
});
const layoutSum = (r) => ({
  figures: r.figures.map((f) => ({
    key: f.key, enemyKey: f.enemyKey, row: f.row, col: f.col, x: f.x, y: f.y,
    fly: f.fly, elite: f.elite, boss: f.boss, t: f.t, zone: f.zone,
  })),
  total: r.total, shown: r.shown, sig: r.sig,
});

const outs = {
  zones: [
    zoneSum(P.penZones(STAGE)),
    zoneSum(P.penZones(NOROWS)),
    zoneSum(P.penZones(SMALL)),
  ],
  entries: [P.penEntries(LIST).map(entrySum), P.penEntries(LIST2).map(entrySum), P.penEntries(null)],
  sigs: [P.penSignature(LIST), P.penSignature(LIST2), P.penSignature(null)],
  thins: [
    P.thinPreview(P.penEntries(LIST)).map((p) => ({ enemyKey: p.entry.enemyKey, n: p.n })),
    P.thinPreview(P.penEntries(LIST2), 5).map((p) => ({ enemyKey: p.entry.enemyKey, n: p.n })),
    P.thinPreview(P.penEntries(LIST2), 3).map((p) => ({ enemyKey: p.entry.enemyKey, n: p.n })),
    P.thinPreview(P.penEntries([])).map((p) => ({ enemyKey: p.entry.enemyKey, n: p.n })),
  ],
  layouts: [
    layoutSum(P.layoutPen(LIST, { stage: STAGE })),
    layoutSum(P.layoutPen(LIST, { stage: STAGE, max: 3, perTile: 1 })),
    layoutSum(P.layoutPen(LIST2, { stage: NOROWS, max: 10, perTile: 2 })),
    layoutSum(P.layoutPen(LIST, { stage: SMALL, side: 'R' })),
  ],
  inPen: [
    P.inPen(14, 7), P.inPen(18, 13), P.inPen(13, 7), P.inPen(14, 14), P.inPen(0, 0),
  ],
};

const checks = [{
  name: 'vxpen', out: canon(outs),
  spec: { stage: STAGE, noRows: NOROWS, small: SMALL, list: LIST, list2: LIST2 },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
