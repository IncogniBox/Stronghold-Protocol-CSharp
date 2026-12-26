// tools/dump-matcheffectctx.mjs
//
// server/match/effectsMeta.js 的 makeCtx 对拍（第 627 批）：
// 读面 / 计数 / 经济 / 价格 / 消息 / 队友（预览路的守卫由 matchpreviewcontext 单独覆盖）。
// 用法：node tools/dump-matcheffectctx.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matcheffectctx.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { PlayerState } = await import('../reference/app/server/match/PlayerState.js');
const { makeCtx } = await import('../reference/app/server/match/effectsMeta.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
const { SharedPool, SharedItemPool } = await import('../reference/app/server/match/pool.js');
const { createRng } = await import('../reference/app/server/sim/rng.js');
const S = await import('../reference/app/server/match/match/spDraft.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'), garrisons: read('garrisons.json'),
  choices: read('choices.json'),
}, 'mode_multi_hard');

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
  if (v instanceof Map) return canon(Object.fromEntries(v));
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const items = [];
const probes = [];
const put = (name, value) => { items.push({ name, want: canon(value) }); probes.push({ name }); };

const noop = () => {};
let logLines = [], toasts = [], tickers = [], tickerFors = [], garrisonCalls = [];
let bountyCalls = [], offerBCalls = [];
const itemPool = new SharedItemPool(gd, () => []);
const piecePool = new SharedPool(gd);
const m = {
  gd, round: 7, phase: 'PREP', modeId: 'mode_multi_hard', difficulty: 'HARD', isSolo: false, roomCode: 'TEST',
  rngMeta: createRng(1234),
  log: { info: (msg) => logLines.push(msg), warn: noop, error: noop },
  order: [],
  teamMedicGranted: () => true,
  players: new Map(),
  alivePlayers() { return [...this.players.values()].filter((p) => p.alive); },
  toast(ps, kind, text) { toasts.push([ps.playerId, kind, text]); },
  tickerText: (text) => tickers.push(text),
  tickerFor(key, args, opts) { tickerFors.push([key, args, opts ? opts.to : null]); },
  dispatcher: {
    triggerGarrisons(ps, piece, eventType, opts) {
      garrisonCalls.push([ps.playerId, piece.uid, eventType, opts.asPiece ? opts.asPiece.uid : null, opts.triggeredBy]);
      return 2;
    },
  },
  addBounty(ps, card) { bountyCalls.push([ps.playerId, card]); return 'bounty_x'; },
  offerBountyChoice(ps, cards, sourceItemId) {
    offerBCalls.push([ps.playerId, cards, sourceItemId]);
    return { ok: true, tag: 'ob' };
  },
  dispatch: noop, dispatchItem: noop, markPrivate: noop, nextUid: () => 100,
  deployFieldOf: () => null, bossAreaOf: () => ({ index: -1 }), deployMapFor: () => new Map(),
  deployLayoutOf: () => null, rules: null, behaviour: null, dev: false, sendTo: noop,
  chessExcluded: () => false, bondChoice: null,
  pool: piecePool, itemPool,
};
// makeCtx 的 rollItem / rollPool 走 `m.rollItemId` / `m.rollPool`（spDraft 混入的实例方法）
m.rollItemId = S.MatchSpDraft.prototype.rollItemId.bind(m);
m.rollPool = S.MatchSpDraft.prototype.rollPool.bind(m);

let uid = 1;
const piece = (id, over = {}) => ({ kind: 'chess', id, uid: uid++, items: [], ...over });
const mkPs = (id = 'p0', seat = 0) => {
  const ps = new PlayerState(m, { seat, playerId: id, name: id.toUpperCase(), isBot: true, connected: true });
  m.players.set(id, ps);
  return ps;
};
const handPut = (ps, p) => { ps.hand[ps.hand.indexOf(null)] = p; };

const seed = (ps) => {
  uid = 1;
  ps.board.set('10,4', piece('chess_char_1_01_a'));
  handPut(ps, piece('chess_char_1_03_a'));
  handPut(ps, piece('chess_item_1_01_e_a', { kind: 'item' }));
  ps.temp[0] = piece('chess_char_1_02_a');
  ps.shop.level = 3;
  ps.shop.slots = [
    { kind: 'chess', id: 'chess_char_1_01_a', basePrice: 2, sold: false, frozen: true },
    { kind: 'item', id: 'chess_item_1_01_e_a', basePrice: 2, sold: true, frozen: false },
    null,
  ];
  ps.stats = { a: 1 };
  ps.round = { b: 2 };
  ps.layers = { yanShip: 3 };
  ps.recompute();
};

