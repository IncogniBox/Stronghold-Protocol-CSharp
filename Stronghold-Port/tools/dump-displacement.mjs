// server/sim/battle/displacement.js 的对拍基线。
// 用法：node tools/dump-displacement.mjs
import { resolve, dirname } from 'node:path';
import { writeFileSync, mkdirSync } from 'node:fs';
import { Unit } from '../reference/app/server/sim/units.js';
import { BattleDisplacement, pushTiles, pushUnbalance, pullUnbalance } from '../reference/app/server/sim/battle/displacement.js';
import { BattleEvents } from '../reference/app/server/sim/battle/events.js';
import { BattleBlocking } from '../reference/app/server/sim/battle/blocking.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/displacement.dump.json');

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

const mergeDesc = (...protos) => {
  const d = {};
  for (const p of protos) Object.assign(d, Object.getOwnPropertyDescriptors(p));
  delete d.constructor;
  return d;
};

const mkGrid = (blocked) => ({
  version: 1,
  inRect: (r, c) => r >= 0 && r <= 18 && c >= 0 && c <= 20,
  groundPassable: (r, c) => !blocked.has(r * 60 + c) && r >= 0 && c >= 0 && r < 19 && c < 60,
  isLow: () => true,
});

const mkB = (wall = []) => {
  const blocked = new Set(wall.map(([r, c]) => r * 60 + c));
  const b = Object.create(BattleDisplacement.prototype,
    mergeDesc(BattleEvents.prototype, BattleBlocking.prototype));
  Object.assign(b, {
    units: [], time: 10, _evq: [], _errKeys: new Set(), opts: {}, _idSeq: 0,
    grid: mkGrid(blocked),
    _ev(t) { this._evq.push(t); },
    _safe(fn) { try { return fn(); } catch { return null; } },
    emit() {},
    log() {},
    // 与 C# Battle.Fx 同形：['fx', kind, x(2 位), y(2 位), extras]
    fx(kind, params = {}) {
      const { x = 0, y = 0, ...rest } = params;
      this._evq.push(['fx', kind, Math.round(x * 100) / 100, Math.round(y * 100) / 100, rest]);
    },
    _internalError() {},
    rng: () => 0.5,
    _skills: { onDamaged() {} },
  });
  return b;
};

const mkUnit = (b, spec = {}) => {
  const u = new Unit({
    id: ++b._idSeq, side: spec.side ?? 'enemy', kind: 'enemy',
    def: { immune: new Set(), stats: {}, staticBody: spec.staticBody === true },
    defId: 'd' + b._idSeq, name: 'u',
    x: spec.x ?? 5, y: spec.y ?? 5, tileR: 5, tileC: 5, dir: spec.dir ?? 'RIGHT',
    base: {
      maxHp: 100, atk: 10, def: 0, res: 0, aspd: 100, bat: 1, blockCnt: 1, moveSpeed: 1,
      spRecovery: 1, tauntLevel: 0, massLevel: spec.massLevel ?? 0, hpRecoveryPerSec: 0, cost: 0, respawnTime: 0,
    },
    motion: spec.motion ?? 'WALK',
  });
  u.alive = spec.alive !== false;
  u.deployed = true;
  u.isBoss = spec.isBoss === true;
  u.unbalanceUntil = -Infinity;
  u.atkStandUntil = -Infinity;
  u.route = { legs: [], legIdx: 0, loop: false, pts: [{ x: 1, y: 1 }], ptIdx: 0 };
  if (spec.flags) b._addFlags(u, spec.flags);
  b.units.push(u);
  return u;
};

// 只借 BattleStatus 的 addBuff 落 flags
import { BattleStatus } from '../reference/app/server/sim/battle/status.js';
// Object.assign 会把“描述符对象”本身写成值，必须用 defineProperties 才装得上方法
{
  const desc = Object.getOwnPropertyDescriptors(BattleStatus.prototype);
  delete desc.constructor;
  Object.defineProperties(BattleDisplacement.prototype, desc);
}
const mkBWithStatus = (wall) => {
  const b = mkB(wall);
  Object.assign(b, { _packScope: null, _hooks: {} });
  return b;
};
const mkUnitFix = (b, spec) => {
  const u = mkUnit(b, spec);
  return u;
};
BattleDisplacement.prototype._addFlags = function (u, flags) { this.addBuff(u, { key: 'unitflags', flags, persist: true, allowDead: true }); };

const checks = [];
const run = (name, spec, ops) => {
  const b = mkBWithStatus(spec.wall);
  for (const us of spec.units || []) mkUnitFix(b, us);
  const outs = [];
  for (const op of ops) {
    let res = null;
    switch (op.op) {
      case 'pushTiles': res = pushTiles(op.level, !!op.effect); break;
      case 'pushUnbalance': res = pushUnbalance(op.level); break;
      case 'pullUnbalance': res = pullUnbalance(op.level); break;
      case 'forceLevel': res = b.forceLevel(b.units[op.u], op.force); break;
      case 'pushDistance': res = b.pushDistance(b.units[op.u], op.force, { effect: !!op.effect }); break;
      case 'push': res = b.push(b.units[op.u], op.force, op.opts || {}); break;
      case 'pull': res = b.pull(b.units[op.u], op.force, op.opts || {}); break;
      case 'pullToFront': res = b.pullToFront(b.units[op.u], b.units[op.unit], op.force); break;
      case 'displace': res = b.displace(b.units[op.u], op.dir, op.distance, op.opts || {}); break;
      default: throw new Error(op.op);
    }
    outs.push({ op: op.op, res: res === undefined ? null : res });
  }
  checks.push({
    name, spec, ops,
    out: canon({
      ops: outs,
      units: b.units.map((u) => ({
        id: u.id, x: u.x, y: u.y, alive: u.alive, unbalanceUntil: u.unbalanceUntil,
        atkStandUntil: u.atkStandUntil, routePts: u.route ? u.route.pts : null,
      })),
      events: b._evq,
    }),
  });
};

