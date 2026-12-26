// server/sim/battle/status.js + blocking.js 的对拍基线。
// 用法：node tools/dump-status.mjs
//
// 方法都挂在 BattleStatus.prototype / BattleBlocking.prototype 上、用 `this` 当战斗，所以这里造一个
// 只带必要字段的假战斗（不跑 Battle 构造器）。
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import { Unit } from '../reference/app/server/sim/units.js';
import { BattleStatus } from '../reference/app/server/sim/battle/status.js';
import { BattleBlocking } from '../reference/app/server/sim/battle/blocking.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/status.dump.json');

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

const FENCED = [[9, 5]]; // 围墙格（pass !== 'ALL'）
const isFenced = (r, c) => FENCED.some(([fr, fc]) => fr === r && fc === c);

const mkB = (extra = {}) => {
  const b = Object.create(BattleStatus.prototype, Object.getOwnPropertyDescriptors(BattleBlocking.prototype));
  Object.assign(b, {
    units: [], time: 10, rect: { r0: 0, r1: 18, c0: 0, c1: 20 }, _packScope: null, _hooks: {},
    _evq: [], _idSeq: 0, _occ: [], grid: { tile: (r, c) => ({ pass: isFenced(r, c) ? 'NONE' : 'ALL' }) },
    _ev(t) { this._evq.push(t); },
    _safe(fn) { try { return fn(); } catch { return null; } },
    emit(name, ctx) {
      const hs = this._hooks[name];
      if (hs) for (const h of hs) h(ctx);
      return ctx;
    },
  }, extra);
  return b;
};

const mkDesc = (d) => {
  const o = { ...d };
  if (o.onTick === 'count') {
    o.onTick = ({ battle, buff, dt }) => battle._ev(['tick', buff.key, dt]);
    delete o.onTickTag;
  }
  if (o.onExpire === 'count') o.onExpire = ({ battle, buff }) => battle._ev(['expire', buff.key]);
  return o;
};

const mkUnit = (b, spec = {}) => {
  const u = new Unit({
    id: ++b._idSeq, side: spec.side ?? 'enemy', kind: spec.kind ?? 'enemy',
    def: { immune: new Set(spec.immune ?? []) }, defId: 'd' + b._idSeq, name: 'u',
    x: spec.x ?? 5, y: spec.y ?? 5, tileR: spec.tileR ?? 5, tileC: spec.tileC ?? 5, dir: 'RIGHT',
    base: {
      maxHp: spec.maxHp ?? 100, atk: 10, def: 0, res: 0, aspd: 100, bat: 1,
      blockCnt: spec.blockCnt ?? 1, moveSpeed: 1, spRecovery: 1, tauntLevel: 0,
      massLevel: spec.massLevel ?? 0, hpRecoveryPerSec: 0, cost: 0, respawnTime: 0,
    },
    motion: spec.motion ?? 'WALK',
  });
  u.alive = spec.alive !== false;
  u.deployed = spec.deployed !== false;
  u.ground = spec.ground !== false;
  u.profile = { dmgType: 'phys', canHitFly: false };
  u.hp = spec.hp ?? u.s.maxHp;
  if (spec.flags) b.addBuff(u, { key: 'unitflags', flags: spec.flags, persist: true, allowDead: true });
  b.units.push(u);
  return u;
};

const bsnap = (x) => ({
  key: x.key, stacks: x.stacks, maxStacks: x.maxStacks, timeLeft: x.timeLeft, duration: x.duration,
  refresh: x.refresh, status: x.status ?? null, visible: x.visible ?? false,
  mods: x.mods ?? null, flags: x.flags ?? null, shield: x.shield, shieldHits: x.shieldHits,
  data: x.data ?? null, interval: x.interval ?? 0, persist: !!x.persist,
});

const usnap = (u) => ({
  id: u.id, side: u.side, kind: u.kind, hp: u.hp, alive: u.alive, deployed: u.deployed,
  flags: u.s.flags, massLevel: u.s.massLevel, blockCnt: u.s.blockCnt, blockRadiusScale: u.s.blockRadiusScale,
  blockedBy: u.blockedBy ? u.blockedBy.id : null, blocking: u.blocking.map((x) => x.id),
  buffs: u.buffs.map(bsnap),
});

const checks = [];

