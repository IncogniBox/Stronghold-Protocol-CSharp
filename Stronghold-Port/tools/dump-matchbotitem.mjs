// tools/dump-matchbotitem.mjs
//
// server/match/bot.js 的装备目标对拍（第 617 批）：itemTarget。
// itemTarget 是导出的，直接调用；ps / m / ctx 由本脚本搭出来。
// 用法：node tools/dump-matchbotitem.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotitem.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const U = (p) => pathToFileURL(resolve(UP, p)).href;

const B = await import(U('server/match/bot.js'));
const { GameData } = await import(U('server/match/gamedata.js'));

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'), garrisons: read('garrisons.json'),
}, 'mode_multi_hard');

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

const board = new Map([
  ['12,4', piece('chess_char_1_03_a', { items: [{ id: 'chess_item_1_01_e_a' }] })], // 输出
  ['11,5', piece('chess_char_3_03_a')],                                            // 阻挡者
  ['10,6', piece('chess_char_2_02_a')],                                            // 治疗
  ['9,7', piece('chess_char_3_08_a')],                                             // 不攻击
]);
const hand = [
  piece('chess_char_2_04_a'),                 // 板凳（阶 2）
  piece('chess_char_1_02_a'),                 // 一对（活）
  piece('chess_char_1_02_a'),
  piece('chess_char_2_08_a'),                 // 一对（池里没货：死）
  piece('chess_char_2_08_a'),
  piece('chess_char_1_03_b'),                 // 精锐
];
const p0 = {
  playerId: 'p0', alive: true, shop: { level: 4 }, layers: {}, bandId: null,
  bonds: { yanShip: { count: 3, active: true } }, board, hand, temp: [], gd,
  loadoutFor: () => null, fieldRecord: (r) => r,
  allChess() { return [...this.board.values(), ...this.hand, ...this.temp].filter((p) => p && p.kind === 'chess'); },
  find(id) {
    for (const [k, p] of this.board) if (p && p.uid === id) return { area: 'board', key: k, piece: p };
    const hi = this.hand.findIndex((p) => p && p.uid === id);
    if (hi >= 0) return { area: 'hand', idx: hi, piece: this.hand[hi] };
    const ti = this.temp.findIndex((p) => p && p.uid === id);
    if (ti >= 0) return { area: 'temp', idx: ti, piece: this.temp[ti] };
    return null;
  },
};
const pool = {
  entries: [
    ['chess_char_1_02_a', { left: 5 }],
    ['chess_char_2_08_a', { left: 0 }],
  ],
  has: (base) => base === 'chess_char_2_08_a',
  left: (base) => {
    const e = pool.entries.find(([id]) => id === base);
    return e ? e[1].left : 0;
  },
};
const m = { gd, round: 7, pool, rules: null, behaviour: null };
const ctx = {
  ps: p0, owned: null, focus: 'yanShip', second: null, keep: new Set(),
  copies: new Map([['chess_char_1_02_a', 2], ['chess_char_2_08_a', 2]]), pairs: 0,
  roles: { blockers: 1, antiAir: 1, healers: 1, total: 4 }, fly: 0, model: null,
};

const ids = [
  'chess_item_5_04_e_a', // 招募：板凳最高阶单张
  'chess_item_5_05_e_a', // 棋子奖励：活对子最高阶
  'chess_item_5_06_e_a', // 晋升：最强已上场普通
  'chess_item_5_08_e_a', // 突变细胞
  'chess_item_1_04_e_a', // 盟约加层：rel 最高
  'chess_item_6_03_e_a', // 签名装备：该盟约成员
  'chess_item_3_09_e_a', // 生存：阻挡者优先
  'chess_item_1_01_e_a', // 普通装备：输出优先（有空位）
  'chess_item_1_03_e_a', // 消耗品：有空位优先
  'no_such_item',
];
const out = {};
for (const id of ids) {
  const t = B.itemTarget(m, p0, { id, uid: 999 }, ctx);
  out[id] = t ? t.uid : null;
}
put('itemTarget', out);
probes.push({ name: 'itemTarget' });

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbotitem: ' + items.length + ' items -> ' + OUT);
