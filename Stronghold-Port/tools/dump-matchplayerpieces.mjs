// tools/dump-matchplayerpieces.mjs
//
// server/match/player/pieces.js（棋子记账：新棋子 / 定位 / 装填 / 临时区 / 计数 / 副本 / 召唤物堆叠）的对拍。
// 方法直接取自真实模块（PlayerPieces.prototype），this 是一份按 PlayerState 字段装配的假状态。
// 用法：node tools/dump-matchplayerpieces.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchplayerpieces.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { PlayerPieces } = await import('../reference/app/server/match/player/pieces.js');
const { PlayerPlacement } = await import('../reference/app/server/match/player/placement.js');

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

// ---- 假状态 -----------------------------------------------------------------------------------------------------------
const CHESS = {
  c1: { name: 'C1' }, c2: { name: 'C2' }, c5: { name: 'C5' },
};
const TOKENS = { tk: { name: 'TK' }, tk2: { name: 'TK2' } };
const PLACEABLE = { c5: [{ tokenId: 'tk', count: 2 }, { tokenId: 'tk2', count: 1 }] };
const pool = {
  given: [],
  give(base, n) { this.given.push([base, n]); return n; },
  take() { return 0; },
  left() { return 99; },
  has() { return true; },
};

let uid = 0;
const st = Object.create(PlayerPieces.prototype);
Object.assign(st, {
  m: { nextUid: () => ++uid, round: 3, phase: 'PREP' },
  ready: false,
  prepsEnded: 2,
  handSize: 10,
  tempSize: 5,
  hand: new Array(10).fill(null),
  temp: new Array(5).fill(null),
  board: new Map(),
  _tempDue: new Map(),
  gd: {
    baseIdOf: (id) => (typeof id === 'string' ? id.replace(/_[ab]$/, '') : id),
    chess: (id) => CHESS[id],
    token: (id) => TOKENS[id],
    placeableTokens: (id) => PLACEABLE[id] || [],
  },
  fieldsStandIn: () => false,
  loadoutFor: () => ({}),
  poolOf: () => pool,
});
st._putTemp = function (i, piece) {
  this.temp[i] = piece;
  this._tempDue.set(piece.uid, this.prepsEnded + (this.m.phase === 'PREP' && this.ready ? 1 : 0));
};
st._returnToken = PlayerPlacement.prototype._returnToken;

const snap = () => ({
  hand: st.hand.map((p) => (p ? p.uid : null)),
  temp: st.temp.map((p) => (p ? p.uid : null)),
  board: [...st.board.entries()].map(([k, p]) => [k, p.uid, p.dir ?? null]),
  due: [...st._tempDue.entries()].sort((a, b) => a[0] - b[0]),
  counts: [...st.hand, ...st.temp].filter(Boolean).map((p) => [p.uid, p.count ?? null]),
});

// ---- newPiece --------------------------------------------------------------------------------------------------------
const c1 = st.newPiece('chess', 'c1');
const c2 = st.newPiece('chess', 'c2');
const tk = st.newPiece('token', 'tk', { count: 3, ownerUid: c1.uid });
put('new.chess', c1);
put('new.token', tk);

// ---- stow / 手牌满 → 临时区 -------------------------------------------------------------------------------------------
put('stow.first', [st.stow(c1), st.stow(c2), st.stow(tk)]);
put('stow.prefer', st.stow(st.newPiece('token', 'tk'), { preferIdx: 0 }));
put('stow.preferTaken', st.stow(st.newPiece('token', 'tk'), { preferIdx: 0 }));
// 填满手牌
while (st.hand.some((p) => p == null)) st.stow(st.newPiece('chess', 'c2'));
put('stow.full', [st.stow(st.newPiece('chess', 'c1')), st.stow(st.newPiece('chess', 'c1'), { allowTemp: false })]);
put('afterStow', snap());

// ---- find ------------------------------------------------------------------------------------------------------------
const handPiece = st.hand.find((p) => p && p.kind === 'chess');
const tempPiece = st.temp.find(Boolean);
const equipped = st.newPiece('item', 'c1');
handPiece.items.push(equipped);
const boardPiece = st.newPiece('chess', 'c1');
st.board.set('10,4', boardPiece);
const equipped2 = st.newPiece('item', 'c1');
boardPiece.items.push(equipped2);
const brief = (loc) => (loc ? { area: loc.area, idx: loc.idx ?? null, key: loc.key ?? null, holder: loc.holder ? loc.holder.uid : null } : null);
put('find.hand', brief(st.find(handPiece.uid)));
put('find.equipped', brief(st.find(equipped.uid)));
put('find.temp', brief(st.find(tempPiece.uid)));
put('find.board', brief(st.find(boardPiece.uid)));
put('find.boardEquipped', brief(st.find(equipped2.uid)));
put('find.missing', brief(st.find(99999)));
put('find.float', brief(st.find(1.5)));

