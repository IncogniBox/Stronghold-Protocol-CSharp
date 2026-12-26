// tools/dump-ui-placement.mjs
//
// public/js/ui/gameLogic/placement.js 的纯逻辑对拍（部署地图 / 上下文 / canPlace / 装备替换合成 / 意图与提示）。
// 0.4：GEO.FIELD 固定、无 tempAt、装备区由 config.version.rules.equipHand 开启。
// 用法：node tools/dump-ui-placement.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uiplacement.dump.json');
const P = await import('../reference/app/public/js/ui/gameLogic/placement.js');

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
const sorted = (set) => [...set].sort();

// ---- 合成关卡（19×21）----
const W = 21, H = 19;
const g = Array.from({ length: H }, () => Array.from({ length: W }, () => '#'));
const put = (r, c, ch) => { g[r][c] = ch; };
for (let r = 9; r <= 12; r++) for (let c = 2; c <= 10; c++) put(r, c, 'r');
put(10, 5, 'h'); put(11, 5, 'f'); put(12, 5, 'm');
const rows = g.map((row) => row.join(''));
const LEGEND = {
  r: { height: 'LOW', buildable: 'ALL' },
  h: { height: 'HIGH', buildable: 'RANGED' },
  f: { height: 'LOW', buildable: 'MELEE' },
  m: { height: 'LOW', buildable: 'RANGED' },
};
const DEVICES = [
  { role: 'crate', pos: [9, 2], alias: 'cA', active: true },
  { role: 'platform', pos: [9, 3] },
  { role: 'waterPlatform', pos: [9, 4], active: true },
  { role: 'mound', pos: [10, 2], active: true },
  { role: 'blower', pos: [10, 3], active: false },
  { role: 'crate', pos: [10, 4], alias: 'cB', hidden: true },
];
const STAGE = { rows, tiles: LEGEND, devices: DEVICES };
const STAGE_DT = { rows, tiles: LEGEND, deployTiles: { normal: { melee: [[9, 2], [9, 3]], rangedOnly: [[10, 2]] } } };
const OV = { deviceOverrides: { cA: false, cB: true }, tileOverrides: { '9,5': 'none', '11,2': 'ranged', '12,3': 'melee' } };

// ---- 数据 ----
const CHESS = {
  c1: { chessId: 'c1', baseId: 'c1', position: 'MELEE' },
  c2: { chessId: 'c2', baseId: 'c2', position: 'RANGED' },
  c3: { chessId: 'c3', baseId: 'c3', position: 'MELEE', placeOnRanged: true },
};
const TOK = {
  t1: { position: 'MELEE' },
  tr: { position: 'RANGED', ownerRange: true },
  to: { position: 'RANGED', ownerRangeOutside: true },
  th: { position: 'RANGED', rangedTilesOnly: true },
};
const ITEM = {
  e1: { itemType: 'EQUIP' },
  m1: { itemType: 'MAGIC' },
  e2: { itemType: 'EQUIP', mergeable: true, upgradeNum: 2, upgradeChessId: 'e2g' },
  e2g: { itemType: 'EQUIP', isGolden: true },
  e3: { itemType: 'EQUIP', params: { slot_cap: 2 } },
  p1: { itemType: 'EQUIP', kind: 'consume_on_equip_1', buffs: [{ key: 'use_equip_upgrade_char' }] },
  mm: { itemType: 'EQUIP', canGiveBond: true },
};
const getChess = (id) => CHESS[id] ?? null;
const getToken = (id) => TOK[id] ?? null;
const getItem = (id) => ITEM[id] ?? null;

