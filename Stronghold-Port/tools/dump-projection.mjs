// tools/dump-projection.mjs
//
// public/js/render/projection.js 的逐位基线：相机投影/反投影、官方取景、fitCamera、presetCamera、
// clearHud、pickTile、tileQuad、normRect / parseCameraParam、缓动与相机插值。
// C# 复算同一输入必须完全一致（数值按 IEEE754 位比较）。
// 用法：node tools/dump-projection.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/projection.dump.json');

const origError = console.error;
console.error = () => {};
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

const camOut = (c) => {
  const p = c.position();
  return {
    tx: c.tx, ty: c.ty, tz: c.tz, tilt: c.tilt, dist: c.dist, scale: c.scale, cx: c.cx, cy: c.cy,
    pos: [p.x, p.y, p.z], focal: c.focal(), version: c.version,
  };
};

// ---- 基础投影 ----
function basics() {
  const cam = new P.Camera({ tx: 5, ty: 10, tz: 0, tilt: 30, dist: 16, scale: 64, cx: 0, cy: 0 });
  const pts = [];
  for (const x of [0, 4.5, 10, 20]) for (const y of [0, 9, 18]) for (const z of [0, 0.42, 1.5]) {
    const p = cam.project(x, y, z);
    pts.push({ x, y, z, sx: p.x, sy: p.y, s: p.s, depth: p.depth });
  }
  const unp = [];
  for (const sx of [0, 300, 960, 1919]) for (const sy of [0, 270, 800, 1079]) for (const z of [0, 0.42]) {
    const u = cam.unproject(sx, sy, z);
    unp.push({ sx, sy, z, x: u ? u.x : null, y: u ? u.y : null });
  }
  const misc = {
    depth: [cam.depthOf(5, 10), cam.depthOf(0, 0, 0.42), cam.depthOf(30, 40)],
    scaleAt: [cam.scaleAt(5, 10), cam.scaleAt(0, 18, 1)],
    lift: [cam.liftFor(5, 10, 0, 24), cam.liftFor(2, 16, 0.16, 100)],
    params: cam.params(),
  };
  const cam2 = new P.Camera();
  cam2.copy(cam);
  const clone = cam.clone();
  return { cam: camOut(cam), pts, unp, misc, copy: camOut(cam2), clone: camOut(clone) };
}

// ---- 官方取景 ----
function official() {
  const out = [];
  const keys = Object.keys(P.OFFICIAL_PARAMS).sort();
  for (const key of keys) {
    for (const [W, H] of [[1920, 1080], [800, 360], [1080, 1920]]) {
      const cam = P.officialCamera(P.OFFICIAL_PARAMS[key], { width: W, height: H });
      const samples = [];
      for (const [r, c] of [[0, 0], [9, 10], [12, 2], [18, 20], [5, 13]]) {
        const p = cam.project(c, r, 0);
        samples.push({ r, c, sx: p.x, sy: p.y, s: p.s });
      }
      out.push({ key, W, H, cam: camOut(cam), samples, three: cam.threeParams(W, H) });
    }
  }
  return out;
}

// ---- fitCamera ----
function fit() {
  const out = [];
  const rects = [{ r0: 9, r1: 12, c0: 0, c1: 10 }, { r0: 0, r1: 5, c0: 7, c1: 13 }, { r0: 7, r1: 12, c0: 0, c1: 20 }];
  const views = [[1920, 1080], [1080, 1920], [800, 360], [640, 360]];
  for (const rect of rects) for (const [W, H] of views) {
    const cam = P.fitCamera(rect, { width: W, height: H });
    const padded = P.fitCamera(rect, { width: W, height: H, padding: { top: 60, bottom: 120, left: 10, right: 30 } });
    out.push({ rect, W, H, cam: camOut(cam), padded: camOut(padded) });
  }
  return out;
}

// ---- presetCamera ----
function preset() {
  const kinds = ['prep', 'normal', 'unite', 'boss', 'bossPrep', 'pen'];
  const views = [[1920, 1080], [844, 390], [1080, 1920]];
  const optSets = [
    {},
    { side: 'R' },
    { half: true, side: 'R' },
    { shop: false },
    { fit: true },
    { hud: { top: 120, bottom: 180 } },
    { zoom: 1.2 },
    { rect: { r0: 9, r1: 12, c0: 0, c1: 10 }, fit: true },
  ];
  const out = [];
  for (const kind of kinds) for (const [W, H] of views) for (const opts of optSets) {
    const cam = P.presetCamera(kind, { width: W, height: H }, opts);
    out.push({ kind, W, H, opts, cam: camOut(cam) });
  }
  return out;
}

// ---- pickTile / tileQuad ----
function pick() {
  const cam = P.fitCamera({ r0: 9, r1: 12, c0: 0, c1: 10 }, { width: 1920, height: 1080 });
  const heightAt = (r, c) => ((r + c) % 3 === 0 ? 0.42 : 0);
  const hits = [];
  for (let i = 0; i < 12; i++) for (let j = 0; j < 8; j++) {
    const sx = 40 + i * 150, sy = 40 + j * 120;
    const h = P.pickTile(cam, sx, sy, heightAt, [0, 0.42]);
    hits.push({ sx, sy, h: h ? { row: h.row, col: h.col, x: h.x, y: h.y } : null });
  }
  const quads = [P.tileQuad(cam, 9, 2), P.tileQuad(cam, 12, 10, 0.42, 0.08)];
  return { cam: camOut(cam), hits, quads };
}

// ---- 纯函数 ----
function math() {
  const rects = [
    { r0: 9, r1: 12, c0: 0, c1: 10 },
    { r0: 12, r1: 9, c0: 10, c1: 0 },
    { r0: -5, r1: 40, c0: -3, c1: 99 },
    {},
  ];
  const norm = rects.map((r) => P.normRect(r));
  const normBig = rects.map((r) => P.normRect(r, 45, 60));
  const params = [
    '(-4.83,-1.75,-3.77,1)', '(0,0,-4.22,1)', ' ( 1 , 2 , 3 ) ', 'bad', '', [1, 2, 3], [1, 2, 3, 4], [1, 2], null,
  ].map((v) => P.parseCameraParam(v));
  const eases = [0, 0.25, 0.5, 0.75, 1].map((t) => ({ t, inOut: P.easeInOutCubic(t), out: P.easeOutCubic(t) }));
  const a = new P.Camera({ tx: 0, ty: 0, scale: 10 });
  const b = new P.Camera({ tx: 20, ty: 10, scale: 80, cx: 100 });
  const lerped = [0, 0.33, 0.5, 1].map((t) => camOut(P.lerpCamera(a, b, t)));
  return { norm, normBig, params, eases, lerped };
}

add('proj.basics', basics(), {});
add('proj.official', official(), {});
add('proj.fit', fit(), {});
add('proj.preset', preset(), {});
add('proj.pick', pick(), {});
add('proj.math', math(), {});

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
