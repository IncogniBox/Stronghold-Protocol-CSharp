// ai.js 的对拍基线：真 ai.js + 合成 Unit + 假 battle / 真 SkillRuntime。
// 用法：node tools/dump-ai.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as A from '../reference/app/server/sim/ai.js';
import * as T from '../reference/app/server/sim/targeting.js';
import * as B from '../reference/app/server/sim/buffs.js';
import { SkillRuntime } from '../reference/app/server/sim/skills.js';
import { Unit } from '../reference/app/server/sim/units.js';
import { COLS } from '../reference/app/server/sim/constants.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/ai.dump.json');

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

const mkUnit = (o = {}) => {
  const u = new Unit({
    id: o.id ?? 1, side: o.side ?? 'ally', kind: o.kind ?? (o.side === 'enemy' ? 'enemy' : 'op'),
    def: o.def ?? { id: 'u', name: 'U', dmgType: 'phys', rank: 'NORMAL' },
    defId: 'u', x: o.x ?? 3, y: o.y ?? 3, dir: 'RIGHT', motion: o.motion,
    base: {
      maxHp: 1000, atk: 100, def: 50, res: 10, aspd: 100, bat: 1.2, blockCnt: 1, moveSpeed: 1,
      massLevel: 2, spRecovery: 1, rangeRadius: 0, tauntLevel: 0, ...(o.base || {}),
    },
  });
  u.deployed = o.deployed !== false;
  if (o.hp !== undefined) u.hp = o.hp;
  if (o.profile) u.profile = o.profile;
  if (o.tileR !== undefined) u.tileR = o.tileR;
  if (o.tileC !== undefined) u.tileC = o.tileC;
  if (o.rangeKeys) {
    u.rangeKeys = o.rangeKeys;
    u.baseRangeKeys = o.baseRangeKeys ?? o.rangeKeys;
    u.rangeKeySet = new Set(o.rangeKeys);
  }
  if (o.spawnSeq !== undefined) u.spawnSeq = o.spawnSeq;
  if (o.deploySeq !== undefined) u.deploySeq = o.deploySeq;
  if (o.aggroSeq !== undefined) u.aggroSeq = o.aggroSeq;
  if (o.blocking) for (const e of o.blocking) { u.blocking.push(e); e.blockedBy = u; }
  if (o.buffs) for (const b of o.buffs) u.buffs.push(B.makeBuff(b));
  u.markDirty();
  return u;
};

