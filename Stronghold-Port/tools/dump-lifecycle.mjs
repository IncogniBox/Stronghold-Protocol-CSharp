// server/sim/battle/lifecycle.js + projectiles.js 的对拍基线。
// 用法：node tools/dump-lifecycle.mjs
import { resolve, dirname } from 'node:path';
import { writeFileSync, mkdirSync } from 'node:fs';
import * as S from '../reference/app/server/sim/simdata.js';
import { Unit } from '../reference/app/server/sim/units.js';
import { BattleLifecycle } from '../reference/app/server/sim/battle/lifecycle.js';
import { BattleDeploy } from '../reference/app/server/sim/battle/deploy.js';
import { BattleTiles } from '../reference/app/server/sim/battle/tiles.js';
import { BattleEconomy } from '../reference/app/server/sim/battle/economy.js';
import { BattleSpawns } from '../reference/app/server/sim/battle/spawns.js';
import { BattleStatus } from '../reference/app/server/sim/battle/status.js';
import { BattleQueries } from '../reference/app/server/sim/battle/queries.js';
import { BattleEvents } from '../reference/app/server/sim/battle/events.js';
import { BattleBlocking } from '../reference/app/server/sim/battle/blocking.js';
import { BattleCombat } from '../reference/app/server/sim/battle/combat.js';
import { BattleSummons } from '../reference/app/server/sim/battle/summons.js';
import { BattlePlayers } from '../reference/app/server/sim/battle/players.js';
import { ProjectileSystem } from '../reference/app/server/sim/projectiles.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/lifecycle.dump.json');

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

const PER_DEFAULTS = {
  killed: 0, total: 0, leaked: [], perfect: true, killedInTotal: 0, leakedInTotal: 0,
  layerGains: {}, coins: 0, damageDealt: 0, bossDamage: 0, healingDone: 0, deaths: 0,
};

const mkB = (extra = {}) => {
    const b = Object.create(BattleLifecycle.prototype,
    mergeDesc(BattleDeploy.prototype, BattleTiles.prototype, BattleEconomy.prototype, BattleSpawns.prototype,
      BattleStatus.prototype, BattleQueries.prototype, BattleEvents.prototype, BattleBlocking.prototype,
      BattleCombat.prototype, BattleSummons.prototype, BattlePlayers.prototype));
  Object.assign(b, {
    units: [], enemies: [], allyUnits: [], players: [], _perPlayer: {}, _occ: {},
    _allyTargets: new Set(), _eb: {}, _et: {}, _ebUsed: [], _etUsed: [],
    kind: 'normal', layout: { mirrorCol: 20 }, grid: mkGrid(), rect: { r0: 0, r1: 18, c0: 0, c1: 20 },
    flags: { dpInit: 10, dpMax: 99, dpPerSec: 1, startOpCooldown: 3, layerGainsEnabled: true },
    opts: {}, time: 0, dt: 1 / 30, tickCount: 0, timeLimit: 3600, autoFinish: true,
    _idSeq: 0, _deploySeq: 0, _spawnSeq: 0, _pending: [], routes: [],
    _elevated: new Set(), _enemiesDirty: false, _toRelease: [], _evq: [], _hooks: {}, _packScope: null,
    killed: 0, killedInTotal: 0, total: 0, leakedCount: 0, leakedInTotal: 0, resolved: 0,
    sharedBoss: null, enemyOverrides: {}, data: new S.DataSource({}, null), modeId: null,
    started: false, _startDeploying: false, _stepping: false, _endReq: null, finished: false,
    errorCount: 0, errors: [], _errKeys: new Set(), _sched: [], _result: null, reason: null, unspawned: null,
    _attackSeq: 0, attackCommit: {}, fearSeq: 0,
    _ev(t) { this._evq.push(t); },
    _safe(fn) { try { return fn(); } catch { return null; } },
    _internalError(name) { this.errorCount++; },
    emit(name, ctx) { const hs = this._hooks[name]; if (hs) for (const h of hs) h(ctx); return ctx; },
    log() {},
    fx() {},
    rng: () => 0.5,
    bossHitLimit: undefined,
    _skills: { onDamaged: (u) => { if (u.skill && u.skill.onDamaged) u.skill.onDamaged(); } },
    stage: { devices: [] },
    // content 层未参与对拍：_setupUnit 只落 profile 占位与技能（C# 侧的 SetupUnit 同样不进快照）
    _setupUnit(u, kit) {
      u.kit = kit || {};
      u.profile = { dmgType: 'phys' };
      if (!u.skill) u.skill = fakeSkill({});
    },
    _hasPendingEnemySchedules() {
      for (const s of this._sched) if (!s.cancelled && s.holdsBattle) return true;
      return false;
    },
  }, extra);
  b.projectiles = new ProjectileSystem(b);
  return b;
};

