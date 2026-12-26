// tools/dump-protocolscene.mjs
//
// ui/protocolScene.js 的等距几何对拍：iso / toFixed(1) 的 points / 防守单位摆位 / 方块三面 / 拼缝 /
// 平台轮廓 / 网格 / 尖刺三角形 / 桅杆与标注框。
// 用法：node tools/dump-protocolscene.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/protocolscene.dump.json');

const S = 15;
const OX = 230, OY = 400;
const iso = (x, y, z = 0) => [OX + (x + y) * 0.866 * S, OY + (y - x) * 0.5 * S - z * S];
const pt = (p) => `${p[0].toFixed(1)},${p[1].toFixed(1)}`;
const poly = (pts) => pts.map((p) => pt(iso(...p))).join(' ');

const HULL = [
  [[0, 0, 0], [32, 9, 2.4]],
  [[2.5, 1, 2.4], [29, 8, 4.2]],
  [[5, 2, 4.2], [12, 7, 5.6]],
  [[15, 1.5, 4.2], [26, 7.5, 6.2]],
  [[18, 2.5, 6.2], [24, 6.5, 8]],
  [[21.5, 3.6, 8], [23, 5, 13.5]],
  [[3, 6.2, 4.2], [4.6, 7.8, 10.5]],
  [[27, 2, 4.2], [30.5, 7, 4.9]],
];
const SEAMS = [
  [[3, 2.5, 4.2], [28.5, 2.5, 4.2]], [[3, 5.5, 4.2], [14.5, 5.5, 4.2]], [[8, 1, 4.2], [8, 2, 4.2]],
  [[15.5, 4.5, 6.2], [25.5, 4.5, 6.2]], [[1, 9, 1.2], [31, 9, 1.2]],
];
const PADS = [
  { from: [3, -13], to: [19, -3.5] },
  { from: [12, 12], to: [30, 20.5] },
];
const COUNT = { FUNNY: 10, NORMAL: 18, HARD: 26, ABYSS: 34 };
const SPIKES = { FUNNY: 1, NORMAL: 3, HARD: 5, ABYSS: 7 };
const SPIKE_PATHS = [
  [[-6, 4.5], [0, 4.5]], [[36, 3], [32, 4]], [[10, 25], [12, 11]], [[22, -16], [19, -1]],
  [[-4, 16], [4, 10]], [[34, 15], [29, 10]], [[0, -10], [3, -1]],
];

const boxFaces = ([x0, y0, z0], [x1, y1, z1]) => [
  [[x0, y0, z0], [x0, y1, z0], [x0, y1, z1], [x0, y0, z1]].map((p) => iso(...p)),
  [[x0, y1, z0], [x1, y1, z0], [x1, y1, z1], [x0, y1, z1]].map((p) => iso(...p)),
  [[x0, y0, z1], [x1, y0, z1], [x1, y1, z1], [x0, y1, z1]].map((p) => iso(...p)),
];

const defenders = (n) => {
  const spots = [];
  for (const [i, pad] of PADS.entries()) {
    for (let r = 0; r < 4; r++) for (let c = 0; c < 6; c++) {
      spots.push({
        pad: i,
        x: pad.from[0] + 1.6 + c * ((pad.to[0] - pad.from[0] - 3.2) / 5),
        y: pad.from[1] + 1.4 + r * ((pad.to[1] - pad.from[1] - 2.8) / 3),
        k: r * 6 + c,
      });
    }
  }
  return spots.sort((a, b) => (a.k - b.k) || (a.pad - b.pad)).slice(0, n)
    .sort((a, b) => iso(a.x, a.y)[1] - iso(b.x, b.y)[1]);
};

const spikeTriangle = (from, to) => {
  const a = iso(from[0], from[1], 0), b = iso(to[0], to[1], 0.5);
  const dx = b[0] - a[0], dy = b[1] - a[1], len = Math.hypot(dx, dy) || 1;
  const nx = -dy / len * 7, ny = dx / len * 7;
  return [[a[0] + nx, a[1] + ny], [b[0], b[1]], [a[0] - nx, a[1] - ny]];
};

const gridLines = () => {
  const xs = [], ys = [];
  for (let x = -8; x <= 40; x += 4) { const a = iso(x, -18), b = iso(x, 26); xs.push([a[0], a[1], b[0], b[1]]); }
  for (let y = -18; y <= 26; y += 4) { const a = iso(-8, y), b = iso(40, y); ys.push([a[0], a[1], b[0], b[1]]); }
  return { xs, ys };
};

const padPolys = () => PADS.map((p) => ({
  poly: poly([[p.from[0], p.from[1], 0], [p.to[0], p.from[1], 0], [p.to[0], p.to[1], 0], [p.from[0], p.to[1], 0]]),
  edge: poly([[p.from[0] - 1.5, p.from[1] - 1.5, 0], [p.to[0] + 1.5, p.from[1] - 1.5, 0], [p.to[0] + 1.5, p.to[1] + 1.5, 0]]),
}));

const callout = () => {
  const at = iso(8, -6, 15);
  const leader = iso(10, 1, 6.2);
  return {
    leader: [leader[0], leader[1], at[0] + 40, at[1] + 70],
    rect: [at[0], at[1], 96, 70],
    icon: [at[0] + 8, at[1] + 8, 24, 54],
    lines: [[at[0] + 40, at[1] + 16, at[0] + 86, at[1] + 16], [at[0] + 40, at[1] + 28, at[0] + 76, at[1] + 28],
      [at[0] + 40, at[1] + 40, at[0] + 82, at[1] + 40]],
    text: [at[0] + 40, at[1] + 60],
  };
};

const POINTS = [
  [0, 0, 0], [1, 2, 0], [22.2, 4.3, 13.5], [8, -6, 15], [-8, -18, 0], [40, 26, 0], [3, -13, 0], [12, 12, 2.5],
  [0.5, 0.5, 0.5], [-1, 3.5, 7],
];
const N_LIST = [0, 1, 2, 5, 10, 18, 26, 34, 48];
const DIFFS = ['FUNNY', 'NORMAL', 'HARD', 'ABYSS', 'X', null];
const LABELS = [1, 9, 10, 18, 26, 34, 100];

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') {
    const buf = new ArrayBuffer(8), f = new Float64Array(buf), u = new BigUint64Array(buf);
    f[0] = v;
    return '0x' + u[0].toString(16).padStart(16, '0');
  }
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const isos = POINTS.map(([x, y, z]) => iso(x, y, z));
const out = {
  isos,
  pts: isos.map(pt),
  defenders: N_LIST.map(defenders),
  counts: DIFFS.map((d) => ({
    count: COUNT[d] ?? COUNT.FUNNY,
    spikes: SPIKES[d] ?? 1,
    paths: SPIKE_PATHS.slice(0, SPIKES[d] ?? 1),
  })),
  hull: HULL.map(([a, b]) => boxFaces(a, b)),
  seams: SEAMS.map(([a, b]) => { const p = iso(...a), q = iso(...b); return [p[0], p[1], q[0], q[1]]; }),
  pads: padPolys(),
  grid: gridLines(),
  spikes: SPIKE_PATHS.map(([a, b]) => spikeTriangle(a, b)),
  mast: iso(22.2, 4.3, 13.5),
  callAt: iso(8, -6, 15),
  labels: LABELS.map((n) => String(n).padStart(2, '0')),
  callout: callout(),
};

const spec = { points: POINTS, nList: N_LIST, diffs: DIFFS, labels: LABELS };
const checks = [{ name: 'protocolscene', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
