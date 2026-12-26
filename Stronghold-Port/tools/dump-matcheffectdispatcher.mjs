// tools/dump-matcheffectdispatcher.mjs
//
// server/match/effectsMeta.js 的 EffectDispatcher 对拍（第 629 批）：
// 派发顺序 / onPrice 先跑 / onGain 的投资人重复 / onRefresh 快照 / 装备专属钩子 / 被淘汰者 / 触发特质 /
// runKey / 深度上限 / 错误槽 / 预览隔离。
// 用法：node tools/dump-matcheffectdispatcher.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matcheffectdispatcher.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const E = await import('../reference/app/server/match/effectsMeta.js');
const EXT = await import('../reference/app/server/sim/content/extensions.js');
const { PlayerState } = await import('../reference/app/server/match/PlayerState.js');
const { GameData, itemKey } = await import('../reference/app/server/match/gamedata.js');
const { SharedPool, SharedItemPool } = await import('../reference/app/server/match/pool.js');
const { createRng } = await import('../reference/app/server/sim/rng.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'), garrisons: read('garrisons.json'),
  choices: read('choices.json'),
}, 'mode_multi_hard');

// 注入两条 operatorTrait（正式数据里没有；charId 取自 3_01_a）：非精锐档 funds+1，精锐档 funds+10（不跑）
const traitChar = gd.chess('chess_char_3_01_a').charId;
gd.raw.garrisons.g_disp = {
  garrisonId: 'g_disp',
  operatorTrait: { charId: traitChar, elite: false, pluginId: 'fx',
    spec: { meta: { on: [{ when: 'roundStart', do: [{ funds: { amount: 1 } }] }] } } },
};
gd.raw.garrisons.g_disp_elite = {
  garrisonId: 'g_disp_elite',
  operatorTrait: { charId: traitChar, elite: true, pluginId: 'fx',
    spec: { meta: { on: [{ when: 'roundStart', do: [{ funds: { amount: 10 } }] }] } } },
};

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
const items = [];
const probes = [];
const put = (name, value) => { items.push({ name, want: canon(value) }); probes.push({ name }); };

const noop = () => {};
let calls = [], warnings = [], reports = [], growCalls = 0, toasts = [];
const itemPool = new SharedItemPool(gd, () => []);
const piecePool = new SharedPool(gd);
const m = {
  gd, round: 7, roomCode: 'TEST', rngMeta: createRng(5), phase: 'PREP',
  teamMedicGranted: () => true,
  log: { info: noop, warn: (msg) => warnings.push(msg), error: (msg) => reports.push(msg) },
  players: new Map(), alivePlayers() { return [...this.players.values()]; },
  dispatchItem: noop, dispatch: noop, markPrivate: noop, markPublic: noop,
  nextUid: () => 100, deployFieldOf: () => null, bossAreaOf: () => ({ index: -1 }),
  deployMapFor: () => new Map(), deployLayoutOf: () => null, sendTo: noop,
  chessExcluded: () => false,
  toast(ps, kind, text) { toasts.push([ps.playerId, kind, text]); },
  pool: piecePool, itemPool, rules: null, behaviour: null, dev: false,
};

const rec = (label) => (ctx, ev) => {
  const src = ctx.source || {};
  calls.push([
    label, ctx.hook, ctx.playerId, src.kind, src.key ?? null, src.bondId ?? null, src.where ?? null,
    src.piece ? src.piece.uid : null,
    ev && ev.tag !== undefined ? ev.tag : null,
    ctx.gd === gd ? 'live' : 'view',
    ctx.rng === m.rngMeta ? 'live' : 'other',
  ]);
};
const HOOKS = ['onRoundStart', 'onGain', 'onSold', 'onRefresh', 'onPrice', 'onGainItem',
  'onEquip', 'onArt', 'onDestroy', 'onChoicePick'];
const H = (label) => Object.fromEntries(HOOKS.map((h) => [h, rec(label)]));

