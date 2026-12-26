// tools/dump-matchchoicesapply.mjs
//
// server/match/choices.js 的落地侧（applyCard / applyDefault）对拍：真实 effects.json 的九类效果键 + 悬赏 / 装备 /
// 队伍卡 / 注册表命中 / 缺效果。玩家与对局面用最小桩记录调用序列。
// 用法：node tools/dump-matchchoicesapply.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchchoicesapply.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const C = await import('../reference/app/server/match/choices.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
const { SharedPool } = await import('../reference/app/server/match/pool.js');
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

const itemId = (gd.shopItemsByTier[1] || [])[0] || Object.keys(data.items).sort()[0];
const rollIds = (gd.shopItemsByTier[2] || gd.shopItemsByTier[1] || [itemId]).slice(0, 3);
const bounty = data.choices.cards.bounty.find((c) => c.payout !== 'perfect') || data.choices.cards.bounty[0];

const mkCard = (o) => ({ kind: 'tactic', id: 'x', name: '卡', desc: '', tier: null, team: false, tacticKind: 'ally', family: 'tactic', ...o });
const cards = [
  mkCard({ kind: 'bounty', id: bounty.effectId, name: bounty.name, desc: bounty.desc || '', family: 'bounty', tier: bounty.tier, coin: bounty.coin, payout: bounty.payout, rounds: 1, enemyKey: bounty.enemyKey, count: bounty.count }),
  mkCard({ kind: 'item', id: itemId, name: '装备', price: 0, family: 'supply' }),
  mkCard({ id: 'allybuff_select_1', name: '列装' }),
  mkCard({ id: 'allybuff_select_2_1', name: '盟誓' }),
  mkCard({ id: 'allybuff_select_3', name: '资金' }),
  mkCard({ id: 'allybuff_select_4', name: '刷新' }),
  mkCard({ id: 'allybuff_select_5', name: '精锐装备' }),
  mkCard({ id: 'allybuff_select_6', name: '精锐干员' }),
  mkCard({ id: 'allybuff_select_7_1', name: '驰援', team: true, tacticKind: 'buff' }),
  mkCard({ id: 'aceffect_band_43', name: '装置' }),
  mkCard({ id: 'allybuff_select_11', name: '全激活' }),
  mkCard({ id: 'choice_no_effect', name: '缺效果' }),
  mkCard({ id: 'allybuff_select_3', name: '队伍资金', team: true }),
  mkCard({ kind: 'bounty', id: 'effect_none', name: '未知悬赏', family: 'bounty' }),
];

const cases = [];
cases.push({ card: 0, runKey: false });
cases.push({ card: 1, runKey: false });
cases.push({ card: 2, runKey: false });
cases.push({ card: 2, runKey: true });
cases.push({ card: 3, runKey: false });
cases.push({ card: 4, runKey: false });
cases.push({ card: 5, runKey: false });
cases.push({ card: 6, runKey: false });
cases.push({ card: 7, runKey: false });
cases.push({ card: 8, runKey: false });
cases.push({ card: 9, runKey: false });
cases.push({ card: 10, runKey: false });
cases.push({ card: 11, runKey: false });
cases.push({ card: 12, runKey: false, team: true });
cases.push({ card: 13, runKey: false });

function runCase(c, idx) {
  const log = [];
  let uid = 1;
  let rollIdx = 0;
  const pool = new SharedPool(gd);
  const players = ['p1', 'p2', 'p3'].map((pid, i) => {
    const plog = [];
    return {
      playerId: pid, alive: i < 2, gd: null, funds: 5, layers: {}, bonds: {}, hand: [], bounties: [],
      shop: { level: 3, freeRefreshes: 1 }, effects: [], deviceOverrides: {},
      addFunds(n) { plog.push(['funds', n]); this.funds += n; },
      addLayers(b, n, o) { plog.push(['layers', b, n, o && o.reason, !!(o && o.requireActive)]); this.layers[b] = (this.layers[b] || 0) + n; },
      acquireItem(id, o) { plog.push(['item', id, o && o.source]); this.hand.push({ kind: 'item', id }); },
      acquireChess(id, o) { plog.push(['chess', id, o && o.source]); this.hand.push({ kind: 'chess', id }); },
      dirty() { plog.push(['dirty']); },
      recompute() { plog.push(['recompute']); },
      invalidateDeployMap() { plog.push(['invalidate']); },
      mainPool() { return pool; },
      diyStockEntries() { return null; },
      log: plog,
    };
  });
  const m = {
    gd, pool, rngMeta: createRng(17), nextUid: () => uid++,
    alivePlayers: () => players.filter((p) => p.alive),
    dispatcher: { runKey: (p, key, hook, ctx) => { log.push(['runKey', p.playerId, key, hook, ctx && ctx.kind]); return c.runKey; } },
    dispatch: (p, hook, ev, opts) => { log.push(['dispatch', p.playerId, hook, ev.picker, ev.forTeammate, opts && opts.skipKey]); },
    addBounty: (p, src) => { log.push(['bounty', p.playerId, src.effectId || src.id || null]); p.bounties.push(src.id || src.effectId || null); },
    rollItemId: (poolId) => { log.push(['rollItem', poolId]); const id = rollIds[rollIdx++ % rollIds.length]; return id; },
  };
  players.forEach((p) => { p.m = m; });
  C.applyCard(m, players[0], cards[c.card]);
  const snap = (p) => ({
    playerId: p.playerId, log: p.log, funds: p.funds, layers: p.layers,
    freeRefreshes: p.shop.freeRefreshes, deviceOverrides: p.deviceOverrides,
    effects: p.effects, hand: p.hand, bounties: p.bounties,
  });
  return { host: log, players: players.map(snap) };
}

cases.forEach((c, i) => put('case.' + i, runCase(c, i)));

writeFileSync(OUT, JSON.stringify({
  items: Object.entries(got).map(([name, want]) => ({ name, want })),
  probes: { cards, cases, rollIds },
}, null, 1));
console.log('matchchoicesapply: ' + Object.keys(got).length + ' items -> ' + OUT);
