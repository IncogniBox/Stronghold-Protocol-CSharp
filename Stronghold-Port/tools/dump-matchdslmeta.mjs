// tools/dump-matchdslmeta.mjs
//
// server/match/dslMeta.js 的对拍：compileDslMeta / registerDslMeta（备战期钩子、条件、三个动作、错误码）。
// 用法：node tools/dump-matchdslmeta.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchdslmeta.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const D = await import('../reference/app/server/match/dslMeta.js');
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
  if (v instanceof Set) return canon([...v].sort());
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const got = {};
const put = (name, value) => { got[name] = canon(value); };

const item = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data/items.json'), 'utf8'));
const itemId = Object.keys(item).sort()[0];

const spec1 = {
  dsl: 1, pluginId: 'fx', budget: 10,
  meta: {
    key: 'effect:fx:m1',
    on: [
      { when: 'roundStart', do: [{ funds: { amount: 3 } }, { layers: { bond: 'yanShip', amount: 2 } }, { gainItem: { item: itemId } }] },
      { when: 'income', if: { round: 5 }, do: [{ funds: { amount: 7, setIncome: true } }] },
      { when: 'roundStart', if: { round: 3 }, do: [{ funds: { amount: 1 } }] },
      { when: 'buy', if: { bondActive: { id: 'yanShip', tier: 2 } }, do: [{ layers: { bond: 'yanShip', amount: { add: [1, 2] } } }] },
      { when: 'sell', if: { chance: 1 }, do: [{ funds: { amount: -2 } }] },
      { when: 'refresh', if: { chance: 0 }, do: [{ funds: { amount: 9 } }] },
      { when: 'merge', do: [] },
      { when: 'levelUp', do: [{ gainItem: { item: '' } }, { layers: { bond: 'yanShip', amount: 0 } }] },
      { when: 'battleResult', do: [{ layers: { bond: 'sargonShip', amount: 4 } }] },
    ],
  },
};
const spec2 = {
  dsl: 1, pluginId: 'fx',
  meta: {
    key: 'effect:fx:m2',
    on: [
      { when: 'roundStart', if: { bondActive: 'sargonShip' }, do: [{ funds: { amount: { mul: [2, 3] } } }, { gainItem: { item: itemId } }] },
      { when: 'roundStart', if: { bondActive: { id: 'lateranoShip', tier: 9 } }, do: [{ funds: { amount: 50 } }] },
      { when: 'income', do: [{ funds: { amount: 5, setIncome: true } }] },
    ],
  },
};
const badVersion = { dsl: 2, pluginId: 'fx', meta: { key: 'effect:fx:m', on: [] } };
const badTrigger = { dsl: 1, pluginId: 'fx', meta: { key: 'effect:fx:m', on: [{ when: 'bogus', do: [] }] } };
const noMeta = { dsl: 1, pluginId: 'fx' };
const noPlugin = { dsl: 1, meta: { key: 'effect:fx:m', on: [{ when: 'roundStart', do: [] }] } };
const mismatch = { dsl: 1, pluginId: 'bar', meta: { key: 'effect:fx:m', on: [{ when: 'roundStart', do: [] }] } };
const badKey = { dsl: 1, pluginId: 'fx', meta: { key: 'band:fx:m', on: [{ when: 'roundStart', do: [] }] } };

const specs = [spec1, spec2, badVersion, badTrigger, noMeta, noPlugin, mismatch, badKey];
const HOOKS = ['onRoundStart', 'onIncome', 'onBuy', 'onSold', 'onRefresh', 'onMerge', 'onLevelUp', 'onBattleResult'];