const reg = new E.MetaRegistry();
reg.global('g1', H('global1'));
reg.global('g2', H('global2'));
reg.band('band_bldsk', H('band'));
reg.bond('lateranoShip', H('bondL'));
reg.bond('swiftShip', H('bondS'));
// 2_02_a 的开跑特质（SERVER_PREP_START）与 1_02_a 的获得特质（SERVER_GAIN）共用一个 effectKey
reg.garrison(gd.garrison('garrison_80_a').effectKey, H('garrisonA'));
reg.garrison(gd.garrison('garrison_04_a').effectKey, H('garrisonP'));
reg.garrison(gd.garrison('garrison_123_a').effectKey, H('garrisonR'));
const itemRec = gd.item('chess_item_1_01_e_a');
const itemRegistryKey = itemKey(itemRec.effectRef ?? 'chess_item_1_01_e_a');
reg.item(itemRegistryKey, H('item'));
reg.effect('e1', H('e1'));
reg.effect('e2', H('e2'));
const e9 = H('e9');
e9.afterElimination = true;
reg.effect('e9', e9);
reg.choice('c1', H('choice'));

const mkD = () => new E.EffectDispatcher(m, reg);

let uid = 1;
const piece = (id, over = {}) => ({ kind: 'chess', id, uid: uid++, items: [], ...over });
const mkPs = () => {
  const ps = new PlayerState(m, { seat: 0, playerId: 'p0', name: 'P0', isBot: true, connected: true });
  m.players.set('p0', ps);
  return ps;
};
const seed = (ps) => {
  uid = 1;
  const boardPiece = piece('chess_char_2_02_a');
  const gainPiece = piece('chess_char_1_02_a');
  const refreshPiece = piece('chess_char_2_16_a');
  const item = piece('chess_item_1_01_e_a', { kind: 'item' });
  ps.board.set('10,4', boardPiece);
  ps.hand[0] = gainPiece;
  ps.hand[1] = refreshPiece;
  ps.hand[2] = item;
  boardPiece.items.push(item);
  ps.bandId = 'band_bldsk';
  ps.effects = [
    { id: 'e1', key: 'effect:e1' },
    { id: 'e2', key: 'effect:e2' },
    { id: 'e9', key: 'effect:e9' },
  ];
  ps.recompute();
};

// ---- order --------------------------------------------------------------------------------------
{
  calls = []; warnings = []; reports = [];
  const ps = mkPs(); seed(ps);
  const d = mkD();
  const ev = { tag: 't1' };
  d.dispatch(ps, 'onRoundStart', ev);
  put('order', { calls, depth: d.depth, errors: d.errors, warnings, tag: ev.tag });
}

// ---- onPrice：标价棋子的特质先跑 ----------------------------------------------------------------
{
  calls = [];
  const ps = mkPs(); seed(ps);
  const d = mkD();
  d.dispatch(ps, 'onPrice', { tag: 't2', slot: { kind: 'chess', id: 'chess_char_1_05_a' }, price: 5 });
  put('price', { calls, first: calls[0] });
}

// ---- onGain：投资人 ×3 + 重构图腾（本 fixture 无重构盟约） ----------------------------------------
{
  calls = [];
  const ps = mkPs(); seed(ps);
  ps.bonds.investShip = { count: 3, tier: 1, active: true, layers: 100 };
  const d = mkD();
  d.dispatch(ps, 'onGain', { tag: 't3', piece: ps.hand[0] });
  put('gain', {
    garrisonCalls: calls.filter((c) => c[0] === 'garrisonA').length,
    calls: calls.filter((c) => c[0] === 'garrisonA'),
  });
}

// ---- onRefresh：开跑快照（新获得的棋子不跑；被合成消耗的那份仍跑） --------------------------------
{
  calls = [];
  const ps = mkPs(); seed(ps);
  const hand = ps.hand[1];   // 2_16_a（刷新时的特质）
  reg.global('grow', { onRefresh: () => {
    calls.push(['grow']);
    // 消耗掉手牌里那份（留下 mergedInto），再造一枚新的同 id 棋子
    const i = ps.hand.indexOf(hand);
    ps.hand[i] = null;
    hand.mergedInto = 999;
    ps.hand[ps.hand.indexOf(null)] = { kind: 'chess', id: 'chess_char_2_16_a', uid: 50, items: [] };
  } });
  const d = mkD();
  d.dispatch(ps, 'onRefresh', { tag: 't4' });
  reg.unregister('global:grow');
  put('refresh', {
    garrison: calls.filter((c) => c[0] === 'garrisonR').map((c) => [c[6], c[7]]),
  });
}

// ---- 装备专属三钩子 ------------------------------------------------------------------------------
{
  calls = [];
  const ps = mkPs(); seed(ps);
  const d = mkD();
  d.dispatchItem(ps, ps.board.get('10,4').items[0], ps.board.get('10,4'), 'onEquip', { tag: 't5' });
  const itemCalls = calls.slice();
  calls = [];
  d.dispatch(ps, 'onEquip', { tag: 't6' });
  put('itemHooks', {
    item: itemCalls.map((c) => c[0]),
    dispatch: calls.map((c) => c[0]),
  });
}

