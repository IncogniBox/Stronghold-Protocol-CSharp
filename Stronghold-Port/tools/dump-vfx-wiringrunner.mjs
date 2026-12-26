// tools/dump-vfx-wiringrunner.mjs
//
// public/js/render/vfx/wiring.js 的 FxWiring 本体：用假 ofx / opts 跑 ops，记录 playOn 落点、计时器、
// 句柄状态与返回值。内部 SkillFx / TalentFx / FunnelFx 用原工程实现。
// 用法：node tools/dump-vfx-wiringrunner.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxwiringrunner.dump.json');

const M = await import('../reference/app/public/js/render/vfx/wiring.js');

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

const arr = (v) => (Array.isArray(v) ? v.map((x) => arr(x)) : v && typeof v === 'object' ? Object.fromEntries(Object.entries(v).map(([k, x]) => [k, arr(x)])) : v);
const keysOf = (rows) => (rows || []).map((e) => (e ? e.effects || [] : []));
const setSum = (s) => (s ? {
  cast: keysOf(s.cast), castTarget: keysOf(s.castTarget), inputTarget: keysOf(s.inputTarget),
  hit: keysOf(s.hit), groups: s.groups ? s.groups.map((g) => keysOf(g)) : null,
  hitOpts: s.hitOpts || null, projectileKey: s.projectileKey || null,
  shot: s.shot || null, shotClass: s.shotClass || null,
} : null);

const SKIN_A = {
  fx: 'game', graphic: { rot: [-0.2, 0, 0, 0.979796] },
  points: {
    HitPoint: { front: { pos: [0, 0.5, 0] }, back: { pos: [0, 0.5, 0.2] }, all: { pos: [0, 0.5, 0.1] } },
    Muzzle: { all: { pos: [0.4, 0.6, 0], bone: 'Muzzle' } },
    Special2: { front: { pos: [0.2, 0.7, 0], rot: [0, 0, 0.1, 0.994987] } },
    Special0: { all: { pos: [0.3, 0.2, 0], bone: 'S0', followRot: false } },
  },
};

