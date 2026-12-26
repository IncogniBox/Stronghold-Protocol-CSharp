// server/sim/battle/queries.js 的对拍基线。
// 用法：node tools/dump-queries.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import { Unit } from '../reference/app/server/sim/units.js';
import { BattleQueries } from '../reference/app/server/sim/battle/queries.js';
import { BattleStatus } from '../reference/app/server/sim/battle/status.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/queries.dump.json');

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

const N = 19 * 60;

const mkB = () => {
  const b = Object.create(BattleQueries.prototype, Object.getOwnPropertyDescriptors(BattleStatus.prototype));
  Object.assign(b, {
    units: [], enemies: [], allyUnits: [], _occ: [], _allyTargets: new Set(),
    players: [], _perPlayer: {}, _idSeq: 0, _packScope: null, _hooks: {}, _evq: [],
    _ev(t) { this._evq.push(t); },
    _safe(fn) { try { return fn(); } catch { return null; } },
    emit(name, ctx) { return ctx; },
    grid: { tile: (r, c) => ({ glyph: '.', key: 'tile_floor', height: 'LOW', build: 'ALL', pass: 'ALL', terrain: 'normal', special: null }) },
    _eb: Array.from({ length: N }, () => []), _et: Array.from({ length: N }, () => []), _ebUsed: [], _etUsed: [],
  });
  return b;
};

const mkUnit = (b, spec = {}) => {
  const u = new Unit({
    id: ++b._idSeq, side: spec.side ?? 'ally', kind: spec.kind ?? 'op',
    def: { immune: new Set(spec.immune ?? []), stats: {} }, defId: 'd' + b._idSeq, name: spec.name ?? 'u',
    x: spec.x ?? 5, y: spec.y ?? 5, tileR: spec.tileR ?? 5, tileC: spec.tileC ?? 5, dir: spec.dir ?? 'RIGHT',
    base: {
      maxHp: spec.maxHp ?? 100, atk: 10, def: 0, res: 0, aspd: 100, bat: 1, blockCnt: 1, moveSpeed: 1,
      spRecovery: 1, tauntLevel: 0, massLevel: 0, hpRecoveryPerSec: 0, cost: 0, respawnTime: 0,
    },
    motion: spec.motion ?? 'WALK',
  });
  u.alive = spec.alive !== false;
  u.deployed = spec.deployed !== false;
  u.hidden = spec.hidden === true;
  u.hp = spec.hp ?? u.s.maxHp;
  u.ownerId = spec.ownerId ?? null;
  u.deploySeq = spec.deploySeq ?? u.id;
  u.profile = { dmgType: 'phys', canHitFly: false, rangeTiles: !!spec.rangeTiles, noHeal: !!spec.profileNoHeal };
  if (typeof spec.healThrough === 'function') u.profile.healThrough = spec.healThrough;
  if (spec.hitArea) u.hitArea = spec.hitArea;
  if (spec.rangeGrid) u.rangeGrid = spec.rangeGrid;
  if (spec.extraRangeKeys) u.extraRangeKeys = spec.extraRangeKeys;
  if (spec.skill) u.skill = { active: spec.skill.active !== false, spec: { targeting: spec.skill.targeting }, _trigKeys: null };
  if (spec.elem) u.elem = { burn: 0, neural: 0, necrosis: 0, apoptosis: 0, erosion: 0, ...spec.elem };
  if (spec.flags) b.addBuff(u, { key: 'unitflags', flags: spec.flags, persist: true, allowDead: true });
  b.units.push(u);
  if (u.side === 'enemy') b.enemies.push(u); else b.allyUnits.push(u);
  return u;
};

const usnap = (u) => ({
  id: u.id, side: u.side, kind: u.kind, hp: u.hp, alive: u.alive, deployed: u.deployed, hidden: !!u.hidden,
  flags: u.s.flags, ebMulti: !!u._ebMulti,
  rangeKeys: u.rangeKeys ?? null, baseRangeKeys: u.baseRangeKeys ?? null,
  liveRangeGrid: u.liveRangeGrid ?? null,
  rangeExtend: u._rangeExtend ?? null, baseExtend: u._baseExtend ?? null,
  rangeChanged: u._rangeExtend !== undefined ? (u._rangeExtend !== u.s.rangeExtend || u._baseExtend !== u.s.baseRangeExtend) : false,
});

const bucketSnap = (b) => {
  const pick = (map, used) => {
    const out = {};
    for (const k of used.slice().sort((x, y) => x - y)) out[k] = map[k].map((e) => e.id);
    return out;
  };
  return { eb: pick(b._eb, b._ebUsed), et: pick(b._et, b._etUsed) };
};

