// server/sim/battle/deploy.js + tiles.js + economy.js + spawns.js 的对拍基线。
// 用法：node tools/dump-deploy.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import { Unit } from '../reference/app/server/sim/units.js';
import * as S from '../reference/app/server/sim/simdata.js';
import { BattleDeploy } from '../reference/app/server/sim/battle/deploy.js';
import { BattleTiles } from '../reference/app/server/sim/battle/tiles.js';
import { BattleEconomy } from '../reference/app/server/sim/battle/economy.js';
import { BattleSpawns } from '../reference/app/server/sim/battle/spawns.js';
import { BattleStatus } from '../reference/app/server/sim/battle/status.js';
import { BattleQueries } from '../reference/app/server/sim/battle/queries.js';
import { BattleEvents } from '../reference/app/server/sim/battle/events.js';
import { BattleBlocking } from '../reference/app/server/sim/battle/blocking.js';
import { BattleCombat } from '../reference/app/server/sim/battle/combat.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/deploy.dump.json');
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
  if (v instanceof Set) return '[' + [...v].map(canon).join(',') + ']';
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const mergeDesc = (...protos) => {
  const d = {};
  for (const p of protos) Object.assign(d, Object.getOwnPropertyDescriptors(p));
  delete d.constructor;
  return d;
};

const mkGrid = () => ({
  version: 1,
  inRect: (r, c) => r >= 0 && r <= 18 && c >= 0 && c <= 20,
  isLow: () => true,
  setObstacle() {},
  specialTiles: () => [],
  groundPassable: () => true,
  canStand: () => true,
  findPath: () => [],
});

const mkB = (extra = {}) => {
  const b = Object.create(BattleDeploy.prototype,
    mergeDesc(BattleTiles.prototype, BattleEconomy.prototype, BattleSpawns.prototype, BattleStatus.prototype,
      BattleQueries.prototype, BattleEvents.prototype, BattleBlocking.prototype, BattleCombat.prototype));
  Object.assign(b, {
    units: [], enemies: [], allyUnits: [], players: [], _perPlayer: {}, _occ: {},
    _allyTargets: new Set(), _eb: {}, _et: {}, _ebUsed: [], _etUsed: [],
    kind: 'normal', layout: { mirrorCol: 20 }, grid: mkGrid(), rect: { r0: 0, r1: 18, c0: 0, c1: 20 },
    flags: { dpInit: 10, dpMax: 99, startOpCooldown: 3, layerGainsEnabled: true },
    opts: {}, time: 10, _idSeq: 0, _deploySeq: 0, _spawnSeq: 0, _pending: [], routes: [],
    _elevated: new Set(), _enemiesDirty: false, _toRelease: [], _evq: [], _hooks: {}, _packScope: null,
    killed: 0, killedInTotal: 0, total: 0, leakedCount: 0, leakedInTotal: 0,
    sharedBoss: null, enemyOverrides: {}, data: new S.DataSource(tables, null), modeId: null, _startDeploying: false,
    _defRouteDone: true, _defRoute: null,
    _ev(t) { this._evq.push(t); },
    _safe(fn) { try { return fn(); } catch { return null; } },
    emit(name, ctx) { const hs = this._hooks[name]; if (hs) for (const h of hs) h(ctx); return ctx; },
    log() {},
    _errKeys: new Set(),
    fx() {},
    rng: () => 0.5,
    bossHitLimit: undefined,
    _skills: { onDamaged: (u) => { if (u.skill && u.skill.onDamaged) u.skill.onDamaged(); } },
  }, extra);
  for (const p of b.players) b._perPlayer[p.playerId] = p._per;
  return b;
};

const fakeSkill = (spec = {}) => ({
  active: false, kind: spec.kind ?? 'instant', noSkill: !!spec.noSkill, spCost: spec.spCost ?? 0,
  charges: spec.charges ?? 0, maxCharges: spec.maxCharges ?? 1, sp: spec.sp ?? 0,
  opReadyAt: -Infinity, isTimed: false,
  onDamaged() {},
  reset(cs) { this.active = false; this.sp = cs && Number.isFinite(cs.sp) ? cs.sp : 0; this.charges = this.spCost <= 0 ? this.maxCharges : 0; },
  setSpTotal(v) { this.sp = v; },
  end() { this.active = false; },
});

