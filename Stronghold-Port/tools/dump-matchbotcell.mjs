// tools/dump-matchbotcell.mjs
//
// server/match/bot.js 的装备目标对拍（第 616 批）：slotFree / cellTarget / lastPerfect。
// cellTarget 导出；slotFree / lastPerfect 为私有，从源文件取原始函数体求值。
// 用法：node tools/dump-matchbotcell.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotcell.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const B = await import('../reference/app/server/match/bot.js');
const Board = await import('../reference/app/server/match/board.js');
const { morphSlotPolicy, ruleOption } = await import('../reference/app/shared/plugins/rules.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
const { ASPD_MIN } = await import('../reference/app/server/sim/constants.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'), garrisons: read('garrisons.json'),
}, 'mode_multi_hard');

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
const consts = ['TIER_POWER', 'RECURRING_TRAIT_EVENTS', 'LAYER_TRAIT_RE', 'ECON_TRAIT_RE', 'ARMOR_WEIGHT',
  'CROWD', 'crowdOf', 'chessRec', 'isHealer', 'hitsFly', 'isBlocker', 'itemEffect', 'isMutationCell']
  .map(grabConst).join('\n');
const fns = ['ownedBonds', 'bondValue', 'power', 'traitsOf', 'dpsOf', 'armorFit', 'unitBase', 'pieceValue',
  'slotFree', 'lastPerfect'].map(grabFn).join('\n');
const cellTarget = B.cellTarget;
const factory = new Function('effDps', 'ASPD_MIN', 'basePositionClass', 'morphSlotPolicy',
  'ruleOption',
  consts + '\n' + fns + '\nreturn { slotFree, lastPerfect };');
const V = factory(B.effDps, ASPD_MIN, Board.basePositionClass, morphSlotPolicy, ruleOption);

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
const mkPs = (over = {}) => ({
  playerId: 'p0', alive: true, shop: { level: 4 }, layers: {}, bonds: {}, bandId: null,
  hand: [], temp: [], board: new Map(), _botFocusId: null, _botFocus: null, gd,
  loadoutFor: () => null, fieldRecord: (r) => r,
  allChess() { return [...this.board.values(), ...this.hand, ...this.temp].filter((p) => p && p.kind === 'chess'); },
  ...over,
});
const m = { gd, round: 7, rules: null, behaviour: null };

// ---- slotFree：2 件装备满格 / 空着 ---------------------------------------------------------------
{
  const p0 = mkPs({
    hand: [
      piece('chess_char_1_03_a'),
      piece('chess_char_1_06_a', { items: [{ id: 'chess_item_1_01_e_a' }, { id: 'chess_item_1_02_e_a' }] }),
    ],
  });
  put('slotFree', {
    empty: V.slotFree(m, p0, p0.hand[0]),
    full: V.slotFree(m, p0, p0.hand[1]),
  });
  probes.push({ name: 'slotFree' });
}

// ---- cellTarget：最弱的普通干员（跳过精锐 / 6 阶 / 对子 / 带细胞 / 满格）-------------------------
{
  uid = 1;
  const p0 = mkPs({
    hand: [
      piece('chess_char_1_03_a'),                                   // 强
      piece('chess_char_3_08_a'),                                   // 不攻击（最弱）
      piece('chess_char_2_02_a'),                                   // 治疗
      piece('chess_char_1_03_b'),                                   // 精锐
      piece('chess_char_6_03_a'),                                   // 6 阶
      piece('chess_char_1_02_a'),                                   // 一对中的一块
      piece('chess_char_1_02_a'),                                   // 一对中的另一块
      piece('chess_char_1_12_a', { items: [{ id: 'chess_item_5_08_e_a' }] }), // 已带细胞
      piece('chess_char_2_04_a', { items: [{ id: 'chess_item_1_01_e_a' }, { id: 'chess_item_1_02_e_a' }] }), // 满格
    ],
  });
  const ctx = {
    copies: new Map([
      ['chess_char_1_02_a', 2],
    ]),
  };
  const target = cellTarget(m, p0, ctx);
  put('cellTarget', { uid: target ? target.uid : null });
  probes.push({ name: 'cellTarget' });
}

// ---- cellTarget：全都不能用 ⇒ null ----------------------------------------------------------------
{
  uid = 1;
  const p0 = mkPs({
    hand: [
      piece('chess_char_1_03_b'), // 精锐
      piece('chess_char_6_03_a'), // 6 阶
      piece('chess_char_2_04_a', { items: [{ id: 'chess_item_1_01_e_a' }, { id: 'chess_item_1_02_e_a' }] }),
    ],
  });
  put('cellNone', { uid: cellTarget(m, p0, { copies: new Map() }) ? 1 : null });
  probes.push({ name: 'cellNone' });
}

// ---- lastPerfect ---------------------------------------------------------------------------------
{
  const ps = { playerId: 'p0' };
  const host = (r) => ({ lastResults: r ? new Map([['p0', r]]) : null });
  put('lastPerfect', {
    none: V.lastPerfect(host(null), ps),
    clean: V.lastPerfect(host({ perfect: true, leaked: [] }), ps),
    leak: V.lastPerfect(host({ perfect: true, leaked: [{ count: 2 }] }), ps),
    uncounted: V.lastPerfect(host({ perfect: true, leaked: [{ count: 2, counted: false }] }), ps),
    notPerfect: V.lastPerfect(host({ perfect: false, leaked: [] }), ps),
    noFlag: V.lastPerfect(host({ leaked: [] }), ps),
  });
  probes.push({ name: 'lastPerfect' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbotcell: ' + items.length + ' items -> ' + OUT);
