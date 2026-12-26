// tools/dump-bands-meta.mjs
//
// content/bands/meta.js 的基线：21 个 buff-key handler（加层 / 收入 / 消费 / 刷新 / 价格 / 特殊商品 / 再触发）、
// bandMetaHandler 的同键合并、registerMeta 与鸭爵全局（duckReplace）。
// 用法：node tools/dump-bands-meta.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/bands-meta.dump.json');
const M = await import('../reference/app/server/sim/content/bands/meta.js');
const SUPPORT = await import('../reference/app/server/sim/content/support/index.js');
const RNG = await import('../reference/app/server/sim/rng.js');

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
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

const BONDS = { yanShip: {}, visiShip: {}, deputShip: { noStack: true }, maniShip: {} };
const ITEMS = {};
for (const id of ['it1', 'it2', 'it3', 'it4', 'chess_item_5_08_e_a']) ITEMS[id] = {};
const CHESS = {
  chess_a: { bonds: ['yanShip'], trait: { grantsBonds: ['deputShip'] }, tier: 3 },
  chess_b: { bonds: ['visiShip'], tier: 4 },
  chess_c: { bonds: ['deputShip'], tier: 2 },
};
const ENEMIES = {};
for (const k of ['e1', 'e2', 'e3', 'e4', 'd1', 'd2']) ENEMIES[k] = { stats: { motion: 'WALK' } };
ENEMIES.e1.rank = 'NORMAL';
ENEMIES.e4.rank = 'NORMAL';
ENEMIES.d1.rank = 'NORMAL';
ENEMIES.d2.rank = 'NORMAL';
ENEMIES.e2.notCountInTotal = true;
SUPPORT.setGameData({ bonds: BONDS, items: ITEMS, chess: CHESS, garrisons: {}, bands: {}, effects: {} });

const makeBand = (buffs) => ({ buffs: buffs.map(([key, bb]) => ({ key, bb })) });

function makeCtx(over = {}) {
  const st = {
    layers: [], items: [], chess: [], offers: [], prices: [], pending: [], triggers: [], counters: {},
    slots: (over.slots ?? []).slice(),
  };
  const ctx = {
    gd: {
      item: (id) => ITEMS[id] ?? null,
      chess: (id) => CHESS[id] ?? null,
      enemy: (k) => ENEMIES[k] ?? null,
      bond: (id) => BONDS[id] ?? null,
      band: (id) => over.bands?.[id] ?? null,
      tierOf: (id) => CHESS[id]?.tier ?? null,
      bandEffectId: (id) => over.bands?.[id]?.effectRef ?? id,
    },
    rng: RNG.createRng(1),
    round: 5,
    playerId: 'p1',
    bandId: () => over.bandId ?? 'band_test',
    shopLevel: () => over.shopLevel ?? 6,
    funds: () => over.funds ?? 0,
    counter: (k) => st.counters[k] ?? 0,
    setCounter: (k, v) => { st.counters[k] = v; },
    incCounter: (k, n) => { st.counters[k] = (st.counters[k] ?? 0) + n; return st.counters[k]; },
    shopSlots: () => st.slots,
    setShopSlot: (i, v) => { st.slots[i] = v; },
    board: () => over.board ?? [],
    piece: (uid) => over.pieces?.[uid] ?? null,
    chessRecord: (id) => CHESS[id] ?? null,
    roundStats: () => over.stats ?? { refreshes: 0 },
    bonds: () => over.bondsState ?? {},
    addLayers: (b, n, o) => st.layers.push([b, n, !!o.requireActive, o.reason ?? null]),
    grantItem: (id, o = {}) => { st.items.push([id, o.source ?? null, o.requirePool ?? null]); return id; },
    grantChess: (id, o = {}) => { st.chess.push([id, o.source ?? null, o.golden ?? null]); return id; },
    offerItems: (ids, source) => st.offers.push([ids, source]),
    setPrice: (p) => st.prices.push(p),
    addPendingFunds: (n) => st.pending.push(n),
    garrisonsOf: (uid) => over.garrisons?.[uid] ?? [],
    triggerGarrisons: (uid, event, opts) => { st.triggers.push([uid, event, opts?.asUid ?? null]); return 1; },
    teammates: () => over.teammates ?? [],
    layers: () => 0,
    bondCount: () => 0,
    rollChess: ({ bond, maxTier }) => (over.rollChess ? over.rollChess(bond, maxTier) : null),
    rollPool: (id, o) => (over.rollPool ? over.rollPool(id, o) : null),
    rollItem: () => (over.rollItem ? over.rollItem() : null),
    _st: st,
  };
  if (over.pieceBonds) ctx.pieceBonds = (uid) => over.pieceBonds[uid] ?? [];
  return ctx;
}

