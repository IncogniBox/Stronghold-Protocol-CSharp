// tools/dump-matchviewprep.mjs
//
// server/match/match/views.js 的备战侦察助手：_diyInfo / prepMapChars / _onBossHalf / _prepBoardUnits /
// bossMateView / prepFieldMeta。
// 0.4：大战场（shared/layout.js、普通带左右两半）退场；首领场地恒 GEO.BOSS_RECT，落位只走 bossFieldPlacement。
// 用法：node tools/dump-matchviewprep.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchviewprep.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const V = await import('../reference/app/server/match/match/views.js');
const I = await import('../reference/app/server/match/match/infra.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));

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
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const data = {
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  tokens: read('tokens.json'), chess: read('chess.json'),
};
const gd = new GameData(data, 'mode_multi_hard');

const items = [];
const probes = { diy: [], mapChars: [], place: [], board: [], mate: [], fieldMeta: [] };

// ---- _diyInfo ----------------------------------------------------------------------------------------------------
const diyCases = [
  { kind: 'chess', pieceId: 'c1', pick: { charId: 'char_x', skillIndex: 2, uniEquipId: 'uniequip_y' } },
  { kind: 'chess', pieceId: 'c1', pick: null },
  { kind: 'token', pieceId: 'c1', pick: { charId: 'char_x', skillIndex: 1, uniEquipId: null } },
  { kind: 'chess', pieceId: 'c2', pick: { charId: 'char_z', skillIndex: 0 } },
];
diyCases.forEach((c, i) => {
  const ps = c.pick ? { diyPickOf: (id) => (id === c.pieceId ? c.pick : null) } : {};
  const m = Object.assign(Object.create(V.MatchViews.prototype), {});
  items.push({ name: 'diy.' + i, want: canon(m._diyInfo(ps, { kind: c.kind, id: c.pieceId })) });
  probes.diy.push({ kind: c.kind, pieceId: c.pieceId, pick: c.pick });
});

// ---- prepMapChars（外勤医疗 + 模拟宝藏）--------------------------------------------------------------------------
const chest = (over) => Object.assign({ enemyId: 'enemy_9038_achest', id: 1, row: 10, col: 3 }, over);
const mapCharCases = [
  { phase: 'PREP', seat: 0, medic: true, mapChars: [] },
  { phase: 'PREP', seat: 1, medic: true, mapChars: [{ key: 'char_605_cmedic', pos: [10, 4] }] },
  { phase: 'PREP', seat: 3, medic: true, mapChars: [{ key: 'char_605_cmedic', pos: [9, 0], dir: 'LEFT' }] },
  { phase: 'PREP', seat: 0, medic: true, mapChars: [{ key: 'char_605_cmedic', pos: [8, 4] }] },
  { phase: 'PREP', seat: 0, medic: true, mapChars: [{ key: 'char_605_cmedic', pos: [10, 11] }] },
  { phase: 'PREP', seat: 0, medic: true, mapChars: [{ key: 'char_605_cmedic', pos: [10, 4], alias: 'x_multi_only' }] },
  { phase: 'PREP', seat: 0, medic: false, mapChars: [{ key: 'char_605_cmedic', pos: [10, 4] }] },
  { phase: 'COMBAT', seat: 0, medic: true, mapChars: [{ key: 'char_605_cmedic', pos: [10, 4] }] },
  { phase: 'PREP', seat: 0, medic: true, alive: false, mapChars: [{ key: 'char_605_cmedic', pos: [10, 4] }] },
  { phase: 'PREP', seat: 0, medic: true, mapChars: [{ key: 'other', pos: [10, 4] }] },
  { phase: 'PREP', seat: 2, medic: true, mapChars: [{ key: 'char_605_cmedic', pos: [12, 10], dir: 'RIGHT' }] },
  // 模拟宝藏：persistent / 本回合 / 上一回合（跳过）/ 不是宝藏（跳过）/ 格子不是整数（跳过）
  { phase: 'PREP', seat: 0, medic: false, round: 5, marks: [chest({ persistent: true, round: 1 })] },
  { phase: 'PREP', seat: 0, medic: false, round: 5, marks: [chest({ round: 5 })] },
  { phase: 'PREP', seat: 0, medic: false, round: 5, marks: [chest({ round: 4 })] },
  { phase: 'PREP', seat: 0, medic: false, round: 5, marks: [chest({ round: 5, enemyId: 'enemy_other' })] },
  { phase: 'PREP', seat: 0, medic: false, round: 5, marks: [chest({ round: 5, row: 10.5 })] },
  { phase: 'PREP', seat: 0, medic: true, round: 5, mapChars: [{ key: 'char_605_cmedic', pos: [10, 4] }], marks: [chest({ persistent: true })] },
];
mapCharCases.forEach((c, i) => {
  const m = Object.assign(Object.create(V.MatchViews.prototype), {
    phase: c.phase, stage: { mapChars: c.mapChars || [] }, gd, round: c.round === undefined ? 0 : c.round,
    teamMedicGranted() { return !!c.medic; },
  });
  const ps = { playerId: 'p0', seat: c.seat, alive: c.alive !== false, commandMarks: c.marks || [] };
  items.push({ name: 'mapChars.' + i, want: canon(m.prepMapChars(ps)) });
  probes.mapChars.push({
    phase: c.phase, seat: c.seat, medic: !!c.medic, alive: c.alive !== false,
    mapChars: c.mapChars || [], marks: c.marks || [], round: c.round === undefined ? 0 : c.round,
  });
});

// ---- _onBossHalf -------------------------------------------------------------------------------------------------
const UNITS = [
  { id: 1, uid: 1, kind: 'op', side: 'ally', ownerId: 'p0', defId: 'c1', area: 'board', name: 'A', tier: 1, golden: false, spine: 'c1', avatar: 'c1', x: 3, y: 2, dir: 'RIGHT', facing: 1, maxHp: 100 },
  { id: 2, uid: 2, kind: 'op', side: 'ally', ownerId: 'p0', defId: 'c2', area: 'hand', name: 'B', tier: 1, golden: false, spine: 'c2', avatar: 'c2', x: 4, y: 2, maxHp: 90 },
  { id: 3, uid: 3, kind: 'op', side: 'ally', ownerId: 'p0', defId: 'c3', area: 'board', name: 'C', tier: 1, golden: false, spine: 'c3', avatar: 'c3', x: 6, y: 4, dir: 'UP', facing: 1, maxHp: 80 },
];
const placeCases = [
  { side: 'L', unit: 0 },
  { side: 'R', unit: 0 },
  { side: 'R', unit: 2 },
  { side: 'L', unit: 1 },
  { side: 'L', unit: 2 },
];
placeCases.forEach((c, i) => {
  const m = Object.assign(Object.create(V.MatchViews.prototype), {});
  items.push({ name: 'place.' + i + '.boss', want: canon(m._onBossHalf(UNITS[c.unit], c.side)) });
  probes.place.push({ ...c, unit: UNITS[c.unit] });
});

// ---- _prepBoardUnits ---------------------------------------------------------------------------------------------
// 技能的默认编号：先看 skills[] 的 isDefault，再退回 skill.index（与 ProtocolLoadout.Options 同一条）。
const defSkill = (rec) => {
  const flagged = (rec.skills || []).find((s) => s.isDefault && Number.isInteger(s.index));
  if (flagged) return flagged.index;
  return rec.skill && Number.isInteger(rec.skill.index) ? rec.skill.index : null;
};
const boardCases = [
  { board: [] },
  {
    board: [{
      key: '5,2',
      piece: { uid: 7, kind: 'chess', id: 'chess_char_1_01_a', dir: 'LEFT', items: [{ id: 'item_x' }] },
    }],
  },
  {
    board: [{ key: '7,3', piece: { uid: 8, kind: 'chess', id: 'chess_char_1_01_a' } }],
  },
  {
    board: [{ key: '6,4', piece: { uid: 9, kind: 'token', id: 'char_605_cmedic', dir: 'RIGHT' } }],
  },
  {
    board: [{ key: '4,1', piece: { uid: 11, kind: 'chess', id: 'chess_nope' } }],
  },
  {
    board: [
      { key: '5,2', piece: { uid: 1, kind: 'chess', id: 'chess_char_1_01_a' } },
      { key: '7,3', piece: { uid: 2, kind: 'chess', id: 'chess_char_1_01_a' } },
      { key: '5,1', piece: { uid: 3, kind: 'chess', id: 'chess_char_1_01_a' } },
    ],
  },
  {
    board: [{ key: '5,2', piece: { uid: 4, kind: 'chess', id: 'chess_char_1_01_a' } }],
    pick: { chess_char_1_01_a: { charId: 'char_498_inside', skillIndex: 0, uniEquipId: 'uniequip_002_inside' } },
    skins: { char_498_inside: 'skin_inside_1' },
  },
  {
    board: [{ key: '6,3', piece: { uid: 5, kind: 'chess', id: 'chess_char_1_01_a' } }],
    skins: { char_498_inside: 'skin_inside_2' },
  },
];
boardCases.forEach((c, i) => {
  const m = Object.assign(Object.create(V.MatchViews.prototype), {
    phase: 'PREP', stage: { mapChars: [] }, gd, round: 0, teamMedicGranted() { return false; },
  });
  const ps = {
    playerId: 'p0', seat: 0, alive: true, gd, counters: {},
    board: new Map((c.board || []).map((b) => [b.key, b.piece])),
    diyPickOf: (id) => (c.pick && c.pick[id]) || null,
    fieldRecord: (rec) => rec,
    loadoutFor: (rec) => (rec ? { skillIndex: defSkill(rec), moduleId: null, potential: 6, cultivate: 3 } : null),
    skinFor: (rec, charId) => {
      const key = charId || (rec && rec.charId);
      return key && c.skins && c.skins[key] ? c.skins[key] : null;
    },
    tokenSkin: () => null,
  };
  items.push({ name: 'board.' + i, want: canon(m._prepBoardUnits(ps)) });
  probes.board.push({ board: c.board || [], pick: c.pick || null, skins: c.skins || null });
});

// ---- _bossMateOf / bossMateView ----------------------------------------------------------------------------------
const mkState = (spec) => ({
  playerId: spec.playerId, seat: spec.seat || 0, alive: spec.alive !== false, gd, counters: {},
  board: new Map((spec.board || []).map((b) => [b.key, b.piece])),
  hand: [], commandMarks: [], bounties: [],
  diyPickOf: () => null,
  fieldRecord: (rec) => rec,
  loadoutFor: (rec) => (rec ? { skillIndex: defSkill(rec), moduleId: null, potential: 6, cultivate: 3 } : null),
  skinFor: (rec, charId) => {
    const key = charId || (rec && rec.charId);
    return key && spec.skins && spec.skins[key] ? spec.skins[key] : null;
  },
  tokenSkin: () => null,
});
const chessPiece = (uid, key, dir) => ({
  key, piece: dir ? { uid, kind: 'chess', id: 'chess_char_1_01_a', dir } : { uid, kind: 'chess', id: 'chess_char_1_01_a' },
});
const mateCases = [
  {
    fields: 0,
    bossWaves: [{ players: ['p0', 'p1'] }],
    players: [
      { playerId: 'p0', seat: 0, board: [chessPiece(1, '5,2', 'LEFT')] },
      { playerId: 'p1', seat: 1, board: [chessPiece(2, '6,3'), chessPiece(3, '4,2', 'RIGHT')] },
    ],
    target: 'p0',
  },
  {
    fields: 0,
    bossWaves: [{ players: ['p0', 'p1'] }],
    players: [
      { playerId: 'p0', seat: 0, board: [chessPiece(1, '5,2', 'LEFT')] },
      { playerId: 'p1', seat: 1, board: [chessPiece(2, '6,3')] },
    ],
    target: 'p1',
  },
  {
    fields: 1,
    bossWaves: [{ players: ['p0', 'p1'] }],
    players: [{ playerId: 'p0', seat: 0 }, { playerId: 'p1', seat: 1 }], target: 'p0',
  },
  {
    fields: 0,
    bossWaves: [{ players: ['p0'] }],
    players: [{ playerId: 'p0', seat: 0 }], target: 'p0',
  },
  {
    fields: 0,
    bossWaves: [{ players: ['p0', 'p1'] }],
    players: [{ playerId: 'p0', seat: 0, alive: false }, { playerId: 'p1', seat: 1 }], target: 'p0',
  },
];
mateCases.forEach((c, i) => {
  const players = new Map((c.players || []).map((p) => [p.playerId, mkState(p)]));
  const m = Object.assign(Object.create(V.MatchViews.prototype), {
    phase: 'PREP', gd, stage: { mapChars: [] }, round: 0, isSolo: false, teamMedicGranted() { return false; },
    bossWaves: c.bossWaves ? c.bossWaves.map((g) => ({ wave: { spawns: [] }, players: g.players })) : null,
    fields: Array.from({ length: c.fields || 0 }, (_, k) => ({ fieldId: 'f' + k, players: [], live: true })),
    players,
    order: [...players.values()],
    alivePlayers() { return this.order.filter((p) => p.alive); },
  });
  const P = I.MatchInfra.prototype;
  m.bossGroupOf = (ps) => P.bossGroupOf.call(m, ps);
  const ps = players.get(c.target);
  items.push({ name: 'mate.' + i, want: canon(m.bossMateView(ps)) });
  probes.mate.push({ ...c });
});

// ---- prepFieldMeta -----------------------------------------------------------------------------------------------
const mkMetaState = (spec) => ({
  playerId: spec.playerId, seat: spec.seat || 0, alive: spec.alive !== false, gd, counters: {},
  board: new Map((spec.board || []).map((b) => [b.key, b.piece])),
  hand: spec.hand || [], temp: spec.temp || [], commandMarks: [], bounties: [],
  bandId: null, effects: [],
  diyPickOf: () => null,
  fieldsStandIn: () => false,
  fieldRecord: (rec) => rec,
  loadoutFor: (rec) => (rec ? { skillIndex: defSkill(rec), moduleId: null, potential: 6, cultivate: 3 } : null),
  skinFor: () => null,
  tokenSkin: () => null,
  effectsView: () => [],
});
const handPiece = (uid) => ({ uid, kind: 'chess', id: 'chess_char_1_01_a' });
const fieldMetaCases = [
  {
    fields: 0, bossWaves: null,
    players: [{
      playerId: 'p0', seat: 0,
      board: [chessPiece(1, '5,2', 'LEFT')],
      hand: [handPiece(2), null, handPiece(3)],
      temp: [null, handPiece(4)],
    }],
    target: 'p0',
  },
  {
    fields: 0, bossWaves: null,
    players: [
      { playerId: 'p0', seat: 0, hand: [handPiece(5)] },
      { playerId: 'p1', seat: 1, hand: [handPiece(6)] },
    ],
    target: 'p1',
  },
  {
    fields: 0,
    bossWaves: [{ players: ['p0', 'p1'] }],
    players: [
      { playerId: 'p0', seat: 0, board: [chessPiece(7, '5,2', 'RIGHT')] },
      { playerId: 'p1', seat: 1, board: [chessPiece(8, '6,3', 'LEFT')], hand: [handPiece(9)] },
    ],
    target: 'p0',
  },
  {
    fields: 0,
    bossWaves: [{ players: ['p0', 'p1'] }, { players: ['p2', 'p3'] }],
    players: [
      { playerId: 'p0', seat: 0 }, { playerId: 'p1', seat: 1 },
      { playerId: 'p2', seat: 2, board: [chessPiece(10, '5,3')] },
      { playerId: 'p3', seat: 3, board: [chessPiece(11, '7,4', 'LEFT')] },
    ],
    target: 'p2',
  },
  {
    fields: 1,
    bossWaves: [{ players: ['p0', 'p1'] }],
    players: [{ playerId: 'p0', seat: 0, board: [chessPiece(12, '5,2')] }, { playerId: 'p1', seat: 1 }],
    target: 'p0',
  },
];
fieldMetaCases.forEach((c, i) => {
  const players = new Map((c.players || []).map((p) => [p.playerId, mkMetaState(p)]));
  const m = Object.assign(Object.create(V.MatchViews.prototype), {
    phase: 'PREP', gd, stage: { mapChars: [] }, round: 5, isSolo: false, teamMedicGranted() { return false; },
    stageId: 'stage_fixture',
    wave: { spawns: [] },
    bossWaves: c.bossWaves ? c.bossWaves.map((g) => ({ wave: { spawns: [] }, players: g.players })) : null,
    fields: Array.from({ length: c.fields || 0 }, (_, k) => ({ fieldId: 'f' + k, players: [], live: true })),
    players, order: [...players.values()],
    alivePlayers() { return this.order.filter((p) => p.alive); },
    reportError(label, e) { throw e; },
  });
  const P = I.MatchInfra.prototype;
  m.bossGroupOf = (ps) => P.bossGroupOf.call(m, ps);
  const ps = players.get(c.target);
  items.push({ name: 'fieldMeta.' + i, want: canon(m.prepFieldMeta(ps)) });
  probes.fieldMeta.push({ ...c, round: 5 });
});

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchviewprep: ' + items.length + ' items -> ' + OUT);
