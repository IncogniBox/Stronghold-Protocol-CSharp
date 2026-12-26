// tools/dump-vfx-yuwallrunner.mjs
//
// public/js/render/vfx/yuwall.js 的 YuWall 实例：假 wiring（ofx.lib/ctx/spawn、fxKey）跑 ops。
// 用法：node tools/dump-vfx-yuwallrunner.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxyuwallrunner.dump.json');
const M = await import('../reference/app/public/js/render/vfx/yuwall.js');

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
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const CFG = {
  _offset: 0.4, _effectWhenHorizontal: 'yu_h',
  _effectVerticalWhenAtWorldLeft: 'yu_vl', _effectVerticalWhenAtWorldRight: 'yu_vr',
  _effectEdgeWhenHorizontalLeft: 'yu_ehl', _effectEdgeWhenHorizontalRight: 'yu_ehr',
  _effectEdgeWhenVerticalWorldLeftDown: 'yu_vld', _effectEdgeWhenVerticalWorldLeftUp: 'yu_vlu',
  _effectEdgeWhenVerticalWorldRightDown: 'yu_vrd', _effectEdgeWhenVerticalWorldRightUp: 'yu_vru',
  _edgeEffectIntervalFirstTick: 0.5, _edgeEffectInterval: 1.5,
};
const rootDef = { nodes: [{ behaviours: [{ class: 'YuS3EffectWithEdgeBehaviour', fields: CFG }] }] };
const srcDef = (root) => ({ nodes: [{ behaviours: [{ class: 'YuS3EffectBehaviour', fields: { _effectEachGrid: root } }] }] });

const DEFS0 = {
  yu_skill3_range_01_source: srcDef('yu_root'),
  'yu_skill3_range_01_source_nian': srcDef('yu_root_nian'),
  yu_root: rootDef,
  yu_root_nian: rootDef,
  yu_h: {}, yu_vl: {}, yu_vr: {}, yu_ehl: {}, yu_ehr: {},
  yu_vld: {}, yu_vlu: {}, yu_vrd: {}, yu_vru: {},
  src_no_cfg: srcDef('yu_nocfg'),
  yu_nocfg: { nodes: [{ behaviours: [{ class: 'Other', fields: {} }] }] },
  src_missing_root: srcDef('yu_missing'),
};
const LIB0 = Object.keys(DEFS0);
const variants = { yu_root: 'yu_root_nian' };

const VIEWS = {
  u1: { id: 'u1', x: 1.5, y: 1.2, dir: 'RIGHT', alive: true },
  u2: { id: 'u2', x: 1.8, y: 1.6, dir: 'UP', alive: true },
  u3: { id: 'u3', x: 0.6, y: 0.4, dir: 'RIGHT', alive: true },
  u4: { id: 'u4', x: 1.2, y: 1.2, dir: 'LEFT', alive: true },
  u5: { id: 'u5', x: 2.2, y: 0.2, dir: 'DOWN', alive: true },
  u6: { id: 'u6', x: 1.1, y: 1.1, dir: 'RIGHT', alive: true },
  dead: { id: 'dead', x: 1, y: 1, alive: false },
};

const SPEC = {
  defs: DEFS0, lib: LIB0, variants, views: VIEWS,
  fieldRect: { r0: -0.2, r1: 2.4, c0: 0.4, c1: 2.6 },
  camX: 10, heightAt: { '1,2': 0.5, '2,2': 0.25 },
  ops: [
    { op: 'new', owner: 'u1', source: 'yu_skill3_range_01_source' },
    { op: 'update' },
    { op: 'advance', dt: 0.6 },
    { op: 'update' },
    { op: 'advance', dt: 2 },
    { op: 'update' },
    { op: 'stop' },
    { op: 'update' },
    { op: 'new', owner: 'u2', source: 'yu_skill3_range_01_source' },
    { op: 'advance', dt: 1 },
    { op: 'update' },
    { op: 'new', owner: 'u3', source: 'yu_skill3_range_01_source_nian' },
    { op: 'new', owner: 'u4', source: 'src_missing_root' },
    { op: 'load', key: 'yu_missing', def: rootDef },
    { op: 'update' },
    { op: 'new', owner: 'u5', source: 'src_no_cfg' },
    { op: 'new', owner: 'dead' },
    { op: 'new', owner: 'u1', source: 'yu_skill3_range_01_source' },
    { op: 'setActive', value: false },
    { op: 'update' },
    { op: 'setActive', value: true },
    { op: 'kill' },
    { op: 'setCam', value: -5 },
    { op: 'new', owner: 'u6', source: 'yu_skill3_range_01_source' },
    { op: 'advance', dt: 1 },
    { op: 'update' },
  ],
};

