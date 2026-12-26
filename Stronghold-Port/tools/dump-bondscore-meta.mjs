// tools/dump-bondscore-meta.mjs
//
// content/bonds/core.js 的准备侧基线：维多利亚“维式重锤”里程碑（payHammers）与 registerMeta 的钩子包装。
// 用法：node tools/dump-bondscore-meta.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/bondscore-meta.dump.json');
const CORE = await import('../reference/app/server/sim/content/bonds/core.js');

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
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

const makeCtx = (over = {}) => {
  const st = { counters: {}, items: [], toasts: [], pools: [] };
  const ctx = {
    data: { bonds: { victoriaShip: { buffs: [{ key: 'bond_layer_added_reward_equip', bb: over.bb ?? { layer: 3, count: 1, pool: 'pool_h' } }] } } },
    round: over.round ?? 4,
    bondActive: (id) => (over.active === undefined ? true : over.active),
    layers: (id) => over.layers ?? 0,
    counter: (k) => st.counters[k] ?? 0,
    setCounter: (k, v) => { st.counters[k] = v; },
    rollItem: ({ pool }) => { st.pools.push(pool); return over.item === undefined ? 'hammer' : over.item; },
    grantItem: (id, o = {}) => { st.items.push([id, o.source ?? null]); return over.grantFail ? null : id; },
    toast: (m, k) => st.toasts.push([m, k]),
    _st: st,
  };
  return ctx;
};
const snap = (ctx) => ({
  counters: ctx._st.counters, items: ctx._st.items, pools: ctx._st.pools,
  toasts: ctx._st.toasts.map(([m]) => (m && m.msgid ? m.msgid : m)),
});

// ---- 基本：6 层 / 每 3 层 1 件 ----
{
  const ctx = makeCtx({ layers: 6 });
  const first = CORE.payHammers(ctx);
  const second = CORE.payHammers(ctx);
  add('bc.pay', { first, second, ...snap(ctx) }, {});
}

// ---- rewardPerRound：每回合上限 + 换回合重置 ----
{
  const ctx = makeCtx({ layers: 9, bb: { layer: 3, count: 1, pool: 'pool_h', rewardPerRound: 1 } });
  const first = CORE.payHammers(ctx);
  const sameRound = CORE.payHammers(ctx);
  const fresh = { counters: { ...ctx._st.counters }, items: ctx._st.items.length };
  ctx.round = 5;
  const nextRound = CORE.payHammers(ctx);
  add('bc.round', { first, sameRound, fresh, nextRound, ...snap(ctx) }, {});
}

// ---- 未激活 / 授予失败 ----
{
  const inactive = makeCtx({ layers: 6, active: false });
  const off = CORE.payHammers(inactive);
  const fail = makeCtx({ layers: 6, grantFail: true });
  const failed = CORE.payHammers(fail);
  const noItem = makeCtx({ layers: 6, item: null });
  const none = CORE.payHammers(noItem);
  add('bc.guards', { off, failed, none, failSnap: snap(fail), noItemSnap: snap(noItem) }, {});
}

// ---- registerMeta：保留既有 handler（before 先跑），onLayers 只看维多利亚 ----
{
  const log = [];
  const registry = {
    got: null,
    get(k) { return this.got; },
    bond(id, h) { this.bondId = id; this.handler = h; },
  };
  registry.got = {
    onRoundStart: () => log.push('before:round'),
    onLayers: () => log.push('before:layers'),
  };
  CORE.registerMeta(registry);
  const ctx = makeCtx({ layers: 6 });
  registry.handler.onLayers(ctx, { bondId: 'otherShip' });
  const other = { log: log.slice(), items: ctx._st.items.length };
  registry.handler.onLayers(ctx, { bondId: 'victoriaShip' });
  registry.handler.onRoundStart(ctx);
  add('bc.register', {
    bondId: registry.bondId,
    other,
    after: { log: log.slice(), items: ctx._st.items.length, counters: ctx._st.counters },
  }, {});
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