const src = { kind: 'band', key: 'band_bldsk' };

// 本批覆盖的 ctx 成员（棋子 / 效果 / 悬赏那几组留到下一批）
const BATCH_KEYS = [
  'hook', 'source', 'playerId', 'seat', 'name', 'round', 'phase', 'modeId', 'difficulty', 'isSolo', 'isCoop',
  'data', 'gd', 'rng', 'log',
  'funds', 'lp', 'alive', 'bandId', 'teamMedicGranted', 'shopLevel', 'bond', 'bonds', 'bondActive', 'bondCount',
  'layers', 'board', 'hand', 'temp', 'piece', 'pieceAt', 'chessRecord', 'pieceBonds', 'garrisonsOf', 'stats',
  'roundStats', 'shopSlots',
  'counter', 'setCounter', 'incCounter', 'pieceCounter', 'incPieceCounter',
  'addFunds', 'addPendingFunds', 'spendFunds', 'grantFreeRefresh', 'modifyPrice', 'setPrice', 'addLayers',
  'toast', 'ticker', 'teammates', 'player',
];

// ---- base ---------------------------------------------------------------------------------------
{
  logLines = [];
  m.rngMeta = { tag: 'meta-rng' };   // 类型探针用普通对象（C# 侧的 Rng 是类、不是可调用函数）
  const ps = mkPs(); seed(ps);
  const c = makeCtx(m, ps, src, 'onPrepStart', null);
  c.log('hello');
  put('base', {
    hook: c.hook, playerId: c.playerId, seat: c.seat, name: c.name, round: c.round, phase: c.phase,
    modeId: c.modeId, difficulty: c.difficulty, isSolo: c.isSolo, isCoop: c.isCoop,
    dataIsRaw: c.data === gd.raw, gdSame: c.gd === gd, rngSame: c.rng === m.rngMeta,
    sourceSame: c.source === src, logType: typeof c.log, logLine: logLines.slice(-1)[0],
    hasAll: BATCH_KEYS.every((k) => k in c),
    types: Object.fromEntries(BATCH_KEYS.map((k) => [k, typeof c[k]])),
  });
}

// ---- reads --------------------------------------------------------------------------------------
{
  const ps = mkPs('p0', 0); seed(ps);
  ps.funds = 7; ps.lp = 12; ps.bandId = 'band_bldsk';
  const c = makeCtx(m, ps, src, 'onPrepStart', null);
  put('reads', {
    funds: c.funds(), lp: c.lp(), alive: c.alive(), bandId: c.bandId(),
    medic: c.teamMedicGranted(), shopLevel: c.shopLevel(),
    bondNull: c.bond('no_such') === null,
    bondActive: c.bondActive('yanShip'), bondCount: c.bondCount('yanShip'),
    layers: c.layers('yanShip'), layersMissing: c.layers('no_such'),
    bondsKeys: Object.keys(c.bonds()).length,
  });
}

// ---- board / hand / temp / piece / garrisons / stats / shopSlots ---------------------------------
{
  const ps = mkPs(); seed(ps);
  const c = makeCtx(m, ps, src, 'onPrepStart', null);
  put('views', {
    board: c.board(), hand: c.hand(), temp: c.temp(),
    pieceBoard: c.piece(1), pieceHand: c.piece(2), pieceItem: c.piece(3),
    pieceAt: c.pieceAt(10, 4), pieceAtBad: c.pieceAt(1.5, 2) === null,
    record: c.chessRecord('chess_char_1_01_a').name,
    pieceBonds: c.pieceBonds(1),
    garrisons: c.garrisonsOf(1),
    stats: c.stats(), roundStats: c.roundStats(), slots: c.shopSlots(),
  });
}

// ---- counters -----------------------------------------------------------------------------------
{
  const ps = mkPs(); seed(ps);
  const c = makeCtx(m, ps, src, 'onGain', null);
  put('counters', {
    zero: c.counter('k'), set: c.setCounter('k', 4), get: c.counter('k'),
    inc: c.incCounter('k'), inc3: c.incCounter('k', 3),
    pieceZero: c.pieceCounter(1, 'x'), pieceInc: c.incPieceCounter(1, 'x'), pieceGet: c.pieceCounter(1, 'x'),
  });
}