const IDX = {
  version: 2,
  prefabs: {
    p_plain: { spawn: 2 },
    p_ground: { spawn: 5 },
    p_follow: { spawn: 2, follow: 1 },
    p_sum_follow: { follow: 2 },
    m_start: {},
  },
  projectiles: {
    proj_main: {
      main: 'fly_main', effects: ['fly_main', 'proj_hit', 'proj_tt', 'proj_tile', 'proj_start'],
      onHit: ['proj_hit'], onStop: ['proj_stop'], onReached: ['proj_reach'], onStart: ['proj_start'],
      toTargetOnStart: ['proj_tt'], toTileOnStart: ['proj_tile'],
      movement: { class: 'ParacurveMovement', raiseHeight: 1, speed: 8, inverseParacurve: 1 },
    },
    proj_rope: {
      behaviours: [
        { class: 'Projectile', fields: { _mainEffect: 'fly_rope' } },
        { class: 'HarpoonRenderer', fields: { _mainEffect: 'rope_line' } },
      ],
      effects: ['fly_rope', 'rope_line'], onHit: ['proj_hit'],
      movement: { class: 'AdvancedMovement', speed: 10, comeBack: 1, comeBackSpeedScale: 0.5 },
    },
    proj_chain: {
      main: 'fly_chain',
      behaviours: [{ class: 'ChainLightningEffectBehaviour', fields: { _mainEffect: 'chain_line' } }],
      effects: ['chain_line'], onHit: ['chain_hit'], onReached: ['chain_reach'],
      movement: { class: 'SimpleProjectile' },
    },
    proj_timer: {
      effects: ['timer_tt', 'timer_hit'], toTargetOnStart: ['timer_tt'], onHit: ['timer_hit'],
      lifeTime: 1.0, movement: { class: 'SimpleProjectile' },
    },
    proj_combat: {
      main: 'fly_combat', effects: ['fly_combat'], onHit: ['proj_hit'],
      movement: { class: 'ParacurveMovement', raiseHeight: 0.5, speed: 9 },
    },
  },
  generic: {
    hit: { phys: 'gen_phys', arts: 'gen_arts', enemy: 'gen_enemy', heal: 'gen_heal' },
    die: { char: 'gen_die', enemy: 'gen_die_e' },
    birth: { char: 'gen_birth' },
    status: { stun: 'st_status', burn: 'st_burn' },
  },
  skins: { ui_a: SKIN_A },
  units: {
    ua: {
      skin: 'ui_a',
      startEffect: 'u_start', deadEffect: 'u_dead',
      modes: [
        {
          name: 'Default',
          attack: {
            class: 'MeleeAttack', emitters: [],
            cast: [
              { effects: ['cast_start'], startEvent: 2 },
              { effects: ['cast_strike'], startEvent: 4, oneshot: 1 },
              { effects: ['cast_dir'], directionType: 1, slots: ['slot_right', 'slot_down', 'slot_left', 'slot_up'] },
              { effects: ['cast_once'], onlyOnce: 1 },
              { effects: ['cast_hook'], hookEffectAfterFirstAttack: 'hook_fx' },
              { effects: ['cast_face'], useFourDirectionalFace: 1, startEvent: 2 },
            ],
            castTarget: [{ effects: ['tg_a'], oneshot: 1 }],
            inputTarget: [{ effects: ['in_a'], directionType: 2, slots: ['in_up', 'in_right', 'in_down', 'in_left'] }],
            hit: [{ effects: ['hit_a'] }, { effects: ['hit_b'], useOwnerToTargetDirection: 1 }],
          },
          combat: { class: 'MeleeAttack', emitters: [], hit: [{ effects: ['combat_hit'] }] },
        },
        {
          name: 'S1',
          attack: {
            class: 'RangedAttack', emitters: [], projectileKey: 'proj_main',
            cast: [{ effects: ['s1_cast'], startEvent: 2 }],
            hit: [{ effects: ['s1_hit'] }],
          },
        },
        { name: 'S1(U)',
          attack: {
            class: 'RangedAttack', emitters: [], projectileKey: 'proj_main',
            hit: [{ effects: ['s1u_hit'] }],
          },
        },
        {
          name: 'S2',
          attack: {
            class: 'RangedAttack', emitters: [], projectileKey: 'proj_rope',
            hit: [{ effects: ['s2_hit'] }],
          },
        },
        {
          name: 'S3',
          attack: {
            class: 'RangedAttack', emitters: [], projectileKey: 'proj_timer',
            hit: [{ effects: ['s3_hit'] }],
          },
        },
      ],
    },
    ub: {
      modes: [
        {
          name: 'Default',
          attack: {
            class: 'RangedAttack', projectileKey: 'proj_combat',
            emitters: [
              { class: 'MultiHitUberEffectEmitter', groups: { hitGroups: 2 }, useLoopHitEffect: 1 },
              { class: 'UberAnimationEffectEmitter', replaceAnims: ['anim0', 'anim1'], loopType: 0 },
              { class: 'UberEffectEmitterInCertainMode', activeMode: 0 },
              { class: 'VigilWolfEffectEmitter' },
            ],
            cast: [{ effects: ['anim_cast'], emitter: 1, anim: 'anim0' }],
            hit: [
              { effects: ['g0_a'], emitter: 0, group: 0 },
              { effects: ['g1_a'], emitter: 0, group: 1 },
              { effects: ['g_base'], emitter: 0 },
              { effects: ['mode_only'], emitter: 2 },
              { effects: ['plain_hit'], emitter: 1 },
            ],
          },
        },
      ],
    },
    uc: {
      modes: [{
        name: 'S3',
        attack: {
          class: 'RangedAttack', projectileKey: 'proj_chain', emitters: [],
          cast: [{ effects: ['m_cast'] }], hit: [{ effects: ['m_hit'] }],
        },
      }],
      skills: {
        msk: { rootClass: 'CastSkill', uses: [{ role: 'start', keys: ['m_start'], from: '_begin' }], projectiles: ['proj_chain'] },
      },
    },
    ue: { deadEffect: 'e_dead', startEffect: 'e_start', modes: [{ name: 'Default', attack: { class: 'MeleeAttack', hit: [{ effects: ['e_hit'] }], emitters: [] } }] },
    ud: {
      modes: [{ name: 'S3', attack: { class: 'RangedAttack', projectileKey: 'proj_chain', emitters: [], hit: [{ effects: ['chain_hit'] }] } }],
    },
  },
};

