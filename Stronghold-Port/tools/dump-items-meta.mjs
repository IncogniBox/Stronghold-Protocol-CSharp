// tools/dump-items-meta.mjs
//
// content/items/meta.js 的基线：紧急调度券 / 寻呼模块 / 教鞭 / “神秘顾客”（悬赏 + 主动销毁）/ 画卷 / 天师古鼎。
// 内置 handler 在 fake registry 里预置，验证包装（base 保留 + 钩子覆盖）而不重写。
// 用法：node tools/dump-items-meta.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/items-meta.dump.json');
const M = await import('../reference/app/server/sim/content/items/meta.js');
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

// 数据视图（support/index 的 gameData：isCoreBond / itemKeyOf 用）
const DATA = {
  bonds: { yanShip: { isCore: true }, visiShip: { isCore: true }, maniShip: { isCore: true }, deputShip: {} },
  items: {
    yan_dagger_a: { effectRef: 'yan_dagger_a' }, yan_dagger: { effectRef: 'yan_dagger' },
    it_x: { effectRef: 'it_x' }, it1: { effectRef: 'it1' }, it2: { effectRef: 'it2' },
    chess_item_2_02_e: { id: 'chess_item_2_02_e' }, chess_item_4_01_e: { id: 'chess_item_4_01_e', name: '寻呼模块' },
    chess_item_6_01_m: { id: 'chess_item_6_01_m' }, chess_item_6_02_m: { id: 'chess_item_6_02_m' },
    chess_item_6_03_e: { id: 'chess_item_6_03_e' }, chess_item_6_03_m: { id: 'chess_item_6_03_m' },
  },
  chess: { chess_a: { bonds: ['yanShip'] }, chess_b: { bonds: ['deputShip'] } },
  garrisons: {}, bands: {}, effects: {},
};
SUPPORT.setGameData(DATA);

const ITEMS = {
  chess_item_2_02_e: { id: 'chess_item_2_02_e', buffs: [{ key: 'use_equip_reward_random_char_chess_in_shop', bb: { count: 2 } }] },
  chess_item_4_01_e: { id: 'chess_item_4_01_e', name: '寻呼模块', buffs: [{ key: 'use_equip_reward_special_goods_char_chess', bb: { refresh_cnt: 2, choice_cnt: 2 } }] },
  chess_item_6_01_m: { id: 'chess_item_6_01_m', buffs: [{ key: 'trap_disney_special', bb: { count: 3 } }] },
  chess_item_6_02_m: { id: 'chess_item_6_02_m' },
  chess_item_6_03_e: { id: 'chess_item_6_03_e', buffs: [{ key: 'equip_with_another_gain_coin_when_gain_char', bb: { count: 2, max: 3, other_equip: 'yan_dagger', bond: 'yanShip' } }] },
  chess_item_6_03_m: { id: 'chess_item_6_03_m' },
};
const CHESS = { chess_a: { bonds: ['yanShip'] }, chess_b: { bonds: ['deputShip'] } };
const ENEMIES = { e1: {}, e2: {}, e4: {} };

const makeRegistry = (pre = {}) => ({
  map: new Map(Object.entries(pre)),
  get(k) { return this.map.get(k); },
  item(id, h) { this.map.set('item:' + id, h); },
});

