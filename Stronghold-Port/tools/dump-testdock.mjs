// tools/dump-testdock.mjs
//
// public/js/ui/testDock.js 的纯逻辑对拍：DOCK_REM、remOf、dockMetricsFromStyle、dockHome、dockObstacles、
// rectAreaOverlap、clampDock、readDockPos / writeDockPos（存储口用固定脚本重建）。
// 用法：node tools/dump-testdock.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as T from '../reference/app/public/js/ui/testDock.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/testdock.dump.json');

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

const SIZES = [null, { width: 0, height: 0 }, { width: 720, height: 1000 }, { width: 721, height: 1000 },
  { width: 1920, height: 1080 }, { width: 3840, height: 2160 }, { width: 1280, height: 720 },
  { width: 2560, height: 1440 }, { width: 100, height: 100 }, { width: '1366', height: 768 },
  { width: -10, height: 800 }, { width: 800, height: 0 }];

const STYLES = [
  null,
  { values: {} },
  { values: { '--dock-w': '4.2rem', '--dock-margin': '0.1', '--dock-team-right': '3', '--dock-top': 'abc', '--dock-hand-clear': '' } },
  { values: { '--dock-w': '', '--dock-team-rows': '3.5', '--dock-ready-w': '2rem', '--dock-shop-top': '1e0' } },
  { throw: true },
];

const RECTS = [
  [null, null],
  [{ x: 0, y: 0, w: 10, h: 10 }, { x: 5, y: 5, w: 10, h: 10 }],
  [{ x: 0, y: 0, w: 10, h: 10 }, { x: 10, y: 0, w: 10, h: 10 }],
  [{ x: 0, y: 0, w: 10, h: 10 }, { x: -5, y: -5, w: 4, h: 4 }],
  [{ x: 0, y: 0 }, { x: 0, y: 0, w: 5, h: 5 }],
  [{ x: 0, y: 0, w: null, h: 5 }, { x: 0, y: 0, w: 5, h: 5 }],
  [{ x: 4, y: 1, w: 3, h: 2 }, { x: 5, y: 2, w: 3, h: 3 }],
];

const CLAMPS = [
  { pos: { x: -5, y: 999 }, viewport: { width: 800, height: 600 }, panel: { width: 300, height: 200 } },
  { pos: null, viewport: { width: 800, height: 600 }, panel: { width: 300, height: 200 } },
  { pos: { x: '12', y: 3.5 }, viewport: { width: 800, height: 600 }, panel: { width: '40', height: 20 } },
  { pos: { x: 'abc', y: 1 }, viewport: { width: 800, height: 600 }, panel: { width: 300, height: 200 } },
  { pos: { x: 10, y: 10 }, viewport: { width: 200, height: 150 }, panel: { width: 500, height: 400 } },
  { pos: { x: 1, y: 2 }, viewport: null, panel: null },
  { pos: { x: 1, y: 2 }, viewport: { width: 'x', height: 5 }, panel: { width: null, height: 3 } },
  { pos: { x: 100, y: 100 }, viewport: { width: 800, height: 600 }, panel: { width: -10, height: -20 } },
];

const STORAGES = [
  null,
  { data: {} },
  { data: { [T.DOCK_POS_KEY]: '{"x":1,"y":2}' } },
  { data: { [T.DOCK_POS_KEY]: 'bad' } },
  { data: { [T.DOCK_POS_KEY]: '{"x":"3","y":4}' } },
  { data: { [T.DOCK_POS_KEY]: '{"x":null,"y":2}' } },
  { data: { [T.DOCK_POS_KEY]: '{"x":1}' } },
  { data: { [T.DOCK_POS_KEY]: '{"x":[],"y":{"a":1}}' } },
  { data: { [T.DOCK_POS_KEY]: '{"x":1,"y":2}' }, throwGet: true },
  { data: {} },
];

const WRITES = [
  { pos: { x: 10, y: 20 }, storage: { data: {} } },
  { pos: { x: 1.5, y: -2 }, storage: { data: { keep: 'x' } } },
  { pos: { x: '7', y: 8 }, storage: { data: {} } },
  { pos: { x: 'abc', y: 8 }, storage: { data: {} } },
  { pos: null, storage: { data: {} } },
  { pos: { x: 1, y: 2 }, storage: null },
  { pos: { x: 1, y: 2 }, storage: { data: {}, noSet: true } },
  { pos: { x: 1, y: 2 }, storage: { data: {}, throwSet: true } },
  { pos: { x: null, y: 2 }, storage: { data: {} } },
];

const storageOf = (s) => {
  if (!s) return null;
  const map = new Map(Object.entries(s.data ?? {}));
  const st = {
    getItem: (k) => { if (s.throwGet) throw new Error('get'); return map.has(k) ? map.get(k) : null; },
    map,
  };
  if (!s.noSet) {
    st.setItem = (k, v) => { if (s.throwSet) throw new Error('set'); map.set(k, v); };
  }
  return st;
};

const outs = {
  remConst: T.DOCK_REM,
  key: T.DOCK_POS_KEY,
  rem: SIZES.map((s) => T.remOf(s?.width, s?.height)),
  metrics: STYLES.map((s) => {
    if (s === null) return T.dockMetricsFromStyle(null);
    if (s.throw) return T.dockMetricsFromStyle({ getPropertyValue: () => { throw new Error('x'); } });
    return T.dockMetricsFromStyle({ getPropertyValue: (k) => s.values[k] ?? '' });
  }),
  home: SIZES.map((s) => T.dockHome(s)),
  obstacles: SIZES.map((s) => T.dockObstacles(s)),
  overlap: RECTS.map(([a, b]) => T.rectAreaOverlap(a, b)),
  clamp: CLAMPS.map((c) => T.clampDock(c.pos, c.viewport, c.panel)),
  read: STORAGES.map((s) => T.readDockPos(storageOf(s))),
  write: WRITES.map(({ pos, storage }) => {
    const st = storageOf(storage);
    const ok = T.writeDockPos(pos, st);
    return { ok, value: st && st.map.has(T.DOCK_POS_KEY) ? st.map.get(T.DOCK_POS_KEY) : null };
  }),
};

const checks = [{
  name: 'testdock',
  out: canon(outs),
  spec: { sizes: SIZES, styles: STYLES, rects: RECTS, clamps: CLAMPS, storages: STORAGES, writes: WRITES },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