// ---- 被淘汰者 -----------------------------------------------------------------------------------
{
  calls = [];
  const ps = mkPs(); seed(ps);
  const d = mkD();
  d.dispatchEliminated(ps, 'onRoundStart', { tag: 't7' });
  const aliveCalls = calls.slice();
  ps.alive = false;
  d.dispatchEliminated(ps, 'onRoundStart', { tag: 't8' });
  put('eliminated', {
    alive: aliveCalls.map((c) => c[0]),
    dead: calls.slice(aliveCalls.length).map((c) => c[0]),
  });
}

// ---- triggerGarrisons ---------------------------------------------------------------------------
{
  calls = [];
  const ps = mkPs(); seed(ps);
  const d = mkD();
  const n = d.triggerGarrisons(ps, ps.hand[0], 'SERVER_GAIN', { triggeredBy: 'x' });
  const price = d.triggerGarrisons(ps, ps.hand[0], 'SERVER_PRICE', {});
  put('trigger', { n, price, calls });
}

// ---- runKey -------------------------------------------------------------------------------------
{
  calls = [];
  const ps = mkPs(); seed(ps);
  const d = mkD();
  const hit = d.runKey(ps, 'choice:c1', 'onChoicePick', { kind: 'choice', card: { id: 'c1' } }, { tag: 't9' });
  const miss = d.runKey(ps, 'choice:nope', 'onChoicePick', { kind: 'choice' }, {});
  const noHook = d.runKey(ps, 'effect:e1', 'onChoicePick', { kind: 'effect' }, {});
  put('runKey', { hit, miss, noHook, calls });
}

// ---- 深度上限 -----------------------------------------------------------------------------------
{
  calls = [];
  const ps = mkPs(); seed(ps);
  const d = mkD();
  d.depth = 6;
  d.dispatch(ps, 'onRoundStart', { tag: 't10' });
  put('depth', { calls, depthAfter: d.depth });
}

// ---- 错误槽 -------------------------------------------------------------------------------------
{
  calls = []; reports = [];
  const ps = mkPs(); seed(ps);
  reg.global('boom', { onRoundStart: () => { throw new Error('boom'); } });
  const d = mkD();
  d.dispatch(ps, 'onRoundStart', { tag: 't11' });
  const first = { errors: d.errors, keys: [...d.errorsByKey.keys()], reports: reports.length };
  d.dispatch(ps, 'onRoundStart', { tag: 't12' });
  reg.unregister('global:boom');
  put('errors', {
    first,
    second: { errors: d.errors, count: [...d.errorsByKey.values()][0].count, reports: reports.length },
  });
}

// ---- 预览隔离 -----------------------------------------------------------------------------------
{
  calls = [];
  const ps = mkPs(); seed(ps);
  reg.global('inject', { onRoundStart: (ctx, ev) => { ev.injected = 1; } });
  const d = mkD();
  const ev = { tag: 't13', preview: true };
  d.dispatch(ps, 'onRoundStart', ev);
  reg.unregister('global:inject');
  put('preview', {
    calls,
    errors: d.errors,
    injected: ev.injected === undefined ? null : ev.injected,
    depth: d.depth,
  });
}

