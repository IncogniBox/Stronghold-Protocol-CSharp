// tools/dump-vfx-skillfxrunner.mjs
//
// public/js/render/vfx/skillfx.js 的 SkillFx 本体：用假接线跑 ops 脚本，记录 playOn / stop / 计时器 / spawn / fly。
// 用法：node tools/dump-vfx-skillfxrunner.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxskillfxrunner.dump.json');

const M = await import('../reference/app/public/js/render/vfx/skillfx.js');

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
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

const PRE = {
  p_start: {}, p_loop: { looping: true }, p_range: { looping: false }, p_ready: { looping: true },
  p_hit1: {}, p_hit2: {}, p_aim: {}, p_end: {}, p_cast: {}, p_trig: {}, p_cond: { looping: true },
  p_pulse_owner: {}, p_pulse_target: {}, p_birth: {}, p_each: {}, p_cast2: {},
  p_enemy_loop: { looping: true }, p_enemy_end: {}, p_zone: { looping: true },
  p_aura_shot: {}, p_aura_loop: { looping: true }, p_mode_loop: { looping: true },
  'indigo_attack_charge_02': { looping: true }, 'indigo_attack_charge_03': { looping: true },
  'indigo_attack_charge_01_start': {}, bubble_skill_02_hit: {},
  common_empty: {},
};
const LIB = Object.keys(PRE).concat(['p_extra']);
const libSet = new Set(LIB);

