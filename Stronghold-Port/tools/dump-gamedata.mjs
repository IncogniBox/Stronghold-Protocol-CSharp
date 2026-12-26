// tools/dump-gamedata.mjs
//
// server/match/gamedata.js 的对拍：真实 data/*.json + 多个 modeId，逐方法导出（默认值、价格、抽取、
// 回合配置、首领血池、助战、补位、召唤物……）。
// 用法：node tools/dump-gamedata.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchgamedata.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const G = await import('../reference/app/server/match/gamedata.js');
const { GameData, DEFAULTS, COMBAT_TIME_SCALE, bossPoolShareOf, itemKey } = G;

// 与 C# 侧同一份文件子集（assets / large-assets / local-fx 不参与 gamedata 的任何读数）。
const FILES = [
  'config', 'tuning', 'chess', 'bonds', 'bands', 'garrisons', 'items', 'effects', 'choices',
  'enemies', 'factions', 'waves', 'stages', 'bosses', 'tokens', 'backups',
];
const data = {};
for (const f of FILES) data[f] = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f + '.json'), 'utf8'));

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

const MODES = ['mode_multi_hard', 'mode_single_funny', 'mode_multi_funny'];
const gds = Object.fromEntries(MODES.map((m) => [m, new GameData(data, m)]));
const base = gds[MODES[0]];

// ---- 探针 id（dump 侧算出，C# 侧直接读这一份） -------------------------------------------------------------------
const chessIds = Object.keys(data.chess);
const probeChess = [];
for (const id of base.visibleChess.slice(0, 3)) {
  probeChess.push(id);
  const golden = id.replace(/_a$/, '_b');
  if (golden !== id && data.chess[golden]) probeChess.push(golden);
}
for (const id of chessIds.filter((x) => /_b$/.test(x)).sort().slice(0, 2)) if (!probeChess.includes(id)) probeChess.push(id);
probeChess.push('chess_does_not_exist');

const probeItems = Object.keys(data.items).sort().slice(0, 3);
const probeBands = [...base.bandIds().slice(0, 3), 'band_bldsk', 'band_does_not_exist'];
const probeBosses = Object.keys(data.bosses).sort().slice(0, 3);

// 固定赠礼家族里的一件（garrisons 的 SERVER_GAIN_EQUIP → bbStr.chess）
let giftItem = null;
for (const g of Object.values(data.garrisons || {})) {
  if (g && g.effectKey === 'SERVER_GAIN_EQUIP') {
    const ids = String(g.bbStr?.chess ?? '').split(',').map((s) => s.trim()).filter((id) => data.items[id]);
    if (ids.length) { giftItem = ids[0]; break; }
  }
}
if (giftItem) probeItems.push(giftItem);

// 带可手动部署召唤物的干员
const tokenChess = [];
for (const id of base.visibleChess) {
  if (base.placeableTokens(id, null).length) { tokenChess.push(id); if (tokenChess.length >= 2) break; }
}

const probes = {
  chess: probeChess,
  items: probeItems,
  bands: probeBands,
  bosses: probeBosses,
  tokenChess,
  giftItem,
  timers: Object.keys(DEFAULTS.timers),
  bans: ['FUNNY', 'NORMAL', 'HARD', 'ABYSS', 'WEIRD'],
};