// ---- 内置 ctx 适配（统一 ctx → IBuiltinMetaCtx） --------------------------------------------------
{
  toasts = []; calls = [];
  const ps = mkPs(); seed(ps);
  m.players.set('p1', new PlayerState(m, { seat: 1, playerId: 'p1', name: 'P1', isBot: true, connected: true }));
  ps.funds = 0; ps.pendingFunds = 0;
  let builtinLog = null;
  const typed = (ctx) => {
    const log = [];
    ctx.toast('T', 'warn');
    ctx.addFunds(3, 'x');
    ctx.addPendingFunds(2);
    ctx.addLayers('yanShip', 1, { requireActive: false });
    ctx.setShopSlot(0, { kind: 'item', id: 'chess_item_1_02_e_a', price: 4 });
    const g = ctx.grantChess('chess_char_1_03_a');
    log.push(['chess', g ? g.id : null]);
    const it = ctx.grantItem('chess_item_1_02_e_a');
    log.push(['item', it ? it.id : null]);
    ctx.addEffect({ id: 'ee', name: 'E' });
    ctx.addDeployCap(1);
    log.push(['roll', ctx.rollChess({ tier: 1 })]);
    ctx.offerChess(['chess_char_1_02_a']);
    log.push(['counts', ctx.board().length, ctx.hand().length, ctx.temp().length]);
    log.push(['piece', ctx.piece(1) ? ctx.piece(1).id : null]);
    log.push(['record', ctx.chessRecord('chess_char_1_01_a').name]);
    log.push(['level', ctx.shopLevel()]);
    log.push(['counter', ctx.incCounter('c'), ctx.setCounter('c', 5)]);
    const mates = ctx.teammates();
    log.push(['mates', mates.length, mates.length ? mates[0].playerId : null,
      mates.length ? mates[0].bondCount('yanShip') : null]);
    const pl = ctx.player('p1');
    log.push(['pl', pl ? pl.playerId : null, pl ? !!pl.grantChess('chess_char_1_02_a') : null]);
    log.push(['upgrade', ctx.upgradeItem(4)]);
    ctx.removeEffect('ee');
    builtinLog = log;
  };
  ps.effects.push({ id: 'builtin', key: 'effect:builtin' });
  reg.effect('builtin', { onRoundStart: typed });
  const d = mkD();
  d.dispatch(ps, 'onRoundStart', { tag: 'tb' });
  reg.unregister('effect:builtin');
  put('builtinAdapter', {
    toasts: toasts.slice(),
    funds: ps.funds, pending: ps.pendingFunds, layers: ps.layers.yanShip,
    deployCap: ps.deployCap, effects: ps.effects.map((e) => e.id),
    slot0: ps.shop.slots[0] ? [ps.shop.slots[0].kind, ps.shop.slots[0].id, ps.shop.slots[0].basePrice] : null,
    hand: ps.hand.filter(Boolean).map((p) => [p.kind, p.id]).sort(),
    offers: ps.offers.length,
    log: builtinLog,
  });
}

// ---- 干员特质派发（operatorTrait） ---------------------------------------------------------------
{
  calls = [];
  const ps = mkPs(); seed(ps);
  ps.board.set('11,5', { kind: 'chess', id: 'chess_char_3_01_a', uid: 60, items: [] });
  ps.recompute();
  ps.funds = 0;
  const d = mkD();
  d.dispatch(ps, 'onRoundStart', { tag: 'tt' });
  const afterRound = ps.funds;
  // onTraitGain：只看事件里的那枚（trait 的 when=gain 没有 → 不跑）
  d.dispatch(ps, 'onTraitGain', { tag: 'tg', piece: { kind: 'chess', id: 'chess_char_3_01_a', uid: 61, items: [] } });
  put('traits', { afterRound, afterGain: ps.funds });
}

// ---- extensionMetaOwner（注册表拿到的是副本） -----------------------------------------------------
{
  const h = { onRoundStart: () => {} };
  EXT.registerMeta({ id: 'fx', overrides: [] }, 'effect:fx_test', h);
  const reg2 = new E.MetaRegistry();
  EXT.registerExtensionMeta(reg2);
  const stored = reg2.get('effect:fx_test');
  put('owner', {
    owner: EXT.extensionMetaOwner(stored),
    copy: stored !== h,
    hasHook: typeof stored.onRoundStart,
  });
  EXT.resetExtensions();
}

