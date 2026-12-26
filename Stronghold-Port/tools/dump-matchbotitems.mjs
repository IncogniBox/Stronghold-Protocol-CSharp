// tools/dump-matchbotitems.mjs
//
// server/match/bot.js 的备战装备动作对拍（第 620 批）：useArt / equipItems / makeHandRoom / freeHandSlot / resolveTemp。
// 私有函数从源文件的临时副本导出（同一目录，相对导入不变），状态用**真的** PlayerState。
// 用法：node tools/dump-matchbotitems.mjs
import { readFileSync, writeFileSync, mkdirSync, unlinkSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotitems.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { PlayerState } = await import('../reference/app/server/match/PlayerState.js');
const { SharedPool } = await import('../reference/app/server/match/pool.js');
const Board = await import('../reference/app/server/match/board.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
const { createRng } = await import('../reference/app/server/sim/rng.js');

const APP = process.env.SP_UPSTREAM_040 || resolve(ROOT, 'reference/app');
const BOT = resolve(APP, 'server/match/bot.js');
const PROBE = resolve(APP, 'server/match/__probe_bot2.mjs');
const SRC = readFileSync(BOT, 'utf8');
const exportedList = [...SRC.matchAll(/export\s*\{([^}]*)\}/g)].map((m) => m[1]).join(',');
const isExported = (n) => new RegExp('export\\s+(?:async\\s+)?(?:function|const|let|class)\\s+' + n + '\\b').test(SRC)
  || new RegExp('\\b' + n + '\\b').test(exportedList);
const NEED = ['useArt', 'equipItems', 'makeHandRoom', 'freeHandSlot', 'resolveTemp', 'context']
  .filter((n) => !isExported(n));
writeFileSync(PROBE, SRC + (NEED.length ? '\nexport { ' + NEED.join(', ') + ' };\n' : ''));
const B = await import(pathToFileURL(PROBE).href);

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
  left: () => 9, need: () => 1, canGain: () => true, owe: () => 0, repay: () => 0,
  take: (id, n) => n,
  pick: (rng, list) => list[Math.floor(rng() * list.length)],
};
let seed = 12345;
let nextUid = 1000;
let artLog = [];
let autoPick = 0;
const noop = () => {};
const psRef = {};
const m = {
  gd, wave, stage, round: 7, stageId: 's_test', phase: 'PREP', botRehearsal: 0,
  dev: false, rules: null, behaviour: null, players: new Map(), itemPool, lastResults: new Map(),
  _botPath: null, _botTraits: new Map(), registry: { has: () => true },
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
  dispatchItem(ps, item, holder, hook, ev) {
    if (hook === 'onArt') {
      artLog.push({
        uid: item.uid, row: ev.row, col: ev.col, dir: ev.dir,
        targets: (ev.targets || []).map((p) => p.uid),
      });
    }
  },
  autoPickPersonalChoice() { autoPick++; },
  dispatch: noop, warn: noop, toast: noop, tickerFor: noop, later: noop,
  markPrivate: noop, onReadyChanged: noop, sendTo: noop,
};

let uid = 1;
const piece = (id, over = {}) => ({ kind: 'chess', id, uid: uid++, items: [], ...over });
const itemPiece = (id) => ({ kind: 'item', id, uid: uid++, items: undefined });

const mkPs = (over = {}) => {
  const ps = new PlayerState(m, { seat: 0, playerId: 'p0', name: 'p0', isBot: true, connected: true });
  ps.shop.level = 4;
  ps.shop.upgradePrice = gd.upgradeBase(4) ?? 0;
  ps.shop.slots = [];
  ps.funds = 10;
  ps.lp = 20;
  psRef.ps = ps;
  return ps;
};
const handPut = (ps, p) => { ps.hand[ps.hand.indexOf(null)] = p; };
const tempAt = (ps, i, p) => { ps.temp[i] = p; };
const state = (ps) => ({
  board: [...ps.board.entries()]
    .map(([k, p]) => [k, p.uid, p.id, (p.items || []).map((it) => it.id)])
    .sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)),
  hand: ps.hand.map((p) => (p ? [p.uid, p.id] : null)),
  temp: ps.temp.map((p) => (p ? [p.uid, p.id] : null)),
  arts: ps.round.arts,
  equipped: ps.stats.itemsEquipped,
  artLog: artLog.slice(),
  autoPick,
});

const fresh = () => {
  uid = 1;
  seed = 12345;
  nextUid = 1000;
  artLog = [];
  autoPick = 0;
  m.pool = new SharedPool(gd);
  m.rngShop = createRng(7);
  m.lastResults = new Map();
};

// ---- artCopy：画卷复制最有价值的干员（落点 = 它的格）-------------------------------------------
{
  fresh();
  const ps = mkPs();
  ps.board.set('10,5', piece('chess_char_1_03_a'));
  ps.board.set('11,6', piece('chess_char_6_03_a'));
  ps.board.set('12,7', piece('chess_char_3_03_a'));
  const art = itemPiece('chess_item_6_02_m');
  handPut(ps, art);
  B.useArt(m, ps, art, B.context(m, ps));
  put('artCopy', state(ps));
  probes.push({ name: 'artCopy' });
}

