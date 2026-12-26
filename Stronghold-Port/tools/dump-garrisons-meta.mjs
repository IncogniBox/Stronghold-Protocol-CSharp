// tools/dump-garrisons-meta.mjs
//
// content/garrisons/meta.js 的基线：SERVER_* 特质 handler 表（加层 / 价格 / 装备 / 池 / 悬赏 / 再触发）与
// runGarrisonsOf / triggerGainEffects。ctx 用 fake 实现（比赛层的调用面）。
// 用法：node tools/dump-garrisons-meta.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/garrisons-meta.dump.json');
const G = await import('../reference/app/server/sim/content/garrisons/meta.js');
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

const BONDS = { yanShip: {}, visiShip: {}, deputShip: {}, maniShip: {} };
const ITEMS = { it1: {}, it2: {}, it3: {} };
const RECS = {
  chess_a: { bonds: ['yanShip'], trait: { grantsBonds: ['deputShip'] }, garrisonIds: ['g_multi'], tier: 3, charId: 'char_128_plosis' },
  chess_b: { bonds: ['visiShip'], garrisonIds: ['g_gain', 'g_prepfin_same'], tier: 4, charId: 'char_474_glady' },
  chess_c: { bonds: ['deputShip'], garrisonIds: ['g_prepfin_other'], tier: 2 },
  chess_d: { bonds: ['deputShip'], garrisonIds: ['g_prepstart'], tier: 5 },
};
const GARRISONS = {
  g_multi: { effectType: 'SERVER_ADD_MULTIPLE_BOND', eventType: 'SERVER_GAIN', desc: '已激活', bbStr: { bond: 'visiShip,deputShip' } },
  g_gain: { effectType: 'SERVER_ADD_BOND', eventType: 'SERVER_GAIN', desc: 'x' },
  g_prepfin_same: { eventType: 'SERVER_PREP_FIN', effectKey: 'SERVER_FRONT_SAME_EFFECT_PREP_FIN' },
  g_prepfin_other: { eventType: 'SERVER_PREP_FIN', effectKey: 'OTHER' },
  g_prepstart: { eventType: 'SERVER_PREP_START', effectKey: 'SERVER_FRONT_SAME_EFFECT_PREP_START' },
};
SUPPORT.setGameData({ bonds: BONDS, items: ITEMS, chess: RECS, garrisons: {}, bands: {}, effects: {} });

const boardOf = (list) => list.map((p) => ({ area: 'board', kind: 'chess', ...p }));

function makeCtx(over = {}) {
  const st = {
    layers: [], pending: [], prices: [], free: 0, items: [], chess: [], offers: [], triggers: [], counters: {},
  };
  const pieces = over.pieces ?? {};
  const ctx = {
    data: { bonds: BONDS, choices: { pools: over.pools ?? {}, cards: {} } },
    gd: {
      garrison: (id) => GARRISONS[id] ?? null,
      item: (id) => ITEMS[id] ?? null,
      bond: (id) => BONDS[id] ?? null,
      bondIds: over.bondIds ?? null,
      rewardOffer: () => over.rewardOffer ?? { count: 2 },
      tierOf: () => null,
    },
    rng: RNG.createRng(1),
    round: 4,
    source: over.source ?? {},
    shopLevel: () => 6,
    hand: () => over.hand ?? [],
    board: () => over.board ?? [],
    piece: (uid) => pieces[uid] ?? null,
    chessRecord: (id) => RECS[id] ?? null,
    bondActive: (id) => !!over.active?.[id],
    layers: (id) => over.layers?.[id] ?? 0,
    bondCount: (id) => over.counts?.[id] ?? 0,
    addLayers: (b, n, o) => { st.layers.push([b, n, !!o.requireActive]); return n; },
    roundStats: () => over.stats ?? { gainedChess: 0, spent: 0, refreshes: 0 },
    addPendingFunds: (n) => st.pending.push(n),
    modifyPrice: (d) => st.prices.push(d),
    grantFreeRefresh: (n) => { st.free += n; return st.free; },
    grantItem: (id, o = {}) => { st.items.push([id, o.requirePool ?? null]); },
    grantChess: (id, o = {}) => { st.chess.push([id, !!o.golden]); return id; },
    offerChess: (list, o = {}) => st.offers.push([list, o.tier ?? null]),
    incPieceCounter: (uid, k) => { st.counters[k] = (st.counters[k] ?? 0) + 1; return st.counters[k]; },
    rollChess: ({ bond }) => (over.rollChess ? over.rollChess(bond) : null),
    rollPool: (id) => (over.rollPool ? over.rollPool(id) : null),
    rollItem: () => (over.rollItem ? over.rollItem() : null),
    triggerGarrisons: (uid, eventType, opts) => { st.triggers.push([uid, eventType, opts.asUid ?? null]); return 1; },
    _st: st,
  };
  if (over.pieceBonds) ctx.pieceBonds = (uid) => over.pieceBonds[uid] ?? [];
  return ctx;
}