const DEFS = {
  u_start: { spawn: 2 },
  u_dead: { spawn: 2 },
  e_start: { spawn: 2 },
  e_dead: { spawn: 2 },
  cast_start: { spawn: 2, rotateType: 1, leftIsDefault: false, rotY: 0 },
  cast_strike: { spawn: 3, rotateType: 2, useBodyRotation: 0 },
  cast_dir: { spawn: 1, direction: 1, follow: { mount: 1 } },
  cast_once: { spawn: 4 },
  cast_hook: { spawn: 2 },
  cast_face: { spawn: 2, rotateType: 4 },
  tg_a: { spawn: 2, holdByOwner: 1 },
  in_a: { spawn: 2, rotateType: 2 },
  hit_a: { spawn: 2 },
  hit_b: { spawn: 2, rotateType: 1, rotY: -1, leftIsDefault: true },
  combat_hit: { spawn: 2 },
  s1_cast: { spawn: 2 },
  s1_hit: { spawn: 2 },
  s1u_hit: { spawn: 2 },
  s2_hit: { spawn: 2 },
  s3_hit: { spawn: 2 },
  anim_cast: { spawn: 2 },
  g0_a: { spawn: 2 }, g1_a: { spawn: 2 }, g_base: { spawn: 2 }, mode_only: { spawn: 2 }, plain_hit: { spawn: 2 },
  e_hit: { spawn: 2 },
  m_cast: { spawn: 2 }, m_hit: { spawn: 2 }, m_start: { spawn: 2 },
  fly_main: { spawn: 2, flipIfLeft: true, delayToFinish: 0 },
  fly_rope: { spawn: 2, delayToFinish: 0.2 },
  fly_chain: { spawn: 2 },
  fly_combat: { spawn: 2, flipIfLeft: false },
  proj_hit: { spawn: 2 }, proj_stop: { spawn: 2 }, proj_reach: { spawn: 2 }, proj_start: { spawn: 2 },
  proj_tt: { spawn: 2, holdByOwner: 1 }, proj_tile: { spawn: 2 },
  timer_tt: { spawn: 2, holdByOwner: 1 }, timer_hit: { spawn: 2 },
  chain_line: { spawn: 2 }, chain_hit: { spawn: 2 }, chain_reach: { spawn: 2 },
  rope_line: { spawn: 2 },
  gen_phys: { spawn: 2 }, gen_arts: { spawn: 2 }, gen_enemy: { spawn: 2 }, gen_heal: { spawn: 2 },
  gen_die: { spawn: 2 }, gen_die_e: { spawn: 2 }, gen_birth: { spawn: 2 },
  st_status: { spawn: 2, follow: { mount: 1 }, isLoop: true }, st_burn: { spawn: 2 },
  slot_right: { spawn: 2 }, slot_down: { spawn: 2 }, slot_left: { spawn: 2 }, slot_up: { spawn: 2 },
  in_up: { spawn: 2 }, in_right: { spawn: 2 }, in_down: { spawn: 2 }, in_left: { spawn: 2 },
  hook_fx: { spawn: 2 },
  p_switch: { spawn: 2, switchable: { back: 'sw_back', right: 'sw_right', up: 'sw_up', down: 'sw_down', left: 'sw_left', reverse: false } },
  sw_back: { spawn: 2 }, sw_right: { spawn: 2 }, sw_up: { spawn: 2 }, sw_down: { spawn: 2 }, sw_left: { spawn: 2 },
  p_pause: { spawn: 2, pause: { all: true, unknown: false, conds: [{ kind: 'right' }, { kind: 'back' }] } },
  p_flag: { spawn: 2, pause: { all: true, unknown: false, conds: [{ kind: 'flag', flags: [0] }] } },
  p_child: { spawn: 2 },
};

