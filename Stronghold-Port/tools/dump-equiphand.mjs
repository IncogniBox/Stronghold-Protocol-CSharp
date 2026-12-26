// tools/dump-equiphand.mjs
//
// 上游 0.4 规程装备栏（`config.version.rules.equipHand`）的 PlayerState 对拍：
// stow / handSlot / tempPieces / tempDue / resolveTemp / move / ready 的手牌—装备行分流。
// 用真的 0.4 PlayerState；数据仍用 reference/app/data。用法：node tools/dump-equiphand.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/equiphand.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const U = (p) => pathToFileURL(resolve(UP, p)).href;

const { PlayerState } = await import(U('server/match/PlayerState.js'));
const Board = await import(U('server/match/board.js'));
const { GameData } = await import(U('server/match/gamedata.js'));

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const config = read('config.json');
config.version = { rules: { equipHand: true } };
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config, bosses: read('bosses.json'),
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
const put = (name, value) => items.push({ name, want: canon(value) });

let toasts = 0;
const m = {
  gd, wave: null, stage: { devices: [] }, round: 7, stageId: 's_test', phase: 'PREP',
  dev: false, rules: null, behaviour: null, players: new Map(), lastResults: new Map(),
  _botPath: null, _botTraits: new Map(), registry: { has: () => true },
  isSolo: false, difficulty: 'NORMAL', regulationBondDraw: false,
  chessExcluded: () => false, bondPlayable: () => true,
  pool: null, rngShop: null,
  alivePlayers: () => [],
  nextUid: () => 1000,
  bossGroupOf() { return null; },
  normalSideOf() { return null; },
  deployFieldOf() { return null; },
  deployMapFor() { return Board.buildDeployMap(null); },
  deployLayoutOf() { return null; },
  bossAreaOf() { return { index: -1 }; },
  itemPool: { left: () => 9, need: () => 1, canGain: () => true, owe: () => 0, repay: () => 0 },
  dispatchItem() {}, autoPickPersonalChoice() {}, dispatch() {}, warn() {},
  toast() { toasts++; }, tickerFor() {}, later() {},
  markPrivate() {}, onReadyChanged() {}, sendTo() {},
};

const mkPs = () => {
  toasts = 0;
  return new PlayerState(m, { seat: 0, playerId: 'p0', name: 'p0', isBot: true, connected: true });
};
const item = (uid, id = 'chess_item_1_01_e_a') => ({ kind: 'item', id, uid, items: undefined });
const chess = (uid, id = 'chess_char_1_03_a') => ({ kind: 'chess', id, uid, items: [], dir: 'RIGHT' });
const layout = (ps) => ps.temp.map((p) => (p ? [p.uid, p.id] : null));
const handLayout = (ps) => ps.hand.map((p) => (p ? p.uid : null));

// ---- 初始 + stow：装备进整备区行、棋子进手牌 ------------------------------------------------
{
  const ps = mkPs();
  put('init', { itemSlot: ps.handSlot('item'), chessSlot: ps.handSlot('chess'), tempEmpty: ps.tempEmpty });
  const first = item(1);
  put('stow.item', { ret: ps.stow(first), temp: layout(ps), due: ps.tempDue(first) });
  put('stow.chess', { ret: ps.stow(chess(2)), hand: handLayout(ps) });
}

// ---- 可见行满：第六件装备进隐藏暂存（有到期与提示） -----------------------------------------
{
  const ps = mkPs();
  for (let i = 1; i <= 5; i++) ps.stow(item(i));
  const hidden = item(6);
  put('overflow.item', {
    ret: ps.stow(hidden),
    temp: layout(ps),
    len: ps.temp.length,
    idx: ps.temp.indexOf(hidden),
    due: ps.tempDue(hidden),
    pieces: ps.tempPieces().map((p) => p.uid),
    empty: ps.tempEmpty,
    toasts,
  });
}

// ---- 手牌满：棋子进隐藏暂存（排在已有暂存之后） ---------------------------------------------
{
  const ps = mkPs();
  for (let i = 1; i <= 5; i++) ps.stow(item(i));
  for (let i = 1; i <= 10; i++) ps.stow(chess(10 + i));
  const hiddenChess = chess(30);
  put('overflow.chess', {
    ret: ps.stow(hiddenChess),
    temp: layout(ps),
    idx: ps.temp.indexOf(hiddenChess),
    due: ps.tempDue(hiddenChess),
    pieces: ps.tempPieces().map((p) => p.uid),
    empty: ps.tempEmpty,
    toasts,
  });
}

// ---- resolveTemp：只清隐藏暂存，装备行永不过期 ----------------------------------------------
{
  const ps = mkPs();
  for (let i = 1; i <= 5; i++) ps.stow(item(i));
  const hidden = item(6);
  ps.stow(hidden);
  ps.prepsEnded = 1;
  ps.resolveTemp();
  put('resolve', { temp: layout(ps), len: ps.temp.length, pieces: ps.tempPieces().map((p) => p.uid) });
}

// ---- move：装备不能进手牌；装备行内换位（与占用者对调） --------------------------------------
{
  const ps = mkPs();
  ps.stow(item(1));
  ps.stow(item(2));
  const bad = ps.move(1, { area: 'hand', idx: 0 });
  const swap = ps.move(1, { area: 'temp', idx: 3 });
  put('move', { bad: bad?.error || null, ok: swap?.ok || false, temp: layout(ps) });
}

// ---- ready：装备行满不影响就绪；隐藏暂存挡就绪 ----------------------------------------------
{
  const ps = mkPs();
  for (let i = 1; i <= 5; i++) ps.stow(item(i));
  const ok = ps.setReady(true);
  put('ready.row', { ok: ok?.ok || false, ready: ps.ready });
  const p2 = mkPs();
  p2.temp[5] = chess(40);
  const no = p2.setReady(true);
  put('ready.hidden', { ok: no?.ok || false, error: no?.error || null, ready: p2.ready });
}

writeFileSync(OUT, JSON.stringify({ items, probes: [] }, null, 1));
console.log('equiphand: ' + items.length + ' items -> ' + OUT);
