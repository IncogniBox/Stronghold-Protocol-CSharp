// tools/dump-matchbotpager.mjs
//
// §37.69 杰西卡 → 谢拉格：`botBandWeights(m, ps).forced`（= pagerPick 强制的策略）对拍。
// 对拍的是上游 0.4 的 bot.js；数据仍用 reference/app/data（与其它 bot 对拍同一份夹具）。
// 用法：node tools/dump-matchbotpager.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotpager.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const B = await import(`file:///${UP.replace(/\\/g, '/')}/server/match/bot.js`);
const { GameData } = await import(`file:///${UP.replace(/\\/g, '/')}/server/match/gamedata.js`);

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'),
}, 'mode_multi_hard');

const KJERAG = [
  'chess_char_1_02_a', 'chess_char_2_03_a', 'chess_char_2_05_a',
  'chess_char_3_11_a', 'chess_char_3_14_a', 'chess_char_4_03_a',
];

const mkPs = (over = {}) => ({
  playerId: 'p0', alive: true, isBot: true, autoplay: false, bandId: 'band_jesica',
  shop: { level: 4 }, layers: {}, bonds: {}, hand: [], temp: [],
  board: new Map(), gd: null,
  allChess() { return [...this.board.values(), ...this.hand, ...this.temp].filter((p) => p && p.kind === 'chess'); },
  ...over,
});
const mkM = (over = {}) => ({
  gd, isSolo: true, difficulty: 'ABYSS', round: 1, order: [], pool: { entries: [] },
  rngBots: () => 0.5, bondPlayable: () => true,
  alivePlayers() { return [this.ps]; },
  ...over,
});
const pool = (ids) => ({ entries: ids.map((id) => [id, { left: 9, tier: gd.chess(id)?.tier ?? 1 }]) });

const cases = [
  ['forced', mkPs(), mkM({ ps: null, pool: pool(KJERAG) })],
  ['short', mkPs(), mkM({ ps: null, pool: pool(KJERAG.slice(0, 5)) })],
  ['coop', mkPs(), mkM({ ps: null, isSolo: false, pool: pool(KJERAG) })],
  ['hard', mkPs(), mkM({ ps: null, difficulty: 'HARD', pool: pool(KJERAG) })],
  ['human', mkPs({ isBot: false }), mkM({ ps: null, pool: pool(KJERAG) })],
  ['autoplay', mkPs({ autoplay: true }), mkM({ ps: null, pool: pool(KJERAG) })],
  ['otherBand', mkPs({ bandId: 'band_bldsk' }), mkM({ ps: null, pool: pool(KJERAG) })],
];

const items = [];
const probes = [];
for (const [name, ps, m] of cases) {
  m.ps = ps;
  const { forced } = B.botBandWeights(m, ps);
  items.push({ name, want: forced ?? null });
  probes.push({ name });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbotpager: ' + items.length + ' items -> ' + OUT);