// ---- 内容 ctx 适配：bands/meta.js（统一 ctx → IBandMetaCtx） --------------------------------------
{
  toasts = []; calls = [];
  const ps = mkPs(); seed(ps);
  ps.funds = 10; ps.pendingFunds = 0; ps.counters = {};
  ps.shop.slots = [
    { kind: 'chess', id: 'chess_char_1_05_a', basePrice: 2, price: 2, sold: false, frozen: false },
    null,
  ];
  let log = null, priceLog = null;
  const typed = (ctx) => {
    const l = [];
    l.push(['gd', !!ctx.gd.band('band_bldsk'), ctx.gd.tierOf('chess_char_1_01_a'),
      (ctx.gd.band('band_bldsk') && ctx.gd.band('band_bldsk').effectRef) ?? 'band_bldsk']);
    l.push(['id', ctx.bandId(), ctx.shopLevel(), ctx.funds()]);
    l.push(['cnt', ctx.counter('bc'), ctx.incCounter('bc', 2), ctx.counter('bc')]);
    ctx.setCounter('bc', 7);
    l.push(['cnt2', ctx.counter('bc')]);
    const slots = ctx.shopSlots();
    l.push(['slots', slots.length, slots[0] ? slots[0].id : null]);
    ctx.setShopSlot(0, { kind: 'item', id: 'chess_item_1_02_e_a', price: 4 });
    l.push(['slot0', ps.shop.slots[0].kind, ps.shop.slots[0].id, ps.shop.slots[0].basePrice]);
    l.push(['board', ctx.board().length, ctx.board()[0].id]);
    l.push(['piece', ctx.piece(3) ? ctx.piece(3).id : null]);
    l.push(['rec', ctx.chessRecord('chess_char_1_01_a').name, ctx.pieceBonds(3)]);
    l.push(['bond', ctx.bonds().yanShip ? ctx.bonds().yanShip.active : null, ctx.bondCount('yanShip'), ctx.layers('yanShip')]);
    ctx.addLayers('yanShip', 2, false, 'probe');
    l.push(['layers2', ctx.layers('yanShip')]);
    const gi = ctx.grantItem('chess_item_1_02_e_a', { source: 'probe' });
    l.push(['item', gi ? gi.id : null]);
    const gc = ctx.grantChess('chess_char_1_03_a', { source: 'probe' });
    l.push(['chess', gc ? gc.id : null]);
    ctx.offerItems(['chess_item_1_02_e_a'], { source: 'probe' });
    const mates = ctx.teammates();
    l.push(['mates', mates.length, mates[0] ? mates[0].bandId() : null]);
    l.push(['garrisons', ctx.garrisonsOf(1).length]);
    l.push(['stats', Object.keys(ctx.roundStats()).length]);
    ctx.addPendingFunds(3);
    log = l;
  };
  ps.effects = [{ id: 'probeBand', key: 'effect:probeBand' }];
  reg.effect('probeBand', {
    onRoundStart: typed,
    onPrice: (ctx, ev) => { ctx.setPrice(Math.min(ev.price, 3)); priceLog = ev.price; },
  });
  const d = mkD();
  d.dispatch(ps, 'onRoundStart', { tag: 'pb' });
  d.runKey(ps, 'effect:probeBand', 'onPrice', { kind: 'effect' }, { price: 9 });
  reg.unregister('effect:probeBand');
  put('bandCtx', {
    log, priceLog, funds: ps.funds, pending: ps.pendingFunds,
    counter: ps.counters.bc, layers: ps.layers.yanShip,
    slot0: ps.shop.slots[0] ? [ps.shop.slots[0].kind, ps.shop.slots[0].id, ps.shop.slots[0].basePrice] : null,
    hand: ps.hand.filter(Boolean).map((p) => [p.kind, p.id]),
    offers: ps.offers.length, toasts: toasts.length,
  });
}