const mkUnit = (b, spec = {}) => {
  const u = new Unit({
    id: ++b._idSeq, side: spec.side ?? 'ally', kind: spec.kind ?? 'op',
    def: { immune: new Set(), stats: {}, respawnTime: spec.respawnTime ?? 20, cost: spec.cost ?? 10 },
    defId: 'd' + b._idSeq, name: 'u',
    x: spec.x ?? 5, y: spec.y ?? 5, tileR: spec.tileR ?? 5, tileC: spec.tileC ?? 5, dir: 'RIGHT',
    base: {
      maxHp: spec.maxHp ?? 100, atk: 10, def: 0, res: 0, aspd: 100, bat: 1, blockCnt: 1, moveSpeed: 1,
      spRecovery: 1, tauntLevel: 0, massLevel: 0, hpRecoveryPerSec: 0,
      cost: spec.cost ?? 10, respawnTime: spec.respawnTime ?? 20,
    },
    motion: 'WALK',
  });
  u.homeR = spec.homeR ?? u.tileR;
  u.homeC = spec.homeC ?? u.tileC;
  u.alive = spec.alive !== false;
  u.deployed = spec.deployed === true;
  u.removed = spec.removed === true;
  u.deploySeq = spec.deploySeq ?? 0;
  u.ownerId = spec.ownerId ?? null;
  u.uid = spec.uid ?? null;
  u.hp = spec.hp ?? u.s.maxHp;
  u.respawnAt = spec.respawnAt ?? Infinity;
  u.removeReason = spec.removeReason ?? null;
  u.rangeGrid = spec.rangeGrid ?? [[0, 0]];
  u.profile = { dmgType: 'phys' };
  u.counted = spec.counted === true;
  u.inTotal = spec.inTotal === true;
  if (spec.skill === false) u.skill = null;
  else u.skill = fakeSkill(spec.skill || {});
  if (spec.body) u.body = spec.body;
  if (spec.bounty) u.bounty = spec.bounty;
  b.units.push(u);
  if (u.side === 'enemy') b.enemies.push(u); else b.allyUnits.push(u);
  if (u.alive && u.deployed) b._occ[u.tileR * 21 + u.tileC] = u;
  return u;
};

const usnap = (u) => ({
  id: u.id, side: u.side, kind: u.kind, alive: u.alive, deployed: u.deployed, removed: u.removed,
  hidden: !!u.hidden, x: u.x, y: u.y, tileR: u.tileR, tileC: u.tileC, homeR: u.homeR, homeC: u.homeC,
  hp: u.hp, deploySeq: u.deploySeq, aggroSeq: u.aggroSeq, respawnAt: u.respawnAt,
  removeReason: u.removeReason ?? null, body: u.body ?? null, ground: !!u.ground,
  counted: !!u.counted, inTotal: !!u.inTotal, isBoss: !!u.isBoss, uniteRuntime: !!u.uniteRuntime,
  persistRedeployMul: u.persist.redeployMul, downState: u.side === 'ally' && !u.alive ? (() => { try { return u.deploySeq > 0 && !u.removed ? 0 : 0; } catch { return 0; } })() : null,
});

const snap = (b) => ({
  units: b.units.map(usnap),
  events: b._evq,
  occ: Object.entries(b._occ).filter(([, v]) => v).map(([k, v]) => [Number(k), v.id]),
  per: Object.fromEntries(Object.entries(b._perPlayer).map(([k, v]) => [k, {
    killed: v.killed, total: v.total, coins: v.coins, deaths: v.deaths, perfect: v.perfect,
    killedInTotal: v.killedInTotal, leakedInTotal: v.leakedInTotal, leaked: v.leaked,
    layerGains: v.layerGains, damageDealt: v.damageDealt, bossDamage: v.bossDamage, healingDone: v.healingDone,
  }])),
  totals: { killed: b.killed, killedInTotal: b.killedInTotal, total: b.total, leakedCount: b.leakedCount, leakedInTotal: b.leakedInTotal },
  release: b._toRelease.map((u) => u.id),
  dps: b.players.map((p) => [p.playerId, p.dp]),
});

const checks = [];
const PER_DEFAULTS = {
  killed: 0, total: 0, leaked: [], perfect: true, killedInTotal: 0, leakedInTotal: 0,
  layerGains: {}, coins: 0, damageDealt: 0, bossDamage: 0, healingDone: 0, deaths: 0,
};

