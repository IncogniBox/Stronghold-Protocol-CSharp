// tools/dump-fxcamera.mjs
//
// public/js/render/fx/camera.js 的逐位基线：SHOT_HEIGHT、bodyZ（经相机解世界高度）、feetZ、camKey。
// 用法：node tools/dump-fxcamera.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/fxcamera.dump.json');

const origError = console.error;
console.error = () => {};
const F = await import('../reference/app/public/js/render/fx/camera.js');
const P = await import('../reference/app/public/js/render/projection.js');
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

const cams = [
  null,
  new P.Camera(),
  new P.Camera({ tx: 5, ty: 10, tz: 0, tilt: 30, dist: 16, scale: 64, cx: 0, cy: 0 }),
  new P.Camera({ tx: 9, ty: 12, tz: 0.5, tilt: 42, dist: 22, scale: 48, cx: 120, cy: -40 }),
];

const views = [
  { x: 0, y: 0 },
  { x: 5, y: 10, z: 0.2, hover: 0.1, _headTiles: 1.5 },
  { x: 9, y: 3, z: 0.42 },
  { x: -2, y: 20, z: 0.1, _headTiles: 2.1 },
  { x: 5, y: 5, _headTiles: 0, z: 0 },
];

const cases = [];
for (const cam of cams) {
  for (const v of views) {
    cases.push({
      launch: F.bodyZ(cam, v, F.SHOT_HEIGHT.launch),
      aim: F.bodyZ(cam, v, F.SHOT_HEIGHT.aim),
      feet: F.feetZ(v),
    });
  }
}

add('fxcamera.heights', {
  SHOT_HEIGHT: F.SHOT_HEIGHT,
  cases,
  keys: cams.map((c) => F.camKey(c)),
}, {
  views: views.map((v) => ({
    x: v.x, y: v.y, z: v.z ?? null, hover: v.hover ?? null, headTiles: v._headTiles ?? null,
  })),
});

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
