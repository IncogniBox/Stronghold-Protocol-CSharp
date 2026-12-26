// tools/dump-matchplayeracquire2.mjs
//
// server/match/player/acquire.js 的棋子侧对拍：获得 / 合成（落格）/ 晋升 / 变形 / 报价。
// 用法：node tools/dump-matchplayeracquire2.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchplayeracquire2.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { PlayerAcquire } = await import('../reference/app/server/match/player/acquire.js');
const { PlayerPieces } = await import('../reference/app/server/match/player/pieces.js');
const { PlayerPlacement } = await import('../reference/app/server/match/player/placement.js');
const { PlayerBasics } = await import('../reference/app/server/match/player/basics.js');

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
  c2: { chessId: 'c2', baseId: 'c2', name: 'C2' },
};
const ITEMS = { i1: { itemType: 'EQUIP' }, i2: { itemType: 'EQUIP' } };

const got = {};
const put = (name, value) => { got[name] = canon(value); };
const log = [];
let uid = 0;
let poolLeft = 20;

const st = Object.create(PlayerAcquire.prototype);
for (const p of [PlayerPieces, PlayerPlacement, PlayerBasics]) {
  for (const k of Reflect.ownKeys(p.prototype)) {
    if (k === 'constructor') continue;
    Object.defineProperty(st, k, Object.getOwnPropertyDescriptor(p.prototype, k));
  }
}
Object.assign(st, {
  isBot: false, playerId: 'p1', name: 'P1', prepsEnded: 2, ready: false,
  handSize: 10, tempSize: 5,
  hand: new Array(10).fill(null),
  temp: new Array(5).fill(null),
  board: new Map(),
  _tempDue: new Map(),
  stats: { itemMerges: 0, merges: 0 },
  round: { gainedChess: 0 },
  offers: [],
  shop: { level: 1 },
  _deployMap: null, _deployField: undefined, _deployArea: undefined, _legalityStale: false,
  diy: {}, standIns: [], _standInSet: new Set(), skins: {}, loadout: {}, ops: {},
  m: {
    phase: 'PREP', round: 3, roomCode: 'R1',
    log: { warn() {} },
    nextUid: () => ++uid,
    toast: (_ps, kind, message) => log.push(['toast', kind, message]),
    markPrivate() {},
    dispatch: (_ps, hook, ctx) => log.push(['dispatch', hook, ctx.kind ?? null, ctx.area ?? null]),
    tickerFor: (kind, args) => log.push(['ticker', kind, args]),
    rngShop: () => 0.5,
    itemPool: { left: () => 5, need: () => 1, canGain: () => true, owe: () => 0 },
    deployFieldOf: () => 'normal', bossAreaOf: () => ({ index: 0 }),
    deployMapFor: () => new Map([['10,4', 'melee'], ['10,5', 'melee']]),
    chessExcluded: () => false,
    pool: { roll: () => 'c2' },
  },
  gd: {
    itemMergeCount: 2, goldenCopies: 3, deployCap: 8, raw: {},
    config: { version: null },
    mergeCount: () => 3,
    chess: (id) => CHESS[id], item: (id) => ITEMS[id],
    isGolden: (id) => typeof id === 'string' && id.endsWith('_b'),
    baseIdOf: (id) => (typeof id === 'string' ? id.replace(/_[ab]$/, '') : id),
    goldenIdOf: (id) => (id === 'c1' ? 'c1_b' : null),
    isUnlimitedGiftItem: () => false,
    standIn: () => null,
    placeableTokens: () => [],
    rewardOffer: () => ({ count: 2, tierOffset: 1, maxTier: 6, price: 0 }),
    sellPrice: () => 3,
  },
});
st.recompute = () => { log.push(['recompute']); };
st._legal = () => true;
st.poolOf = () => ({ take: (_b, n) => Math.min(poolLeft, n), give: () => 0, left: () => poolLeft, has: () => true });
st.mainPool = () => ({ roll: () => 'c2' });
st.diyStockEntries = () => [];
st.checkItemMerges = () => {};
st.retainReconTraining = () => {};

const snap = () => ({
  hand: st.hand.map((p) => (p ? [p.uid, p.id] : null)),
  temp: st.temp.map((p) => (p ? [p.uid, p.id] : null)),
  board: [...st.board.entries()].map(([k, p]) => [k, p.uid, p.id, p.dir ?? null]),
  offers: st.offers,
  merges: st.stats.merges,
  log: log.slice(),
});

// ---- 普通获得（手牌） -------------------------------------------------------------------------------------------------
put('acq.1', st.acquireChess('c1'));
put('acq.2', st.acquireChess('c1'));
put('acq.bad', st.acquireChess('nope'));
put('acq.diySlot', st.acquireChess('slot1'));
put('state.1', snap());

// ---- 第三件 → 合成（无棋盘副本 ⇒ 进手牌） ----------------------------------------------------------------------------
log.length = 0;
put('acq.3', st.acquireChess('c1'));
put('state.2', snap());

// ---- 棋盘副本合成：精英落到被消耗副本的格子 ---------------------------------------------------------------------------
st.hand.fill(null); st.temp.fill(null); st.board.clear(); st.offers.length = 0; log.length = 0;
const b1 = st.newPiece('chess', 'c1'); b1.dir = 'UP';
const b2 = st.newPiece('chess', 'c1');
st.board.set('10,4', b1);
st.board.set('10,5', b2);
put('acq.boardMerge', (() => { const e = st.acquireChess('c1'); return e ? [e.uid, e.id] : null; })());
put('state.3', snap());

// ---- 晋升 ------------------------------------------------------------------------------------------------------------
st.board.clear(); st.hand.fill(null); st.temp.fill(null); st.offers.length = 0; log.length = 0;
const p1 = st.newPiece('chess', 'c1');
st.stow(p1);
put('promote', [st.promote(p1), p1.id, p1.poolCopies]);
put('promote.golden', st.promote(p1));
put('promote.null', st.promote(null));
put('state.4', snap());

// ---- 变形 ------------------------------------------------------------------------------------------------------------
st.hand.fill(null); st.temp.fill(null); st.board.clear(); st.offers.length = 0; log.length = 0;
const t1 = st.newPiece('chess', 'c1');
t1.items.push(st.newPiece('item', 'i1'));
st.stow(t1);
const np = st.transformChess(t1, 'c2');
put('transform', np ? [np.uid, np.id] : null);
put('transform.bad', st.transformChess(t1, 'nope'));
put('state.5', snap());

// ---- 报价 ------------------------------------------------------------------------------------------------------------
st.offers.length = 0; log.length = 0;
put('offer.reward', st.pushRewardOffer('merge'));
put('offer.rewardIds', st.pushRewardOffer('merge', { ids: ['c1', 'c1', 'nope'] }));
put('offer.item', st.pushItemOffer(['i1', 'i2', 'i1', 'nope'], { label: 'L' }));
put('offer.itemEmpty', st.pushItemOffer([]));
put('state.6', snap());

writeFileSync(OUT, JSON.stringify({ items: Object.keys(got).sort().map((name) => ({ name, want: got[name] })) }, null, 1));
console.log('wrote', OUT, Object.keys(got).length, 'items');