const checks = [];
const addCase = (name, specs, ops) => {
  const b = mkB();
  specs.forEach((s) => mkUnit(b, s));
  const outs = [];
  for (const op of ops) {
    let res = null;
    switch (op.op) {
      case 'index': b._buildEnemyIndex(); res = bucketSnap(b); break;
      case 'enemiesInKeys':
        res = b.enemiesInKeys(op.keys, op.attacker != null ? b.units[op.attacker] : null, op.profile ?? null).map((e) => e.id);
        break;
      case 'enemiesOnTiles':
        res = b.enemiesOnTiles(op.keys, op.attacker != null ? b.units[op.attacker] : null, op.profile ?? null).map((e) => e.id);
        break;
      case 'anyEnemy': res = b.anyEnemyInKeys(op.keys, op.unit != null ? b.units[op.unit] : null); break;
      case 'allyTargetsInKeys': res = b.allyTargetsInKeys(op.keys, b.units[op.attacker]).map((a) => a.id); break;
      case 'allyTargetsInRadius': res = b.allyTargetsInRadius(op.x, op.y, op.r, b.units[op.attacker]).map((a) => a.id); break;
      case 'setAllyTarget': res = b.setAllyTarget(b.units[op.u], op.on !== false); break;
      case 'isAllyTarget': res = b.isAllyTarget(b.units[op.u]); break;
      case 'injured': res = b.injuredAlliesInKeys(op.keys, op.healer != null ? b.units[op.healer] : null, !!op.includeElement).map((a) => a.id); break;
      case 'lowest': res = (b.lowestHpAllyInRange(b.units[op.u]) ?? { id: null }).id; break;
      case 'unitsInGrid': res = b.unitsInGrid(b.units[op.u], op.grid ?? null, { side: op.side ?? null, extend: op.extend ?? 0 }).map((x) => x.id); break;
      case 'alliesInGrid': res = b.alliesInGrid(b.units[op.u]).map((x) => x.id); break;
      case 'enemiesInRadius': res = b.enemiesInRadius(op.x, op.y, op.r, !!op.centre).map((e) => e.id); break;
      case 'foesInRadius': res = b.foesInRadius(op.x, op.y, op.r, !!op.centre).map((e) => e.id); break;
      case 'foesCollider': res = b.foesInColliderRadius(op.x, op.y, op.r).map((e) => e.id); break;
      case 'alliesInRadius': res = b.alliesInRadius(op.x, op.y, op.r, op.ownerId ?? null, { includeDevices: !!op.includeDevices }).map((a) => a.id); break;
      case 'allies': res = b.allies(op.ownerId ?? null).map((a) => a.id); break;
      case 'alliesFor': res = b.alliesFor(b.units[op.u], op.ownerId ?? null).map((a) => a.id); break;
      case 'aliveEnemies': res = b.aliveEnemies().map((e) => e.id); break;
      case 'unitAt': { const u = b.unitAt(op.r, op.c); res = u ? u.id : null; break; }
      case 'unitById': { const u = b.unitById(op.id); res = u ? u.id : null; break; }
      case 'tileInfo': res = b.tileInfo(op.r, op.c); break;
      case 'getPlayer': { const p = b.getPlayer(op.playerId); res = p ? p.playerId : null; break; }
      case 'pp': {
        const p = b._pp(op.playerId);
        res = p ? { playerId: op.playerId, killed: p.killed, total: p.total, coins: p.coins } : null;
        break;
      }
      case 'range': b._refreshRange(b.units[op.u]); res = null; break;
      case 'refreshRange': res = b.refreshRange(b.units[op.u]); break;
      case 'setExtraRange': res = b.setExtraRange(b.units[op.u], op.keys ?? null); break;
      default: throw new Error('op ' + op.op);
    }
    outs.push({ op: op.op, res: res === undefined ? null : res });
  }
  checks.push({ name, specs, ops, out: canon({ ops: outs, units: b.units.map(usnap) }) });
};

// 玩家数据
const players = [{ playerId: 'p1' }, { playerId: 'p2' }];

// ---- 索引 / 按格查询 ----
addCase('index.mixed', [
  { side: 'enemy', x: 5, y: 5, tileR: 5, tileC: 5 },
  { side: 'enemy', x: 5.45, y: 6, tileR: 6, tileC: 5 },
  { side: 'enemy', x: 7, y: 7, tileR: 7, tileC: 7, hidden: true },
  { side: 'enemy', x: 8, y: 8, tileR: 8, tileC: 8, alive: false },
  { side: 'enemy', x: 10, y: 10, tileR: 10, tileC: 10, hitArea: { w: 2, h: 1, dx: 0, dy: 0 } },
  { side: 'ally', x: 5, y: 5, tileR: 5, tileC: 5 },
], [
  { op: 'index' },
  { op: 'enemiesInKeys', keys: [5 * 21 + 5, 6 * 21 + 5, 10 * 21 + 10] },
  { op: 'enemiesOnTiles', keys: [5 * 21 + 5, 10 * 21 + 10] },
  { op: 'anyEnemy', keys: [7 * 21 + 7] },
  { op: 'aliveEnemies' },
]);

