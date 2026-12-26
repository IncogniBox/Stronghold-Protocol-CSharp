// tools/dump-matchbotcard.mjs
//
// server/match/bot.js 的机变挑牌对拍（第 608 批）：bountyKillChance / bountyScore / tacticScore / canUseItem /
// botPickCard。
// bountyScore / tacticScore / canUseItem 在 bot.js 里是模块私有的：这里从源文件里取出它们的原始函数体求值
// （依赖项 ownedBonds / chessRec / bondPlan / itemKey / bountyKillChance 以参数注入），对拍的仍是原工程源码。
// 用法：node tools/dump-matchbotcard.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotcard.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const B = await import('../reference/app/server/match/bot.js');
const { GameData, itemKey } = await import('../reference/app/server/match/gamedata.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'), garrisons: read('garrisons.json'),
  effects: read('effects.json'),
}, 'mode_multi_hard');

// ---- 取 bot.js 里私有函数的原始源码 -------------------------------------------------------------
const APP = process.env.SP_UPSTREAM_040 || resolve(ROOT, 'reference/app');
const SRC = readFileSync(resolve(APP, 'server/match/bot.js'), 'utf8');
const grabFn = (name) => {
  const m = SRC.match(new RegExp('^function ' + name + '\\([^\\n]*\\n?[\\s\\S]*?\\n}', 'm'));
  if (!m) throw new Error('bot.js: function ' + name + ' not found');
  return m[0];
};
const grabConst = (name) => {
  const m = SRC.match(new RegExp('^const ' + name + ' = [^\\n]*;', 'm'));
  if (!m) throw new Error('bot.js: const ' + name + ' not found');
  return m[0];
};
const factory = new Function('bountyKillChance', 'bondPlan', 'itemKey',
  grabFn('ownedBonds') + '\n' + grabConst('chessRec') + '\n'
  + grabFn('layerCredit') + '\n' + grabFn('onlyHiddenActive') + '\n'
  + grabFn('bountyScore') + '\n' + grabFn('tacticScore') + '\n' + grabFn('canUseItem') + '\n'
  + 'return { bountyScore, tacticScore, canUseItem };');
const P = factory(B.bountyKillChance, B.bondPlan, itemKey);

const GROUND = 'enemy_1000_gopro_2';
const FLY = 'enemy_1005_yokai';
const YAN = 'yanShip';
const SAR = 'sargonShip';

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
  if (v instanceof Map) return canon(Object.fromEntries(v));
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const items = [];
const probes = [];
const put = (name, value) => items.push({ name, want: canon(value) });

let uid = 1;
const piece = (id, dir = 'RIGHT') => ({ kind: 'chess', id, uid: uid++, dir });
const mkPs = (id, over = {}) => ({
  playerId: id, alive: true, isBot: false, shop: { level: 4 }, layers: {}, bonds: {}, bandId: null,
  hand: [], temp: [], board: new Map(), _botFocusId: null, _botFocus: null, lp: 11, gd,
  loadoutFor: () => null, fieldRecord: (r) => r,
  allChess() { return [...this.board.values(), ...this.hand, ...this.temp].filter((p) => p && p.kind === 'chess'); },
  ...over,
});

const p0 = mkPs('p0', {
  hand: [
    piece('chess_char_1_03_a'), piece('chess_char_2_04_a'), piece('chess_char_3_03_a'), // yan ×3
    piece('chess_char_1_12_a'),                                                        // sar ×1
  ],
  layers: { [YAN]: 25 },
  bonds: { [YAN]: { count: 3, active: true }, [SAR]: { count: 2, active: false } },
  _botFocusId: YAN,
});
p0.board.set('11,4', piece('chess_char_1_03_a'));
p0.board.set('10,5', piece('chess_char_3_03_a'));
p0.board.set('12,4', piece('chess_char_1_12_a'));
p0.board.set('10,6', { kind: 'token', id: 'token_10015_dusk_drgn', uid: uid++, dir: 'RIGHT' });
p0.board.set('12,5', piece('chess_char_1_06_a', 'UP'));

const p1 = mkPs('p1', { bonds: { [YAN]: { count: 3, active: true } } });

const wave = {
  templateId: 'w_test',
  routes: [{ start: [12, 5], end: [9, 5], checkpoints: [], motion: 'WALK' }],
  spawns: [{ enemyKey: GROUND, count: 2, routeIndex: 0, tag: null, actionIndex: 0, mods: {} }],
};
const stage = { groundPaths: { '12,5->9,5': [[12, 5], [11, 5], [10, 5], [9, 5]] }, devices: [] };

const pool = {
  entries: [
    ['chess_char_3_04_a', { left: 5 }],
    ['chess_char_2_08_a', { left: 2 }],
    ['chess_char_1_02_a', { left: 4 }],
  ],
  has: (base) => base === 'chess_char_3_04_a',
};

