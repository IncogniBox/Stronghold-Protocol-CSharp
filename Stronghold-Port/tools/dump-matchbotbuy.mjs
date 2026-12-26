// tools/dump-matchbotbuy.mjs
//
// server/match/bot.js 的购买循环对拍（第 619 批）：buyLoopSteps / maybeFreeze。
// 私有生成器从源文件的临时副本导出（同一目录，相对导入不变），状态用**真的** PlayerState：
// 买 / 合成 / 刷新 / 冻结都走原工程代码，m 只补宿主面。
// 用法：node tools/dump-matchbotbuy.mjs
import { readFileSync, writeFileSync, mkdirSync, unlinkSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotbuy.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const U = (p) => pathToFileURL(resolve(UP, p)).href;

const { PlayerState } = await import(U('server/match/PlayerState.js'));
const { SharedPool } = await import(U('server/match/pool.js'));
const Board = await import(U('server/match/board.js'));
const { GameData } = await import(U('server/match/gamedata.js'));
const { createRng } = await import(U('server/sim/rng.js'));

const BOT = resolve(UP, 'server/match/bot.js');
const P = await import(pathToFileURL(BOT).href);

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
const itemPool = {
  left: () => 9,
  need: () => 1,
  canGain: () => true,
  owe: () => 0,
  repay: () => 0,
  take: (id, n) => n,
  pick: (rng, list) => list[Math.floor(rng() * list.length)],
};
let seed = 12345;
let nextUid = 1000;
const noop = () => {};
const psRef = {};
const m = {
  gd, wave, stage, round: 7, stageId: 's_test', phase: 'PREP', botRehearsal: 0,
  dev: false, rules: null, behaviour: null, players: new Map(), itemPool, lastResults: new Map(),
  _botPath: null, _botTraits: new Map(), registry: { has: () => true },
  isSolo: false, difficulty: 'NORMAL', regulationBondDraw: false,
  chessExcluded: () => false, bondPlayable: () => true,
  pool: null, rngShop: null,
  alivePlayers: () => [psRef.ps],
  nextUid: () => nextUid++,
  rngBots: () => {
    seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
    return seed / 4294967296;
  },
  bossGroupOf() { return null; },
  normalSideOf() { return null; },
  deployFieldOf() { return null; },
  deployMapFor() { return Board.buildDeployMap(null); },
  deployLayoutOf() { return null; },
  bossAreaOf() { return { index: -1 }; },
  dispatch: noop, warn: noop, toast: noop, tickerFor: noop, autoPickPossible: noop,
  autoPickPersonalChoice: noop, later: noop, markPrivate: noop, onReadyChanged: noop, sendTo: noop,
};

let uid = 1;
const piece = (id, over = {}) => ({ kind: 'chess', id, uid: uid++, items: [], ...over });

const mkPs = (over = {}) => {
  const ps = new PlayerState(m, { seat: 0, playerId: 'p0', name: 'p0', isBot: true, connected: true });
  ps.shop.level = 4;
  ps.shop.upgradePrice = gd.upgradeBase(4) ?? 0;
  ps.shop.slots = [];
  ps.funds = 10;
  psRef.ps = ps;
  if (over.bandId) ps.bandId = over.bandId;
  return ps;
};
const chessSlot = (id) => ({ kind: 'chess', id, basePrice: gd.chessPrice(id), frozen: false, sold: false });
const itemSlot = (id) => ({ kind: 'item', id, basePrice: gd.itemPrice(id), frozen: false, sold: false });
const handPut = (ps, p) => { ps.hand[ps.hand.indexOf(null)] = p; };
const boardFill = (ps, n, id = 'chess_char_1_02_a') => {
  const keys = ['10,5', '10,6', '10,7', '11,5', '11,6', '11,7', '12,5', '12,6', '12,7', '9,5'];
  for (let i = 0; i < n; i++) ps.board.set(keys[i], piece(id));
};
const uidOf = (p) => (p ? p.uid : null);

const state = (ps) => ({
  funds: ps.funds,
  hand: ps.hand.map((p) => (p ? [p.uid, p.id] : null)),
  temp: ps.temp.map((p) => (p ? [p.uid, p.id] : null)),
  board: [...ps.board.entries()]
    .map(([k, p]) => [k, p.uid, p.id])
    .sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)),
  slots: ps.shop.slots.map((s) => (s ? [s.kind, s.id, !!s.sold] : null)),
  frozen: !!ps.shop.frozen,
  offers: ps.offers.length,
  buys: ps.round.buys,
  refreshes: ps.round.refreshes,
  merges: ps.stats.merges,
});

const fresh = () => {
  uid = 1;
  seed = 12345;
  nextUid = 1000;
  m.pool = new SharedPool(gd);
  m.rngShop = createRng(7);
};

const drain = (gen) => { for (const _ of gen) { /* step through */ } };

