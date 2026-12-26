// tools/dump-matchplayerprep.mjs
//
// server/match/player/prep.js 的对拍（棋子特质并集 / g.reward / Ready / 临时区结算）
// 外加 economy.js 的资金三件套（addFunds / spend / _afterSpend）。
// 方法直接取自真实模块的 prototype，this 是一份按 PlayerState 字段装配的假状态。
// 用法：node tools/dump-matchplayerprep.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchplayerprep.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { PlayerPrep } = await import('../reference/app/server/match/player/prep.js');
const { PlayerBasics } = await import('../reference/app/server/match/player/basics.js');
const { PlayerPieces } = await import('../reference/app/server/match/player/pieces.js');
const { PlayerAcquire } = await import('../reference/app/server/match/player/acquire.js');
const { PlayerEconomy } = await import('../reference/app/server/match/player/economy.js');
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

// ---- 假数据 -----------------------------------------------------------------------------------------------------------
const CHESS = {
  c1: { name: 'C1', bonds: ['b1', 'b2'], trait: { grantsBonds: ['b3'] }, garrisonIds: ['g1'] },
  c2: { name: 'C2', bonds: ['b9'], garrisonIds: ['g2'] },
  c3: { name: 'C3' },
  c1_b: { name: 'C1B', isGolden: true },
  slot1: { name: 'S1', isDiy: true },
  slot1d: { name: 'S1D', isDiy: true, diyFor: 'slot1' },
};
const ITEMS = { i1: { itemType: 'MAGIC' }, 'chess_item_5_08_e_a': { itemType: 'MAGIC' } };

function copyProto(target, proto, only = null) {
  for (const k of Object.getOwnPropertyNames(proto)) {
    if (k === 'constructor') continue;
    if (only && !only.includes(k)) continue;
    const d = Object.getOwnPropertyDescriptor(proto, k);
    if (d.get || d.set) Object.defineProperty(target, k, d);
    else target[k] = proto[k];
  }
}