const mk = (uid, kind, id, extra = {}) => ({ uid, kind, id, ...extra });
const PRIV = {
  board: [
    mk(1, 'chess', 'c1', { row: 9, col: 2, dir: 'RIGHT' }),
    mk(2, 'chess', 'c2', { row: 9, col: 3 }),
    mk(3, 'token', 'tr', { ownerUid: 1, row: 9, col: 4 }),
    mk(9, 'item', 'e2', { row: 10, col: 2 }),
  ],
  hand: [
    mk(4, 'chess', 'c3'), mk(5, 'item', 'e1'), mk(6, 'token', 'tr', { ownerUid: 1 }),
    mk(8, 'item', 'e2'), mk(10, 'item', 'm1'), mk(11, 'item', 'p1'), mk(12, 'item', 'e3'),
  ],
  temp: [mk(7, 'item', 'e1')],
  deployCap: 3, deployCount: 2,
};
const PRIV_FULL = {
  board: [mk(1, 'chess', 'c1', { row: 9, col: 6 }), mk(2, 'chess', 'c2', { row: 9, col: 7 })],
  hand: [mk(4, 'chess', 'c3'), mk(6, 'token', 'tr', { ownerUid: 1 }), mk(5, 'item', 'e1')],
  temp: [],
  deployCap: 2, deployCount: 2,
};
const PRIV_OV = {
  board: [], hand: [mk(4, 'chess', 'c3'), mk(14, 'item', 'mm'), mk(5, 'item', 'e1')], temp: [],
  deviceOverrides: { cA: false }, tileOverrides: { '9,5': 'none', '11,2': 'ranged', 'x': 'melee' },
};
const PRIV_CHEST = {
  board: [mk(1, 'chess', 'c1', { row: 9, col: 2 })], hand: [], temp: [],
  prepMapChars: [
    { defId: 'enemy_9038_achest', y: 9, x: 6 },
    { defId: 'other', y: 9, x: 7 },
    { defId: 'enemy_9038_achest', y: 9.5, x: 8 },
  ],
};

const CFG_EQUIP3 = { economy: { equipPerChess: 3 } };
const CFG_HAND = { version: { rules: { equipHand: true } } };

const layoutOpts = { getChess, getToken, getItem };
const ctxOf = (priv, stage = STAGE, field = 'normal', extra = {}) =>
  P.placementContext({ priv, stage, editable: true, field, ...layoutOpts, ...extra });

// ---- 部署地图 / 集合 / 覆盖 ----
const DMAP_CASES = [
  { stage: STAGE, o: {} },
  { stage: STAGE, o: { ...OV } },
  { stage: STAGE, o: { field: 'bossL' } },
  { stage: STAGE, o: { field: 'bossR' } },
  { stage: null, o: {} },
];
const DMAP_OUT = DMAP_CASES.map((c) => [...P.deployMap(c.stage, c.o).entries()]);

const DSETS_CASES = [
  { stage: STAGE, field: 'normal', o: null },
  { stage: STAGE, field: 'normal', o: OV },
  { stage: STAGE, field: 'bossL', o: {} },
  { stage: STAGE_DT, field: 'normal', o: {} },
];
const DSETS_OUT = DSETS_CASES.map((c) => {
  const d = P.deploySets(c.stage, c.field, c.o ?? {});
  return { melee: sorted(d.melee), ranged: sorted(d.ranged) };
});

const EFF_OUT = [
  { stage: STAGE, o: {} },
  { stage: STAGE, o: OV },
].map((c) => {
  const s = P.effectiveStage(c.stage, c.o);
  return { same: s === c.stage, devices: s?.devices ?? null, deployTiles: s?.deployTiles ?? null };
});

const SO_CASES = [
  { priv: PRIV, getEffect: null },
  { priv: PRIV_OV, getEffect: null },
  { priv: { effects: [{ id: 'choice:effA#2' }, { id: 'builtin' }, { id: 'effB#1' }] }, getEffect: (id) => (id === 'effA' ? { buffs: [{ key: 'auto_chess_change_map', bb: { 'trap_x#1': 0, 'trap_y#2': 1 } }] } : id === 'effB' ? { buffs: [{ key: 'other', bb: { 'a#1': 1 } }] } : null) },
];
const SO_OUT = SO_CASES.map((c) => {
  const o = P.stageOverrides(c.priv, c.getEffect ?? (() => null));
  return { deviceOverrides: o.deviceOverrides, tileOverrides: o.tileOverrides };
});

const CTXS = [
  { priv: PRIV, field: 'normal', editable: true },
  { priv: PRIV_FULL, field: 'normal', editable: true },
  { priv: PRIV_OV, field: 'normal', editable: true },
  { priv: PRIV, field: 'bossL', editable: true },
  { priv: PRIV, field: 'normal', editable: false },
  { priv: PRIV_CHEST, field: 'normal', editable: true },
  { priv: PRIV, field: 'normal', editable: true, config: CFG_HAND },
  { priv: PRIV, field: 'normal', editable: true, config: CFG_EQUIP3 },
  { priv: PRIV, field: 'normal', editable: true, morphMode: 'plus' },
  { priv: PRIV_OV, field: 'normal', editable: true, morphMode: 'plus', config: CFG_HAND },
];
const CTX_OUT = CTXS.map((c) => {
  const ctx = ctxOf(c.priv, STAGE, c.field, c);
  const pieces = [...ctx.pieces.entries()].sort((a, b) => a[0] - b[0]).map(([uid, e]) => ({
    uid, area: e.area, row: e.row ?? null, col: e.col ?? null, idx: e.idx ?? null,
  }));
  return {
    pieces,
    boardAt: [...ctx.boardAt.keys()].sort(),
    handAt: [...ctx.handAt.keys()].sort(),
    melee: sorted(ctx.deploy.melee), ranged: sorted(ctx.deploy.ranged),
    cap: ctx.cap, count: ctx.count, field: ctx.field, editable: ctx.editable,
    equipHand: ctx.equipHand, equipPerChess: ctx.equipPerChess ?? null, morphMode: ctx.morphMode,
    chest: sorted(ctx.chestTiles),
  };
});

