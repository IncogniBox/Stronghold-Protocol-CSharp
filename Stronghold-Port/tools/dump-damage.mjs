// tools/dump-damage.mjs
//
// 0.4 伤害管线对拍基线：server/sim/attack/*（calculation / helpers / hit / element / heal / transfer / effects）。
// 假 battle（只实现 attack 模块用到的面）+ 真 Unit。
// 用法：node tools/dump-damage.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as C from '../reference/app/server/sim/attack/calculation.js';
import * as HP from '../reference/app/server/sim/attack/helpers.js';
import * as HIT from '../reference/app/server/sim/attack/hit.js';
import * as EL from '../reference/app/server/sim/attack/element.js';
import * as HEAL from '../reference/app/server/sim/attack/heal.js';
import * as TR from '../reference/app/server/sim/attack/transfer.js';
import * as EF from '../reference/app/server/sim/attack/effects.js';
import * as ATT from '../reference/app/server/sim/attack.js';
import * as LEGACY from '../reference/app/server/sim/attack/legacy.js';
import * as B from '../reference/app/server/sim/buffs.js';
import { Unit } from '../reference/app/server/sim/units.js';
import { createRng } from '../reference/app/server/sim/rng.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/damage.dump.json');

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
  if (v instanceof Set) return '{"__set":[' + [...v].map(String).sort().map((x) => JSON.stringify(x)).join(',') + ']}';
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

function makeBattle() {
  const events = [], fx = [], statuses = [], pp = new Map();
  const battle = {
    time: 5, kind: 'normal', bossHitLimit: undefined, rng: createRng(1),
    _hooks: {}, _skills: { onDamaged(u) { events.push(['skillDamaged', u.id]); } },
    _ev(e) { events.push(e); },
    emit(n, c) { events.push(['emit', n]); },
    fx(n, p) { fx.push([n, p]); },
    _safe(fn) { return fn(); },
    _internalError() {},
    _pp(pid) { let v = pp.get(pid); if (!v) { v = { damageDealt: 0, bossDamage: 0, healingDone: 0 }; pp.set(pid, v); } return v; },
    addBuff(u, b) { const x = B.makeBuff(b); u.buffs.push(x); u.markDirty(); return x; },
    _removeBuffAt(u, i) { u.buffs.splice(i, 1); u.markDirty(); },
    applyStatus(t, k, o) { statuses.push([t.id, k, o ? { duration: o.duration ?? null, value: o.value ?? null, force: !!o.force } : null]); },
    kill(t) { t.alive = false; },
    _syncBossHp() {}, _internalError() {},
    // 0.4 battle/combat.js：单参 = attack.dealDamage(request)，三/四参 = legacyDamage
    dealDamage(source, target, dmg, opts) {
      try { return arguments.length === 1 ? ATT.dealDamage(this, source) : LEGACY.legacyDamage(this, source, target, dmg, opts); }
      catch (e) { this._internalError('dealDamage', e); return 0; }
    },
    resolve(s, t, d) { return HIT.resolveDamage(this, { source: s, credit: s, target: t, dmg: HP.makeDamageInfo(d) }); },
    record() {
      return { events, fx, statuses, pp: [...pp.entries()].map(([k, v]) => [k, v]) };
    },
  };
  return battle;
}

const mkUnit = (o = {}) => {
  const u = new Unit({
    id: o.id ?? 1, side: o.side ?? 'ally', kind: o.kind ?? 'op',
    def: o.def ?? { id: 'u', name: 'U', dmgType: 'phys', rank: 'NORMAL', epResistance: 0, epDamageResistance: 0 },
    defId: 'u', x: o.x ?? 3, y: o.y ?? 3, dir: 'RIGHT',
    base: o.base ?? { maxHp: 1000, atk: 100, def: 50, res: 10, aspd: 100, bat: 1.2, blockCnt: 1, moveSpeed: 1, massLevel: 2, spRecovery: 1 },
  });
  u.deployed = true;
  return u;
};
const buffState = (u) => u.buffs.map((b) => ({
  key: b.key, stacks: b.stacks, maxStacks: b.maxStacks, duration: b.duration, timeLeft: b.timeLeft,
  mods: b.mods, flags: b.flags, shield: b.shield, shieldHits: b.shieldHits, shieldType: b.shieldType,
  visible: b.visible, status: b.status,
}));
const snap = (u) => ({
  hp: u.hp, alive: u.alive, hpRatio: u.hpRatio, elem: u.elem, buffs: buffState(u),
  stats: { dmg: u.stats.dmg, taken: u.stats.taken, heal: u.stats.heal, elem: u.stats.elem ?? 0 },
});

