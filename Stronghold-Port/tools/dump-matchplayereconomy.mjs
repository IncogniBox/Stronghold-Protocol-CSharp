// tools/dump-matchplayereconomy.mjs
//
// server/match/player/economy.js 的对拍（盟约层数 / 价格 / 商店抽签与冻结 / 升级 / g.buy / g.refresh / g.sell）。
// 方法直接取自真实模块的 prototype，this 是一份按 PlayerState 字段装配的假状态；抽签用真的 SharedPool。
// 用法：node tools/dump-matchplayereconomy.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchplayereconomy.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { PlayerEconomy } = await import('../reference/app/server/match/player/economy.js');
const { PlayerPrep } = await import('../reference/app/server/match/player/prep.js');
const { PlayerBasics } = await import('../reference/app/server/match/player/basics.js');
const { PlayerPieces } = await import('../reference/app/server/match/player/pieces.js');
const { PlayerAcquire } = await import('../reference/app/server/match/player/acquire.js');
const { PlayerPlacement } = await import('../reference/app/server/match/player/placement.js');
const { SharedPool } = await import('../reference/app/server/match/pool.js');
const { createRng } = await import('../reference/app/server/sim/rng.js');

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

// ---- 假 gd -----------------------------------------------------------------------------------------------------------
const CHESS = {
  c1: { name: 'C1', bonds: ['b1'] }, c2: { name: 'C2', bonds: ['b2'] }, c3: { name: 'C3' }, c4: { name: 'C4' },
  slot1: { name: 'S1', isDiy: true },
};
const ITEMS = { i1: { itemType: 'MAGIC' }, i2: { itemType: 'MAGIC' } };
const TIER = { c1: 1, c2: 2, c3: 3, c4: 4 };
const BONDS = { b1: {}, b2: {} };
const SHOP_ITEMS = { 1: ['i1'], 2: ['i1', 'i2'], 3: ['i2'], 4: [], 5: [], 6: [] };
const GD = {
  visibleChess: ['c1', 'c2', 'c3', 'c4'],
  poolCopies: () => 3,
  tierOf: (id) => TIER[id] ?? 1,
  shopItemsByTier: SHOP_ITEMS,
  chess: (id) => CHESS[id], item: (id) => ITEMS[id], bond: (id) => BONDS[id] ?? null,
  baseIdOf: (id) => id, isGolden: () => false, mergeCount: () => 3, goldenIdOf: () => null, goldenCopies: 3,
  itemMergeCount: 2, isUnlimitedGiftItem: () => false, placeableTokens: () => [],
  itemPoolCopies: () => null,
  shopSlots: (level) => (level >= 2 ? { chess: 3, item: 1 } : { chess: 2, item: 1 }),
  chessPrice: () => 2, itemPrice: () => 1, supportPrice: () => null,
  sellPrice: () => 3, refreshPrice: 1, upgradeBase: (level) => (level === 2 ? 4 : 6),
  maxShopLevel: 6, tier7Share: 0.05,
  rewardOffer: () => null,
  // 0.4 bandCommands：syncCommand / commandBondOverrides 读 gd.band(id) 与 leftoverKeptBands
  band: () => null,
  leftoverKeptBands: [],
  config: { version: { rules: { equipHand: false } } },
};

function copyProto(target, proto, only = null) {
  for (const k of Object.getOwnPropertyNames(proto)) {
    if (k === 'constructor') continue;
    if (only && !only.includes(k)) continue;
    const d = Object.getOwnPropertyDescriptor(proto, k);
    if (d.get || d.set) Object.defineProperty(target, k, d);
    else target[k] = proto[k];
  }
}