const runCase = (name, unitSpecs, ops, setup = null) => {
  const b = mkB();
  unitSpecs.forEach((s) => mkUnit(b, s));
  // 占格索引：真实战斗里 _occ 记的是己方 / 装置（deploy.js / summons.js 写入）
  b._occ = [];
  for (const u of b.units) if (u.side !== 'enemy' && u.deployed) b._occ[u.tileR * 21 + u.tileC] = u;
  if (setup) setup(b);
  const outs = [];
  for (const op of ops) {
    let res = null;
    switch (op.op) {
      case 'add': {
        const r = b.addBuff(b.units[op.u], mkDesc(op.desc));
        res = r ? { key: r.key, timeLeft: r.timeLeft, duration: r.duration, stacks: r.stacks, status: r.status ?? null } : null;
        break;
      }
      case 'remove': {
        const u = b.units[op.u];
        res = op.index != null ? b.removeBuff(u, u.buffs[op.index]) : b.removeBuff(u, op.key);
        break;
      }
      case 'status': {
        const o = { ...(op.opts || {}) };
        if (o.source != null) o.source = b.units[o.source];
        res = b.applyStatus(b.units[op.u], op.key, o);
        break;
      }
      case 'strongest': {
        const mods = (v) => ({ atkPct: v });
        res = b.applyStrongest(b.units[op.u], op.key, { duration: op.duration, value: op.value, mods, source: null });
        break;
      }
      case 'resist': res = b.resistOf(b.units[op.u]); break;
      case 'tick': b._tickBuffs(op.dt); break;
      case 'block': res = b._checkBlock(b.units[op.u]); break;
      case 'unblock': b._unblock(b.units[op.u]); break;
      case 'release': b.releaseBlocked(b.units[op.u]); break;
      case 'blockerFor': res = b._blockerFor(b.units[op.a], b.units[op.b], op.w ?? 1); break;
      case 'blockedTargets': {
        const u = b.units[op.u];
        res = b.blockedTargets(u, u.profile).map((x) => x.id);
        break;
      }
      case 'stealth': b._stealthSwitch(b.units[op.u]); break;
      default: throw new Error('op ' + op.op);
    }
    outs.push({ op: op.op, res: res === undefined ? null : res });
  }
  checks.push({
    name, unitSpecs, ops, setup: setup ? name : null,
    out: canon({ ops: outs, units: b.units.map(usnap), events: b._evq }),
  });
};

// ---- addBuff ----
runCase('add.replace', [{ side: 'enemy' }], [
  { op: 'add', u: 0, desc: { key: 'a', duration: 5, mods: { atkPct: 0.1 } } },
  { op: 'add', u: 0, desc: { key: 'a', duration: 3, mods: { atkPct: 0.2 }, status: 'a', visible: true } },
  { op: 'add', u: 0, desc: { key: 'b' } },
]);
runCase('add.keep', [{ side: 'enemy' }], [
  { op: 'add', u: 0, desc: { key: 'k', duration: 5, refresh: 'keep' } },
  { op: 'add', u: 0, desc: { key: 'k', duration: 9, refresh: 'keep' } },
]);
runCase('add.stack', [{ side: 'enemy' }], [
  { op: 'add', u: 0, desc: { key: 's', duration: 5, refresh: 'stack', stacks: 1, maxStacks: 5 } },
  { op: 'add', u: 0, desc: { key: 's', duration: 5, refresh: 'stack', stacks: 2, maxStacks: 3 } },
  { op: 'add', u: 0, desc: { key: 's', duration: 5, refresh: 'stack', stacks: 9, maxStacks: 9 } },
]);
runCase('add.extend', [{ side: 'enemy' }], [
  { op: 'add', u: 0, desc: { key: 'e', duration: 8, refresh: 'extend', mods: { atkPct: 1 } } },
  { op: 'add', u: 0, desc: { key: 'e', duration: 4, refresh: 'extend', mods: { atkPct: 2 }, shield: 5, shieldHits: 1 } },
  { op: 'add', u: 0, desc: { key: 'e', duration: 10, refresh: 'extend', shield: 3, shieldHits: 2 } },
]);
runCase('add.independent', [{ side: 'enemy' }], [
  { op: 'add', u: 0, desc: { key: 'i', duration: 5, refresh: 'independent', maxStacks: 2 } },
  { op: 'add', u: 0, desc: { key: 'i', duration: 6, refresh: 'independent', maxStacks: 2 } },
  { op: 'add', u: 0, desc: { key: 'i', duration: 7, refresh: 'independent', maxStacks: 2 } },
]);
runCase('add.dead', [{ side: 'enemy', alive: false }], [
  { op: 'add', u: 0, desc: { key: 'x', duration: 2 } },
  { op: 'add', u: 0, desc: { key: 'y', duration: 2, allowDead: true } },
]);
runCase('add.statusEvents', [{ side: 'enemy' }], [
  { op: 'add', u: 0, desc: { key: 'v1', duration: 5, status: 'vis', visible: true } },
  { op: 'add', u: 0, desc: { key: 'v2', duration: 5, status: 'vis', visible: true } },
  { op: 'remove', u: 0, key: 'v1' },
  { op: 'remove', u: 0, key: 'v2' },
]);
runCase('add.pack', [{ side: 'enemy' }], [
  { op: 'add', u: 0, desc: { key: 'p', duration: 1, pack: 'pkg' } },
]);

