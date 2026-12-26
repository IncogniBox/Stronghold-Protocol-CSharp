// tools/dump-choices-meta.mjs
//
// content/choices.js 的备战侧基线：bountyOf / mapAliases / gateOf / benchGate / hasBattlePart / choiceCardIds，
// 以及 registerMeta 注册的 BOUNTY / ITEM / TACTIC handler（onChoicePick / onPrepEnd）。
// 用真实 data/effects.json + choices.json + items.json 做全量扫描。
// 用法：node tools/dump-choices-meta.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/choices-meta.dump.json');
const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const DATA = {
  effects: read('effects.json'), choices: read('choices.json'), items: read('items.json'),
  bonds: read('bonds.json'), chess: read('chess.json'), enemies: read('enemies.json'),
  garrisons: read('garrisons.json'), bands: read('bands.json'),
};
const SUPPORT = await import('../reference/app/server/sim/content/support/index.js');
SUPPORT.setGameData(DATA);
const C = await import('../reference/app/server/sim/content/choices.js');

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

const ids = C.choiceCardIds(DATA);
const cardOf = (family, id) => (DATA.choices.cards?.[family] ?? []).find((c) => c && c.effectId === id) ?? null;

function makeCtx(over = {}) {
  const st = { bounties: [], items: [], chess: [], layers: [], funds: [], free: 0, effects: [], devices: [], counters: {} };
  const ctx = {
    data: DATA,
    source: over.source ?? { kind: 'choice' },
    round: 5,
    gd: { enemy: (k) => (k ? { id: k } : null), item: (id) => DATA.items[id] ?? null },
    hand: () => over.hand ?? [],
    temp: () => over.temp ?? [],
    addBounty: (b) => st.bounties.push(b),
    grantItem: (id, o = {}) => st.items.push([id, o.source ?? null]),
    grantChess: (id, o = {}) => st.chess.push([id, o.source ?? null]),
    rollChess: (o) => (over.rollChess ? over.rollChess(o.bond, o.maxTier) : null),
    rollPool: (id) => (over.rollPool ? over.rollPool(id) : null),
    rollItem: (o) => (over.rollItem ? over.rollItem(o.tier) : null),
    incCounter: (k, n) => { st.counters[k] = (st.counters[k] ?? 0) + n; return st.counters[k]; },
    addLayers: (b, n, o) => st.layers.push([b, n, o.requireActive, o.reason]),
    addFunds: (n, r) => st.funds.push([n, r]),
    grantFreeRefresh: (n) => { st.free += n; },
    addEffect: (e) => st.effects.push(e),
    setDeviceActive: (a, on) => st.devices.push([a, on]),
    shopLevel: () => over.shopLevel ?? 6,
    _st: st,
  };
  return ctx;
}

const registryOf = () => {
  const reg = { map: {}, choice(id, h) { this.map[id] = h; } };
  C.registerMeta(reg);
  return reg;
};

// ---- bountyOf：真实悬赏效果全量 ----
{
  const out = {};
  for (const [id, e] of Object.entries(DATA.effects)) {
    if (!e || e.effectType !== 'ENEMY_GAIN') continue;
    const spec = C.bountyOf(e, cardOf('bounty', id));
    if (spec) out[id] = spec;
  }
  const synthetic = {
    empty: C.bountyOf(null, null),
    noBuffs: C.bountyOf({ effectId: 'x' }, null),
    noEnemyId: C.bountyOf({ buffs: [{ key: 'add_enemy_kill_gain_coin', bb: { coin: 2 }, bbStr: {} }] }, null),
    cardTier: C.bountyOf(
      { effectId: 'y', name: 'N', enemyPrice: 2, buffs: [{ key: 'add_enemy_kill_gain_coin', bb: { count: 3 }, bbStr: { enemy_id: 'e1' } }] },
      { effectId: 'y', tier: 2, name: 'C' }),
  };
  add('ch.bountyOf', { out, synthetic }, {});
}

// ---- 纯函数：mapAliases / gateOf / benchGate / hasBattlePart / choiceCardIds ----
{
  const aliases = {};
  const gates = {};
  const battle = [];
  for (const [id, e] of Object.entries(DATA.effects)) {
    if (!e || e.effectType !== 'BUFF_GAIN') continue;
    const a = C.mapAliases(e);
    if (Object.keys(a).length) aliases[id] = a;
    gates[id] = C.gateOf(e);
    if (C.hasBattlePart(e)) battle.push(id);
  }
  battle.sort();
  add('ch.helpers', {
    aliases, gates,
    battleCount: battle.length,
    battle,
    benchGate: [
      C.benchGate(null, 3), C.benchGate({ kind: 'benchAtLeast', count: 3 }, 3), C.benchGate({ kind: 'benchAtLeast', count: 4 }, 3),
      C.benchGate({ kind: 'benchAtMost', count: 2 }, 2), C.benchGate({ kind: 'benchAtMost', count: 1 }, 2),
      C.benchGate({ kind: 'sameRow', count: 3 }, 9),
    ],
    ids,
  }, {});
}

