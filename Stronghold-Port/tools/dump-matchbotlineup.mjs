// tools/dump-matchbotlineup.mjs
//
// server/match/bot.js 的阵容评估对拍（第 613 批）：lineupScore / chooseLineup。
// 私有函数从源文件取出原始函数体求值；computeBonds / countFree / fieldModel / bondPlan / effDps 以参数注入。
// 用法：node tools/dump-matchbotlineup.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotlineup.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const U = (p) => pathToFileURL(resolve(UP, p)).href;

const B = await import(U('server/match/bot.js'));
const Board = await import(U('server/match/board.js'));
const { computeBonds, pieceBonds } = await import(U('server/match/bondsMeta.js'));
const { botBondUnavailable } = await import(U('server/match/botBondGroups.js'));
const { planUnitWeight } = await import(U('server/match/aiPlan.js'));
const { GameData } = await import(U('server/match/gamedata.js'));
const { ASPD_MIN } = await import(U('server/sim/constants.js'));

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'), garrisons: read('garrisons.json'),
}, 'mode_multi_hard');

const GROUND = 'enemy_1000_gopro_2';
const FLY = 'enemy_1005_yokai';

const SRC = readFileSync(resolve(UP, 'server/match/bot.js'), 'utf8');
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
const consts = ['TIER_POWER', 'RECURRING_TRAIT_EVENTS', 'LAYER_TRAIT_RE', 'ECON_TRAIT_RE', 'ARMOR_WEIGHT',
  'CROWD', 'crowdOf', 'chessRec', 'isHealer', 'hitsFly', 'isBlocker', 'FOCUS_MEMBER', 'PLAN_UNIT_SHARE',
  'ENGINE_BONUS', 'CORE_TOP_TIER', 'TOP_ABOVE_CAP', 'HEAL_FROM', 'HEAL_FIRST', 'HEAL_SECOND'].map(grabConst).join('\n');
const fns = ['ownedBonds', 'bondValue', 'power', 'traitsOf', 'dpsOf', 'armorFit', 'unitBase', 'pieceValue',
  'roles', 'lineupScore', 'climbLineup', 'chooseLineup'].map(grabFn).join('\n');
const factory = new Function('effDps', 'ASPD_MIN', 'basePositionClass', 'computeBonds', 'countFree',
  'planUnitWeight', 'pieceBonds', 'botBondUnavailable', 'engineFor',
  consts + '\n' + fns + '\nreturn { lineupScore, chooseLineup, roles };');
const V = factory(B.effDps, ASPD_MIN, Board.basePositionClass, computeBonds, Board.countFree,
  planUnitWeight, pieceBonds, botBondUnavailable, B.engineFor);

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

const wave = {
  templateId: 'w_test',
  routes: [
    { start: [12, 5], end: [9, 5], checkpoints: [], motion: 'WALK' },
    { start: [12, 7], end: [9, 7], checkpoints: [], motion: 'FLY' },
  ],
  spawns: [
    { enemyKey: GROUND, count: 2, routeIndex: 0, tag: null, actionIndex: 0, mods: {} },
    { enemyKey: FLY, count: 3, routeIndex: 1, tag: null, actionIndex: 0, mods: {} },
  ],
};
const stage = {
  groundPaths: { '12,5->9,5': [[12, 5], [11, 5], [10, 5], [9, 5]], '12,7->9,7': [[12, 7], [11, 7], [10, 7], [9, 7]] },
  devices: [],
};
const pool = {
  entries: [
    ['chess_char_1_03_a', { left: 5, tier: 1 }],
    ['chess_char_2_08_a', { left: 2, tier: 2 }],
    ['chess_char_3_04_a', { left: 5, tier: 3 }],
  ],
  has: () => false,
};

let uid = 1;
const piece = (id) => ({ kind: 'chess', id, uid: uid++, items: [] });

const board = new Map([
  ['11,4', piece('chess_char_1_03_a')],
  ['10,5', piece('chess_char_3_03_a')],
]);
const hand = [
  piece('chess_char_2_04_a'),
  null,
  piece('chess_char_1_02_a'),
  piece('chess_char_2_02_a'),
  piece('chess_char_3_08_a'),
  null,
  piece('chess_char_1_12_a'),
];
const p0 = {
  playerId: 'p0', alive: true, shop: { level: 4 }, layers: { yanShip: 20 }, bonds: {}, bandId: null,
  hand, temp: [], board, deployCap: 4, bondCountBonus: null, _botFocusId: null, _botFocus: null, gd,
  loadoutFor: () => null, fieldRecord: (r) => r,
  allChess() { return [...this.board.values(), ...this.hand, ...this.temp].filter((p) => p && p.kind === 'chess'); },
};
const p1 = {
  playerId: 'p1', alive: true, shop: { level: 4 }, layers: {}, bonds: { yanShip: { count: 3, active: true } },
  bandId: null, hand: [], temp: [], board: new Map(), gd,
  allChess() { return [...this.board.values(), ...this.hand, ...this.temp].filter((p) => p && p.kind === 'chess'); },
};

const m = {
  gd, round: 7, alivePlayers: () => [p0, p1], pool, wave, stage, stageId: 's_test',
  _botPath: null, _botTraits: new Map(),
  bossGroupOf() { return null; },
  normalSideOf() { return null; },
  deployFieldOf() { return null; },
};

const model = B.fieldModel(m, p0);
const plan = B.bondPlan(m, p0);
const ctx = {
  ps: p0, owned: null, focus: plan.focus, second: plan.second, keep: new Set(), copies: new Map(), pairs: 0,
  roles: V.roles(m, p0), fly: model.flyTotal, model,
};

const allUids = (arr) => arr.map((p) => p.uid);

// ---- lineupScore：整副牌 / 只有手牌 / 空集 ------------------------------------------------------
{
  const all = p0.allChess();
  const set = all.slice(0, 4);
  put('score', {
    full: V.lineupScore(m, p0, set, ctx),
    empty: V.lineupScore(m, p0, [], ctx),
    handSlots0: V.lineupScore(m, p0, set, ctx, 0),
    handSlots2: V.lineupScore(m, p0, set, ctx, 2),
    uids: allUids(set),
  });
  probes.push({ name: 'score' });
}

// ---- chooseLineup：贪心种子 + 换人爬山 ----------------------------------------------------------
{
  const lineup = V.chooseLineup(m, p0, ctx);
  put('choose', {
    set: allUids(lineup.set),
    bench: allUids(lineup.bench),
    score: lineup.score,
    cap: Math.min(p0.deployCap, p0.allChess().length),
  });
  probes.push({ name: 'choose' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbotlineup: ' + items.length + ' items -> ' + OUT);