const LIB = Object.keys(DEFS).concat(['child_fx', 'dummy']);
const libSet = new Set(LIB.map((k) => k.toLowerCase()));

const RECS = {
  uc: { skills: [{ index: 2, skillId: 'msk', skillType: 'MANUAL', duration: 5 }] },
  ue: { skills: [] },
};

const SKIN_STEMS = { ua: 'ui_a' };

const mkView = (id, spine, extra = {}) => ({
  id, info: { id, kind: 'operator', spine, skillIndex: 0 }, x: 0, y: 0, z: 0, hover: 0,
  visFacing: 1, dir: 'RIGHT', flags: 0, alive: true, entryBack: false, ...extra,
});

const VIEWS = {
  a: mkView('a', 'ua', { x: 2, y: 2, z: 0.5, dir: 'UP', flags: 16, wolves: [2, 3], statuses: ['stun'] }),
  a0: mkView('a0', 'ua', { x: 2, y: 2, dir: 'LEFT' }),
  c: mkView('c', 'ua', { x: 6, y: 2 }),
  b: mkView('b', 'ue', { x: 2.6, y: 2, info: { id: 'b', kind: 'enemy', spine: 'ue', skillIndex: 0 }, isEnemy: true, flags: 1, dir: 'LEFT' }),
  e: mkView('e', 'ue', { x: 8, y: 8, info: { id: 'e', kind: 'enemy', spine: 'ue', skillIndex: 0 }, isEnemy: true, flags: 0 }),
  m: mkView('m', 'uc', { x: 4, y: 4, info: { id: 'm', kind: 'operator', spine: 'uc', skillIndex: 2 } }),
  s: mkView('s', 'ua', { x: 1, y: 1, flags: 2 }),
  a2: mkView('a2', 'ua', { x: 2, y: 2, info: { id: 'a2', kind: 'operator', spine: 'ua', skillIndex: 1 }, flags: 16 }),
  a3: mkView('a3', 'ua', { x: 2, y: 2, info: { id: 'a3', kind: 'operator', spine: 'ua', skillIndex: 2 }, flags: 16 }),
  t: mkView('t', 'ua', {
    x: 3, y: 3, flags: 16,
    info: { id: 't', kind: 'operator', spine: 'ua', skillIndex: 0 },
  }),
  m2: mkView('m2', 'ud', { x: 5, y: 5, info: { id: 'm2', kind: 'operator', spine: 'ud', skillIndex: 2 }, flags: 16 }),
};

