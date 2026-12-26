// tools/dump-matchbuiltinmeta.mjs
//
// server/match/builtinMeta.js 的对拍：内置装备 / 法术 / EffectRef 处理器（桩 ctx 记录调用序列）、
// registerBuiltins 的注册键、博士投影的合并派发。
// 用法：node tools/dump-matchbuiltinmeta.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbuiltinmeta.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const B = await import('../reference/app/server/match/builtinMeta.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
const { MetaRegistry } = await import('../reference/app/server/match/effectsMeta.js');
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

// ---- 找到每个 buff key 的样本装备 ----------------------------------------------------------------------------------
const itemByKey = {};
for (const [id, rec] of Object.entries(data.items)) {
  if (!rec || !Array.isArray(rec.buffs)) continue;
  for (const b of rec.buffs) {
    if (b && typeof b.key === 'string' && !itemByKey[b.key]) itemByKey[b.key] = id;
  }
}
put('BUILTIN_ITEM_BUFF_KEYS', B.BUILTIN_ITEM_BUFF_KEYS);
put('BUILTIN_EFFECT_KEYS', B.BUILTIN_EFFECT_KEYS);

// ---- 注册键 --------------------------------------------------------------------------------------------------------
{
  const reg = new MetaRegistry();
  B.registerBuiltins(reg, data);
  const keys = reg.keys().sort();
  put('register.keys', keys);
  put('register.hooks', keys.map((k) => {
    const h = reg.get(k);
    return [k, Object.keys(h).sort()];
  }));
  put('register.warnings', reg.warnings);
}

const chessIds = gd.visibleChess;
const uidBase = 100;
function mkCtx(desc) {
  const log = [];
  let uid = uidBase;
  const counters = { ...(desc.counters || {}) };
  const rolls = [...(desc.rolls || [])];
  const fail = new Set(desc.grantFail || []);
  const mates = (desc.teammates || []).map((t) => ({
    playerId: t.playerId,
    bondCount: (b) => (t.bondCounts && t.bondCounts[b]) || 0,
    grantChess: (id) => { log.push(['mateGrant', t.playerId, id]); return t.grant !== false; },
    giftTicker: (n, id, from) => log.push(['giftTicker', t.playerId, n, id, from]),
  }));
  const players = {};
  for (const pid of desc.players || []) {
    players[pid] = {
      playerId: pid,
      bondCount: (b) => 0,
      grantChess: (id) => { log.push(['playerGrant', pid, id]); return true; },
      giftTicker: (n, id, from) => log.push(['giftTicker', pid, n, id, from]),
    };
  }
  const ctx = {
    gd, rng: createRng(desc.seed ?? 5), data, source: desc.source || {}, name: '测试', playerId: 'p1',
    toast: (m, k) => log.push(['toast', m, k]),
    addFunds: (n, r) => log.push(['funds', n, r]),
    addPendingFunds: (n) => log.push(['pending', n]),
    addLayers: (b, n, o) => log.push(['layers', b, n, o && o.reason, !!(o && o.requireActive)]),
    pieceBonds: (uid2) => { log.push(['pieceBonds', uid2]); return desc.pieceBonds || []; },
    shopSlots: () => (desc.shopSlots || []).map((s) => (s ? { ...s } : null)),
    setShopSlot: (i, s) => log.push(['setSlot', i, s]),
    grantChess: (id, o) => { log.push(['grantChess', id, o && o.requirePool]); if (fail.has(id)) return null; return { uid: uid++, id, kind: 'chess' }; },
    grantItem: (id) => { log.push(['grantItem', id]); return { uid: uid++, id, kind: 'item' }; },
    addEffect: (e) => log.push(['effect', e]),
    addDeployCap: (n) => log.push(['deployCap', n]),
    setDeployCapAtLeast: (n) => log.push(['deployCapAtLeast', n]),
    promote: (u) => { log.push(['promote', u]); return !desc.failPromote; },
    destroyPiece: (u) => log.push(['destroy', u]),
    equipDirect: (a, b) => log.push(['equipDirect', a, b]),
    rollChess: (o) => { log.push(['roll', o && o.tier != null ? o.tier : null, o && o.maxTier != null ? o.maxTier : null, !!(o && o.ignoreCounts)]); return rolls.length ? rolls.shift() : null; },
    offerChess: (ids, o) => log.push(['offer', ids, o]),
    board: () => (desc.board || []).map((p) => ({ ...p })),
    hand: () => (desc.hand || []).map((p) => ({ ...p })),
    temp: () => (desc.temp || []).map((p) => ({ ...p })),
    piece: (u) => (desc.pieces && desc.pieces[String(u)]) || null,
    chessRecord: (id) => gd.chess(id),
    shopLevel: () => desc.shopLevel ?? 3,
    incCounter: (k) => { counters[k] = (counters[k] || 0) + 1; log.push(['inc', k, counters[k]]); return counters[k]; },
    setCounter: (k, v) => { counters[k] = v; log.push(['set', k, v]); return v; },
    teammates: () => mates,
    player: (pid) => players[pid] || null,
    removeEffect: (id) => log.push(['removeEffect', id]),
    upgradeItem: (u) => { log.push(['upgradeItem', u]); return !desc.failUpgrade; },
    transform: (u, b) => log.push(['transform', u, b]),
    addBounty: (c) => log.push(['bounty', c.effectId || c.id || null]),
  };
  return { ctx, log };
}

