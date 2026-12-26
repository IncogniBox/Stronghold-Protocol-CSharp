// tools/dump-matchplayerpreview.mjs
//
// server/match/preview.js 的 previewPlayer 对拍（第 623 批）：脱离棋盘 / 手牌 / 临时区、重算盟约、钉住部署图。
// 用法：node tools/dump-matchplayerpreview.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchplayerpreview.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { PlayerState } = await import('../reference/app/server/match/PlayerState.js');
const { previewPlayer } = await import('../reference/app/server/match/preview.js');
const Board = await import('../reference/app/server/match/board.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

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

const noop = () => {};
const m = {
  gd, round: 7, phase: 'PREP', players: new Map(), nextUid: () => 1,
  deployFieldOf: () => null,
  bossAreaOf: () => ({ index: -1 }),
  deployMapFor: () => Board.buildDeployMap(null),
  deployLayoutOf: () => null,
  dispatch: noop, markPrivate: noop, tickerFor: noop, rules: null, behaviour: null, dev: false,
  alivePlayers: () => [psRef.ps],
  sendTo: noop,
};
const psRef = {};

let uid = 1;
const piece = (id, over = {}) => ({ kind: 'chess', id, uid: uid++, items: [], ...over });
const mkPs = () => {
  const ps = new PlayerState(m, { seat: 0, playerId: 'p0', name: 'p0', isBot: true, connected: true });
  psRef.ps = ps;
  return ps;
};
const handPut = (ps, p) => { ps.hand[ps.hand.indexOf(null)] = p; };
const tempAt = (ps, i, p) => { ps.temp[i] = p; };

const bondsOf = (b) => {
  const out = {};
  for (const [k, v] of Object.entries(b || {})) out[k] = { count: v.count, tier: v.tier, active: v.active };
  return out;
};
const mapState = (map) => [...map.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0));
const boardState = (board) => [...board.entries()]
  .map(([k, p]) => [k, p.uid, p.id, (p.items || []).map((it) => it.id)])
  .sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0));
const slotState = (arr) => arr.map((p) => (p ? [p.uid, p.id] : null));

// ---- default：棋盘自带的那一份 ----------------------------------------------------------------
let ps;
{
  uid = 1;
  ps = mkPs();
  ps.board.set('10,4', piece('chess_char_1_03_a'));
  ps.board.set('11,5', piece('chess_char_6_03_a'));
  const a = piece('chess_char_1_03_a');
  handPut(ps, a);
  handPut(ps, piece('chess_char_3_03_a'));
  tempAt(ps, 4, piece('chess_char_1_02_a'));
  const liveBefore = {
    board: boardState(ps.board), hand: slotState(ps.hand), temp: slotState(ps.temp), bonds: bondsOf(ps.bonds),
  };
  const copy = previewPlayer(ps);
  const snap = {
    isSame: copy === ps,
    hasOwnBoard: copy.board !== ps.board,
    board: boardState(copy.board),
    hand: slotState(copy.hand),
    temp: slotState(copy.temp),
    bonds: bondsOf(copy.bonds),
    deployMap: mapState(copy.deployMap()),
    liveAfter: {
      board: boardState(ps.board), hand: slotState(ps.hand), temp: slotState(ps.temp), bonds: bondsOf(ps.bonds),
    },
    liveBefore,
  };
  // 改副本不碰真棋盘
  copy.board.get('10,4').id = 'chess_char_1_10_a';
  copy.hand[0].id = 'chess_char_1_10_a';
  snap.afterMutation = { liveBoard: boardState(ps.board), copyBoard: boardState(copy.board) };
  put('default', snap);
  probes.push({ name: 'default' });
}

// ---- custom：调用方给一份脱离的棋盘（手牌里已在棋盘上的那份置空）-------------------------------
{
  uid = 1;
  ps = mkPs();
  const b1 = piece('chess_char_1_03_a');
  const b2 = piece('chess_char_1_02_a');
  handPut(ps, b1);
  handPut(ps, b2);
  handPut(ps, piece('chess_char_3_03_a'));
  const board = new Map([['10,4', { ...b1 }], ['11,5', { ...b2 }]]);
  const copy = previewPlayer(ps, board);
  put('custom', {
    board: boardState(copy.board),
    hand: slotState(copy.hand),
    bonds: bondsOf(copy.bonds),
    deployMap: mapState(copy.deployMap()),
    liveBoard: boardState(ps.board),
    liveHand: slotState(ps.hand),
  });
  probes.push({ name: 'custom' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchplayerpreview: ' + items.length + ' items -> ' + OUT);
