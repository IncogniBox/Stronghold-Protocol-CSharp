// tools/dump-vfx-talentfx.mjs
//
// public/js/render/vfx/talentfx.js：TalentFx 在假接线上跑一份 ops 脚本，记录每次 playOn / stop / 计时器。
// 用法：node tools/dump-vfx-talentfx.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxtalentfx.dump.json');

const M = await import('../reference/app/public/js/render/vfx/talentfx.js');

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

// ---- 合成 index ------------------------------------------------------------------------------------------------------
const PRE = {
  p_loop: { looping: true }, p_once: {}, p_tick: { looping: true }, p_cast: {}, p_hit: {}, p_end: {},
  p_mode: { looping: true }, p_gen: { looping: true }, p_held: { looping: true }, p_post: { looping: true },
  p_inv: { looping: true }, p_once2: {}, p_trig: {}, p_tloop: { looping: true }, p_husk: {}, p_husk2: {},
  p_shield: { looping: true }, lay1: { looping: true }, lay2: { looping: true }, lay3: { looping: true },
};
const TAL = (nodes, uses) => ({ nodes, uses });
const IDX = {
  prefabs: PRE,
  projectiles: {},
  units: {
    opA: {
      kind: 'operator',
      talentKeys: { trait: ['tal_passive'], base: { '0': ['tal_deploy'], '1': ['tal_toggle'], '2': ['tal_layers'], '3': ['tal_reborn'], '4': ['tal_attack'], '5': ['tal_trigger'] } },
      talents: {
        tal_passive: TAL([{ node: 'P1', class: 'Aura', when: 'passive' }], [{ node: 'P1', role: 'loop', keys: ['p_loop'], from: 'Aura._buffs' }]),
        tal_deploy: TAL([{ node: 'D1', class: 'X', when: 'deploy' }], [{ node: 'D1', role: 'start', keys: ['p_once'], from: 'X' }]),
        tal_toggle: TAL([{ node: 'T1', class: 'Y', when: 'toggle', toggle: [{ class: 'HpRatioToggleChecker', minHpRatio: 0.5 }] }],
          [{ node: 'T1', role: 'loop', keys: ['p_tick'], from: 'Y' }]),
        tal_layers: TAL([{ node: 'L1', class: 'Z', when: 'passive' }], [
          { node: 'L1', role: 'loop', keys: ['lay1'], from: 'Z', action: 'CreateBuff', event: 'ON_BUFF_START' },
          { node: 'L1', role: 'loop', keys: ['lay2'], from: 'Z', action: 'CreateBuff', event: 'ON_BUFF_START' },
          { node: 'L1', role: 'loop', keys: ['lay3'], from: 'Z', action: 'CreateBuff', event: 'ON_BUFF_START' },
        ]),
        tal_reborn: TAL([{ node: 'R1', class: 'RebornTalent', when: 'reborn' }], [
          { node: 'R1', role: 'loop', keys: ['p_held'], from: 'X', ability: 'ActiveBuffAbility' },
          { node: 'R1', role: 'end', keys: ['p_end'], from: 'Y' },
          { node: 'R1', role: 'loop', keys: ['p_post'], from: 'RebornTalent._buffs', life: { type: 'INFINITY' } },
          { node: 'R1', role: 'loop', keys: ['p_inv'], from: 'RebornTalent._buffs', life: { type: 'LIMITED', time: 2 } },
          { node: 'R1', role: 'loop', keys: ['p_once2'], from: 'RebornTalent._buffs', life: { type: 'IMMEDIATELY' } },
        ]),
        tal_attack: TAL([{ node: 'A1', class: 'AttackTalent', when: 'attack' }], [
          { node: 'A1', role: 'start', keys: ['p_cast'], ability: 'RangedAttack', from: 'Y' },
          { node: 'A1', role: 'hit', keys: ['p_hit'], ability: 'RangedAttack', from: 'X._hitGroups' },
        ]),
        tal_trigger: TAL([{ node: 'TR1', class: 'TrigTalent', triggers: [{ event: 'ON_OWNER_BORN' }, { event: 'ON_SKILL_START' }, { event: 'ON_BEFORE_TRY_SET_HP_ZERO' }] }], [
          { node: 'TR1', role: 'start', keys: ['p_trig'], from: 'Z' },
          { node: 'TR1', role: 'loop', keys: ['p_tloop'], from: 'Z' },
        ]),
      },
    },
    opB: {
      kind: 'operator',
      talentKeys: { trait: [], base: { '0': ['tal_mode'] } },
      talents: { tal_mode: TAL([{ node: 'M1', class: 'X', when: 'passive', mode: 'S2' }], [{ node: 'M1', role: 'loop', keys: ['p_mode'], from: 'X' }]) },
      abilities: [{ name: 'gen', kind: 'general', modes: ['S1'], uses: [{ role: 'loop', keys: ['p_gen'], from: 'X' }] }],
    },
    enemy1: {
      kind: 'enemy',
      talents: {
        husk: TAL([
          { node: 'H1', class: 'ManualTriggerRebornTalent', when: 'reborn' },
          { node: 'H2', class: 'RallyPointRebornTalent', when: 'reborn' },
        ], [
          { node: 'H1', role: 'start', keys: ['p_husk'], from: 'ManualTriggerRebornTalent._buffs' },
          { node: 'H2', role: 'start', keys: ['p_husk2'], from: 'RallyPointRebornTalent._buffs' },
        ]),
      },
    },
    opC: {
      kind: 'operator',
      talentKeys: { trait: [], base: { '0': ['tal_shield'] } },
      talents: { tal_shield: TAL([{ node: 'S1', class: 'W', when: 'passive' }], [{ node: 'S1', role: 'loop', keys: ['p_shield'], from: 'W' }]) },
    },
  },
};