// ---- 内容 ctx 适配：items/meta.js（统一 ctx → IItemMetaCtx） ---------------------------------------
{
  toasts = []; calls = [];
  const ps = mkPs(); seed(ps);
  const p1 = m.players.get('p1') || new PlayerState(m, { seat: 1, playerId: 'p1', name: 'P1', isBot: true, connected: true });
  m.players.set('p1', p1);
  ps.funds = 5; ps.pendingFunds = 0; ps.counters = {};
  ps.bonds.yanShip = { count: 2, tier: 1, active: true, layers: 3 };
  ps.shop.slots = [
    { kind: 'chess', id: 'chess_char_1_05_a', basePrice: 2, price: 2, sold: false, frozen: false },
    null,
  ];
  let log = null, srcLog = null;
  const typed = (ctx) => {
    const l = [];
    l.push(['gd', !!ctx.gd.item('chess_item_1_02_e_a'), !!ctx.gd.chess('chess_char_1_01_a'),
      !!ctx.gd.enemy('enemy_1000_gopro_2'), !!ctx.gd.bond('yanShip'),
      ctx.gd.inactiveEnemies.has('enemy_1000_gopro_2')]);
    const ikey = (id) => String((ctx.gd.item(id) && ctx.gd.item(id).effectRef) ?? id ?? '').replace(/_[ab]$/, '');
    l.push(['key', ikey('chess_item_1_01_e_a'), ikey('chess_item_1_01_e_b')]);
    const isCore = (id) => !!(ctx.gd.bond(id) && ctx.gd.bond(id).isCore);
    l.push(['bond', ctx.bondActive('yanShip'), isCore('yanShip'), isCore('visiShip')]);
    l.push(['lvl', ctx.shopLevel(), ctx.seat]);
    l.push(['slots', ctx.shopSlots().length]);
    ctx.setShopSlot(1, { kind: 'item', id: 'chess_item_1_02_e_a' });
    l.push(['slot1', ps.shop.slots[1] ? ps.shop.slots[1].id : null]);
    const g = ctx.grantChess('chess_char_1_03_a', { requirePool: false, source: 'probe' });
    l.push(['chess', g ? g.id : null]);
    const it = ctx.grantItem('chess_item_1_02_e_a', { source: 'probe' });
    l.push(['item', it ? it.id : null]);
    l.push(['bonds', ctx.pieceBonds(3)]);
    l.push(['piece', ctx.piece(3) ? ctx.piece(3).id : null]);
    l.push(['rec', ctx.chessRecord('chess_char_1_01_a').name]);
    l.push(['roll', ctx.rollChess({ maxTier: 2, filter: (x) => x.includes('char_1_') })]);
    ctx.offerChess(['chess_char_1_02_a'], { source: 'probe' });
    ctx.toast('T', 'warn');
    const mates = ctx.teammates();
    l.push(['mates', mates.length, mates[0] ? mates[0].seat : null]);
    if (mates[0]) mates[0].grantItem('chess_item_1_02_e_a', { source: 'probe' });
    l.push(['cnt', ctx.counter('ic'), ctx.incCounter('ic'), ctx.counter('ic')]);
    ctx.addFunds(2, 'probe');
    log = l;
  };
  ps.effects = [{ id: 'probeItem', key: 'effect:probeItem' }];
  reg.effect('probeItem', {
    onRoundStart: typed,
    onGain: (ctx) => { srcLog = [ctx.source.piece ? ctx.source.piece.id : null, ctx.source.holder ? ctx.source.holder.id : null]; },
  });
  const d = mkD();
  d.dispatch(ps, 'onRoundStart', { tag: 'pi' });
  d.runKey(ps, 'effect:probeItem', 'onGain',
    { kind: 'garrison', piece: ps.board.get('10,4'), holder: ps.board.get('10,4') }, {});
  reg.unregister('effect:probeItem');
  put('itemCtx', {
    log, srcLog, funds: ps.funds, counter: ps.counters.ic,
    slot1: ps.shop.slots[1] ? [ps.shop.slots[1].kind, ps.shop.slots[1].id] : null,
    hand: ps.hand.filter(Boolean).map((p) => [p.kind, p.id]),
    mateHand: p1.hand.filter(Boolean).map((p) => [p.kind, p.id]),
    offers: ps.offers.length, toasts: toasts.length,
  });
}

// ---- 内容 ctx 适配：garrisons/meta.js（统一 ctx → IGarrisonMetaCtx） --------------------------------
{
  toasts = []; calls = [];
  const ps = mkPs(); seed(ps);
  ps.funds = 0; ps.pendingFunds = 0; ps.counters = {};
  let log = null;
  const boardPiece = ps.board.get('10,4');
  const g = { garrisonId: 'g_probe', eventType: 'SERVER_PREP_START', effectKey: 'g_probe', bb: { count: 2 }, bbStr: { pool: 'pool_equip_normal' } };
  const src = { kind: 'garrison', piece: boardPiece, garrisonId: 'g_probe', garrison: g, bb: g.bb, bbStr: g.bbStr, where: 'board' };
  const typed = (ctx) => {
    const l = [];
    l.push(['src', ctx.source.garrisonId, ctx.source.where, ctx.source.bb.count, ctx.source.bbStr.pool,
      ctx.source.copiedFrom ? 1 : null]);
    l.push(['gd', !!ctx.gd.garrison('garrison_80_a'), !!ctx.gd.item('chess_item_1_02_e_a'),
      !!ctx.gd.bond('yanShip'), ctx.gd.bondIds.length, ctx.gd.rewardOffer() ? ctx.gd.rewardOffer().count : null]);
    l.push(['read', ctx.shopLevel(), ctx.hand().length, ctx.board().length, ctx.piece(3) ? ctx.piece(3).id : null]);
    l.push(['rec', ctx.chessRecord('chess_char_1_01_a').name, ctx.pieceBonds(3), ctx.bondActive('yanShip'),
      ctx.layers('yanShip'), ctx.bondCount('yanShip')]);
    l.push(['add', ctx.addLayers('yanShip', 2, false), ctx.layers('yanShip')]);
    l.push(['stats', Object.keys(ctx.roundStats()).length]);
    ctx.addPendingFunds(3);
    l.push(['refresh', ctx.grantFreeRefresh(2)]);
    ctx.grantItem('chess_item_1_02_e_a', { requirePool: false });
    const gc = ctx.grantChess('chess_char_1_03_a', { golden: true });
    l.push(['golden', gc ? gc.id : null]);
    ctx.offerChess(['chess_char_1_02_a'], { tier: 2 });
    l.push(['pc', ctx.incPieceCounter(1, 'k'), ctx.incPieceCounter(1, 'k')]);
    l.push(['roll', ctx.rollChess({ bond: 'yanShip', maxTier: 6 })]);
    log = l;
  };
  reg.garrison('g_probe', { run: typed });
  const d = mkD();
  d.runKey(ps, 'garrison:g_probe', 'run', src, {});
  reg.unregister('garrison:g_probe');
  put('garrisonCtx', {
    log, pending: ps.pendingFunds, layers: ps.layers.yanShip, free: ps.shop.freeRefreshes,
    hand: ps.hand.filter(Boolean).map((p) => [p.kind, p.id]),
    offers: ps.offers.length, toasts: toasts.length,
  });
}