const dump = {
  makeDamageInfo: [
    {}, { amount: 100 }, { amount: '50', type: 'arts' }, { amount: 10, type: 'true', canDodge: true, tags: ['x'] },
    { amount: 10, type: 'element', element: 'burn', sourceless: true, ignoreSleep: 1 },
    { amount: 10, type: 'true' }, { amount: 10, type: 'elemental', dodgeMode: 'ignore' },
    { amount: 10, type: 'arts', attackType: 'ADDITION', applyWay: 'ALL', isSplash: true, calculation: 'resolved' },
    { amount: 10, ignoreCancelReasons: ['dodge', 'block'], origin: { src: 1 }, isAttack: true },
  ].map((d) => canon(HP.makeDamageInfo(d))),
  periodic: canon(HP.periodicDamage(60)),
  isHpLoss: [{ tags: ['hpLoss'] }, { tags: [] }, null].map((d) => HP.isHpLoss(d)),
  helpers: {
    applyWay: [{}, { isAttack: true }, { isProjectile: true }, { applyWay: 'ALL', isAttack: true }].map((d) => HP.damageApplyWay(d)),
    attackType: [{}, { isSplash: true }, { tags: ['dot'] }, { tags: ['necrosis'] }, { attackType: 'ADDITION', isSplash: true }].map((d) => HP.damageAttackType(d)),
    dodgeMode: [{}, { canDodge: false }, { dodgeMode: 'uncancellable' }, { dodgeMode: 'ignore' },
      { ignoreCancelReasons: ['dodge'] }, { canDodge: false, ignoreCancelReasons: ['dodge'] }].map((d) => HP.damageDodgeMode(d)),
    ignores: [{}, { dodgeMode: 'ignore' }, { canDodge: false }, { ignoreCancelReasons: ['dodge'] }, { ignoreCancelReasons: ['block'] }]
      .map((d) => [HP.ignoresDamageCancellation(d, 'dodge'), HP.ignoresDamageCancellation(d, 'block')]),
    cancel: [
      { dodgeMode: 'uncancellable', ignoreCancelReasons: ['miss'] },
      {},
    ].map((d) => {
      const a = { ...d }; const r1 = [HP.cancelDamage(a, 'miss'), a.missed ?? null, a.cancel ?? null];
      const b = { ...d }; const r2 = [HP.cancelDamage(b, 'dodge'), b.missed ?? null, b.cancel ?? null];
      const c = { ...d }; const r3 = [HP.cancelDamage(c, 'block'), c.missed ?? null, c.cancel ?? null];
      return [r1, r2, r3];
    }),
    hasHp: [null, { alive: true, hp: 1 }, { alive: true, hp: 0 }, { alive: false, hp: 5 }, { alive: true, hp: 1, bossPool: { hp: 0 } }]
      .map((u) => HP.hasHp(u)),
    sleep: [
      [{ s: { flags: { sleep: true } } }, { profile: { hitSleep: false } }, {}],
      [{ s: { flags: { sleep: true } } }, { profile: { hitSleep: true } }, {}],
      [{ s: { flags: { sleep: true } } }, null, { ignoreSleep: true }],
      [{ s: { flags: {} } }, null, {}],
    ].map(([t, s, d]) => HP.sleepBlocks(t, s, d)),
    liftoff: [
      [{ s: { flags: { liftoff: true } } }, { side: 'enemy', isFlying: false }, {}],
      [{ s: { flags: { liftoff: true } } }, { side: 'ally', isFlying: false }, {}],
      [{ s: { flags: { liftoff: true } } }, { side: 'enemy', isFlying: true }, {}],
      [{ s: { flags: { liftoff: true } } }, { side: 'enemy', isFlying: false }, { ignoreSelect: true }],
    ].map(([t, s, d]) => HP.liftoffEvades(t, s, d)),
  },
  calculation: (() => {
    const ts = { def: 200, res: 30, artsAttackAddition: 25, dmgTakenMul: 1.5, physTakenMul: 0.8, artsTakenMul: 1.2,
      elementalTakenMul: 0.9, trueTakenMul: 1.1 };
    const ss = { defIgnorePct: 0.2, defIgnoreFlat: 50, resIgnorePct: 0.1, resIgnoreFlat: 5, dmgDealtMul: 1.3, physDealtMul: 0.9, artsDealtMul: 1.4 };
    const target = { def: { epDamageResistance: 35 } };
    const dmg = { amount: 1000, mul: 1.2, defIgnorePct: 0.1, defIgnoreFlat: 10, resIgnorePct: 0.05, resIgnoreFlat: 2 };
    const types = ['phys', 'arts', 'true', 'elemental'];
    return {
      attackInput: [C.attackInput(100, 'arts', ts), C.attackInput(100, 'phys', ts), C.attackInput(100, 'arts', {})],
      expected: types.map((t) => C.officialExpectedAmount({ ...dmg, type: t }, t, ts, target)),
      base: types.map((t) => C.calculateBaseDamage({ ...dmg, type: t }, t, ts, ss, target)),
      baseNoSrc: types.map((t) => C.calculateBaseDamage({ ...dmg, type: t }, t, ts, null, target)),
      baseResolved: types.map((t) => C.calculateBaseDamage({ ...dmg, type: t, calculation: 'resolved' }, t, ts, ss, target)),
      estimate: types.map((t) => C.estimateTargetDamage(500, t, ts)),
      estimateNeg: [C.estimateTargetDamage(-5, 'phys', ts), C.estimateTargetDamage(NaN, 'phys', ts)],
    };
  })(),
  mitigate: (() => {
    const ts = { def: 200, res: 30 };
    const out = [];
    for (const [amount, type, ign] of [[1000, 'phys', {}], [1000, 'arts', {}], [1000, 'true', {}], [1000, 'elemental', { elementalRes: 40 }],
      [1000, 'phys', { defIgnoreFlat: 500 }], [1000, 'arts', { resIgnorePct: 0.5 }], [10, 'phys', { defIgnorePct: 1 }],
      [1000, 'elemental', { elementalRes: 100 }], [1000, 'elemental', { elementalRes: -5 }]]) {
      out.push({ amount, type, ign, v: C.mitigate(amount, type, ts, ign) });
    }
    return out.map(canon);
  })(),
  transfer: (() => {
    const ctx = { amount: 100, dmg: { tags: ['x'] } };
    const calls = [];
    const rets = [
      TR.reserveTransfer(ctx, 0.4, 'a', (amt, tags) => calls.push(['a', amt, tags])),
      TR.reserveTransfer(ctx, 0.3, 'b', (amt, tags) => calls.push(['b', amt, tags])),
      TR.reserveTransfer(ctx, 0.5, 'a', () => calls.push(['dup'])),
      TR.reserveTransfer(ctx, 0, 'c', () => calls.push(['zero'])),
    ];
    const before = ctx.amount;
    const b = makeBattle();
    TR.applyTransfers(b, ctx);
    return {
      rets, before, after: ctx.amount,
      entries: ctx.transfers.entries.map((e) => [e.amount, e.tag]),
      calls,
    };
  })(),
  mark: [[100, 50], [149, 100], [150, 100], [0, 0], [NaN, 10]].map(([a, e]) => HIT.officialDamageMark(a, e)),
  cases: [],
};

