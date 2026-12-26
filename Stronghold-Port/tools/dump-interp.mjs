// tools/dump-interp.mjs
//
// public/js/render/interp.js（SnapshotBuffer 快照插值 + 事件队列）的逐位基线。
// 用合成快照/事件跑固定 op 序列，记录每一步的返回值（push/update/sample/take/down 等）。
// C# 复算同一 op 序列必须完全一致。
// 用法：node tools/dump-interp.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/interp.dump.json');

const origError = console.error;
console.error = () => {};
const { SnapshotBuffer } = await import('../reference/app/public/js/render/interp.js');
console.error = origError;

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
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

/** 把 sample() 的 Map 变成稳定排序的数组，输出可比较的字段。 */
function sampleOut(map) {
  const ids = [...map.keys()].sort((a, b) => String(a).localeCompare(String(b), 'en-US'));
  return ids.map((id) => {
    const o = map.get(id);
    return {
      id, x: o.x, y: o.y, hp: o.hp, maxHp: o.maxHp, sp: o.sp, spMax: o.spMax,
      flags: o.flags, anim: o.anim, vx: o.vx, vy: o.vy, seen: o.seen,
      el: o.el ?? null, elFill: o.elFill, elUntil: o.elUntil, elDur: o.elDur,
      ammo: o.ammo ?? null, wolves: o.wolves ?? null, coins: o.coins ?? null,
      energy: o.energy ?? null, charges: o.charges ?? null, layers: o.layers, neg: o.neg,
    };
  });
}

function runOps(ops, options) {
  const buf = new SnapshotBuffer(options);
  const out = [];
  for (const op of ops) {
    switch (op.op) {
      case 'push': out.push({ ok: buf.push(op.snap, op.now), renderT: Number.isFinite(buf.renderT) ? buf.renderT : null, rate: buf.rate, size: buf.size }); break;
      case 'pushEvents': out.push({ added: buf.pushEvents(op.evs, op.now, op.t), n: buf.events.length }); break;
      case 'update': out.push({ renderT: buf.update(op.now) }); break;
      case 'sample': out.push({ units: sampleOut(buf.sample(op.time)) }); break;
      case 'take': out.push({ evs: buf.takeEvents(op.time, [], op.drop ?? null) }); break;
      case 'down': out.push({ down: buf.downAt(op.time) ?? null }); break;
      case 'next': out.push({ t: Number.isFinite(buf.nextSnapT(op.time)) ? buf.nextSnapT(op.time) : null }); break;
      case 'snapNewest': out.push({ renderT: buf.snapToNewest() }); break;
      case 'flush': out.push({ evs: buf.flushEvents() }); break;
      case 'upcoming': {
        const seen = [];
        buf.forEachUpcoming(op.from, op.to, (ev, t) => seen.push({ t, ev }));
        out.push({ evs: seen });
        break;
      }
      default: out.push({ unknown: op.op });
    }
  }
  return out;
}

// ---- 场景 A：移动 / 掉血 / 中途生成 / 死亡（正常 20Hz 快照、2× 游戏时间） ----
function scenarioA() {
  const ops = [];
  const snap = (i) => {
    const t = Math.round(i * 100 * 10) / 1000 / 10; // 0.1 步进
    const units = [
      [1, 1 + i * 0.1, 5, 100, 100, 1, 2, 0, 1],
      [2, 8, 5, Math.max(0, 100 - i * 3), 100, 0, 3, 0, 0],
    ];
    if (i >= 20) units.push([3, 3, 9, 50, 50, 0, 1, 0, 6]);
    if (i >= 30) units[1] = [2, 8, 5, 0, 100, 0, 0, 0, 4];
    if (i >= 33) units.splice(1, 1);
    const s = { t, units };
    if (i >= 10 && i < 20) s.elem = [[1, 'burn', 0.5, t + 3, 4]];
    if (i % 5 === 0) s.ammo = [[1, 3, 5]];
    return s;
  };
  for (let i = 0; i < 40; i++) {
    ops.push({ op: 'push', snap: snap(i), now: i * 0.05 });
    if (i === 0) continue;
    ops.push({ op: 'update', now: i * 0.05 + 0.01 });
    if (i % 4 === 0) ops.push({ op: 'sample' });
    if (i === 5) ops.push({ op: 'pushEvents', evs: [['dmg', 1, 7], ['atk', 1, 2, 'arrow']], now: 0.25, t: 0.55 });
    if (i === 12) ops.push({ op: 'take', time: 0.6 });
    if (i === 18) ops.push({ op: 'pushEvents', evs: [['fx', 'hit', 1, 2, { id: 3, form: 'alt' }], ['heal', 2, 4]], now: 0.9, t: 1.2 });
    if (i === 25) ops.push({ op: 'take', time: 1.5, drop: 0.8 });
    if (i === 30) ops.push({ op: 'down', time: 3.0 });
    if (i === 33) ops.push({ op: 'sample' });
    if (i === 36) ops.push({ op: 'next', time: 2.5 });
  }
  ops.push({ op: 'sample', time: 4.2 });
  return ops;
}