const SPEC = {
  idx: IDX, lib: LIB, defs: DEFS, recs: RECS, views: VIEWS, skinStems: SKIN_STEMS,
  camTilt: 30, heightAt: { '2,2': 0.25 }, lite: false,
  speeds: { arrow: 12, ranged: 8, melee: 10, boomerang: 6, boomerangReturn: 3.75, arts: 9, none: 10, chain: 9, phys: 11, true: 11 },
  defsLoaded: ['cast_start', 'cast_strike'],
  ops: [
    { op: 'ready' },
    { op: 'begin', views: ['a', 'a0', 'c', 'b', 'e', 'm', 't', 'a2', 'a3', 'm2'] },
    { op: 'keysFor', views: ['a', 'a0', 'c', 'b', 'e', 'm', 't', 'a2', 'a3', 'm2'], generic: true },
    { op: 'keysFor', views: ['a', 'c'], generic: false },
    { op: 'more', views: ['a'] },
    { op: 'unitKey', v: 'a' },
    { op: 'pose', v: 'a' },
    { op: 'skinFor', v: 'a' },
    { op: 'mode', v: 'a' },
    { op: 'mode', v: 'a0' },
    { op: 'dirIndex', type: 1, v: 'a' },
    { op: 'dirIndex', type: 2, v: 'a' },
    { op: 'dirIndex', type: 3, v: 'a' },
    { op: 'rowKeys', row: { effects: ['r0', 'r1'] }, v: 'a', nth: 0 },
    { op: 'rowKeys', row: { effects: ['r0'], onlyOnce: 1 }, v: 'a', nth: 1 },
    { op: 'rowKeys', row: { effects: ['r0'], hookEffectAfterFirstAttack: 'hook_fx' }, v: 'a', nth: 1 },
    { op: 'rowKeys', row: { effects: ['d0'], directionType: 1, slots: ['slot_right', 'slot_down', 'slot_left', 'slot_up'] }, v: 'a' },
    { op: 'rowKeys', row: { effects: ['d0'], directionType: 3, slots: ['q0', 'q1'] }, v: 'a' },
    { op: 'placing', defKey: 'cast_dir', follow: false },
    { op: 'placing', defKey: null, sumKey: 'p_sum_follow', follow: true },
    { op: 'placing', defKey: null, sumKey: 'p_ground', follow: false },
    { op: 'variant', swKey: 'p_switch', v: 'a' },
    { op: 'variant', swKey: 'p_switch', v: 'a0' },
    { op: 'paused', defKey: 'p_pause', v: 'a' },
    { op: 'paused', defKey: 'p_pause', v: 'c' },
    { op: 'paused', defKey: 'p_flag', v: 's' },
    { op: 'paused', defKey: 'p_flag', v: 'c' },
    { op: 'statusShows', v: 'a', key: 'st_status' },
    { op: 'status', v: 'a', name: 'stun', on: true },
    { op: 'statusShows', v: 'a', key: 'st_status' },
    { op: 'status', v: 'a', name: 'stun', on: true },
    { op: 'status', v: 'a', name: 'stun', on: false },
    { op: 'statusShows', v: 'a', key: 'st_status' },
    { op: 'attackSet', u: 'ub', modeIndex: 0, src: 'a', tgt: 'b', kind: 'ranged', nth: 0 },
    { op: 'attackSet', u: 'ua', modeIndex: 0, src: 'a0', tgt: 'b', kind: 'arts', nth: 0 },
    { op: 'combatKind', src: 'a0', tgt: 'b', kind: 'arts' },
    { op: 'castStart', src: 'a0', tgt: 'b', kind: 'none', info: { skillOn: false, skip: 0.1, left: 0.5 } },
    { op: 'attack', src: 'a0', tgt: 'b', kind: 'none', time: 0 },
    { op: 'damage', v: 'b', type: 'arts', src: 'a0', time: 0 },
    { op: 'damage', v: 'b', type: 'arts', src: 'a0', time: 0 },
    { op: 'advance', dt: 0.5 },
    { op: 'damage', v: 'b', type: 'arts', src: 'a0', time: 0.5 },
    { op: 'attack', src: 'a0', tgt: 'c', kind: 'none', time: 0.6 },
    { op: 'heal', v: 'c', time: 0.6 },
    { op: 'attack', src: 'a', tgt: 'e', kind: 'arts', time: 0.7 },
    { op: 'step', i: 0, time: 0.2 },
    { op: 'step', i: 0, time: 0.6 },
    { op: 'damage', v: 'e', type: 'arts', src: 'a', time: 0.7 },
    { op: 'advance', dt: 0.5 },
    { op: 'damage', v: 'e', type: 'arts', src: 'a', time: 1.2 },
    { op: 'attack', src: 'a', tgt: 'c', kind: 'none', time: 1.3 },
    { op: 'heal', v: 'c', time: 1.3 },
    { op: 'attack', src: 'a', tgt: 'e', kind: 'ranged', time: 1.4 },
    { op: 'chain', prev: 'e', next: 'c', kind: 'chain', time: 1.4 },
    { op: 'advance', dt: 1 },
    { op: 'chain', prev: 'e', next: 'c', kind: 'chain', time: 2.4 },
    { op: 'attack', src: 'a2', tgt: 'e', kind: 'boomerang', time: 2.5 },
    { op: 'step', i: -1, time: 0.2 },
    { op: 'step', i: -1, time: 0.6 },
    { op: 'advance', dt: 0.2 },
    { op: 'step', i: -1, time: 1.2 },
    { op: 'step', i: -1, time: 2.0 },
    { op: 'step', i: -1, time: 2.6 },
    { op: 'attack', src: 'a3', tgt: 'e', kind: 'ranged', time: 3.0 },
    { op: 'advance', dt: 1.6 },
    { op: 'attack', src: 'a', tgt: 'e', kind: 'none', time: 4.0 },
    { op: 'step', i: -1, time: 0.3 },
    { op: 'step', i: -1, time: 0.9 },
    { op: 'attack', src: 'm2', tgt: 'e', kind: 'ranged', time: 5.0 },
    { op: 'step', i: -1, time: 0.2 },
    { op: 'step', i: -1, time: 0.9 },
    { op: 'chain', prev: 'e', next: 'c', kind: 'chain', time: 5.9 },
    { op: 'advance', dt: 0.05 },
    { op: 'chain', prev: 'e', next: 'c', kind: 'chain', time: 5.95 },
    { op: 'attackSet', u: 'ua', modeIndex: 1, src: 'a', tgt: 'e', kind: 'ranged', nth: 1 },
    { op: 'tick' },
    { op: 'skill', v: 'a', on: false },
    { op: 'tick' },
    { op: 'skill', v: 'a', on: true },
    { op: 'enemyCast', v: 'b', slot: 0, dur: 1 },
    { op: 'sync', views: ['a', 'b', 'e', 'm'] },
    { op: 'simFx', kind: 'blast', x: 2, y: 2, extra: { id: 'a' } },
    { op: 'deploy', v: 'a' },
    { op: 'deploy', v: 'b' },
    { op: 'death', v: 'e' },
    { op: 'release', v: 'a' },
    { op: 'form', v: 'a', form: 'husk' },
    { op: 'clear' },
    { op: 'tick' },
  ],
};