// ---- removeBuff ----
runCase('remove.multi', [{ side: 'enemy' }], [
  { op: 'add', u: 0, desc: { key: 'm', duration: 1, refresh: 'independent', maxStacks: 3 } },
  { op: 'add', u: 0, desc: { key: 'm', duration: 1, refresh: 'independent', maxStacks: 3 } },
  { op: 'add', u: 0, desc: { key: 'm', duration: 1, refresh: 'independent', maxStacks: 3 } },
  { op: 'remove', u: 0, index: 1 },
  { op: 'remove', u: 0, key: 'm' },
  { op: 'add', u: 0, desc: { key: 'n', duration: 1 } },
]);

// ---- applyStatus ----
runCase('status.stun', [{ side: 'enemy' }, { side: 'ally' }], [
  { op: 'status', u: 0, key: 'stun', opts: { duration: 3, source: 1 } },
  { op: 'status', u: 1, key: 'stun', opts: { duration: 3 } },
]);
runCase('status.freeze', [{ side: 'enemy' }, { side: 'ally' }], [
  { op: 'status', u: 0, key: 'freeze', opts: { duration: 4 } },
  { op: 'status', u: 1, key: 'freeze', opts: { duration: 4 } },
]);
runCase('status.coldPair.enemy', [{ side: 'enemy' }], [
  { op: 'status', u: 0, key: 'cold', opts: { duration: 5 } },
  { op: 'status', u: 0, key: 'cold', opts: { duration: 8 } },
]);
runCase('status.coldPair.ally', [{ side: 'ally' }], [
  { op: 'status', u: 0, key: 'cold', opts: { duration: 5 } },
  { op: 'status', u: 0, key: 'cold', opts: { duration: 8 } },
]);
runCase('status.coldFrozenImmune', [{ side: 'enemy', immune: ['frozen'] }], [
  { op: 'status', u: 0, key: 'cold', opts: { duration: 5 } },
  { op: 'status', u: 0, key: 'cold', opts: { duration: 8 } },
]);
runCase('status.resist', [{ side: 'enemy' }, { side: 'enemy' }], [
  { op: 'add', u: 0, desc: { key: 'r', duration: 30, refresh: 'replace', status: 'resist', visible: true, data: { value: 0.6 } } },
  { op: 'resist', u: 0 },
  { op: 'status', u: 0, key: 'stun', opts: { duration: 10 } },
  { op: 'status', u: 1, key: 'stun', opts: { duration: 10 } },
  { op: 'add', u: 1, desc: { key: 'r', duration: 30, refresh: 'replace', status: 'resist', visible: true, data: { value: 0.99 } } },
  { op: 'resist', u: 1 },
]);
runCase('status.levitate', [{ side: 'enemy', massLevel: 4 }, { side: 'enemy', massLevel: 2 }, { side: 'enemy', motion: 'FLY' }], [
  { op: 'status', u: 0, key: 'levitate', opts: { duration: 6 } },
  { op: 'status', u: 1, key: 'levitate', opts: { duration: 6 } },
  { op: 'status', u: 2, key: 'levitate', opts: { duration: 6 } },
]);
runCase('status.immune', [{ side: 'enemy', immune: ['silence'] }], [
  { op: 'status', u: 0, key: 'silence', opts: { duration: 5 } },
  { op: 'status', u: 0, key: 'silence', opts: { duration: 5, force: true } },
]);
runCase('status.invulnTarget', [{ side: 'enemy', flags: { invulnerable: true, untargetable: true } }, { side: 'ally' }], [
  { op: 'status', u: 0, key: 'stun', opts: { duration: 5, source: 1 } },
  { op: 'status', u: 0, key: 'stun', opts: { duration: 5, source: 1, force: true } },
]);
runCase('status.liftoff', [{ side: 'ally', flags: { liftoff: true } }, { side: 'enemy' }], [
  { op: 'status', u: 0, key: 'stun', opts: { duration: 5, source: 1 } },
  { op: 'status', u: 0, key: 'stun', opts: { duration: 5, source: 1, ignoreSelect: true } },
]);
runCase('status.duration', [{ side: 'enemy' }], [
  { op: 'status', u: 0, key: 'stun', opts: { duration: 0 } },
  { op: 'status', u: 0, key: 'stun', opts: { duration: -2 } },
  { op: 'status', u: 0, key: 'stun', opts: {} },
]);
runCase('status.entered', [{ side: 'enemy' }], [
  { op: 'status', u: 0, key: 'stun', opts: { duration: 4 } },
  { op: 'status', u: 0, key: 'stun', opts: { duration: 6 } },
  { op: 'status', u: 0, key: 'stun', opts: { duration: 6, reenter: true } },
]);
runCase('status.beforeHook', [{ side: 'enemy' }], [
  { op: 'status', u: 0, key: 'stun', opts: { duration: 10 } },
  { op: 'status', u: 0, key: 'slow', opts: { duration: 5, value: 0.4 } },
  { op: 'status', u: 0, key: 'fear', opts: { duration: 5 } },
], (b) => {
  b._hooks.beforeStatus = [(c) => {
    if (c.status === 'slow') { c.duration = 2.5; c.value = 0.7; }
    if (c.status === 'fear') c.cancel = true;
  }];
});
runCase('status.attract.point', [{ side: 'enemy' }, { side: 'ally', x: 7, y: 8 }], [
  { op: 'status', u: 0, key: 'attract', opts: { duration: 5, point: [3, 4], source: 1 } },
  { op: 'status', u: 0, key: 'attract', opts: { duration: 5, point: { x: 5, y: 6 }, source: 1 } },
  { op: 'status', u: 0, key: 'attract', opts: { duration: 5, source: 1 } },
]);
runCase('status.sleep.release', [
  { side: 'ally', tileR: 5, tileC: 5 },
  { side: 'enemy', tileR: 5, tileC: 5, x: 5, y: 5 },
], [
  { op: 'block', u: 1 },
  { op: 'status', u: 1, key: 'sleep', opts: { duration: 5 } },
]);
runCase('status.stun.release', [
  { side: 'ally', tileR: 5, tileC: 5 },
  { side: 'enemy', tileR: 5, tileC: 5, x: 5, y: 5 },
], [
  { op: 'block', u: 1 },
  { op: 'status', u: 0, key: 'stun', opts: { duration: 5 } },
]);
runCase('status.palsy', [{ side: 'enemy' }], [
  { op: 'status', u: 0, key: 'palsy', opts: { duration: 5, value: 2 } },
  { op: 'status', u: 0, key: 'palsy', opts: { duration: 5 } },
]);
runCase('status.custom', [{ side: 'enemy' }], [
  { op: 'status', u: 0, key: 'myStatus', opts: { duration: 3 } },
]);