// ---- 场景 B：stand / standCut / 元素 / 徽章 / 复活槽 ----
function scenarioB() {
  const ops = [];
  const mk = (t, extra = {}) => ({ t, units: [[1, 5, 5, 80, 100, 0, 0, 0, 1], [2, 6, 5, 60, 100, 0, 0, 1, 0], [7, 9, 9, 10, 20, 0, 0, 0, 0]], ...extra });
  const extra1 = {
    stand: [[2, 1.4]], standCut: [[7, 0.5]], elem: [[1, 'neural', 0.7, 2.5, 3]],
    ammo: [[1, 2, 3]], wolves: [[2, 1, 3]], neg: [[7, 0.5]], layers: [[1, 2]],
    charges: [[2, 1, 2]], coins: [[1, 4, 9]], energy: [[2, 1, 9]],
    down: [[9, 12.5, 3.2, 1, 4, 6], [10, 13, 1, 0]],
  };
  ops.push({ op: 'push', snap: mk(1.0, extra1) });
  ops.push({ op: 'update', now: 0.1 });
  ops.push({ op: 'sample', time: 1.05 });
  ops.push({ op: 'sample', time: 1.2 });
  ops.push({ op: 'push', snap: mk(1.2, { standCut: [[2, 1.1]], down: [[9, 12.5, 3.2, 1, 4, 6]] }), now: 0.1 });
  ops.push({ op: 'sample', time: 1.1 });
  ops.push({ op: 'down', time: 1.1 });
  ops.push({ op: 'down', time: -1 });
  ops.push({ op: 'push', snap: mk(1.4), now: 0.2 });
  ops.push({ op: 'sample', time: 1.3 });
  ops.push({ op: 'next', time: 1.25 });
  ops.push({ op: 'upcoming', from: 1.0, to: 2.0 });
  ops.push({ op: 'snapNewest' });
  ops.push({ op: 'sample' });
  return ops;
}

// ---- 场景 C：乱序 / 重复 / 重置 / 队列满 ----
function scenarioC() {
  const ops = [];
  const mk = (t, x = 1) => ({ t, units: [[1, x, 1, 10, 10, 0, 0, 0, 0]] });
  ops.push({ op: 'push', snap: mk(1.0), now: 0 });
  ops.push({ op: 'push', snap: mk(0.9, 2), now: 0.05 });
  ops.push({ op: 'push', snap: mk(1.0, 3), now: 0.1 });
  ops.push({ op: 'push', snap: mk(1.2, 4), now: 0.15 });
  ops.push({ op: 'update', now: 0.2 });
  ops.push({ op: 'sample' });
  const evs = [];
  for (let i = 0; i < 6500; i++) evs.push(['dmg', 1, i]);
  evs.push(['fx', 'boom', 0, 0, { id: 1, form: 'alt' }]);
  ops.push({ op: 'pushEvents', evs, now: 0.3, t: 1.1 });
  ops.push({ op: 'take', time: 1.05 });
  ops.push({ op: 'push', snap: mk(-9, 5), now: 0.4 });
  ops.push({ op: 'update', now: 0.5 });
  ops.push({ op: 'sample' });
  ops.push({ op: 'flush' });
  return ops;
}

// ---- 场景 D：外推保护（最后一张快照后继续走，碰到 cap 冻结） ----
function scenarioD() {
  const ops = [];
  ops.push({ op: 'push', snap: { t: 1.0, units: [[1, 1, 1, 10, 10, 0, 0, 0, 1]] }, now: 0 });
  ops.push({ op: 'push', snap: { t: 1.2, units: [[1, 1.2, 1, 10, 10, 0, 0, 0, 1]] }, now: 0.1 });
  ops.push({ op: 'update', now: 0.2 });
  ops.push({ op: 'sample' });
  ops.push({ op: 'update', now: 0.4 });
  ops.push({ op: 'sample' });
  ops.push({ op: 'update', now: 1.0 });
  ops.push({ op: 'sample' });
  return ops;
}

const cases = [
  ['interp.move', scenarioA(), {}],
  ['interp.stand', scenarioB(), { delay: 0.05, rate: 2 }],
  ['interp.reset', scenarioC(), { keep: 0.5 }],
  ['interp.extrapolate', scenarioD(), { delay: 0, rate: 2, maxExtrapolate: 0.12 }],
];

for (const [name, ops, options] of cases) {
  add(name, runOps(ops, options), { ops, options });
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