for (const [modeId, gd] of Object.entries(gds)) {
  const p = (k) => modeId + '.' + k;
  put(p('modeId'), gd.modeId);
  put(p('isSolo'), gd.isSolo);
  put(p('difficulty'), gd.difficulty);
  put(p('lastRound'), gd.lastRound);
  put(p('bossRound'), gd.bossRound);
  put(p('hiddenRound'), gd.hiddenRound);
  put(p('maxShopLevel'), gd.maxShopLevel);

  // 经济
  put(p('income'), Array.from({ length: 18 }, (_, r) => gd.income(r)));
  put(p('incomeNeg'), gd.income(-1));
  put(p('refreshPrice'), gd.refreshPrice);
  put(p('benchSize'), gd.benchSize);
  put(p('tempSize'), gd.tempSize);
  put(p('deployCap'), gd.deployCap);
  put(p('equipPerChess'), gd.equipPerChess);
  put(p('maxArtsPerRound'), gd.maxArtsPerRound);
  put(p('goldenCopies'), gd.goldenCopies);
  put(p('itemMergeCount'), gd.itemMergeCount);
  put(p('leftoverKeptBands'), gd.leftoverKeptBands);
  put(p('defaultBandId'), gd.defaultBandId);
  put(p('defaultStartLp'), gd.defaultStartLp);
  put(p('rewardOffer'), gd.rewardOffer());
  put(p('upgradePrices'), gd.upgradePrices());
  put(p('upgradeBase'), Array.from({ length: 8 }, (_, i) => gd.upgradeBase(i)));
  put(p('shopSlots'), Array.from({ length: 9 }, (_, i) => gd.shopSlots(i)));
  put(p('prepTime'), Array.from({ length: 17 }, (_, i) => gd.prepTime(i)));
  put(p('combatTimeLimitReal'), Array.from({ length: 17 }, (_, i) => gd.combatTimeLimitReal(i)));
  put(p('combatTimeLimit'), Array.from({ length: 17 }, (_, i) => gd.combatTimeLimit(i)));
  put(p('combatTimeScale'), gd.combatTimeScale);
  put(p('bossLevelTime'), Array.from({ length: 17 }, (_, i) => gd.bossLevelTime(i)));
  put(p('enemyScale'), Array.from({ length: 17 }, (_, i) => gd.enemyScale(i)));
  put(p('lpCapPerRound'), gd.lpCapPerRound);
  put(p('timers'), probes.timers.map((k) => gd.timer(k)).concat([gd.timer('nope')]));
  put(p('bossOvertime'), [
    gd.bossOvertimeAfterReal, gd.bossOvertimeDrainReal, gd.bossOvertimeAfter, gd.bossOvertimeDrain,
  ]);
  put(p('bossOvertimeDue'), [0, 150, 299, 300, 301, 302, 600].map((g) => gd.bossOvertimeDue(g)));
  put(p('dp'), gd.dp);
  put(p('unite'), gd.unite);
  put(p('hiddenCore'), gd.hiddenCore);
  put(p('bandDraft'), gd.bandDraft);
  put(p('bans'), probes.bans.map((d) => gd.bans(d)));
  put(p('spRounds'), gd.spRounds());
  put(p('roundCfg'), [0, 1, 2, 3, 9, 14, 15].map((r) => gd.roundCfg(r)));
  put(p('visibleChess'), gd.visibleChess);
  put(p('bondIds'), gd.bondIds);
  put(p('shopItemsByTier'), [1, 2, 3, 4, 5, 6, 7].map((t) => gd.shopItemsByTier[t] ?? []));
  put(p('bandIds'), gd.bandIds());
  put(p('bandAllowed'), probes.bands.map((b) => gd.bandAllowed(b)));
  put(p('startLp'), probes.bands.map((b) => gd.startLp(b)));
  put(p('bandBondIds'), probes.bands.map((b) => gd.bandBondIds(b)));
  put(p('bossWeights'), [gd.bossWeights(false), gd.bossWeights(true)]);
  put(p('bossPoolShare'), [1, 2, 3, 4, 8].map((n) => gd.bossPoolShare(n)));
  put(p('bossPoolHp'), [1, 2, 4, 8].map((n) => gd.bossPoolHp(probes.bosses[0] ?? 'boss_1', n)));

  // ids 级
  put(p('chess'), probes.chess.map((id) => ({
    id, tier: gd.tierOf(id), golden: gd.isGolden(id), baseId: gd.baseIdOf(id), goldenId: gd.goldenIdOf(id),
    price: gd.chessPrice(id), sell: gd.sellPrice(id), merge: gd.mergeCount(id), poolCopies: gd.poolCopies(id),
  })));
  put(p('items'), probes.items.map((id) => ({
    id, tier: gd.tierOf(id), golden: gd.isGolden(id), price: gd.itemPrice(id),
    poolCopies: gd.itemPoolCopies(id), unlimited: gd.isUnlimitedGiftItem(id), key: itemKey(id),
  })));
  put(p('placeableTokens'), [
    ...probes.tokenChess.map((id) => gd.placeableTokens(id, null)),
    ...probes.tokenChess.slice(0, 1).map((id) => gd.placeableTokens(id, { skillIndex: 2 })),
    gd.placeableTokens('chess_does_not_exist', null),
  ]);
  put(p('standIn'), probes.chess.map((id) => gd.standIn(id)));
  put(p('titles'), gd.titles);
  put(p('factions'), gd.factions);
}

// 纯函数
put('bossPoolShareOf', [
  bossPoolShareOf(null, null, true, 4),
  bossPoolShareOf({ perPlayer: false, coop: 2 }, null, false, 2),
  bossPoolShareOf({ perPlayer: false, aliveScaling: true, aliveFull: 4 }, null, false, 2),
  bossPoolShareOf({ coop: 1.5 }, { coop: 3, solo: 0.5 }, false, 3),
  bossPoolShareOf({ solo: 0.25 }, null, true, 4),
  bossPoolShareOf(null, { perPlayer: true, coop: 2, aliveFull: 4 }, false, undefined),
]);
put('itemKey', ['x_a', 'x_b', 'x_c', '_a', '', null, 7].map((x) => itemKey(x)));
put('defaults', DEFAULTS);
put('combatTimeScale', COMBAT_TIME_SCALE);

writeFileSync(OUT, JSON.stringify({ items: Object.entries(got).map(([name, want]) => ({ name, want })), probes }, null, 1));
console.log('matchgamedata: ' + Object.keys(got).length + ' items -> ' + OUT);
