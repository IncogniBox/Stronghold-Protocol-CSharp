// battle 基础层（hooks / util / events._ev / status._removeBuffAt）的对拍基线。
// 用法：node tools/dump-battle.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import { BattleHooks } from '../reference/app/server/sim/battle/hooks.js';
import { BattleStatus } from '../reference/app/server/sim/battle/status.js';
import { BattleEvents } from '../reference/app/server/sim/battle/events.js';
import { fin, clone } from '../reference/app/server/sim/battle/util.js';
import { Unit } from '../reference/app/server/sim/units.js';
import * as B from '../reference/app/server/sim/buffs.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/battle.dump.json');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Set) return '{"__set":[' + [...v].map(String).sort().map((x) => JSON.stringify(x)).join(',') + ']}';
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, v) => checks.push({ name, out: canon(v) });

const mkBattle = (o = {}) => {
  const b = {
    time: o.time ?? 0, recordEvents: true, _evq: [], units: o.units ?? [],
    _emitDepth: 0, _frameName: new Array(64).fill(null), _frameOwner: new Array(64).fill(null), _frameCtx: new Array(64).fill(null),
    _hooks: Object.create(null), _sched: [],
    _packBudget: new Map(), _packUsed: new Map(), _packRolled: new Set(), _packScope: null,
    errors: [], errorCount: 0, internalErrorCount: 0, _errKeys: new Set(),
    opts: { quiet: true }, logger: { error() {} }, finished: false, _forcing: false,
    forceEndCalls: [],
  };
  b.forceEnd = (r) => { b.forceEndCalls.push(r); };
  Object.setPrototypeOf(b, BattleHooks.prototype);
  b._removeBuffAt = BattleStatus.prototype._removeBuffAt;
  b._ev = BattleEvents.prototype._ev;
  b.drainEvents = BattleEvents.prototype.drainEvents;
  return b;
};

const mkUnit = (id = 1) => new Unit({ id, side: 'ally', kind: 'op', def: { id: 'u', name: 'U' }, defId: 'u', x: 3, y: 3, dir: 'RIGHT', base: { maxHp: 100, atk: 1, def: 0, res: 0, aspd: 100, bat: 1, blockCnt: 0, moveSpeed: 0 } });

// ---- 1. util ----
for (const v of [3, '4.5', ' 3 ', '', null, undefined, NaN, Infinity, 'x', -2, true]) {
  add('fin.' + String(v), fin(v, 7));
}
for (const v of [{ a: 1, b: [2, { c: 3 }] }, [1, [2]], 5, 's', null]) add('clone.' + JSON.stringify(v), clone(v));

// ---- 2. hook 总线 ----
{
  const b = mkBattle();
  const log = [];
  b.on('x', () => log.push('a'));
  b.on('x', () => log.push('b'), { priority: 5 });
  b.on('x', () => log.push('c'), { priority: 3 });
  b.emit('x', {});
  add('hooks.priority', log);
  add('hooks.hasHook', [b.hasHook('x'), b.hasHook('y')]);
}
{
  const b = mkBattle();
  let n = 0;
  b.on('x', () => n++, { once: true });
  b.emit('x', {});
  b.emit('x', {});
  add('hooks.once', [n, b.hasHook('x')]);
}
{
  const b = mkBattle();
  const log = [];
  const h = b.on('x', () => log.push('h'));
  b.on('x', () => log.push('k'));
  b.off(h);
  b.emit('x', {});
  add('hooks.off-handle', log);
  const fn = () => log.push('f');
  b.on('y', fn);
  b.on('y', () => log.push('g'));
  b.off('y', fn);
  b.emit('y', {});
  add('hooks.off-fn', log);
}
{
  const b = mkBattle();
  const log = [];
  const u = mkUnit(9);
  b.on('x', () => log.push('o1'), { owner: u });
  b.on('x', () => log.push('o2'), { owner: 'lpMeter' });
  b.after(5, () => log.push('late'), { owner: u });
  b.offOwner(u);
  b.emit('x', {});
  add('hooks.offOwner', [log, b._sched.map((s) => s.cancelled)]);
}
{
  const b = mkBattle();
  b.on('deep', () => b.emit('deep', {}));
  b.emit('deep', {});
  add('hooks.depth', [b.errorCount, b.errors.map((e) => e.label), b._emitDepth]);
}
{
  const b = mkBattle();
  b.on('x', (c) => { c.stopPropagation = true; });
  b.on('x', () => { throw new Error('never'); });
  const ctx = b.emit('x', {});
  add('hooks.stop', [ctx.stopPropagation, b.errorCount]);
}