const RECS = {
  opA: { talents: [{ index: 0 }, { index: 1 }, { index: 2 }, { index: 3 }, { index: 4 }, { index: 5 }] },
  opB: { talents: [{ index: 0 }] },
  enemy1: { talents: [] },
  opC: { talents: [{ index: 0 }] },
};
const DEFS = {
  lay1: { pauses: [] },
  lay2: { pauses: [{ key: 'lay3' }] },
  lay3: { pauses: [{ key: 'lay2' }, { key: 'lay1' }] },
};

const vA = { id: 'a1', key: 'opA', info: { id: 'a1', kind: 'operator', side: 'ally', recKey: 'opA' }, hp: 1, maxHp: 1, layers: 0, alive: true, dirIndex: 1 };
const vTarget = { id: 't1', key: 'opA', info: { id: 't1', kind: 'operator', side: 'enemy', recKey: 'opA' } };
const vB = { id: 'b1', key: 'opB', info: { id: 'b1', kind: 'operator', side: 'ally', recKey: 'opB' }, mode: { name: 'Default' }, flags: 0, alive: true };
const vE = { id: 'e1', key: 'enemy1', info: { id: 'e1', kind: 'enemy', side: 'enemy', recKey: 'enemy1' }, alive: true };
const vC = { id: 'c1', key: 'opC', info: { id: 'c1', kind: 'operator', side: 'ally', recKey: 'opC' }, alive: true };