const fullCtx = {
  round: 5, seed: 7, bonds: { yanShip: { active: true, tier: 3 }, sargonShip: { active: false, tier: 1 } },
  bondActive: { yanShip: true, sargonShip: false },
  has: { rng: true, bond: true, bonds: true, bondActive: true, addFunds: true, addLayers: true, grantItem: true },
};
const bondsOnlyCtx = {
  round: 3, seed: 11, bonds: { yanShip: { active: true, tier: 1 }, sargonShip: { active: true, tier: 2 } },
  bondActive: {}, has: { rng: true, bond: false, bonds: true, bondActive: true, addFunds: true, addLayers: true, grantItem: true },
};
const bareCtx = {
  round: 5, seed: 1, bonds: {}, bondActive: {},
  has: { rng: false, bond: false, bonds: false, bondActive: false, addFunds: false, addLayers: false, grantItem: false },
};

function mkCtx(d) {
  const log = [];
  const ctx = { round: d.round };
  if (d.has.rng) ctx.rng = createRng(d.seed);
  if (d.has.bonds) ctx.bonds = d.bonds;
  if (d.has.bond) ctx.bond = (id) => d.bonds[id] ?? null;
  if (d.has.bondActive) ctx.bondActive = (id) => !!d.bondActive[id];
  if (d.has.addFunds) ctx.addFunds = (n) => log.push(['funds', n]);
  if (d.has.addLayers) ctx.addLayers = (b, n, o) => log.push(['layers', b, n, o && o.reason]);
  if (d.has.grantItem) ctx.grantItem = (id, o) => log.push(['item', id, o && o.source]);
  return { ctx, log };
}

const cases = [
  { spec: 0, ctx: fullCtx, hooks: HOOKS },
  { spec: 0, ctx: bondsOnlyCtx, hooks: HOOKS },
  { spec: 0, ctx: bareCtx, hooks: HOOKS },
  { spec: 1, ctx: fullCtx, hooks: HOOKS },
  { spec: 1, ctx: bondsOnlyCtx, hooks: HOOKS },
  { spec: 1, ctx: bareCtx, hooks: HOOKS },
  { spec: 2, ctx: fullCtx, hooks: HOOKS },
  { spec: 3, ctx: fullCtx, hooks: HOOKS },
  { spec: 4, ctx: fullCtx, hooks: HOOKS },
  { spec: 5, ctx: fullCtx, hooks: HOOKS },
  { spec: 6, ctx: fullCtx, hooks: HOOKS },
  { spec: 7, ctx: fullCtx, hooks: HOOKS },
];

cases.forEach((c, i) => {
  const { ctx, log } = mkCtx(c.ctx);
  const ev = {};
  try {
    const handler = D.compileDslMeta(specs[c.spec], { pluginId: 'fx' });
    for (const h of c.hooks) if (typeof handler[h] === 'function') handler[h](ctx, ev);
    put('run.' + i, { keys: Object.keys(handler).sort(), log, ev });
  } catch (e) {
    put('run.' + i, { error: { code: e.code || null, message: e.message } });
  }
});

// registerDslMeta：键前缀与注册面
const registerCases = [
  { spec: 0, opts: { pluginId: 'fx' } },
  { spec: 1, opts: { pluginId: 'fx' } },
  { spec: 7, opts: { pluginId: 'fx' } },
  { spec: 5, opts: { pluginId: 'fx' } },
];
registerCases.forEach((c, i) => {
  const registered = [];
  const registry = { register: (key, handler) => registered.push([key, Object.keys(handler).sort()]) };
  try {
    D.registerDslMeta(registry, specs[c.spec], c.opts);
    put('register.' + i, { registered });
  } catch (e) {
    put('register.' + i, { error: { code: e.code || null, message: e.message }, registered });
  }
});

put('hooks', D.compileDslMeta(spec1, { pluginId: 'fx' }) ? Object.keys(D.compileDslMeta(spec1, { pluginId: 'fx' })) : []);

writeFileSync(OUT, JSON.stringify({ items: Object.entries(got).map(([name, want]) => ({ name, want })), probes: { specs, cases, registerCases, itemId } }, null, 1));
console.log('matchdslmeta: ' + Object.keys(got).length + ' items -> ' + OUT);