// ---- allChess / _chessLocations --------------------------------------------------------------------------------------
put('allChess', st.allChess().map((p) => p.uid));
put('chessLocations', st._chessLocations().map((l) => [l.area, l.idx ?? null, l.key ?? null, l.piece.uid]));

// ---- detach / tempPieces / _fillHandFromTemp -------------------------------------------------------------------------
const tempLoc = { piece: st.temp.find(Boolean), area: 'temp', idx: st.temp.indexOf(st.temp.find(Boolean)) };
put('tempPieces', st.tempPieces().map((p) => p.uid));
st.hand[0] = null;
st.hand[1] = null;
put('fillCount', st._fillHandFromTemp());
put('afterFill', snap());

// ---- 每回合计数 ------------------------------------------------------------------------------------------------------
const pc = st.hand.find(Boolean);
put('roundCount0', [st.pieceRoundCount(pc, 'refresh'), st.bumpPieceRoundCount(pc, 'refresh'), st.bumpPieceRoundCount(pc, 'refresh', 2)]);
put('roundCount1', st.pieceRoundCount(pc, 'refresh'));
st.m.round = 4;
put('roundCount2', [st.pieceRoundCount(pc, 'refresh'), st.bumpPieceRoundCount(pc, 'refresh')]);
put('roundCountBad', [st.bumpPieceRoundCount(null, 'x'), st.bumpPieceRoundCount(pc, 3), st.bumpPieceRoundCount(pc, 'x', NaN)]);

// ---- returnCopies ---------------------------------------------------------------------------------------------------
const owned = st.hand.find((p) => p && p.kind === 'chess');
owned.poolCopies = 3;
st.returnCopies(owned);
put('returnCopies', { poolCopies: owned.poolCopies, given: pool.given });
st.returnCopies(null);
st.returnCopies({ kind: 'token', id: 'tk', poolCopies: 2 });

// ---- 召唤物 ---------------------------------------------------------------------------------------------------------
// 场上的召唤物：c1 的 tk ×2 在棋盘，手牌里一堆叠
const owner = boardPiece;
st.board.set('9,2', { uid: st.m.nextUid(), kind: 'token', id: 'tk', count: 2, ownerUid: owner.uid });
st.hand[0] = { uid: st.m.nextUid(), kind: 'token', id: 'tk', count: 1, ownerUid: owner.uid };
put('tokenCount', st._tokenCountOf(owner.uid, 'tk'));
put('tokenCountOther', st._tokenCountOf(999, 'tk'));
put('tokensBeforeRemove', snap());
st.removeTokensOf(owner.uid);
put('afterRemoveTokens', snap());

// 0.4.1 删除了 _liftTokensOf：移走召唤物统一走 removeTokensOf，再由下一轮 grantTokensFor 补回。
const owner2 = { uid: st.m.nextUid(), kind: 'chess', id: 'c5' };
st.board.set('11,7', owner2);
st.board.set('10,7', { uid: st.m.nextUid(), kind: 'token', id: 'tk', count: 1, ownerUid: owner2.uid });
st.board.set('10,8', { uid: st.m.nextUid(), kind: 'token', id: 'tk2', count: 2, ownerUid: owner2.uid });
st.removeTokensOf(owner2.uid);
put('afterRemoveOwner2', snap());

// grantTokensFor：补到部署上限（tk 2 / tk2 1），已有的堆叠不再发
st.grantTokensFor(owner2);
put('afterGrant', snap());
put('grantChessOnly', st.grantTokensFor({ uid: 999, kind: 'token', id: 'x' }));

// reconcile：上限下调后削减 / 移除
st._reconcileTokensFor(owner2);
put('afterReconcile', snap());

writeFileSync(OUT, JSON.stringify({ items: Object.keys(got).sort().map((name) => ({ name, want: got[name] })) }, null, 1));
console.log('wrote', OUT, Object.keys(got).length, 'items');