function makeBattle(o = {}) {
  const ev = [], proj = [], status = [], heals = [], dmg = [], fx = [];
  const allies = o.allies ?? [];
  const enemies = o.enemies ?? [];
  const allyTargets = new Set(o.allyTargets ?? []);
  const dist = o.dist ?? new Map();
  const tileOf = (u) => u.tileR * COLS + u.tileC;
  const inKeys = (keys) => (keys instanceof Set ? keys : new Set(keys ?? []));
  const alive = (u) => u && u.alive && u.deployed && !u.hidden;
  const b = {
    time: o.time ?? 0, allyUnits: allies, enemies,
    _hooks: o.hooks ?? {}, _attackSeq: 0, _attackCommit: null, _fearSeq: 0,
    _allyTargets: allyTargets,
    _ev(e) { ev.push(e); },
    emit(n, c) {
      ev.push(['emit', n]);
      if (n === 'beforeAttack' && o.beforeAttack) o.beforeAttack(c);
      if (n === 'palsyTrigger' && o.palsyKeep) c.keep = true;
      return c;
    },
    _safe(fn, label) { try { return fn(); } catch { ev.push(['safeErr', label]); return undefined; } },
    fx(n, p) { fx.push([n, p]); },
    dealDamage(s, t, d) {
      dmg.push([s.id, t.id, d.amount, d.type, !!d.isAttack, !!d.isSplash, d.mul ?? 1, d.tags ?? [], d.attackId ?? 0]);
      t.hp -= d.amount;
      return d.amount;
    },
    heal(s, t, a) { heals.push([s.id, t.id, a]); t.hp = Math.min(t.s.maxHp, t.hp + a); return a; },
    applyStatus(t, k, st) { status.push([t.id, k, st?.duration ?? null]); },
    removeBuff(e, buff) { const i = e.buffs.indexOf(buff); if (i >= 0) e.buffs.splice(i, 1); ev.push(['rmBuff', e.id, buff.key]); },
    injuredAlliesInKeys(keys, healer, inc) {
      const out = [];
      if (!keys) return out;
      const set = inKeys(keys);
      for (const a of allies) {
        if (!alive(a) || a.kind === 'device') continue;
        if (!set.has(tileOf(a))) continue;
        if (a !== healer && a.s.flags.noHeal) continue;
        const injured = a.hp < a.s.maxHp - 1e-6;
        const elem = inc && (a.elem.burn + a.elem.neural + a.elem.necrosis + a.elem.apoptosis + a.elem.erosion) > 0;
        if (injured || elem) out.push(a);
      }
      out.sort((a, b2) => a.hpRatio - b2.hpRatio || a.deploySeq - b2.deploySeq);
      return out;
    },
    enemiesInKeys(keys, attacker, profile) {
      const out = [];
      if (!keys) return out;
      const set = inKeys(keys);
      for (const e of enemies) {
        if (!alive(e)) continue;
        if (!set.has(tileOf(e))) continue;
        if (!T.canTargetEnemy(attacker, e, profile)) continue;
        out.push(e);
      }
      return out;
    },
    blockedTargets(u, profile) { return u.blocking.filter((e) => e.alive && T.canTargetEnemy(u, e, profile)); },
    allyTargetsInKeys(keys, attacker) {
      if (!allyTargets.size || !keys) return [];
      const set = inKeys(keys);
      return [...allyTargets].filter((a) => alive(a) && set.has(tileOf(a)));
    },
    alliesInRadius(x, y, r) { return allies.filter((a) => alive(a) && Math.hypot(a.x - x, a.y - y) <= r + 0.25 + 1e-9); },
    foesInRadius(x, y, r) { return enemies.filter((e) => alive(e) && Math.hypot(e.x - x, e.y - y) <= r + 0.1 + 1e-9); },
    enemiesInRadius(x, y, r) { return enemies.filter((e) => alive(e) && Math.hypot(e.x - x, e.y - y) <= r + 1e-9); },
    isAllyTarget(u) { return allyTargets.has(u); },
    _checkBlock() { return false; },
    _unblock() {}, _setHidden(e, h) { e.hidden = h; }, _cutAttackStand() {}, _stealthSwitch() {}, leak() {},
    _refreshRange() {}, rangeChanged() { return false; },
    addProjectile(p) {
      proj.push({ visual: p.visual ?? null, speed: p.speed, target: p.target?.id ?? null, from: p.from?.id ?? 'pt', source: p.source?.id ?? null });
      if (o.instantProjectiles !== false && p.onHit) p.onHit({ target: p.target, x: p.target?.x ?? 0, y: p.target?.y ?? 0 });
      return p;
    },
    remainingDistance(e) { return dist.get(e.id) ?? 0; },
  };
  return { b, rec: { ev, proj, status, heals, dmg, fx } };
}

const profSnap = (p) => ({
  isSkill: !!p.isSkill, dmgType: p.dmgType, atkScale: p.atkScale ?? null,
  heal: p.heal ? {
    mode: p.heal.mode ?? null, count: p.heal.count ?? null, falloff: p.heal.falloff ?? null,
    hpAtMost: p.heal.hpAtMost ?? null, elementHealRatio: p.heal.elementHealRatio ?? null,
    farMul: p.heal.farMul ?? null, nearDist: p.heal.nearDist ?? null,
  } : null,
  splashRadius: p.splashRadius ?? 0, splashScale: p.splashScale ?? 1, hits: p.hits ?? 1,
  hitDmgMul: p.hitDmgMul ?? 0, maxTargets: p.maxTargets ?? 0, priority: p.priority ?? null,
  allInRange: !!p.allInRange, canHitFly: !!p.canHitFly, groundOnly: !!p.groundOnly,
  skillDmgMul: p.skillDmgMul ?? 1, tags: p.tags ?? null, attack: p.attack ?? null, projectile: p.projectile ?? null,
  noAttack: !!p.noAttack, fortress: !!p.fortress, melee: p.melee ?? null, blockFree: !!p.blockFree,
});

// ---- 1. attackCountdown ----
for (const [cd, dt] of [[1, 0.5], [1 / 30, 1 / 30], [0.5, 1], [0, 1], [1e-10, 1e-9], [3, 1 / 3]]) {
  add('countdown.' + cd + '/' + dt, A.attackCountdown(cd, dt));
}

// ---- 2. compileRoute ----
{
  const route = {
    checkpoints: [
      { type: 'MOVE', pos: [3, 4] },
      { type: 'WAIT', time: 2.5 },
      { type: 'WAIT' },
      { type: 'DISAPPEAR' },
      { type: 'APPEAR', pos: [9, 9] },
      { type: 'MOVE', pos: [-1, 30] },
    ],
    end: [10, 4],
  };
  add('route.plain', A.compileRoute(route));
  add('route.rect', A.compileRoute(route, { r0: 2, r1: 8, c0: 1, c1: 12 }));
  add('route.empty', A.compileRoute({}, null));
}

