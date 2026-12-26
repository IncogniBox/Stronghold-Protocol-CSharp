// tools/dump-matchbotsell.mjs
//
// server/match/bot.js 的板凳出售对拍（第 612 批）：sellWeakestHand（含 context / pieceValue / 突变细胞 / unseen）。
// 私有函数从源文件取出原始函数体求值，导出实现（fieldModel / bondPlan / effDps）以参数注入。
// 用法：node tools/dump-matchbotsell.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotsell.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const B = await import('../reference/app/server/match/bot.js');
const Board = await import('../reference/app/server/match/board.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
const { ASPD_MIN } = await import('../reference/app/server/sim/constants.js');
// 0.4 的 sellWeakestHand 还看策略计划：计划保护的棋子不卖、计划要卖的优先卖。
const { planSells, advisorPlan, planUnitWeight } = await import('../reference/app/server/match/aiPlan.js');
const { planProtected } = await import('../reference/app/server/match/aiEconomy.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'), garrisons: read('garrisons.json'),
}, 'mode_multi_hard');

const GROUND = 'enemy_1000_gopro_2';

const SRC = readFileSync(resolve(ROOT, 'reference/app/server/match/bot.js'), 'utf8');
// 0.4 的导出一律写成 `export function` / `export const`。
const grabFn = (name) => {
  const m = SRC.match(new RegExp('^(?:export )?function ' + name + '\\([^\\n]*\\n?[\\s\\S]*?\\n}', 'm'));
  if (!m) throw new Error('bot.js: function ' + name + ' not found');
  return m[0].replace(/^export /, '');
};
const grabConst = (name) => {
  const m = SRC.match(new RegExp('^(?:export )?const ' + name + ' = [^\\n]*;', 'm'));
  if (!m) throw new Error('bot.js: const ' + name + ' not found');
  return m[0].replace(/^export /, '');
};
const consts = ['TIER_POWER', 'RECURRING_TRAIT_EVENTS', 'LAYER_TRAIT_RE', 'ECON_TRAIT_RE', 'ARMOR_WEIGHT',
  'PLAN_UNIT_SHARE', 'ENGINE_BONUS', 'CORE_HIT', 'CROWD', 'crowdOf', 'chessRec', 'isHealer', 'hitsFly', 'isBlocker',
  'mergeNeed', 'itemEffect', 'isMutationCell', 'unseen'].map(grabConst).join('\n');
const fns = ['ownedBonds', 'bondValue', 'power', 'traitsOf', 'dpsOf', 'armorFit', 'unitBase', 'pieceValue',
  'copyCounts', 'keeperBases', 'roles', 'context', 'tryDo', 'rememberOwned', 'faKeeps', 'pagerKeeps',
  'teammateBonds', 'mainCoreBond', 'engineFor', 'layerCredit', 'onlyHiddenActive', 'sellWeakestHand'].map(grabFn).join('\n');
// 夹具座位不是杰西卡，pagerSeat 固定 false（pagerKeeps 因此恒 false）。
const factory = new Function('effDps', 'fieldModel', 'bondPlan', 'basePositionClass', 'ASPD_MIN',
  'planSells', 'planProtected', 'advisorPlan', 'planUnitWeight',
  consts + '\nconst PAGER_BOND = "kjeragShip";\nfunction pagerSeat() { return false; }\nfunction botBondUnavailable() { return false; }\n' + fns
  + '\nreturn { sellWeakestHand, rememberOwned, unseen };');
const V = factory(B.effDps, B.fieldModel, B.bondPlan, Board.basePositionClass, ASPD_MIN,
  planSells, planProtected, advisorPlan, planUnitWeight);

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
  routes: [{ start: [12, 5], end: [9, 5], checkpoints: [], motion: 'WALK' }],
  spawns: [{ enemyKey: GROUND, count: 2, routeIndex: 0, tag: null, actionIndex: 0, mods: {} }],
};
const stage = { groundPaths: { '12,5->9,5': [[12, 5], [11, 5], [10, 5], [9, 5]] }, devices: [] };
const pool = {
  entries: [
    ['chess_char_1_03_a', { left: 5, tier: 1 }],
    ['chess_char_1_02_a', { left: 4, tier: 1 }],
  ],
  has: () => false,
};
const m = {
  gd, round: 7, alivePlayers: () => [p0], pool, wave, stage, stageId: 's_test',

  _botPath: null, _botTraits: new Map(),
  bossGroupOf() { return null; },
  normalSideOf() { return null; },
  deployFieldOf() { return null; },
};