// ---- artBounty 门槛：上一场不完美 / LP 不足 → 留着 --------------------------------------------
{
  fresh();
  const ps = mkPs();
  ps.board.set('10,5', piece('chess_char_1_03_a'));
  const art = itemPiece('chess_item_6_01_m');
  handPut(ps, art);
  m.lastResults.set('p0', { perfect: false, leaked: [] });
  B.useArt(m, ps, art, B.context(m, ps));
  put('bountyNotPerfect', state(ps));
  probes.push({ name: 'bountyNotPerfect' });
}
{
  fresh();
  const ps = mkPs();
  ps.board.set('10,5', piece('chess_char_1_03_a'));
  const art = itemPiece('chess_item_6_01_m');
  handPut(ps, art);
  ps.lp = 9;
  m.lastResults.set('p0', { perfect: true, leaked: [] });
  B.useArt(m, ps, art, B.context(m, ps));
  put('bountyLowLp', state(ps));
  probes.push({ name: 'bountyLowLp' });
}
{
  fresh();
  const ps = mkPs();
  ps.board.set('10,5', piece('chess_char_1_03_a'));
  const art = itemPiece('chess_item_6_01_m');
  handPut(ps, art);
  m.lastResults.set('p0', { perfect: true, leaked: [{ counted: true }] });
  B.useArt(m, ps, art, B.context(m, ps));
  put('bountyLeaked', state(ps));
  probes.push({ name: 'bountyLeaked' });
}
{
  fresh();
  const ps = mkPs();
  ps.board.set('10,5', piece('chess_char_1_03_a'));
  const art = itemPiece('chess_item_6_01_m');
  handPut(ps, art);
  m.lastResults.set('p0', { perfect: true, leaked: [{ counted: false }] });
  B.useArt(m, ps, art, B.context(m, ps));
  put('bountyOk', state(ps));
  probes.push({ name: 'bountyOk' });
}

// ---- equipItems：一件装备给最强上场，一张法术当画卷用 -------------------------------------------
{
  fresh();
  const ps = mkPs();
  ps.board.set('10,5', piece('chess_char_1_03_a'));
  ps.board.set('11,6', piece('chess_char_6_03_a'));
  handPut(ps, itemPiece('chess_item_6_02_m'));
  handPut(ps, itemPiece('chess_item_1_01_e_a'));
  B.equipItems(m, ps);
  put('equip', state(ps));
  probes.push({ name: 'equip' });
}

// ---- freeHandSlot：机器人自己的席位先销毁悬赏法术，否则卖最弱手牌 ------------------------------
{
  fresh();
  const ps = mkPs();
  handPut(ps, itemPiece('chess_item_6_01_m'));
  for (let i = 0; i < 9; i++) handPut(ps, piece('chess_char_2_02_a'));
  put('freeSlotArt', { ok: B.freeHandSlot(m, ps), state: state(ps) });
  probes.push({ name: 'freeSlotArt' });
}
{
  fresh();
  const ps = mkPs();
  handPut(ps, piece('chess_char_1_03_a'));
  for (let i = 0; i < 9; i++) handPut(ps, piece('chess_char_1_02_a'));
  put('freeSlotSell', { ok: B.freeHandSlot(m, ps), state: state(ps) });
  probes.push({ name: 'freeSlotSell' });
}

// ---- makeHandRoom：卖最弱单张 / 销毁最便宜的其它装备 --------------------------------------------
{
  fresh();
  const ps = mkPs();
  for (let i = 0; i < 10; i++) handPut(ps, piece('chess_char_1_02_a'));
  const cell = itemPiece('chess_item_5_08_e_a');
  tempAt(ps, 4, cell);
  put('roomSell', { ok: B.makeHandRoom(m, ps, cell), state: state(ps) });
  probes.push({ name: 'roomSell' });
}
{
  fresh();
  const ps = mkPs();
  for (let i = 0; i < 10; i++) handPut(ps, itemPiece('chess_item_1_01_e_a'));
  const cell = itemPiece('chess_item_5_08_e_a');
  tempAt(ps, 4, cell);
  put('roomJunk', { ok: B.makeHandRoom(m, ps, cell), state: state(ps) });
  probes.push({ name: 'roomJunk' });
}

// ---- resolveTemp：手牌有空位 → 右到左接走 -----------------------------------------------------
{
  fresh();
  const ps = mkPs();
  tempAt(ps, 3, piece('chess_char_1_03_a'));
  tempAt(ps, 4, itemPiece('chess_item_5_08_e_a'));
  B.resolveTemp(m, ps);
  put('tempRoom', state(ps));
  probes.push({ name: 'tempRoom' });
}

// ---- resolveTemp：手牌满 → 突变细胞腾格、棋子卖掉、剩下的装备销毁 ------------------------------
{
  fresh();
  const ps = mkPs();
  for (let i = 0; i < 10; i++) handPut(ps, piece('chess_char_1_02_a'));
  tempAt(ps, 3, piece('chess_char_1_03_a'));
  tempAt(ps, 4, itemPiece('chess_item_5_08_e_a'));
  B.resolveTemp(m, ps);
  put('tempFull', state(ps));
  probes.push({ name: 'tempFull' });
}

unlinkSync(PROBE);
writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbotitems: ' + items.length + ' items -> ' + OUT);