const mkFake = (spec) => {
  const defs = JSON.parse(JSON.stringify(spec.defs));
  const lib = new Set(spec.lib);
  const w = {
    ofx: {
      active: true, time: 0, lite: false,
      lib: {
        def: (k) => defs[k] ?? null, has: (k) => lib.has(k),
        preload: (keys, o) => { w.preloads.push({ keys: keys.slice(), half: !!o?.half }); return Promise.resolve(); },
      },
      ctx: {
        fieldRect: () => spec.fieldRect ?? null,
        cam: () => ({ position: () => ({ x: spec.camX }) }),
        heightAt: (r, c) => spec.heightAt?.[r + ',' + c],
      },
      spawn: (k, place, o) => {
        const h = {
          id: 'h' + (w.handles.length + 1), key: k, pos: [...place.pos], groundZ: place.groundZ,
          owner: o?.owner?.id ?? null, loop: !!o?.loop, important: !!o?.important,
          data: o && 'data' in o ? (o.data === undefined ? 'undef' : o.data) : 'none',
          alive: true, stopped: 0, killed: 0,
        };
        h.stop = () => { if (h.alive) { h.alive = false; h.stopped++; } };
        h.kill = () => { if (h.alive) { h.alive = false; h.killed++; } };
        w.handles.push(h);
        return h;
      },
    },
    fxKey: (k) => spec.variants?.[k] ?? k,
    preloads: [], handles: [], notes: [],
  };
  w.defs = defs; w.lib = lib;
  return w;
};

const w = mkFake(SPEC);
// 运行期状态与 spec 分开，避免 ops 改 SPEC 后 dump 里的初值变化
const state = { camX: SPEC.camX, fieldRect: SPEC.fieldRect };
w.ofx.ctx.fieldRect = () => state.fieldRect ?? null;
w.ofx.ctx.cam = () => ({ position: () => ({ x: state.camX }) });
let wall = null;
const trace = [];
let hc = 0, pc = 0;

const wallSum = () => (wall ? {
  alive: wall.alive, started: !!wall.started, next: wall.next,
  pending: wall.pending ? [...wall.pending].sort() : [],
  parts: wall.parts.map((p) => ({ root: !!p.root, edge: !!p.edge, key: p.key ?? null, hasH: !!p.h, hAlive: p.h ? p.h.alive : null })),
} : null);
const hsum = (h) => ({ id: h.id, key: h.key, alive: h.alive, stopped: h.stopped, killed: h.killed });

for (const op of SPEC.ops) {
  switch (op.op) {
    case 'new': wall = new M.YuWall(w, SPEC.views[op.owner], op.source); break;
    case 'update': wall?.update(); break;
    case 'advance': w.ofx.time += op.dt; break;
    case 'stop': wall?.stop(); break;
    case 'kill': wall?.kill(); break;
    case 'setActive': w.ofx.active = op.value; break;
    case 'setCam': state.camX = op.value; break;
    case 'setRect': state.fieldRect = op.value; break;
    case 'load': w.defs[op.key] = op.def; w.lib.add(op.key); break;
    default: throw new Error('unknown op ' + op.op);
  }
  await new Promise((r) => setTimeout(r, 0));
  trace.push({
    op: op.op,
    spawns: w.handles.slice(hc).map(hsum),
    preloads: w.preloads.slice(pc),
    wall: wallSum(),
    handles: w.handles.map(hsum),
    time: w.ofx.time,
  });
  hc = w.handles.length; pc = w.preloads.length;
}

const checks = [{ name: 'vxyw.trace', out: canon(trace), spec: SPEC }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'trace', trace.length, 'handles', w.handles.length, 'preloads', w.preloads.length);
