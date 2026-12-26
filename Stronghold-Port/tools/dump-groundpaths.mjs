// tools/dump-groundpaths.mjs
//
// groundPaths.js 的基线：每个官方关卡用真实 Grid 重算地面路径（无装置 / 有装置）与部署格，并与 data/stages.json
// 里构建期写下的 groundPaths / groundPathsWithDevices / deployTiles 逐字节对拍；另外覆盖插件波次额外路线的过滤规则。
// 用法：node tools/dump-groundpaths.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import { computeGroundPaths, computeDeployTiles } from '../reference/app/server/sim/groundPaths.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/groundpaths.dump.json');
const stages = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data/stages.json'), 'utf8'));

const checks = [];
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
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

// 数组是 [[r,c],…]：保持 JSON 原样（官方数据里就是这个形状）
for (const id of Object.keys(stages).sort()) {
  const stage = stages[id];
  const { groundPaths, groundPathsWithDevices } = computeGroundPaths(stage);
  add('gp.' + id, {
    groundPaths,
    groundPathsWithDevices,
    deployTiles: computeDeployTiles(stage),
    officialPaths: stage.groundPaths,
    officialWithDevices: stage.groundPathsWithDevices,
    officialDeployTiles: stage.deployTiles,
    officialMatch: JSON.stringify(groundPaths) === JSON.stringify(stage.groundPaths),
    officialWithDevicesMatch: JSON.stringify(groundPathsWithDevices) === JSON.stringify(stage.groundPathsWithDevices),
    officialTilesMatch: JSON.stringify(computeDeployTiles(stage)) === JSON.stringify(stage.deployTiles),
  }, {});
}

// 插件波次路线：WALK 会追加（官方那 12 对在前）；FLY / 端点不可走的被跳过
{
  const id = Object.keys(stages).sort()[0];
  const stage = stages[id];
  const routes = [
    { motion: 'WALK', start: [10, 3], end: [10, 7] },
    { motion: 'FLY', start: [0, 0], end: [18, 20] },
    { motion: 'WALK', start: [0, 0], end: [5, 8] },
  ];
  const { groundPaths, groundPathsWithDevices } = computeGroundPaths(stage, routes);
  add('gp.routes', {
    groundPaths,
    groundPathsWithDevices,
    keys: Object.keys(groundPaths).sort(),
    keysWithDevices: Object.keys(groundPathsWithDevices).sort(),
  }, {});
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
