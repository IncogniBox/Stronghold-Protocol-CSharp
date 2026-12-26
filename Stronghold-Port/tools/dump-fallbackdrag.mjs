// tools/dump-fallbackdrag.mjs
//
// ui/fallbackField.js 的拖拽落点纯逻辑对拍：targetAt / dropState / holdPiece 目标 / setPieceDir /
// 抬手与取消事件 / pieceAtClientPoint 的判定。DOM 元素用简化模型（inRoot / drop / row / col / idx / pieceUid）。
// 用法：node tools/dump-fallbackdrag.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/fallbackdrag.dump.json');

const targetAt = (elements, clientX, clientY) => {
  for (const el of elements) {
    if (!el || !el.inRoot) continue;
    const t = el.drop ? el : null;
    if (!t) continue;
    if (t.drop === 'board') return { area: 'board', row: Number(t.row), col: Number(t.col) };
    if (t.drop === 'hand') return { area: 'hand', idx: Number(t.idx) };
  }
  return { area: 'outside', clientX, clientY };
};
const dropState = (moved, target, uid, canPlace) => {
  if (!moved || !target || typeof canPlace !== 'function') return null;
  try { return canPlace(uid, target) ? 'legal' : 'illegal'; } catch { return null; }
};
const holdTarget = (tile) => ((tile && Number.isInteger(tile.row) && Number.isInteger(tile.col))
  ? { row: tile.row, col: tile.col } : null);
const normalizeDir = (dir) => {
  const d = typeof dir === 'string' ? dir.toUpperCase() : null;
  return d && ['UP', 'RIGHT', 'DOWN', 'LEFT'].includes(d) ? d : null;
};
const releaseEvent = (moved, target) => (moved ? { type: 'pieceDrop', target } : { type: 'pieceClick' });
const cancelEvent = (moved) => (moved ? { type: 'pieceDrop', target: { area: 'outside', clientX: -1, clientY: -1 } } : null);
const pieceAt = ({ destroyed, mode, camera, hasDrag, clientX, clientY, hit }) => {
  if (destroyed || mode !== 'prep' || camera === 'pen' || hasDrag
    || !Number.isFinite(clientX) || !Number.isFinite(clientY)) return null;
  if (!hit || !hit.inRoot) return null;
  const uid = Number(hit.pieceUid);
  return Number.isInteger(uid) ? uid : null;
};

const TARGETS = [
  [{ inRoot: false, drop: 'board', row: 1, col: 2 }, { inRoot: true, drop: 'board', row: 3, col: 4 }],
  [{ inRoot: true, drop: 'hand', idx: 5 }],
  [{ inRoot: true, drop: 'temp', idx: 1 }, { inRoot: true, drop: 'hand', idx: 2 }],
  [{ inRoot: true, drop: 'board' }],
  [{ inRoot: true, drop: null }, { inRoot: true, drop: 'board', row: 0, col: 9 }],
  [],
];
const DROPS = [
  [true, { area: 'board', row: 1, col: 2 }, 7, 'ok'],
  [true, { area: 'board', row: 1, col: 2 }, 7, 'no'],
  [true, { area: 'board', row: 1, col: 2 }, 7, 'throw'],
  [true, { area: 'board', row: 1, col: 2 }, 7, 'none'],
  [false, { area: 'board', row: 1, col: 2 }, 7, 'ok'],
  [true, null, 7, 'ok'],
];
const HOLD = [null, {}, { row: 1, col: 2 }, { row: 1.5, col: 2 }, { row: '1', col: 2 }, { row: null, col: 1 }, { row: 1 }, { row: 0, col: 0 }];
const DIRS = ['up', 'DOWN', 'left', 'right', 'UP ', 'x', null, 5, ''];
const RELEASES = [[false, null], [true, { area: 'board', row: 1, col: 2 }], [true, { area: 'outside', clientX: 3, clientY: 4 }]];
const HITS = [
  { destroyed: false, mode: 'prep', camera: 'prep', hasDrag: false, clientX: 10, clientY: 20, hit: { inRoot: true, pieceUid: 8 } },
  { destroyed: true, mode: 'prep', camera: 'prep', hasDrag: false, clientX: 10, clientY: 20, hit: { inRoot: true, pieceUid: 8 } },
  { destroyed: false, mode: 'battle', camera: 'prep', hasDrag: false, clientX: 10, clientY: 20, hit: { inRoot: true, pieceUid: 8 } },
  { destroyed: false, mode: 'prep', camera: 'pen', hasDrag: false, clientX: 10, clientY: 20, hit: { inRoot: true, pieceUid: 8 } },
  { destroyed: false, mode: 'prep', camera: 'prep', hasDrag: true, clientX: 10, clientY: 20, hit: { inRoot: true, pieceUid: 8 } },
  { destroyed: false, mode: 'prep', camera: 'prep', hasDrag: false, clientX: null, clientY: 20, hit: { inRoot: true, pieceUid: 8 } },
  { destroyed: false, mode: 'prep', camera: 'prep', hasDrag: false, clientX: 10, clientY: 20, hit: null },
  { destroyed: false, mode: 'prep', camera: 'prep', hasDrag: false, clientX: 10, clientY: 20, hit: { inRoot: false, pieceUid: 8 } },
  { destroyed: false, mode: 'prep', camera: 'prep', hasDrag: false, clientX: 10, clientY: 20, hit: { inRoot: true, pieceUid: '7' } },
  { destroyed: false, mode: 'prep', camera: 'prep', hasDrag: false, clientX: 10, clientY: 20, hit: { inRoot: true, pieceUid: '7.5' } },
  { destroyed: false, mode: 'prep', camera: 'prep', hasDrag: false, clientX: 10, clientY: 20, hit: { inRoot: true, pieceUid: '' } },
  { destroyed: false, mode: 'prep', camera: 'prep', hasDrag: false, clientX: 10, clientY: 20, hit: { inRoot: true } },
  { destroyed: false, mode: 'prep', camera: 'prep', hasDrag: false, clientX: 10, clientY: 20, hit: { inRoot: true, pieceUid: 'x' } },
];

const canPlaceFor = (kind) => kind === 'ok' ? () => true : kind === 'no' ? () => false
  : kind === 'throw' ? () => { throw new Error('x'); } : null;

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
  targets: TARGETS.map((els) => targetAt(els, 100, 200)),
  drops: DROPS.map(([moved, target, uid, kind]) => dropState(moved, target, uid, canPlaceFor(kind))),
  holds: HOLD.map(holdTarget),
  dirs: DIRS.map(normalizeDir),
  releases: RELEASES.map(([moved, target]) => releaseEvent(moved, target)),
  cancels: [true, false].map(cancelEvent),
  pieces: HITS.map(pieceAt),
};

const checks = [{
  name: 'fallbackdrag',
  spec: { targets: TARGETS, drops: DROPS, holds: HOLD, dirs: DIRS, releases: RELEASES, hits: HITS },
  out: canon(outs),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
