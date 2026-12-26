// grid.js 的对拍基线：固定舞台 + 固定障碍 + 若干目的地，导出流场/路点/几何的完整数值。
// 用法：node tools/dump-grid.mjs（0.4：sim 网格 = 19×21 场地）
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/grid.dump.json');
const GRID = await import(pathToFileURL(resolve(ROOT, '..', '..', '上游', 'v0.4.2', 'server/sim/grid.js')).href);
const { Grid, bresenhamTiles, segmentTiles, straightClear } = GRID;

const ROWS = 19, COLS = 21;
const glyphs = ['r', 'r', 'r', 'f', 'p', 'h', '#', 'b', 'm', 'g', 'i', 'd', 'S', 'E', 'I', 'O', 'a'];
let s = 123456789;
const rnd = () => { s = (Math.imul(s, 1103515245) + 12345) >>> 0; return s / 4294967296; };
const rows = [];
for (let r = 0; r < ROWS; r++) {
  let line = '';
  for (let c = 0; c < COLS; c++) {
    if (r === 18 && c === 10) { line += 'S'; continue; }
    if (r === 0 && c === 10) { line += 'E'; continue; }
    line += rnd() < 0.18 ? '#' : glyphs[Math.floor(rnd() * glyphs.length)];
  }
  rows.push(line);
}

const rect = { r0: 0, r1: 18, c0: 0, c1: 20 };
const g = new Grid({ rows }, rect);
// 固定障碍：三块硬阻挡 + 两块箱子
for (const [r, c] of [[10, 10], [10, 11], [11, 10]]) g.setObstacle(r, c, true);
for (const [r, c] of [[5, 20], [6, 20]]) g.setObstacle(r, c, true, 'crate');

const cells = [];
for (let r = rect.r0; r <= rect.r1; r++) for (let c = rect.c0; c <= rect.c1; c++) cells.push([r, c]);

const tileDump = [];
for (let r = 0; r < ROWS; r++) for (let c = 0; c < COLS; c++) {
  const t = g.tile(r, c);
  tileDump.push([r, c, t.glyph, t.key, t.height, t.build, t.pass, t.terrain, t.special]);
}

const flags = cells.map(([r, c]) => ({
  r, c,
  gp: g.groundPassable(r, c), gpi: g.groundPassable(r, c, true),
  wk: g.walkable(r, c), wki: g.walkable(r, c, true),
  fp: g.flyPassable(r, c),
  cs: g.canStand(r, c), csr: g.canStand(r, c, { ranged: true }),
  low: g.isLow(r, c), blk: g.blockable(r, c),
  obs: g.isObstacle(r, c), crate: g.isCrate(r, c), hard: g.isBlocked(r, c),
}));

const dests = [[0, 10], [18, 6], [0, 0]];
const fields = dests.map(([er, ec]) => {
  const f = g.flowField(er, ec);
  const len = cells.map(([r, c]) => g.fieldLength(f, r * COLS + c));
  return {
    er, ec,
    dist: Array.from(f.dist), next: Array.from(f.next), cost: Array.from(f.cost), deep: Array.from(f.deep),
    official: Array.from(f.official), pen: Array.from(f.pen), len,
  };
});

const paths = [];
for (const [sr, sc, er, ec] of [[0, 0, 0, 10], [16, 14, 0, 10], [18, 6, 0, 0], [18, 20, 0, 10]]) {
  paths.push({ sr, sc, er, ec, wp: g.waypoints(sr, sc, er, ec), fp: g.findPath(sr, sc, er, ec) });
}

const bres = [];
for (const [[r0, c0], [r1, c1]] of [[[0, 0], [5, 12]], [[10, 10], [10, 14]], [[3, 3], [6, 9]], [[18, 20], [0, 10]]]) {
  bres.push({ a: [r0, c0], b: [r1, c1], out: bresenhamTiles([r0, c0], [r1, c1]), seg: segmentTiles([r0, c0], [r1, c1]) });
}

const clears = [];
for (const [x, y, pr, pc] of [[0.2, 0.3, 3, 4], [10.5, 10.5, 14, 12], [5.1, 5.9, 5, 9], [18.4, 18.6, 18, 18], [2.5, 3.5, 2, 8]]) {
  clears.push({ x, y, p: [pr, pc], out: straightClear(g, x, y, { x: pc, y: pr }) });
}

const dump = {
  rows, rect, obstacles: { blocks: [[10, 10], [10, 11], [11, 10]], crates: [[5, 20], [6, 20]] },
  tiles: tileDump, flags, fields, paths, bres, clears,
  specials: { start: g.specialTiles('start'), end: g.specialTiles('end'), telin: g.specialTiles('telin'), telout: g.specialTiles('telout') },
  depthCode: { OBSTACLE_COST: 1000, OB_BLOCK: 1, OB_CRATE: 2 },
};

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify(dump), 'utf8');
console.log('wrote', OUT, 'size', JSON.stringify(dump).length);