let sold = null;
const mkPs = (over = {}) => {
  const ps = {
    playerId: 'p0', alive: true, shop: { level: 4 }, layers: {}, bonds: {}, bandId: null,
    hand: [], temp: [], board: new Map(), _botFocusId: null, _botFocus: null, _botSeenUids: null, gd,
    loadoutFor: () => null, fieldRecord: (r) => r,
    allChess() { return [...this.board.values(), ...this.hand, ...this.temp].filter((p) => p && p.kind === 'chess'); },
    sell(uid) {
      for (const arr of [ps.temp, ps.hand]) {
        const i = arr.findIndex((p) => p && p.uid === uid);
        if (i >= 0) { arr[i] = null; sold = uid; return { ok: true }; }
      }
      return { ok: false };
    },
    ...over,
  };
  return ps;
};
let p0 = mkPs();

let uid = 1;
const piece = (id, over = {}) => ({ kind: 'chess', id, uid: uid++, items: [], ...over });
const uids = (arr) => arr.filter(Boolean).map((p) => p.uid).sort((a, b) => a - b);

const base = () => {
  uid = 1;
  return {
    ps: mkPs({
      hand: [
        piece('chess_char_1_03_a'),                              // 强
        piece('chess_char_1_02_a'),                              // 弱近战
        piece('chess_char_1_03_a'),                              // 一对
        piece('chess_char_2_02_a'),                              // 治疗
        piece('chess_char_3_08_a'),                              // 不攻击
        { kind: 'token', id: 'token_10015_dusk_drgn', uid: 90 }, // 召唤物：跳过
      ],
      temp: [],
    }),
  };
};

const state = (ok) => ({ ok, sold, hand: uids(p0.hand), temp: uids(p0.temp) });

// ---- default ------------------------------------------------------------------------------------
{
  sold = null;
  const t = base();
  p0 = t.ps;
  put('default', state(V.sellWeakestHand(m, p0)));
  probes.push({ name: 'default' });
}

// ---- keepPairs false：可以拆一对 ----------------------------------------------------------------
{
  sold = null;
  const t = base();
  p0 = t.ps;
  put('noKeepPairs', state(V.sellWeakestHand(m, p0, { keepPairs: false })));
  probes.push({ name: 'noKeepPairs' });
}

// ---- handOnly：只看手牌（手牌空、弱块在 temp ⇒ 不卖）-------------------------------------------
{
  sold = null;
  uid = 1;
  p0 = mkPs({
    hand: [],
    temp: [piece('chess_char_3_08_a')],
  });
  put('handOnly', state(V.sellWeakestHand(m, p0, { handOnly: true })));
  probes.push({ name: 'handOnly' });
}

// ---- below：最弱的也高于阈值 ⇒ 不卖 -------------------------------------------------------------
{
  sold = null;
  const t = base();
  p0 = t.ps;
  put('below', state(V.sellWeakestHand(m, p0, { below: -1000 })));
  probes.push({ name: 'below' });
}

// ---- keepFresh：本备战买的 / 上次备战后新得到的不动 ---------------------------------------------
{
  sold = null;
  const t = base();
  t.ps.hand[4].boughtRound = 7;              // 不攻击那块是本回合买的
  t.ps.hand[1].uid = 999;                    // 弱近战是「上次备战结束后新得到」
  V.rememberOwned(t.ps);                     // 记下的只有现有的（999 不在）
  t.ps.hand[1].uid = 2;
  p0 = t.ps;
  put('keepFresh', state(V.sellWeakestHand(m, p0, { keepFresh: true })));
  probes.push({ name: 'keepFresh' });
}

// ---- mutation：带突变细胞的不卖 ------------------------------------------------------------------
{
  sold = null;
  const t = base();
  t.ps.hand[4].items = [{ id: 'chess_item_5_08_e_a' }]; // 最弱的那块带细胞
  p0 = t.ps;
  put('mutation', state(V.sellWeakestHand(m, p0)));
  probes.push({ name: 'mutation' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbotsell: ' + items.length + ' items -> ' + OUT);