const OPS = [
  { op: 'deployed', v: vA },
  { op: 'sync', views: [vA] },
  { op: 'sync', views: [{ ...vA, hp: 0.2 }] },
  { op: 'frame', n: 1 },
  { op: 'sync', views: [{ ...vA, hp: 0.2, layers: 1 }] },
  { op: 'advance', dt: 4 },
  { op: 'form', v: vA, form: 'reborn', extra: { dur: 5 } },
  { op: 'form', v: vA, form: 'form2' },
  { op: 'sync', views: [vA] },
  { op: 'advance', dt: 3 },
  { op: 'sync', views: [vA] },
  { op: 'fx', kind: 'extraAttack', extra: { id: 'a1' } },
  { op: 'skill', v: vA, on: true },
  { op: 'fx', kind: 'substitute', extra: { id: 'a1' } },
  { op: 'fx', kind: 'shieldBreak', extra: { id: 'c1' } },
  { op: 'sync', views: [vC] },
  { op: 'fx', kind: 'phase', extra: { id: 'c1', kind: 'artsBarrier' } },
  { op: 'sync', views: [vC] },
  { op: 'deployed', v: vE },
  { op: 'form', v: vE, form: 'revived' },
  { op: 'frame', n: 2 },
  { op: 'sync', views: [vB] },
  { op: 'frame', n: 3 },
  { op: 'sync', views: [{ ...vB, mode: { name: 'S2' } }] },
  { op: 'frame', n: 4 },
  { op: 'sync', views: [{ ...vB, mode: { name: 'S1' } }] },
  { op: 'expire' },
  { op: 'sync', views: [{ ...vB, mode: { name: 'S2' } }] },
  { op: 'active', value: false },
  { op: 'sync', views: [vA] },
  { op: 'active', value: true },
  { op: 'frame', n: 5 },
  { op: 'sync', views: [vA] },
  { op: 'release', v: vA },
  { op: 'keys', views: [vA, vB, vC, vE] },
  { op: 'clear' },
  { op: 'keys', views: [vA] },
];

const mkFake = (spec) => {
  const w = {
    idx: spec.idx,
    ofx: { active: true, time: 0, timers: [], lib: { def: (k) => spec.defs?.[k] } },
    opts: { record: (info) => spec.recs?.[info.recKey] ?? null },
    plays: [], handles: [], stops: 0,
    funnels: { owns: (k) => (spec.funnelKeys || []).includes(k) },
    skills: { frame: 0 },
    views: spec.views || {}, targets: spec.targets || {},
    unitKeyOf(v) { return v.key ?? null; },
    playOn(k, v, o) {
      const h = {
        key: k, id: v.id, alive: true,
        stop() { if (this.alive) { this.alive = false; w.stops++; } },
      };
      w.plays.push({ key: k, id: v.id, o });
      w.handles.push(h);
      return h;
    },
    _dirIndex(dt, v) { return v.dirIndex ?? 0; },
    unitOf(v) { return v; },
    mode(u, v) { return v.mode ?? null; },
    view(id) { return w.views[id] ?? null; },
    lastTarget(id) { return w.targets[id] ?? null; },
  };
  return w;
};

const views = { a1: vA, t1: vTarget, b1: vB, e1: vE, c1: vC };
const targets = { a1: { id: 't1' } };
const w = mkFake({ idx: IDX, defs: DEFS, recs: RECS, views, targets });
const t = new M.TalentFx(w);
const trace = [];
let cursor = 0;

const oOf = (o) => ({
  follow: o.follow ?? null, loop: o.loop ?? null, important: o.important ?? null,
  toward: o.toward?.id ?? null, flipFrom: o.flipFrom?.id ?? null, fxOwner: o.fxOwner?.id ?? null,
});
const record = (op, ret) => {
  trace.push({
    op: op.op, ret: ret === undefined ? null : ret,
    plays: w.plays.slice(cursor).map((p) => ({ key: p.key, id: p.id, o: oOf(p.o) })),
    stops: w.stops, timers: w.ofx.timers.length, time: w.ofx.time,
  });
  cursor = w.plays.length;
};
for (const op of OPS) {
  let ret = null;
  switch (op.op) {
    case 'deployed': ret = t.deployed(op.v); break;
    case 'release': t.release(op.v); break;
    case 'form': ret = t.form(op.v, op.form, op.extra ?? null); break;
    case 'fx': ret = t.fx(op.kind, op.extra); break;
    case 'skill': ret = t.skill(op.v, op.on); break;
    case 'sync': t.sync(op.views); break;
    case 'keys': ret = t.keys(op.views); break;
    case 'clear': t.clear(); break;
    case 'frame': w.skills.frame = op.n; break;
    case 'active': w.ofx.active = op.value; break;
    case 'expire': if (w.handles.length) w.handles[w.handles.length - 1].alive = false; break;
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

const checks = [{ name: 'vxtfx.trace', out: canon(trace), spec: { idx: IDX, defs: DEFS, recs: RECS, views, targets, ops: OPS } }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'trace', trace.length);
