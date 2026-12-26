// tools/dump-render-extra.mjs
//
// public/js/render/fx/speeds.js（投射物视觉速度）、fx/limits.js（共用常量/缓动）、
// render/manifold.js（流形表现判定）的逐位基线。
// 用法：node tools/dump-render-extra.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/render-extra.dump.json');

const origError = console.error;
console.error = () => {};
const SP = await import('../reference/app/public/js/render/fx/speeds.js');
const LIM = await import('../reference/app/public/js/render/fx/limits.js');
const MF = await import('../reference/app/public/js/render/manifold.js');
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

// ---- speeds.js：无 sim 表 → 有 sim 表 → 清空 ----
const kinds = ['arrow', 'bolt', 'bomb', 'lob', 'orb', 'drone', 'enemy', 'boomerang', 'boomerangReturn', 'droneBomb', 'mystery'];
const noSim = kinds.map((k) => [k, SP.projSpeed(k)]);
SP.setSimProjectileSpeeds({ arrow: 20, bolt: 0, orb: -1, droneBomb: 7, mystery: 3 }, 4.5);
const withSim = kinds.map((k) => [k, SP.projSpeed(k)]);
SP.setSimProjectileSpeeds(null);
const cleared = kinds.map((k) => [k, SP.projSpeed(k)]);
SP.setSimProjectileSpeeds({ arrow: 2 }, 0);
const zeroBack = [SP.projSpeed('boomerangReturn'), SP.projSpeed('arrow')];
SP.setSimProjectileSpeeds(null);
const speedCase = { noSim, withSim, cleared, zeroBack };
add('speeds.projSpeed', speedCase, speedCase);

// ---- limits.js ----
const limitsCase = {
  MAX_PARTICLES: LIM.MAX_PARTICLES,
  SKILL_GOLD: LIM.SKILL_GOLD,
  NO_OPTS: LIM.NO_OPTS,
  clamp: [[-1, 0, 1], [2, 0, 1], [0.5, 0, 1], [0.5, 1, 0], [NaN, 0, 1], [3, 3, 3]]
    .map(([v, lo, hi]) => [v, lo, hi, LIM.clamp(v, lo, hi)]),
  easeOut: [0, 0.25, 0.5, 0.75, 1].map((t) => [t, LIM.easeOut(t)]),
};
add('limits.consts', limitsCase, limitsCase);

// ---- manifold.js ----
const manifoldCase = {
  id: MF.MANIFOLD,
  isManifold: [
    { spine: MF.MANIFOLD }, { defId: MF.MANIFOLD }, { spine: 'other', defId: MF.MANIFOLD },
    { spine: '', defId: MF.MANIFOLD }, { spine: 'other', defId: 'other' }, {}, null,
  ].map((info) => [info, MF.isManifold(info)]),
  copyForm: [{ position: 'RANGED' }, { position: 'MELEE' }, { position: 'NONE' }, {}, null, { position: 5 }]
    .map((rec) => [rec, MF.manifoldCopyForm(rec)]),
  attackForm: ['none', 'arrow', '', null, 5].map((k) => [k, MF.manifoldAttackForm(k)]),
};
add('manifold.forms', manifoldCase, manifoldCase);

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