const fakeSkill = (spec = {}) => ({
  active: false, kind: spec.kind ?? 'instant', noSkill: !!spec.noSkill, spCost: spec.spCost ?? 0,
  charges: 0, maxCharges: 1, sp: 0, spTotal: 0, opReadyAt: -Infinity, isTimed: false,
  onDamaged() {},
  reset(cs) { this.active = false; this.spTotal = cs && Number.isFinite(cs.sp) ? cs.sp : 0; },
  setSpTotal(v) { this.spTotal = v; },
  tick() {},
  end() { this.active = false; },
});

const mkUnit = (b, spec = {}) => {
  const u = new Unit({
    id: ++b._idSeq, side: spec.side ?? 'ally', kind: spec.kind ?? 'op',
    def: { immune: new Set(), stats: {}, respawnTime: spec.respawnTime ?? 20, cost: spec.cost ?? 10, spine: spec.spine, charId: spec.charId },
    defId: 'd' + b._idSeq, name: 'u',
    x: spec.x ?? 5, y: spec.y ?? 5, tileR: spec.tileR ?? 5, tileC: spec.tileC ?? 5, dir: 'RIGHT',
    base: {
      maxHp: 100, atk: 10, def: 0, res: 0, aspd: 100, bat: 1, blockCnt: 1, moveSpeed: 1,
      spRecovery: 1, tauntLevel: 0, massLevel: 0, hpRecoveryPerSec: 0,
      cost: spec.cost ?? 10, respawnTime: spec.respawnTime ?? 20,
    },
    motion: 'WALK',
  });
  u.homeR = spec.homeR ?? u.tileR;
  u.homeC = spec.homeC ?? u.tileC;
  u.alive = spec.alive !== false;
  u.deployed = spec.deployed === true;
  u.hidden = spec.hidden === true;
  u.deploySeq = spec.deploySeq ?? 0;
  u.ownerId = spec.ownerId ?? null;
  u.uid = spec.uid ?? null;
  u.hp = spec.hp ?? u.s.maxHp;
  u.respawnAt = spec.respawnAt ?? Infinity;
  u.deathAt = spec.deathAt ?? -Infinity;
  u.removeReason = spec.removeReason ?? null;
  u.rangeGrid = [[0, 0]];
  u.profile = { dmgType: 'phys' };
  u.carry = spec.carry ?? null;
  u.counted = spec.counted === true;
  u.inTotal = spec.inTotal === true;
  if (spec.skill === false) u.skill = null;
  else u.skill = fakeSkill(spec.skill || {});
  b.units.push(u);
  if (u.side === 'enemy') b.enemies.push(u); else b.allyUnits.push(u);
  if (u.alive && u.deployed) b._occ[u.tileR * 21 + u.tileC] = u;
  return u;
};