const H = (buffs) => {
  const rec = makeBand(buffs);
  SUPPORT.setGameData({ bonds: BONDS, items: ITEMS, chess: CHESS, garrisons: {}, bands: { band_test: rec }, effects: {} });
  return M.bandMetaHandler('band_test', rec);
};
const boardOf = (list) => list.map((p) => ({ area: 'board', kind: 'chess', ...p }));

// ---- 华法琳 / 杜遥夜 / 梓兰（复制）----
{
  const ctx = makeCtx({
    board: boardOf([{ uid: 1, id: 'chess_a', tier: 3 }, { uid: 2, id: 'chess_a', tier: 3 }, { uid: 3, id: 'chess_b', tier: 4 }]),
    pieces: { 1: { kind: 'chess', uid: 1, id: 'chess_a' }, 2: { kind: 'chess', uid: 2, id: 'chess_a' }, 3: { kind: 'chess', uid: 3, id: 'chess_b' } },
  });
  H([['prep_finish_char_bond_add_layer', { layer: 2 }]]).onPrepEnd(ctx);

  const ctx2 = makeCtx({ stats: { refreshes: 1 }, slots: [{ kind: 'chess', id: 'chess_a' }, { kind: 'chess', id: 'chess_b' }, { kind: 'item' }], rollChess: () => 'chess_c' });
  H([['band_first_self_refresh_present_char', { count: 2, bond: 'visiShip' }]]).onRefresh(ctx2);

  const ctx3 = makeCtx({ slots: [{ kind: 'chess', id: 'chess_a' }, { kind: 'chess', id: 'chess_b' }] });
  H([['band_shop_refresh_copy_max_lv_char', {}]]).onRefresh(ctx3);
  add('bm.handler', { layers: ctx._st.layers, firstRefresh: ctx2._st.slots, copy: ctx3._st.slots }, {});
}

// ---- 回合开始授予 ----
{
  const fromRound = makeCtx();
  H([['preparation_start_gain_chess_from_round', { round: 5, chess: 'chess_a', count: 2 }]]).onPrepStart(fromRound);
  const everyN = makeCtx();
  H([['preparation_start_gain_chess_every_n_round', { round: 5, chess: 'it1', count: 1 }]]).onPrepStart(everyN);
  const fromPool = makeCtx({ rollPool: () => ({ kind: 'chess', id: 'chess_b' }) });
  H([['prep_start_gain_chess_from_pool_in_round', { round: 5, pool: 'pool1', count: 2 }]]).onPrepStart(fromPool);
  const bondRound = makeCtx({ rollChess: () => 'chess_b' });
  H([['gain_bond_char_per_round', { round: 5, preround: 1, bond: 'visiShip', count: 1 }]]).onRoundStart(bondRound);
  let seq = ['it1', 'it2', 'it1'];
  const naren = makeCtx({ rollPool: () => ({ kind: 'item', id: seq.shift() }) });
  H([['preparation_start_add_special_goods_every_n_round', { round: 5, pool: 'p', refresh_cnt: 2, choice_cnt: 2 }]]).onPrepStart(naren);
  add('bm.gainround', {
    fromRound: fromRound._st.chess, everyN: everyN._st.items, fromPool: fromPool._st.chess,
    bondRound: bondRound._st.chess, naren: naren._st.offers,
  }, {});
}

// ---- 收入：指定回合 / 余钱 ----
{
  const give = (round) => {
    const ctx = makeCtx();
    const ev = { income: 3 };
    H([['give_coin_in_round', { round: 5, coin: 15 }]]).onIncome(ctx, ev);
    return ev.income;
  };
  const carry = (funds) => {
    const ctx = makeCtx({ funds });
    const ev = { income: 10 };
    H([['coin_carry_over', { capital: 10, interest: 2, max: 5 }]]).onIncome(ctx, ev);
    return ev.income;
  };
  add('bm.coins', { r5: give(5), r3: give(3), carry23: carry(23), carry5: carry(5) }, {});
}

