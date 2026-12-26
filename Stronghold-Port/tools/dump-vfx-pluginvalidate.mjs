// tools/dump-vfx-pluginvalidate.mjs
//
// public/js/render/vfx/pluginValidate.js 的基线：boundedFxJson 与 validateFxPrefab 的通过/失败（失败按消息比较）。
// 用法：node tools/dump-vfx-pluginvalidate.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxpluginvalidate.dump.json');

const V = await import('../reference/app/public/js/render/vfx/pluginValidate.js');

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
const run = (fn) => { try { fn(); return null; } catch (e) { return String(e.message); } };

// ---- boundedFxJson ----
const BOUNDED = [
  { label: 'ok', value: { a: [1, 'x', { b: true }] } },
  { label: 'big-number', value: { a: 10001 } },
  { label: 'neg-big-number', value: { a: -10000.5 } },
  { label: 'long-string', value: { a: 'x'.repeat(257) } },
  { label: 'proto-key', value: JSON.parse('{"__proto__":1}') },
  { label: 'prototype-key', value: { prototype: 1 } },
  { label: 'constructor-key', value: { constructor: 1 } },
];
{
  // depth 26
  let deep = 1; for (let i = 0; i < 25; i++) deep = { a: deep };
  BOUNDED.push({ label: 'deep', value: deep });
  const cases = BOUNDED.map((c) => ({ label: c.label, value: c.value, out: run(() => V.boundedFxJson(c.value)) }));
  add('vfxvalidate.bounded', { cases: cases.map((c) => ({ label: c.label, out: c.out })) }, { cases });
}

// ---- validateFxPrefab ----
const TEX = { flat: true, alt: true };
const VALID = {
  format: 'fx-prefab', version: 1, key: 'run', root: 0,
  nodes: [
    { id: 0, name: 'root', parent: null, children: [1], active: true, pos: [0, 0, 0], rot: [0, 0, 0, 1], scale: [1, 1, 1],
      particleSystem: {
        lengthInSec: 1.5, looping: true, prewarm: false, startDelay: 0, playOnAwake: true, simulationSpeed: 1,
        moveWithTransform: 0, scalingMode: 1,
        InitialModule: { startLifetime: 0.5, startSpeed: 1, startSize: 0.2, startColor: [1, 1, 1, 1], maxNumParticles: 16 },
        EmissionModule: { rateOverTime: 8, m_Bursts: [{ time: 0, countCurve: 2, cycleCount: 1 }] },
      },
      particleSystemRenderer: { m_Enabled: true, renderMode: 'billboard', renderAlignment: 'view', materials: [0], m_SortingOrder: 0, m_SortingLayer: 0 },
      behaviours: [{ class: 'ParticleEffect', enabled: true, fields: { _isLoop: false, _maxLifetime: -1 } }] },
    { id: 1, name: 'quad', parent: 0, active: true, meshFilter: { builtin: 'Quad' },
      meshRenderer: { m_Enabled: true, materials: [1], m_SortingOrder: 1 } },
  ],
  materials: [
    { name: 'm', shader: 'Torappu/Particles/Additive', textures: { _MainTex: { tex: 'flat', st: [1, 1, 0, 0] } },
      passes: [{ blend: ['SrcAlpha', 'OneMinusSrcAlpha', 'One', 'OneMinusSrcAlpha'], blendOp: 'Add', zTest: 'LessEqual', zWrite: false, cull: 'Off', colorMask: 15 }],
      keywords: ['_A'], floats: { _W: 1 }, colors: { _Color: [1, 1, 1, 1] } },
    { name: 'm2', shader: 'Torappu/Particles/Alpha Blended', textures: { _MainTex: { tex: 'alt' } } },
  ],
  textures: ['flat', 'alt'],
};
const clone = (v) => JSON.parse(JSON.stringify(v));
const CASES = [];
const push = (label, d, textures = TEX, out = undefined) => CASES.push({ label, d, textures, out });
push('valid', VALID);

