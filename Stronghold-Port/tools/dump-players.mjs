// tools/dump-players.mjs
//
// server/sim/battle/players.js 的对拍基线（0.4：无 shared/layout.js）。
// 用法：node tools/dump-players.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import { BattlePlayers } from '../reference/app/server/sim/battle/players.js';
import * as S from '../reference/app/server/sim/simdata.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/players.dump.json');
const dataDir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dataDir, f), 'utf8'));
const tables = {
  chess: read('chess.json'), enemies: read('enemies.json'), tokens: read('tokens.json'),
  stages: read('stages.json'), waves: read('waves.json'), backups: read('backups.json'), effects: read('effects.json'),
};

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'function') return '"fn"';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const mk = (kind, extra = {}) => Object.assign(Object.create(BattlePlayers.prototype), {
  kind,
  rect: null,
  players: [],
  _perPlayer: {},
  flags: { dpInit: 10 },
  opts: {},
  units: [],
  allyUnits: [],
  _idSeq: 0,
  data: new S.DataSource(tables, null),
  contentMode: null,
  log() {},
  _internalError() {},
}, extra);

const usnap = (u) => ({
  id: u.id, side: u.side, kind: u.kind, defId: u.defId, name: u.name,
  ownerId: u.ownerId ?? null, uid: u.uid ?? null, skin: u.skin ?? null,
  x: u.x, y: u.y, tileR: u.tileR, tileC: u.tileC, dir: u.dir,
  alive: u.alive, deployed: u.deployed, hp: u.hp,
  base: {
    maxHp: u.base.maxHp, atk: u.base.atk, def: u.base.def, res: u.base.res, aspd: u.base.aspd,
    bat: u.base.bat, blockCnt: u.base.blockCnt, spRecovery: u.base.spRecovery,
    tauntLevel: u.base.tauntLevel, massLevel: u.base.massLevel,
    hpRecoveryPerSec: u.base.hpRecoveryPerSec, cost: u.base.cost, respawnTime: u.base.respawnTime,
  },
  rangeGrid: u.rangeGrid ?? null, items: u.items ?? [], carry: u.carry ?? null,
});

const psnap = (b, ps) => ({
  playerId: ps.playerId, seat: ps.seat, side: ps.side, colOffset: ps.colOffset,
  rowOffset: ps.rowOffset ?? null, coords: ps.coords,
  mirror: ps.mirror, facing: ps.facing, dir: ps.dir, half: ps.half, dp: ps.dp,
  bandId: ps.bandId ?? null, lpForBoss: ps.lpForBoss ?? null,
  morphPairing: ps.morphPairing ?? null,
  bonds: ps.bonds, playerEffects: ps.playerEffects,
  units: ps.units.map(usnap),
  per: b._perPlayer[ps.playerId],
  totals: { units: b.units.length, allies: b.allyUnits.length, idSeq: b._idSeq },
});

const checks = [];

const OP = (over = {}) => ({ chessId: 'chess_char_1_01_a', uid: 'u1', row: 10, col: 4, ...over });
const tokenIds = Object.keys(tables.tokens).sort();
const TOKEN = tokenIds.find((t) => tables.tokens[t].stats && tables.tokens[t].stats.atk > 0) ?? tokenIds[0];

