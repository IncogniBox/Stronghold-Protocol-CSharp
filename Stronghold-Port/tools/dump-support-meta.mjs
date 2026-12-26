// tools/dump-support-meta.mjs
//
// content/support/meta.js 的基线：contentInfo 写入（global:contentb_info）、metaBonds 三条来源
// （比赛层覆盖 / 装备授予 / 特质授予）、distinctTiers、frontPiece / behindPiece。
// 用法：node tools/dump-support-meta.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/support-meta.dump.json');

const M = await import('../reference/app/server/sim/content/support/meta.js');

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

const gdBonds = {
  visiShip: { id: 'visiShip' }, deputShip: { id: 'deputShip' }, miraShip: { id: 'miraShip' }, ghostBond: { id: 'ghostBond' },
};
const gdItems = {
  item_a: { id: 'item_a', canGiveBond: true },
  item_b: { id: 'item_b', giveBondId: 'deputShip' },
  item_c: { id: 'item_c', giveBondId: 'miraShip' },
  item_missing: { id: 'item_missing', giveBondId: 'ghostBond' },
};
const chessRecs = {
  chess_a: { bonds: ['visiShip'], trait: { grantsBonds: ['miraShip', 'ghostBond'] } },
  chess_b: { bonds: ['visiShip'] },
};
const board = [
  { kind: 'chess', id: 'chess_a', uid: 1, row: 10, col: 5, dir: 'RIGHT', tier: 3 },
  { kind: 'chess', id: 'chess_b', uid: 2, row: 10, col: 6, dir: 'RIGHT', tier: 4 },
  { kind: 'chess', id: 'chess_a', uid: 3, row: 9, col: 5, dir: 'DOWN' },
  { kind: 'item', id: 'item_a' },
];
const makeCtx = (over = {}) => ({
  round: 7,
  hand: () => [{ kind: 'chess' }, null, { kind: 'item' }, { kind: 'chess' }],
  roundStats: () => ({ refreshes: 2.7, buys: 3, sells: 1, spent: -4.9, gainedChess: 2.5, arts: 4294967299 }),
  teammates: () => [{ playerId: 'p2', bandId: () => 'band_x' }, { playerId: 'p3', bandId: () => null }],
  bandId: () => 'band_y',
  shopLevel: () => 6,
  funds: () => 12,
  teamMedicGranted: () => true,
  board: () => board,
  piece: (uid) => board.find((p) => p.uid === uid) ?? null,
  chessRecord: (id) => chessRecs[id] ?? null,
  gd: {
    bond: (id) => gdBonds[id] ?? null,
    item: (id) => gdItems[id] ?? null,
    tierOf: (id) => (id === 'chess_b' ? 5 : 2),
  },
  ...over,
});

// ---- 登记：contentInfo ----
{
  const registry = { global: (id, h) => { registry[id] = h; } };
  M.registerSupportMeta(registry);
  const ev = { kind: 'normal', input: {} };
  registry.contentb_info.onBattleStart(makeCtx(), ev);
  add('sm.register', ev.input.contentInfo, {});
}

// ---- metaBonds ----
{
  const ctx = makeCtx();
  const liveCtx = makeCtx({ pieceBonds: (uid) => (uid === 9 ? ['liveBond'] : null) });
  add('sm.bonds', {
    live: M.metaBonds(liveCtx, { kind: 'chess', uid: 9, id: 'chess_a' }),
    morphTrait: M.metaBonds(ctx, { kind: 'chess', id: 'chess_a', items: [{ id: 'item_a' }, { id: 'item_b' }] }),
    oneItem: M.metaBonds(ctx, { kind: 'chess', id: 'chess_b', items: [{ id: 'item_b' }] }),
    missingBond: M.metaBonds(ctx, { kind: 'chess', id: 'chess_b', items: [{ id: 'item_a' }, { id: 'item_missing' }] }),
    freshPiece: M.metaBonds(ctx, { kind: 'chess', uid: 2, id: 'stale', items: [] }),
    notChess: M.metaBonds(ctx, { kind: 'item', id: 'item_a' }),
  }, {});
}

// ---- distinctTiers / frontPiece / behindPiece ----
{
  const ctx = makeCtx();
  add('sm.tiers', {
    all: [...M.distinctTiers(ctx)],
    pred: [...M.distinctTiers(ctx, (p) => p.id === 'chess_a')],
    front: M.frontPiece(ctx, board[0]),
    behind: M.behindPiece(ctx, board[0]),
    frontDown: M.frontPiece(ctx, board[2]),
    noInts: M.frontPiece(ctx, { kind: 'chess', row: 1.5, col: 2 }),
  }, {});
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
