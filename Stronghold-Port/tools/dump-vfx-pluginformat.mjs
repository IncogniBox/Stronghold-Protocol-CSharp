// tools/dump-vfx-pluginformat.mjs
//
// public/js/render/vfx/pluginFormat.js 的基线：契约限制、id/path/归属判据、operator.fx / flipbook / plugin.fx
// 的校验结果，以及 flipbook 的帧推进与能力表面。
// 用法：node tools/dump-vfx-pluginformat.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxpluginformat.dump.json');

const F = await import('../reference/app/public/js/render/vfx/pluginFormat.js');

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

add('vfxplugin.consts', {
  limits: F.PLUGIN_FX_LIMITS, phases: F.FX_PHASES,
}, { limits: F.PLUGIN_FX_LIMITS, phases: F.FX_PHASES });

const IDS = ['a', 'a-b', 'a_b', 'a1', 'A', '', '-a', 'a'.repeat(96), 'a'.repeat(97), 'constructor',
  'prototype', '__proto__', 'fx_knight', 'char_x_foo_1', 'a b', 'a/b'];
add('vfxplugin.ids', { ids: IDS.map((v) => F.fxId(v)) }, { ids: IDS });

const PATHS = ['fx/a.json', 'fx/a.png', 'fx/a/b_c-d.png', '/fx/a.json', 'fx/a.txt', 'fx/a-b/c.png',
  'fx/a/b/c.jpeg', 'fx//a.png', 'fx/a b.png', 'fx/a.PNG', 'fx/a'];
add('vfxplugin.paths', { paths: PATHS.map((v) => F.fxPath(v)) }, { paths: PATHS });

const OWN = [
  { id: 'char_x_my_mod_1', owners: ['my-mod'] },
  { id: 'char_x_my_mod_1', owners: ['other'] },
  { id: 'char_x_my_mod_1', owners: [] },
  { id: 'char_x_my-mod_1', owners: ['my-mod'] },
  { id: 'char_x_my_mod_1', owners: ['my-mod', 'my_mod'] },
  { id: 'char_x_My_mod_1', owners: ['my-mod'] },
  { id: 'char_x_my_mod_' + 'a'.repeat(90), owners: ['my-mod'] },
];
add('vfxplugin.owns', { owns: OWN.map((c) => F.ownsFxUnit(c.id, c.owners)) }, { cases: OWN });

const OPERATOR = [
  { unit: 'knight' },
  { unit: 'knight', skills: { '0': 'skill_a', s2: 'skill-b' } },
  { unit: 'Knight' },
  { unit: 5 },
  { skills: {} },
  { unit: 'knight', extra: 1 },
  { unit: 'knight', skills: { '0': 'A' } },
  { unit: 'knight', skills: { '0': 'a', '1': 'b', '2': 'c', '3': 'd', '4': 'e', '5': 'f', '6': 'g', '7': 'h', '8': 'i', '9': 'j', '10': 'k' } },
  { unit: 'knight', skills: [] },
];
add('vfxplugin.operator', { problems: OPERATOR.map((fx) => F.operatorFxProblems(fx)) }, { cases: OPERATOR });

const FLIPBOOK = [
  { image: 'fx/a.png', frames: 8, cols: 4, fps: 12 },
  { image: 'fx/a.png', frames: 8, cols: 4, fps: 12, anchor: [0.5, 0.5], scale: 1.5, blend: 'add', loop: true },
  { image: 'fx/a.jpg', frames: 8, cols: 4, fps: 12 },
  { image: 'fx/a.png', frames: 0, cols: 4, fps: 12 },
  { image: 'fx/a.png', frames: 8, cols: 9, fps: 12 },
  { image: 'fx/a.png', frames: 8, cols: 4, fps: 0 },
  { image: 'fx/a.png', frames: 8, cols: 4, fps: 12, anchor: [0.5] },
  { image: 'fx/a.png', frames: 8, cols: 4, fps: 12, anchor: [0.5, 1.5] },
  { image: 'fx/a.png', frames: 8, cols: 4, fps: 12, scale: 9 },
  { image: 'fx/a.png', frames: 8, cols: 4, fps: 12, blend: 'mul' },
  { image: 'fx/a.png', frames: 8, cols: 4, fps: 12, loop: 1 },
  { image: 'fx/a.png', frames: 8, cols: 4, fps: 12, extra: true },
  { image: 'fx/a.png', frames: 8.5, cols: 4, fps: 12 },
];
add('vfxplugin.flipbook', { problems: FLIPBOOK.map((b) => F.flipbookProblems(b)) }, { cases: FLIPBOOK });

const OWNERS = ['my-mod', 'other-mod'];
const PLUGIN = [
  {},
  { index: 'fx/index.json' },
  { index: 'fx/other.json' },
  { flipbooks: { run: { image: 'fx/run.png', frames: 4, cols: 2, fps: 10 } } },
  { flipbooks: { Run: { image: 'fx/run.png', frames: 4, cols: 2, fps: 10 } } },
  { bind: { char_x_my_mod_1: { s1: { skillStart: 'run', hit: 'hit' } } } },
  { bind: { char_x_other_mod_1: { s1: { skillStart: 'run' } } } },
  { bind: { char_x_my_mod_1: { s1: { skillStart: 'Run' } } } },
  { bind: { char_x_my_mod_1: { s1: { unknown: 'run' } } } },
  { silentPhases: ['attack', 'skillEnd'] },
  { silentPhases: ['1bad'] },
  { silentPhases: 'attack' },
  { unknown: 1 },
];
add('vfxplugin.plugin', { problems: PLUGIN.map((fx) => F.pluginFxProblems(fx, OWNERS)) }, { cases: PLUGIN, owners: OWNERS });

const B = { image: 'fx/run.png', frames: 8, cols: 3, fps: 12 };
const TIMES = [-0.1, 0, 0.04, 0.0417, 0.5, 0.666, 0.667, 1, 2.5];
const FRAMES = [
  { b: B, times: TIMES },
  { b: { ...B, loop: true }, times: TIMES },
  { b: { ...B, frames: 7, cols: 2, fps: 30 }, times: [0, 0.2, 0.21, 0.99, 3] },
];
add('vfxplugin.frame', { frames: FRAMES.map((c) => ({ b: c.b, out: c.times.map((t) => F.flipbookFrame(c.b, t)) })) }, { cases: FRAMES });

add('vfxplugin.surface', { surface: F.pluginFxSurface() }, {});

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'checks', checks.length);