const runH = (key, hook, ctx, ev = null) => G.HANDLERS[key][hook](ctx, ev);

// ---- 工具函数 ----
{
  add('gm.util', {
    requireActive: [
      G.requireActiveOf({ desc: '（无需激活盟约）' }),
      G.requireActiveOf({ desc: '使已激活的盟约层数+1' }),
      G.requireActiveOf({ desc: '当前激活且…' }),
      G.requireActiveOf({ desc: '普通' }),
    ],
    top: [
      G.topActiveBondMeta(makeCtx({ active: { yanShip: true, visiShip: true }, layers: { yanShip: 2, visiShip: 3 } })),
      G.topActiveBondMeta(makeCtx({ active: {} })),
    ],
  }, {});
}

// ---- SERVER_ADD_BOND（covered 跳过）+ SERVER_ADD_BOND_CHESS_ALL ----
{
  const rec = { bonds: ['yanShip'], trait: { grantsBonds: ['deputShip'] }, garrisonIds: ['g_multi'], tier: 3 };
  const ctx = makeCtx({
    piece: { kind: 'chess', uid: 1, id: 'chess_a' },
    pieces: { 1: { kind: 'chess', uid: 1, id: 'chess_a' } },
    source: {
      piece: { kind: 'chess', uid: 1, id: 'chess_a' },
      garrison: { eventType: 'SERVER_GAIN', effectType: 'SERVER_ADD_BOND', desc: '已激活' },
      bb: { count: 2 }, bbStr: { bond: 'yanShip,visiShip,deputShip' },
    },
  });
  RECS.chess_a = rec;
  runH('SERVER_ADD_BOND', 'run', ctx);
  const ctx2 = makeCtx({
    piece: { kind: 'chess', uid: 1, id: 'chess_a' },
    pieces: { 1: { kind: 'chess', uid: 1, id: 'chess_a' } },
    source: {
      piece: { kind: 'chess', uid: 1, id: 'chess_a' },
      garrison: { eventType: 'SERVER_GAIN', effectType: 'SERVER_ADD_BOND_CHESS_ALL', desc: '普通' },
      bb: { count: 1 }, bbStr: {},
    },
  });
  runH('SERVER_ADD_BOND_CHESS_ALL', 'run', ctx2);
  add('gm.addbond', { add: ctx._st.layers, all: ctx2._st.layers }, {});
}