// ---- 每个 buff key 的样本 case -------------------------------------------------------------------------------------
const cases = [];
const target = { uid: 1, kind: 'chess', id: chessIds[0] };
const keyOf = (id) => String(id || '').replace(/_[ab]$/, '');
const itemOf = (key) => itemByKey[key] || null;

function addKeyCase(key, opts = {}) {
  const itemId = opts.itemId || itemOf(key);
  if (!itemId) return;
  const desc = {
    seed: opts.seed ?? 5,
    source: opts.source || {},
    board: opts.board || [],
    hand: opts.hand || [],
    temp: opts.temp || [],
    pieces: opts.pieces || {},
    pieceBonds: opts.pieceBonds || ['yanShip'],
    shopSlots: opts.shopSlots || [],
    rolls: opts.rolls || [],
    grantFail: opts.grantFail || [],
    teammates: opts.teammates || [],
    players: opts.players || [],
    counters: opts.counters || {},
    shopLevel: opts.shopLevel ?? 3,
    failPromote: opts.failPromote,
    failUpgrade: opts.failUpgrade,
    ev: { item: { id: itemId, uid: 900 }, target: opts.target || target, ...(opts.ev || {}) },
  };
  cases.push({ key, hook: opts.hook || 'onEquip', desc });
}

for (const key of B.BUILTIN_ITEM_BUFF_KEYS) {
  addKeyCase(key, { rolls: [chessIds[1]], teammates: [{ playerId: 'p2', bondCounts: { yanShip: 2 } }], players: ['p2'],
    board: [{ uid: 1, kind: 'chess', id: chessIds[0], golden: false }],
    shopSlots: [{ kind: 'chess', id: chessIds[2] }, null, { kind: 'item', id: 'x' }],
    pieces: { 1: { uid: 1, kind: 'chess', id: chessIds[0], golden: false } },
  });
}
// 关键分支
addKeyCase('use_equip_reward_char_chess_with_same_bond', { grantFail: [chessIds[1]], rolls: [chessIds[1]] });
addKeyCase('use_equip_reward_char_chess', { rolls: [chessIds[1]], board: [{ uid: 1, kind: 'chess', id: chessIds[0], golden: false }, { uid: 2, kind: 'chess', id: chessIds[0], golden: false }] });
addKeyCase('use_equip_reward_char_chess', { grantFail: [chessIds[1]], rolls: [chessIds[1]] });
addKeyCase('equip_round_start_upgrade_char', { hook: 'onRoundStart', source: { piece: { uid: 7, id: 'it' }, holder: { uid: 8, id: chessIds[0] } } });
addKeyCase('use_equip_upgrade_char', { ev: { target: { uid: 1, kind: 'chess', id: chessIds[0] } } });
addKeyCase('char_chess_transformation_equip', { hook: 'onBattleResult', source: { piece: { uid: 9, id: itemOf('char_chess_transformation_equip') }, holder: { uid: 8, id: chessIds[0] } }, pieces: { 8: { uid: 8, kind: 'chess', id: chessIds[0] } }, rolls: [chessIds[1]] });
addKeyCase('trap_copy_front_char', { hook: 'onArt', ev: { targets: [{ kind: 'token', uid: 2 }, { kind: 'chess', uid: 3, id: chessIds[0], items: [{ id: 'i1' }] }] } });
addKeyCase('trap_create_self_choice', { hook: 'onArt' });
addKeyCase('sell_char_count_gain_equip_owner_bond', { hook: 'onSold', source: { piece: { uid: 5, id: itemOf('sell_char_count_gain_equip_owner_bond') }, holder: { uid: 6, id: chessIds[0] } }, counters: { 'pack:5': 99 }, rolls: [chessIds[1]] });
addKeyCase('use_equip_recruit_new_char_and_give_char_to_player_most_bond', { teammates: [{ playerId: 'p2', bondCounts: { yanShip: 3 } }], rolls: [chessIds[1], chessIds[2], chessIds[3]] });