// 伤害管线用例（0.4 resolveDamage 走 ctx）
const cases = [];
{
  const b = makeBattle(); const t = mkUnit({ side: 'enemy', kind: 'enemy' });
  const got = b.resolve(mkUnit({ id: 2 }), t, { amount: 300, type: 'phys' });
  cases.push({ name: 'phys', dealt: got, snap: snap(t), rec: b.record() });
}
{
  const b = makeBattle(); const t = mkUnit({ side: 'enemy', kind: 'enemy' });
  const got = b.resolve(mkUnit({ id: 2 }), t, { amount: 300, type: 'arts' });
  cases.push({ name: 'arts', dealt: got, snap: snap(t), rec: b.record() });
}
{
  const b = makeBattle(); const t = mkUnit({ side: 'enemy', kind: 'enemy' });
  const got = b.resolve(mkUnit({ id: 2 }), t, { amount: 300, type: 'true', canDodge: false });
  cases.push({ name: 'true', dealt: got, snap: snap(t), rec: b.record() });
}
{
  const b = makeBattle(); const t = mkUnit({ side: 'enemy', kind: 'enemy' });
  t.buffs.push(B.makeBuff({ key: 'sh', shield: 100 }));
  t.markDirty();
  const got = b.resolve(mkUnit({ id: 2 }), t, { amount: 300, type: 'true', canDodge: false });
  cases.push({ name: 'shield', dealt: got, snap: snap(t), rec: b.record() });
}
{
  const b = makeBattle(); const t = mkUnit({ side: 'enemy', kind: 'enemy' });
  t.hp = 50;
  const got = b.resolve(mkUnit({ id: 2 }), t, { amount: 300, type: 'true', canDodge: false });
  cases.push({ name: 'fatal', dealt: got, snap: snap(t), rec: b.record() });
}
{
  const b = makeBattle(); const t = mkUnit({ side: 'enemy', kind: 'enemy' });
  t.buffs.push(B.makeBuff({ key: 'inv', flags: { invulnerable: true } })); t.markDirty();
  const got = b.resolve(mkUnit({ id: 2 }), t, { amount: 300, type: 'phys' });
  cases.push({ name: 'invuln', dealt: got, snap: snap(t), rec: b.record() });
}
{
  const b = makeBattle(); const t = mkUnit({ side: 'enemy', kind: 'enemy' });
  t.buffs.push(B.makeBuff({ key: 'sl', flags: { sleep: true } })); t.markDirty();
  const got = b.resolve(mkUnit({ id: 2 }), t, { amount: 300, type: 'phys' });
  cases.push({ name: 'sleep', dealt: got, snap: snap(t), rec: b.record() });
}
{
  const b = makeBattle(); const t = mkUnit({ side: 'enemy', kind: 'enemy' });
  t.buffs.push(B.makeBuff({ key: 'hc', flags: { hitCount: true } })); t.markDirty();
  const got = b.resolve(mkUnit({ id: 2 }), t, { amount: 300, type: 'true', canDodge: false });
  cases.push({ name: 'hitCount', dealt: got, snap: snap(t), rec: b.record() });
}

