// tools/dump-vfx-funnelfx.mjs
//
// public/js/render/vfx/funnelfx.js：FunnelFx 用假接线跑 ops，记录 playOn / spawn / fly / stop / kill。
// 用法：node tools/dump-vfx-funnelfx.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxfunnelfx.dump.json');

const F = await import('../reference/app/public/js/render/vfx/funnelfx.js');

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
  if (v instanceof Set) return canon({ __set: [...v] });
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

const IDX = {
  prefabs: { idleA: { follow: 1 }, idleB: { follow: 2 }, idleC: {}, idleBad: { follow: '1' } },
  projectiles: {
    p1: {
      main: 'Main_FX', onHit: ['hit_a', null, 'Hit_B'],
      behaviours: [
        { class: 'SequenceEffectBehaviour', fields: {
          _effectGroups: [{ effectsWhenHit: ['g1', 'g2'] }, { effectsWhenHit: [] }, { effectsWhenHit: ['g3', null] }],
          _enableOverloadEffect: true, _overloadGroups: [{ effectsWhenHit: ['og1'] }],
        } },
        { class: 'AttachToTarget', fields: { _delayAfterReached: true, _delayTime: 0.5 } },
      ],
      effects: ['pe1'],
    },
    p2: {
      main: 'm2', movement: true, effects: ['pe2'],
      behaviours: [
        { class: 'AdvancedMovement', fields: { _useDynamicSpeed: true, _speed: 2, _deltaSpeedPerSec: 3, _finalSpeed: 6, _awayFromSourceAsDirection: true } },
        { class: 'HoveringInPlaceMovement', fields: { _radius: 1.5, _speed: 0.4 } },
        { class: 'XMovementSwitchController', fields: { _randomOffsetMax: [0.75, 0.2], _traceTargetBuff: { overrideEffectKey: 'Trace_FX' } } },
      ],
    },
    p2_attach: {
      onHit: ['att_hit'],
      behaviours: [
        { class: 'AttachToTarget', fields: { _delayAfterReached: false } },
        { class: 'SequenceEffectBehaviour', fields: { _effectGroups: [{ effectsWhenHit: ['dh1', 'dh2'] }] } },
        { class: 'Other', fields: { _actionController: { _extraBuffsInTheEnd: [{ overrideEffectKey: 'Latch_FX' }] } } },
      ],
      effects: ['att_pe'],
    },
    body: { main: 'Body', effects: ['body_pe'] },
    'p3_attach': { onHit: ['x'] },
  },
  units: {
    u1: {
      modes: [
        { name: 'S2', attack: { class: 'MultiFunnelsNormalAttack', projectileKey: 'Body', abilities: [
          { node: 'a1', mount: 'SPECIAL_1', projectileKey: 'p1', emitters: [{ class: 'FunnelEffectEmitter',
            idleEffect: ['IdleA'], useIdleBackEffect: true, idleBackEffect: ['idleC'], useOverloadEffect: true,
            overloadIdleEffect: ['OgIdle'], appearEffect: ['Ap'], disappearEffect: ['Dis'] }] },
          { node: 'a2', mount: 'SPECIAL_2', projectileKey: 'nope' },
        ] } },
        { name: 'S3', attack: { class: 'NormalAttack', abilities: [] } },
      ],
      abilities: [
        { name: 'shot', class: 'MultiFunnelNormalAttack', node: 'g1', modes: [], mount: 'SPECIAL_0', projectileKey: 'P3',
          abilities: [{ class: 'MultiFunnelNormalAttack', mount: 'SPECIAL_1', projectileKey: 'p2' }],
          uses: [
            { list: 'cast', keys: ['Cast_A', null], startEvent: 'ON_CAST_START' },
            { list: 'cast', keys: ['cast_b'], oneshot: false },
            { list: 'other', keys: ['skip'] },
          ] },
        { name: 'idle', kind: 'general', when: 'passive', class: 'PassiveBuffAbility', node: 'IdleNode', modes: ['S2'],
          uses: [{ on: 'owner', role: 'loop', keys: ['idleA', 'idleBad', 'idleA'] }] },
        { name: 'dis', kind: 'general', when: 'passive', class: 'Whitw2Skill3FunnelRangedAttack', node: 'dn', modes: ['S3'],
          projectiles: ['p2', 'p2_attach', 'p3_attach', 'missing'],
          uses: [{ on: 'owner', role: 'loop', keys: ['start_fx'], life: { type: 'LIMITED', time: 2.5 } },
            { on: 'owner', role: 'start', keys: ['start2'] }, { on: 'enemy', role: 'loop', keys: ['skip2'] }] },
      ],
      skills: {
        s1: { abilities: [{ class: 'MultiFunnelNormalAttack', mount: 'SPECIAL_2', projectileKey: 'p1' }] },
        s2: { abilities: [{ class: 'NormalAttack', projectileKey: 'p1' }] },
        s3: { abilities: [{ class: 'MultiFunnelNormalAttack', mount: 'HEAD', projectileKey: 'missing' }] },
      },
    },
    u2: { modes: [], abilities: [{ name: 'shot2', class: 'MultiFunnelNormalAttack', abilities: [{ class: 'MultiFunnelNormalAttack', projectileKey: 'body' }] }] },
  },
};