// ---- SERVER_ADD_BOND_METHOD 的 5 种来源 ----
{
  const out = {};
  const me = { kind: 'chess', uid: 1, id: 'chess_a' };
  const board = boardOf([
    { uid: 1, id: 'chess_a', row: 5, col: 1, tier: 3 },
    { uid: 2, id: 'chess_b', row: 5, col: 2, tier: 4 },
    { uid: 3, id: 'chess_a', row: 5, col: 3, tier: 3 },
    { uid: 4, id: 'chess_b', row: 6, col: 3, tier: 4 },
  ]);
  const mk = (method, extra = {}) => {
    const ctx = makeCtx({
      board, pieces: { 1: board[0] }, hand: extra.hand, stats: extra.stats,
      source: {
        piece: me, garrison: { desc: '已激活' }, bb: { multi: extra.multi ?? 1 },
        bbStr: { bond: extra.bond ?? 'yanShip', add_method: method },
      },
    });
    runH('SERVER_ADD_BOND_METHOD', 'run', ctx);
    return ctx._st.layers;
  };
  out.shoplv = mk('shoplv', { multi: 2 });
  out.roundGainChar = mk('round_gain_char', { multi: 3, stats: { gainedChess: 2.9, spent: 0, refreshes: 0 } });
  out.handCount = mk('hand_count', { multi: 1, hand: [{ kind: 'chess' }, { kind: 'item' }, { kind: 'chess' }] });
  out.sameRow = mk('same_row', { multi: 1 });
  out.sameBondDiffLv = mk('same_bond_diff_lv', { multi: 1 });
  add('gm.method', out, {});
}

// ---- SERVER_ADD_MULTIPLE_BOND / MOST_LAYER / IN_HAND ----
{
  const me = { kind: 'chess', uid: 1, id: 'chess_a' };
  const mk = (key, bb, bbStr, extra = {}) => {
    const ctx = makeCtx({
      board: extra.board ?? [], hand: extra.hand ?? [], pieces: { 1: me },
      active: { yanShip: true, visiShip: true }, layers: { yanShip: 2, visiShip: 3 },
      pieceBonds: extra.pieceBonds,
      source: { piece: me, garrison: { desc: bbStr.__desc ?? '普通' }, bb, bbStr },
    });
    delete ctx.source.garrison.desc;
    runH(key, 'run', ctx);
    return ctx._st.layers;
  };
  add('gm.multiple', {
    multiple: mk('SERVER_ADD_MULTIPLE_BOND', {}, { bond: 'yanShip,visiShip,deputShip', count: '1,2' }),
    mostLayer: mk('SERVER_ADD_BOND_ACTIVATED_MOST_LAYER', { count: 2 }, {}),
    actDiffLv: mk('SERVER_ADD_ACT_BOND_DIFF_LV_MOST_LAYER', { multi: 2 }, {}),
    inHand: mk('SERVER_ADD_BOND_IN_HAND', { count: 1 }, {}, {
      hand: [{ kind: 'chess', id: 'chess_a' }, { kind: 'chess', id: 'chess_b' }, { kind: 'item' }],
      pieceBonds: { 5: ['yanShip', 'visiShip'] },
      board: boardOf([{ uid: 5, id: 'chess_a', row: 1, col: 1 }, { uid: 6, id: 'chess_b', row: 1, col: 2 }]),
    }),
  }, {});
}

// ---- SERVER_ADD_BOND_POSITION（身前 / 身后，共享盟约各加一次）----
{
  const me = { kind: 'chess', uid: 1, id: 'chess_a' };
  const run = (dir) => {
    const ctx = makeCtx({
      board: boardOf([{ uid: 1, id: 'chess_a', row: 10, col: 5 }, { uid: 2, id: 'chess_b', row: 10, col: 6 }]),
      pieces: { 1: { area: 'board', kind: 'chess', uid: 1, id: 'chess_a', row: 10, col: 5 }, 2: { area: 'board', kind: 'chess', uid: 2, id: 'chess_b', row: 10, col: 6 } },
      active: { yanShip: true, visiShip: true },
      source: { piece: me, garrison: { desc: '已激活' }, bb: { count: 2 }, bbStr: { dir } },
    });
    runH('SERVER_ADD_BOND_POSITION', 'run', ctx);
    return ctx._st.layers;
  };
  add('gm.position', { front: run('front'), behind: run('behind') }, {});
}