const registry = new Set(['item:chess_item_6_01_m', 'item:chess_item_1_03_e']);
const m = {
  gd, round: 7, alivePlayers: () => [p0, p1], pool, wave, stage, stageId: 's_test',
  _botPath: null, _botTraits: new Map(), registry: { has: (k) => registry.has(k) },
  rngBots: () => 0.2,
  bossGroupOf() { return null; },
  normalSideOf() { return null; },
  deployFieldOf() { return null; },
};

// ---- killChance：自家阵型对这只悬赏敌人的击杀概率 ------------------------------------------------
{
  const ground = { kind: 'bounty', enemyKey: GROUND, count: 2, rounds: 2, coin: 5, payout: 'kill' };
  const fly = { kind: 'bounty', enemyKey: FLY, count: 1, rounds: 1, coin: 3, payout: 'kill' };
  put('killChance', {
    ground: B.bountyKillChance(m, p0, ground),
    fly: B.bountyKillChance(m, p0, fly),
    missing: B.bountyKillChance(m, p0, { kind: 'bounty', enemyKey: 'enemy_nonexistent' }),
    noCard: B.bountyKillChance(m, p0, null),
  });
  probes.push({ name: 'killChance' });
}

// ---- bounty：期望收益（击杀 / 完美两种结算）------------------------------------------------------
{
  const card = (over) => ({ kind: 'bounty', enemyKey: GROUND, count: 2, rounds: 2, coin: 5, payout: 'kill', ...over });
  put('bountyScores', {
    kill: P.bountyScore(m, p0, card({})),
    perfect: P.bountyScore(m, p0, card({ payout: 'perfect' })),
    zero: P.bountyScore(m, p0, card({ count: 1, rounds: 1, coin: 0 })),
    long: P.bountyScore(m, p0, card({ count: 3, rounds: 9, coin: 8 })),
    fly: P.bountyScore(m, p0, card({ enemyKey: FLY, count: 1, rounds: 1, coin: 3 })),
    noCount: P.bountyScore(m, p0, { kind: 'bounty', enemyKey: GROUND }),
  });
  probes.push({ name: 'bountyScores' });
}

// ---- tactic：按效果计的分数 --------------------------------------------------------------------
{
  const ids = [
    'allybuff_select_1', 'allybuff_select_2_2', 'allybuff_select_2_4', 'allybuff_select_3',
    'allybuff_select_4', 'allybuff_select_5', 'allybuff_select_6', 'allybuff_select_7_1',
    'allybuff_select_7_5', 'allybuff_select_19', 'no_such_effect',
  ];
  const out = {};
  for (const id of ids) out[id] = P.tacticScore(m, p0, { kind: 'tactic', id });
  put('tactic', out);
  put('tacticTeam', {
    one: P.tacticScore(m, p0, { kind: 'tactic', id: 'allybuff_select_1', team: true }),
    addlayer: P.tacticScore(m, p0, { kind: 'tactic', id: 'allybuff_select_2_2', team: true }),
  });
  probes.push({ name: 'tactic' });
}

// ---- canUse：道具能不能用 ---------------------------------------------------------------------
{
  put('canUse', {
    normal: P.canUseItem(m, p0, { id: 'chess_item_1_01_e_a' }),
    magicYes: P.canUseItem(m, p0, { id: 'chess_item_6_01_m' }),
    magicNo: P.canUseItem(m, p0, { id: 'chess_item_6_02_m' }),
    consumeYes: P.canUseItem(m, p0, { id: 'chess_item_1_03_e_a' }),
    consumeNo: P.canUseItem(m, p0, { id: 'chess_item_1_04_e_a' }),
    missing: P.canUseItem(m, p0, { id: 'no_such_item' }),
  });
  probes.push({ name: 'canUse' });
}

// ---- pick：整组候选里挑一张 ---------------------------------------------------------------------
{
  const cards = [
    { kind: 'item', id: 'chess_item_1_01_e_a', tier: 1 },
    { kind: 'item', id: 'chess_item_6_01_m', tier: 2 },
    { kind: 'bounty', enemyKey: GROUND, count: 1, rounds: 1, coin: 1000, payout: 'kill' },
    { kind: 'tactic', id: 'allybuff_select_1' },
    null,
  ];
  put('pick', {
    itemBest: B.botPickCard(m, p0, cards, [0, 1, 3, 4]),
    bountyBest: B.botPickCard(m, p0, cards, [0, 2]),
    nullFirst: B.botPickCard(m, p0, cards, [4, 3]),
    onlyNull: B.botPickCard(m, p0, cards, [4]),
    empty: B.botPickCard(m, p0, cards, []),
    outOfRange: B.botPickCard(m, p0, cards, [9, 3]),
  });
  probes.push({ name: 'pick' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbotcard: ' + items.length + ' items -> ' + OUT);
