// tools/dump-render-drag.mjs
//
// public/js/render/drag.js 的逐位基线：整备区 / 临时区 / 战场槽位几何、落点解析、合法性判定、
// 拖拽状态机事件。C# 用同一份 spec 复算，事件序列与载荷必须逐字段一致。
// 用法：node tools/dump-render-drag.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/drag.dump.json');

const origError = console.error;
console.error = () => {};
const D = await import('../reference/app/public/js/render/drag.js');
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
  const keys = Object.keys(v).filter((k) => k !== 'raw').sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

// ---- geo（0.4 GEO 形状：单行整备区） ----
const GEO_OFFICIAL = {
  HAND_ROW: 7, HAND_SIZE: 10,
  TEMP_ROW: 8, TEMP_C0: 4, TEMP_SIZE: 5,
  FIELD: { r0: 9, r1: 12, c0: 2, c1: 10 },
};
const GEO_WIDE = {
  HAND_ROW: 6, HAND_SIZE: 8,
  TEMP_ROW: 5, TEMP_C0: 2, TEMP_SIZE: 3,
  FIELD: { r0: 9, r1: 12, c0: 0, c1: 19 },
};
const geos = { official: GEO_OFFICIAL, wide: GEO_WIDE };

// ---- 槽位几何函数 ----
const slotCalls = [];
for (const g of ['official', 'wide']) {
  for (const tile of [
    { row: 7, col: 0 }, { row: 7, col: 9 }, { row: 7, col: 10 },
    { row: 6, col: 0 }, { row: 6, col: 7 }, { row: 6, col: 8 },
    { row: 8, col: 4 }, { row: 8, col: 8 }, { row: 8, col: 9 },
    { row: 5, col: 2 }, { row: 5, col: 4 }, { row: 5, col: 5 },
    { row: 9, col: 2 }, { row: 12, col: 10 }, { row: 13, col: 5 },
    { row: 9, col: 0 }, { row: 12, col: 19 }, { row: 0, col: 0 },
    {}, { row: 10.5, col: 4 },
  ]) slotCalls.push({ fn: 'tileSlot', geo: g, tile });
}
for (const piece of [
  { area: 'hand', idx: 0, uid: 1 },
  { area: 'hand', idx: 9, uid: 2 },
  { area: 'hand', idx: -1, uid: 6 },
  { area: 'temp', idx: 2, uid: 3 },
  { area: 'temp', idx: 6, uid: 7 },
  { area: 'board', row: 10, col: 4, uid: 4 },
  { row: 11, col: 7, uid: 5 },
  {},
]) {
  slotCalls.push({ fn: 'pieceTile', piece });
  slotCalls.push({ fn: 'pieceSlot', piece });
}
for (const [a, b] of [
  [{ area: 'board', row: 10, col: 4 }, { area: 'board', row: 10, col: 4 }],
  [{ area: 'board', row: 10, col: 4 }, { area: 'board', row: 10, col: 5 }],
  [{ area: 'hand', idx: 3 }, { area: 'hand', idx: 3 }],
  [{ area: 'hand', idx: 3 }, { area: 'hand', idx: 4 }],
  [{ area: 'hand', idx: 3 }, { area: 'temp', idx: 3 }],
  [null, { area: 'hand', idx: 0 }],
]) slotCalls.push({ fn: 'sameSlot', a, b });

add('drag.calls', slotCalls.map((c) => {
  if (c.fn === 'pieceTile') return D.pieceTile(c.piece);
  if (c.fn === 'pieceSlot') return D.pieceSlot(c.piece);
  if (c.fn === 'tileSlot') return D.tileSlot(c.tile, geos[c.geo]);
  if (c.fn === 'sameSlot') return D.sameSlot(c.a, c.b);
  return null;
}), { geos, slotCalls });