// ---- 花费换层 / 刷新次数换层 ----
{
  const me = { kind: 'chess', uid: 1, id: 'chess_a' };
  const cost = makeCtx({
    pieces: { 1: me },
    stats: { gainedChess: 0, spent: 7, refreshes: 0 },
    source: { piece: me, garrison: { desc: '已激活' }, bb: { count: 2, layer: 2 }, bbStr: { bond: 'yanShip' } },
  });
  runH('SERVER_ADD_BOND_ROUND_COIN_COST', 'run', cost);
  const refresh = makeCtx({
    pieces: { 1: me },
    stats: { gainedChess: 0, spent: 0, refreshes: 3 },
    source: { piece: me, garrison: { desc: '已激活' }, bb: { multiplier: 1.5, max_layer: 4 }, bbStr: { bond: 'yanShip,visiShip' } },
  });
  runH('SERVER_ADD_REFRESH_CNT_MULTIPLIER_BOND_LAYER', 'run', refresh);
  add('gm.costrefresh', { cost: cost._st.layers, refresh: refresh._st.layers }, {});
}

// ---- SERVER_GAIN_BOND_LAYER_BY_REFRESH_CNT（每副本计数 / trigger 跳过）----
{
  const me = { kind: 'chess', uid: 7, id: 'chess_a' };
  const ctx = makeCtx({
    pieces: { 7: me },
    source: { piece: me, garrison: { desc: '已激活' }, bb: { refresh_cnt: 2, layer: 4 }, bbStr: { bond: 'yanShip' } },
  });
  runH('SERVER_GAIN_BOND_LAYER_BY_REFRESH_CNT', 'onRefresh', ctx, { trigger: false });
  runH('SERVER_GAIN_BOND_LAYER_BY_REFRESH_CNT', 'onRefresh', ctx, { trigger: false });
  runH('SERVER_GAIN_BOND_LAYER_BY_REFRESH_CNT', 'onRefresh', ctx, { trigger: true });
  runH('SERVER_GAIN_BOND_LAYER_BY_REFRESH_CNT', 'onRefresh', ctx, { trigger: false });
  add('gm.refreshcnt', { layers: ctx._st.layers, counters: ctx._st.counters }, {});
}

// ---- 价格 / 装备 / 免费刷新 ----
{
  const me = { kind: 'chess', uid: 1, id: 'chess_a' };
  const price = makeCtx({ source: { piece: me, bb: { price: 2.5 }, bbStr: {} } });
  runH('SERVER_CHESS_PRICE', 'onPrice', price, { kind: 'chess' });
  runH('SERVER_CHESS_PRICE', 'onPrice', price, null);
  const equip = makeCtx({
    source: { piece: me, bb: { count: 12 }, bbStr: { chess: 'it1, it2' } },
  });
  runH('SERVER_GAIN_EQUIP', 'run', equip);
  const equipBad = makeCtx({
    source: { piece: me, bb: { count: 1 }, bbStr: { chess: 'it1, missing' } },
  });
  runH('SERVER_GAIN_EQUIP', 'run', equipBad);
  const free = makeCtx({ source: { piece: me, bb: { count: 2 }, bbStr: {} } });
  runH('SERVER_GAIN_FREE_REFRESH_COUNT', 'run', free);
  add('gm.price', {
    prices: price._st.prices,
    equip: equip._st.items,
    equipBad: equipBad._st.items,
    free: free._st.free,
  }, {});
}