// ---- “同名效果取最高” ----
runCase('valued.stronger', [{ side: 'enemy' }], [
  { op: 'status', u: 0, key: 'slow', opts: { duration: 2, value: 0.6 } },
  { op: 'status', u: 0, key: 'slow', opts: { duration: 6, value: 0.3 } },
  { op: 'status', u: 0, key: 'slow', opts: { duration: 1, value: 0.9 } },
]);
runCase('valued.resume', [{ side: 'enemy' }], [
  { op: 'status', u: 0, key: 'slow', opts: { duration: 1, value: 0.6 } },
  { op: 'status', u: 0, key: 'slow', opts: { duration: 4, value: 0.3 } },
  { op: 'tick', dt: 1.5 },
]);
runCase('valued.stackAs', [{ side: 'enemy' }], [
  { op: 'status', u: 0, key: 'weaken', opts: { duration: 2, value: 0.3, stackAs: 0.9 } },
  { op: 'status', u: 0, key: 'weaken', opts: { duration: 5, value: 0.5 } },
]);
runCase('valued.strongest', [{ side: 'enemy' }], [
  { op: 'strongest', u: 0, key: 'st', duration: 2, value: 0.4 },
  { op: 'strongest', u: 0, key: 'st', duration: 3, value: 0.2 },
  { op: 'strongest', u: 0, key: 'nope', duration: 3, value: 0.2 },
]);

// ---- _tickBuffs ----
runCase('tick.interval', [{ side: 'enemy' }], [
  { op: 'add', u: 0, desc: { key: 't', duration: 10, interval: 1, onTick: 'count' } },
  { op: 'tick', dt: 0.5 },
  { op: 'tick', dt: 0.6 },
  { op: 'tick', dt: 2.0 },
]);
runCase('tick.everyFrame', [{ side: 'enemy' }], [
  { op: 'add', u: 0, desc: { key: 'f', duration: 10, onTick: 'count' } },
  { op: 'tick', dt: 0.5 },
  { op: 'tick', dt: 0.5 },
]);
runCase('tick.expire', [{ side: 'enemy' }], [
  { op: 'add', u: 0, desc: { key: 'x', duration: 1, onExpire: 'count' } },
  { op: 'tick', dt: 0.5 },
  { op: 'tick', dt: 0.6 },
  { op: 'tick', dt: 0.6 },
]);
runCase('tick.infinity', [{ side: 'enemy' }], [
  { op: 'add', u: 0, desc: { key: 'i', onTick: 'count' } },
  { op: 'tick', dt: 100 },
]);

