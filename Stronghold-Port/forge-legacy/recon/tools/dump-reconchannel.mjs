// tools/dump-reconchannel.mjs
//
// server/match/match/reconChannel.js 的对拍：共享池的扣血/回血/去重回血、事件广播与分区收件箱、共享血池适配器。
// 用法：node tools/dump-reconchannel.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/reconchannel.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const R = await import('../reference/app/server/match/match/reconChannel.js');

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
  if (v instanceof Map) return canon([...v.entries()]);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const got = {};
const put = (name, value) => { got[name] = canon(value); };

const ch = new R.ReconChannel({
  areas: { p1: 0, p2: 1, p3: 1, bad: 1.5, neg: -2 },
  pools: { ama: { maxHp: 100 }, core: { maxHp: 50, hp: 20 }, zero: { maxHp: 0 }, nan: { maxHp: 'x' } },
});
const poolSnap = () => Object.fromEntries([...ch.pools.entries()].sort());
const queueSnap = () => Object.fromEntries([...ch.queues.entries()].map(([k, v]) => [k, v.map((e) => ({ kind: e.kind, data: e.data, area: e.area, seq: e.seq }))]).sort((a, b) => a[0] - b[0]));
const snap = () => ({ pools: poolSnap(), log: ch.log.map((e) => ({ kind: e.kind, data: e.data, area: e.area, seq: e.seq })), queues: queueSnap() });

put('ch.init', snap());
put('ch.areas', { p1: ch.areaOf('p1'), p3: ch.areaOf('p3'), zz: ch.areaOf('zz'), nil: ch.areaOf(null) });
put('ch.pool', { ama: ch.pool('ama'), core: ch.pool('core'), none: ch.pool('nope'), zero: ch.pool('zero'), nan: ch.pool('nan') });

put('ch.damage', [ch.damage('ama', 30), ch.damage('ama', 0), ch.damage('nope', 5), ch.damage('ama', 80), ch.damage('ama', 1)]);
put('ch.afterDamage', snap());
put('ch.setHp', [ch.setHp('core', 999), ch.setHp('core', -5), ch.setHp('core', NaN), ch.setHp('nope', 5)]);
put('ch.heal', [ch.heal('core', 10), ch.heal('core', 999), ch.heal('ama', 5), ch.heal('nope', 5)]);
put('ch.afterHeal', snap());

put('ch.emit', (() => {
  ch.emit('ping');
  ch.emit('only1', { a: 1 }, 1);
  ch.emit('only9', null, 9);
  return snap();
})());
put('ch.drain1', ch.drain(1).map((e) => ({ kind: e.kind, data: e.data, area: e.area, seq: e.seq })));
put('ch.drain1b', ch.drain(1).length);
put('ch.drainBad', ch.drain('x').length);
put('ch.drain0', ch.drain(0).map((e) => e.kind));
put('ch.afterDrain', snap());

put('ch.healOnce', [ch.healOnce('core', 5, 10), ch.healOnce('core', 5, 10.2), ch.healOnce('core', 5, 11), ch.healOnce('core', 5, NaN), ch.healOnce('nope', 5, 1)]);
put('ch.afterHealOnce', snap());

// 共享血池适配器
const ch2 = new R.ReconChannel({ pools: { ama: { maxHp: 100, hp: 40 }, core: { maxHp: 10 } } });
const hits = [];
const bp = new R.ChannelBossPool(ch2, 'ama', { onHit: (pid, d) => hits.push([pid, d]) });
put('bp.init', { maxHp: bp.maxHp, hp: bp.hp });
put('bp.damage', [bp.damage('p1', 15), bp.damage('p2', 0), bp.damage(null, 10), bp.damage('p1', 999), bp.damage('p2', 1)]);
put('bp.after', { maxHp: bp.maxHp, hp: bp.hp, byPlayer: Object.fromEntries([...bp.byPlayer.entries()].sort()), hits, pools: Object.fromEntries([...ch2.pools.entries()].sort()) });
const missing = new R.ChannelBossPool(ch2, 'nope');
put('bp.missing', { maxHp: missing.maxHp, hp: missing.hp, damage: missing.damage('p1', 5) });

writeFileSync(OUT, JSON.stringify({ items: Object.keys(got).sort().map((name) => ({ name, want: got[name] })) }, null, 1));
console.log('wrote', OUT, Object.keys(got).length, 'items');