// ---- economy ------------------------------------------------------------------------------------
{
  const ps = mkPs(); seed(ps);
  ps.funds = 3; ps.pendingFunds = 2; ps.lp = 1;
  const c = makeCtx(m, ps, src, 'onIncome', null);
  put('economy', {
    add: c.addFunds(4), funds: c.funds(),
    pending: c.addPendingFunds(3), pendingField: ps.pendingFunds,
    spendNo: c.spendFunds(100), spendYes: c.spendFunds(2), fundsAfter: c.funds(),
    free: c.grantFreeRefresh(), freeAfter: c.grantFreeRefresh(2),
  });
}

// ---- price --------------------------------------------------------------------------------------
{
  const ps = mkPs(); seed(ps);
  const ev = { price: 5 };
  const c = makeCtx(m, ps, src, 'onPrice', ev);
  const ev2 = { price: 5 };
  const c2 = makeCtx(m, ps, src, 'onBuy', ev2);
  put('price', {
    mod: c.modifyPrice(-2), price: ev.price, set: c.setPrice(9), price2: ev.price,
    offMod: c2.modifyPrice(3), offPrice: ev2.price,
  });
}

// ---- layers -------------------------------------------------------------------------------------
{
  const ps = mkPs(); seed(ps);
  const c = makeCtx(m, ps, { kind: 'band', key: 'k' }, 'onPrepStart', null);
  put('layers', {
    add: c.addLayers('yanShip', 2), value: c.layers('yanShip'),
    missing: c.addLayers('no_such', 2),
  });
}

// ---- messaging ----------------------------------------------------------------------------------
{
  toasts = []; tickers = [];
  const ps = mkPs(); seed(ps);
  const c = makeCtx(m, ps, src, 'onBuy', null);
  c.toast('hi');
  c.toast({ msgid: 'x' }, 'warn');
  c.ticker('t');
  put('messaging', { toasts: toasts.slice(), tickers: tickers.slice() });
}

// ---- team ---------------------------------------------------------------------------------------
{
  m.players = new Map();
  const ps0 = mkPs('p0', 0); seed(ps0);
  const ps1 = mkPs('p1', 1); seed(ps1);
  const c = makeCtx(m, ps0, src, 'onRoundStart', null);
  const mates = c.teammates();
  const self = c.player('p0');
  const mate = c.player('p1');
  ps1.alive = false;
  put('team', {
    n: mates.length, id: mates[0].playerId, name: mates[0].name,
    self: self.playerId, mate: mate.playerId,
    missing: c.player('nobody') === null, deadNull: c.player('p1') === null,
  });
}

// ---- 棋子写入口 ---------------------------------------------------------------------------------
{
  const ps = mkPs(); seed(ps);
  const c = makeCtx(m, ps, src, 'onBuy', null);
  toasts = [];
  const granted = c.grantChess('chess_char_1_03_a');
  const grantedSilent = c.grantChess('chess_char_1_02_a', { toast: false });
  const item = c.grantItem('chess_item_1_01_e_a', { toast: false });
  put('writes', {
    granted: granted ? [granted.kind, granted.id, granted.uid] : null,
    grantedSilent: grantedSilent ? [grantedSilent.id] : null,
    item: item ? [item.kind, item.id, item.golden] : null,
    toasts: toasts.map((t) => [t[1], t[2]]),
    hand: c.hand().filter(Boolean).map((p) => [p.kind, p.id]),
  });
}

// ---- 抽签 ---------------------------------------------------------------------------------------
{
  const ps = mkPs(); seed(ps);
  m.rngMeta = createRng(4321);
  const c = makeCtx(m, ps, src, 'onBuy', null);
  put('rolls', {
    chess: c.rollChess({ tier: 1 }),
    chessMax: c.rollChess({ maxTier: 3, bond: 'lateranoShip' }),
    item: c.rollItem({ tier: 2 }),
    poolEquip: c.rollPool('pool_equip_shop_1', {}),
    poolChess: c.rollPool('pool_chess_glady', {}),
    poolMissing: c.rollPool('nope', {}),
  });
}