// ---- 3. 计时器 ----
{
  const b = mkBattle();
  const log = [];
  b.after(2, () => log.push('a2'));
  b.after(1, () => log.push('a1'));
  b.every(1, (bb, s) => log.push('e' + s.count));
  b.every(1, (bb, s) => log.push('i' + s.count), { immediate: true });
  b._runScheduled();
  add('sched.t0', log);
  b.time = 1;
  b._runScheduled();
  add('sched.t1', log.slice());
  b.time = 2;
  b._runScheduled();
  add('sched.t2', log.slice());
  add('sched.left', b._sched.map((s) => [s.interval, s.cancelled]));
}
{
  const b = mkBattle();
  let n = 0;
  const s = b.every(1, () => n++);
  b.time = 100;
  b._runScheduled();
  add('sched.cap8', [n, s.due, s.count]);
}
{
  const b = mkBattle();
  let n = 0;
  const s = b.every(0, () => n++);
  b._runScheduled();
  add('sched.min-tick', [n, s.interval]);
}
{
  const b = mkBattle();
  let n = 0;
  const s = b.after(1, () => n++);
  s.cancel();
  b.time = 5;
  b._runScheduled();
  add('sched.cancel', [n, b._sched.length]);
}

// ---- 4. _safe / 错误 ----
{
  const b = mkBattle();
  add('safe.value', b._safe(() => 5, 'v'));
  add('safe.throw', b._safe(() => { throw new Error('boom'); }, 'k', mkUnit(3)));
  add('safe.err', [b.errorCount, b.errors.map((e) => [e.label, e.who, e.message])]);
  b._safe(() => { throw new Error('boom'); }, 'k', mkUnit(3));
  add('safe.dedup', [b.errorCount, b.errors.length]);
}
{
  const b = mkBattle();
  b._internalError('x', new Error('i'));
  add('safe.internal', [b.errorCount, b.internalErrorCount, b.errors.map((e) => e.label)]);
}

// ---- 5. events._ev / removeBuffAt ----
{
  const b = mkBattle();
  b._ev(['a', 1, 'x']);
  b._ev(['b']);
  add('ev.drain', [b.drainEvents(), b.drainEvents()]);
  b.recordEvents = false;
  b._ev(['c']);
  add('ev.off', b.drainEvents());
}
{
  const b = mkBattle();
  const u = mkUnit(4);
  u.buffs.push(B.makeBuff({ key: 'k', status: 'stun', visible: true }));
  u.buffs.push(B.makeBuff({ key: 'k2', status: 'stun', visible: true }));
  b._removeBuffAt(u, 0, true);
  add('buff.remove-one', [u.buffs.length, b.drainEvents()]);
  b._removeBuffAt(u, 0, true);
  add('buff.remove-last', [u.buffs.length, b.drainEvents()]);
}
{
  const b = mkBattle();
  const u = mkUnit(5);
  let removed = 0;
  u.buffs.push(B.makeBuff({ key: 'k', onRemove: () => removed++ }));
  b._removeBuffAt(u, 0, false);
  add('buff.no-onRemove', removed);
  u.buffs.push(B.makeBuff({ key: 'k2', onRemove: () => { throw new Error('rm'); } }));
  b._removeBuffAt(u, 0, true);
  add('buff.onRemove-error', [removed, b.errorCount, b.errors.map((e) => e.label)]);
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 0), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