// ---- 消费：绮良 / 潘格尼尼 ----
{
  const kirara = makeCtx({ rollChess: () => 'chess_b' });
  const k = H([['band_coin_cost_gain_random_char_by_shop_level', { coin_cnt: 3, count: 1 }]]);
  k.onSpend(kirara, { amount: 7 });
  const paganini = makeCtx({ rollPool: () => ({ kind: 'item', id: 'it1' }) });
  const p = H([['band_cost_coin_reach_cnt_gain_chess_from_pool', { coin_cnt: 5, pool: 'pool1' }]]);
  p.onSpend(paganini, { amount: 3 });
  p.onSpend(paganini, { amount: 4 });
  p.onSpend(paganini, { amount: 9 });
  add('bm.spend', {
    kirara: { chess: kirara._st.chess, counters: kirara._st.counters },
    paganini: { items: paganini._st.items, counters: paganini._st.counters },
  }, {});
}

// ---- 佩佩：升级后的下一次刷新 ----
{
  const ctx = makeCtx({ slots: [{ kind: 'chess', id: 'chess_a' }, { kind: 'chess', id: 'chess_b' }], rollChess: () => 'chess_c' });
  const h = H([['up_shop_next_refresh_must_present_bond_char', { lvlist: '2,4,6', bond: 'visiShip' }]]);
  h.onLevelUp(ctx, { level: 4 });
  const afterLevel = ctx.counter('band:pepe:special');
  h.onRefresh(ctx);
  add('bm.pepe', { afterLevel, special: ctx.counter('band:pepe:special'), slots: ctx._st.slots }, {});
}

// ---- 休露丝：首次购买价格 ----
{
  const ctx = makeCtx();
  const h = H([['first_buy_in_round_char_price_change', { price: 1, bond: 'visiShip' }]]);
  h.onPrice(ctx, { kind: 'chess', id: 'chess_b', price: 3 });
  h.onBuy(ctx, { kind: 'chess', slot: { id: 'chess_b' } });
  h.onPrice(ctx, { kind: 'chess', id: 'chess_b', price: 2 });
  h.onPrice(ctx, { kind: 'item', id: 'it1', price: 2 });
  add('bm.price', { prices: ctx._st.prices, counter: ctx.counter('band:sciurus:r') }, {});
}

// ---- 余：盟约数检查加层（noStack 跳过）----
{
  const ctx = makeCtx({ bondsState: { yanShip: { active: true }, visiShip: { active: true }, deputShip: { active: true } } });
  H([['round_start_bond_check_gain_layer', { round: 5, factioncount: 3, count1: 36, count2: 12 }]]).onRoundStart(ctx);
  const ctx2 = makeCtx({ bondsState: { yanShip: { active: true }, visiShip: { active: false }, deputShip: { active: true } } });
  H([['round_start_bond_check_gain_layer', { round: 5, factioncount: 3, count1: 36, count2: 12 }]]).onRoundStart(ctx2);
  add('bm.layer', { same: ctx._st.layers, diff: ctx2._st.layers }, {});
}

// ---- 凯瑟琳 / 娜仁图亚：特殊商品 ----
{
  const bands = { band_cathy: { effectRef: 'band_cathy' } };
  const items = ['it1', 'it2', 'it3', 'it4'];
  const mk = (taken) => {
    let excludeSeen = null;
    const ctx = makeCtx({
      bands, bandId: 'band_cathy', rollPool: (id, o) => {
        if (o) excludeSeen = o.exclude;
        return items.length ? { kind: 'item', id: items.shift() } : null;
      },
    });
    if (taken) ctx.setCounter('band:cathy:cellTaken', 1);
    const rec = makeBand([['up_shop_add_special_goods', { count: 3, pool: 'pool_equip_kathe' }]]);
    SUPPORT.setGameData({ bonds: BONDS, items: ITEMS, chess: CHESS, garrisons: {}, bands: { band_cathy: { effectRef: 'band_cathy', ...rec } }, effects: {} });
    M.bandMetaHandler('band_cathy', rec).onLevelUp(ctx);
    return { offers: ctx._st.offers, exclude: excludeSeen };
  };
  const fresh = mk(false);
  items.length = 0; items.push('it1', 'it2', 'it3', 'it4');
  const used = mk(true);
  add('bm.special', { fresh, used }, {});
}