const mkFake = (spec) => {
  const w = {
    idx: spec.idx,
    ofx: {
      active: true, time: 0, timers: [], tier: null, lite: !!spec.lite,
      lib: {
        has: (k) => libSet.has(String(k).toLowerCase()),
        def: (k) => spec.defs?.[String(k).toLowerCase()] ?? null,
        defs: { has: (k) => (spec.defsLoaded || []).includes(String(k).toLowerCase()) },
        index: async () => spec.idx,
        preload: (keys, o) => { w.preloads.push({ keys: keys.slice(), half: !!o?.half }); return Promise.resolve(keys.length); },
        notePluginUnit: (u) => w.notes.push(u),
      },
      ctx: {
        cam: () => (spec.camTilt == null ? null : { tilt: spec.camTilt }),
        heightAt: (r, c) => spec.heightAt?.[r + ',' + c],
      },
      spawn: (k, place, o) => {
        w.spawns.push({
          k: String(k).toLowerCase(),
          pos: place?.pos ? [...place.pos] : [0, 0, 0],
          groundZ: typeof place?.groundZ === 'number' ? place.groundZ : 0,
          yaw: place?.yaw ?? 0, mirror: !!place?.mirror, flipY: !!place?.flipY,
          mountRot: Array.isArray(place?.mountRot) ? [...place.mountRot] : null,
          rootRot: Array.isArray(place?.rootRot) ? [...place.rootRot] : null,
          loop: !!o?.loop, important: !!o?.important, skip: o?.skip ?? 0,
          owner: o?.owner?.id ?? null, track: !!o?.track,
        });
        const h = {
          key: String(k).toLowerCase(), alive: true, time: 0, def: spec.defs?.[String(k).toLowerCase()] ?? null,
          anchor: place?.pos ? [...place.pos] : [0, 0, 0],
          groundZ: typeof place?.groundZ === 'number' ? place.groundZ : 0,
          yaw: place?.yaw ?? 0, pitch: 0, mirror: !!place?.mirror, flipY: !!place?.flipY,
          mountRot: Array.isArray(place?.mountRot) ? [...place.mountRot] : null,
          rootRot: Array.isArray(place?.rootRot) ? [...place.rootRot] : null,
          hidden: false, track: o?.track || null,
          stop() { if (this.alive) { this.alive = false; w.stops++; } },
          kill() { if (this.alive) { this.alive = false; w.kills++; } },
          linkLines(a, b) { w.links.push([[...a], [...b]]); },
        };
        w.handles.push(h);
        return h;
      },
      warm: (keys) => w.warms.push(keys.slice()),
    },
    opts: {
      unitKey: (info) => (info?.spine ? [info.spine] : null),
      record: (info) => {
        const k = info?.recKey ?? info?.defId ?? info?.spine;
        return spec.recs?.[k] ?? null;
      },
      view: (id) => spec.views[id] ?? null,
      skin: (info) => spec.skinStems?.[info?.spine] ?? null,
      speed: (kind) => spec.speeds?.[kind],
    },
    spawns: [], handles: [], stops: 0, kills: 0, links: [], notes: [], preloads: [], warms: [],
    unitKeyOf(v) { return v?.info?.spine ?? null; },
  };
  return w;
};