function makeEcon({ shopLevel = 1, test = false, seed = 123 } = {}) {
  let uid = 0;
  const log = [];
  const pool = {
    given: [],
    take(base, n) { return typeof n === 'number' ? n : 1; },
    give(base, n) { this.given.push([base, n]); return n; },
    left() { return 99; },
    has() { return true; },
  };
  const itemPool = {
    left() { return 5; }, need() { return 1; }, canGain() { return true; }, owe() { return 0; }, repay() { return 0; },
    pick(rng, ids) {
      const list = [...new Set(ids)].filter((id) => this.canGain(id));
      return list.length ? list[Math.floor(rng() * list.length)] : null;
    },
  };
  const shopPool = new SharedPool(GD);
  const st = Object.create(PlayerEconomy.prototype);
  copyProto(st, PlayerBasics.prototype);
  copyProto(st, PlayerPieces.prototype);
  copyProto(st, PlayerAcquire.prototype);
  copyProto(st, PlayerEconomy.prototype);
  copyProto(st, PlayerPrep.prototype, ['_gate']);
  copyProto(st, PlayerPlacement.prototype, ['_returnToken']);
  Object.assign(st, {
    m: {
      phase: 'PREP', round: 3, test, rules: undefined, behaviour: undefined, itemPool,
      rngShop: createRng(seed),
      nextUid: () => ++uid,
      sendTo(pid, payload) { log.push(['sendTo', payload]); },
      tickerFor(kind, args, extra) { log.push(['ticker', kind, args, extra]); },
      dispatch(ps, hook, ctx) { log.push(['dispatch', hook, ctx ? ctx.amount ?? null : null]); },
      toast(ps, kind, msg) { log.push(['toast', kind, msg]); },
      onReadyChanged() {},
      chessExcluded() { return false; },
    },
    gd: GD,
    alive: true, ready: false, prepsEnded: 2, handSize: 10, tempSize: 5,
    hand: new Array(10).fill(null), temp: new Array(5).fill(null), board: new Map(), _tempDue: new Map(),
    funds: 0,
    stats: { fundsGained: 0, gold: 0, merges: 0, itemMerges: 0, gainedChess: 0, buys: 0, sells: 0, refreshes: 0 },
    round: { refreshes: 0, buys: 0, sells: 0, spent: 0, gainedChess: 0, arts: 0 },
    offers: [], counters: {}, personalChoice: null, reconTraining: [],
    layers: {}, bonds: { b1: { active: true }, b2: { active: false } }, support: [],
    shop: { level: shopLevel, upgradePrice: 3, slots: [], frozen: false, freeRefreshes: 0 },
  });
  Object.defineProperty(st, 'tempEmpty', { get() { return this.temp.every((p) => !p); } });
  Object.defineProperty(st, 'deployCount', { get() { return [...this.board.values()].filter((p) => p.kind === 'chess').length; } });
  Object.defineProperty(st, 'deployCap', { get() { return 8; } });
  st.deployMap = () => new Map();
  st._deployField = 'normal';
  st.fieldRecord = (r) => r;
  st.fieldsStandIn = () => false;
  st.loadoutFor = () => ({});
  st.poolOf = () => pool;
  st.mainPool = () => shopPool;
  st.m.pool = shopPool;
  st.diyRollEntries = () => [];
  st.dirty = () => log.push(['dirty']);
  st.recompute = () => log.push(['recompute']);
  st.releaseItemStock = (it) => log.push(['release', it.uid]);
  st._putTemp = function (i, piece) {
    while (this.temp.length <= i) this.temp.push(null);
    this.temp[i] = piece;
    this._tempDue.set(piece.uid, this.prepsEnded + (this.m.phase === 'PREP' && this.ready ? 1 : 0));
  };
  return { st, log, pool, shopPool };
}

const snap = (st, log) => ({
  hand: st.hand.map((p) => (p ? [p.uid, p.id, p.count ?? null] : null)),
  temp: st.temp.map((p) => (p ? [p.uid, p.id, p.count ?? null] : null)),
  board: [...st.board.entries()].map(([k, p]) => [k, p.uid, p.id]),
  funds: st.funds,
  layers: st.layers,
  shop: st.shop,
  stats: { gold: st.stats.gold, fundsGained: st.stats.fundsGained, buys: st.stats.buys, sells: st.stats.sells, refreshes: st.stats.refreshes },
  round: st.round,
  log: log.splice(0),
});

// ---- 盟约层数 ---------------------------------------------------------------------------------------------------------
{
  const { st, log } = makeEcon();
  put('layers.unknown', st.addLayers('zz', 2));
  put('layers.zero', st.addLayers('b1', 0));
  put('layers.negative', st.addLayers('b1', -1));
  put('layers.inactive', st.addLayers('b2', 2, { requireActive: true }));
  put('layers.active', st.addLayers('b1', 2.7, { requireActive: true, reason: 'test' }));
  put('layers.state', snap(st, log));
  st.m.phase = 'COMBAT';
  put('layers.combat', st.addLayers('b1', 1, { reason: 'x' }));
  put('layers.combatState', snap(st, log));
}

// ---- 价格 ------------------------------------------------------------------------------------------------------------
{
  const { st, log } = makeEcon();
  put('price.round', st.priceOf({ kind: 'chess', id: 'c1', basePrice: 5.4 }));
  put('price.string', st.priceOf({ kind: 'chess', id: 'c1', basePrice: '7' }));
  put('price.null', st.priceOf(null));
  put('price.log', log.splice(0));
}