// ---- 己方目标 ----
addCase('allyTargets', [
  { side: 'ally', x: 5, y: 5, tileR: 5, tileC: 5 },
  { side: 'ally', x: 5, y: 6, tileR: 6, tileC: 5, kind: 'token' },
  { side: 'ally', x: 20, y: 5, tileR: 5, tileC: 20, kind: 'token' },
], [
  { op: 'setAllyTarget', u: 1 },
  { op: 'setAllyTarget', u: 2 },
  { op: 'isAllyTarget', u: 1 },
  { op: 'isAllyTarget', u: 0 },
  { op: 'allyTargetsInKeys', keys: [5 * 21 + 5, 6 * 21 + 5], attacker: 0 },
  { op: 'allyTargetsInRadius', x: 5, y: 6, r: 1, attacker: 0 },
  { op: 'setAllyTarget', u: 1, on: false },
  { op: 'allyTargetsInKeys', keys: [6 * 21 + 5], attacker: 0 },
]);

// ---- 治疗 / 光环 ----
addCase('injured', [
  { side: 'ally', x: 5, y: 5, tileR: 5, tileC: 5, hp: 50, deploySeq: 1 },
  { side: 'ally', x: 5, y: 6, tileR: 6, tileC: 5, hp: 80, deploySeq: 2 },
  { side: 'ally', x: 5, y: 7, tileR: 7, tileC: 5, hp: 100, deploySeq: 3, elem: { burn: 10 } },
  { side: 'ally', x: 5, y: 8, tileR: 8, tileC: 5, hp: 20, deploySeq: 4, flags: { noHeal: true } },
  { side: 'ally', x: 5, y: 9, tileR: 9, tileC: 5, hp: 30, deploySeq: 5, kind: 'device' },
  { side: 'ally', x: 5, y: 10, tileR: 10, tileC: 5, hp: 10, deploySeq: 6, flags: { isolated: true } },
  { side: 'ally', x: 5, y: 11, tileR: 11, tileC: 5, hp: 10, deploySeq: 7 },
], [
  {
    op: 'injured',
    keys: [5 * 21 + 5, 6 * 21 + 5, 7 * 21 + 5, 8 * 21 + 5, 9 * 21 + 5, 10 * 21 + 5],
    healer: 6,
    includeElement: true,
  },
  { op: 'lowest', u: 6 },
  { op: 'alliesInGrid', u: 6 },
  { op: 'alliesFor', u: 0 },
  { op: 'allies' },
]);

// ---- 半径 ----
addCase('radius', [
  { side: 'enemy', x: 5, y: 5, tileR: 5, tileC: 5 },
  { side: 'enemy', x: 5.4, y: 5, tileR: 5, tileC: 5 },
  { side: 'enemy', x: 6, y: 5, tileR: 5, tileC: 6, flags: { stealth: true } },
  { side: 'enemy', x: 7, y: 5, tileR: 5, tileC: 7, flags: { untargetable: true } },
  { side: 'enemy', x: 8, y: 5, tileR: 5, tileC: 8, hitArea: { w: 2, h: 1, dx: 0, dy: 0 } },
  { side: 'ally', x: 5, y: 5, tileR: 5, tileC: 5 },
  { side: 'ally', x: 5.5, y: 5, tileR: 5, tileC: 5, kind: 'device' },
], [
  { op: 'enemiesInRadius', x: 5, y: 5, r: 1 },
  { op: 'enemiesInRadius', x: 5, y: 5, r: 1, centre: true },
  { op: 'foesInRadius', x: 5, y: 5, r: 3 },
  { op: 'foesCollider', x: 5, y: 5, r: 1 },
  { op: 'alliesInRadius', x: 5, y: 5, r: 1 },
  { op: 'alliesInRadius', x: 5, y: 5, r: 1, includeDevices: true },
]);

// ---- unitsInGrid ----
addCase('unitsInGrid', [
  { side: 'ally', x: 5, y: 5, tileR: 5, tileC: 5, dir: 'RIGHT' },
  { side: 'enemy', x: 6, y: 5, tileR: 5, tileC: 6 },
  { side: 'enemy', x: 5, y: 8, tileR: 8, tileC: 5 },
], [
  { op: 'unitsInGrid', u: 0, grid: [[0, 1], [0, 2], [1, 1]] },
  { op: 'unitsInGrid', u: 0, grid: [[0, 1]], side: 'enemy', extend: 2 },
  { op: 'unitsInGrid', u: 0, grid: [[0, -1]], side: 'enemy' },
]);