// ---- 位置 / 格子 ----
const PIECE_CASES = [
  { uid: 1 }, { uid: 2 }, { uid: 3 }, { uid: 4 }, { uid: 5 }, { uid: 99 },
  { piece: { kind: 'token', id: 'th' } }, { piece: { kind: 'token', id: 'to' } },
  { piece: { kind: 'token', id: 'token_10032_jesca2_jckshd' } },
];
const PIECE_OUT = PIECE_CASES.map((c) => {
  const ctx = ctxOf(PRIV);
  const piece = c.piece ?? ctx.pieces.get(c.uid)?.piece;
  return P.piecePosition(ctx, piece);
});

const TILE_CASES = [
  { uid: 4, r: 9, c: 5 }, { uid: 4, r: 10, c: 5 }, { uid: 2, r: 10, c: 5 }, { uid: 2, r: 9, c: 6 },
  { uid: 2, r: 8, c: 2 }, { uid: 3, r: 11, c: 6 },
];
const TILE_OUT = TILE_CASES.map((c) => P.tileAllows(ctxOf(PRIV), P.indexPieces(PRIV).get(c.uid).piece, c.r, c.c));

const SR_CASES = [
  { uid: 3, owner: null },
  { uid: 6, owner: null },
  { uid: 10, owner: null },
  { piece: { kind: 'token', id: 'to', ownerUid: 1 }, owner: null },
  { piece: { kind: 'token', id: 'token_10032_jesca2_jckshd', ownerUid: 1 }, owner: null },
  { piece: { kind: 'token', id: 't1', ownerUid: 1 }, owner: null },
];
const SR_OUT = SR_CASES.map((c) => {
  const ctx = ctxOf(PRIV);
  const piece = c.piece ?? ctx.pieces.get(c.uid)?.piece;
  const owner = c.owner ? { row: c.owner[0], col: c.owner[1], piece: ctx.boardAt.get(`${c.owner[0]},${c.owner[1]}`)?.piece } : null;
  const r = P.summonRange(ctx, piece, owner);
  const e = P.summonExcluded(ctx, piece, owner);
  return { range: r ? sorted(r) : null, excluded: e ? sorted(e) : null };
});