// ---- 池抽取：随机装备 / 精锐装备池 / 池内干员 ----
{
  const me = { kind: 'chess', uid: 1, id: 'chess_a' };
  const pools = {
    poolA: { weighted: [['it1', 1], ['it2', 3]], goldenWeights: [0, 5] },
    pool6: { tier: 4 },
  };
  const rand = makeCtx({
    pools, pieces: { 1: me },
    source: { piece: me, garrison: { desc: '普通' }, bb: { count: 2 }, bbStr: { round_list: '4,5', pool: 'poolA' } },
    rollItem: () => 'it3',
  });
  runH('SERVER_GAIN_RANDOM_EQUIP_CHESS_IN_POOL', 'run', rand);
  const randSkip = makeCtx({
    pools, pieces: { 1: me },
    source: { piece: me, garrison: { desc: '普通' }, bb: { count: 2 }, bbStr: { round_list: '5', pool: 'poolA' } },
    rollItem: () => 'it3',
  });
  runH('SERVER_GAIN_RANDOM_EQUIP_CHESS_IN_POOL', 'run', randSkip);
  const elite = makeCtx({
    pools, pieces: { 1: me },
    source: { piece: me, garrisonId: 'g_b', bb: { count: 2 }, bbStr: { pool: 'poolA' } },
  });
  runH('SERVER_POOL_EQUIP', 'run', elite);
  const poolCharBoard = boardOf([{ uid: 1, id: 'chess_a', row: 5, col: 1 }, { uid: 2, id: 'chess_b', row: 5, col: 2 }]);
  const poolChar = makeCtx({
    pools, pieces: { 1: poolCharBoard[0] },
    board: poolCharBoard,
    source: { piece: me, garrison: { desc: '普通' }, bb: { count: 2, check_count: 2 }, bbStr: { conditionkey: 'character_same_row', pool: 'pool6' } },
    rollPool: () => ({ kind: 'chess', id: 'chess_b', golden: true }),
  });
  runH('SERVER_POOL_CHAR', 'run', poolChar);
  const poolCharSkip = makeCtx({
    pools, pieces: { 1: boardOf([{ uid: 1, id: 'chess_a', row: 5, col: 1 }])[0] },
    board: boardOf([{ uid: 1, id: 'chess_a', row: 5, col: 1 }]),
    source: { piece: me, garrison: { desc: '普通' }, bb: { count: 2, check_count: 2 }, bbStr: { conditionkey: 'character_same_row', pool: 'pool6' } },
    rollPool: () => ({ kind: 'chess', id: 'chess_b', golden: true }),
  });
  runH('SERVER_POOL_CHAR', 'run', poolCharSkip);
  add('gm.pools', {
    rand: rand._st.items, randSkip: randSkip._st.items, elite: elite._st.items,
    poolChar: poolChar._st.chess, poolCharSkip: poolCharSkip._st.chess,
  }, {});
}

// ---- SERVER_MOST_BOND（并列洗牌 + 池内没有时换下一个）----
{
  const me = { kind: 'chess', uid: 1, id: 'chess_a' };
  const ctx = makeCtx({
    pieces: { 1: me },
    bondIds: ['yanShip', 'visiShip', 'deputShip'],
    counts: { yanShip: 2, visiShip: 2, deputShip: 1 },
    source: { piece: me, garrison: { desc: '普通' }, bb: {}, bbStr: {} },
    rollChess: (bond) => (bond === 'visiShip' ? 'chess_b' : null),
  });
  runH('SERVER_MOST_BOND', 'run', ctx);
  const skip = makeCtx({
    pieces: { 1: me },
    board: boardOf([{ uid: 1, id: 'chess_a', row: 5, col: 1 }]),
    bondIds: ['yanShip'],
    counts: { yanShip: 2 },
    source: { piece: me, garrison: { desc: '普通' }, bb: { check_count: 2 }, bbStr: { conditionkey: 'character_same_row' } },
    rollChess: () => 'chess_b',
  });
  runH('SERVER_MOST_BOND', 'run', skip);
  add('gm.mostbond', { hit: ctx._st.chess, skip: skip._st.chess }, {});
}