// ---- 商店抽签 / 冻结 -------------------------------------------------------------------------------------------------
{
  const { st, log } = makeEcon();
  st.rollShop();
  put('shop.roll', snap(st, log));
  st.freeze();
  put('shop.freeze', snap(st, log));
  st.shop.slots[0].sold = true;
  st.rollShop({ keepFrozen: true });
  put('shop.keepFrozen', snap(st, log));
  st.rollShop({ keepFrozen: false });
  put('shop.reroll', snap(st, log));
  st.shop.frozen = true;
  st.clearUnfrozenShop();
  put('shop.clear', snap(st, log));
}

// ---- 升级 ------------------------------------------------------------------------------------------------------------
{
  const { st, log } = makeEcon();
  st.funds = 10;
  st.rollShop();
  log.splice(0);
  put('level.up', st.levelUp());
  put('level.state', snap(st, log));
  st.shop.level = 6;
  put('level.max', st.levelUp());
  st.shop.level = 1; st.funds = 0;
  put('level.noFunds', st.levelUp());
  st.funds = 10; st.m.test = true; st._testShopNext = [];
  put('level.testPending', st.levelUp());
}

// ---- 购买 ------------------------------------------------------------------------------------------------------------
{
  const { st, log } = makeEcon();
  st.shop.slots = [
    { kind: 'chess', id: 'c1', basePrice: 2, frozen: false, sold: false },
    { kind: 'item', id: 'i1', basePrice: 1, frozen: false, sold: false },
    { kind: 'chess', id: 'slot1', basePrice: 0, frozen: false, sold: false },
  ];
  st.shop.layout = { chess: 3, item: 0 };
  st.funds = 5;
  put('buy.chess', st.buy(0));
  put('buy.chessState', snap(st, log));
  put('buy.sold', st.buy(0));
  put('buy.item', st.buy(1));
  put('buy.itemState', snap(st, log));
  put('buy.diy', st.buy(2));
  put('buy.bad', st.buy(9));
  st.funds = 0;
  put('buy.noFunds', st.buy(2));
  while (st.hand.some((p) => p == null)) st.stow(st.newPiece('chess', 'c3'));
  st.funds = 5;
  put('buy.handFull', st.buy(2));
}

// ---- 刷新 ------------------------------------------------------------------------------------------------------------
{
  const { st, log } = makeEcon();
  st.rollShop();
  st.shop.freeRefreshes = 1; st.funds = 0;
  log.splice(0);
  put('refresh.free', st.refresh());
  put('refresh.freeState', snap(st, log));
  st.funds = 2;
  put('refresh.paid', st.refresh());
  put('refresh.paidState', snap(st, log));
  st.funds = 0;
  put('refresh.noFunds', st.refresh());
}

// ---- 冻结切换 --------------------------------------------------------------------------------------------------------
{
  const { st, log } = makeEcon();
  st.rollShop();
  log.splice(0);
  put('freeze.on', st.freeze());
  put('freeze.onState', snap(st, log));
  put('freeze.off', st.freeze());
  put('freeze.offState', snap(st, log));
}

// ---- 出售 ------------------------------------------------------------------------------------------------------------
{
  const { st, log, pool } = makeEcon();
  const p = st.newPiece('chess', 'c1', { poolCopies: 1 });
  p.dir = 'UP';
  st.board.set('10,4', p);
  const it = st.newPiece('item', 'i1');
  p.items.push(it);
  st.board.set('9,4', { uid: st.m.nextUid(), kind: 'token', id: 'tk', count: 1, ownerUid: p.uid });
  log.splice(0);
  put('sell.ok', st.sell(p.uid));
  put('sell.state', snap(st, log));
  put('sell.given', pool.given);
  put('sell.missing', st.sell(999));
  const item2 = st.newPiece('item', 'i1'); st.hand[0] = item2;
  put('sell.item', st.sell(item2.uid));
  const tok = { uid: st.m.nextUid(), kind: 'token', id: 'tk', count: 1, ownerUid: 1 }; st.hand[1] = tok;
  put('sell.token', st.sell(tok.uid));
}

// ---- 测试房间排队商店 ------------------------------------------------------------------------------------------------
{
  const { st, log } = makeEcon({ test: true });
  st._testShopNext = [{ kind: 'chess', id: 'c1' }, { kind: 'chess', id: 'c2' }, { kind: 'item', id: 'i1' }];
  put('test.consume', st._consumeTestShop());
  put('test.state', snap(st, log));
  st._testShopNext = [{ kind: 'item', id: 'i1' }];
  put('test.badShape', st._consumeTestShop());
  st._testShopNext = [{ kind: 'item', id: 'c1' }, { kind: 'chess', id: 'c1' }, { kind: 'item', id: 'i1' }];
  put('test.badKind', st._consumeTestShop());
}

writeFileSync(OUT, JSON.stringify({ items: Object.keys(got).sort().map((name) => ({ name, want: got[name] })) }, null, 1));
console.log('wrote', OUT, Object.keys(got).length, 'items');