// ---- 范围 ----
addCase('range.noSkill', [
  { side: 'ally', x: 5, y: 5, tileR: 5, tileC: 5, rangeGrid: [[0, 0], [0, 1]], dir: 'RIGHT' },
  { side: 'ally', x: 5, y: 5, tileR: 5, tileC: 5, rangeGrid: [[0, 0], [0, 1]], dir: 'UP', kind: 'op' },
  { side: 'ally', x: 5, y: 5, tileR: 5, tileC: 5, rangeGrid: [[0, 0]], dir: 'RIGHT', kind: 'device' },
], [
  { op: 'range', u: 0 },
  { op: 'range', u: 1 },
  { op: 'range', u: 2 },
  { op: 'setExtraRange', u: 0, keys: [5 * 21 + 9, 6 * 21 + 9, -1, 5 * 21 + 9] },
  { op: 'range', u: 0 },
  { op: 'refreshRange', u: 0 },
  { op: 'setExtraRange', u: 0, keys: null },
  { op: 'range', u: 0 },
]);
addCase('range.skill', [
  {
    side: 'ally', x: 5, y: 5, tileR: 5, tileC: 5, rangeGrid: [[0, 0], [0, 1]], dir: 'RIGHT',
    skill: { active: true, targeting: { rangeGrid: [[0, 0], [0, 1], [0, 2]], rangeExtend: 1 } },
  },
  {
    side: 'ally', x: 5, y: 5, tileR: 5, tileC: 5, rangeGrid: [[0, 0]], dir: 'RIGHT',
    skill: { active: true, targeting: { rangeGrid: [[0, 0], [1, 0]], noRangeExtend: true } },
  },
  {
    side: 'ally', x: 5, y: 5, tileR: 5, tileC: 5, rangeGrid: [[0, 0], [0, 1]], dir: 'RIGHT',
    skill: { active: true, targeting: { rangeGrid: [[0, 0]], showOwnRange: true } },
  },
  {
    side: 'ally', x: 5, y: 5, tileR: 5, tileC: 5, rangeGrid: [[0, 0], [0, 1]], dir: 'RIGHT',
    skill: { active: false, targeting: { rangeGrid: [[0, 0], [0, 3]] } },
  },
], [
  { op: 'range', u: 0 },
  { op: 'range', u: 1 },
  { op: 'range', u: 2 },
  { op: 'range', u: 3 },
]);

// ---- 棋手 / 格 / 单位 ----
{
  const b = mkB();
  b.players = players.map((p) => ({ ...p }));
  b._perPlayer = { p1: { killed: 2, total: 5, coins: 3, leaked: [], perfect: true, killedInTotal: 1, leakedInTotal: 0, layerGains: {}, damageDealt: 0, bossDamage: 0, healingDone: 0, deaths: 0, unitsEnd: [], unitStats: [] } };
  mkUnit(b, { side: 'ally', x: 5, y: 5, tileR: 5, tileC: 5 });
  const ops = [
    { op: 'getPlayer', playerId: 'p1' },
    { op: 'getPlayer', playerId: 'nope' },
    { op: 'pp', playerId: 'p1' },
    { op: 'pp', playerId: null },
    { op: 'unitById', id: 1 },
    { op: 'unitById', id: 99 },
    { op: 'unitAt', r: 5, c: 5 },
    { op: 'unitAt', r: 0, c: 0 },
    { op: 'tileInfo', r: 5, c: 5 },
  ];
  b._occ[5 * 21 + 5] = b.units[0];
  const outs = [];
  for (const op of ops) {
    let res = null;
    if (op.op === 'getPlayer') { const p = b.getPlayer(op.playerId); res = p ? p.playerId : null; }
    if (op.op === 'pp') { const p = b._pp(op.playerId); res = p ? { playerId: op.playerId, killed: p.killed, total: p.total, coins: p.coins } : null; }
    if (op.op === 'unitById') { const u = b.unitById(op.id); res = u ? u.id : null; }
    if (op.op === 'unitAt') { const u = b.unitAt(op.r, op.c); res = u ? u.id : null; }
    if (op.op === 'tileInfo') res = b.tileInfo(op.r, op.c);
    outs.push({ op: op.op, res });
  }
  checks.push({ name: 'misc', specs: [{ side: 'ally', x: 5, y: 5, tileR: 5, tileC: 5 }], ops, out: canon({ ops: outs, units: b.units.map(usnap) }) });
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 0), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