// ---- 铃兰：回合开始触发最右（再最下）干员的“获得时” ----
{
  const board = boardOf([{ uid: 1, id: 'chess_a', row: 10, col: 5 }, { uid: 2, id: 'chess_b', row: 11, col: 7 }, { uid: 3, id: 'chess_c', row: 10, col: 7 }]);
  const ctx = makeCtx({
    board,
    pieces: { 1: { kind: 'chess', uid: 1, id: 'chess_a' }, 2: { kind: 'chess', uid: 2, id: 'chess_b' }, 3: { kind: 'chess', uid: 3, id: 'chess_c' } },
    garrisons: { 1: [], 2: [{ eventType: 'SERVER_GAIN' }], 3: [{ eventType: 'SERVER_GAIN' }] },
  });
  H([['round_start_activate_char_chess_effect_in_board', { count: 1, event_type: 'SERVER_GAIN' }]]).onRoundStart(ctx);
  const ctx2 = makeCtx({
    board,
    pieces: { 1: { kind: 'chess', uid: 1, id: 'chess_a' }, 2: { kind: 'chess', uid: 2, id: 'chess_b' }, 3: { kind: 'chess', uid: 3, id: 'chess_c' } },
    garrisons: { 1: [], 2: [{ eventType: 'SERVER_PREP_START' }], 3: [{ eventType: 'SERVER_PREP_START' }] },
  });
  H([['round_start_activate_char_chess_effect_in_board', { count: 1, event_type: 'SERVER_PREP_START' }]]).onRoundStart(ctx2);
  add('bm.trigger', { gain: ctx._st.triggers, prep: ctx2._st.triggers }, {});
}

// ---- 巫恋：每回合首次售出交换 ----
{
  const ctx = makeCtx({ slots: [{ kind: 'chess', id: 'chess_b' }, { kind: 'item' }] });
  const ev = { piece: { kind: 'chess', id: 'chess_a' }, gain: 1 };
  H([['first_sell_char_chess_exchange_char_chess_in_shop', { count: 1 }]]).onSold(ctx, ev);
  add('bm.sell', { slots: ctx._st.slots, chess: ctx._st.chess, gain: ev.gain, counters: ctx._st.counters }, {});
}

// ---- 松桐：每 n 回合免费拿商店干员 ----
{
  const ctx = makeCtx({ slots: [{ kind: 'chess', id: 'chess_a' }, { kind: 'chess', id: 'chess_b' }] });
  H([['round_start_gain_char_chess_in_shop_every_n_round', { round: 5, count: 1 }]]).onPrepStart(ctx);
  const ctx2 = makeCtx({ slots: [{ kind: 'chess', id: 'chess_a' }] });
  H([['round_start_gain_char_chess_in_shop_every_n_round', { round: 2, count: 1 }]]).onPrepStart(ctx2);
  add('bm.shopgain', { hit: { slots: ctx._st.slots, chess: ctx._st.chess }, miss: { slots: ctx2._st.slots, chess: ctx2._st.chess } }, {});
}

// ---- 玛恩纳：买盟约干员攒资金（每回合上限）----
{
  const ctx = makeCtx();
  const h = H([['round_start_gain_coin_by_bond_char_chess_buy', { bond: 'visiShip', count: 1, max_count: 2 }]]);
  h.onBuy(ctx, { kind: 'chess', slot: { id: 'chess_b' } });
  h.onBuy(ctx, { kind: 'chess', slot: { id: 'chess_b' } });
  h.onBuy(ctx, { kind: 'chess', slot: { id: 'chess_c' } });
  add('bm.mlynar', { pending: ctx._st.pending, counters: ctx._st.counters }, {});
}