const IDX = {
  prefabs: PRE,
  projectiles: {
    proj_a: { effects: ['p_extra'], onHit: ['p_hit1'] },
    'projectile_chr_tinman_s1': { onReached: ['p_zone'] },
    'projectile_enemy_nhpbr_polluted': { toTargetOnStart: ['p_zone'] },
    'projectile_chr_indigo': { effects: ['p_a'] },
    p_a: {},
  },
  generic: { birth: { char: 'p_birth' } },
  skins: { skin_stem: { fx: 'game' } },
  units: {
    uA: {
      kind: 'operator',
      modes: [{ name: 'Default', attack: { cast: [{ effects: ['p_cast2'] }], hit: [{ effects: ['p_hit1'] }] } }],
      skills: {
        ska: {
          rootClass: 'CastSkill',
          projectiles: ['proj_a', 'proj_missing'],
          uses: [
            { role: 'start', keys: ['p_start'], from: '_begin' },
            { role: 'loop', keys: ['p_loop'], from: '_loop' },
            { role: 'range', keys: ['p_range'], from: '_range' },
            { role: 'ready', keys: ['p_ready'], from: '_ready' },
            { role: 'end', keys: ['p_end'], from: '_end' },
            { role: 'start', keys: ['p_trig'], from: '_trig', event: 'ON_TAKE_DAMAGE' },
            { role: 'loop', keys: ['p_cond'], from: '_cond', event: 'ON_BUFF_TRIGGER', buff: 'billro_s_1[eff_cond]' },
            { role: 'cast', keys: ['p_cast'], from: '_each', event: 'ON_ABILITY_START' },
            { role: 'hit', keys: ['p_each'], from: '_eachhit', event: 'ON_OUTPUT_DAMAGE' },
            { role: 'hit', keys: ['p_pulse_owner'], from: '_po', event: 'ON_BUFF_TRIGGER', action: 'Damage' },
            { role: 'hit', keys: ['p_pulse_target'], from: 'ChannelingEffectFooEmitter.x', ability: 'ChannelingAttack' },
            { role: 'hit', ability: 'MeleeAttack', node: 'ATK', keys: ['p_hit2'], from: 'X._hitGroups' },
            { role: 'start', ability: 'MeleeAttack', node: 'ATK', keys: ['p_cast'], from: 'Y' },
            { role: 'hit', ability: 'MeleeAttack', node: 'ATK', keys: ['p_aim'], from: 'Z', list: 'castTarget' },
          ],
        },
      },
    },
    uI: {
      kind: 'operator',
      skills: {
        skinst: {
          rootClass: 'CastSkill',
          uses: [
            { role: 'start', ability: 'MeleeAttack', node: 'ATK', keys: ['p_cast'], from: 'Y' },
            { role: 'hit', ability: 'MeleeAttack', node: 'ATK', keys: ['p_hit2'], from: 'X._hitGroups' },
            { role: 'hit', ability: 'MeleeAttack', node: 'ATK', keys: ['p_aim'], from: 'Z', list: 'castTarget' },
          ],
        },
      },
    },
    uP: {
      kind: 'operator',
      skills: {
        skp: {
          uses: [
            { role: 'loop', keys: ['p_loop'], from: '_loop' },
            { role: 'start', keys: ['p_start'], from: '_start' },
            { role: 'start', keys: ['p_birth'], from: 'AppearSkill._overrideStartEffect' },
          ],
        },
      },
    },
    uT: {
      kind: 'operator',
      skills: {
        skt: {
          rootClass: 'SequenceSkill',
          rootAbility: 'AbilitySequenceGroup',
          uses: [
            { role: 'start', ability: 'MeleeAttack', node: 'FinalAttack', keys: ['p_cast'], from: 'Y' },
            { role: 'end', ability: 'MeleeAttack', node: 'NormalAttack', keys: ['p_end'], from: 'Z' },
          ],
        },
      },
    },
    uB: { kind: 'operator', skills: { skchr_tinman_1: { uses: [{ role: 'loop', keys: ['p_loop'], from: '_loop' }] } } },
    uG: { kind: 'operator', skills: { skchr_bubble_2: { uses: [{ role: 'loop', keys: ['p_loop'], from: '_loop' }] } } },
    uE: {
      kind: 'enemy',
      skills: { ske1: { uses: [{ role: 'loop', keys: ['p_enemy_loop'], from: '_loop' }, { role: 'end', keys: ['p_enemy_end'], from: '_end' }] } },
    },
    char_469_indigo: { kind: 'operator', skills: {} },
    enemy_1267_nhpbr: { kind: 'enemy', skills: {} },
    enemy_1234_dsubrl: { kind: 'enemy', talents: { AOE: { uses: [{ on: 'targets', role: 'loop', keys: ['p_aura_loop'] }, { on: 'targets', role: 'start', keys: ['p_aura_shot'] }] } } },
    enemy_10116_ymgtop: { kind: 'enemy', talents: { RotateEffect: { uses: [{ role: 'loop', keys: ['p_mode_loop'] }, { role: 'start', keys: ['p_start'] }] } } },
  },
};

const RECS = {
  uA: { bb: { projectile_life_time: 4 }, skills: [{ index: 0, skillId: 'ska', skillType: 'MANUAL', duration: 5 }] },
  uI: { skills: [{ index: 0, skillId: 'skinst', skillType: 'MANUAL', duration: 0 }] },
  uP: { skills: [{ index: 0, skillId: 'skp', skillType: 'PASSIVE' }] },
  uT: { skills: [{ index: 0, skillId: 'skt', skillType: 'MANUAL', duration: 5 }] },
  uB: { skills: [{ index: 0, skillId: 'skchr_tinman_1', skillType: 'MANUAL', duration: 5 }] },
  uG: { skills: [{ index: 0, skillId: 'skchr_bubble_2', skillType: 'MANUAL', duration: 5 }] },
  uE: { skills: [{ prefabKey: 'ske1' }] },
  char_469_indigo: { skills: [] },
  enemy_1234_dsubrl: { talents: [{ index: 0 }] },
  enemy_10116_ymgtop: { talents: [{ index: 0 }] },
};

