// tools/dump-matchplayerplacement.mjs
//
// server/match/player/placement.js 的对拍（g.move / 布阵合法性 / 召唤物范围 / 退回与原地转向）。
// 方法直接取自真实模块（PlayerPlacement / PlayerPieces / PlayerPrep 的 prototype），this 是一份按 PlayerState 字段装配的假状态。
// 用法：node tools/dump-matchplayerplacement.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchplayerplacement.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { PlayerPlacement } = await import('../reference/app/server/match/player/placement.js');
const { PlayerPieces } = await import('../reference/app/server/match/player/pieces.js');
const { PlayerPrep } = await import('../reference/app/server/match/player/prep.js');
const { inField } = await import('../reference/app/server/match/board.js');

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
  if (v instanceof Map) return canon([...v.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)));
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const got = {};
const put = (name, value) => { got[name] = canon(value); };

// ---- 假数据 -----------------------------------------------------------------------------------------------------------
const CHESS = {
  c1: { name: 'C1', position: 'MELEE', rangeGrid: [[0, 1], [0, 2]] },
  c2: { name: 'C2', position: 'RANGED', rangeGrid: [[0, 1]] },
  c3: { name: 'C3', position: 'MELEE' },
  c5: { name: 'C5', position: 'MELEE', rangeGrid: [[0, 1], [0, 2], [0, 3]] },
  c7: { name: 'C7', position: 'MELEE', rangeGrid: [[0, 1], [0, -1]] },
};
const TOKENS = {
  tk: { name: 'TK', ownerRange: true },
  tk2: { name: 'TK2' },
  out1: { name: 'OUT', ownerRangeOutside: true },
  'token_10032_jesca2_jckshd': { name: 'SHIELD' },
};

const MAP = {
  '10,4': 'melee', '10,5': 'melee', '10,6': 'melee', '10,7': 'ranged',
  '11,5': 'melee', '11,6': 'melee', '11,7': 'melee', '11,8': 'melee', '11,9': 'melee', '11,10': 'melee',
  '12,7': 'melee',
};
const MAP2 = {};
for (let r = 9; r <= 12; r++) for (let c = 2; c <= 10; c++) MAP2[`${r},${c}`] = 'melee';

// ---- 假状态 -----------------------------------------------------------------------------------------------------------
function makeState(deployMap = MAP) {
  let uid = 0;
  const log = [];
  const st = Object.create(PlayerPlacement.prototype);
  for (const k of Object.getOwnPropertyNames(PlayerPieces.prototype)) if (k !== 'constructor') st[k] = PlayerPieces.prototype[k];
  for (const k of Object.getOwnPropertyNames(PlayerPrep.prototype)) if (k === '_gate') st[k] = PlayerPrep.prototype[k];
  Object.assign(st, {
    m: {
      phase: 'PREP', round: 3,
      nextUid: () => ++uid,
      toast(ps, kind, message) { log.push(['toast', kind, message]); },
      dispatch(ps, hook, ctx) { log.push(['dispatch', hook, ctx && ctx.piece ? ctx.piece.uid : null]); },
    },
    alive: true, ready: false, prepsEnded: 2, handSize: 10, tempSize: 5,
    hand: new Array(10).fill(null), temp: new Array(5).fill(null),
    board: new Map(), _tempDue: new Map(), _deployField: 'normal',
    gd: { chess: (id) => CHESS[id], token: (id) => TOKENS[id], placeableTokens: () => [], baseIdOf: (id) => id },
  });
  const dmap = new Map(Object.entries(deployMap));
  st.deployMap = () => dmap;
  st.fieldRecord = (rec) => rec;
  st.fieldsStandIn = () => false;
  st.loadoutFor = () => ({});
  st.recompute = () => { log.push(['recompute']); };
  st._putTemp = function (i, piece) {
    while (this.temp.length <= i) this.temp.push(null);
    this.temp[i] = piece;
    this._tempDue.set(piece.uid, this.prepsEnded + (this.m.phase === 'PREP' && this.ready ? 1 : 0));
  };
  Object.defineProperty(st, 'deployCount', { get() { return [...this.board.values()].filter((p) => p.kind === 'chess').length; } });
  Object.defineProperty(st, 'deployCap', { get() { return 8; } });
  return { st, log };
}
const snap = (st) => ({
  hand: st.hand.map((p) => (p ? [p.uid, p.id, p.count ?? null] : null)),
  temp: st.temp.map((p) => (p ? [p.uid, p.id, p.count ?? null] : null)),
  board: [...st.board.entries()].map(([k, p]) => [k, p.uid, p.id, p.dir ?? null, p.count ?? null]),
});
const fill = (st) => { while (st.hand.some((p) => p == null)) st.stow(st.newPiece('chess', 'c3')); };