const snap = (b) => ({
  started: b.started, time: b.time, tickCount: b.tickCount, finished: !!b.finished, reason: b.reason ?? null,
  units: b.units.map((u) => ({
    id: u.id, side: u.side, kind: u.kind, alive: u.alive, deployed: u.deployed, hidden: !!u.hidden,
    tileR: u.tileR, tileC: u.tileC, homeR: u.homeR, homeC: u.homeC, hp: u.hp, deploySeq: u.deploySeq,
    aggroSeq: u.aggroSeq, removeReason: u.removeReason ?? null, respawnAt: u.respawnAt,
  })),
  events: b._evq,
  per: Object.fromEntries(Object.entries(b._perPlayer).map(([k, v]) => [k, {
    killed: v.killed, total: v.total, killedInTotal: v.killedInTotal, leakedInTotal: v.leakedInTotal,
    perfect: v.perfect, coins: v.coins, deaths: v.deaths, leaked: v.leaked, layerGains: v.layerGains,
    damageDealt: v.damageDealt, bossDamage: v.bossDamage, healingDone: v.healingDone,
    resolved: v.resolved ?? 0, creditedKills: v.creditedKills ?? 0,
    unitsEnd: v.unitsEnd ?? [], unitStats: v.unitStats ?? [],
  }])),
  result: b._result ? {
    time: b._result.time, reason: b._result.reason, killed: b._result.killed, total: b._result.total,
    resolved: b._result.resolved, errors: b._result.errors,
    unspawned: b._result.unspawned ?? null,
  } : null,
  projectiles: b.projectiles.list.map((p) => ({ id: p.id, x: p.x, y: p.y, tx: p.tx, ty: p.ty, age: p.age })),
  elevated: [...b._elevated].sort((a, b) => a - b),
  occ: Object.entries(b._occ).filter(([, v]) => v).map(([k, v]) => [Number(k), v.id]).sort((a, b) => a[0] - b[0]),
});

const checks = [];
const run = (name, spec, ops) => {
  const b = mkB();
  for (const p of spec.players || []) {
    b.players.push({ playerId: p.playerId, dp: p.dp ?? 10, bonds: {}, mirror: !!p.mirror, half: p.half ?? 'L', units: [] });
    b._perPlayer[p.playerId] = { ...structuredClone(PER_DEFAULTS), ...structuredClone(p.per ?? {}) };
  }
  if (spec.stage) b.stage = structuredClone(spec.stage);
  for (const p of b.players) p._per = b._perPlayer[p.playerId];
  for (const us of spec.units || []) {
    const u = mkUnit(b, us);
    const ps = us.player != null ? b.players[us.player] : b.players[0];
    if (ps) { ps.units.push(u); u.player = ps; if (us.ownerId == null) u.ownerId = ps.playerId; }
  }
  const outs = [];
  for (const op of ops) {
    let res = null;
    switch (op.op) {
      case 'start': b.start(); break;
      case 'step': for (let i = 0; i < (op.n ?? 1); i++) b.step(); break;
      case 'result': {
        const r = b.result();
        res = { time: r.time, reason: r.reason, killed: r.killed, total: r.total, resolved: r.resolved };
        break;
      }
      case 'forceEnd': b.forceEnd(op.reason ?? 'forced'); break;
      case 'finish': b._finish(op.reason ?? 'cleared'); break;
      case 'spawnToken': res = (b.spawnToken(b.units[op.u], op.token, op.row, op.col, op.opts || {}) || { id: null }).id; break;
      case 'spawnDevice': res = (b.spawnDevice(op.key, op.row, op.col, op.opts || {}) || { id: null }).id; break;
      case 'stageDevices': b._spawnStageDevices(); break;
      case 'snapshot': res = b.snapshot(); break;
      case 'fieldMeta': res = b.fieldMeta(); break;
      case 'projectile': {
        const p = b.projectiles.add({
          from: { x: op.x, y: op.y }, to: { x: op.tx, y: op.ty }, speed: op.speed ?? 2,
          onHit: ({ battle, projectile }) => battle._ev(['hit', projectile.id]),
          visual: 'arrow',
        });
        res = p.id;
        break;
      }
      case 'advanceProjectiles': for (let i = 0; i < (op.n ?? 1); i++) b.projectiles.update(op.dt ?? 0.5); break;
      default: throw new Error(op.op);
    }
    outs.push({ op: op.op, res: res === undefined ? null : res });
  }
  checks.push({ name, spec, ops, out: canon({ ops: outs, state: snap(b) }) });
};