// 元素：填满 -> 爆发
for (const el of ['burn', 'neural', 'apoptosis', 'erosion', 'necrosis']) {
  for (const side of ['enemy', 'ally']) {
    const b = makeBattle();
    const t = mkUnit({ side, kind: side === 'ally' ? 'op' : 'enemy' });
    const got = b.resolve(mkUnit({ id: 2 }), t, { amount: 2000, type: 'element', element: el, mul: 1 });
    cases.push({ name: 'elem-' + el + '-' + side, dealt: got, snap: snap(t), rec: b.record(), view: EL.elementView(t, 5) });
  }
}
// 元素冷却期间不再累积
{
  const b = makeBattle(); const t = mkUnit({ side: 'enemy', kind: 'enemy' });
  b.resolve(mkUnit({ id: 2 }), t, { amount: 2000, type: 'element', element: 'burn' });
  const got = b.resolve(mkUnit({ id: 2 }), t, { amount: 2000, type: 'element', element: 'burn' });
  cases.push({ name: 'elemLock', dealt: got, snap: snap(t), rec: b.record(), view: EL.elementView(t, 5) });
}
// 治疗
{
  const b = makeBattle(); const s = mkUnit({ id: 2 }); const t = mkUnit({ id: 3 }); t.hp = 400;
  const got = HEAL.heal(b, s, t, 300);
  cases.push({ name: 'heal', got, snap: snap(t), rec: b.record() });
}
{
  const b = makeBattle(); const s = mkUnit({ id: 2 }); const t = mkUnit({ id: 3 }); t.hp = 900;
  const got = HEAL.heal(b, s, t, 300, { overheal: true });
  cases.push({ name: 'overheal', got, snap: snap(t), rec: b.record() });
}
{
  const b = makeBattle(); const s = mkUnit({ id: 2 }); const t = mkUnit({ id: 3 }); t.hp = 400;
  t.buffs.push(B.makeBuff({ key: 'nh', flags: { noHeal: true } })); t.markDirty();
  const got = HEAL.heal(b, s, t, 300);
  cases.push({ name: 'noHeal', got, snap: snap(t), rec: b.record() });
}
{
  const b = makeBattle(); const t = mkUnit({ id: 3 }); t.hp = 400;
  const got = HEAL.heal(b, t, t, 300);
  cases.push({ name: 'selfHeal', got, snap: snap(t), rec: b.record() });
}

dump.cases = cases.map((c) => ({
  name: c.name,
  dealt: c.dealt,
  got: c.got,
  view: c.view === undefined ? undefined : canon(c.view),
  snap: canon(c.snap),
  rec: canon(c.rec),
}));

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify(dump), 'utf8');
console.log('wrote', OUT, 'cases', dump.cases.length);