function makeCtx(over = {}) {
  const st = {
    grants: [], items: [], slots: [], offers: [], toasts: [], funds: [], bounties: [], adds: [], counters: {},
    grantsOpts: [], setSlots: [],
  };
  const ctx = {
    data: { choices: { cards: { bounty: [] } } },
    gd: {
      item: (id) => ITEMS[id] ?? null,
      chess: (id) => CHESS[id] ?? null,
      enemy: (k) => ENEMIES[k] ?? null,
      bond: (id) => DATA.bonds[id] ?? null,
      inactiveEnemies: new Set(['e4']),
    },
    rng: RNG.createRng(1),
    round: 3,
    seat: 3,
    bondActive: (id) => !!over.active?.[id],
    isCoreBond: (id) => !!DATA.bonds[id]?.isCore,
    itemKeyOf: (id) => SUPPORT.itemKeyOf(id),
    shopLevel: () => 6,
    shopSlots: () => over.slots ?? [],
    setShopSlot: (i, v) => { st.setSlots.push([i, v]); (over.slots ?? [])[i] = v; },
    grantChess: (id, opts = {}) => {
      st.grants.push(id); st.grantsOpts.push(opts);
      return over.grantChess ? over.grantChess(id) : id;
    },
    grantItem: (id, opts = {}) => { st.items.push([id, opts.source ?? null]); return id; },
    pieceBonds: (uid) => (over.pieceBonds?.[uid] ?? []),
    piece: (uid) => over.pieces?.[uid] ?? null,
    chessRecord: (id) => CHESS[id] ?? null,
    rollChess: (opts) => {
      if (!over.roll) return null;
      const id = over.roll.shift();
      return id && opts.filter(id) ? id : null;
    },
    offerChess: (ids, opts) => st.offers.push([ids, opts.source]),
    toast: (m, k) => st.toasts.push([m, k]),
    offerBountyChoice: (cards, itemId) => {
      st.offers.push(['bounty', cards.map((c) => c.enemyKey), itemId]);
      return over.offerResult ?? { ok: true };
    },
    addBounty: (card) => { st.bounties.push(card.enemyKey); return over.addBounty ?? true; },
    teammates: () => over.mates ?? [],
    source: { piece: over.source?.piece ?? null, holder: over.source?.holder ?? null },
    counter: (k) => st.counters[k] ?? 0,
    incCounter: (k) => { st.counters[k] = (st.counters[k] ?? 0) + 1; },
    addFunds: (n, r) => st.funds.push([n, r]),
    _st: st,
  };
  return ctx;
}

// ---- 紧急调度券：两次尝试（第一次失败 → tried 重试），第二次成功 ----
{
  const slots = [{ kind: 'chess', id: 'c1' }, { kind: 'item' }, { kind: 'chess', id: 'c2', sold: true }, { kind: 'chess', id: 'c3' }, null];
  const ctx = makeCtx({ slots, grantChess: (id) => (id === 'c1' ? null : id) });
  const reg = makeRegistry();
  M.registerMeta(reg);
  reg.get('item:chess_item_2_02_e').onEquip(ctx, { item: { id: 'chess_item_2_02_e' } });
  add('im.shop', { grants: ctx._st.grants, setSlots: ctx._st.setSlots, slots }, {});
}

// ---- 寻呼模块：同盟约刷新（不重复）+ 无同盟约时的 warn ----
{
  const ctx = makeCtx({ pieceBonds: { 5: ['yanShip'] }, roll: ['chess_a', 'chess_b', 'chess_a'] });
  const reg = makeRegistry();
  M.registerMeta(reg);
  const h = reg.get('item:chess_item_4_01_e');
  h.onEquip(ctx, { item: { id: 'chess_item_4_01_e' }, target: { uid: 5 } });
  const hit = { offers: ctx._st.offers, toasts: ctx._st.toasts };

  const ctx2 = makeCtx({ pieceBonds: { 5: ['deputShip'] } });
  const reg2 = makeRegistry();
  M.registerMeta(reg2);
  reg2.get('item:chess_item_4_01_e').onEquip(ctx2, { item: { id: 'chess_item_4_01_e' }, target: { uid: 5 } });
  add('im.pager', { hit, miss: { offers: ctx2._st.offers, toasts: ctx2._st.toasts } }, {});
}

// ---- 教鞭：只收 perfect 且敌人可出现的卡；offer 失败写回 ev ----
{
  const cards = [
    { enemyKey: 'e1', payout: 'perfect' }, { enemyKey: 'e2', payout: 'kill' },
    { enemyKey: 'e3', payout: 'perfect' }, { enemyKey: 'e4', payout: 'perfect' },
  ];
  const run = (offerResult) => {
    const ctx = makeCtx({ offerResult });
    ctx.data.choices.cards.bounty = cards;
    const reg = makeRegistry();
    M.registerMeta(reg);
    const ev = { item: { id: 'chess_item_6_03_m' } };
    reg.get('item:chess_item_6_03_m').onArt(ctx, ev);
    return { offers: ctx._st.offers, error: ev.error ?? null, detail: ev.detail ?? null };
  };
  add('im.whip', { ok: run({ ok: true }), bad: run({ ok: false, error: 'NO_TARGET', detail: 'x' }) }, {});
}

