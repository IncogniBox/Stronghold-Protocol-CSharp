// tools/dump-matchplayerround.mjs
//
// server/match/player/round.js 的对拍（startRound / endPrep / eliminate / recompute / bondsView / battleInput）。
// 用法：node tools/dump-matchplayerround.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchplayerround.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const U = (p) => pathToFileURL(resolve(ROOT, '..', '..', '上游', 'v0.4.2', p)).href;

const { PlayerRound } = await import(U('server/match/player/round.js'));
const { PlayerBasics } = await import(U('server/match/player/basics.js'));
const { PlayerPieces } = await import(U('server/match/player/pieces.js'));
const { PlayerPlacement } = await import(U('server/match/player/placement.js'));
const { PlayerEconomy } = await import(U('server/match/player/economy.js'));
const { PlayerPrep } = await import(U('server/match/player/prep.js'));
const { PlayerItems } = await import(U('server/match/player/items.js'));
const { PlayerAcquire } = await import(U('server/match/player/acquire.js'));
const { PlayerViews } = await import(U('server/match/player/views.js'));
const { SharedPool } = await import(U('server/match/pool.js'));
const { createRng } = await import(U('server/sim/rng.js'));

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
const BONDS = { b1: { thresholds: [2] }, b2: { thresholds: [1] } };
const CHESS = {
  c1: { baseId: 'c1', charId: 'ch1', bonds: ['b1'], skills: [{ index: 1, isDefault: true }] },
  c2: { baseId: 'c2', charId: 'ch2', bonds: ['b1'] },
  c3: { baseId: 'c3', charId: 'ch3', bonds: ['b2'], rangeGrid: [[0, 1]] },
  c4: { baseId: 'c4', charId: 'ch4', bonds: [] },
  c5: { baseId: 'c5', charId: 'ch5', bonds: ['b1'], garrisonIds: ['g1'] },
  s1: { baseId: 's1', chessId: 's1', charId: 'chs', bonds: [] },
  d1: { baseId: 'd1', isDiy: true, bonds: [] },
};
const STANDIN = { s1: { chessId: 's1', baseId: 's1', charId: 'chs', bonds: [] } };
const ITEMS = { e1: { itemType: 'EQUIP' }, a1: { itemType: 'MAGIC' } };
const TOKENS = { tk: { name: 'TK', ownerRange: true }, plain: { name: 'P' } };
const MAP = new Map([['10,4', 'melee'], ['10,5', 'melee'], ['11,7', 'melee'], ['11,8', 'melee'], ['11,9', 'melee']]);
const GD = {
  bondIds: ['b1', 'b2'], modeInactiveBonds: new Set(), modeId: 'official',
  config: { version: { id: 'test', rules: {} }, modes: {} },
  bond: (id) => BONDS[id] ?? null,
  band: () => null,
  chess: (id) => CHESS[id], item: (id) => ITEMS[id], token: (id) => TOKENS[id],
  garrison: (id) => (id === 'g1'
    ? { effectKey: 'act3autochess_gar_effect_switchcharinhand[trigger]' } : null),
  standIn: (id) => STANDIN[id] ?? null,
  baseIdOf: (id) => (typeof id === 'string' ? id.replace(/_[ab]$/, '') : id),
  isGolden: (id) => typeof id === 'string' && id.endsWith('_b'),
  income: () => 5,
  leftoverKeptBands: [],
  visibleChess: ['c1', 'c2', 'c3', 'c4'],
  poolCopies: () => 3,
  tierOf: () => 1,
  shopItemsByTier: { 1: ['e1'], 2: [], 3: [], 4: [], 5: [], 6: [] },
  shopSlots: () => ({ chess: 2, item: 1 }),
  chessPrice: () => 2, itemPrice: () => 1, supportPrice: () => null,
  sellPrice: () => 3, refreshPrice: 1, upgradeBase: () => 3, maxShopLevel: 6, tier7Share: 0.05,
  mergeCount: () => 3, goldenIdOf: () => null, goldenCopies: 3, itemMergeCount: 2,
  isUnlimitedGiftItem: () => false,
  placeableTokens: (id) => (id === 'c1' ? [{ tokenId: 'tk', count: 1 }] : []),
  equipCapacity: (items, extra = null) => 2 + (items || []).length + (extra ? 1 : 0),
  maxArtsPerRound: 2,
  isSupportChess: () => false, checkSupport: () => ({ ok: true, entries: [] }),
  itemPoolCopies: () => null,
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

function makeRound({ leftover = [] } = {}) {
  let uid = 0;
  const log = [];
  const itemPool = { left() { return 5; }, need() { return 1; }, canGain() { return true; }, owe() { return 0; }, repay() { return 0; }, pick(rng, ids) { return ids[Math.floor(rng() * ids.length)]; } };
  const pool = new SharedPool(GD);
  const st = Object.create(PlayerRound.prototype);
  copyProto(st, PlayerBasics.prototype);
  copyProto(st, PlayerPieces.prototype);
  copyProto(st, PlayerPlacement.prototype);
  copyProto(st, PlayerEconomy.prototype);
  copyProto(st, PlayerPrep.prototype);
  copyProto(st, PlayerItems.prototype);
  copyProto(st, PlayerAcquire.prototype);
  copyProto(st, PlayerViews.prototype);
  Object.assign(st, {
    m: {
      phase: 'PREP', round: 1, gd: GD, players: new Map(), rngShop: createRng(321), pool, itemPool,
      rules: undefined, behaviour: null, roomCode: 'R1',
      nextUid: () => ++uid,
      deployFieldOf: () => 'normal',
      bossAreaOf: () => ({ index: 0 }),
      deployMapFor: () => MAP,
      dispatch(ps, hook, ctx) { log.push(['dispatch', hook, ctx ? (ctx.bondId ?? null) : null]); },
      dispatchItem(ps, item, holder, hook, ev) { log.push(['item', hook]); },
      markPrivate() { log.push(['dirty']); },
      toast(ps, kind, msg) { log.push(['toast', kind, msg]); },
      sendTo() {},
      tickerFor() {},
      onReadyChanged() {},
      warn() {},
    },
    gd: GD,
    playerId: 'p1', seat: 0, alive: true, ready: false, prepsEnded: 2, handSize: 10, tempSize: 5,
    hand: new Array(10).fill(null), temp: new Array(5).fill(null), board: new Map(), _tempDue: new Map(),
    funds: 0, pendingFunds: 0, bandId: null,
    stats: { fundsGained: 0, gold: 0, merges: 0, itemMerges: 0, gainedChess: 0, buys: 0, sells: 0, refreshes: 0, itemsEquipped: 0, dmgDealt: 0, kills: 0, leaks: 0 },
    round: { refreshes: 0, buys: 0, sells: 0, spent: 0, gainedChess: 0, arts: 0 },
    offers: [], counters: {}, reconTraining: [], effects: [], layers: {}, bonds: {}, support: [], supportGranted: [],
    bounties: [], personalChoice: null, pendingLayerGains: null, bondCountBonus: {}, removedBonds: null,
    shop: { level: 1, upgradePrice: 3, slots: [], frozen: true, freeRefreshes: 0 },
    _deployMap: null, _deployField: undefined, _deployArea: -1, _legalityStale: false,
    loadout: {}, ops: { ch1: { potential: 5, cultivate: 3 } }, skins: { ch1: 'skinA' }, standIns: [], _standInSet: new Set(),
    deviceOverrides: { d: true }, tileOverrides: {}, diy: {},
    _onEquipMutate: null,
  });
  Object.defineProperty(st, 'tempEmpty', { get() { return this.temp.every((p) => !p); } });
  Object.defineProperty(st, 'deployCount', { get() { return [...this.board.values()].filter((p) => p.kind === 'chess').length; } });
  Object.defineProperty(st, 'deployCap', { get() { return 8; } });
  st.fieldRecord = (r) => r;
  st.loadoutFor = PlayerBasics.prototype.loadoutFor;
  st.diyPickOf = (id) => (id === 'd1' ? { charId: 'chd', skillIndex: 2, uniEquipId: 'modd' } : null);
  st.poolOf = () => ({ take(b, n) { return n; }, give() { return 0; }, left() { return 99; }, has() { return true; } });
  st.mainPool = () => pool;
  st.diyRollEntries = () => [];
  st.releaseItemStock = (it) => log.push(['release', it ? it.uid : null]);
  st._putTemp = function (i, piece) {
    while (this.temp.length <= i) this.temp.push(null);
    this.temp[i] = piece;
    this._tempDue.set(piece.uid, this.prepsEnded + (this.m.phase === 'PREP' && this.ready ? 1 : 0));
  };
  const origDispatch = st.m.dispatch;
  st.m.dispatch = (ps, hook, ctx) => {
    if (hook === 'onIncome') { ctx.income = 6; }
    origDispatch(ps, hook, ctx);
  };
  st.m.players.set('p1', st);
  st.gd = Object.assign(Object.create(GD), { leftoverKeptBands: leftover });
  st.m.gd = st.gd;
  return { st, log, pool };
}

const snap = (st, log) => ({
  funds: st.funds, pending: st.pendingFunds, ready: st.ready, preps: st.prepsEnded,
  round: st.round, shop: st.shop,
  hand: st.hand.map((p) => (p ? [p.uid, p.id, p.count ?? null] : null)),
  temp: st.temp.map((p) => (p ? [p.uid, p.id, p.count ?? null] : null)),
  board: [...st.board.entries()].map(([k, p]) => [k, p.uid, p.id]),
  due: [...st._tempDue.entries()].sort((a, b) => a[0] - b[0]),
  bonds: st.bonds,
  log: log.splice(0),
});
const mk = (st, id, extra = {}) => st.newPiece('chess', id, extra);

// ---- startRound -----------------------------------------------------------------------------------------------------
{
  const { st, log } = makeRound();
  st.pendingFunds = 2;
  st.shop.upgradePrice = 3;
  st.board.set('10,4', mk(st, 'c1'));
  st.shop.slots = [{ kind: 'chess', id: 'c1', basePrice: 2, frozen: true, sold: false }, null, null];
  log.splice(0);
  st.startRound(2);
  put('start.round2', snap(st, log));
}

// ---- endPrep --------------------------------------------------------------------------------------------------------
{
  const { st, log } = makeRound();
  const p = mk(st, 'c1'); st.temp[0] = p; st._tempDue.set(p.uid, 2);
  st.shop.slots = [{ kind: 'chess', id: 'c1', basePrice: 2, frozen: false, sold: false }];
  st.funds = 9;
  log.splice(0);
  st.endPrep();
  put('endPrep.done', snap(st, log));

  const { st: sk, log: lk } = makeRound({ leftover: ['keep'] });
  sk.bandId = 'keep'; sk.funds = 7;
  lk.splice(0);
  sk.endPrep();
  put('endPrep.kept', snap(sk, lk));
}

// ---- eliminate ------------------------------------------------------------------------------------------------------
{
  const { st, log } = makeRound();
  const p = mk(st, 'c1'); st.board.set('10,4', p);
  const it = st.newPiece('item', 'e1'); p.items.push(it);
  st.hand[0] = mk(st, 'c2');
  st.temp[0] = st.newPiece('item', 'e1');
  st.offers.push({ tier: 1, source: 'x', label: null, slots: [] });
  log.splice(0);
  st.eliminate(4);
  put('eliminate.state', snap(st, log));
}

// ---- recompute ------------------------------------------------------------------------------------------------------
{
  const { st, log } = makeRound();
  const a = mk(st, 'c1'); st.board.set('10,4', a);
  const b = mk(st, 'c2'); st.board.set('10,5', b);
  const tok = st.newPiece('token', 'plain', { ownerUid: a.uid }); st.board.set('11,7', tok);
  st.hand[0] = null; st.temp[0] = mk(st, 'c4');
  st.bonds = { b1: { count: 0, active: false, tier: 0, layers: 0 } };
  log.splice(0);
  st.recompute();
  put('recompute.state', snap(st, log));
}

// ---- 合法性失效 / 越界召唤物 -----------------------------------------------------------------------------------------
{
  const { st, log } = makeRound();
  const owner = mk(st, 'c3'); st.board.set('11,7', owner); owner.dir = 'RIGHT';
  const own = { uid: st.m.nextUid(), kind: 'token', id: 'tk', count: 1, ownerUid: owner.uid };
  st.board.set('11,8', own);
  const far = { uid: st.m.nextUid(), kind: 'token', id: 'tk', count: 1, ownerUid: owner.uid };
  st.board.set('10,4', far);   // 不在主人范围（11,8）
  const evicted = mk(st, 'c1'); st.board.set('11,9', evicted);
  st._deployMap = null; st._legalityStale = true;
  log.splice(0);
  st.recompute();
  put('recompute.stale', snap(st, log));
}

// ---- bondsView / activatedLayers ------------------------------------------------------------------------------------
{
  const { st } = makeRound();
  st.bonds = { b1: { count: 2, active: true, tier: 1, layers: 2 } };
  st.pendingLayerGains = { b1: 2 };
  put('bonds.view', st.bondsView());
  put('bonds.activated', st.activatedLayers());
}

// ---- battleInput ----------------------------------------------------------------------------------------------------
{
  const { st } = makeRound();
  const a = mk(st, 'c1'); a.dir = 'UP';
  a.items.push(st.newPiece('item', 'e1'));
  a.meta.data = { foo: 1 };
  st.board.set('10,4', a);
  const s = mk(st, 's1'); st.board.set('10,5', s);
  st.standIns = ['s1']; st._standInSet = new Set(['s1']);
  const d = mk(st, 'd1'); st.board.set('11,7', d);
  const c = mk(st, 'c4'); st.board.set('11,8', c);
  const tok = st.newPiece('token', 'plain', { ownerUid: a.uid });
  st.board.set('11,9', tok);
  st.effects = [
    { id: 'e1', key: 'k', iconKind: 'band', params: { x: 1 }, counter: 2, data: { y: 1 }, battle: true },
    { id: 'e2', battle: false },
  ];
  st.deviceOverrides = { dev1: true };
  st.bonds = { b1: { count: 2, active: true, tier: 1, layers: 1 } };
  st.pendingLayerGains = { b1: 1 };
  const carry = new Map([[a.uid, { sp: 3 }], [tok.uid, { sp: 1 }]]);
  put('battle.input', st.battleInput({ side: 'R', colOffset: 1, carry }));
  put('battle.reached', st.battleInput({ reached: true }).bonds);

  // 规程 bench：棋盘上有换人守卫 + 手牌棋子 ⇒ battleInput 带整备区。
  const { st: sb } = makeRound();
  sb.board.set('10,4', mk(sb, 'c5'));
  const bh1 = mk(sb, 'c1'); bh1.dir = 'LEFT'; bh1.items.push(sb.newPiece('item', 'e1'));
  sb.hand[0] = bh1;
  sb.hand[1] = mk(sb, 'c2');
  put('battle.bench', sb.battleInput().bench);
}

// ---- reconChainEntry：0.4 已整块删除（侦察 / 特训随模式一起退场）----------------------------------------------

writeFileSync(OUT, JSON.stringify({ items: Object.keys(got).sort().map((name) => ({ name, want: got[name] })) }, null, 1));
console.log('wrote', OUT, Object.keys(got).length, 'items');