// ---- dragStandTile ----
const standMoves = [
  { legal: true, target: { area: 'board', row: 10, col: 4 } },
  { legal: true, target: { area: 'hand', idx: 3 } },
  { legal: true, target: { area: 'hand', idx: 99 } },
  { legal: true, target: { area: 'temp', idx: 1 } },
  { legal: false, target: { area: 'board', row: 10, col: 4 } },
  { legal: true, target: null },
  null,
];
add('drag.stand', standMoves.map((m) => D.dragStandTile(m, GEO_WIDE)), { standMoves, geo: 'wide', geos });

// ---- resolveDrop ----
const legalList = ['board:10,4', 'board:11,5', 'hand:3', 'temp:1'];
const canPlaceFrom = (legal) => (piece, row, col, target) =>
  legal.includes(target.area === 'board' ? `board:${row},${col}` : `${target.area}:${target.idx}`);
const dropCases = [
  { piece: { area: 'hand', idx: 3, uid: 1 }, from: { area: 'hand', idx: 3 }, tile: { row: 10, col: 4 }, overCanvas: true, clientX: 100, clientY: 200 },
  { piece: { area: 'hand', idx: 3, uid: 1 }, from: { area: 'hand', idx: 3 }, tile: { row: 7, col: 3 }, overCanvas: true, clientX: 100, clientY: 200 },
  { piece: { area: 'board', row: 10, col: 4, uid: 2 }, from: { area: 'board', row: 10, col: 4 }, tile: { row: 10, col: 4 }, overCanvas: true, clientX: 100, clientY: 200 },
  { piece: { area: 'board', row: 10, col: 4, uid: 2 }, from: { area: 'board', row: 10, col: 4 }, tile: { row: 0, col: 0 }, overCanvas: true, clientX: 100, clientY: 200 },
  { piece: { area: 'hand', idx: 3, uid: 1 }, from: { area: 'hand', idx: 3 }, tile: { row: 10, col: 4 }, overCanvas: false, clientX: 33, clientY: 44 },
  { piece: { area: 'hand', idx: 3, uid: 1 }, from: { area: 'hand', idx: 3 }, tile: null, overCanvas: true, clientX: 33, clientY: 44 },
  { piece: { area: 'temp', idx: 1, uid: 7 }, from: { area: 'temp', idx: 1 }, tile: { row: 8, col: 5 }, overCanvas: true, clientX: 1, clientY: 2 },
  { piece: { area: 'temp', idx: 2, uid: 8 }, from: { area: 'temp', idx: 2 }, tile: { row: 8, col: 6 }, overCanvas: true, clientX: 1, clientY: 2 },
  { piece: { area: 'hand', idx: 2, uid: 9 }, from: { area: 'hand', idx: 2 }, tile: { row: 8, col: 7 }, overCanvas: true, clientX: 1, clientY: 2 },
];
add('drag.drop', dropCases.map((c) =>
  D.resolveDrop({ ...c, canPlace: canPlaceFrom(legalList), geo: GEO_OFFICIAL })), { dropCases, legalList, geo: 'official', geos });

// ---- isLegal ----
const legalCases = [
  { mode: 'none', slot: { area: 'board', row: 10, col: 4 } },
  { mode: 'list', slot: { area: 'board', row: 10, col: 4 } },
  { mode: 'list', slot: { area: 'board', row: 0, col: 0 } },
  { mode: 'list', slot: { area: 'hand', idx: 3 } },
  { mode: 'list', slot: { area: 'hand', idx: 99 } },
  { mode: 'list', slot: { area: 'temp', idx: 1 } },
  { mode: 'list', slot: { area: 'temp', idx: 99 } },
  { mode: 'none', slot: { area: 'temp', idx: 1 } },
  { mode: 'none', slot: { area: 'outside', clientX: 1, clientY: 2 } },
  { mode: 'throw', slot: { area: 'board', row: 10, col: 4 } },
  { mode: 'throw', slot: { area: 'temp', idx: 1 } },
  { mode: 'none', slot: null },
];
add('drag.legal', legalCases.map((c) => {
  const canPlace = c.mode === 'none' ? null
    : c.mode === 'throw' ? () => { throw new Error('boom'); }
      : canPlaceFrom(legalList);
  return D.isLegal(canPlace, { area: 'hand', idx: 3, uid: 1 }, c.slot);
}), { legalCases, legalList });