// EffectRef 处理器
function addEffectCase(key, desc, hook = 'onRoundStart') {
  cases.push({ key, effect: true, hook, desc });
}
addEffectCase('builtin_round_coin', { source: { ref: { id: 'e1', params: { count: 4 } } } });
addEffectCase('builtin_round_coin', { source: { ref: { id: 'e1', params: { count: 0 } } } });
addEffectCase('builtin_gift', { source: { ref: { id: 'g1', params: { toPlayerId: 'p2', chessId: chessIds[0], bonds: ['yanShip'] } } }, players: ['p2'] });
addEffectCase('builtin_gift', { source: { ref: { id: 'g1', params: { chessId: 'chess_nope' } } } });
addEffectCase('builtin_gift', { source: { ref: { id: 'g1', params: { chessId: chessIds[0] } } }, teammates: [{ playerId: 'p3', bondCounts: { yanShip: 1 } }] });
addEffectCase('builtin_next_buy_golden_item', { source: { ref: { id: 'e2', counter: 2 } }, ev: { kind: 'item', piece: { uid: 4, id: itemOf('equip_destory_gain_random_coin') } } }, 'onBuy');
addEffectCase('builtin_next_buy_golden_item', { source: { ref: { id: 'e2', counter: 1 } }, ev: { kind: 'item', piece: { uid: 4, id: itemOf('equip_destory_gain_random_coin') } } }, 'onBuy');
addEffectCase('builtin_next_buy_elite', { source: { ref: { id: 'e3', counter: 1 } }, ev: { kind: 'chess', piece: { uid: 5, id: chessIds[0] } } }, 'onBuy');
addEffectCase('builtin_next_buy_elite', { source: { ref: { id: 'e3', counter: 1 } }, ev: { kind: 'item', piece: { uid: 5, id: itemOf('equip_destory_gain_random_coin') } } }, 'onBuy');

// 跑：用 mergeHandlers 注册后的真实注册表派发（等价于引擎调用）
const reg = new MetaRegistry();
B.registerBuiltins(reg, data);
const probeCases = JSON.parse(JSON.stringify(cases)); // 处理器会改 source.ref / ev，探针要保留运行前状态
cases.forEach((c, i) => {
  const key = c.effect ? `effect:${c.key}` : `item:${keyOf(c.desc.ev.item.id)}`;
  const handler = reg.get(key);
  const { ctx, log } = mkCtx(c.desc);
  const ev = JSON.parse(JSON.stringify(c.desc.ev || {}));
  const hooks = handler ? Object.keys(handler) : [];
  try {
    if (handler && typeof handler[c.hook] === 'function') handler[c.hook](ctx, ev);
    put('case.' + i, { key, hooks: hooks.sort(), hook: c.hook, log, ev });
    put('case.' + i, { key, hooks: hooks.sort(), hook: c.hook, log, ev });
  } catch (e) {
    put('case.' + i, { key, error: e && e.message });
  }
});

writeFileSync(OUT, JSON.stringify({
  items: Object.entries(got).map(([name, want]) => ({ name, want })),
  probes: { cases: probeCases.map((c) => ({ key: c.key, effect: !!c.effect, hook: c.hook, desc: c.desc, itemId: c.desc.ev && c.desc.ev.item && c.desc.ev.item.id })), itemByKey },
}, null, 1));
console.log('matchbuiltinmeta: ' + Object.keys(got).length + ' items -> ' + OUT);