const run = (name, spec, ops) => {
  const b = mkB();
  for (const p of spec.players || []) {
    b.players.push({
      playerId: p.playerId, dp: p.dp ?? 10, bonds: structuredClone(p.bonds ?? {}),
      // 深拷贝：_per / bonds 会被 ops 改写，而 spec 本身要留在 dump 里给 C# 复算
      _per: { ...structuredClone(PER_DEFAULTS), ...structuredClone(p.per ?? {}) },
    });
  }
  for (const p of b.players) b._perPlayer[p.playerId] = p._per;
  for (const us of spec.units || []) mkUnit(b, us);
  if (spec.routes) b.routes = spec.routes;
  const outs = [];
  for (const op of ops) {
    let res = null;
    switch (op.op) {
      case 'deploy': res = b._deploy(b.units[op.u], op.opts || {}); break;
      case 'kill': res = b.kill(b.units[op.u], op.killer != null ? b.units[op.killer] : null); break;
      case 'retreat': res = b.retreat(b.units[op.u], op.opts || {}); break;
      case 'redeploy': res = b.redeploy(b.units[op.u], op.opts || {}); break;
      case 'checkRedeploys': b._checkRedeploys(); break;
      case 'leak': b.leak(b.units[op.u]); break;
      case 'relocate': res = b.relocate(b.units[op.u], op.r, op.c); break;
      case 'move': res = b.moveRedeploy(b.units[op.u], op.r, op.c, op.opts || {}); break;
      case 'isReserved': res = b.isReservedTile(op.r, op.c); break;
      case 'downOn': { const u = b.downOn(op.r, op.c); res = u ? u.id : null; break; }
      case 'restTile': res = b.restTile(b.units[op.u]); break;
      case 'downState': res = b._downState(b.units[op.u]); break;
      case 'addDp': res = b.addDp(op.playerId, op.n); break;
      case 'addLayers': res = b.addLayers(op.playerId, op.bondId, op.n, op.reason ?? '', op.opts || {}); break;
      case 'addCoins': res = b.addCoins(op.playerId, op.n); break;
      case 'spawn': res = (b.spawnEnemy(op.key, op.opts || {}) || { id: null }).id; break;
      case 'queue': b._queueSpawn(op.row, !!op.precount); break;
      case 'process': b._processSpawns(); break;
      case 'release': b._releaseRemoved(); break;
      case 'combatTool': res = { pts: !!b.findTacticalPoint(b.units[op.u]), path: [...(b.groundPathTiles())].length }; break;
      case 'damage':
        res = b.dealDamage(b.units[op.src], b.units[op.dst], {
          amount: op.amount, type: op.type ?? 'phys', isAttack: true,
          tags: op.tags ?? [], ...(op.isSkill ? { isSkill: true } : null),
        });
        break;
      case 'heal': res = b.heal(b.units[op.src], b.units[op.dst], op.amount, op.opts || {}); break;
      case 'loseHp': res = b.loseHp(b.units[op.dst], op.amount, { source: op.src != null ? b.units[op.src] : null }); break;
      default: throw new Error('op ' + op.op);
    }
    outs.push({ op: op.op, res: res === undefined ? null : res });
  }
  checks.push({ name, spec, ops, out: canon({ ops: outs, state: snap(b) }) });
};