run('start.order', {
  players: [{ playerId: 'p1' }, { playerId: 'p2', half: 'R', mirror: true }],
  units: [
    { player: 0, homeR: 10, homeC: 4 },
    { player: 0, homeR: 9, homeC: 4 },
    { player: 0, homeR: 9, homeC: 3, kind: 'token', uid: 't1' },
    { player: 1, homeR: 10, homeC: 16, side: 'ally' },
    { player: 1, homeR: 10, homeC: 17, side: 'ally' },
  ],
}, [{ op: 'start' }, { op: 'result' }]);

run('start.forcedExit', {
  players: [{ playerId: 'p1' }],
  units: [{ player: 0, deploySeq: 0, carry: { down: true }, homeR: 10, homeC: 4 }],
}, [{ op: 'start' }]);

run('result.cleared', {
  players: [{ playerId: 'p1' }],
}, [{ op: 'start' }, { op: 'finish', reason: 'cleared' }, { op: 'result' }]);

run('timeout', {
  players: [{ playerId: 'p1' }],
  units: [{ player: 0, side: 'enemy', kind: 'enemy', counted: true, inTotal: true, x: 5, y: 5, tileR: 5, tileC: 5, deploySeq: 1 }],
}, [
  { op: 'start' },
  { op: 'forceEnd', reason: 'timeout' },
  { op: 'result' },
]);

run('projectile', {}, [
  { op: 'projectile', x: 0, y: 0, tx: 10, ty: 0, speed: 2 },
  { op: 'advanceProjectiles', n: 2, dt: 0.5 },
  { op: 'advanceProjectiles', n: 10, dt: 0.5 },
]);

run('summons.token', {
  players: [{ playerId: 'p1' }],
  units: [{ player: 0, tileR: 5, tileC: 5, x: 5, y: 5 }],
}, [
  {
    op: 'spawnToken', u: 0, token: 'tok_inline', row: 8, col: 8,
    opts: {
      def: {
        name: '内联召唤物', profession: 'TOKEN', attackKind: 'melee', dmgType: 'phys',
        stats: { maxHp: 80, atk: 10, def: 5, res: 0, aspd: 100, bat: 1, blockCnt: 1, cost: 0, respawnTime: 0 },
        rangeGrid: [[0, 0]],
      },
      hp: 40,
    },
  },
]);

run('summons.device', {}, [
  { op: 'spawnDevice', key: 'crate_x', row: 9, col: 9, opts: { hp: 120, obstacle: true, name: '箱子' } },
]);

run('stage.devices', {
  stage: {
    devices: [
      { key: 'plat_1', role: 'platform', row: 4, col: 4, hidden: false, active: true, raw: { active: true } },
      { key: 'trap_1105_accrate', role: 'crate', row: 12, col: 6, hidden: false, active: true, raw: { active: true } },
      { key: 'crate_skip', role: 'crate', row: 12, col: 7, hidden: false, active: false, raw: { active: false } },
    ],
  },
}, [{ op: 'stageDevices' }]);

run('snapshot.meta', {
  players: [{ playerId: 'p1' }],
  units: [
    { player: 0, deployed: true, deploySeq: 1, tileR: 5, tileC: 5, x: 5, y: 5, hp: 70 },
    { player: 0, side: 'enemy', kind: 'enemy', deployed: true, deploySeq: 2, tileR: 6, tileC: 5, x: 5, y: 6, counted: true },
    { player: 0, side: 'enemy', kind: 'enemy', deployed: true, deploySeq: 3, tileR: 7, tileC: 5, x: 5, y: 7, hidden: true },
    { player: 0, deploySeq: 4, alive: false, deathAt: 9.9, tileR: 8, tileC: 8 },
    { player: 0, deploySeq: 5, alive: false, removeReason: 'killed', respawnAt: 15, tileR: 7, tileC: 3, body: [7, 3] },
  ],
}, [{ op: 'snapshot' }, { op: 'fieldMeta' }]);

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 0), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
