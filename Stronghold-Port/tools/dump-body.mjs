// body.js 的对拍基线：点单位 / 巨型单位 × 一批位置，导出全部判定结果。
// 用法：node tools/dump-body.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as B from '../reference/app/server/sim/body.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/body.dump.json');

const hitAreas = [null, { w: 4.95, h: 2.95, dx: 0, dy: 1 }, { w: 2, h: 3, dx: 0.5, dy: -0.25 }, { w: 0.5, h: 0.5 }];
const positions = [];
for (let i = 0; i < 40; i++) {
  positions.push([i * 1.37 - 3.2, i * 0.91 - 2.4]);
}
positions.push([0, 0], [-0.5, -0.5], [0.5, 0.5], [20.5, 20.5], [44.6, 59.6], [-10, 100], [100, -10]);

const sides = ['enemy', 'ally'];

const keySet = [];
for (let k = 0; k < 19 * 21; k += 7) keySet.push(k);

const dump = {
  normHitArea: [{}, { w: 0, h: 1 }, { w: -1, h: 2 }, { w: 1, h: 1, dx: 'x' }, { w: 4.95, h: 2.95, dx: 0, dy: 1 }, { w: '2', h: '3' }].map((a) => ({
    a: JSON.stringify(a), out: B.normHitArea(a),
  })),
  units: [],
  keySet,
};

for (const side of sides) {
  for (const hitArea of hitAreas) {
    for (const [x, y] of positions) {
      const u = { x, y, hitArea, side };
      dump.units.push({
        x, y, side, hitArea,
        keys: B.bodyKeys(u),
        coll: B.colliderKeys(u),
        onTile: [[Math.round(y), Math.round(x)], [0, 0], [20, 20], [44, 59], [-1, 0]].map(([r, c]) => B.bodyOnTile(u, r, c)),
        inKeys: B.bodyInKeys(u, new Set(keySet)),
        inRange: B.bodyInRange(u, new Set(keySet)),
        inRangeTile: [[Math.round(y), Math.round(x)], [0, 0], [20, 20]].map(([r, c]) => B.bodyInRangeTile(u, r, c)),
        dist: [[0, 0], [10.5, 10.5], [x + 1.5, y - 2.5], [44, 59]].map(([px, py]) => B.bodyDist(u, px, py)),
        inRadius: [[0, 0, 3], [10.5, 10.5, 5], [x + 1.5, y - 2.5, 1], [44, 59, 10]].map(([px, py, r]) => B.bodyInRadius(u, px, py, r)),
        reach: [[0, 0], [20, 20], [Math.round(y), Math.round(x)]].map(([r, c]) => B.bodyTileReach(u, r, c)),
      });
    }
  }
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify(dump), 'utf8');
console.log('wrote', OUT, 'units', dump.units.length);
