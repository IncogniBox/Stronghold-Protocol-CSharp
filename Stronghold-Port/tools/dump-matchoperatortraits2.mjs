// tools/dump-matchoperatortraits2.mjs
//
// server/match/operatorTraits.js 的备战钩子面（operatorTraitHandler / hasTraitFor）对拍：
// gainItem 展开、when 改写、按钩子过滤、插件的宿主 id、空 meta。
// 用法：node tools/dump-matchoperatortraits2.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchoperatortraits2.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const OT = await import('../reference/app/server/match/operatorTraits.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
const { createRng } = await import('../reference/app/server/sim/rng.js');

const FILES = [
  'config', 'tuning', 'chess', 'bonds', 'bands', 'garrisons', 'items', 'effects', 'choices',
  'enemies', 'factions', 'waves', 'stages', 'bosses', 'tokens', 'backups', 'support',
];
const data = {};
for (const f of FILES) data[f] = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f + '.json'), 'utf8'));
const gd = new GameData(data, 'mode_multi_hard');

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
const err = (e) => ({ code: e && e.code || null, message: e ? e.message : null });

const itemId = (gd.shopItemsByTier[1] || [])[0] || Object.keys(data.items).sort()[0];
const bondId = gd.bondIds[0];

const traitA = {
  garrisonId: 'g_a', operatorTrait: {
    charId: 'char_fx_a', elite: false, pluginId: 'fx',
    spec: {
      meta: {
        on: [
          { when: 'gain', do: [{ gainItem: { item: itemId, count: 3 } }, { funds: { amount: 2 } }] },
          { when: 'deploy', if: { round: 3 }, do: [{ layers: { bond: bondId, amount: 1 } }] },
          { when: 'roundStart', do: [{ funds: { amount: { add: [1, 2] } } }] },
          { when: 'buy', if: { chance: 1 }, do: [{ gainItem: { item: itemId } }] },
          { when: 'sold', do: [{ gainItem: { item: itemId, count: 0 } }] },
          { when: 'merge', do: [{ gainItem: { item: itemId, count: 2.7 } }] },
        ],
      },
    },
  },
};
const traitB = {
  garrisonId: 'g_b', operatorTrait: {
    charId: 'char_fx_b', elite: true, pluginId: 'fx',
    spec: { meta: { on: [{ when: 'battleResult', do: [{ layers: { bond: bondId, amount: 2 } }] }, { when: 'levelUp', do: [{ funds: { amount: 1 } }] }] } },
  },
};
const traitC = { garrisonId: 'g_c', operatorTrait: { charId: 'char_fx_c', elite: false, pluginId: 'fx', spec: {} } };
const traitD = {
  garrisonId: 'g_d', operatorTrait: {
    charId: 'char_fx_d', elite: false,
    spec: { meta: { on: [{ when: 'gain', do: [{ funds: { amount: 1 } }] }] } },
  },
};

const traits = [traitA.operatorTrait, traitB.operatorTrait, traitC.operatorTrait, traitD.operatorTrait];
const HOOKS = ['onTraitGain', 'onTraitDeploy', 'onRoundStart', 'onBuy', 'onSold', 'onMerge', 'onLevelUp', 'onBattleResult', 'onUnknown'];

const ctxDesc = { round: 3, seed: 7 };
function mkCtx(d) {
  const log = [];
  const ctx = {
    round: d.round, rng: createRng(d.seed), bonds: { [bondId]: { active: true, tier: 2 } },
    bond: (id) => ({ [bondId]: { active: true, tier: 2 } })[id] ?? null,
    bondActive: (id) => id === bondId,
    addFunds: (n) => log.push(['funds', n]),
    addLayers: (b, n, o) => log.push(['layers', b, n, o && o.reason]),
    grantItem: (id, o) => log.push(['item', id, o && o.source]),
  };
  return { ctx, log };
}

traits.forEach((tr, ti) => {
  HOOKS.forEach((hook) => {
    const name = 'trait.' + ti + '.' + hook;
    try {
      const h = OT.operatorTraitHandler(tr, hook);
      const { ctx, log } = mkCtx(ctxDesc);
      const ev = {};
      const keys = Object.keys(h);
      for (const k of keys) h[k](ctx, ev);
      put(name, { keys, log, ev });
    } catch (e) {
      put(name, { error: err(e) });
    }
  });
});

put('hasTraitFor', [
  OT.hasTraitFor(gd, 'char_498_inside'),
  OT.hasTraitFor(gd, 'char_fx_a'),
]);

// 合成 garrison 表：HasTraitFor 找得到 / 找不到
const dataTrait = {
  ...data,
  garrisons: { ...data.garrisons, g_fx: { garrisonId: 'g_fx', operatorTrait: { charId: 'char_fx_z', elite: false, pluginId: 'fx', spec: {} } } },
};
const gdTrait = new GameData(dataTrait, 'mode_multi_hard');
put('hasTraitFor.synthetic', [
  OT.hasTraitFor(gdTrait, 'char_fx_z'),
  OT.hasTraitFor(gdTrait, 'char_fx_y'),
]);

writeFileSync(OUT, JSON.stringify({
  items: Object.entries(got).map(([name, want]) => ({ name, want })),
  probes: { traits, hooks: HOOKS, ctx: ctxDesc, traitGarrison: { id: 'g_fx', rec: dataTrait.garrisons.g_fx } },
}, null, 1));
console.log('matchoperatortraits2: ' + Object.keys(got).length + ' items -> ' + OUT);
