// tools/dump-fieldrange.mjs
//
// public/js/screens/game/range.js 的 `inspectRange` 对拍：详情卡在场上画攻击范围时的**只读取值**。
// 这个模块只 import 纯助手（gameLogic 汇总桶 / loadout / facing / loadoutRecord），可以直接跑。
// 用法：node tools/dump-fieldrange.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { inspectRange } from '../reference/app/public/js/screens/game/range.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'fieldrange.dump.json');

const CHESS = {
  c1: { chessId: 'c1', name: 'A', rangeGrid: [[0, 1], [1, 1]] },
  c2: { chessId: 'c2', name: 'B', rangeGrid: [[0, 2]] },
};

const UNIT = (extra = {}) => ({
  kind: 'op', side: 'ally', deployed: true, alive: true, x: 3, y: 4, dir: 'UP', facing: 1, ...extra,
});

const BASE = () => ({
  target: null,
  detail: { type: 'chess', chess: CHESS.c1, ownerId: 'p1' },
  showPrep: false,
  pieces: {},
  field: {},
  snapshot: null,
  live: {},
  loadout: null,
  chessMap: CHESS,
  backups: {},
});

const CASES = [
  { name: 'detail-missing', over: { detail: null } },
  { name: 'detail-other', over: { detail: { type: 'item' } } },
  { name: 'piece-prep', over: {
    target: { kind: 'piece', uid: 'p1' }, showPrep: true,
    pieces: { p1: { area: 'board', row: 3, col: 4, piece: { dir: 'down' } } },
  } },
  { name: 'piece-no-prep', over: {
    target: { kind: 'piece', uid: 'p1' }, showPrep: false,
    pieces: { p1: { area: 'board', row: 3, col: 4, piece: { dir: 'down' } } },
  } },
  { name: 'piece-bench', over: {
    target: { kind: 'piece', uid: 'p1' }, showPrep: true,
    pieces: { p1: { area: 'bench', row: 3, col: 4, piece: { dir: 'down' } } },
  } },
  { name: 'piece-missing', over: { target: { kind: 'piece', uid: 'pX' }, showPrep: true } },
  { name: 'unit-no-snapshot', over: { target: { kind: 'unit', unit: UNIT() } } },
  { name: 'unit-snapshot', over: { target: { kind: 'unit', unit: UNIT() }, snapshot: [0, 5, 6, 10] } },
  { name: 'unit-prep-field', over: { target: { kind: 'unit', unit: UNIT() }, field: { prep: true } } },
  { name: 'unit-zero-count', over: { target: { kind: 'unit', unit: UNIT() }, snapshot: [0, 5, 6, 0] } },
  { name: 'unit-round', over: { target: { kind: 'unit', unit: UNIT() }, snapshot: [0, 2.5, -1.5, 10] } },
  { name: 'unit-nan', over: { target: { kind: 'unit', unit: UNIT({ x: undefined, y: undefined }) } } },
  { name: 'unit-enemy', over: { target: { kind: 'unit', unit: UNIT({ side: 'enemy' }) } } },
  { name: 'unit-device', over: { target: { kind: 'unit', unit: UNIT({ kind: 'device' }) } } },
  { name: 'unit-bench-area', over: { target: { kind: 'unit', unit: UNIT({ area: 'bench' }) } } },
  { name: 'unit-prep-token', over: {
    target: { kind: 'unit', prepMapChar: true, unit: UNIT({ kind: 'token' }) },
    showPrep: true,
    detail: { type: 'token', token: { tokenId: 't1', kind: 'mapChar', rangeGrid: [[0, 1]] }, ownerId: 'p1' },
  } },
  { name: 'unit-prep-notmap', over: {
    target: { kind: 'unit', prepMapChar: true, unit: UNIT({ kind: 'token' }) },
    showPrep: true,
    detail: { type: 'token', token: { tokenId: 't1', kind: 'summon', rangeGrid: [[0, 1]] }, ownerId: 'p1' },
  } },
  { name: 'dir-live', over: { target: { kind: 'unit', unit: UNIT() }, snapshot: [0, 5, 6, 10], live: { dir: 'up' } } },
  { name: 'dir-unit', over: { target: { kind: 'unit', unit: UNIT({ dir: 'down' }) }, snapshot: [0, 5, 6, 10], live: { dir: 'nope' } } },
  { name: 'dir-facing-left', over: { target: { kind: 'unit', unit: UNIT({ dir: undefined, facing: -1 }) }, snapshot: [0, 5, 6, 10] } },
  { name: 'dir-facing-right', over: { target: { kind: 'unit', unit: UNIT({ dir: undefined, facing: undefined }) }, snapshot: [0, 5, 6, 10] } },
  { name: 'token-variant', over: {
    target: { kind: 'unit', unit: UNIT() }, snapshot: [0, 5, 6, 10],
    detail: { type: 'token', token: { tokenId: 't1', rangeGrid: [[0, 1]], variants: { p1: { rangeGrid: [[1, 0]] } } }, ownerId: 'p1' },
  } },
  { name: 'standin', over: {
    target: { kind: 'unit', unit: UNIT() }, snapshot: [0, 5, 6, 10],
    detail: { type: 'chess', standIn: { standInFor: 'c1', rangeGrid: [[0, 3]] } },
  } },
  { name: 'live-range', over: { target: { kind: 'unit', unit: UNIT() }, snapshot: [0, 5, 6, 10], live: { range: [[9, 9], [8, 8]] } } },
  { name: 'empty-grid', over: {
    target: { kind: 'unit', unit: UNIT() }, snapshot: [0, 5, 6, 10],
    detail: { type: 'chess', chess: { chessId: 'c2', rangeGrid: [] } },
  } },
  { name: 'record-null', over: { target: { kind: 'unit', unit: UNIT() }, snapshot: [0, 5, 6, 10], detail: { type: 'chess' } } },
  { name: 'diy-loadout', over: {
    target: { kind: 'unit', unit: UNIT() }, snapshot: [0, 5, 6, 10],
    detail: { type: 'chess', chess: CHESS.c1, diy: true }, loadout: { c1: { skill: 1 } },
  } },
];

const FULL = CASES.map((c) => ({ name: c.name, ...BASE(), ...c.over }));

const build = (c) => {
  const pieces = new Map(Object.entries(c.pieces));
  return {
    target: c.target,
    detail: c.detail,
    pieces,
    showPrep: c.showPrep,
    field: c.field,
    snapshot: c.snapshot,
    live: c.live,
    loadout: c.loadout,
    getChess: (id) => c.chessMap[id] ?? null,
    backups: c.backups,
  };
};

const out = FULL.map((c) => ({ name: c.name, got: inspectRange(build(c)) }));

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

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [{
    name: 'fieldrange',
    spec: { chess: CHESS, cases: FULL },
    out: canon({ cases: out }),
  }],
}, null, 1));
console.log('wrote', OUT);