// ---- 贾维：每 n 次刷新给盟约干员（每回合上限）----
{
  const ctx = makeCtx({ rollChess: () => 'chess_b' });
  const h = H([['refresh_shop_count_gain_coin_bond_char_chess', { bond: 'visiShip', refresh_count: 2, max_count: 1 }]]);
  h.onRefresh(ctx); h.onRefresh(ctx); h.onRefresh(ctx); h.onRefresh(ctx);
  add('bm.chiave', { chess: ctx._st.chess, counters: ctx._st.counters }, {});
}

// ---- 鸭爵：duckReplace（基本 / 半场 / 多 count 拆分）----
{
  const spawns = [
    { enemyKey: 'e1', time: 1, count: 2, interval: 1, routeIndex: 0 },
    { enemyKey: 'e2', time: 0, count: 1 },
    { enemyKey: 'e3', time: 2, count: 1, tag: 'duck' },
    { enemyKey: 'e4', time: 3, count: 1, mods: { slot: 1, x: 2 } },
  ];
  const ctx = makeCtx();
  const p = { enemylist: 'd1,d2,missing', min: 1, max: 1, minweight: 0, maxweight: 1, round: 1 };
  const out = M.duckReplace(ctx, spawns, p, 'p1');
  const basic = { spawns, out };

  const spawns2 = [
    { enemyKey: 'e1', time: 0, count: 1, routeIndex: 0 },
    { enemyKey: 'e4', time: 1, count: 1, routeIndex: 1 },
  ];
  const routes = [{ end: [0, 5] }, { end: [0, 15] }];
  const ctx2 = makeCtx();
  const out2 = M.duckReplace(ctx2, spawns2, { enemylist: 'd1', min: 2, max: 2, minweight: 0, maxweight: 1 }, 'p2', { routes, side: 'R', mid: 10 });
  const half = { spawns: spawns2, out: out2 };

  const spawns3 = [{ enemyKey: 'e1', time: 0, count: 3, interval: 2 }];
  const ctx3 = makeCtx();
  const out3 = M.duckReplace(ctx3, spawns3, { enemylist: 'd1,d2', min: 2, max: 2, minweight: 0, maxweight: 1 }, 'p3');
  const split = { spawns: spawns3, out: out3 };
  add('bm.duck', { basic, half, split }, {});
}

// ---- registerMeta + 鸭爵全局（自己 / 队友持有）----
{
  const duckBand = makeBand([['round_start_all_player_change_enemy_2', {
    round: 1, min: 1, max: 1, minweight: 0, maxweight: 1, enemylist: 'd1,d2',
  }]]);
  duckBand.effectRef = 'band_ducklord';
  const bands = { b1: makeBand([['give_coin_in_round', { round: 5, coin: 9 }]]), band_ducklord: duckBand };
  SUPPORT.setGameData({ bonds: BONDS, items: ITEMS, chess: CHESS, garrisons: {}, bands, effects: {} });
  const registry = { bands: {}, globals: {}, band(id, h) { this.bands[id] = h; }, global(id, h) { this.globals[id] = h; } };
  M.registerMeta(registry);

  const own = makeCtx({ bands, bandId: 'band_ducklord', round: 5 });
  const ev = { kind: 'normal', spawns: [{ enemyKey: 'e1', time: 0, count: 1 }, { enemyKey: 'e4', time: 1, count: 1 }], routes: null, side: null };
  registry.globals.bands_ducklord.onBattleStart(own, ev);

  const holderCtx = makeCtx({ bands, bandId: 'band_ducklord', round: 5 });
  const viaMate = makeCtx({ bands, bandId: 'band_other', round: 5, teammates: [holderCtx] });
  const ev2 = {
    kind: 'boss',
    spawns: [{ enemyKey: 'e1', time: 0, count: 1, routeIndex: 0 }, { enemyKey: 'e4', time: 1, count: 1, routeIndex: 1 }],
    routes: [{ end: [0, 5] }, { end: [0, 15] }], side: 'L', mid: 10,
  };
  registry.globals.bands_ducklord.onBattleStart(viaMate, ev2);
  add('bm.register', {
    bandKeys: Object.keys(registry.bands).sort(),
    globalKeys: Object.keys(registry.globals).sort(),
    own: ev.spawns,
    viaMate: ev2.spawns,
  }, {});
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