const mkView = (id, key, extra = {}) => ({
  id, key, info: { id, kind: key === 'uE' || String(key).startsWith('enemy') ? 'enemy' : 'operator', side: 'ally', recKey: key, skillIndex: 0 },
  flags: 0, sp: 0, spMax: 0, alive: true, x: 0, y: 0, anim: 0, hp: 1, maxHp: 1, mode: { name: 'Default' },
  ...extra,
});
const VIEWS = {
  a1: mkView('a1', 'uA'),
  i1: mkView('i1', 'uI'),
  pp: mkView('pp', 'uP'),
  t1: mkView('t1', 'uT'),
  b1: mkView('b1', 'uB', { x: 3, y: 4 }),
  g2: mkView('g2', 'uG', { x: 1, y: 1 }),
  c1: mkView('c1', 'char_469_indigo'),
  p2: mkView('p2', 'uE', { info: { id: 'p2', kind: 'enemy', side: 'enemy', recKey: 'uE' } }),
  e1: mkView('e1', 'enemy_1267_nhpbr', { info: { id: 'e1', kind: 'enemy', side: 'enemy' } }),
  e2: mkView('e2', 'enemy_1234_dsubrl', { info: { id: 'e2', kind: 'enemy', side: 'enemy' }, x: 6, y: 6 }),
  e3: mkView('e3', 'enemy_10116_ymgtop', { info: { id: 'e3', kind: 'enemy', side: 'enemy' }, x: 7, y: 7 }),
  tt: mkView('tt', 'uA', { isEnemy: true, x: 1, y: 0 }),
  g1: mkView('g1', 'uA', { x: 0, y: 2 }),
  ay: mkView('ay', 'uA', { x: 6, y: 6 }),
};
const TARGETS = { a1: VIEWS.tt };

const SPEC = {
  idx: IDX, lib: LIB, recs: RECS, views: VIEWS, targets: TARGETS,
  statusShows: ['b1|p_zone'], fxKeys: {}, heightAt: { '4,3': 0.5 }, talentLive: ['e2'],
  ops: [
    { op: 'frame' },
    { op: 'deployed', v: 'a1' },
    { op: 'skill', v: 'a1', on: true },
    { op: 'sync', views: ['a1'] },
    { op: 'skill', v: 'a1', on: false },
    { op: 'sync', views: ['a1'] },
    { op: 'sync', views: ['a1'], over: { a1: { sp: 5, spMax: 5 } } },
    { op: 'sync', views: ['a1'], over: { a1: { sp: 0, spMax: 5 } } },
    { op: 'deployed', v: 'pp' },
    { op: 'skill', v: 'pp', on: true },
    { op: 'skill', v: 'pp', on: false },
    { op: 'sync', views: ['pp'] },
    { op: 'skill', v: 'i1', on: true },
    { op: 'seen', v: 'tt', heal: false, claimed: false },
    { op: 'skill', v: 'i1', on: false },
    { op: 'frame' },
    { op: 'skill', v: 't1', on: true },
    { op: 'seen', v: 'tt', heal: false, claimed: false },
    { op: 'skill', v: 't1', on: false },
    { op: 'skill', v: 'a1', on: true },
    { op: 'attackFx', src: 'a1', tgt: 'tt', kind: 'melee' },
    { op: 'casts', src: 'a1', tgt: 'tt', phase: 'start', info: { owner: true, left: 0, skip: null } },
    { op: 'attacked' },
    { op: 'landed', src: 'a1', v: 'tt', k: 0 },
    { op: 'casts', src: 'a1', tgt: 'tt', phase: 'strike', info: { owner: true } },
    { op: 'trigger', v: 'a1' },
    { op: 'skill', v: 'a1', on: false },
    { op: 'sync', views: ['c1'], over: { c1: { energy: [2] } } },
    { op: 'released', src: 'c1', tgt: 'tt', kind: 'melee' },
    { op: 'skill', v: 'b1', on: true },
    { op: 'simFx', kind: 'zone', x: 3, y: 4, extra: { id: 'b1' } },
    { op: 'simFx', kind: 'zone', x: 3, y: 4, extra: { id: 'b1' } },
    { op: 'simFx', kind: 'blast', x: 3, y: 4, extra: { id: 'b1' } },
    { op: 'skill', v: 'g2', on: true },
    { op: 'simFx', kind: 'counter', x: 1, y: 1, extra: { id: 'g2', target: 'g1' } },
    { op: 'release', v: 'e1' },
    { op: 'simFx', kind: 'zone', x: 0, y: 0, extra: { kind: 'pollution' } },
    { op: 'simFx', kind: 'pulse', x: 6, y: 6, extra: { id: 'e2' } },
    { op: 'auraHit', v: 'ay', claimed: false },
    { op: 'simFx', kind: 'telegraph', x: 7, y: 7, extra: { id: 'e3', kind: 'spin' } },
    { op: 'advance', dt: 100 },
    { op: 'simFx', kind: 'phase', x: 7, y: 7, extra: { id: 'e3', kind: 'spinStop' } },
    { op: 'cast', v: 'p2', slot: 0, dur: 5 },
    { op: 'sync', views: ['p2'], over: { p2: { anim: 3 } } },
    { op: 'advance', dt: 6 },
    { op: 'sync', views: ['p2'], over: { p2: { anim: 0 } } },
    { op: 'tier', value: 2 },
    { op: 'sync', views: ['a1', 'b1', 'e1', 'e3'] },
    { op: 'keys', views: ['a1', 'i1', 'pp', 't1', 'b1', 'g2', 'c1', 'p2', 'e1', 'e2', 'e3'] },
    { op: 'clear' },
  ],
};

