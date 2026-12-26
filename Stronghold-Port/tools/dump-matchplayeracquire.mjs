// tools/dump-matchplayeracquire.mjs
//
// server/match/player/acquire.js 的装备侧切片对拍（副本计数 / 装备合成 / 获得 / 库存不足）。
// 用法：node tools/dump-matchplayeracquire.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchplayeracquire.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { PlayerAcquire } = await import('../reference/app/server/match/player/acquire.js');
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
  if (v instanceof Map) return canon([...v.entries()]);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const CHESS = {
  c1: { chessId: 'c1', baseId: 'c1', name: 'C1' },
  c1_b: { chessId: 'c1_b', baseId: 'c1', isGolden: true, name: 'C1B' },
};
const ITEMS = {
  i1: { itemType: 'EQUIP', mergeable: true, upgradeNum: 2, goldenId: 'i1_b' },
  i1_b: { isGolden: true, itemType: 'EQUIP' },
  i2: { itemType: 'EQUIP', mergeable: true, upgradeNum: 3, upgradeChessId: 'i2_b' },
  i2_b: { isGolden: true, itemType: 'EQUIP' },
  i3: { itemType: 'EQUIP', mergeable: false },
  i4: { itemType: 'EQUIP', mergeable: true, upgradeNum: 999, goldenId: 'i1_b' },
};

const got = {};
const put = (name, value) => { got[name] = canon(value); };
const log = [];
const owed = [];
let uid = 0;
let poolLeft = 5;
let poolCan = true;

const st = Object.create(PlayerAcquire.prototype);
for (const p of [PlayerPieces, PlayerPlacement]) {
  for (const k of Reflect.ownKeys(p.prototype)) if (k !== 'constructor') st[k] = p.prototype[k];
}
Object.assign(st, {
  isBot: false, playerId: 'p1', name: 'P1', prepsEnded: 2, ready: false,
  handSize: 10, tempSize: 5,
  hand: new Array(10).fill(null),
  temp: new Array(5).fill(null),
  board: new Map(),
  _tempDue: new Map(),
  stats: { itemMerges: 0 },
  round: { gainedChess: 0 },
  offers: [],
  shop: { level: 1 },
  m: {
    phase: 'PREP', round: 3, roomCode: 'R1', rngShop: () => 0.5,
    log: { warn() {} },
    nextUid: () => ++uid,
    toast: (_ps, kind, message) => log.push(['toast', kind, message]),
    markPrivate() {},
    dispatch: (_ps, hook, ctx) => log.push(['dispatch', hook, ctx.kind, ctx.itemId ?? null]),
    itemPool: {
      left: () => poolLeft, need: () => 1, canGain: () => poolCan, owe: (id, n) => { owed.push([id, n]); return n; },
    },
    deployFieldOf: () => 'normal', bossAreaOf: () => ({ index: 0 }),
    deployMapFor: () => new Map(),
  },
  gd: {
    itemMergeCount: 2, goldenCopies: 3, mergeCount: () => 3,
    raw: {}, deployCap: 8,
    chess: (id) => CHESS[id], item: (id) => ITEMS[id],
    isGolden: (id) => id.endsWith('_b'),
    baseIdOf: (id) => (typeof id === 'string' ? id.replace(/_[ab]$/, '') : id),
    goldenIdOf: (id) => (id === 'c1' ? 'c1_b' : null),
    isUnlimitedGiftItem: (id) => id === 'i3',
    standIn: () => null,
  },
});
st.recompute = () => { log.push(['recompute']); };
st._legal = () => true;
const snap = () => ({
  hand: st.hand.map((p) => (p ? [p.uid, p.id] : null)),
  temp: st.temp.map((p) => (p ? [p.uid, p.id] : null)),
  merges: st.stats.itemMerges,
  log: log.slice(), owed: owed.slice(),
});

// ---- 副本计数 --------------------------------------------------------------------------------------------------------
put('countCopies', [st.countCopies('c1')]);
st.stow(st.newPiece('chess', 'c1'));
st.stow(st.newPiece('chess', 'c1'));
st.stow(st.newPiece('chess', 'c1_b'));
put('countCopies2', [st.countCopies('c1'), st.completesChessMerge('c1'), st.completesChessMerge('c1_b'), st.completesChessMerge('nope')]);

// ---- 装备可合成性 ---------------------------------------------------------------------------------------------------
put('mergeable', ['i1', 'i1_b', 'i3', 'i4', 'nope'].map((id) => st._itemMergeable(id)));

// ---- 获得装备 -------------------------------------------------------------------------------------------------------
put('acquire.i1', st.acquireItem('i1'));
put('acquire.again', st.acquireItem('i1'));
put('afterAuto', snap());
put('acquire.missing', st.acquireItem('nope'));
poolCan = false;
put('acquire.refused', st.acquireItem('i1'));
put('afterRefused', snap());
poolCan = true;

// displayed + 库存不足（left 0 → 欠 1 份）
poolLeft = 0;
const disp = st.acquireItem('i2', { displayed: true });
put('acquire.displayed', disp ? [disp.uid, disp.id] : null);
put('afterDisplayed', snap());
poolLeft = 5;

// deferMerge：不合成、进手牌
put('acquire.defer', st.acquireItem('i2', { deferMerge: true }));
put('afterDefer', snap());

// ---- 直接合成 -------------------------------------------------------------------------------------------------------
st.temp[0] = st.newPiece('item', 'i2');
st.temp[1] = st.newPiece('item', 'i2');
put('completes', [st.completesItemMerge('i2'), st.completesItemMerge('i1')]);
st.stow(st.newPiece('item', 'i2'));
put('checkMerges', (() => { st.checkItemMerges(); return true; })());
put('afterCheck', snap());

writeFileSync(OUT, JSON.stringify({ items: Object.keys(got).sort().map((name) => ({ name, want: got[name] })) }, null, 1));
console.log('wrote', OUT, Object.keys(got).length, 'items');
