// tools/dump-matchbotjunk.mjs
//
// server/match/bot.js 的备战清理对拍（第 614 批）：sellJunk / lineupGain。
// 私有函数从源文件取出原始函数体求值；导出实现与 bondsMeta / board 的助手以参数注入。
// 用法：node tools/dump-matchbotjunk.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotjunk.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const U = (p) => pathToFileURL(resolve(UP, p)).href;

const B = await import(U('server/match/bot.js'));
const Board = await import(U('server/match/board.js'));
const { computeBonds, pieceBonds } = await import(U('server/match/bondsMeta.js'));
const { botBondUnavailable } = await import(U('server/match/botBondGroups.js'));
const { advisorPlan, planUnitWeight, planSells } = await import(U('server/match/aiPlan.js'));
const { planProtected } = await import(U('server/match/aiEconomy.js'));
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
  'CROWD', 'crowdOf', 'chessRec', 'isHealer', 'hitsFly', 'isBlocker', 'FOCUS_MEMBER', 'mergeNeed',
  'BENCH_BUDGET', 'PLAN_UNIT_SHARE', 'ENGINE_BONUS', 'CORE_TOP_TIER', 'TOP_ABOVE_CAP', 'HEAL_FROM',
  'HEAL_FIRST', 'HEAL_SECOND', 'CORE_KEEP_OWNED', 'COOP_BENCH_BUDGET'].map(grabConst).join('\n');
const fns = ['ownedBonds', 'bondValue', 'power', 'traitsOf', 'dpsOf', 'armorFit', 'unitBase', 'pieceValue',
  'mainCoreBond', 'teammateBonds', 'copyCounts', 'keeperBases', 'roles', 'context', 'tryDo', 'lineupScore',
  'climbLineup', 'chooseLineup', 'lineupGain'].map(grabFn).join('\n');
const poolFor = (m, ps) => (ps && typeof ps.mainPool === 'function' ? ps.mainPool() : m.pool);
const factory = new Function('effDps', 'fieldModel', 'bondPlan', 'ASPD_MIN', 'basePositionClass',
  'computeBonds', 'countFree', 'poolFor', 'planUnitWeight', 'pieceBonds', 'botBondUnavailable',
  'pagerKeeps', 'planProtected', 'planSells', 'engineFor', 'advisorPlan',
  consts + '\n' + fns + '\nreturn { sellJunk: null, lineupGain, chooseLineup, context, lineupScore };');
// 该夹具 m.isSolo 为假 ⇒ pagerSeat 恒 false；pagerKeeps 的路线本身另有 C# 对拍。
const V = factory(B.effDps, B.fieldModel, B.bondPlan, ASPD_MIN, Board.basePositionClass, computeBonds,
  Board.countFree, poolFor, planUnitWeight, pieceBonds, botBondUnavailable,
  () => false, planProtected, planSells, B.engineFor, advisorPlan);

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
    ['chess_char_1_02_a', { left: 4, tier: 1 }],
    ['chess_char_2_08_a', { left: 2, tier: 2 }],
    ['chess_char_3_04_a', { left: 5, tier: 3 }],
  ],
  has: (base) => base === 'chess_char_3_04_a',
  left: (base) => {
    const e = pool.entries.find(([id]) => id === base);
    return e ? e[1].left : 0;
  },
};

let uid = 1;
const piece = (id) => ({ kind: 'chess', id, uid: uid++, items: [] });
let sold = [];

const mkPs = () => {
  const ps = {
    playerId: 'p0', alive: true, shop: { level: 4 }, layers: { yanShip: 20 }, bonds: {}, bandId: null,
    hand: [], temp: [], board: new Map(), deployCap: 3, bondCountBonus: null,
    _botFocusId: null, _botFocus: null, gd,
    loadoutFor: () => null, fieldRecord: (r) => r,
    allChess() { return [...this.board.values(), ...this.hand, ...this.temp].filter((p) => p && p.kind === 'chess'); },
    find(id) {
      return this.allChess().find((p) => p.uid === id) || null;
    },
    sell(id) {
      for (const arr of [ps.temp, ps.hand]) {
        const i = arr.findIndex((p) => p && p.uid === id);
        if (i >= 0) { arr[i] = null; sold.push(id); return { ok: true }; }
      }
      return { ok: false };
    },
  };
  return ps;
};

const makeBase = () => {
  uid = 1;
  sold = [];
  const ps = mkPs();
  ps.board.set('12,4', piece('chess_char_1_03_a'));
  ps.board.set('11,5', piece('chess_char_3_03_a'));
  ps.board.set('10,6', piece('chess_char_1_12_a'));
  ps.hand = [
    piece('chess_char_2_04_a'),
    null,
    piece('chess_char_1_03_a'),   // 与棋盘同一底：合成进度
    piece('chess_char_1_02_a'),   // 一对
    piece('chess_char_1_02_a'),   // 一对
    piece('chess_char_2_02_a'),   // 治疗
    piece('chess_char_3_08_a'),   // 不攻击
    piece('chess_char_2_08_a'),   // 池里还有
    null,
    piece('chess_char_6_03_a'),   // 高阶但没用
  ];
  return ps;
};

const p1 = {
  playerId: 'p1', alive: true, shop: { level: 4 }, layers: {}, bonds: { yanShip: { count: 3, active: true } },
  bandId: null, hand: [], temp: [], board: new Map(), gd,
  allChess() { return [...this.board.values(), ...this.hand, ...this.temp].filter((p) => p && p.kind === 'chess'); },
};

let p0 = makeBase();
const m = {
  gd, round: 7, alivePlayers: () => [p0, p1], pool, wave, stage, stageId: 's_test',
  _botPath: null, _botTraits: new Map(),
  bossGroupOf() { return null; },
  normalSideOf() { return null; },
  deployFieldOf() { return null; },
};

const uids = (arr) => arr.filter(Boolean).map((p) => p.uid).sort((a, b) => a - b);

// ---- sellJunk：超出板凳预算的先卖，再卖前 4 块 junk ----------------------------------------------
{
  p0 = makeBase();
  const before = p0.allChess().map((p) => p.uid);
  B.sellJunk(m, p0);
  put('sellJunk', {
    sold: sold.slice().sort((a, b) => a - b),
    hand: uids(p0.hand),
    temp: uids(p0.temp),
    before: before.sort((a, b) => a - b),
  });
  probes.push({ name: 'sellJunk' });
}

// ---- lineupGain：满阵容时多一份干员的上场增益 ----------------------------------------------------
{
  p0 = makeBase();
  const ctx = V.context(m, p0);
  // 故意给一个没优化的阵容（治疗 / 不攻击 / 低阶），换人增益才有区别
  const set = p0.allChess().filter((p) => [8, 9, 10].includes(p.uid));
  const cur = { set, score: V.lineupScore(m, p0, set, ctx) };
  const out = {};
  for (const id of ['chess_char_1_03_a', 'chess_char_2_02_a', 'chess_char_1_02_a', 'chess_char_6_03_a', 'no_such_chess']) {
    out[id] = V.lineupGain(m, p0, id, ctx, cur);
  }
  put('lineupGain', out);
  probes.push({ name: 'lineupGain' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbotjunk: ' + items.length + ' items -> ' + OUT);
