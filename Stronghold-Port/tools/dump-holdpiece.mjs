// tools/dump-holdpiece.mjs
//
// public/js/ui/facingWheel.js 的 holdPiece 对拍：raw.holdPiece 直通 / 调试视图的钉位（WeakMap）+ 一帧 pinLoop。
// rAF 用同步桩：pinLoop 只排一次回调，dump 用 "frame" 操作把它跑一帧。
// 用法：node tools/dump-holdpiece.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/holdpiece.dump.json');
const FW = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/facingWheel.js'), 'utf8');

const grab = (src, name) => {
  const key = 'function ' + name + '(';
  const at = src.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length - 1, depth = 0;
  for (; i < src.length; i++) {
    if (src[i] === '(') depth++;
    else if (src[i] === ')' && --depth === 0) { i++; break; }
  }
  const open = src.indexOf('{', i);
  let d2 = 0;
  for (let j = open; j < src.length; j++) {
    if (src[j] === '{') d2++;
    else if (src[j] === '}' && --d2 === 0) return SRC_SLICE(src, at, j + 1);
  }
  throw new Error('unbalanced ' + name);
};
const SRC_SLICE = (s, a, b) => s.slice(a, b);
const line = (prefix) => FW.split('\n').find((l) => l.startsWith(prefix));

let rafCb = null;
globalThis.requestAnimationFrame = (fn) => { rafCb = fn; return 1; };
globalThis.cancelAnimationFrame = () => { rafCb = null; };
const RE = new Function([line('const rawOf ='), line('const pins ='),
  grab(FW, 'pinLoop'), grab(FW, 'holdPiece'),
  'return { holdPiece };'].join('\n'))();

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

const V_START = (o) => JSON.parse(JSON.stringify(o));
const CASES = [
  { view: { x: 1, y: 1, z: 0 }, ops: [{ op: 'hold', uid: 7, tile: { row: 1, col: 2 } }, { op: 'frame' }] },
  { view: { x: 2, y: 1, z: 3 }, ops: [{ op: 'hold', uid: 7, tile: { row: 1, col: 2 } }, { op: 'frame' }] },
  {
    view: { x: 5, y: 5, z: 0, _tween: { tx: 2, ty: 1, fx: 0, fy: 0, fz: 0, tz: 0, t: 0.5 } },
    ops: [{ op: 'hold', uid: 7, tile: { row: 1, col: 2 } }, { op: 'frame' }],
  },
  {
    view: { x: 2, y: 1, z: 3, _tween: { tx: 0, ty: 0, fx: 0, fy: 0, fz: 0, tz: 0, t: 0.5 } },
    ops: [{ op: 'hold', uid: 7, tile: { row: 1, col: 2 } }, { op: 'frame' }],
  },
  { view: { x: 0, y: 0, z: 0, destroyed: true }, ops: [{ op: 'hold', uid: 7, tile: { row: 1, col: 2 } }, { op: 'frame' }] },
  { view: { x: 0, y: 0, z: 0 }, ops: [{ op: 'hold', uid: 7, tile: { row: 1, col: 2 } }, { op: 'hold', uid: 7, tile: null }, { op: 'frame' }] },
  { view: { x: 0, y: 0, z: 0 }, noViews: true, ops: [{ op: 'hold', uid: 7, tile: { row: 1, col: 2 } }, { op: 'frame' }] },
  { view: { x: 0, y: 0, z: 0 }, hook: 'rec', ops: [{ op: 'hold', uid: 7, tile: { row: 1, col: 2 } }] },
  { view: { x: 0, y: 0, z: 0 }, hook: 'rec', ops: [{ op: 'hold', uid: 7, tile: null }] },
  { view: { x: 0, y: 0, z: 0 }, hook: 'throw', ops: [{ op: 'hold', uid: 7, tile: { row: 1, col: 2 } }] },
  { view: { x: 1, y: 1, z: 0 }, ops: [{ op: 'hold', uid: '7', tile: { row: 1, col: 2 } }, { op: 'hold', uid: 7.5, tile: { row: 1, col: 2 } }] },
  { view: { x: 1, y: 1, z: 0 }, ops: [{ op: 'hold', uid: 7, tile: { row: 1.5, col: 2 } }, { op: 'frame' }] },
  { view: { x: 1, y: 1, z: 0 }, noHeight: true, ops: [{ op: 'hold', uid: 7, tile: { row: 1, col: 2 } }, { op: 'frame' }] },
];

function run(cs) {
  const calls = [];
  const raw = {};
  if (!cs.noViews) {
    const view = cs.view ? V_START(cs.view) : undefined;
    raw.debug = {
      views: { get: (k) => (cs.view ? view : undefined) },
      tiles: cs.noHeight ? undefined : { heightAt: (r, c) => r + c },
    };
    if (!cs.noHeight) raw.debug.tiles = { heightAt: (r, c) => r + c };
  }
  if (cs.hook === 'rec') raw.holdPiece = (uid, tile) => calls.push([uid, tile]);
  if (cs.hook === 'throw') raw.holdPiece = () => { throw new Error('x'); };
  rafCb = null;
  let frames = 0;
  for (const op of cs.ops) {
    if (op.op === 'hold') RE.holdPiece(raw, op.uid, op.tile);
    else if (op.op === 'frame' && rafCb) {
      const fn = rafCb;
      rafCb = null;
      fn();
      frames++;
    }
  }
  const v = raw.debug && raw.debug.views && cs.view ? raw.debug.views.get('p:7') : null;
  return { calls, frames, view: v ?? null };
}

const checks = [{ name: 'holdpiece', out: canon(CASES.map(run)), spec: { cases: CASES } }];
mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