const v = () => clone(VALID);
let d;
d = v(); d.format = 'other'; push('format', d);
d = v(); d.version = 2; push('version', d);
d = v(); d.key = 'Run'; push('key', d);
d = v(); d.nodes = []; push('no-nodes', d);
d = v(); d.root = 1; push('root', d);
d = v(); d.refs = [1]; push('refs', d);
d = v(); d.meshes = [{}]; push('meshes', d);
d = v(); d.clips = [{}]; push('clips', d);
d = v(); d.textures = ['nope']; push('undeclared-texture', d);
d = v(); d.materials = new Array(17).fill(VALID.materials[0]); push('too-many-materials', d);
d = v(); d.materials[0].shader = 'Torappu/Particles/Other'; push('material-shader', d);
d = v(); d.materials[0].textures._MainTex.tex = 'nope'; push('material-texture', d);
d = v(); d.materials[0].textures._MainTex.st = [1, 1, 0]; push('material-st', d);
d = v(); d.materials[0].passes = [{}, {}, {}]; push('pass-count', d);
d = v(); d.materials[0].passes[0].blend = ['SrcAlpha', 'One']; push('pass-blend', d);
d = v(); d.materials[0].passes[0].zTest = 'Sometimes'; push('pass-ztest', d);
d = v(); d.materials[0].passes[0].colorMask = 16; push('pass-colormask', d);
d = v(); d.materials[0].keywords = new Array(33).fill('k'); push('keywords', d);
d = v(); d.materials[0].colors._Color = [1, 1, 1]; push('colors', d);
d = v(); d.nodes[0].light = true; push('node-field', d);
d = v(); d.nodes[1].parent = 5; push('node-parent', d);
d = v(); d.nodes[0].children = [0]; push('node-children', d);
d = v(); d.nodes[0].active = 2; push('node-active', d);
d = v(); d.nodes[0].pos = [0, 0]; push('node-pos', d);
d = v(); d.nodes[0].behaviours = [VALID.nodes[0].behaviours[0], VALID.nodes[0].behaviours[0]]; push('behaviour-count', d);
d = v(); d.nodes[0].behaviours[0].class = 'EmptyEffect'; push('behaviour-class', d);
d = v(); d.nodes[0].behaviours[0].fields._extra = 1; push('behaviour-fields', d);
d = v(); d.nodes[0].behaviours[0].fields._delayToPlay = 31; push('behaviour-delay', d);
d = v(); d.nodes[1].meshFilter = { builtin: 'Cube' }; push('mesh-filter', d);
d = v(); d.nodes[1].meshRenderer.materials = [2]; push('renderer-material', d);
d = v(); d.nodes[0].particleSystemRenderer.renderMode = 'mesh'; push('render-mode', d);
d = v(); d.nodes[1].meshRenderer.m_SortingOrder = 101; push('sorting-order', d);
d = v(); d.nodes[0].particleSystem.extra = 1; push('ps-module', d);
d = v(); d.nodes[0].particleSystem.prewarm = true; push('ps-prewarm', d);
d = v(); d.nodes[0].particleSystem.lengthInSec = 31; push('ps-length', d);
d = v(); d.nodes[0].particleSystem.InitialModule.maxNumParticles = 0; push('ps-capacity', d);
d = v(); d.nodes[0].particleSystem.InitialModule.startLifetime = 31; push('ps-lifetime', d);
d = v(); d.nodes[0].particleSystem.InitialModule.startColor = [1, 1, 1, 2]; push('ps-color', d);
d = v(); d.nodes[0].particleSystem.EmissionModule.rateOverTime = 300; push('ps-rate', d);
d = v(); d.nodes[0].particleSystem.EmissionModule.m_Bursts = new Array(17).fill({ countCurve: 1 }); push('ps-bursts', d);
d = v(); d.nodes[0].particleSystem.EmissionModule.m_Bursts[0].countCurve = 300; push('burst-count', d);
d = v(); d.nodes[0].particleSystem.EmissionModule.m_Bursts[0].cycleCount = 0; push('burst-cycle', d);
d = v(); d.nodes[0].particleSystem.InitialModule.startSpeed = '1'; push('ps-speed-type', d);
d = v(); d.nodes[0].particleSystem.InitialModule.maxNumParticles = 999; push('ps-particles-cap', d);

{
  // 17 个粒子系统超过 CAP.systems（16）
  const nodes = [{ id: 0, name: 'root', parent: null, active: true }];
  for (let i = 1; i <= 17; i++) nodes.push({ id: i, parent: 0, active: true, particleSystem: clone(VALID.nodes[0].particleSystem) });
  const dd = { ...clone(VALID), nodes, materials: clone(VALID.materials), textures: clone(VALID.textures) };
  push('systems-cap', dd);
}

{
  const cases = CASES.map((c) => ({ label: c.label, d: c.d, textures: c.textures, out: c.out !== undefined ? c.out : run(() => V.validateFxPrefab(c.d, c.textures)) }));
  add('vfxvalidate.prefab', { cases: cases.map((c) => ({ label: c.label, out: c.out })) }, { cases });
}

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'checks', checks.length);
