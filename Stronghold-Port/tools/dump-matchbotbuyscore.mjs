// tools/dump-matchbotbuyscore.mjs
//
// server/match/bot.js 的买分对拍（第 607 批）：keeperBases / roles / bondValue / power / traitsOf /
// copyCounts / context / buyScoreOf。
// 用法：node tools/dump-matchbotbuyscore.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotbuyscore.dump.json');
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

const YAN = 'yanShip';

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
  hand: [], temp: [], board: new Map(), _botFocusId: null, _botFocus: null, gd,
  allChess() { return [...this.board.values(), ...this.hand, ...this.temp].filter((p) => p && p.kind === 'chess'); },
  ...over,
});

const p0 = mkPs('p0', {
  hand: [
    piece('chess_char_1_03_a'), piece('chess_char_1_03_a'), // 一对（合成进度）
    piece('chess_char_2_04_a'), piece('chess_char_3_03_a'), // yan 成员
  ],
});
const p1 = mkPs('p1', { bandId: 'band_paganini' });
const poolIds = new Set(['chess_char_5_01_a']);
const poolEntries = [
  ['chess_char_1_02_a', { left: 4, tier: 1 }],
  ['chess_char_2_02_a', { left: 3, tier: 2 }],
  ['chess_char_3_08_a', { left: 2, tier: 3 }],
  ['chess_char_5_01_a', { left: 5, tier: 5 }],
  ['chess_char_3_04_a', { left: 5, tier: 3 }],
];
const m = {
  gd, round: 5, alivePlayers: () => [p0, p1],
  pool: { entries: poolEntries, has: (base) => poolIds.has(base) },
  wave: null, stage: {}, stageId: 's_test', _botPath: null, _botTraits: new Map(),
  bossGroupOf() { return null; },
  normalSideOf() { return null; },
  deployFieldOf() { return null; },
};

// ---- scores：不同候选的买分 ---------------------------------------------------------------------
{
  const ids = [
    'chess_char_1_03_a', // 已有 2 份（合成）
    'chess_char_2_04_a', // 已有 1 份（keeper 的一对）
    'chess_char_1_02_a', // 全新
    'chess_char_2_02_a', // 治疗
    'chess_char_3_08_a', // 不攻击
    'chess_char_5_01_a', // 高阶层 + 队友策略吃它的盟约
  ];
  const out = {};
  for (const id of ids) out[id] = B.buyScoreOf(m, p0, id);
  put('scores', out);
  probes.push({ name: 'scores' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbotbuyscore: ' + items.length + ' items -> ' + OUT);