// ---- 闸 ---------------------------------------------------------------------------------------------------------------
{
  const { st } = makeState();
  put('gate.ok', st._gate());
  st.ready = true;
  put('gate.ready', st._gate());
  put('gate.allow', st._gate({ allowWhenReady: true }));
  st.ready = false; st.m.phase = 'BATTLE';
  put('gate.phase', st._gate());
  st.m.phase = 'PREP'; st.alive = false;
  put('gate.dead', st._gate());
}

// ---- 合法性 -----------------------------------------------------------------------------------------------------------
{
  const { st } = makeState();
  const melee = st.newPiece('chess', 'c1');
  const ranged = st.newPiece('chess', 'c2');
  const owner = st.newPiece('chess', 'c5');
  st.board.set('11,7', owner);
  const tk = st.newPiece('token', 'tk', { ownerUid: owner.uid });
  const out = st.newPiece('token', 'out1', { ownerUid: owner.uid });
  const shield = st.newPiece('token', 'token_10032_jesca2_jckshd', { ownerUid: owner.uid });
  put('legal.melee', [st._legal(melee, 10, 4), st._legal(melee, 10, 7)]);
  put('legal.ranged', [st._legal(ranged, 10, 4), st._legal(ranged, 10, 7)]);
  put('legal.tokenRange', [st._legal(tk, 11, 8), st._legal(tk, 11, 6), st._legal(tk, 10, 4)]);
  put('legal.tokenOut', [st._legal(out, 11, 8), st._legal(out, 11, 6)]);
  put('legal.tokenAdj', [st._legal(shield, 11, 6), st._legal(shield, 11, 8), st._legal(shield, 10, 7),
    st._legal(shield, 12, 7), st._legal(shield, 11, 7)]);
  put('inField', [inField(10, 4), inField(13, 4), inField(10.5, 4)]);
}

// ---- move 的拒绝分支 -------------------------------------------------------------------------------------------------
{
  const { st } = makeState();
  const item = st.newPiece('item', 'i1');
  const chess = st.newPiece('chess', 'c1');
  st.hand[0] = item; st.hand[1] = chess;
  chess.items.push(item); st.hand[0] = null;   // 装备在干员身上 ⇒ equipped
  put('move.equipped', st.move(item.uid, { area: 'board', row: 10, col: 4 }));
  const item2 = st.newPiece('item', 'i1'); st.hand[0] = item2;
  put('move.itemToBoard', st.move(item2.uid, { area: 'board', row: 10, col: 4 }));
  put('move.badDir', st.move(chess.uid, { area: 'board', row: 10, col: 4, dir: 'SIDE' }));
  put('move.noTarget', st.move(chess.uid, null));
  put('move.badArea', st.move(chess.uid, { area: 'shop' }));
  put('move.handBad', st.move(chess.uid, { area: 'hand', idx: 99 }));
  put('move.handFloat', st.move(chess.uid, { area: 'hand', idx: 1.5 }));
  put('move.missing', st.move(999, { area: 'hand', idx: 0 }));
}

// ---- 手牌 → 棋盘 / 撤退 ----------------------------------------------------------------------------------------------
{
  const { st, log } = makeState();
  const c = st.newPiece('chess', 'c1'); st.hand[5] = c;
  put('deploy.ok', st.move(c.uid, { area: 'board', row: 10, col: 4, dir: 'UP' }));
  put('deploy.state', snap(st));
  put('deploy.log', log.splice(0));
  put('withdraw.empty', st.move(c.uid, { area: 'hand', idx: 0 }));
  put('withdraw.state', snap(st));
}

// ---- 放到被占格：召唤物退回手牌槽 / 干员回原槽 -----------------------------------------------------------------------
{
  const { st } = makeState();
  const owner = st.newPiece('chess', 'c5'); st.board.set('11,7', owner);
  const tok = { uid: st.m.nextUid(), kind: 'token', id: 'tk2', count: 2, ownerUid: owner.uid };
  st.board.set('10,4', tok);
  const c = st.newPiece('chess', 'c1'); st.hand[3] = c;
  put('deploy.tokenSwap', st.move(c.uid, { area: 'board', row: 10, col: 4 }));
  put('deploy.tokenSwapState', snap(st));

  st.board.clear(); st.hand = new Array(10).fill(null);
  const c2 = st.newPiece('chess', 'c2'); st.board.set('10,5', c2);
  const c3 = st.newPiece('chess', 'c1'); st.hand[2] = c3;
  put('deploy.chessSwap', st.move(c3.uid, { area: 'board', row: 10, col: 5 }));
  put('deploy.chessSwapState', snap(st));
}

