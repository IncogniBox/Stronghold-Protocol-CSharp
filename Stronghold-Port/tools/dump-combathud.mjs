// tools/dump-combathud.mjs
//
// ui/combatHud.js 的纯助手对拍：队友进度行、联防/最终攻势的层下标与翻页、客户端 HUD 提示块条件。
// 用法：node tools/dump-combathud.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/combathud.dump.json');

// combatHud.js 里的原样表达式。
const progressLine = (p) => {
  if (p.done) return { done: true, text: null };
  const x = p.resolved ?? p.killed;
  return { done: false, text: (x != null && p.total != null) ? `${x}/${p.total}` : '•••' };
};
const layerIndex = (layers, layer) => {
  const list = Array.isArray(layers) ? layers : [];
  return Math.max(0, list.findIndex((l) => l.key === (layer || 'ALL')));
};
const layerStep = (layers, idx, d, onLayer) => {
  const list = Array.isArray(layers) ? layers : [];
  if (!list.length || !onLayer) return { changed: false, key: null };
  const n = Math.min(list.length - 1, Math.max(0, idx + d));
  return n !== idx ? { changed: true, key: list[n].key } : { changed: false, key: null };
};
const clientFlags = (myDone, observing, spectating, layerCount) => ({
  waiting: myDone && !observing,
  spectatorNote: spectating && !observing,
  observingPill: observing && layerCount === 0,
  halves: layerCount > 0,
});

const PROGRESS = [
  { done: true, killed: 5, total: 9 },
  { done: false, resolved: 3, total: 9 },
  { done: false, killed: 3, total: 9 },
  { done: false, resolved: null, killed: 3, total: 9 },
  { done: false, resolved: 0, total: 0 },
  { done: false, resolved: '3', total: '9' },
  { done: false, resolved: 3 },
  { done: false, total: 9 },
  { done: 1, killed: 1, total: 2 },
];
const LAYERS = [
  { layers: [{ key: 'ALL' }, { key: 'L' }, { key: 'R' }], layer: 'L' },
  { layers: [{ key: 'ALL' }, { key: 'L' }, { key: 'R' }], layer: 'ALL' },
  { layers: [{ key: 'ALL' }, { key: 'L' }, { key: 'R' }], layer: null },
  { layers: [{ key: 'ALL' }, { key: 'L' }, { key: 'R' }], layer: 'X' },
  { layers: [{ key: 'L' }, { key: 'R' }], layer: 'L' },
  { layers: [], layer: 'L' },
  { layers: null, layer: 'L' },
  { layers: [{ key: 'ALL' }, { key: 'L' }], layer: '' },
];
const STEPS = [
  [{ key: 'ALL' }, { key: 'L' }, { key: 'R' }],
  [{ key: 'L' }, { key: 'R' }],
  [],
];
const STEP_CALLS = [
  [0, 1, true], [0, -1, true], [2, 1, true], [2, -1, true], [1, 1, true],
  [0, 1, false], [3, 1, true], [0, 5, true], [0, -5, true],
];
const FLAGS = [
  [true, false, false, 0], [true, true, false, 0], [false, false, true, 0],
  [true, false, true, 3], [false, true, false, 3], [false, false, false, 0],
  [true, false, true, 1],
];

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

const outs = {
  progress: PROGRESS.map(progressLine),
  indices: LAYERS.map((c) => layerIndex(c.layers, c.layer)),
  steps: STEPS.map((layers, li) => STEP_CALLS.map(([idx, d, cb]) => layerStep(layers, idx, d, cb))),
  flags: FLAGS.map(([md, ob, sp, n]) => clientFlags(md, ob, sp, n)),
};

const checks = [{
  name: 'combathud',
  spec: { progress: PROGRESS, layers: LAYERS, stepLayers: STEPS, stepCalls: STEP_CALLS, flags: FLAGS },
  out: canon(outs),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
