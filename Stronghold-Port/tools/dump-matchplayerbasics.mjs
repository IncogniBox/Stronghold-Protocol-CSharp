// tools/dump-matchplayerbasics.mjs
//
// server/match/player/basics.js 的对拍：座位标志 / 计数、临时区到期、loadout、补位、部署地图与撤离。
// 用真实 data/chess.json + backups.json 的少量记录装配假状态。
// 用法：node tools/dump-matchplayerbasics.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchplayerbasics.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { PlayerBasics } = await import('../reference/app/server/match/player/basics.js');
const { PlayerPieces } = await import('../reference/app/server/match/player/pieces.js');
const { PlayerPlacement } = await import('../reference/app/server/match/player/placement.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (typeof v === 'function') return '"fn"';
  if (v instanceof Map) return canon([...v.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)));
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const chess = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data/chess.json'), 'utf8'));
const backups = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data/backups.json'), 'utf8'));
const chessIds = Object.keys(chess).sort();
const normalIds = chessIds.filter((id) => !chess[id].isGolden && !chess[id].isDiy && chess[id].chessId === id);
const meleeId = normalIds.find((id) => (chess[id].position || '').toUpperCase() === 'MELEE') || normalIds[0];
const rangedId = normalIds.find((id) => (chess[id].position || '').toUpperCase() === 'RANGED') || normalIds[1];
// 有补位记录的棋子
const backupKeys = Object.keys(backups || {}).sort();
const standInChessId = normalIds.find((id) => chess[id].backup && chess[id].backup.charId) || null;
const standById = {};
if (standInChessId) standById[standInChessId] = {
  chessId: standInChessId, baseId: standInChessId, name: 'STANDIN', position: 'ALL',
  skills: [], talents: [], modules: [],
};

const got = {};
const put = (name, value) => { got[name] = canon(value); };

let uid = 0;
const toasts = [];
const st = Object.create(PlayerBasics.prototype);
for (const p of [PlayerPieces, PlayerPlacement]) {
  for (const k of Reflect.ownKeys(p.prototype)) if (k !== 'constructor') st[k] = p.prototype[k];
}
Object.assign(st, {
  isBot: false, left: false, autoplay: false,
  playerId: 'p1', prepsEnded: 2, ready: false,
  handSize: 10, tempSize: 5,
  hand: new Array(10).fill(null),
  temp: new Array(5).fill(null),
  board: new Map(),
  _tempDue: new Map(),
  loadout: {}, ops: {}, skins: {}, standIns: null, _standInSet: new Set(),
  deployCapBonus: 0, deployCapMin: 0,
  _deployMap: null, _deployField: undefined, _deployArea: undefined, _legalityStale: false,
  m: {
    phase: 'PREP', round: 3, roomCode: 'R1',
    log: { warn() {} },
    nextUid: () => ++uid,
    toast: (_ps, kind, message) => toasts.push([kind, message]),
    markPrivate() {},
    deployFieldOf: () => 'normal',
    bossAreaOf: () => ({ index: 0 }),
    deployMapFor: () => new Map([['10,4', 'melee'], ['9,2', 'ranged']]),
  },
  gd: {
    raw: { chess, backups },
    config: { version: null },
    deployCap: 8,
    chess: (id) => chess[id],
    standIn: (id) => standById[id] || null,
    baseIdOf: (id) => (typeof id === 'string' ? id.replace(/_[ab]$/, '') : id),
  },
});
st._legal = (piece, r, c) => !(r === 10 && c === 4);
st.recompute = () => {};

// ---- 标志与计数 ------------------------------------------------------------------------------------------------------
put('flags.human', [st.isHumanActive, st.botControlled]);
st.left = true;
put('flags.left', [st.isHumanActive, st.botControlled]);
st.left = false; st.autoplay = true;
put('flags.autoplay', [st.isHumanActive, st.botControlled]);
st.autoplay = false;
put('deployCap', st.deployCap);
st.deployCapBonus = 3; st.deployCapMin = 12;
put('deployCap2', st.deployCap);
st.deployCapBonus = 0; st.deployCapMin = 0;
put('tempEmpty', [st.tempEmpty]);

// ---- 临时区到期 ------------------------------------------------------------------------------------------------------
const c1 = st.newPiece('chess', meleeId);
st.stow(c1);
const t1 = st.newPiece('chess', rangedId);
while (st.hand.some((p) => p == null)) st.stow(st.newPiece('chess', meleeId));
st.stow(t1);
put('tempDue.now', [st.tempDue(t1), st._tempDueNow(), st.prepsEnded]);
st.ready = true;
put('tempDue.ready', [st._tempDueNow()]);
st.m.phase = 'COMBAT';
put('tempDue.combat', [st._tempDueNow()]);
st.m.phase = 'PREP'; st.ready = false;
put('tempDue.missing', st.tempDue({ uid: 999 }));

// ---- loadout --------------------------------------------------------------------------------------------------------
put('loadout.empty', [st.setLoadout({}), st.loadout]);
put('loadout.bad', [st.setLoadout({ nope: { skill: 0 } })]);
put('loadout.bot', (() => { st.isBot = true; const r = st.setLoadout({}); st.isBot = false; return r; })());
put('loadoutFor', st.loadoutFor(chess[meleeId]));
put('cultivationFor', st.cultivationFor(chess[meleeId]));
put('cultivationStandIn', st.cultivationFor({ chessId: 'x', isDiy: false }));

// ---- 补位 -----------------------------------------------------------------------------------------------------------
put('notOwned.bad', [st.setNotOwned('x')]);
if (standInChessId) {
  put('notOwned.set', [st.setNotOwned([standInChessId, 'nope']), st.standIns]);
  const rec = chess[standInChessId];
  put('standIn.fields', [st.fieldsStandIn(rec), st.fieldsStandIn(chess[meleeId]), st.fieldsStandIn(null)]);
  put('standIn.fieldRecord', st.fieldRecord(rec));
  put('standIn.skinCharId', st.skinCharIdOf(rec));
}

// ---- 部署地图与撤离 --------------------------------------------------------------------------------------------------
const dm = st.deployMap();
put('deployMap.first', [[...dm.entries()], st._deployField, st._deployArea]);
st.m.deployFieldOf = () => 'bossL';
st.m.bossAreaOf = () => ({ index: 1 });
put('deployMap.field', [st.deployMap() === dm, st._deployField, st._deployArea, st._legalityStale]);

// 撤离：棋盘上一名干员站在不合法格上
const bp = st.newPiece('chess', meleeId);
st.board.set('10,4', bp);
st.board.set('9,2', st.newPiece('token', 'tk', { ownerUid: bp.uid }));
st._legalityStale = true;
put('evict.count', st._evictIllegal());
put('evict.state', {
  board: [...st.board.keys()],
  hand: st.hand.map((p) => (p ? p.uid : null)),
  temp: st.temp.map((p) => (p ? p.uid : null)),
  stale: st._legalityStale,
  toasts,
});
put('dirty', (() => { st.dirty(); return true; })());

writeFileSync(OUT, JSON.stringify({ items: Object.keys(got).sort().map((name) => ({ name, want: got[name] })) }, null, 1));
console.log('wrote', OUT, Object.keys(got).length, 'items');
