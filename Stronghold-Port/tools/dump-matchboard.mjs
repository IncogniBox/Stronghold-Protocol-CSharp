// tools/dump-matchboard.mjs
//
// server/match/board.js（布阵合法性 / 棋盘助手）的逐项对拍基线。
// 用法：node tools/dump-matchboard.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchboard.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const B = await import('../reference/app/server/match/board.js');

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

const data = (name) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', name), 'utf8'));
const stages = data('stages.json');
const chess = data('chess.json');
const tokens = data('tokens.json');

const got = {};
const put = (name, value) => { got[name] = canon(value); };
const rect = (r) => ({ r0: r.r0, r1: r.r1, c0: r.c0, c1: r.c1 });
const entries = (m) => [...m.entries()].map(([k, v]) => [k, v]).sort((a, b) => (a[0] < b[0] ? -1 : 1));

// ---- 常量与棋盘助手 ---------------------------------------------------------------------------------------------------
put('FIELD', rect(B.FIELD));
put('BOARD_ROWS_ABOVE_BOSS', B.BOARD_ROWS_ABOVE_BOSS);
put('BOSS_MIRROR_COL', B.BOSS_MIRROR_COL);
put('DEPLOY_FIELDS', B.DEPLOY_FIELDS);
put('tileKey(10,5)', B.tileKey(10, 5));
put('parseKey("10,5")', B.parseKey('10,5'));
put('pieceDir(UP)', B.pieceDir({ dir: 'UP' }));
put('pieceDir(none)', B.pieceDir({}));
put('pieceDir(bad)', B.pieceDir({ dir: 'X' }));
put('parseDir(null)', B.parseDir(null));
put('parseDir(LEFT)', B.parseDir('LEFT'));
put('parseDir(bad)', B.parseDir('X'));
put('inField(9,2)', B.inField(9, 2));
put('inField(8,2)', B.inField(8, 2));
put('inField(9,11)', B.inField(9, 11));
put('fieldTile(bossL,10,8)', B.fieldTile('bossL', 10, 8));
put('boardTileOf(bossR,3,12)', B.boardTileOf('bossR', 3, 12));

// ---- 每张官方地图的布阵地图（三个场地） -------------------------------------------------------------------------------
const stageIds = Object.keys(stages).sort();
for (const id of stageIds) {
  for (const field of ['normal', 'bossL', 'bossR']) {
    put(`deploy.${id}.${field}`, entries(B.buildDeployMap(stages[id], { field })));
  }
}

// 装置覆盖 / 地块覆盖：挑一张有装置的地图
const devStageId = stageIds.find((id) => Array.isArray(stages[id].devices) && stages[id].devices.length);
if (devStageId) {
  const st = stages[devStageId];
  const withAlias = st.devices.find((d) => d.alias != null);
  if (withAlias) {
    put(`deploy.${devStageId}.aliasOff`, entries(B.buildDeployMap(st, { deviceOverrides: { [withAlias.alias]: false } })));
    put(`deploy.${devStageId}.aliasOn`, entries(B.buildDeployMap(st, { deviceOverrides: { [withAlias.alias]: true } })));
  }
  put(`deploy.${devStageId}.tileOverrides`, entries(B.buildDeployMap(st, {
    tileOverrides: { '10,4': 'none', '10,5': 'melee', '9,2': 'ranged' },
  })));
}
// 没有关卡数据：开放棋盘
put('deploy.null', entries(B.buildDeployMap(null)));

// ---- 类别 --------------------------------------------------------------------------------------------------------------
const meleeId = Object.keys(chess).find((id) => (chess[id].position || '').toUpperCase() === 'MELEE');
const rangedId = Object.keys(chess).find((id) => (chess[id].position || '').toUpperCase() === 'RANGED');
const tokenOnly = Object.keys(tokens).find((id) => tokens[id].rangedTilesOnly === true);
put('positionClass(melee)', B.positionClass(chess[meleeId]));
put('positionClass(ranged)', B.positionClass(chess[rangedId]));
put('positionClass(null)', B.positionClass(null));
put('positionClass(token)', tokenOnly ? B.positionClass(tokens[tokenOnly]) : null);
put('basePositionClass(melee)', B.basePositionClass(chess[meleeId]));
put('basePositionClass(token)', tokenOnly ? B.basePositionClass(tokens[tokenOnly]) : null);
put('placeClass(nullPs)', B.placeClass(null, chess[meleeId]));
// 补位：fieldRecord 返回一条 ALL 的记录
put('placeClass(standIn)', B.placeClass({ fieldRecord: () => ({ position: 'ALL' }) }, chess[meleeId]));
put('placeClass(throws)', B.placeClass({ fieldRecord: () => { throw new Error('x'); } }, chess[rangedId]));

// ---- 合法格 / 范围 / 排序 ---------------------------------------------------------------------------------------------
const stageId = stageIds[0];
const dmap = B.buildDeployMap(stages[stageId]);
put('legalTiles(melee)', B.legalTiles(dmap, 'melee'));
put('legalTiles(ranged)', B.legalTiles(dmap, 'ranged'));
put('legalTiles(all)', B.legalTiles(dmap, 'all'));
put('legalTiles(high)', B.legalTiles(dmap, 'high'));
const firstMelee = B.legalTiles(dmap, 'melee')[0];
const firstRanged = B.legalTiles(dmap, 'ranged')[0];
put('canPlace(melee@melee)', B.canPlace(dmap, 'melee', firstMelee[0], firstMelee[1]));
put('canPlace(melee@ranged)', B.canPlace(dmap, 'melee', firstRanged[0], firstRanged[1]));
put('canPlace(ranged@melee)', B.canPlace(dmap, 'ranged', firstMelee[0], firstMelee[1]));
put('canPlace(high@ranged)', B.canPlace(dmap, 'high', firstRanged[0], firstRanged[1]));
put('canPlace(out)', B.canPlace(dmap, 'all', 0, 0));

const grid = [[0, 0], [0, 1], [1, 0], [-1, 0], ['1', '2']];
for (const dir of ['UP', 'RIGHT', 'DOWN', 'LEFT']) {
  put(`ownerRangeKeys(${dir})`, [...B.ownerRangeKeys(grid, 10, 5, dir)].sort());
}
put('ownerRangeKeys(null)', [...B.ownerRangeKeys(null, 10, 5, 'RIGHT')]);

const board = new Map([
  ['10,4', { id: 'a' }], ['12,2', { id: 'b' }], ['9,10', { id: 'c' }], ['10,4b', { id: 'd' }],
]);
put('boardOrder', B.boardOrder(board).map((e) => ({ r: e.r, c: e.c, id: e.piece.id })));

const tiles = [{ key: '10,4' }, { key: '9,2', dir: 'UP' }, { key: '11,7' }, { key: '0,0' }];
put('mergeTile(none)', B.mergeTile(tiles));
put('mergeTile(some)', B.mergeTile(tiles, (r, c) => c === 7));
put('mergeTile(out)', B.mergeTile([{ key: '0,0' }]));
put('mergeTile(empty)', B.mergeTile([]));

put('freeSlot', B.freeSlot([null, 1, null]));
put('freeSlot(full)', B.freeSlot([1, 2]));
put('countFree', B.countFree([null, 1, null]));

writeFileSync(OUT, JSON.stringify({ items: Object.keys(got).sort().map((name) => ({ name, want: got[name] })) }, null, 1));
console.log('wrote', OUT, Object.keys(got).length, 'items');