// ---- 部署上限 --------------------------------------------------------------------------------------------------------
{
  const { st } = makeState(MAP2);
  const tiles = [[9, 2], [9, 3], [9, 4], [9, 5], [9, 6], [9, 7], [9, 8], [9, 9]];
  for (const [r, c] of tiles) st.board.set(`${r},${c}`, st.newPiece('chess', 'c1'));
  const extra = st.newPiece('chess', 'c1'); st.hand[0] = extra;
  put('deploy.cap', st.move(extra.uid, { area: 'board', row: 9, col: 10 }));
  put('deploy.capState', snap(st));
}

// ---- 棋盘内移动 / 交换 / 原地转向 -----------------------------------------------------------------------------------
{
  const { st } = makeState();
  const a = st.newPiece('chess', 'c1'); a.dir = 'UP';
  const b = st.newPiece('chess', 'c1'); b.dir = 'DOWN';
  st.board.set('10,4', a); st.board.set('10,5', b);
  put('board.swap', st.move(a.uid, { area: 'board', row: 10, col: 5, dir: 'LEFT' }));
  put('board.swapState', snap(st));
  put('board.move', st.move(a.uid, { area: 'board', row: 10, col: 6, dir: 'RIGHT' }));
  put('board.moveState', snap(st));
  put('board.same', st.move(a.uid, { area: 'board', row: 10, col: 6, dir: 'RIGHT' }));
  put('board.reorient', st.move(a.uid, { area: 'board', row: 10, col: 6, dir: 'UP' }));
  put('board.reorientState', snap(st));
}

// ---- 召唤物放上棋盘 --------------------------------------------------------------------------------------------------
{
  const { st } = makeState();
  const owner = st.newPiece('chess', 'c5'); st.board.set('11,7', owner);
  const tok = st.newPiece('token', 'tk', { count: 2, ownerUid: owner.uid }); st.hand[1] = tok;
  put('token.split', st.move(tok.uid, { area: 'board', row: 11, col: 8, dir: 'DOWN' }));
  put('token.splitState', snap(st));
  put('token.last', st.move(tok.uid, { area: 'board', row: 11, col: 9 }));
  put('token.lastState', snap(st));
  const fresh = st.newPiece('token', 'tk', { count: 1, ownerUid: owner.uid }); st.hand[2] = fresh;
  put('token.occupied', st.move(fresh.uid, { area: 'board', row: 11, col: 9 }));
  put('token.outOfRange', st.move(fresh.uid, { area: 'board', row: 10, col: 4 }));
  put('token.outOfField', st.move(fresh.uid, { area: 'board', row: 13, col: 4 }));
}

// ---- 召唤物没有主人 / 与主人交换 -------------------------------------------------------------------------------------
{
  const { st } = makeState();
  const tok = st.newPiece('token', 'tk', { count: 1, ownerUid: 999 }); st.hand[0] = tok;
  put('token.noOwner', st.move(tok.uid, { area: 'board', row: 11, col: 8 }));

  const { st: st2 } = makeState();
  const owner = st2.newPiece('chess', 'c7'); st2.board.set('11,7', owner);
  const t2 = { uid: st2.m.nextUid(), kind: 'token', id: 'tk2', count: 1, ownerUid: owner.uid };
  st2.board.set('11,8', t2);
  put('token.swapOwner', st2.move(t2.uid, { area: 'board', row: 11, col: 7, dir: 'UP' }));
  put('token.swapOwnerState', snap(st2));
}

// ---- 召唤物 / 干员回手牌 ---------------------------------------------------------------------------------------------
{
  const { st } = makeState();
  const owner = st.newPiece('chess', 'c5'); st.board.set('11,7', owner);
  const tok = { uid: st.m.nextUid(), kind: 'token', id: 'tk', count: 2, ownerUid: owner.uid };
  st.board.set('11,8', tok);
  put('token.toHand', st.move(tok.uid, { area: 'hand', idx: 4 }));
  put('token.toHandState', snap(st));

  fill(st);
  const tok2 = { uid: st.m.nextUid(), kind: 'token', id: 'tk', count: 1, ownerUid: owner.uid };
  st.board.set('11,9', tok2);
  put('token.handFull', st.move(tok2.uid, { area: 'hand', idx: 0 }));
  put('token.handFullState', snap(st));

  st.hand[2] = { uid: st.m.nextUid(), kind: 'token', id: 'tk', count: 3, ownerUid: owner.uid };
  put('token.stack', st.move(tok2.uid, { area: 'hand', idx: 1 }));
  put('token.stackState', snap(st));
}

