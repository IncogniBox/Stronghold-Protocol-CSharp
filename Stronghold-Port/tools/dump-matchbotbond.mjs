// tools/dump-matchbotbond.mjs
//
// server/match/bot.js 的盟约计划对拍（第 606 批）：ownedBonds / bondPoolStats / mainCoreBond / bondPlan。
// 用法：node tools/dump-matchbotbond.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotbond.dump.json');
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
  items: read('items.json'), tokens: read('tokens.json'),
}, 'mode_multi_hard');

const YAN = 'yanShip';
const SAR = 'sargonShip';
const VIC = 'victoriaShip';
const PRE = 'preciShip';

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
const piece = (id) => ({ kind: 'chess', id, uid: uid++ });
const mkPs = (id, over = {}) => ({
  playerId: id, alive: true, isBot: false, shop: { level: 4 }, layers: {}, bonds: {}, bandId: null,
  hand: [], temp: [], board: new Map(), _botFocusId: null, _botFocus: null,
  allChess() { return [...this.board.values(), ...this.hand, ...this.temp].filter((p) => p && p.kind === 'chess'); },
  ...over,
});

const p0 = mkPs('p0', {
  hand: [
    piece('chess_char_1_03_a'), piece('chess_char_2_04_a'), piece('chess_char_3_03_a'), // yan ×3
    piece('chess_char_1_12_a'), piece('chess_char_2_06_a'),                          // sar ×2
    piece('chess_char_1_06_a'),                                                     // vic ×1
    piece('chess_char_1_09_a'),                                                     // preci? (见下)
  ],
  layers: { [YAN]: 25, [SAR]: 5 },
  _botFocusId: SAR,
});
const p1 = mkPs('p1', { bonds: { [YAN]: { count: 3 } } });
const pool = { entries: [
  ['chess_char_3_04_a', { left: 5 }],
  ['chess_char_2_08_a', { left: 2 }],
  ['chess_char_1_02_a', { left: 4 }],
  ['chess_char_9_99_z', { left: 9 }],
] };
const m = { gd, round: 5, alivePlayers: () => [p0, p1], pool };

// ---- plan：focus / second / 缓存 ------------------------------------------------------------------
{
  const plan = B.bondPlan(m, p0);
  put('plan', { key: plan.key, focus: plan.focus, second: plan.second, focusId: p0._botFocusId });
  probes.push({ name: 'plan' });
}

// ---- cached：同一 key 直接复用 --------------------------------------------------------------------
{
  const first = B.bondPlan(m, p0);
  const second = B.bondPlan(m, p0);
  put('cached', {
    same: first === second, focus: second.focus, second: second.second, key: second.key,
  });
  probes.push({ name: 'cached' });
}

// ---- none：没有可用的核心盟约 ---------------------------------------------------------------------
{
  const empty = mkPs('p9', { hand: [piece('chess_char_1_10_a')] });
  const p9m = { gd, round: 1, alivePlayers: () => [empty], pool: { entries: [] } };
  const plan = B.bondPlan(p9m, empty);
  put('none', { key: plan.key, focus: plan.focus, second: plan.second, focusId: empty._botFocusId ?? null });
  probes.push({ name: 'none' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbotbond: ' + items.length + ' items -> ' + OUT);
