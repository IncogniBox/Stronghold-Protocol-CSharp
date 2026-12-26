// tools/dump-vfx-mounts.mjs
//
// public/js/render/vfx/mounts.js 的基线：落点/挂点种类、Graphic 旋转、皮肤整体偏移、挂点查找、单位的挂点位置
// 与挂点世界旋转（含骨骼跟随点的实时读数）。
// 用法：node tools/dump-vfx-mounts.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxmounts.dump.json');

const M = await import('../reference/app/public/js/render/vfx/mounts.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (typeof v === 'function') return '"fn"';
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

const SKIN = {
  graphic: { rot: [-0.258819, 0, 0, 0.965926] },
  points: {
    HitPoint: { front: { pos: [0.05, 0.3, 0.02] }, back: { pos: [0.07, 0.32, 0.03], bone: 'BackHit', followRot: false } },
    Hit: { all: { pos: [0.06, 0.31, 0.02] } },
    Muzzle: { front: { pos: [0.2, 0.45, 0.1], bone: 'Muzzle', rot: [0, 0, 0.258819, 0.965926] } },
    MuzzlePoint: { front: { pos: [0.22, 0.47, 0.12] } },
    HeadPoint: { all: { pos: [0, 0.9, 0.05] } },
    Special1: { front: { pos: [0.1, 0.2, 0], bone: 'Sp1' } },
    SpecialPoint2: { front: { pos: [0.15, 0.25, 0], bone: 'Sp2', followRot: false, rot: [0.258819, 0, 0, 0.965926] } },
  },
};
const SHIFTED = {
  graphic: { rot: [0.1, 0, 0.2, 0.9] },
  points: { HitPoint: { all: { pos: [1.2, 0.2, 0.1] } }, HeadPoint: { all: { pos: [0, 1.2, -0.3] } } },
};
const EMPTY_SKIN = { points: {} };
const BAD_GRAPHIC = { graphic: { rot: [0, 0.2, 0.9] }, points: {} };

add('vfxmounts.consts', {
  skeletonTilt: M.SKELETON_TILT, pointNames: M.POINT_NAMES,
}, {});

const SPAWNS = [-1, 0, 1, 2, 3, 4, 5, 6, 7, 8, 11, 12, 13, 16, 17, 18, 25, 26, 27, 34, 35, 3.5];
add('vfxmounts.kinds', {
  spawn: SPAWNS.map((s) => M.spawnKind(s)),
  rot: SPAWNS.map((s) => M.spawnRotation(s)),
  rotKind: SPAWNS.map((s) => M.spawnRotationKind(s)),
  mount: Array.from({ length: 31 }, (_, i) => M.mountKind(i)),
}, { spawns: SPAWNS });

add('vfxmounts.graphic', {
  skin: Array.from(M.graphicRotation(SKIN)),
  defaulted: Array.from(M.graphicRotation(EMPTY_SKIN)),
  bad: Array.from(M.graphicRotation(BAD_GRAPHIC)),
}, { skins: { skin: SKIN, defaults: EMPTY_SKIN, bad: BAD_GRAPHIC } });

const SHIFT_CASES = [
  { label: 'shifted', skin: SHIFTED },
  { label: 'normal', skin: SKIN },
  { label: 'empty', skin: EMPTY_SKIN },
  { label: 'none', skin: null },
];
{
  const out = [];
  M.setIndexVersion(1);
  for (const c of SHIFT_CASES) {
    const a = M.skinShift(c.skin);
    const b = M.skinShift(c.skin); // 第二次走缓存
    out.push({ label: c.label, version: 1, a: a ? Array.from(a) : null, b: b ? Array.from(b) : null });
  }
  M.setIndexVersion(2);
  for (const c of SHIFT_CASES) out.push({ label: c.label, version: 2, a: null, b: null });
  M.setIndexVersion(1);
  add('vfxmounts.shift', { cases: out }, { cases: SHIFT_CASES.map((c) => ({ label: c.label, skin: c.skin })) });
}

const POINT_CASES = [
  { label: 'hit-front', skin: SKIN, kind: 'hit', back: false },
  { label: 'hit-back', skin: SKIN, kind: 'hit', back: true },
  { label: 'muzzle', skin: SKIN, kind: 'muzzle', back: false },
  { label: 'head', skin: SKIN, kind: 'head', back: false },
  { label: 's1', skin: SKIN, kind: 's1', back: false },
  { label: 's2', skin: SKIN, kind: 's2', back: false },
  { label: 's9', skin: SKIN, kind: 's9', back: false },
  { label: 'unknown', skin: SKIN, kind: 'weird', back: false },
  { label: 'empty', skin: EMPTY_SKIN, kind: 'hit', back: false },
  { label: 'shifted', skin: SHIFTED, kind: 'hit', back: false },
];
add('vfxmounts.points', {
  cases: POINT_CASES.map((c) => {
    const p = M.skinPoint(c.skin, c.kind, c.back);
    const o = M.pointOffset(c.skin, c.kind, c.back);
    return { label: c.label, point: p, offset: o ? Array.from(o) : null };
  }),
}, { cases: POINT_CASES });

const mkUnit = (u) => {
  if (!u.bone) return { ...u };
  const bone = u.bone;
  return {
    ...u,
    view: {
      boneOffset(names, out, strike) {
        if (bone.on === false) return null;
        out.x = bone.x; out.up = bone.up; out.angle = bone.angle; out.flip = bone.flip ?? 1;
        return out;
      },
    },
  };
};
const UNIT_CASES = [
  { label: 'feet', skin: SKIN, kind: 'hit', unit: { x: 5.2, y: 6.1, z: 0 } },
  { label: 'left', skin: SKIN, kind: 'hit', unit: { x: 5.2, y: 6.1, z: 0, left: true } },
  { label: 'back', skin: SKIN, kind: 'hit', unit: { x: 5.2, y: 6.1, z: 0, back: true } },
  { label: 'scale', skin: SKIN, kind: 'head', unit: { x: 3, y: 4, z: 1.5, scale: 1.5 } },
  { label: 'tilt', skin: SKIN, kind: 'muzzle', unit: { x: 3, y: 4, z: 0, tilt: 17.5 } },
  { label: 'missing', skin: EMPTY_SKIN, kind: 'muzzle', unit: { x: 3, y: 4, z: 0 } },
  { label: 'ground', skin: SKIN, kind: null, unit: { x: 3, y: 4, z: 0 } },
  { label: 'bone', skin: SKIN, kind: 'muzzle', unit: { x: 3, y: 4, z: 0, bone: { x: 0.12, up: 0.8, angle: 30, flip: 1 } } },
  { label: 'bone-left', skin: SKIN, kind: 'muzzle', unit: { x: 3, y: 4, z: 0, bone: { x: 0.12, up: 0.8, angle: 30, flip: -1 } } },
  { label: 'bone-off', skin: SKIN, kind: 'muzzle', unit: { x: 3, y: 4, z: 0, left: true, bone: { x: 0.12, up: 0.8, angle: 30, flip: 1, on: false } } },
  { label: 'special', skin: SKIN, kind: 's2', unit: { x: 3, y: 4, z: 0, bone: { x: -0.05, up: 0.3, angle: -15, flip: 1 } } },
];
add('vfxmounts.unit', {
  cases: UNIT_CASES.map((c) => ({
    label: c.label,
    point: (() => { const o = M.mountPoint(c.skin, { hit: 1, muzzle: 2, head: 3, s2: 8 }[c.kind] ?? 0, mkUnit(c.unit), [0, 0, 0]); return o ? Array.from(o) : null; })(),
    raw: (() => { const o = M.unitPoint(c.skin, c.kind, mkUnit(c.unit), [0, 0, 0]); return o ? Array.from(o) : null; })(),
  })),
}, { cases: UNIT_CASES });

const ROT_CASES = [
  { label: 'none', skin: SKIN, kind: null, unit: { x: 0, y: 0, z: 0 } },
  { label: 'foot', skin: SKIN, kind: 'foot', unit: { x: 0, y: 0, z: 0 } },
  { label: 'foot-left', skin: SKIN, kind: 'foot', unit: { x: 0, y: 0, z: 0, left: true } },
  { label: 'hit', skin: SKIN, kind: 'hit', unit: { x: 0, y: 0, z: 0 } },
  { label: 'head', skin: SKIN, kind: 'head', unit: { x: 0, y: 0, z: 0, left: true } },
  { label: 'muzzle-bone', skin: SKIN, kind: 'muzzle', unit: { x: 0, y: 0, z: 0, bone: { x: 0.1, up: 0.4, angle: 45, flip: 1 } } },
  { label: 'muzzle-left-bone', skin: SKIN, kind: 'muzzle', unit: { x: 0, y: 0, z: 0, bone: { x: 0.1, up: 0.4, angle: -20, flip: -1 } } },
  { label: 'special2', skin: SKIN, kind: 's2', unit: { x: 0, y: 0, z: 0, bone: { x: 0.1, up: 0.4, angle: 60, flip: 1 } } },
  { label: 'bad-graphic', skin: BAD_GRAPHIC, kind: 'hit', unit: { x: 0, y: 0, z: 0 } },
  { label: 'shifted-skin', skin: SHIFTED, kind: 'head', unit: { x: 0, y: 0, z: 0 } },
];
add('vfxmounts.rotation', {
  cases: ROT_CASES.map((c) => {
    const o = M.mountRotation(c.skin, c.kind, mkUnit(c.unit), [0, 0, 0, 1]);
    return { label: c.label, out: o ? Array.from(o) : null };
  }),
}, { cases: ROT_CASES });

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'checks', checks.length);