// ---- 内容 ctx 适配：IChoiceMetaCtx（choices.js 备战侧） --------------------------------------------
{
  toasts = []; calls = [];
  const ps = mkPs(); seed(ps);
  ps.funds = 0; ps.pendingFunds = 0; ps.counters = {};
  let log = null;
  const typed = (ctx) => {
    const l = [];
    l.push(['base', !!ctx.data, (ctx.data.effects && ctx.data.effects.e1) ? ctx.data.effects.e1.name : null,
      ctx.source.kind, ctx.round]);
    l.push(['gd', !!ctx.gd.enemy('enemy_1000_gopro_2'), !!ctx.gd.item('chess_item_1_02_e_a')]);
    l.push(['bench', ctx.hand().length, ctx.temp().length]);
    const g = ctx.grantChess('chess_char_1_03_a', { source: 'probe' });
    l.push(['chess', g ? g.id : null]);
    ctx.grantItem('chess_item_1_02_e_a', { source: 'probe' });
    l.push(['roll', ctx.rollChess({ bond: 'yanShip', maxTier: 2 })]);
    ctx.addLayers('yanShip', 1, { requireActive: false, reason: 'probe' });
    ctx.addFunds(2, 'probe');
    ctx.grantFreeRefresh(1);
    ctx.addEffect({ id: 'ce1', name: 'CE' });
    ctx.setDeviceActive('cathy', true);
    l.push(['cnt', ctx.incCounter('cc', 3)]);
    l.push(['lvl', ctx.shopLevel()]);
    log = l;
  };
  ps.effects = [{ id: 'probeChoice', key: 'effect:probeChoice' }];
  reg.effect('probeChoice', { onRoundStart: typed });
  const d = mkD();
  d.dispatch(ps, 'onRoundStart', { tag: 'pc' });
  reg.unregister('effect:probeChoice');
  put('choiceCtx', {
    log, funds: ps.funds, layers: ps.layers.yanShip, free: ps.shop.freeRefreshes,
    effects: ps.effects.map((e) => e.id), device: ps.deviceOverrides.cathy ? 1 : 0,
    hand: ps.hand.filter(Boolean).map((p) => [p.kind, p.id]), offers: ps.offers.length, toasts: toasts.length,
  });
}

// ---- 内容 ctx 适配：ISupportMetaCtx（support/meta.js） ---------------------------------------------
{
  toasts = []; calls = [];
  const ps = mkPs(); seed(ps);
  const p1 = m.players.get('p1') || new PlayerState(m, { seat: 1, playerId: 'p1', name: 'P1', isBot: true, connected: true });
  m.players.set('p1', p1);
  ps.funds = 6;
  let log = null;
  const typed = (ctx) => {
    const l = [];
    l.push(['base', ctx.round, ctx.bandId(), ctx.shopLevel(), ctx.funds(), ctx.teamMedicGranted()]);
    l.push(['lists', ctx.hand().length, ctx.board().length, Object.keys(ctx.roundStats()).length]);
    const mates = ctx.teammates();
    l.push(['mates', mates.length, mates[0] ? mates[0].playerId : null, mates[0] ? mates[0].bandId() : null]);
    l.push(['piece', ctx.piece(3) ? ctx.piece(3).id : null, ctx.chessRecord('chess_char_1_01_a').name,
      ctx.pieceBonds(3, ctx.piece(3))]);
    l.push(['gd', !!ctx.gd.bond('yanShip'), !!ctx.gd.item('chess_item_1_02_e_a'), ctx.gd.tierOf('chess_char_1_01_a')]);
    log = l;
  };
  ps.effects = [{ id: 'probeSupport', key: 'effect:probeSupport' }];
  reg.effect('probeSupport', { onRoundStart: typed });
  const d = mkD();
  d.dispatch(ps, 'onRoundStart', { tag: 'ps' });
  reg.unregister('effect:probeSupport');
  put('supportCtx', { log, funds: ps.funds, toasts: toasts.length });
}

