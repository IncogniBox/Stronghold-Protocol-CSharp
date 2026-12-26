// tools/dump-bondaddon-meta.mjs
//
// content/bonds/addon/meta.js 的基线：助力（onPrepEnd 给所有激活盟约加层）、远见（层数换资金 / 价格折扣锁存）、
// 奇迹（手动刷新免单概率）、prepend 全局标记。handler 的对象形状与 match 层的 registry 一致。
// 用法：node tools/dump-bondaddon-meta.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/bondaddon-meta.dump.json');
const M = await import('../reference/app/server/sim/content/bonds/addon/meta.js');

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

const BUFFS = {
  deputShip: [{ key: 'bond_activated_add_layer', bb: { layer: 1, more_layer: 2 } }],
  visiShip: [
    { key: 'bond_multi_layer_char_goods_price_bond_discount', bb: { layer1: 3, layer2: 6, discount: 2, bond: 'visiShip' } },
    { key: 'bond_layer_gain_coin', bb: { layer: 3, count: 2 } },
  ],
  miraShip: [{ key: 'bond_refresh_shop_next_free', bb: { baseprob: 0.1, prob: 0.1 } }],
};
const CHESS = { chess_visi: { bonds: ['visiShip'] }, chess_other: { bonds: ['deputShip'] } };

function makeCtx({ phase = 'BATTLE', states = {}, counters = {}, rng = 0, free = 0 } = {}) {
  const st = { funds: [], pending: [], toasts: [], layers: [], prices: [], free };
  const ctx = {
    data: { bonds: { deputShip: { buffs: BUFFS.deputShip }, visiShip: { buffs: BUFFS.visiShip }, miraShip: { buffs: BUFFS.miraShip } } },
    phase,
    round: 5,
    bondActive: (id) => !!(states[id] && states[id].active),
    bond: (id) => states[id] ?? null,
    bonds: () => states,
    layers: (id) => states[id]?.layers ?? 0,
    counter: (k) => counters[k],
    setCounter: (k, v) => { counters[k] = v; },
    addPendingFunds: (n) => st.funds.push(['pending', n]),
    addFunds: (n, r) => st.funds.push(['funds', n, r]),
    toast: (m, k) => st.toasts.push([m, k]),
    addLayers: (id, n, o) => st.layers.push([id, n, o.requireActive, o.reason]),
    chessRecord: (id) => CHESS[id] ?? null,
    modifyPrice: (d) => st.prices.push(d),
    rng: () => rng,
    grantFreeRefresh: (n) => { if (n > 0) st.free += n; return st.free; },
    _st: st,
  };
  return ctx;
}

function registryOf() {
  const reg = { globals: {}, bonds: {}, global(id, h) { this.globals[id] = h; }, bond(id, h) { this.bonds[id] = h; } };
  M.registerMeta(reg);
  return reg;
}

// ---- prepend：onPrepEnd 记下这一回合 ----
{
  const ctx = makeCtx();
  registryOf().globals.bondaddon_prepend.onPrepEnd(ctx);
  add('bondaddon.prepend', { counters: { prepEndedRound: ctx.counter('bondaddon:prepEndedRound') } }, {});
}

// ---- 助力：tier 2 用 more_layer，tier 1 用 layer；只给激活的盟约加 ----
{
  const states = { deputShip: { active: true, tier: 2 }, visiShip: { active: true, tier: 1 }, miraShip: { active: false, tier: 1 } };
  const ctx = makeCtx({ states });
  registryOf().bonds.deputShip.onPrepEnd(ctx);
  add('bondaddon.deput', { layers: ctx._st.layers, counters: {} }, {});
}

// ---- 远见：层数换资金（BATTLE 直接发 / PREP 已 prepEnd 记 pending）+ 折扣锁存 + onPrice ----
{
  const states = { visiShip: { active: true, tier: 1, layers: 7 } };
  const counters = { 'bondaddon:visi:paid': 1, 'bondaddon:visi:disc': 0 };
  const ctx = makeCtx({ states, counters });
  const h = registryOf().bonds.visiShip;
  h.onActiveBonds(ctx);
  const afterSettle = { funds: ctx._st.funds.slice(), toasts: ctx._st.toasts.length, disc: ctx.counter('bondaddon:visi:disc'), paid: ctx.counter('bondaddon:visi:paid') };
  ctx.phase = 'PREP';
  ctx.setCounter('bondaddon:prepEndedRound', 5);
  states.visiShip.layers = 10;
  h.onRoundStart(ctx);
  const prepSettle = { funds: ctx._st.funds.slice(), pending: ctx._st.pending.slice(), disc: ctx.counter('bondaddon:visi:disc') };
  ctx.modifyPrice && h.onPrice(ctx, { kind: 'chess', id: 'chess_visi' });
  h.onPrice(ctx, { kind: 'chess', id: 'chess_other' });
  h.onPrice(ctx, { kind: 'item', id: 'chess_visi' });
  add('bondaddon.visi', {
    afterSettle, prepSettle,
    prices: ctx._st.prices,
    toasts: ctx._st.toasts.map(([m]) => m.msgid),
    counters,
  }, {});
}

// ---- 奇迹：手动刷新免单概率（baseprob + prob·L，封顶 1）----
{
  const mira = (rng) => {
    const states = { miraShip: { active: true, tier: 1, layers: 4 } };
    const ctx = makeCtx({ states, rng, free: 0 });
    const h = registryOf().bonds.miraShip;
    h.onRefresh(ctx, { trigger: false });
    const first = { free: ctx._st.free, toasts: ctx._st.toasts.map(([m]) => m.msgid) };
    h.onRefresh(ctx, { trigger: true });
    return { first, afterTrigger: ctx._st.free };
  };
  const hasFree = (() => {
    const ctx = makeCtx({ states: { miraShip: { active: true, tier: 1, layers: 4 } }, rng: 0.9, free: 1 });
    registryOf().bonds.miraShip.onRefresh(ctx, { trigger: false });
    return { free: ctx._st.free, toasts: ctx._st.toasts.length };
  })();
  add('bondaddon.mira', { hit: mira(0.4), miss: mira(0.6), alreadyFree: hasFree }, {});
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