// ---- 阻挡 ----
runCase('block.basic', [
  { side: 'ally', tileR: 5, tileC: 5, ground: true },
  { side: 'enemy', tileR: 5, tileC: 5, x: 5, y: 5 },
], [{ op: 'block', u: 1 }]);
runCase('block.far', [
  { side: 'ally', tileR: 5, tileC: 5, ground: true },
  { side: 'enemy', tileR: 7, tileC: 5, x: 7, y: 5 },
], [{ op: 'block', u: 1 }]);
runCase('block.fly', [
  { side: 'ally', tileR: 5, tileC: 5, ground: true },
  { side: 'enemy', tileR: 5, tileC: 5, x: 5, y: 5, motion: 'FLY' },
], [{ op: 'block', u: 1 }, { op: 'blockerFor', a: 0, b: 1 }]);
runCase('block.flyBlocker', [
  { side: 'ally', tileR: 5, tileC: 5, ground: true, flags: { blockFly: true } },
  { side: 'enemy', tileR: 5, tileC: 5, x: 5, y: 5, motion: 'FLY' },
], [{ op: 'block', u: 1 }]);
runCase('block.capacity', [
  { side: 'ally', tileR: 5, tileC: 5, ground: true, blockCnt: 1 },
  { side: 'enemy', tileR: 5, tileC: 5, x: 5, y: 5 },
  { side: 'enemy', tileR: 5, tileC: 5, x: 5.2, y: 5 },
], [{ op: 'block', u: 1 }, { op: 'block', u: 2 }, { op: 'blockerFor', a: 0, b: 2 }]);
runCase('block.unblockable', [
  { side: 'ally', tileR: 5, tileC: 5, ground: true },
  { side: 'enemy', tileR: 5, tileC: 5, x: 5, y: 5, flags: { unblockable: true } },
], [{ op: 'block', u: 1 }]);
runCase('block.noBlock', [
  { side: 'ally', tileR: 5, tileC: 5, ground: true, flags: { noBlock: true } },
  { side: 'enemy', tileR: 5, tileC: 5, x: 5, y: 5 },
], [{ op: 'block', u: 1 }]);
runCase('block.liftoff', [
  { side: 'ally', tileR: 5, tileC: 5, ground: true, flags: { liftoff: true } },
  { side: 'enemy', tileR: 5, tileC: 5, x: 5, y: 5 },
], [{ op: 'block', u: 1 }]);
runCase('block.fence', [
  { side: 'ally', tileR: 9, tileC: 5, ground: true },
  { side: 'enemy', x: 5, y: 9, tileR: 9, tileC: 5 },
], [{ op: 'block', u: 1 }]);
runCase('block.device', [
  { side: 'ally', kind: 'device', tileR: 5, tileC: 5, ground: true },
  { side: 'enemy', tileR: 5, tileC: 5, x: 5, y: 5 },
], [{ op: 'block', u: 1 }]);
runCase('block.release', [
  { side: 'ally', tileR: 5, tileC: 5, ground: true },
  { side: 'enemy', tileR: 5, tileC: 5, x: 5, y: 5 },
], [{ op: 'block', u: 1 }, { op: 'release', u: 0 }, { op: 'block', u: 1 }]);
runCase('block.unblock', [
  { side: 'ally', tileR: 5, tileC: 5, ground: true },
  { side: 'enemy', tileR: 5, tileC: 5, x: 5, y: 5 },
], [{ op: 'block', u: 1 }, { op: 'unblock', u: 1 }]);
runCase('block.stealth', [
  { side: 'ally', tileR: 5, tileC: 5, ground: true },
  { side: 'enemy', tileR: 5, tileC: 5, x: 5, y: 5, flags: { stealth: true } },
], [{ op: 'block', u: 1 }, { op: 'unblock', u: 1 }, { op: 'stealth', u: 1 }]);
runCase('block.blockedTargets', [
  { side: 'ally', tileR: 5, tileC: 5, ground: true },
  { side: 'enemy', tileR: 5, tileC: 5, x: 5, y: 5 },
], [{ op: 'block', u: 1 }, { op: 'blockedTargets', u: 0 }]);

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 0), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