// ---- SERVER_SELL_CHESS_GAIN_SPECIAL_GOODS ----
{
  const me = { kind: 'chess', uid: 1, id: 'chess_a' };
  const mk = (over) => {
    const ctx = makeCtx({
      pools: { pool6: { tier: 4 }, maxPool: {} }, pieces: { 1: me },
      source: { piece: me, garrison: { desc: '普通' }, bb: {}, bbStr: { pool6: 'pool6', max_pool: 'maxPool' } },
      ...over,
    });
    runH('SERVER_SELL_CHESS_GAIN_SPECIAL_GOODS', 'onSold', ctx);
    return ctx._st.offers;
  };
  const queue = ['chess_a', 'chess_b', 'chess_a'];
  add('gm.sell', {
    list: mk({ rollPool: () => ({ kind: 'chess', id: queue.shift() }) }),
    empty: mk({ rollPool: () => null }),
    noTier: (() => {
      const ctx = makeCtx({
        pools: { pool6: {}, maxPool: {} }, pieces: { 1: me },
        source: { piece: me, garrison: { desc: '普通' }, bb: {}, bbStr: { pool6: 'pool6', max_pool: 'maxPool' } },
        rollPool: () => null,
      });
      runH('SERVER_SELL_CHESS_GAIN_SPECIAL_GOODS', 'onSold', ctx);
      return ctx._st.offers;
    })(),
  }, {});
}

// ---- 再触发：身前一格 / 远端最上最右 / 身前 N 格 / 复制 ----
{
  const me = { kind: 'chess', uid: 1, id: 'chess_a' };
  const mk = (key, bbStr, board, pieces = null) => {
    const ctx = makeCtx({
      board, pieces: pieces ?? {
        1: board[0], 2: { kind: 'chess', uid: 2, id: 'chess_b' },
        3: { kind: 'chess', uid: 3, id: 'chess_c' }, 4: { kind: 'chess', uid: 4, id: 'chess_d' },
      },
      source: { piece: me, garrison: { desc: '普通' }, bb: { count: 2 }, bbStr },
    });
    runH(key, 'run', ctx);
    return ctx._st.triggers;
  };
  const bFront = boardOf([{ uid: 1, id: 'chess_a', row: 10, col: 5 }, { uid: 2, id: 'chess_b', row: 10, col: 6 }]);
  const bFar = boardOf([
    { uid: 1, id: 'chess_a', row: 10, col: 5 }, { uid: 2, id: 'chess_b', row: 11, col: 3 }, { uid: 3, id: 'chess_b', row: 11, col: 6 },
  ]);
  const bChain = boardOf([
    { uid: 1, id: 'chess_a', row: 10, col: 5 }, { uid: 2, id: 'chess_b', row: 10, col: 6 }, { uid: 3, id: 'chess_c', row: 10, col: 7 },
  ]);
  add('gm.trigger', {
    front: mk('SERVER_TRIGGER_ANOTHER', { scope: 'front' }, bFront),
    far: mk('SERVER_TRIGGER_ANOTHER', { scope: 'farthest' }, bFar, {
      1: bFar[0], 2: { area: 'board', kind: 'chess', uid: 2, id: 'chess_b', row: 11, col: 3 },
      3: { area: 'board', kind: 'chess', uid: 3, id: 'chess_b', row: 11, col: 6 },
    }),
    frontCount: mk('SERVER_TRIGGER_FRONT_COUNT', { event: 'SERVER_GAIN' }, bChain),
    copyFront: mk('SERVER_FRONT_SAME_EFFECT_PREP_FIN', {}, bChain),
  }, {});
}

// ---- runGarrisonsOf / triggerGainEffects ----
{
  const ctx = makeCtx({ pieces: { 5: { kind: 'chess', uid: 5, id: 'chess_b' } } });
  const runOk = G.runGarrisonsOf(ctx, { kind: 'chess', uid: 5 }, 'SERVER_GAIN');
  const runBad = G.runGarrisonsOf(ctx, { kind: 'chess', uid: 5.5 }, 'SERVER_GAIN');
  const gain = G.triggerGainEffects(ctx, { kind: 'chess', uid: 5 });
  const gainBad = G.triggerGainEffects(ctx, { kind: 'item', uid: 5 });
  add('gm.exports', { runOk, runBad, gain, gainBad, triggers: ctx._st.triggers }, {});
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