// ---- 纯函数 ----
run('math', {}, [
  ...[-4, -3, -2, -1, 0, 1, 2, 3, 4].flatMap((level) => [
    { op: 'pushTiles', level },
    { op: 'pushTiles', level, effect: true },
    { op: 'pushUnbalance', level },
    { op: 'pullUnbalance', level },
  ]),
]);

// ---- 推 ----
run('push.radial', { units: [{ x: 5, y: 5, massLevel: 1 }] }, [
  { op: 'forceLevel', u: 0, force: 2 },
  { op: 'pushDistance', u: 0, force: 2 },
  { op: 'push', u: 0, force: 2, opts: { from: { x: 3, y: 5 } } },
]);
run('push.directional', { units: [{ x: 5, y: 5, massLevel: 1 }] }, [
  { op: 'push', u: 0, force: 2, opts: { from: { x: 3, y: 5 }, dir: { x: 1, y: 0 } } },
]);
run('push.tooClose', { units: [{ x: 5, y: 5, massLevel: 1 }] }, [
  { op: 'push', u: 0, force: 2, opts: { from: { x: 4.9, y: 5 }, dir: { x: 1, y: 0 } } },
]);
run('push.fixed', { units: [{ x: 5, y: 5, massLevel: 1 }] }, [
  { op: 'push', u: 0, force: 2, opts: { from: { x: 3, y: 5 }, dir: { x: 0, y: 1 }, fixed: true } },
]);
run('push.effect', { units: [{ x: 5, y: 5, massLevel: 1 }] }, [
  { op: 'push', u: 0, force: 2, opts: { from: { x: 3, y: 5 }, effect: true } },
]);
run('push.inward', { units: [{ x: 5, y: 5, massLevel: 1 }] }, [
  { op: 'push', u: 0, force: 2, opts: { from: { x: 3, y: 5 }, inward: true } },
]);
run('push.static', { units: [{ x: 5, y: 5, massLevel: 1, staticBody: true }] }, [
  { op: 'push', u: 0, force: 2, opts: { from: { x: 3, y: 5 } } },
]);
run('push.noDisplace', { units: [{ x: 5, y: 5, massLevel: 1, flags: { noDisplace: true } }] }, [
  { op: 'push', u: 0, force: 2, opts: { from: { x: 3, y: 5 } } },
]);
run('push.boss', { units: [{ x: 5, y: 5, massLevel: 1, isBoss: true }] }, [
  { op: 'push', u: 0, force: 2, opts: { from: { x: 3, y: 5 } } },
]);
run('push.weight', { units: [{ x: 5, y: 5, massLevel: 3 }] }, [
  { op: 'pushDistance', u: 0, force: 2 },
  { op: 'push', u: 0, force: 2, opts: { from: { x: 3, y: 5 } } },
]);
run('push.keepDir', { units: [{ x: 4, y: 4, massLevel: 0 }] }, [
  { op: 'push', u: 0, force: 2, opts: { from: { x: 5, y: 5 }, dir: { x: 0, y: 1 }, keepDir: true } },
]);
run('push.behind', { units: [{ x: 4, y: 4, massLevel: 0 }] }, [
  { op: 'push', u: 0, force: 2, opts: { from: { x: 5, y: 5 }, dir: { x: 0, y: 1 } } },
]);

// ---- 拉 ----
run('pull.strong', { units: [{ x: 8, y: 5, massLevel: 0 }] }, [
  { op: 'pull', u: 0, force: 2, opts: { to: { x: 5, y: 5 }, center: { x: 5, y: 5 } } },
]);
run('pull.weak', { units: [{ x: 8, y: 5, massLevel: 2 }] }, [
  { op: 'pull', u: 0, force: 1, opts: { to: { x: 5, y: 5 } } },
]);
run('pull.crawl', { units: [{ x: 8, y: 5, massLevel: 2 }] }, [
  { op: 'pull', u: 0, force: 0, opts: { to: { x: 5, y: 5 } } },
]);
run('pull.front', {
  units: [{ x: 8, y: 5, massLevel: 0 }, { side: 'ally', x: 5, y: 5, dir: 'RIGHT' }],
}, [{ op: 'pullToFront', u: 0, unit: 1, force: 2 }]);

// ---- 原始位移 / 墙 ----
run('displace.basic', { units: [{ x: 5, y: 5 }] }, [
  { op: 'displace', u: 0, dir: { x: 1, y: 0 }, distance: 0.25 },
]);
run('displace.wall', { wall: [[5, 6]], units: [{ x: 5, y: 5 }] }, [
  { op: 'displace', u: 0, dir: { x: 1, y: 0 }, distance: 2 },
]);
run('displace.fly', { wall: [[5, 6]], units: [{ x: 5, y: 5, motion: 'FLY' }] }, [
  { op: 'displace', u: 0, dir: { x: 1, y: 0 }, distance: 2 },
]);
run('displace.diag', { units: [{ x: 5, y: 5 }] }, [
  { op: 'displace', u: 0, dir: { x: 1, y: 1 }, distance: 0.3 },
]);
run('displace.dur', { units: [{ x: 5, y: 5 }] }, [
  { op: 'displace', u: 0, dir: { x: 1, y: 0 }, distance: 1, opts: { dur: 0.5, keepFacing: true } },
]);

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