// ---- 3. attackStand / windup ----
{
  const cases = [
    { def: { dmgType: 'phys', attackAnim: { dur: 1.2, hit: 0.4 } }, base: { bat: 1, aspd: 100 } },
    { def: { dmgType: 'phys', attackAnim: { dur: 1.0 } }, base: { bat: 1, aspd: 100 } },
    { def: { dmgType: 'phys' }, base: { bat: 1, aspd: 100 } },
    { def: { dmgType: 'phys', attackMoves: true, attackAnim: { dur: 1.0, hit: 0.2 } }, base: { bat: 1, aspd: 100 } },
    { def: { dmgType: 'phys', attackAnim: { dur: 1.0, hit: 0.5 } }, base: { bat: 2, aspd: 100 } },
    { def: { dmgType: 'phys', attackAnim: { dur: 1.0, hit: 9 } }, base: { bat: 1, aspd: 100 } },
  ];
  for (let i = 0; i < cases.length; i++) {
    const e = mkUnit({ side: 'enemy', def: { id: 'e', name: 'E', dmgType: 'phys', ...cases[i].def }, base: cases[i].base });
    add('stand.' + i, A.attackStand(e));
    add('windup.' + i, A.attackWindup(e));
  }
  const e2 = mkUnit({ side: 'enemy', def: { id: 'e2', dmgType: 'phys', attackAnim: { dur: 1.0, hit: 0.5 } }, profile: { attackMoves: true } });
  add('stand.profile-moves', A.attackStand(e2));
}

// ---- 4. effectiveProfile ----
{
  const { b } = makeBattle();
  const spec = {
    kind: 'instant', spCost: 10, initSp: 10,
    attack: { dmgType: 'arts', atkScale: 2, splashRadius: 1.5, dmgMul: 3, hits: 2, maxTargets: 2, tags: ['x'], onHit: () => 1, onEachHit: () => 2 },
    targeting: { maxTargets: 3, priority: 'fly', allInRange: true, canHitFly: true, rangeGrid: [[0, 0]] },
  };
  const u = mkUnit({ profile: { dmgType: 'phys', atkScale: 1 } });
  const sk = new SkillRuntime(b, u, null, spec);
  u.skill = sk;
  sk.reset();
  add('prof.base', profSnap(A.effectiveProfile(u)));
  sk.activate();
  add('prof.override', profSnap(A.effectiveProfile(u)));
  add('prof.isSkill', A.effectiveProfile(u).isSkill);
  add('prof.has-onHit', typeof A.effectiveProfile(u).skillOnHit);
  add('prof.has-onEachHit', typeof A.effectiveProfile(u).skillOnEachHit);
  const u2 = mkUnit({ profile: { dmgType: 'phys' } });
  const sk2 = new SkillRuntime(b, u2, null, { kind: 'instant', spCost: 10, initSp: 10, attack: { dmgType: 'heal' } });
  u2.skill = sk2;
  sk2.reset(); sk2.activate();
  add('prof.heal-override', profSnap(A.effectiveProfile(u2)));
  const u3 = mkUnit({ profile: { dmgType: 'heal', heal: { mode: 'multi' } } });
  const sk3 = new SkillRuntime(b, u3, null, { kind: 'instant', spCost: 10, initSp: 10, attack: { dmgType: 'arts' } });
  u3.skill = sk3;
  sk3.reset(); sk3.activate();
  add('prof.heal-cleared', profSnap(A.effectiveProfile(u3)));
}