const LIB = ['IdleA', 'idleC', 'OgIdle', 'Ap', 'Dis', 'idleA', 'idleBad', 'idleb', 'start_fx', 'start2',
  'Cast_A', 'cast_b', 'Trace_FX', 'Latch_FX', 'm2', 'p1', 'p2', 'dh1', 'dh2', 'hit_a', 'g1', 'g2', 'og1',
  'Main_FX', 'body_pe', 'pe1'];
const libSet = new Set(LIB.map((k) => k.toLowerCase()));

const DEFS = {
  dh1: { desc: { nodes: [{ behaviours: [{ class: 'FunnelHitEffect', fields: { _randomRange: [0.5, -0.25, 2] } }] }] } },
  dh2: { desc: { nodes: [{ behaviours: [{ class: 'FunnelHitEffect', fields: { _randomRange: [0, 0.3] } }] }] } },
  m2: { flipIfLeft: true },
  hit_a: { flipIfLeft: false },
};

const RECS = {
  u1: { dmgType: 'arts', bb: { 'attack@cnt': 2, 'attack@times': 1.5, 'attack@cnt2': 0 },
    skills: [{ index: 0, skillId: 's1', skillType: 'MANUAL', duration: 5 }] },
};
const mkView = (id, key, extra = {}) => ({
  id, key, info: { id, kind: 'operator', side: 'ally', recKey: key, skillIndex: 0 },
  x: 0, y: 0, dir: 'RIGHT', visFacing: 1, alive: true, mode: { name: 'S2' }, ...extra,
});
const VIEWS = {
  a1: mkView('a1', 'u1'),
  e1: { id: 'e1', isEnemy: true, alive: true, x: 2, y: 0 },
  e2: { id: 'e2', isEnemy: true, alive: true, x: 3, y: 1 },
};

const SPEC = {
  idx: IDX, lib: LIB, libSet: LIB, defs: DEFS, recs: RECS, views: VIEWS,
  skillOn: {}, skillIds: { a1: 's1' }, skillsFrame: 0,
  flightTimes: { ranged: 0.4, melee: 0.2 },
  ops: [
    { op: 'frame' },
    { op: 'skill', v: 'a1', on: true },
    { op: 'sync', views: ['a1'] },
    { op: 'attack', src: 'a1', tgt: 'e1', kind: 'ranged', time: 0 },
    { op: 'damage', v: 'e1', time: 0, type: 'arts' },
    { op: 'damage', v: 'e1', time: 0, type: 'arts' },
    { op: 'damage', v: 'e1', time: 0.5, type: 'arts' },
    { op: 'frame' },
    { op: 'sync', views: ['a1'], over: { a1: { mode: { name: 'S3' } } } },
    { op: 'simFx', kind: 'drones', x: 0, y: 0, extra: { id: 'a1', n: 2 } },
    { op: 'advance', dt: 0.5 },
    { op: 'sync', views: ['a1'], over: { a1: { mode: { name: 'S3' } } } },
    { op: 'simFx', kind: 'droneLock', x: 2, y: 0, extra: { src: 'a1', id: 'e1' } },
    { op: 'advance', dt: 1 },
    { op: 'sync', views: ['a1'], over: { a1: { mode: { name: 'S3' } } } },
    { op: 'simFx', kind: 'drone', x: 2, y: 0, extra: { id: 'a1' } },
    { op: 'advance', dt: 3 },
    { op: 'sync', views: ['a1'], over: { a1: { mode: { name: 'S3' } } } },
    { op: 'skill', v: 'a1', on: false },
    { op: 'sync', views: ['a1'], over: { a1: { mode: { name: 'S2' } } } },
    { op: 'skill', v: 'a1', on: true },
    { op: 'sync', views: ['a1'], over: { a1: { mode: { name: 'S2' } } } },
    { op: 'simFx', kind: 'drones', x: 0, y: 0, extra: { id: 'a1', n: 1 } },
    { op: 'simFx', kind: 'drone', x: 2.1, y: 0, extra: { id: 'a1' } },
    { op: 'simFx', kind: 'overload', x: 0, y: 0, extra: { id: 'a1' } },
    { op: 'frame' },
    { op: 'sync', views: ['a1'], over: { a1: { mode: { name: 'S2' } } } },
    { op: 'castStart', src: 'a1', tgt: 'e1', kind: 'ranged', info: { skip: 1, left: 2 } },
    { op: 'release', v: 'a1' },
    { op: 'keys', views: ['a1'] },
    { op: 'clear' },
  ],
};