const w = mkFake(SPEC);
const fx = new M.FxWiring(w.ofx, w.opts);
const trace = [];
let sc = 0, nc = 0, pc = 0, wc = 0, lc0 = 0;

const hsum = (h) => (h ? {
  alive: h.alive, time: h.time, anchor: [...h.anchor], groundZ: h.groundZ, yaw: h.yaw, pitch: h.pitch,
  mirror: h.mirror, flipY: h.flipY,
  mountRot: h.mountRot ? [...h.mountRot] : null, rootRot: h.rootRot ? [...h.rootRot] : null, hidden: h.hidden,
} : null);
const poseSum = (p) => ({ x: p.x, y: p.y, z: p.z, left: p.left, back: p.back, tilt: p.tilt ?? null });
const rec = (op, ret, extra = {}) => {
  trace.push({
    op: op.op, ret: ret === undefined ? null : ret,
    spawns: w.spawns.slice(sc),
    stops: w.stops, kills: w.kills, links: w.links.length, timers: w.ofx.timers.length,
    time: w.ofx.time, frame: fx.skills.frame, walls: fx.walls.size,
    notes: w.notes.slice(nc), preloads: w.preloads.slice(pc), warms: w.warms.slice(wc),
    ...extra,
  });
  sc = w.spawns.length; nc = w.notes.length; pc = w.preloads.length; wc = w.warms.length;
};
const V = (id) => (id == null ? null : SPEC.views[id]);
const runTimers = (now) => {
  const due = w.ofx.timers.filter((x) => x.at <= now).slice();
  for (const x of due) {
    const i = w.ofx.timers.indexOf(x);
    if (i >= 0) w.ofx.timers.splice(i, 1);
    x.fn();
  }
};