// ---- 5. acquireTargets ----
const rangeKeys = (xs) => xs.map((c) => 3 * COLS + c);
{
  const e1 = mkUnit({ id: 10, side: 'enemy', x: 4, y: 3, spawnSeq: 2 });
  const e2 = mkUnit({ id: 11, side: 'enemy', x: 5, y: 3, spawnSeq: 1 });
  const e3 = mkUnit({ id: 12, side: 'enemy', x: 9, y: 3 });
  const { b } = makeBattle({ enemies: [e1, e2, e3], dist: new Map([[10, 5], [11, 2], [12, 0]]) });
  const u = mkUnit({ rangeKeys: rangeKeys([4, 5]) });
  add('acq.normal', A.acquireTargets(b, u, { priority: 'boss' }).map((e) => e.id));
  add('acq.nearest', A.acquireTargets(b, u, { priority: 'nearest' }).map((e) => e.id));
  add('acq.allInRange', A.acquireTargets(b, u, { allInRange: true }).map((e) => e.id));
  add('acq.maxTargets', A.acquireTargets(b, u, { maxTargets: 1, priority: 'lowestHp' }).map((e) => e.id));
  add('acq.hitAllBlocked', A.acquireTargets(b, u, { hitAllBlocked: true }, 2).map((e) => e.id));
}
{
  // 阻挡 + 友方目标
  const e1 = mkUnit({ id: 20, side: 'enemy', x: 3, y: 5, spawnSeq: 1 });
  const dev = mkUnit({ id: 40, x: 4, y: 3 });
  const { b } = makeBattle({ enemies: [e1], allyTargets: [dev] });
  const u = mkUnit({ id: 1, rangeKeys: rangeKeys([4]), blocking: [e1] });
  add('acq.blocked', A.acquireTargets(b, u, {}).map((e) => e.id));
  add('acq.ally-extra', A.acquireTargets(b, u, {}).map((e) => e.id));
  add('acq.ally-all', A.acquireTargets(b, u, { allInRange: true }).map((e) => e.id));
}
{
  // 治疗：单/多/血量限制/元素
  const a1 = mkUnit({ id: 21, x: 4, y: 3, hp: 400, deploySeq: 2 });
  const a2 = mkUnit({ id: 22, x: 5, y: 3, hp: 600, deploySeq: 1 });
  const a3 = mkUnit({ id: 23, x: 6, y: 3, hp: 1000 });
  const { b } = makeBattle({ allies: [a1, a2, a3] });
  const u = mkUnit({ id: 1, rangeKeys: rangeKeys([4, 5, 6]) });
  const healProf = { dmgType: 'heal', heal: { mode: 'single' } };
  add('acq.heal-single', A.acquireTargets(b, u, healProf).map((a) => a.id));
  add('acq.heal-multi', A.acquireTargets(b, u, { dmgType: 'heal', heal: { mode: 'multi', count: 3 } }).map((a) => a.id));
  add('acq.heal-ratio', A.acquireTargets(b, u, { dmgType: 'heal', heal: { mode: 'single', hpAtMost: 0.5 } }).map((a) => a.id));
}
{
  // 要塞：阻挡时近战
  const e1 = mkUnit({ id: 30, side: 'enemy', x: 3, y: 5 });
  const { b } = makeBattle({ enemies: [e1] });
  const u = mkUnit({ id: 1, rangeKeys: rangeKeys([4]), blocking: [e1] });
  const prof = { fortress: true };
  const got = A.acquireTargets(b, u, prof);
  add('acq.fortress-block', [got.map((e) => e.id), prof._fortressMelee]);
}

// ---- 6. chainHealNext ----
{
  const a1 = mkUnit({ id: 51, x: 4, y: 3, hp: 500, aggroSeq: 2 });
  const a2 = mkUnit({ id: 52, x: 5, y: 4, hp: 500, aggroSeq: 5 });
  const a3 = mkUnit({ id: 53, x: 8, y: 8, hp: 100, aggroSeq: 9 });
  const { b } = makeBattle({ allies: [a1, a2, a3] });
  const src = mkUnit({ id: 50, x: 3, y: 3, hp: 500 });
  add('chain.next', A.chainHealNext(b, src, src, new Set([50])).id);
  add('chain.none', A.chainHealNext(b, src, a3, new Set([50, 53])));
}

