// tools/dump-matchbotarrange.mjs
//
// server/match/bot.js 的布阵落子对拍（第 618 批）：arrange（含 applyPlanSteps / liftTokens / placeTokensSteps）。
// 这里用**真的** PlayerState：move 的合法性、交换与召唤物回收都走原工程代码；m 只补宿主面。
// 用法：node tools/dump-matchbotarrange.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotarrange.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { PlayerState } = await import('../reference/app/server/match/PlayerState.js');
const B = await import('../reference/app/server/match/bot.js');
const Board = await import('../reference/app/server/match/board.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'), garrisons: read('garrisons.json'),
}, 'mode_multi_hard');

const GROUND = 'enemy_1000_gopro_2';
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
  entries: new Map([['chess_char_1_02_a', { left: 5, tier: 1 }]]),
  has: () => false,
  left: () => 5,
};
let seed = 12345;
const noop = () => {};
const psRef = {};
const m = {
  gd, wave, stage, round: 7, stageId: 's_test', phase: 'PREP', botRehearsal: 0,
  dev: false, rules: null, behaviour: null, players: new Map(), pool, lastResults: new Map(),
  _botPath: null, _botTraits: new Map(),
  alivePlayers: () => [psRef.ps],
  rngBots: () => {
    seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
    return seed / 4294967296;
  },
  bossGroupOf() { return null; },
  normalSideOf() { return null; },
  deployFieldOf() { return null; },
  deployMapFor() { return Board.buildDeployMap(null); },
  bossAreaOf() { return { index: -1 }; },
  deployLayoutOf() { return null; },
  dispatch: noop, warn: noop, toast: noop, tickerFor: noop, autoPickPersonalChoice: noop,
  later: noop, markPrivate: noop, onReadyChanged: noop, sendTo: noop,
};

let uid = 1;
const piece = (id, over = {}) => ({ kind: 'chess', id, uid: uid++, items: [], dir: 'RIGHT', ...over });
const mkPs = () => {
  const ps = new PlayerState(m, { seat: 0, playerId: 'p0', name: 'p0', isBot: true, connected: true });
  ps.shop.level = 4;
  psRef.ps = ps;
  return ps;
};
const handPut = (ps, p) => { ps.hand[ps.hand.indexOf(null)] = p; };
const handPutAt = (ps, i, p) => { ps.hand[i] = p; };

const state = (ps) => ({
  board: [...ps.board.entries()].map(([k, p]) => [k, p.uid, p.dir]).sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)),
  hand: ps.hand.filter(Boolean).map((p) => p.uid),
  temp: ps.temp.filter(Boolean).map((p) => p.uid),
  deploy: ps.deployCount,
});

// ---- basic：空棋盘，手牌三块 ---------------------------------------------------------------------
{
  seed = 12345; uid = 1;
  const ps = mkPs();
  handPut(ps, piece('chess_char_1_03_a'));
  handPut(ps, piece('chess_char_3_03_a'));
  handPut(ps, piece('chess_char_1_02_a'));
  B.arrange(m, ps, {});
  put('basic', state(ps));
  probes.push({ name: 'basic' });
}

// ---- swap：棋盘上已有没选上的棋子（撤回手牌 / 换位）----------------------------------------------
{
  seed = 12345; uid = 1;
  const ps = mkPs();
  ps.board.set('11,4', piece('chess_char_6_03_a')); // 高阶但会进阵容
  ps.board.set('10,5', piece('chess_char_1_10_a')); // 弱：不在阵容里
  handPut(ps, piece('chess_char_1_03_a'));
  handPut(ps, piece('chess_char_3_03_a'));
  B.arrange(m, ps, {});
  put('swap', state(ps));
  probes.push({ name: 'swap' });
}

// ---- token：手牌里的召唤物也要落位 --------------------------------------------------------------
{
  seed = 12345; uid = 1;
  const ps = mkPs();
  handPut(ps, piece('chess_char_1_03_a'));
  handPut(ps, piece('chess_char_3_03_a'));
  handPut(ps, { kind: 'token', id: 'token_10015_dusk_drgn', uid: uid++, items: [], count: 1 });
  B.arrange(m, ps, {});
  put('token', state(ps));
  probes.push({ name: 'token' });
}

// ---- replay：同一局再 arrange 一次应保持稳定 -----------------------------------------------------
{
  seed = 12345; uid = 1;
  const ps = mkPs();
  handPut(ps, piece('chess_char_1_03_a'));
  handPut(ps, piece('chess_char_3_03_a'));
  handPut(ps, piece('chess_char_1_02_a'));
  B.arrange(m, ps, {});
  const first = state(ps);
  B.arrange(m, ps, {});
  put('replay', { first, second: state(ps) });
  probes.push({ name: 'replay' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbotarrange: ' + items.length + ' items -> ' + OUT);