// ---- fill：空棋盘，先买人补上 ----------------------------------------------------------------
{
  fresh();
  const ps = mkPs();
  handPut(ps, piece('chess_char_3_03_a'));
  ps.shop.slots = [chessSlot('chess_char_1_03_a'), chessSlot('chess_char_6_03_a')];
  ps.funds = 10;
  drain(P.buyLoopSteps(m, ps, { fillOnly: true, maxRefreshes: 0 }));
  put('fill', state(ps));
  probes.push({ name: 'fill' });
}

// ---- fullMerge：满阵容，补第三份合成精锐 ------------------------------------------------------
{
  fresh();
  const ps = mkPs();
  boardFill(ps, 8);
  handPut(ps, piece('chess_char_1_03_a'));
  handPut(ps, piece('chess_char_1_03_a'));
  ps.shop.slots = [chessSlot('chess_char_1_03_a'), chessSlot('chess_char_6_03_a')];
  ps.funds = 10;
  drain(P.buyLoopSteps(m, ps, { fillOnly: false, maxRefreshes: 0 }));
  put('fullMerge', state(ps));
  probes.push({ name: 'fullMerge' });
}

// ---- fullUpgrade：满阵容，只买提升阵容的（高阶干员 vs 重复弱块）---------------------------------
{
  fresh();
  const ps = mkPs();
  boardFill(ps, 8);
  ps.shop.slots = [chessSlot('chess_char_1_02_a'), chessSlot('chess_char_6_03_a')];
  ps.funds = 10;
  drain(P.buyLoopSteps(m, ps, { fillOnly: false, maxRefreshes: 0 }));
  put('fullUpgrade', state(ps));
  probes.push({ name: 'fullUpgrade' });
}

// ---- reserve：留本金的盟约（坎诺特）不把本金花掉；同条件普通盟约会买 --------------------------
{
  fresh();
  const ps = mkPs({ bandId: 'band_cannot' });
  boardFill(ps, 8);
  ps.shop.slots = [chessSlot('chess_char_6_03_a')];
  ps.funds = 6;
  drain(P.buyLoopSteps(m, ps, { fillOnly: false, maxRefreshes: 0 }));
  put('reserve', state(ps));
  probes.push({ name: 'reserve' });
}
{
  fresh();
  const ps = mkPs();
  boardFill(ps, 8);
  ps.shop.slots = [chessSlot('chess_char_6_03_a')];
  ps.funds = 6;
  drain(P.buyLoopSteps(m, ps, { fillOnly: false, maxRefreshes: 0 }));
  put('reserveFree', state(ps));
  probes.push({ name: 'reserveFree' });
}

// ---- secondCopy：满阵容、手牌快满时也收 keeper 的第二份 -----------------------------------------
{
  fresh();
  const ps = mkPs();
  boardFill(ps, 8);
  handPut(ps, piece('chess_char_1_03_a'));
  for (let i = 0; i < 7; i++) handPut(ps, piece('chess_char_2_02_a'));
  ps.shop.slots = [chessSlot('chess_char_1_03_a')];
  ps.funds = 10;
  drain(P.buyLoopSteps(m, ps, { fillOnly: false, maxRefreshes: 0 }));
  put('secondCopy', state(ps));
  probes.push({ name: 'secondCopy' });
}

// ---- item：买得起的装备（有携带者）-----------------------------------------------------------
{
  fresh();
  const ps = mkPs();
  ps.board.set('10,5', piece('chess_char_1_03_a'));
  ps.shop.slots = [itemSlot('chess_item_1_01_e_a')];
  ps.funds = 10;
  drain(P.buyLoopSteps(m, ps, { fillOnly: false, maxRefreshes: 0 }));
  put('item', state(ps));
  probes.push({ name: 'item' });
}

// ---- refresh：买不起时用免费刷新摇下一排 -------------------------------------------------------
{
  fresh();
  const ps = mkPs();
  ps.shop.slots = [chessSlot('chess_char_6_03_a')];
  ps.shop.freeRefreshes = 1;
  ps.funds = 2;
  drain(P.buyLoopSteps(m, ps, { fillOnly: false, maxRefreshes: 1 }));
  put('refresh', state(ps));
  probes.push({ name: 'refresh' });
}

// ---- freeze：买不起的对子第三份冻住商店 / 买得起不冻 -------------------------------------------
{
  for (const [name, funds] of [['freeze', 1], ['nofreeze', 10]]) {
    fresh();
    const ps = mkPs();
    handPut(ps, piece('chess_char_1_03_a'));
    handPut(ps, piece('chess_char_1_03_a'));
    ps.shop.slots = [chessSlot('chess_char_1_03_a')];
    ps.funds = funds;
    P.maybeFreeze(m, ps);
    put(name, state(ps));
    probes.push({ name });
  }
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbotbuy: ' + items.length + ' items -> ' + OUT);
