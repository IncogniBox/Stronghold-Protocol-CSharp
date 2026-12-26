// tools/dump-vfx-flight.mjs
//
// public/js/render/vfx/flight.js 的基线：投射物部件拆分、ParacurveMovement 抛物线、arcHeight、AmiyaS2Movement 摆动。
// 用法：node tools/dump-vfx-flight.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxflight.dump.json');

const origError = console.error;
console.error = () => {};
const F = await import('../reference/app/public/js/render/vfx/flight.js');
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

// ---- projectileParts ----
const partCases = [
  { name: 'null', proj: null },
  { name: 'indexMain', proj: { main: 'Effects/Foo', lifeTime: 2 } },
  { name: 'ownSimple', proj: { behaviours: [{ class: 'SimpleProjectile', fields: { _mainEffect: 'Effects/MAIN', _lifeTimeType: 1, _lifeTime: 1.75 } }] } },
  { name: 'harpoon', proj: { main: 'Effects/IDX', behaviours: [{ class: 'HarpoonRenderer', fields: { _mainEffect: 'Effects/ROPE' } }, { class: 'HarpoonProjectile', fields: { _mainEffect: 'Effects/HOOK' } }] } },
  { name: 'chainIdx', proj: { main: 'Effects/CHAIN', behaviours: [{ class: 'ChainLightningEffectBehaviour', fields: { _mainEffect: 'Effects/CHAIN' } }] } },
  { name: 'indexLifeString', proj: { lifeTime: '2.5' } },
  { name: 'ownNoEffect', proj: { main: 'Effects/X', behaviours: [{ class: 'SimpleProjectile', fields: {} }] } },
  { name: 'ownLifeOnly', proj: { lifeTime: 9, behaviours: [{ class: 'LaserProjectile', fields: { _mainEffect: 'Effects/L', _lifeTimeType: 1, _lifeTime: 0.4 } }] } },
  { name: 'badLife', proj: { lifeTime: 'nope' } },
];

// ---- Paracurve / arcHeight ----
const SEEDS = [0, 1, 2, 12345, 0x7fffffff, -1, -999];
const pvCases = [
  { name: 'basic', mv: { class: 'ParacurveMovement', raiseHeight: 2, noRaiseHeightThreshold: 1 }, hs: 0.5, ht: 0, dist: 5 },
  { name: 'randomHeight', mv: { class: 'ParacurveMovement', raiseHeight: 1, useRandomHeight: 1, randomHeightRange: [1, 3], noRaiseHeightThreshold: 0 }, hs: 0.25, ht: 0.5, dist: 4 },
  { name: 'belowThreshold', mv: { class: 'ParacurveMovement', raiseHeight: 3, noRaiseHeightThreshold: 2 }, hs: 0, ht: 1, dist: 1.5 },
  { name: 'inverse', mv: { class: 'ParacurveMovement', raiseHeight: 1.5, inverseParacurve: 1 }, hs: 0.5, ht: 0.2, dist: 6 },
  { name: 'randomInverse', mv: { class: 'ParacurveMovement', raiseHeight: 1, randomInverseParacurve: 1 }, hs: 0.5, ht: 0, dist: 3 },
  { name: 'negativeRaise', mv: { class: 'ParacurveMovement', raiseHeight: -2 }, hs: 0, ht: 0, dist: 4 },
  { name: 'otherClass', mv: { class: 'AmiyaS2Movement', raiseHeight: 2 }, hs: 0, ht: 0, dist: 4 },
  { name: 'noClass', mv: {}, hs: 0, ht: 0, dist: 4 },
];
const KS = [-0.5, 0, 0.1, 0.37, 0.5, 0.75, 1, 1.5];
const HTS = [0, 0.5, 2];

const arcCases = [];
for (const c of pvCases) {
  const rows = [];
  for (const seed of SEEDS.slice(0, c.name === 'randomHeight' || c.name === 'randomInverse' ? SEEDS.length : 2)) {
    const arc = F.paracurve(c.mv, c.hs, c.ht, c.dist, seed);
    const hs = [];
    if (arc) for (const k of KS) for (const ht of HTS) hs.push([k, ht, F.arcHeight(arc, k, ht)]);
    rows.push({ seed, arc, hs });
  }
  arcCases.push({ name: c.name, rows });
}

// ---- wobble ----
const wobCases = [
  { name: 'basic', mv: { class: 'AmiyaS2Movement', yAnimateOffset: 0.4, yAnimateSpeed: 1.5 } },
  { name: 'zeroAmp', mv: { class: 'AmiyaS2Movement', yAnimateOffset: 0, yAnimateSpeed: 1.5 } },
  { name: 'negative', mv: { class: 'AmiyaS2Movement', yAnimateOffset: -0.3, yAnimateSpeed: 2 } },
  { name: 'badAmp', mv: { class: 'AmiyaS2Movement', yAnimateOffset: 'x', yAnimateSpeed: 1 } },
  { name: 'otherClass', mv: { class: 'ParacurveMovement', yAnimateOffset: 1 } },
  { name: 'noClass', mv: {} },
];

// ---- 复算 ----
const spec = { parts: partCases, arcs: pvCases, arcSeeds: SEEDS, ks: KS, hts: HTS, wobble: wobCases };
const out = {
  parts: partCases.map((c) => ({ name: c.name, out: F.projectileParts(c.proj) })),
  arcs: arcCases,
  wobble: wobCases.map((c) => ({ name: c.name, out: c.name === 'basic' || c.name === 'negative' ? null : null })),
};

// wobble 逐 seed 输出
out.wobble = wobCases.map((c) => ({ name: c.name, rows: SEEDS.map((seed) => ({ seed, out: F.wobble(c.mv, seed) })) }));

add('vfxflight.run', out, spec);

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