function makePrep({ isRecon = false, dev = true, round = 3, phase = 'PREP' } = {}) {
  let uid = 0;
  const log = [];
  const pool = {
    given: [],
    take(base, n) { return typeof n === 'number' ? n : 1; },
    give(base, n) { this.given.push([base, n]); return n; },
    left() { return 99; },
    has() { return true; },
  };
  const itemPool = { left() { return 5; }, need() { return 1; }, canGain() { return true; }, owe() { return 0; }, repay() { return 0; } };
  const st = Object.create(PlayerPrep.prototype);
  copyProto(st, PlayerBasics.prototype);
  copyProto(st, PlayerPieces.prototype);
  copyProto(st, PlayerAcquire.prototype);
  copyProto(st, PlayerEconomy.prototype, ['addFunds', 'spend', '_afterSpend']);
  copyProto(st, PlayerPlacement.prototype, ['_returnToken']);
  Object.assign(st, {
    m: {
      phase, round, dev, itemPool,
      chessExcluded: () => false,
      nextUid: () => ++uid,
      dispatch(ps, hook, ctx) { log.push(['dispatch', hook, ctx ? ctx.amount ?? null : null, ctx ? ctx.reason ?? null : null]); },
      toast(ps, kind, msg) { log.push(['toast', kind, msg]); },
      onReadyChanged(ps) { log.push(['ready', !!ps.ready]); },
    },
    gd: {
      isRecon,
      config: { version: { rules: {} } },
      band: () => null,
      chess: (id) => CHESS[id], item: (id) => ITEMS[id], bond: (id) => (id ? { id } : null),
      baseIdOf: (id) => (typeof id === 'string' ? id.replace(/_[ab]$/, '') : id),
      isGolden: (id) => typeof id === 'string' && id.endsWith('_b'),
      mergeCount: () => 3, goldenIdOf: () => null, goldenCopies: 3, itemMergeCount: 2,
      isUnlimitedGiftItem: () => false, placeableTokens: () => [], itemPoolCopies: () => null,
    },
    alive: true, ready: false, prepsEnded: 2, handSize: 10, tempSize: 5,
    hand: new Array(10).fill(null), temp: new Array(5).fill(null), board: new Map(), _tempDue: new Map(),
    funds: 0,
    stats: { fundsGained: 0, gold: 0, merges: 0, itemMerges: 0, gainedChess: 0, buys: 0, sells: 0, refreshes: 0 },
    round: { refreshes: 0, buys: 0, sells: 0, spent: 0, gainedChess: 0, arts: 0 },
    offers: [], counters: {}, personalChoice: null,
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
  st.dirty = () => log.push(['dirty']);
  st.recompute = () => log.push(['recompute']);
  st.releaseItemStock = (it) => log.push(['release', it.uid]);
  st._putTemp = function (i, piece) {
    while (this.temp.length <= i) this.temp.push(null);
    this.temp[i] = piece;
    this._tempDue.set(piece.uid, this.prepsEnded + (this.m.phase === 'PREP' && this.ready ? 1 : 0));
  };
  return { st, log, pool };
}

const snap = (st, log) => ({
  hand: st.hand.map((p) => (p ? [p.uid, p.id, p.count ?? null] : null)),
  temp: st.temp.map((p) => (p ? [p.uid, p.id, p.count ?? null] : null)),
  board: [...st.board.entries()].map(([k, p]) => [k, p.uid, p.id]),
  ready: st.ready, funds: st.funds,
  stats: { gold: st.stats.gold, fundsGained: st.stats.fundsGained },
  round: { spent: st.round.spent },
  offers: st.offers,
  counters: st.counters,
  due: [...st._tempDue.entries()].sort((a, b) => a[0] - b[0]),
  log: log.splice(0),
});

// ---- g.reward --------------------------------------------------------------------------------------------------------
{
  const { st, log } = makePrep({ isRecon: true, round: 4 });
  st.funds = 5;
  st.offers.push({ tier: 1, source: 'merge', label: null, slots: [
    { kind: 'chess', id: 'c1', price: 0, sold: false },
    { kind: 'chess', id: 'slot1', price: 2, sold: false },
  ] });
  put('reward.pick', st.pickReward(0));
  put('reward.state', snap(st, log));
  st.offers.push({ tier: 1, source: 'merge', label: null, slots: [
    { kind: 'chess', id: 'slot1', price: 2, sold: false },   // isDiy 且没有 diyFor
    { kind: 'item', id: 'i1', price: 1, sold: false },
  ] });
  put('reward.diyNoFor', st.pickReward(0));
  put('reward.item', st.pickReward(1));
  put('reward.afterItem', snap(st, log));
  put('reward.noOffer', st.pickReward(0));
  st.offers.push({ tier: 1, source: 'x', label: null, slots: [{ kind: 'chess', id: 'c1', price: 0, sold: true }] });
  put('reward.sold', st.pickReward(0));
  st.offers.length = 0;
  st.offers.push({ tier: 1, source: 'x', label: null, slots: [{ kind: 'chess', id: 'c1', price: 99, sold: false }] });
  put('reward.noFunds', st.pickReward(0));
  while (st.hand.some((p) => p == null)) st.stow(st.newPiece('chess', 'c3'));
  put('reward.handFull', st.pickReward(0));
  st.offers.length = 0;
  st.offers.push({ tier: 1, source: 'x', label: null, slots: [{ kind: 'bond', id: 'b1', price: 0, sold: false }] });
  put('reward.unknownKind', st.pickReward(0));
}

// ---- Cathy 细胞（#677）----------------------------------------------------------------------------------------------
{
  const { st, log } = makePrep({ isRecon: true, round: 4 });
  st.funds = 10;
  st.offers.push({ tier: 1, source: 'band:band_cathy', label: null, slots: [
    { kind: 'item', id: 'chess_item_5_08_e_a', price: 0, sold: false },
    { kind: 'item', id: 'i1', price: 0, sold: false },
  ] });
  st.offers.push({ tier: 1, source: 'band:band_cathy', label: null, slots: [
    { kind: 'item', id: 'chess_item_5_08_e_a', price: 0, sold: false },
    { kind: 'item', id: 'i1', price: 0, sold: false },
  ] });
  put('cathy.pick', st.pickReward(0));
  put('cathy.state', snap(st, log));
}

// ---- Ready -----------------------------------------------------------------------------------------------------------
{
  const { st, log } = makePrep({ isRecon: true, round: 4 });
  put('ready.on', st.setReady(true));
  put('ready.onState', snap(st, log));
  put('ready.same', st.setReady(true));
  put('ready.off', st.setReady(false));
  put('ready.offState', snap(st, log));
  st.temp[0] = st.newPiece('chess', 'c1');
  put('ready.temp', st.setReady(true));
  st.temp[0] = null;
  st.personalChoice = { id: 'x' };
  put('ready.choice', st.setReady(true));
  st.personalChoice = null; st.alive = false;
  put('ready.dead', st.setReady(true));
  st.alive = true; st.m.phase = 'BATTLE';
  put('ready.phase', st.setReady(true));

  const { st: s2, log: l2 } = makePrep({ isRecon: true, round: 4 });
  s2.temp[0] = s2.newPiece('chess', 'c1');
  s2._tempDue.set(s2.temp[0].uid, 5);
  s2.ready = true;
  put('ready.unready', s2.setReady(false));
  put('ready.unreadyState', snap(s2, l2));
}

// ---- 临时区结算 ------------------------------------------------------------------------------------------------------
{
  const { st, log, pool } = makePrep({ isRecon: true, round: 4 });
  const chess = st.newPiece('chess', 'c1', { poolCopies: 2 });
  const it = st.newPiece('item', 'i1');
  const tok = { uid: st.m.nextUid(), kind: 'token', id: 'tk', count: 1, ownerUid: 999 };
  const future = st.newPiece('chess', 'c3');
  st.temp[0] = chess; st.temp[1] = it; st.temp[2] = tok; st.temp[3] = future;
  const item = st.newPiece('item', 'i1');
  chess.items.push(item);
  st._tempDue.set(chess.uid, 2);
  st._tempDue.set(it.uid, 2);
  st._tempDue.set(tok.uid, 2);
  st._tempDue.set(future.uid, 5);
  log.splice(0);
  st.resolveTemp();
  put('temp.state', snap(st, log));
  put('temp.given', pool.given);
}

// ---- 资金 ------------------------------------------------------------------------------------------------------------
{
  const { st, log } = makePrep({ isRecon: true, round: 4 });
  put('funds.add', [st.addFunds(2.7), st.funds]);
  put('funds.neg', [st.addFunds(-5), st.funds]);
  put('funds.bad', [st.addFunds(0), st.addFunds(Infinity), st.funds]);
  st.funds = 5;
  put('funds.spend', [st.spend(3), st.funds, st.stats.gold, st.round.spent]);
  put('funds.spendBad', [st.spend(99), st.funds]);
  st.stats.gold = 3;
  log.splice(0);
  st._afterSpend(2, 'buy');
  st._afterSpend(0, 'buy');
  put('funds.after', log.splice(0));
}

writeFileSync(OUT, JSON.stringify({ items: Object.keys(got).sort().map((name) => ({ name, want: got[name] })) }, null, 1));
console.log('wrote', OUT, Object.keys(got).length, 'items');