// ---- _addPlayer：镜像 / 半场 / 单位创建 ----
const playerCases = [
  ['normal.L', 'normal', { playerId: 'p1', units: [OP()] }],
  ['normal.R', 'normal', { playerId: 'p1', side: 'R', units: [OP()] }],
  ['boss.L', 'boss', { playerId: 'p1', units: [OP()] }],
  ['boss.R', 'boss', { playerId: 'p1', side: 'R', units: [OP()] }],
  ['hidden.R', 'hidden', { playerId: 'p1', side: 'R', units: [OP()] }],
  ['unite.L', 'unite', { playerId: 'p1', units: [OP()] }],
  ['unite.R', 'unite', { playerId: 'p1', side: 'R', units: [OP()] }],
  ['coloffset8', 'normal', { playerId: 'p1', colOffset: 8, units: [OP()] }],
  ['coloffset8.bossR', 'boss', { playerId: 'p1', side: 'R', colOffset: 8, units: [OP()] }],
  ['rowoffset7', 'normal', { playerId: 'p1', rowOffset: 7, units: [OP()] }],
  ['fieldcoords', 'normal', { playerId: 'p1', coords: 'field', units: [OP({ abs: true })] }],
  ['morphplus', 'normal', { playerId: 'p1', units: [OP()] }, { opts: { morphPairing: 'plus' } }],
  ['unitopts', 'normal', {
    playerId: 'p1',
    units: [OP({ dir: 'UP', potential: 3, skin: 's1', items: ['item_a', 'item_b'], carryState: { down: true }, pieceData: { bondGrants: ['b1'] } })],
  }],
  ['tokenlate', 'normal', {
    playerId: 'p1',
    units: [
      { kind: 'token', tokenId: TOKEN, uid: 'tk1', ownerUid: 'u1', row: 9, col: 3 },
      OP(),
    ],
  }],
  ['tokeninline', 'normal', {
    playerId: 'p1',
    units: [{
      kind: 'token', tokenId: 't_inline', uid: 'tk1', row: 9, col: 3,
      def: {
        name: '内联', profession: 'TOKEN', attackKind: 'melee', dmgType: 'phys',
        stats: { maxHp: 100, atk: 10, def: 5, res: 0, aspd: 100, bat: 1, blockCnt: 1, spRecovery: 1, tauntLevel: 0, massLevel: 0, hpRecoveryPerSec: 0, cost: 0, respawnTime: 0 },
        rangeGrid: [[0, 0]],
      },
    }],
  }],
  ['badtile', 'normal', {
    playerId: 'p1',
    units: [OP({ row: 9.5, uid: 'bad' }), OP({ row: '9', col: '3', uid: 'u2' })],
  }],
];

for (const [name, kind, input, extra = {}] of playerCases) {
  const b = mk(kind, extra);
  b._addPlayer(input);
  checks.push({ kindOf: 'add', name, battleKind: kind, input, extra, out: canon(psnap(b, b.players[0])) });
}

// 两位棋手同场（sequentially）
{
  const b = mk('normal');
  const inputs = [
    { playerId: 'p1', side: 'L', units: [OP({ uid: 'a1' })] },
    { playerId: 'p2', side: 'R', units: [OP({ uid: 'b1', col: 6 })] },
  ];
  for (const input of inputs) b._addPlayer(input);
  checks.push({
    kindOf: 'multi', name: 'add.multipair', battleKind: 'normal', inputs,
    out: canon({ players: b.players.map((ps) => psnap(b, ps)) }),
  });
}

// ---- 坐标 / 方向 / 自有棋盘 ----
const probe = (kind, playerOver = {}) => {
  const b = mk(kind);
  b._addPlayer({ playerId: 'p1', ...playerOver });
  const ps = b.players[0];
  const tiles = [];
  for (const row of [-1, 0, 1, 2, 7, 8, 9, 10, 12, 13, 18]) {
    for (const col of [0, 2, 5, 10, 18, 20]) tiles.push(b.mapTile(ps, row, col));
  }
  tiles.push(b.mapTile(ps, 10, 4, true));
  const dirs = [undefined, 'UP', 'RIGHT', 'DOWN', 'LEFT', 'nope'].map((d) => b.mapDir(ps, d));
  dirs.push(b.mapDir(ps, 'RIGHT', true));
  const own = [];
  const field = [];
  for (let r = 0; r < 19; r++) {
    for (let c = 0; c < 21; c++) {
      if (b.onOwnBoard(ps, r, c)) own.push([r, c]);
      if (b.onFieldBoard(r, c)) field.push([r, c]);
    }
  }
  return { tiles, dirs, own, field };
};

const probeCases = [
  ['normal', 'normal', {}],
  ['normal.R', 'normal', { side: 'R' }],
  ['boss.L', 'boss', {}],
  ['boss.R', 'boss', { side: 'R' }],
  ['rowoffset', 'normal', { rowOffset: 7 }],
  ['coloffset', 'unite', { colOffset: 8 }],
];
for (const [name, kind, over] of probeCases) {
  checks.push({ kindOf: 'map', name: 'map.' + name, battleKind: kind, input: { playerId: 'p1', ...over }, out: canon(probe(kind, over)) });
}

// 两位棋手时 onFieldBoard 的并集
{
  const b = mk('normal');
  b._addPlayer({ playerId: 'p1', side: 'L' });
  b._addPlayer({ playerId: 'p2', side: 'R' });
  const both = [];
  for (let r = 7; r < 15; r++) for (let c = 0; c < 21; c++) if (b.onFieldBoard(r, c)) both.push([r, c]);
  checks.push({ kindOf: 'fieldboard', name: 'map.fieldboard', battleKind: 'normal', out: canon(both) });
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ token: TOKEN, checks }, null, 0), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