const mkFake = (spec) => {
  const w = {
    idx: spec.idx,
    ofx: {
      active: true, time: 0, timers: [], tier: null,
      lib: { def: (k) => spec.defs?.[k], has: (k) => libSet.has(k) },
      ctx: { heightAt: (r, c) => (r === 0 && c === 0 ? 0.4 : 0) },
      spawn: (k, p, o) => {
        const track = o?.track ? runTrack(o.track) : null;
        w.spawns.push({ k, pos: p.pos, groundZ: p.groundZ, loop: !!o?.loop, important: !!o?.important, track });
        return handle();
      },
    },
    opts: { record: (info) => spec.recs?.[info.recKey] ?? null },
    skills: {
      frame: spec.skillsFrame || 0,
      state(v) { return { on: !!spec.skillOn[v?.id] }; },
      of(v) { return v?.id && spec.skillIds[v.id] != null ? { skillId: spec.skillIds[v.id] } : null; },
    },
    unitKeyOf(v) { return v?.key ?? null; },
    fxKey(key, v) { return spec.fxKeys?.[key] ?? (libSet.has(key) ? key : null); },
    unitOf(v) { return v; },
    mode(u, v) { return v?.mode ?? null; },
    pose(v) { return v; },
    skinFor(v) { return null; },
    view(id) { return spec.views[id] ?? null; },
    playOn(k, v, o) {
      const track = o?.track ? runTrack(o.track) : null;
      w.plays.push({ key: k, id: v?.id ?? null, o: {
        follow: o?.follow ?? null, loop: o?.loop ?? null, important: o?.important ?? null,
        skip: o?.skip ?? null, flipFrom: o?.flipFrom?.id ?? null, fxOwner: o?.fxOwner?.id ?? null, track,
      } });
      return handle();
    },
    _flightTime(src, tgt, kind) { w.flights.push({ src: src?.id ?? null, tgt: tgt?.id ?? null, kind }); return spec.flightTimes?.[kind] ?? 0.2; },
    _fly(proj, src, tgt, kind, time, o) { w.flys.push({ src: src?.id ?? null, tgt: tgt?.id ?? null, kind, time, mount: o?.mount ?? null }); },
  };
  function handle() {
    return {
      alive: true,
      stop() { if (this.alive) { this.alive = false; w.stops++; } },
      kill() { if (this.alive) { this.alive = false; w.kills++; } },
    };
  }
  function runTrack(fn) {
    const fx = { anchor: [0, 0, 0], mirror: false, yaw: 0, pitch: 0, jit: false };
    fn(fx);
    return { anchor: fx.anchor, mirror: !!fx.mirror, yaw: fx.yaw, pitch: fx.pitch, jit: !!fx.jit };
  }
  return w;
};

const w = mkFake(SPEC);
w.plays = []; w.spawns = []; w.flys = []; w.flights = []; w.stops = 0; w.kills = 0;
const f = new F.FunnelFx(w);
const trace = [];
let pc = 0, sc = 0, fc = 0, flc = 0, stc = 0, kc = 0;

const record = (op, ret) => {
  trace.push({
    op: op.op, ret: ret === undefined ? null : ret,
    plays: w.plays.slice(pc), spawns: w.spawns.slice(sc), flys: w.flys.slice(fc), flights: w.flights.slice(flc),
    stops: w.stops, kills: w.kills, timers: w.ofx.timers.length, time: w.ofx.time,
  });
  pc = w.plays.length; sc = w.spawns.length; fc = w.flys.length; flc = w.flights.length;
};
const view = (op, id) => (op.over && op.over[id] ? { ...SPEC.views[id], ...op.over[id] } : SPEC.views[id]);
for (const op of SPEC.ops) {
  let ret = null;
  switch (op.op) {
    case 'frame': w.skills.frame++; break;
    case 'skill': ret = f.skill(SPEC.views[op.v], op.on); break;
    case 'release': f.release(SPEC.views[op.v]); break;
    case 'attack': ret = f.attack(SPEC.views[op.src], SPEC.views[op.tgt], op.kind, op.time, !!op.again, !!op.wound); break;
    case 'damage': ret = f.damage(SPEC.views[op.v], op.time, op.type ?? null); break;
    case 'castStart': ret = f.castStart(SPEC.views[op.src], SPEC.views[op.tgt], op.kind, op.info ?? {}); break;
    case 'simFx': ret = f.simFx(op.kind, op.x, op.y, op.extra); break;
    case 'sync': f.sync(op.views.map((id) => view(op, id))); break;
    case 'keys': ret = f.keys(op.views.map((id) => SPEC.views[id])); break;
    case 'clear': f.clear(); break;
    case 'advance': {
      w.ofx.time += op.dt;
      const due = w.ofx.timers.filter((x) => x.at <= w.ofx.time).slice();
      for (const x of due) {
        const i = w.ofx.timers.indexOf(x);
        if (i >= 0) w.ofx.timers.splice(i, 1);
        x.fn();
      }
      break;
    }
    default: throw new Error('unknown op ' + op.op);
  }
  record(op, ret);
}

add('vxffx.trace', trace, SPEC);
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'trace', trace.length);