// ---- canPlace ----
const CAN_CASES = [
  { ctx: 0, uid: 4, target: { area: 'hand', idx: 0 } },
  { ctx: 0, uid: 4, target: { area: 'hand', idx: 1 } },
  { ctx: 0, uid: 4, target: { area: 'hand', idx: 99 } },
  { ctx: 0, uid: 1, target: { area: 'hand', idx: 1 } },
  { ctx: 0, uid: 3, target: { area: 'hand', idx: 0 } },
  { ctx: 0, uid: 5, target: { area: 'hand', idx: 0 } },
  { ctx: 0, uid: 10, target: { area: 'hand', idx: 0 } },
  { ctx: 0, uid: 5, target: { area: 'hand', idx: 2 } },
  { ctx: 0, uid: 1, target: { area: 'hand', idx: 2 } },
  { ctx: 0, uid: 5, target: { area: 'board', row: 9, col: 6 } },
  { ctx: 0, uid: 10, target: { area: 'board', row: 9, col: 6 } },
  { ctx: 0, uid: 5, target: { area: 'board', row: 9, col: 2 } },
  { ctx: 0, uid: 5, target: { area: 'board', row: 9, col: 3 } },
  { ctx: 0, uid: 1, target: { area: 'board', row: 9, col: 2 } },
  { ctx: 0, uid: 4, target: { area: 'board', row: 10, col: 5 } },
  { ctx: 0, uid: 4, target: { area: 'board', row: 9, col: 6 } },
  { ctx: 0, uid: 2, target: { area: 'board', row: 9, col: 5 } },
  { ctx: 0, uid: 2, target: { area: 'board', row: 9, col: 6 } },
  { ctx: 0, uid: 2, target: { area: 'board', row: 9, col: 7 } },
  { ctx: 0, uid: 1, target: { area: 'board', row: 9, col: 6 } },
  { ctx: 0, uid: 3, target: { area: 'board', row: 9, col: 5 } },
  { ctx: 0, uid: 3, target: { area: 'board', row: 9, col: 6 } },
  { ctx: 0, uid: 3, target: { area: 'board', row: 10, col: 6 } },
  { ctx: 0, uid: 6, target: { area: 'board', row: 9, col: 5 } },
  { ctx: 1, uid: 4, target: { area: 'board', row: 9, col: 5 } },
  { ctx: 1, uid: 4, target: { area: 'board', row: 8, col: 2 } },
  { ctx: 2, uid: 4, target: { area: 'board', row: 9, col: 5 } },
  { ctx: 3, uid: 1, target: { area: 'board', row: 9, col: 5 } },
  { ctx: 4, uid: 4, target: { area: 'board', row: 9, col: 6 } },
  { ctx: 0, uid: 99, target: { area: 'hand', idx: 0 } },
  { ctx: 0, uid: 4, target: null },
  { ctx: 0, uid: 4, target: { area: 'hand', idx: -1 } },
  { ctx: 0, uid: 7, target: { area: 'temp', idx: 0 } },
  { ctx: 0, uid: 7, target: { area: 'temp', idx: 1 } },
  { ctx: 6, uid: 7, target: { area: 'temp', idx: 0 } },
  { ctx: 6, uid: 7, target: { area: 'temp', idx: 1 } },
  { ctx: 6, uid: 4, target: { area: 'temp', idx: 1 } },
  { ctx: 6, uid: 5, target: { area: 'hand', idx: 2 } },
  { ctx: 6, uid: 5, target: { area: 'hand', idx: 0 } },
  { ctx: 6, uid: 4, target: { area: 'hand', idx: 2 } },
  { ctx: 5, uid: 1, target: { area: 'board', row: 9, col: 6 } },
];
const CAN_OUT = CAN_CASES.map((c) => P.canPlace(ctxOf(CTXS[c.ctx].priv, STAGE, CTXS[c.ctx].field, CTXS[c.ctx]), c.uid, c.target));

// ---- 装备替换 / 合成 ----
const TARGET_FULL = { kind: 'chess', id: 'c1', uid: 1, items: [{ uid: 50, id: 'e1' }, { uid: 51, id: 'e3' }] };
const TARGET_ONE = { kind: 'chess', id: 'c1', uid: 1, items: [{ uid: 50, id: 'e1' }] };
const TARGET_GOLDEN = { kind: 'chess', id: 'c1', uid: 1, items: [{ uid: 50, id: 'e1' }, { uid: 51, id: 'e1' }], golden: true };
const TARGET_TWO = { kind: 'chess', id: 'c1', uid: 1, items: [{ uid: 50, id: 'e1' }, { uid: 51, id: 'e1' }] };
const EQ_CASES = [
  { ctx: 0, uid: 5, target: TARGET_FULL },
  { ctx: 0, uid: 5, target: TARGET_ONE },
  { ctx: 0, uid: 5, target: TARGET_TWO },
  { ctx: 0, uid: 9, target: TARGET_FULL },
  { ctx: 0, uid: 9, target: TARGET_ONE },
  { ctx: 0, uid: 10, target: TARGET_FULL },
  { ctx: 0, uid: 5, target: TARGET_GOLDEN },
  { ctx: 0, uid: 11, target: TARGET_GOLDEN },
  { ctx: 0, uid: 11, target: TARGET_TWO },
  { ctx: 0, uid: 5, target: { kind: 'token', uid: 3, items: [] } },
  { ctx: 7, uid: 5, target: TARGET_TWO },
  { ctx: 8, uid: 5, target: TARGET_TWO },
  { ctx: 9, uid: 14, target: TARGET_TWO },
  { ctx: 9, uid: 5, target: TARGET_TWO },
];
const EQ_OUT = EQ_CASES.map((c) => P.equipReplaces(ctxOf(CTXS[c.ctx].priv, STAGE, CTXS[c.ctx].field, CTXS[c.ctx]), c.uid, c.target));
const M_CASES = [{ uid: 9 }, { uid: 5 }, { uid: 10 }, { uid: 99 }];
const M_OUT = M_CASES.map((c) => P.equipMerges(ctxOf(PRIV), c.uid));