const mkFake = (spec) => {
  const w = {
    idx: spec.idx,
    ofx: {
      active: true, time: 0, timers: [], tier: null,
      lib: { has: (k) => libSet.has(k) },
      ctx: spec.heightAt ? { heightAt: (r, c) => spec.heightAt[r + ',' + c] } : null,
      spawn: (k, p, o) => w.spawns.push({ k, pos: p.pos }),
    },
    opts: { record: (info) => spec.recs?.[info.recKey] ?? null, skin: (o) => spec.skins?.[o.spine] ?? null },
    talents: { units: new Map((spec.talentLive || []).map((id) => [id, { loops: new Map([['l', { h: { alive: true } }]]) }])) },
    skills: { frame: 0 },
    views: spec.views, targets: spec.targets,
    plays: [], handles: [], stops: 0, spawns: [], flys: [],
    unitKeyOf(v) { return v?.key ?? null; },
    playOn(k, v, o) {
      const h = { key: k, id: v?.id ?? null, alive: true, stop() { if (this.alive) { this.alive = false; w.stops++; } } };
      w.plays.push({ key: k, id: v?.id ?? null, o });
      w.handles.push(h);
      return h;
    },
    _dirIndex(dt, v) { return v?.dirIndex ?? 0; },
    unitOf(v) { return v; },
    mode(u, v) { return v?.mode ?? null; },
    view(id) { return w.views[id] ?? null; },
    lastTarget(id) { return w.targets[id] ?? null; },
    formOf(v) { return v?.form ?? null; },
    formMap(k) { return spec.formMap?.[k] ?? null; },
    statusShows(v, key) { return (spec.statusShows || []).includes(`${v?.id}|${key}`); },
    fxKey(key, v) { return spec.fxKeys?.[key] ?? key; },
    _fly(proj, src, tgt, kind, time, o) { w.flys.push({ src: src?.id ?? null, tgt: tgt?.id ?? null, kind, time, mount: o?.mount ?? null }); },
    _rowKeys(row, v, n) { return row?.keys || []; },
  };
  return w;
};

const w = mkFake(SPEC);
const fx = new M.SkillFx(w);
const trace = [];
let cursor = 0, spawnCursor = 0, flyCursor = 0, lastFx = null;

