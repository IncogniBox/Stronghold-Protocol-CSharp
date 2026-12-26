// tools/dump-matchbotvalue.mjs
//
// server/match/bot.js 的板凳价值对拍（第 611 批）：unitBase / pieceValue。
// 这两个函数在 bot.js 里是模块私有的：这里从源文件取出它们的原始函数体求值
// （依赖的私有函数 / 常量一并取出，effDps 用导出实现注入）。
// 用法：node tools/dump-matchbotvalue.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotvalue.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const U = (p) => pathToFileURL(resolve(UP, p)).href;

const B = await import(U('server/match/bot.js'));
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
  'CROWD', 'crowdOf', 'chessRec', 'isHealer', 'hitsFly', 'PLAN_UNIT_SHARE', 'ENGINE_BONUS'].map(grabConst).join('\n');
const fns = ['ownedBonds', 'bondValue', 'power', 'traitsOf', 'dpsOf', 'armorFit', 'unitBase', 'pieceValue']
  .map(grabFn).join('\n');
const { planUnitWeight } = await import(U('server/match/aiPlan.js'));
const { botBondUnavailable } = await import(U('server/match/botBondGroups.js'));
const factory = new Function('effDps', 'ASPD_MIN', 'planUnitWeight', 'engineFor', 'botBondUnavailable',
  consts + '\n' + fns + '\nreturn { unitBase, pieceValue };');
const V = factory(B.effDps, ASPD_MIN, planUnitWeight, B.engineFor, botBondUnavailable);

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
const piece = (id, over = {}) => ({ kind: 'chess', id, uid: uid++, items: [], ...over });
const mkPs = (id, over = {}) => ({
  playerId: id, alive: true, isBot: false, shop: { level: 4 }, layers: {}, bonds: {}, bandId: null,
  hand: [], temp: [], board: new Map(), _botFocusId: null, _botFocus: null, lp: 11, gd,
  loadoutFor: () => null, fieldRecord: (r) => r,
  allChess() { return [...this.board.values(), ...this.hand, ...this.temp].filter((p) => p && p.kind === 'chess'); },
  ...over,
});

const held = [
  piece('chess_char_1_03_a'),
  piece('chess_char_1_06_a', { items: [{ id: 'chess_item_1_01_e_a' }, { id: 'chess_item_1_02_e_a' }] }),
  piece('chess_char_1_02_a'),
  piece('chess_char_2_02_a'), // 治疗
  piece('chess_char_3_08_a'), // 不攻击
];
const p0 = mkPs('p0', { hand: held, layers: { yanShip: 25 } });
const p1 = mkPs('p1', { bonds: { yanShip: { count: 3, active: true } } });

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
    ['chess_char_3_04_a', { left: 5, tier: 3 }],
    ['chess_char_1_02_a', { left: 4, tier: 1 }],
  ],
  has: () => false,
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
const ctx = { ps: p0, fly: model.flyTotal, model, focus: plan.focus, second: plan.second };

// ---- unitBase：独立价值（强度 / 装备 / 层数引擎 / 对空 / 护甲） -----------------------------------
{
  const out = {};
  for (const p of held) out['uid' + p.uid] = V.unitBase(m, p, ctx);
  out.token = V.unitBase(m, { kind: 'token', id: 'token_10015_dusk_drgn', uid: 99, items: [] }, ctx);
  out.missing = V.unitBase(m, { kind: 'chess', id: 'no_such_chess', uid: 98, items: [] }, ctx);
  put('unitBase', out);
  probes.push({ name: 'unitBase' });
}

// ---- pieceValue：加上其余棋子下的盟约价值 --------------------------------------------------------
{
  const out = {};
  for (const p of held) out['uid' + p.uid] = V.pieceValue(m, p0, p, ctx);
  out.token = V.pieceValue(m, p0, { kind: 'token', id: 'token_10015_dusk_drgn', uid: 99, items: [] }, ctx);
  out.missing = V.pieceValue(m, p0, { kind: 'chess', id: 'no_such_chess', uid: 98, items: [] }, ctx);
  put('pieceValue', out);
  probes.push({ name: 'pieceValue' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbotvalue: ' + items.length + ' items -> ' + OUT);
