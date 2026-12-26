// tools/dump-ui-facing.mjs
//
// public/js/ui/facing.js + ui/gameLogic/shared.js 的纯逻辑对拍。
// 用法：node tools/dump-ui-facing.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uifacing.dump.json');
const F = await import('../reference/app/public/js/ui/facing.js');
const G = await import('../reference/app/public/js/ui/gameLogic/shared.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()]);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

// ---- 共享上下文 ----
const CHESS = { c1: { sellPrice: 3 }, c2: {}, c3: { sellPrice: 1.5 } };
const ITEM = {
  i1: { itemType: 'MAGIC', rangeGrid: [[0, 0], [0, 1]] },
  i2: { itemType: 'MAGIC', rangeGrid: [[0, 0]] },
  i3: { itemType: 'MAGIC', rangeGrid: [[0, 0], [1, 0]] },
  i4: { itemType: 'EQUIP', rangeGrid: [[0, 0], [0, 1]] },
};
const TOKEN = { t1: { rangeGrid: [[0, 0], [0, 1]] } };
const getChess = (id) => CHESS[id] ?? null;
const getItem = (id) => ITEM[id] ?? null;
const getToken = (id) => TOKEN[id] ?? null;

const E = (area, piece, extra = {}) => ({ area, piece, ...extra });
const ENTRIES = [
  [1, E('board', { kind: 'chess', id: 'c1', uid: 1 })],
  [2, E('hand', { kind: 'chess', id: 'c2', uid: 2, items: [{ uid: 7 }] })],
  [3, E('board', { kind: 'token', id: 't1', uid: 3 }), ],
  [4, E('hand', { kind: 'token', id: 't1', uid: 4, ownerUid: 1 })],
  [5, E('hand', { kind: 'item', id: 'i1', uid: 5 })],
  [6, E('hand', { kind: 'item', id: 'i2', uid: 6 }, { equipped: true })],
  [7, E('hand', { kind: 'item', id: 'i3', uid: 7 })],
  [8, E('board', { kind: 'item', id: 'i4', uid: 8 })],
  [9, E('hand', { kind: 'chess', id: 'c3', uid: 9 })],
];
const mkPieces = () => new Map(ENTRIES.map(([uid, e]) => [uid, e]));
const HAND_BASE = [[0, ENTRIES[1][1]], [1, ENTRIES[4][1]]];
const ctxBase = () => ({
  pieces: mkPieces(), handAt: new Map(HAND_BASE), handSize: 3, getChess, getItem,
});
const mkCtx = (handAt, handSize) => ({
  pieces: mkPieces(), handAt: new Map(handAt), handSize, getChess, getItem,
});
const FULL = [
  [0, ENTRIES[3][1]], [1, ENTRIES[1][1]], [2, ENTRIES[4][1]],
];
const FULL_NO_OWNER = [
  [0, ENTRIES[1][1]], [1, ENTRIES[4][1]], [2, ENTRIES[1][1]],
];
const RETREAT_CTXS = [
  { name: 'base', ctx: ctxBase() },
  { name: 'full-owner', ctx: mkCtx(FULL, 3) },
  { name: 'full-noowner', ctx: mkCtx(FULL_NO_OWNER, 3) },
  { name: 'default-cap', ctx: mkCtx([], null) },
];

// ---- 纯函数 ----
const NORM_CASES = ['up', 'Right', ' left ', 'LEFTDOWN', 'DOWN', -1, 1, 0, null, 'UP'];
const ROT_CASES = [
  [0, 1, 'RIGHT'], [0, 1, 'UP'], [0, 1, 'LEFT'], [0, 1, 'DOWN'], [0, 1, 'bogus'],
  [0, 0, 'UP'], [-2, 0, 'LEFT'], [3, -4, 'DOWN'], [-0, 2, 'RIGHT'],
];
const RANGE_CASES = [
  { grid: [[0, 0], [0, 1], [1, 0]], row: 5, col: 6, dir: 'RIGHT', extend: 0 },
  { grid: [[0, 0], [0, 1], [1, 0]], row: 5, col: 6, dir: 'UP', extend: 0 },
  { grid: [[0, 0], [0, 1], [1, 0]], row: 0, col: 0, dir: 'UP', extend: 0 },
  { grid: [[0, 0], [0, 2], [1, 2]], row: 3, col: 3, dir: 'RIGHT', extend: 2 },
  { grid: [[0, 0], [0, 2], [1, 2]], row: 3, col: 3, dir: 'RIGHT', extend: 1.5 },
  { grid: [[0, 0], [0, 0], ['x', 1], [0], null], row: 2, col: 2, dir: 'LEFT', extend: 1 },
  { grid: null, row: 2, col: 2, dir: 'RIGHT', extend: 0 },
  { grid: [[0, -3]], row: 0, col: 0, dir: 'RIGHT', extend: 1, rows: 4, cols: 4 },
];
const DELTA_CASES = [
  [0, 0, 0], [5, 0, 0], [-5, 0, 0], [2, 2, 0], [1, -2, 0], [1, 3, 0], [5, 0, 6],
];
const BOARDDIR_CASES = [['UP', false], ['RIGHT', true], ['LEFT', true], ['DOWN', true], [null, true], ['x', true], [1, true]];
const KEY_CASES = ['ArrowUp', 'ArrowRight', 'ArrowDown', 'ArrowLeft', 'a', null];
const PIECE_DIRS = [null, {}, { dir: 'up' }, { dir: 'LEFT' }, { dir: 1 }, { dir: -1 }, { dir: 'nope' }];
const PREVIEW_RECS = {
  p1: { rangeGrid: [[0, 0], [0, 1]] },
  p2: { rangeGrid: [[0, 0]], skill: { rangeGrid: [[0, 0], [0, 2]], passiveRange: true } },
  p3: { rangeGrid: [[0, 0]], trait: { bb: { ability_range_forward_extend: 1 } } },
  p4: { rangeGrid: [[0, 0]] },
  p5: { rangeGrid: [] },
};
const PREVIEW_SPEC = [
  { piece: { kind: 'chess', id: 'p1' }, getChess: true },
  { piece: { kind: 'chess', id: 'p2' }, getChess: true },
  { piece: { kind: 'chess', id: 'p3' }, getChess: true },
  { piece: { kind: 'chess', id: 'p4' }, getChess: true, chessRecord: true },
  { piece: { kind: 'chess', id: 'p5' }, getChess: true },
  { piece: { kind: 'chess', id: 'p6' }, getChess: true },
  { piece: { kind: 'chess', id: 'p7' }, getChess: false },
  { piece: { kind: 'token', id: 't1' }, getToken: true },
  { piece: { kind: 'item', id: 'i1' }, getItem: true },
  { piece: { kind: 'item', id: 'i4' }, getItem: true },
  { piece: null, getChess: true },
];
const lookupsOf = (s) => ({
  getChess: s.getChess ? (id) => PREVIEW_RECS[id] ?? null : null,
  getToken: s.getToken ? (id) => TOKEN[id] ?? null : null,
  getItem: s.getItem ? (id) => ITEM[id] ?? null : null,
  chessRecord: s.chessRecord ? () => ({ rangeGrid: [[1, 1]] }) : null,
});
const ART_CASES = [ITEM.i1, ITEM.i2, ITEM.i3, ITEM.i4, null, {}, { rangeGrid: [['x', 1]] }];
const NEEDS_CASES = [
  { uid: 1, target: { area: 'board' }, res: { ok: true, action: 'move' } },
  { uid: 1, target: { area: 'board' }, res: { ok: true, action: 'place' } },
  { uid: 1, target: { area: 'hand' }, res: { ok: true, action: 'move' } },
  { uid: 1, target: { area: 'board' }, res: { ok: false, action: 'move' } },
  { uid: 3, target: { area: 'board' }, res: { ok: true, action: 'swap' } },
  { uid: 3, target: { area: 'board' }, res: { ok: true, action: 'orient' } },
  { uid: 5, target: { area: 'board' }, res: { ok: true, action: 'art' } },
  { uid: 6, target: { area: 'board' }, res: { ok: true, action: 'art' } },
  { uid: 5, target: { area: 'board' }, res: { ok: true, action: 'equip' } },
  { uid: 99, target: { area: 'board' }, res: { ok: true, action: 'move' } },
  { uid: 1, target: null, res: { ok: true, action: 'move' } },
];
const INTENT_CASES = [
  { piece: { kind: 'chess', uid: 9 }, target: { row: 3, col: 4 }, dir: 'up' },
  { piece: { kind: 'token', uid: 3 }, target: { row: 0, col: 0 }, dir: null },
  { piece: { kind: 'item', uid: 5 }, target: { row: 2, col: 7 }, dir: 'LEFT' },
];
const DESTROY_UIDS = [5, 6, 7, 8, 2, 99];
const UNDER_UIDS = [1, 2, 3, 4, 5, 6, 7, 8, 99];
const RETREAT_UIDS = [1, 3];
const SHARED_ISOBJ = [null, {}, [], 'x', 5, true];
const SHARED_INT = [[3, 0], [3.5, 0], ['3', 7], [null, 9], [-2, 0]];
const SHARED_CLAMP = [[5, 0, 3], [-1, 0, 3], [2, 0, 3], [2.5, 0, 3]];
const SHARED_KEYS = [[1, 2], [-1, 0], [3.5, 2]];
const SHARED_PUBS = [
  { players: [{ seat: 2 }, { seat: 0 }, null, { seat: 0 }, 5] },
  { players: 'x' },
  null,
];

const outs = {
  constants: {
    DIRS: F.DIRS, DEFAULT_DIR: F.DEFAULT_DIR, DEAD_ZONE_TILES: F.DEAD_ZONE_TILES,
    DIR_VEC: F.DIR_VEC, DIR_LABEL: F.DIR_LABEL,
  },
  norm: NORM_CASES.map((d) => F.normDir(d)),
  normFallback: ['x', -2, null].map((d) => F.normDir(d, 'DOWN')),
  rot: ROT_CASES.map(([dr, dc, dir]) => F.rotateOffset(dr, dc, dir)),
  range: RANGE_CASES.map((c) => F.rangeTiles(c.grid, c.row, c.col, c.dir, {
    extend: c.extend, ...(c.rows ? { rows: c.rows, cols: c.cols } : {}),
  })),
  delta: DELTA_CASES.map(([dx, dy, dead]) => F.dirFromDelta(dx, dy, dead)),
  boardDir: BOARDDIR_CASES.map(([d, m]) => F.boardDir(d, m)),
  keys: KEY_CASES.map((k) => F.dirFromKey(k)),
  pieceDirs: PIECE_DIRS.map((p) => F.pieceDir(p)),
  preview: PREVIEW_SPEC.map((c) => F.previewGrid(lookupsOf(c), c.piece)),
  art: ART_CASES.map((a) => F.artHasFacing(a)),
  needs: NEEDS_CASES.map((c) => F.needsFacing(ctxBase(), c.uid, c.target, c.res)),
  intent: INTENT_CASES.map((c) => F.facingIntent(c.piece, c.target, c.dir)),
  destroy: DESTROY_UIDS.map((uid) => F.itemDestroyable(ctxBase(), uid)),
  under: UNDER_UIDS.map((uid) => F.underframeActions(ctxBase(), uid)),
  retreat: RETREAT_CTXS.map((c) => RETREAT_UIDS.map((uid) => F.retreatSlot(c.ctx, uid))),
  shared: {
    isObj: SHARED_ISOBJ.map((v) => G.isObj(v)),
    int: SHARED_INT.map(([v, d]) => G.int(v, d)),
    clamp: SHARED_CLAMP.map(([v, lo, hi]) => G.clamp(v, lo, hi)),
    keys: SHARED_KEYS.map(([r, c]) => G.tileKey(r, c)),
    players: SHARED_PUBS.map((pub) => G.sortedPlayers(pub)),
  },
};

const checks = [{
  name: 'uifacing', out: canon(outs),
  spec: {
    entries: ENTRIES,
    handBase: HAND_BASE,
    full: FULL,
    fullNoOwner: FULL_NO_OWNER,
    chess: CHESS, item: ITEM, token: TOKEN,
    norm: NORM_CASES,
    rot: ROT_CASES,
    ranges: RANGE_CASES,
    deltas: DELTA_CASES,
    boardDirs: BOARDDIR_CASES,
    keys: KEY_CASES,
    pieceDirs: PIECE_DIRS,
    previews: PREVIEW_SPEC,
    previewRecs: PREVIEW_RECS,
    arts: ART_CASES,
    needs: NEEDS_CASES,
    intents: INTENT_CASES,
    destroyUids: DESTROY_UIDS,
    underUids: UNDER_UIDS,
    retreatUids: RETREAT_UIDS,
    sharedPlayers: SHARED_PUBS,
    sharedIsObj: SHARED_ISOBJ,
    sharedInt: SHARED_INT,
    sharedClamp: SHARED_CLAMP,
    sharedKeys: SHARED_KEYS,
  },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