// ---- BOUNTY handler：选中 / 队友 / 非 choice 来源 ----
{
  const reg = registryOf();
  const bountyId = ids.bounty.find((id) => C.bountyOf(DATA.effects[id], cardOf('bounty', id)));
  const ctx = makeCtx();
  reg.map[bountyId].onChoicePick(ctx, { card: { id: bountyId } });
  const picked = ctx._st.bounties.slice();
  reg.map[bountyId].onChoicePick(ctx, { card: { id: bountyId }, forTeammate: true });
  const mate = ctx._st.bounties.length;
  const ctx2 = makeCtx({ source: { kind: 'effect' } });
  reg.map[bountyId].onChoicePick(ctx2, { card: { id: bountyId } });
  add('ch.pick.bounty', { bountyId, picked, mate, other: ctx2._st.bounties.length }, {});
}

// ---- ITEM handler ----
{
  const reg = registryOf();
  const itemId = ids.items[0];
  const ctx = makeCtx();
  reg.map[itemId].onChoicePick(ctx, { card: { id: itemId } });
  const ctx2 = makeCtx();
  reg.map[itemId].onChoicePick(ctx2, { card: { id: 'missing_item_id' } });
  add('ch.pick.item', { itemId, items: ctx._st.items, skipped: ctx2._st.items, missing: reg.map['missing_item_id'] == null }, {});
}

// ---- TACTIC handler：每种 prep 键 / 别名 / 战斗部分 / 门禁 ----
{
  const reg = registryOf();
  const byKey = (key) => ids.tactic.find((id) => (DATA.effects[id].buffs ?? []).some((b) => b && b.key === key));
  const runPick = (id, over = {}) => {
    const ctx = makeCtx(over);
    reg.map[id].onChoicePick(ctx, { card: { id } });
    return {
      items: ctx._st.items, chess: ctx._st.chess, layers: ctx._st.layers, funds: ctx._st.funds,
      free: ctx._st.free, effects: ctx._st.effects, devices: ctx._st.devices, counters: ctx._st.counters,
    };
  };
  const gainEquip = byKey('global_special_choice_gain_equip');
  const addLayer = byKey('global_special_choice_bond_addlayer');
  const gainCoin = byKey('global_special_choice_gain_coin');
  const freeRefresh = byKey('global_special_choice_refresh_free');
  const goldenItem = byKey('single_special_choice_gloden_equip_chess');
  const eliteChess = byKey('single_special_choice_gloden_char_chess');
  const bondChess = byKey('single_special_choice_gain_bond_chess');
  const mapId = ids.tactic.find((id) => Object.keys(C.mapAliases(DATA.effects[id])).length > 0);
  const gateId = ids.tactic.find((id) => {
    const g = C.gateOf(DATA.effects[id]);
    return (g.kind === 'benchAtLeast' || g.kind === 'benchAtMost') && C.hasBattlePart(DATA.effects[id]);
  });

  const out = {
    gainEquip: runPick(gainEquip, {
      rollPool: () => ({ kind: 'item', id: 'it_a' }),
      rollItem: () => 'it_b',
    }),
    addLayer: runPick(addLayer),
    gainCoin: runPick(gainCoin),
    freeRefresh: runPick(freeRefresh),
    goldenItem: runPick(goldenItem),
    eliteChess: runPick(eliteChess),
    bondChess: runPick(bondChess, { rollChess: (bond, maxTier) => (maxTier ? 'chess_a' : 'chess_b') }),
    map: mapId ? runPick(mapId) : null,
    gate: gateId ? runPick(gateId, { hand: [{ kind: 'chess' }, null, { kind: 'item' }], temp: [null, { kind: 'item' }] }) : null,
  };

  // onPrepEnd：把 bench 门禁的结算写回 EffectRef
  if (gateId) {
    const ctx = makeCtx({ source: { kind: 'effect', ref: { id: 'r1', key: 'choice:' + gateId, data: { effectId: gateId }, params: { x: 1 } } }, hand: [{ kind: 'chess' }] });
    reg.map[gateId].onPrepEnd(ctx);
    const ctx2 = makeCtx({ source: { kind: 'choice' } });
    reg.map[gateId].onPrepEnd(ctx2);
    out.prepEnd = { effects: ctx._st.effects, skipped: ctx2._st.effects };
  }
  add('ch.tactic', out, {});
}

// ---- registerMeta：注册表覆盖 ----
{
  const reg = registryOf();
  add('ch.register', {
    bounty: Object.keys(reg.map).filter((id) => ids.bounty.includes(id)).sort(),
    tactic: Object.keys(reg.map).filter((id) => ids.tactic.includes(id) && !ids.bounty.includes(id)).sort(),
    items: Object.keys(reg.map).filter((id) => ids.items.includes(id)).sort(),
    total: Object.keys(reg.map).length,
    ids,
  }, {});
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