for (const op of SPEC.ops) {
  let ret = null, extra = {};
  switch (op.op) {
    case 'ready': ret = await fx.ready(); break;
    case 'begin': ret = await fx.begin(op.views.map(V)); break;
    case 'more': fx.more(op.views.map(V)); break;
    case 'keysFor': ret = fx.keysFor(op.views.map(V), op.generic).slice().sort(); break;
    case 'unitKey': ret = fx.unitKeyOf(V(op.v)); break;
    case 'pose': ret = poseSum(fx.pose(V(op.v))); break;
    case 'skinFor': { const s = fx.skinOf(fx.unitOf(V(op.v))); ret = s ? { fx: s.fx ?? null, hasPoints: !!s.points } : null; break; }
    case 'mode': { const m = fx.mode(fx.unitOf(V(op.v)), V(op.v)); ret = m ? (m.name ?? null) : null; break; }
    case 'dirIndex': ret = fx._dirIndex(op.type, V(op.v)); break;
    case 'rowKeys': ret = fx._rowKeys(arr(op.row), V(op.v), op.nth || 0); break;
    case 'placing': {
      const def = op.defKey ? SPEC.defs[op.defKey] : null;
      const sum = op.sumKey ? SPEC.idx.prefabs[op.sumKey] : null;
      const p = fx._placing(def, sum, op.follow ? { follow: true } : {});
      ret = { spawn: p.spawn, fmp: p.fmp ? { mount: p.fmp.mount } : null, follow: p.follow ? { mount: p.follow.mount } : null,
        rotKind: p.rotKind, rotFollow: p.rotFollow, loaded: p.loaded, onGround: p.onGround, keep: p.keep };
      break;
    }
    case 'variant': ret = fx._variant(SPEC.defs[op.swKey].switchable, V(op.v), fx.pose(V(op.v))); break;
    case 'paused': ret = fx._paused(SPEC.defs[op.defKey].pause, V(op.v), fx.pose(V(op.v))); break;
    case 'statusShows': ret = fx.statusShows(V(op.v), op.key); break;
    case 'status': ret = fx.status(V(op.v), op.name, op.on); break;
    case 'attackSet': {
      const u = SPEC.idx.units[op.u];
      ret = setSum(fx._attackSet(u, u.modes[op.modeIndex], V(op.src), V(op.tgt), op.kind, op.nth || 0));
      break;
    }
    case 'combatKind': ret = fx._combatKind(V(op.src), V(op.tgt), op.kind); break;
    case 'castStart': ret = fx.castStart(V(op.src), V(op.tgt), op.kind, op.info || {}); break;
    case 'attack': ret = fx.attack(V(op.src), V(op.tgt), op.kind, op.time, !!op.wound); break;
    case 'damage': ret = fx.damage(V(op.v), op.type ?? null, V(op.src), op.time); break;
    case 'heal': ret = fx.heal(V(op.v), op.time); break;
    case 'chain': ret = fx.chain(V(op.prev), V(op.next), op.kind, op.time); break;
    case 'release': fx.release(V(op.v)); break;
    case 'skill': ret = fx.skill(V(op.v), op.on); break;
    case 'enemyCast': ret = fx.enemyCast(V(op.v), op.slot, op.dur ?? 0); break;
    case 'sync': fx.sync(op.views.map(V)); break;
    case 'simFx': ret = fx.simFx(op.kind, op.x, op.y, op.extra); break;
    case 'deploy': ret = fx.deploy(V(op.v)); break;
    case 'death': ret = fx.death(V(op.v)); break;
    case 'form': ret = fx.form(V(op.v), op.form); break;
    case 'clear': fx.clear(); break;
    case 'tick': fx.tick(); break;
    case 'advance': {
      w.ofx.time += op.dt;
      runTimers(w.ofx.time);
      break;
    }
    case 'step': {
      const h = op.i === -1 ? w.handles[w.handles.length - 1] : w.handles[op.i];
      if (h) { h.time = op.time; if (h.track) h.track(h); }
      extra.handle = hsum(h);
      extra.linksNow = w.links.length;
      break;
    }
    case 'tier': w.ofx.tier = op.value; break;
    default: throw new Error('unknown op ' + op.op);
  }
  // more() 的 preload(...).then(warm) 在微任务里跑：排空后再记录，行为才与同步实现一致
  await new Promise((r) => setTimeout(r, 0));
  rec(op, ret, extra);
}

add('vxwr.trace', trace, SPEC);
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'trace', trace.length, 'spawns', w.spawns.length);
console.log(trace.map((t) => t.op + ':' + t.spawns.length + (t.ret === null ? '' : '*')).join(' '));