// ---- 7. performAttack / resolveHit ----
{
  const e1 = mkUnit({ id: 60, side: 'enemy', x: 4, y: 3, hp: 5000 });
  const e2 = mkUnit({ id: 61, side: 'enemy', x: 4.5, y: 3, hp: 5000 });
  const { b, rec } = makeBattle({ enemies: [e1, e2] });
  const u = mkUnit({ id: 1, atk: 100 });
  A.performAttack(b, u, { dmgType: 'phys', atkScale: 1, hits: 1 }, [e1]);
  add('hit.basic', [null, rec]);
}
{
  const e1 = mkUnit({ id: 62, side: 'enemy', x: 4, y: 3, hp: 5000 });
  const e2 = mkUnit({ id: 63, side: 'enemy', x: 4.5, y: 3, hp: 5000 });
  const { b, rec } = makeBattle({ enemies: [e1, e2] });
  const u = mkUnit({ id: 1, atk: 100 });
  add('hit.splash', (A.performAttack(b, u, { dmgType: 'arts', atkScale: 2, splashRadius: 1, splashScale: 0.5, hits: 2, hitDmgMul: 0.5, onHitStatus: { key: 'burn', duration: 3 } }, [e1]), [null, rec]));
}
{
  const e1 = mkUnit({ id: 64, side: 'enemy', x: 4, y: 3, hp: 5000 });
  const e2 = mkUnit({ id: 65, side: 'enemy', x: 5, y: 3, hp: 5000 });
  const e3 = mkUnit({ id: 66, side: 'enemy', x: 6, y: 3, hp: 5000 });
  const { b, rec } = makeBattle({ enemies: [e1, e2, e3] });
  const u = mkUnit({ id: 1, atk: 100 });
  add('hit.chain', (A.performAttack(b, u, { dmgType: 'arts', chain: { count: 3, radius: 1.7, falloff: 0.2, sluggish: 2 } }, [e1]), [null, rec]));
}
{
  const e1 = mkUnit({ id: 67, side: 'enemy', x: 4, y: 3, hp: 5000 });
  const { b, rec } = makeBattle({ enemies: [e1], hooks: { beforeAttack: true }, beforeAttack: (c) => { c.targets = []; } });
  const u = mkUnit({ id: 1 });
  add('hit.cancelled', (A.performAttack(b, u, { dmgType: 'phys' }, [e1]), [null, rec]));
}
{
  // 治疗链
  const a1 = mkUnit({ id: 71, x: 4, y: 3, hp: 400, aggroSeq: 1 });
  const a2 = mkUnit({ id: 72, x: 5, y: 3, hp: 500, aggroSeq: 2 });
  const { b, rec } = makeBattle({ allies: [a1, a2] });
  const u = mkUnit({ id: 1, atk: 100 });
  add('heal.chain', (A.performAttack(b, u, { dmgType: 'heal', heal: { mode: 'chain', count: 2, falloff: 0.25 }, healScale: 2 }, [a1]), [null, rec]));
}

// ---- 8. enemyAttack ----
function enemyFixture(o = {}) {
  const e = mkUnit({
    id: o.id ?? 90, side: 'enemy', x: o.x ?? 4, y: o.y ?? 3,
    def: { id: 'e', name: 'E', dmgType: 'phys', applyWay: o.applyWay ?? 'MELEE', attackAnim: { dur: 1, hit: 0.5 }, ...(o.def || {}) },
    base: { atk: o.atk ?? 100, rangeRadius: o.rangeRadius ?? 0, bat: o.bat ?? 1, aspd: 100 },
    profile: o.profile,
  });
  e.atkCd = o.atkCd ?? 0;
  e.route = { legs: [{ t: 'wait', time: 999 }], legIdx: 0, pts: null, ptIdx: 0, waitLeft: null };
  return e;
}
{
  const e = enemyFixture();
  const bl = mkUnit({ id: 1, x: 4, y: 3 });
  e.blockedBy = bl;
  const { b, rec } = makeBattle({ allies: [bl] });
  add('enemy.melee-windup', (A.updateEnemy(b, e, 0.1), [null, e.atkCd, e.swing, rec]));
  add('enemy.melee-strike', (A.updateEnemy(b, e, 1), [null, e.atkCd, e.atkStandUntil, rec]));
}
{
  const e = enemyFixture({ profile: { noAttack: true } });
  const bl = mkUnit({ id: 1, x: 4, y: 3 });
  e.blockedBy = bl;
  const { b } = makeBattle({ allies: [bl] });
  add('enemy.noAttack', (A.updateEnemy(b, e, 0.1), [null, e.swing]));
}
{
  const e = enemyFixture({ x: 3, y: 3, rangeRadius: 2, atk: 50, applyWay: 'RANGED', def: { dmgType: 'arts' } });
  const a = mkUnit({ id: 2, x: 5, y: 3 });
  const { b, rec } = makeBattle({ allies: [a] });
  add('enemy.ranged', (A.updateEnemy(b, e, 0.01), [null, e.swing, rec]));
  add('enemy.ranged-strike', (A.updateEnemy(b, e, 1), [null, e.atkCd, rec]));
}
{
  const e = enemyFixture();
  const bl = mkUnit({ id: 1, x: 4, y: 3 });
  e.blockedBy = bl;
  const palsy = B.makeBuff({ key: 'palsy', stacks: 2, maxStacks: 3, status: 'palsy' });
  e.buffs.push(palsy);
  const { b, rec } = makeBattle({ allies: [bl] });
  add('enemy.palsy', (A.updateEnemy(b, e, 1), [null, e.atkCd, e.buffs.length, rec]));
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 0), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