run('deploy.basic', { units: [{}] }, [{ op: 'deploy', u: 0 }]);
run('deploy.occupied', { units: [{}, { tileC: 5 }] }, [{ op: 'deploy', u: 1 }]);
run('deploy.tile', { units: [{}] }, [{ op: 'deploy', u: 0, opts: { tile: [8, 7] } }, { op: 'deploy', u: 0 }]);
run('deploy.outside', { units: [{ homeR: 30, homeC: 30 }] }, [{ op: 'deploy', u: 0 }]);
run('deploy.bodyTile', { units: [{}, { deploySeq: 2, removeReason: 'killed', respawnAt: 99, body: [5, 5] }] }, [
  { op: 'deploy', u: 0 },
]);
run('deploy.initial', { units: [{}] }, [{ op: 'deploy', u: 0, opts: { initial: true } }]);
run('kill.enemy', {
  players: [{ playerId: 'p1', per: { killed: 0, total: 1, leaked: [], perfect: true, killedInTotal: 0, leakedInTotal: 0, layerGains: {}, coins: 0, deaths: 0 } }],
  units: [{ side: 'enemy', kind: 'enemy', counted: true, inTotal: true, ownerId: 'p1' }],
}, [{ op: 'kill', u: 0 }]);
run('kill.bounty', {
  players: [{ playerId: 'p1', per: { killed: 0, total: 1, leaked: [], perfect: true, killedInTotal: 0, leakedInTotal: 0, layerGains: {}, coins: 0, deaths: 0 } }],
  units: [{ side: 'ally', deployed: true, ownerId: 'p1' }, { side: 'enemy', kind: 'enemy', counted: true, ownerId: 'p1', bounty: { coins: 4, ownerPlayerId: 'p1' } }],
}, [{ op: 'kill', u: 1, killer: 0 }]);
run('retreat.down', {
  players: [{ playerId: 'p1' }],
  units: [{ deployed: true, deploySeq: 1, hp: 40, ownerId: 'p1' }],
}, [{ op: 'retreat', u: 0 }, { op: 'downState', u: 0 }]);
run('redeploy.flow', {
  players: [{ playerId: 'p1', dp: 25 }],
  units: [{ deployed: true, deploySeq: 1, ownerId: 'p1' }],
}, [
  { op: 'retreat', u: 0 },
  { op: 'redeploy', u: 0, opts: { free: false } },
  { op: 'retreat', u: 0 },
  { op: 'redeploy', u: 0, opts: { free: true, tile: [7, 7] } },
]);
run('redeploy.auto', {
  players: [{ playerId: 'p1', dp: 25 }],
  units: [{ deployed: true, deploySeq: 1, ownerId: 'p1' }],
}, [{ op: 'retreat', u: 0 }, { op: 'checkRedeploys' }]);
run('leak.enemy', {
  players: [{ playerId: 'p1', per: { killed: 0, total: 2, leaked: [], perfect: true, killedInTotal: 0, leakedInTotal: 0, layerGains: {}, coins: 0, deaths: 0 } }],
  units: [{ side: 'enemy', kind: 'enemy', x: 5, y: 5, tileR: 5, tileC: 5, counted: true, inTotal: true, ownerId: 'p1' }],
}, [{ op: 'leak', u: 0 }]);
run('tiles.move', {
  units: [{ deployed: true, deploySeq: 1 }, { side: 'enemy', kind: 'enemy', x: 5.0, y: 5.0, tileR: 5, tileC: 5, deploySeq: 2 }],
}, [
  { op: 'isReserved', r: 6, c: 6 },
  { op: 'move', u: 0, r: 6, c: 6 },
  { op: 'relocate', u: 0, r: 30, c: 30 },
  { op: 'combatTool', u: 0 },
]);
run('economy', {
  players: [{ playerId: 'p1', dp: 10, bonds: { b1: { layers: 998 }, b2: { layers: 10 } } }],
}, [
  { op: 'addDp', playerId: 'p1', n: 5 },
  { op: 'addDp', playerId: 'p1', n: -50 },
  { op: 'addLayers', playerId: 'p1', bondId: 'b1', n: 5, reason: 'test' },
  { op: 'addLayers', playerId: 'p1', bondId: 'b2', n: 3, reason: 'test' },
  { op: 'addCoins', playerId: 'p1', n: 4 },
]);
run('spawn', {
  players: [{ playerId: 'p1' }],
  routes: [{ motion: 'WALK', start: [2, 0], end: [2, 18], checkpoints: [] }],
}, [
  { op: 'spawn', key: 'enemy_1001_gard' },
  { op: 'spawn', key: 'enemy_1001_gard', opts: { pos: [5, 5], tag: 'boss', inTotal: true } },
]);

run('combat', {
  players: [{ playerId: 'p1' }],
  units: [
    { side: 'ally', deployed: true, ownerId: 'p1', tileR: 5, tileC: 5, hp: 50 },
    { side: 'enemy', kind: 'enemy', deployed: true, x: 6, y: 5, tileR: 5, tileC: 6, maxHp: 100, hp: 100, ownerId: 'p1', counted: true },
  ],
}, [
  { op: 'damage', src: 0, dst: 1, amount: 30 },
  { op: 'heal', src: 0, dst: 0, amount: 20 },
  { op: 'loseHp', dst: 1, amount: 10, src: 0 },
  { op: 'damage', src: 0, dst: 1, amount: 200 },
]);

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 0), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