// ---- “神秘顾客”：band 悬赏随机；空卡时回落 base.onArt ----
{
  const cards = [
    { enemyKey: 'e1', effectId: 'enemeyeffect_b_1' }, // 不匹配家族前缀（拼写故意不同）
    { enemyKey: 'e1', effectId: 'enemyeffect_b_1' },
    { enemyKey: 'e2', effectId: 'enemyeffect_b_2' },
    { enemyKey: 'e3', effectId: 'enemyeffect_b_3' },
    { enemyKey: 'e4', effectId: 'enemyeffect_b_4' },
  ];
  const ctx = makeCtx();
  ctx.data.choices.cards.bounty = cards;
  const baseCalls = [];
  const reg = makeRegistry({ 'item:chess_item_6_01_m': { onArt: () => baseCalls.push('base') } });
  M.registerMeta(reg);
  const ev = { item: { id: 'chess_item_6_01_m' } };
  reg.get('item:chess_item_6_01_m').onArt(ctx, ev);
  const hit = { bounties: ctx._st.bounties, error: ev.error ?? null, baseCalls };

  const ctx2 = makeCtx();
  const reg2 = makeRegistry({ 'item:chess_item_6_01_m': { onArt: () => baseCalls.push('base2') } });
  M.registerMeta(reg2);
  reg2.get('item:chess_item_6_01_m').onArt(ctx2, { item: { id: 'chess_item_6_01_m' } });
  add('im.mystery.art', { hit, empty: { bounties: ctx2._st.bounties, baseCalls } }, {});
}

// ---- 画卷：目标快照 + 复制干员与装备；无目标 / 手牌满 ----
{
  const run = (targets, grant) => {
    const ctx = makeCtx({ grantChess: () => grant });
    const reg = makeRegistry();
    M.registerMeta(reg);
    const ev = { item: { id: 'chess_item_6_02_m' }, targets };
    reg.get('item:chess_item_6_02_m').onArt(ctx, ev);
    return { grants: ctx._st.grants, opts: ctx._st.grantsOpts, items: ctx._st.items, error: ev.error ?? null, detail: ev.detail ?? null };
  };
  add('im.scroll', {
    ok: run([{ kind: 'item' }, { kind: 'chess', id: 'chess_a', items: [{ id: 'it1' }, { id: 'it2' }] }], {}),
    noTarget: run([{ kind: 'item' }], {}),
    handFull: run([{ kind: 'chess', id: 'chess_a', items: [{ id: 'it1' }] }], null),
  }, {});
}

// ---- “神秘顾客”主动销毁：+资金并把道具交给座位顺序的下一位 ----
{
  const mates = [];
  const run = (reason) => {
    const ctx = makeCtx();
    ctx.seat = 3;
    ctx._mates = mates;
    ctx.teammates = () => [
      { seat: 7, grantItem: (id, o) => mates.push([7, id, o.source]) },
      { seat: 3, grantItem: (id, o) => mates.push([3, id, o.source]) },
      { seat: 5, grantItem: (id, o) => mates.push([5, id, o.source]) },
    ];
    const reg = makeRegistry();
    M.registerMeta(reg);
    reg.get('item:chess_item_6_01_m').onDestroy(ctx, { reason, item: { id: 'chess_item_6_01_m' } });
    return { funds: ctx._st.funds, mates: mates.slice() };
  };
  add('im.mystery.destroy', { player: run('player'), other: run('battle') }, {});
}

// ---- 天师古鼎：获得【炎】干员时的资金（计数封顶 / 成员资格 / base 链） ----
{
  const run = (opts = {}) => {
    const ctx = makeCtx({
      active: { yanShip: true, maniShip: true },
      pieceBonds: { 42: opts.bonds ?? ['yanShip'] },
      pieces: { 42: { kind: 'chess', uid: 42, id: 'chess_a', items: [{ uid: 7, id: 'it_x' }, { uid: 8, id: 'yan_dagger_a' }] } },
      source: { piece: { kind: 'chess', uid: 7, id: 'chess_item_6_03_e' }, holder: { kind: 'chess', uid: 42, id: 'chess_a' } },
    });
    if (opts.counter != null) ctx._st.counters['cauldron:7:3'] = opts.counter;
    ctx.source = opts.source ?? ctx.source;
    const baseCalls = [];
    const reg = makeRegistry({ 'item:chess_item_6_03_e': { onGain: () => baseCalls.push('base') } });
    M.registerMeta(reg);
    reg.get('item:chess_item_6_03_e').onGain(ctx, { kind: 'chess', piece: true });
    return { funds: ctx._st.funds, counters: ctx._st.counters, baseCalls };
  };
  add('im.cauldron', {
    hit: run(),
    maxed: run({ counter: 3 }),
    notMember: run({ bonds: ['deputShip'] }),
    notYan: run({ source: { piece: { kind: 'chess', uid: 7, id: 'chess_item_6_03_m' }, holder: { kind: 'chess', uid: 42, id: 'chess_a' } } }),
  }, {});
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