// ---- 撤退到有人的手牌槽 ----------------------------------------------------------------------------------------------
{
  const { st } = makeState();
  const a = st.newPiece('chess', 'c1'); a.dir = 'UP'; st.board.set('10,4', a);
  st.hand[0] = { uid: st.m.nextUid(), kind: 'token', id: 'tk', count: 1, ownerUid: a.uid };
  put('withdraw.ownStack', st.move(a.uid, { area: 'hand', idx: 0 }));
  put('withdraw.ownStackState', snap(st));

  const { st: st2 } = makeState();
  const b = st2.newPiece('chess', 'c1'); b.dir = 'LEFT'; st2.board.set('10,4', b);
  const c2 = st2.newPiece('chess', 'c2'); st2.hand[1] = c2;
  put('withdraw.chess', st2.move(b.uid, { area: 'hand', idx: 1 }));
  put('withdraw.chessState', snap(st2));

  const { st: st3 } = makeState();
  const d = st3.newPiece('chess', 'c1'); st3.board.set('10,4', d);
  const item = st3.newPiece('item', 'i1'); st3.hand[2] = item;
  put('withdraw.item', st3.move(d.uid, { area: 'hand', idx: 2 }));
  put('withdraw.itemState', snap(st3));

  const { st: st4 } = makeState();
  const e = st4.newPiece('chess', 'c1'); st4.board.set('10,4', e);
  fill(st4);
  st4.hand[0] = st4.newPiece('item', 'i1');
  put('withdraw.full', st4.move(e.uid, { area: 'hand', idx: 0 }));
  put('withdraw.fullState', snap(st4));
}

// ---- 手牌 / 临时区的槽位换位 -----------------------------------------------------------------------------------------
{
  const { st } = makeState();
  const a = st.newPiece('chess', 'c1'); st.hand[0] = a;
  const b = st.newPiece('chess', 'c2'); st.hand[3] = b;
  put('slots.swapHand', st.move(a.uid, { area: 'hand', idx: 3 }));
  put('slots.swapHandState', snap(st));
  const t = st.newPiece('chess', 'c3'); st.temp[1] = t;
  put('slots.tempToHand', st.move(t.uid, { area: 'hand', idx: 5 }));
  put('slots.tempToHandState', snap(st));
}

// ---- 范围外收回（_liftOutOfRange）-----------------------------------------------------------------------------------
{
  const { st, log } = makeState();
  const owner = st.newPiece('chess', 'c5'); st.board.set('11,7', owner);
  st.board.set('11,9', { uid: st.m.nextUid(), kind: 'token', id: 'tk', count: 1, ownerUid: owner.uid });
  st.board.set('11,5', { uid: st.m.nextUid(), kind: 'token', id: 'tk', count: 1, ownerUid: owner.uid });
  st.board.set('11,8', { uid: st.m.nextUid(), kind: 'token', id: 'out1', count: 1, ownerUid: owner.uid });
  st.board.set('11,10', { uid: st.m.nextUid(), kind: 'token', id: 'token_10032_jesca2_jckshd', count: 1, ownerUid: owner.uid });
  st.board.set('11,6', { uid: st.m.nextUid(), kind: 'token', id: 'token_10032_jesca2_jckshd', count: 1, ownerUid: owner.uid });
  put('lift.count', st._liftOutOfRange());
  put('lift.state', snap(st));
  put('lift.log', log.splice(0));
}

// ---- 转向的槽位检查 --------------------------------------------------------------------------------------------------
{
  const { st } = makeState();
  const owner = st.newPiece('chess', 'c5'); owner.dir = 'RIGHT'; st.board.set('11,7', owner);
  st.board.set('11,9', { uid: st.m.nextUid(), kind: 'token', id: 'tk', count: 1, ownerUid: owner.uid });
  put('room.free', st._roomForOutOfRange(owner, '11,7', 'UP'));
  put('room.sameDir', st._roomForOutOfRange(owner, '11,7', 'RIGHT'));
  fill(st);
  for (let i = 0; i < st.tempSize; i++) st.temp[i] = st.newPiece('chess', 'c3');
  put('room.full', st._roomForOutOfRange(owner, '11,7', 'UP'));
  put('reorient.full', st.move(owner.uid, { area: 'board', row: 11, col: 7, dir: 'UP' }));
  put('reorient.fullState', snap(st));
}

writeFileSync(OUT, JSON.stringify({ items: Object.keys(got).sort().map((name) => ({ name, want: got[name] })) }, null, 1));
console.log('wrote', OUT, Object.keys(got).length, 'items');