// ---- 状态机：脚本化指针事件 ----
const pieces = [
  { x: 100, y: 100, piece: { uid: 11, area: 'board', row: 10, col: 4, kind: 'chess' } },
  { x: 200, y: 100, piece: { uid: 12, area: 'hand', idx: 3, kind: 'chess' } },
  { x: 300, y: 100, piece: { uid: 13, area: 'board', row: 11, col: 6, kind: 'chess', draggable: false } },
];
const tiles = [
  { x: 100, y: 100, tile: { row: 10, col: 4 } },
  { x: 140, y: 100, tile: { row: 10, col: 5 } },
  { x: 200, y: 100, tile: { row: 7, col: 3 } },
  { x: 240, y: 100, tile: { row: 7, col: 4 } },
  { x: 300, y: 100, tile: { row: 11, col: 6 } },
  { x: 340, y: 100, tile: { row: 0, col: 0 } },
];
const overCanvasCases = [{ clientX: 999, clientY: 999, inside: false }];

function runScript(script) {
  const log = [];
  const timers = [];
  const hooks = {
    hitPiece: (x, y) => pieces.find((p) => p.x === x && p.y === y)?.piece || null,
    pickTile: (x, y) => tiles.find((t) => t.x === x && t.y === y)?.tile || null,
    isOverCanvas: (cx, cy) => overCanvasCases.find((o) => o.clientX === cx && o.clientY === cy)?.inside ?? true,
    canPlace: canPlaceFrom(legalList),
    emit: (name, payload) => log.push([name, payload ?? null]),
    setTimeout: (fn) => { timers.push(fn); return timers.length; },
    clearTimeout: (id) => { timers[id - 1] = null; },
  };
  const c = D.createDragController(hooks);
  for (const ev of script) {
    if (ev.op === 'down') c.pointerDown(ev);
    else if (ev.op === 'move') c.pointerMove(ev);
    else if (ev.op === 'up') c.pointerUp(ev);
    else if (ev.op === 'cancel') c.pointerCancel(ev);
    else if (ev.op === 'leave') c.pointerLeave(ev);
    else if (ev.op === 'refresh') c.refresh();
    else if (ev.op === 'setEditable') c.setEditable(ev.value);
    else if (ev.op === 'reset') c.reset();
    else if (ev.op === 'timer') { const t = timers.shift(); if (t) t(); }
  }
  return { log, editable: c.editable, dragging: c.dragging, hoverUid: c.hoverUid };
}