// ---- 触发 / 变形 / 装备 / 销毁 / 报价 / 槽位 / 上限 ------------------------------------------------
{
  const ps = mkPs(); seed(ps);
  const c = makeCtx(m, ps, src, 'onBuy', null);
  garrisonCalls = [];
  const n = c.triggerGarrisons(1, 'SERVER_GAIN');
  const transformed = c.transform(1, 'chess_char_1_02_a');
  const upgraded = c.upgradeItem(3);
  const equipped = c.equipDirect(3, 2);
  const promoted = c.promote(2);
  const offerC = c.offerChess(['chess_char_1_01_a', 'chess_char_1_02_a']);
  const offerI = c.offerItems(['chess_item_1_01_e_a']);
  const slot = c.setShopSlot(0, { kind: 'item', id: 'chess_item_1_02_e_a', price: 3.5, frozen: true });
  const cap = c.addDeployCap(2);
  const capMin = c.setDeployCapAtLeast(11);
  c.setBondCountBonus('yanShip', 2);
  c.setDeviceActive('dev1', true);
  c.setTileOverride(3, 4, 'none');
  const destroyed = c.destroyPiece(2);
  put('writes2', {
    n, garrisonCalls,
    transformed: transformed ? [transformed.kind, transformed.id] : null,
    board: c.board(), upgraded, equipped,
    itemArea: c.piece(3) ? c.piece(3).area : null,
    promoted,
    offerC, offerI, offers: ps.offers.length,
    slot: c.shopSlots()[0], cap, capMin,
    bondCount: c.bondCount('yanShip'),
    device: ps.deviceOverrides.dev1, tile: ps.tileOverrides['3,4'],
    destroyed,
    hand: c.hand().filter(Boolean).map((p) => [p.kind, p.id]),
  });
}

// ---- 效果 / 悬赏 ---------------------------------------------------------------------------------
{
  const ps = mkPs(); seed(ps);
  const c = makeCtx(m, ps, src, 'onBuy', null);
  bountyCalls = []; offerBCalls = [];
  const e1 = c.addEffect({ id: 'e1', name: 'E', desc: 'D' });
  const e2 = c.addEffect({ id: 'e1', counter: 3 });
  const got = c.effect('e1');
  const setC = c.setEffectCounter('e1', 7);
  const removed = c.removeEffect('e1');
  const missing = c.removeEffect('e1');
  const card = { enemyKey: 'enemy_1422_lrsldr', coin: 3, name: 'B', tier: 1, count: 1 };
  const b = c.addBounty(card);
  const ob = c.offerBountyChoice([{ id: 'c1' }, { id: 'c2' }], 'src_item');
  put('effects', {
    e1: [e1.iconKind, e1.battle, e1.name, e1.desc],
    e2: [e2.counter], mergedSame: e1 === e2,
    got: got ? [got.id, got.counter] : null,
    setC, removed, missing, b, ob,
    bountyCalls, offerBCalls,
    effectsLeft: ps.effects.length,
  });
}

// ---- giftTicker ---------------------------------------------------------------------------------
{
  const ps = mkPs(); seed(ps);
  const c = makeCtx(m, ps, src, 'onBuy', null);
  tickerFors = [];
  c.giftTicker('Bob', 'chess_char_1_01_a');
  put('gift', { calls: tickerFors });
}

// ---- preview 守卫 -------------------------------------------------------------------------------
{
  const ps = mkPs(); seed(ps);
  const prev = { rng: { tag: 'preview-rng' }, data: new Map(), players: new Map([['p0', ps]]) };
  const c = makeCtx(m, ps, src, 'onBattleStart', { preview: true }, prev);
  const handBefore = ps.hand.filter(Boolean).length;
  const grant = c.grantChess('chess_char_1_03_a');
  put('preview', {
    guardGd: c.gd !== gd, dataIsRaw: c.data === c.gd.raw, notLive: c.data !== gd.raw,
    rng: c.rng === prev.rng,
    funds: c.funds(),
    noopType: typeof c.setCounter, noopRet: c.setCounter('k', 5) === undefined,
    counterAfter: ps.counters.k === undefined,
    bondsType: Array.isArray(c.pieceBonds(1)),
    grantNoop: grant === undefined, handSame: ps.hand.filter(Boolean).length === handBefore,
    hasAll: BATCH_KEYS.every((k) => k in c),
  });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matcheffectctx: ' + items.length + ' items -> ' + OUT);