const oOf = (o) => ({
  follow: o.follow ?? null, loop: o.loop ?? null, important: o.important ?? null,
  toward: o.toward?.id ?? null, flipFrom: o.flipFrom?.id ?? null, strike: o.strike ?? null,
  skip: o.skip ?? null, fxOwner: o.fxOwner?.id ?? null,
});
const fxSum = (r) => (r === null || r === undefined ? null : {
  u: r.U?.id ?? null, replace: !!r.replace, projectile: r.projectile ?? null, late: !!r.late,
  shot: !!r.shot,
  cast: (r.fx.cast || []).map((e) => e.key), range: (r.fx.range || []).map((e) => e.key),
  aim: (r.fx.aim || []).map((e) => e.key), hit: (r.fx.hit || []).map((g) => g.map((e) => e.key)),
  buffs: (r.buffs || []).map((e) => e.key),
});
const viewOf = (op, id) => {
  const base = op.views ? undefined : SPEC.views[id];
  const v = op.over && op.over[id] ? { ...SPEC.views[id], ...op.over[id] } : SPEC.views[id];
  return v;
};
const record = (op, ret) => {
  trace.push({
    op: op.op, ret: ret === undefined ? null : ret,
    plays: w.plays.slice(cursor).map((p) => ({ key: p.key, id: p.id, o: oOf(p.o) })),
    stops: w.stops, timers: w.ofx.timers.length, time: w.ofx.time, frame: fx.frame,
    spawns: w.spawns.slice(spawnCursor), flys: w.flys.slice(flyCursor),
  });
  cursor = w.plays.length;
  spawnCursor = w.spawns.length;
  flyCursor = w.flys.length;
};
for (const op of SPEC.ops) {
  let ret = null;
  switch (op.op) {
    case 'frame': fx.frame++; ret = fx.frame; break;
    case 'deployed': ret = fx.deployed(SPEC.views[op.v]); break;
    case 'skill': ret = fx.skill(SPEC.views[op.v], op.on); break;
    case 'release': fx.release(SPEC.views[op.v]); break;
    case 'cast': ret = fx.cast(SPEC.views[op.v], op.slot, op.dur ?? 0); break;
    case 'seen': ret = fx.seen(SPEC.views[op.v], op.heal, op.claimed); break;
    case 'trigger': ret = fx.trigger(SPEC.views[op.v]); break;
    case 'attackFx': { const r = fx.attackFx(SPEC.views[op.src], SPEC.views[op.tgt], op.kind, undefined); lastFx = r; ret = fxSum(r); break; }
    case 'casts': if (lastFx) fx.casts(lastFx, SPEC.views[op.src], op.tgt ? SPEC.views[op.tgt] : null, op.phase, op.info ?? {}); break;
    case 'attacked': if (lastFx) fx.attacked(lastFx); break;
    case 'landed': ret = lastFx ? fx.landed({ groups: lastFx.fx.hit, hitOpts: lastFx.fx.hitOpts, seed: 0, buffs: lastFx.buffs, U: lastFx.U, src: SPEC.views[op.src] }, SPEC.views[op.v], op.k) : null; break;
    case 'released': ret = fx.released(SPEC.views[op.src], SPEC.views[op.tgt], op.kind, w.ofx.time); break;
    case 'simFx': ret = fx.simFx(op.kind, op.x, op.y, op.extra); break;
    case 'auraHit': ret = fx.auraHit(SPEC.views[op.v], op.claimed); break;
    case 'sync': fx.sync(op.views.map((id) => viewOf(op, id))); break;
    case 'keys': ret = fx.keys(op.views.map((id) => SPEC.views[id])); break;
    case 'clear': fx.clear(); break;
    case 'tier': w.ofx.tier = op.value; break;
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

const checksOut = { name: 'vxfr.trace', out: canon(trace), spec: SPEC };
checks.push(checksOut);
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'trace', trace.length);