// ---- 内容 ctx 适配：IVictoriaMetaCtx（bonds/core.js） ----------------------------------------------
{
  toasts = []; calls = [];
  const ps = mkPs(); seed(ps);
  ps.funds = 0; ps.pendingFunds = 0; ps.counters = {};
  ps.bonds.victoriaShip = { count: 2, tier: 1, active: true, layers: 6 };
  let log = null;
  const typed = (ctx) => {
    const l = [];
    l.push(['base', ctx.round, ctx.bondActive('victoriaShip'), ctx.layers('victoriaShip')]);
    l.push(['cnt', ctx.counter('vc'), ctx.counter('vc')]);
    ctx.setCounter('vc', 4);
    l.push(['c2', ctx.counter('vc')]);
    const rec = (ctx.data.bonds && ctx.data.bonds.victoriaShip) || ctx.gd.bond('victoriaShip');
    l.push(['rec', rec ? rec.name : null]);
    const it = ctx.grantItem('chess_item_1_02_e_a', { source: 'probe' });
    l.push(['item', it ? it.id : null]);
    ctx.toast('T', 'info');
    log = l;
  };
  ps.effects = [{ id: 'probeVictoria', key: 'effect:probeVictoria' }];
  reg.effect('probeVictoria', { onRoundStart: typed });
  const d = mkD();
  d.dispatch(ps, 'onRoundStart', { tag: 'pv' });
  reg.unregister('effect:probeVictoria');
  put('victoriaCtx', {
    log, counter: ps.counters.vc,
    hand: ps.hand.filter(Boolean).map((p) => [p.kind, p.id]), toasts: toasts.length,
  });
}

// ---- 内容 ctx 适配：IBondAddonMetaCtx（bonds/addon/meta.js） ---------------------------------------
{
  toasts = []; calls = [];
  const ps = mkPs(); seed(ps);
  ps.funds = 0; ps.pendingFunds = 0; ps.counters = {};
  let log = null;
  const typed = (ctx, ev) => {
    const l = [];
    l.push(['base', ctx.phase ?? null, ctx.round, ctx.bondActive('yanShip'), ctx.layers('yanShip')]);
    const bonds = ctx.bonds();
    l.push(['bonds', Object.keys(bonds).length, bonds.yanShip ? !!bonds.yanShip.active : null]);
    l.push(['cnt', ctx.counter('bc')]);
    ctx.setCounter('bc', 2);
    l.push(['c2', ctx.counter('bc')]);
    ctx.addPendingFunds(2);
    ctx.addFunds(3, 'probe');
    ctx.addLayers('yanShip', 1, { requireActive: false, reason: 'probe' });
    l.push(['layers2', ctx.layers('yanShip')]);
    l.push(['rec', ctx.chessRecord('chess_char_1_01_a').name]);
    ctx.modifyPrice(-2);
    l.push(['price', ev.price]);
    l.push(['rng', ctx.rng()]);
    l.push(['free', ctx.grantFreeRefresh(1)]);
    ctx.toast('T', 'info');
    log = l;
  };
  ps.effects = [{ id: 'probeBA', key: 'effect:probeBA' }];
  reg.effect('probeBA', { onPrice: typed });
  const d = mkD();
  const ev = { kind: 'effect', price: 5 };
  d.runKey(ps, 'effect:probeBA', 'onPrice', { kind: 'effect' }, ev);
  reg.unregister('effect:probeBA');
  put('bondAddonCtx', {
    log, funds: ps.funds, pending: ps.pendingFunds, counter: ps.counters.bc,
    layers: ps.layers.yanShip, free: ps.shop.freeRefreshes, price: ev.price, toasts: toasts.length,
  });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matcheffectdispatcher: ' + items.length + ' items -> ' + OUT);