const scripts = {
  hover: [
    { op: 'move', pointerId: 1, x: 100, y: 100, clientX: 10, clientY: 20 },
    { op: 'move', pointerId: 1, x: 140, y: 100, clientX: 11, clientY: 21 },
    { op: 'move', pointerId: 1, x: 200, y: 100, clientX: 12, clientY: 22 },
    { op: 'leave', pointerId: 1 },
  ],
  click: [
    { op: 'down', pointerId: 1, button: 0, x: 100, y: 100, clientX: 10, clientY: 20 },
    { op: 'up', pointerId: 1, button: 0, x: 100, y: 100, clientX: 10, clientY: 20 },
  ],
  rightClick: [
    { op: 'down', pointerId: 1, button: 2, x: 100, y: 100, clientX: 10, clientY: 20 },
  ],
  dragDrop: [
    { op: 'setEditable', value: true },
    { op: 'down', pointerId: 1, button: 0, x: 100, y: 100, clientX: 10, clientY: 20 },
    { op: 'move', pointerId: 1, x: 140, y: 100, clientX: 11, clientY: 21 },
    { op: 'up', pointerId: 1, x: 140, y: 100, clientX: 11, clientY: 21 },
  ],
  dragSame: [
    { op: 'setEditable', value: true },
    { op: 'down', pointerId: 1, button: 0, x: 200, y: 100, clientX: 10, clientY: 20 },
    { op: 'move', pointerId: 1, x: 240, y: 100, clientX: 11, clientY: 21 },
    { op: 'up', pointerId: 1, x: 200, y: 100, clientX: 10, clientY: 20 },
  ],
  dragIllegal: [
    { op: 'setEditable', value: true },
    { op: 'down', pointerId: 1, button: 0, x: 100, y: 100, clientX: 10, clientY: 20 },
    { op: 'move', pointerId: 1, x: 340, y: 100, clientX: 11, clientY: 21 },
    { op: 'up', pointerId: 1, x: 340, y: 100, clientX: 11, clientY: 21 },
  ],
  dragOutside: [
    { op: 'setEditable', value: true },
    { op: 'down', pointerId: 1, button: 0, x: 100, y: 100, clientX: 10, clientY: 20 },
    { op: 'move', pointerId: 1, x: 140, y: 100, clientX: 999, clientY: 999 },
    { op: 'up', pointerId: 1, x: 140, y: 100, clientX: 999, clientY: 999 },
  ],
  dragNotEditable: [
    { op: 'down', pointerId: 1, button: 0, x: 100, y: 100, clientX: 10, clientY: 20 },
    { op: 'move', pointerId: 1, x: 140, y: 100, clientX: 11, clientY: 21 },
    { op: 'up', pointerId: 1, x: 140, y: 100, clientX: 11, clientY: 21 },
  ],
  dragNotDraggable: [
    { op: 'setEditable', value: true },
    { op: 'down', pointerId: 1, button: 0, x: 300, y: 100, clientX: 10, clientY: 20 },
    { op: 'move', pointerId: 1, x: 340, y: 100, clientX: 11, clientY: 21 },
    { op: 'up', pointerId: 1, x: 340, y: 100, clientX: 11, clientY: 21 },
  ],
  abortOnEdit: [
    { op: 'setEditable', value: true },
    { op: 'down', pointerId: 1, button: 0, x: 100, y: 100, clientX: 10, clientY: 20 },
    { op: 'move', pointerId: 1, x: 140, y: 100, clientX: 11, clientY: 21 },
    { op: 'setEditable', value: false },
  ],
  refresh: [
    { op: 'setEditable', value: true },
    { op: 'down', pointerId: 1, button: 0, x: 100, y: 100, clientX: 10, clientY: 20 },
    { op: 'move', pointerId: 1, x: 140, y: 100, clientX: 11, clientY: 21 },
    { op: 'refresh' },
    { op: 'refresh' },
    { op: 'cancel', pointerId: 1 },
  ],
  touchLongPress: [
    { op: 'setEditable', value: true },
    { op: 'down', pointerId: 1, pointerType: 'touch', button: 0, x: 100, y: 100, clientX: 10, clientY: 20 },
    { op: 'timer' },
    { op: 'up', pointerId: 1, pointerType: 'touch', button: 0, x: 100, y: 100, clientX: 10, clientY: 20 },
  ],
  reset: [
    { op: 'setEditable', value: true },
    { op: 'down', pointerId: 1, button: 0, x: 100, y: 100, clientX: 10, clientY: 20 },
    { op: 'move', pointerId: 1, x: 140, y: 100, clientX: 11, clientY: 21 },
    { op: 'reset' },
  ],
};

add('drag.controller', Object.fromEntries(
  Object.entries(scripts).map(([name, script]) => [name, runScript(script)])),
{ pieces, tiles, overCanvasCases, legalList, scripts });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