// ---- 高亮 / 意图 / 提示 ----
const BT_OUT = [4, 1, 2, 3, 5].map((uid) => {
  const r = P.boardTargets(ctxOf(PRIV), uid);
  return { legal: r.legal, illegal: r.illegal };
});
const DROP_CASES = [
  { ctx: 0, uid: 4, target: { area: 'board', row: 9, col: 6 } },
  { ctx: 0, uid: 1, target: { area: 'board', row: 9, col: 6 } },
  { ctx: 0, uid: 1, target: { area: 'hand', idx: 2 } },
  { ctx: 0, uid: 5, target: { area: 'board', row: 9, col: 2 } },
  { ctx: 0, uid: 10, target: { area: 'board', row: 9, col: 6 } },
  { ctx: 0, uid: 5, target: { area: 'hand', idx: 0 } },
  { ctx: 0, uid: 4, target: { area: 'board', row: 8, col: 2 } },
  { ctx: 6, uid: 7, target: { area: 'temp', idx: 1 } },
];
const DROP_OUT = DROP_CASES.map((c) => P.dropIntent(ctxOf(CTXS[c.ctx].priv, STAGE, CTXS[c.ctx].field, CTXS[c.ctx]), c.uid, c.target));
const FAIL_CASES = [
  { ctx: 0, uid: 4, tile: { area: 'board', row: 9, col: 6 } },
  { ctx: 0, uid: 4, tile: { area: 'board', row: 9, col: 2 } },
  { ctx: 0, uid: 4, tile: { area: 'board', row: 8, col: 2 } },
  { ctx: 0, uid: 4, tile: { area: 'board', row: 0, col: 0 } },
  { ctx: 0, uid: 4, tile: { area: 'hand', col: 1 } },
  { ctx: 0, uid: 4, tile: { area: 'temp', col: 0 } },
  { ctx: 4, uid: 4, tile: { area: 'board', row: 9, col: 6 } },
  { ctx: 0, uid: 99, tile: { area: 'board', row: 9, col: 6 } },
  { ctx: 6, uid: 4, tile: { area: 'temp', col: 4 } },
];
const FAIL_OUT = FAIL_CASES.map((c) => P.dropFailureReason(
  ctxOf(CTXS[c.ctx].priv, STAGE, CTXS[c.ctx].field, CTXS[c.ctx]), c.uid, c.tile));

const outs = {
  deployMap: DMAP_OUT,
  deploySets: DSETS_OUT,
  effective: EFF_OUT,
  overrides: SO_OUT,
  contexts: CTX_OUT,
  positions: PIECE_OUT,
  tiles: TILE_OUT,
  summons: SR_OUT,
  canPlace: CAN_OUT,
  equipReplaces: EQ_OUT,
  equipMerges: M_OUT,
  boardTargets: BT_OUT,
  dropIntent: DROP_OUT,
  dropFailure: FAIL_OUT,
};
const checks = [{
  name: 'uiplacement', out: canon(outs),
  spec: {
    stage: STAGE, stageDt: STAGE_DT, ov: OV, devices: DEVICES, legend: LEGEND,
    chess: CHESS, token: TOK, item: ITEM,
    priv: PRIV, privFull: PRIV_FULL, privOv: PRIV_OV, privChest: PRIV_CHEST,
    dmapCases: DMAP_CASES.map((c) => ({ stage: c.stage ? (c.stage === STAGE_DT ? 'dt' : 'stage') : null, o: c.o })),
    dsetsCases: DSETS_CASES,
    effCases: [{ stage: 'stage', o: {} }, { stage: 'stage', o: OV }],
    soCases: [{ priv: PRIV }, { priv: PRIV_OV }, { priv: { effects: [{ id: 'choice:effA#2' }, { id: 'builtin' }, { id: 'effB#1' }] } }],
    ctxs: CTXS.map((c) => ({
      priv: c.priv === PRIV ? 'priv' : c.priv === PRIV_FULL ? 'full' : c.priv === PRIV_OV ? 'ov' : 'chest',
      field: c.field, editable: c.editable,
      config: c.config ?? null, morphMode: c.morphMode ?? 'official',
    })),
    pieceCases: PIECE_CASES, tileCases: TILE_CASES, summonCases: SR_CASES,
    canCases: CAN_CASES,
    eqCases: EQ_CASES.map((c) => ({ ctx: c.ctx, uid: c.uid, target: c.target })),
    mCases: M_CASES, btUids: [4, 1, 2, 3, 5], dropCases: DROP_CASES, failCases: FAIL_CASES,
    effects: {
      effA: { buffs: [{ key: 'auto_chess_change_map', bb: { 'trap_x#1': 0, 'trap_y#2': 1 } }] },
      effB: { buffs: [{ key: 'other', bb: { 'a#1': 1 } }] },
    },
  },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
