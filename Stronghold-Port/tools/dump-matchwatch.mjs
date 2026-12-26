// tools/dump-matchwatch.mjs
//
// server/match/match/watch.js（MatchWatch）的对拍：观战席、g.watch 的分支、默认分配、重连重发、
// 观战 spec 去资金、备战期侦察推送的去重。
// 用法：node tools/dump-matchwatch.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchwatch.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const W = await import('../reference/app/server/match/match/watch.js');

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
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

function mkField(spec) {
  return {
    fieldId: spec.fieldId, kind: spec.kind || 'normal', players: spec.players || [],
    cc: !!spec.cc, live: !!spec.live,
    spec: spec.spec || null, spectatorSpec: undefined,
    battle: {
      fieldMeta() { return { fieldId: spec.fieldId, kind: spec.kind || 'normal', rect: spec.rect || null, units: spec.units || [] }; },
      snapshot() { return { t: spec.snapT === undefined ? 1.5 : spec.snapT, units: spec.snapUnits || [] }; },
    },
  };
}

function mkPlayer(spec) {
  return {
    playerId: spec.playerId, isBot: !!spec.isBot, left: !!spec.left,
    alive: spec.alive !== false, connected: spec.connected !== false,
    spectator: !!spec.spectator, fieldId: spec.fieldId || null,
    prepMeta: spec.prepMeta || { t: 'm.field', playerId: spec.playerId, view: 0 },
    _prepScoutSig: undefined,
  };
}

function runScenario(sc) {
  const log = [];
  const players = new Map();
  for (const p of sc.players || []) players.set(p.playerId, mkPlayer(p));
  const order = (sc.order || []).map((pid) => players.get(pid));
  const spectators = new Map();
  const watchers = new Map();
  const watchPref = new Map();
  let fields = (sc.fields || []).map(mkField);

  const m = Object.assign(Object.create(W.MatchWatch.prototype), {
    disposed: !!sc.disposed, clientCombat: !!sc.clientCombat, phase: sc.phase || 'PREP',
    order, fields, players, spectators, watchers, watchPref,
    guard(fn) { log.push(['guard']); fn(); },
    _resync(s) { log.push(['resync', s.playerId]); },
    markMembershipChanged() { log.push(['membership']); },
    sendTo(pid, payload) { log.push(['send', pid, payload]); },
    reportError(label, e) { log.push(['error', label, String(e && e.message ? e.message : e)]); },
    _startMsg(f, pid, o) { return { t: 'b.start', fieldId: f.fieldId, playerId: pid, watch: !!(o && o.watch) }; },
    _sendStart(pid, f, o) { log.push(['sendStart', pid, f.fieldId, !!(o && o.watch)]); },
    fieldOf(ps) { return ps ? ps.fieldId || null : null; },
    prepFieldMeta(ps) { return ps.prepMeta; },
  });

  const snap = () => ({
    watchers: [...watchers.entries()],
    watchPref: [...watchPref.entries()],
    spectators: [...spectators.keys()],
    fields: fields.map((f) => ({ fieldId: f.fieldId, kind: f.kind, players: f.players, cc: f.cc, live: f.live })),
  });

  const byId = (pid) => players.get(pid) || spectators.get(pid);
  for (const op of sc.ops || []) {
    switch (op.op) {
      case 'addSpectator': m.addSpectator(op.pid); break;
      case 'removeSpectator': m.removeSpectator(op.pid); break;
      case 'watch': log.push(['watch', op.pid, m.watch(byId(op.pid), op.fieldId, op.playerId === undefined ? null : op.playerId)]); break;
      case 'defaultWatch': m._defaultWatch(); log.push(['defaultWatch']); break;
      case 'bossFields': m._watchBossFields(fields); log.push(['bossFields']); break;
      case 'resend': m._resendBattle(byId(op.pid)); log.push(['resend', op.pid]); break;
      case 'followScout': m._followScout(byId(op.pid), { keep: !!op.keep }); log.push(['followScout', op.pid, !!op.keep]); break;
      case 'spec': log.push(['spec', m._spectatorSpec(fields[op.idx])]); break;
      case 'humans': log.push(['humans', op.idx, m._humansShowing(fields[op.idx])]); break;
      case 'watchersOf': log.push(['watchersOf', op.fieldId, m.watchersOf(op.fieldId)]); break;
      case 'target': log.push(['target', op.pid, m._watchTargetOf(byId(op.pid))]); break;
      case 'setPrepMeta': byId(op.pid).prepMeta = op.meta; log.push(['setPrepMeta', op.pid]); break;
      case 'setAlive': byId(op.pid).alive = op.value; log.push(['setAlive', op.pid, op.value]); break;
      case 'setConnected': byId(op.pid).connected = op.value; log.push(['setConnected', op.pid, op.value]); break;
      case 'setLeft': byId(op.pid).left = op.value; log.push(['setLeft', op.pid, op.value]); break;
      case 'setPhase': m.phase = op.value; log.push(['setPhase', op.value]); break;
      case 'setClientCombat': m.clientCombat = op.value; log.push(['setClientCombat', op.value]); break;
      case 'setFields': fields = op.fields.map(mkField); m.fields = fields; log.push(['setFields', fields.map((f) => f.fieldId)]); break;
      case 'state': log.push(['state', snap()]); break;
      default: throw new Error('unknown op ' + op.op);
    }
  }
  return { log, final: snap() };
}

const scenarios = [];
const add = (name, sc) => scenarios.push({ name, ...sc });

const basePlayers = [
  { playerId: 'p0', fieldId: 'f1' },
  { playerId: 'p1', fieldId: 'f2' },
  { playerId: 'p2', fieldId: null },
  { playerId: 'p3', fieldId: null, alive: false },
  { playerId: 'p4', isBot: true, fieldId: 'f1' },
];

add('spectator-seat', {
  order: ['p0', 'p1'],
  players: basePlayers,
  ops: [
    { op: 'addSpectator', pid: 's1' },
    { op: 'state' },
    { op: 'addSpectator', pid: 's1' },
    { op: 'addSpectator', pid: 'p0' },
    { op: 'addSpectator', pid: '' },
    { op: 'removeSpectator', pid: 's1' },
    { op: 'state' },
  ],
});

add('watch-normal', {
  order: ['p0', 'p1'],
  players: basePlayers,
  fields: [
    { fieldId: 'f1', kind: 'normal', players: ['p0'], cc: true, live: true, units: [1], snapUnits: [1] },
    { fieldId: 'f2', kind: 'normal', players: ['p1'], cc: true, live: true, units: [2] },
  ],
  ops: [
    { op: 'watch', pid: 'p0', fieldId: 'f1' },
    { op: 'state' },
    { op: 'watch', pid: 'p1', fieldId: 'f1' },
    { op: 'state' },
    { op: 'watch', pid: 'p0', fieldId: 'f2', playerId: 'p1' },
    { op: 'state' },
    { op: 'watch', pid: 'p0', fieldId: 'nope' },
    { op: 'watch', pid: 'p0', fieldId: 7 },
    { op: 'state' },
  ],
});

add('boss-hidden', {
  order: ['p0', 'p9'],
  players: [
    ...basePlayers,
    { playerId: 'p9', alive: false, fieldId: null },
  ],
  fields: [
    { fieldId: 'bossA', kind: 'boss', players: ['p0', 'p1'], live: true, units: [1] },
    { fieldId: 'bossB', kind: 'boss', players: ['p2', 'p3'], live: true, units: [2] },
    { fieldId: 'fNorm', kind: 'normal', players: ['p0'], live: true, units: [3] },
  ],
  ops: [
    { op: 'watch', pid: 'p0', fieldId: 'bossB' },
    { op: 'watch', pid: 'p0', fieldId: 'bossA' },
    { op: 'watch', pid: 'p9', fieldId: 'bossB' },
    { op: 'watch', pid: 'p0', fieldId: 'fNorm' },
    { op: 'state' },
  ],
});

add('prep-scout', {
  order: ['p0', 'p1', 'p9'],
  players: [
    { playerId: 'p0', fieldId: null, prepMeta: { t: 'm.field', playerId: 'p0', view: 1 } },
    { playerId: 'p1', fieldId: null },
    { playerId: 'p9', fieldId: null, alive: false },
  ],
  fields: [],
  ops: [
    { op: 'watch', pid: 'p9', fieldId: 'n:p0' },
    { op: 'watch', pid: 'p9', fieldId: 'n:p0' },
    { op: 'state' },
    { op: 'setPrepMeta', pid: 'p0', meta: { t: 'm.field', playerId: 'p0', view: 2 } },
    { op: 'watch', pid: 'p9', fieldId: 'n:p0' },
    { op: 'watch', pid: 'p9', fieldId: 'n:p2' },
    { op: 'state' },
  ],
});

add('default-watch', {
  order: ['p0', 'p1', 'p2', 'p3'],
  players: [
    { playerId: 'p0', fieldId: 'f1' },
    { playerId: 'p1', fieldId: 'f2', isBot: true },
    { playerId: 'p2', fieldId: null, left: true },
    { playerId: 'p3', fieldId: null, alive: false },
  ],
  fields: [
    { fieldId: 'f1', kind: 'normal', players: ['p0'], units: [1] },
    { fieldId: 'f2', kind: 'normal', players: ['p1'], units: [2] },
  ],
  ops: [
    { op: 'addSpectator', pid: 's1' },
    { op: 'defaultWatch' },
    { op: 'state' },
    { op: 'humans', idx: 0 },
    { op: 'humans', idx: 1 },
    { op: 'watchersOf', fieldId: 'f1' },
    { op: 'target', pid: 'p3' },
  ],
});

add('resend', {
  clientCombat: true,
  order: ['p0', 'p3'],
  players: [
    { playerId: 'p0', fieldId: 'f1' },
    { playerId: 'p3', fieldId: null, alive: false },
  ],
  fields: [
    { fieldId: 'f1', kind: 'normal', players: ['p0'], cc: true, live: true, units: [1] },
    { fieldId: 'f2', kind: 'unite', players: ['p1'], cc: true, live: true, units: [2] },
  ],
  ops: [
    { op: 'resend', pid: 'p0' },
    { op: 'resend', pid: 'p3' },
    { op: 'state' },
    { op: 'setFields', fields: [{ fieldId: 'g1', kind: 'unite', players: ['p1'], cc: true, live: true }] },
    { op: 'setPhase', value: 'UNITE' },
    { op: 'resend', pid: 'p3' },
    { op: 'state' },
    { op: 'setFields', fields: [{ fieldId: 'n0', kind: 'normal', players: [], cc: false }] },
    { op: 'resend', pid: 'p3' },
    { op: 'state' },
  ],
});

add('watch-client', {
  clientCombat: true,
  order: ['p0', 'p1', 'p9'],
  players: [
    { playerId: 'p0', fieldId: 'f1' },
    { playerId: 'p1', fieldId: 'f2' },
    { playerId: 'p9', fieldId: null, alive: false },
  ],
  fields: [
    { fieldId: 'f1', kind: 'normal', players: ['p0'], cc: true, live: true },
    { fieldId: 'f2', kind: 'normal', players: ['p1'], cc: true, live: true },
    { fieldId: 'b1', kind: 'boss', players: ['p1'], cc: true, live: true },
  ],
  ops: [
    { op: 'watch', pid: 'p0', fieldId: 'f1' },
    { op: 'watch', pid: 'p0', fieldId: 'f2' },
    { op: 'watch', pid: 'p0', fieldId: 'b1' },
    { op: 'watch', pid: 'p9', fieldId: 'b1' },
    { op: 'watch', pid: 'p9', fieldId: 'zzz' },
    { op: 'state' },
  ],
});

add('spectator-spec', {
  order: ['p0'],
  players: [{ playerId: 'p0', fieldId: 'f1' }],
  fields: [{
    fieldId: 'f1', kind: 'normal', players: ['p0'],
    spec: {
      players: [
        { playerId: 'p0', contentInfo: { funds: 33, handUnits: 4, gainedChess: 2 } },
        { playerId: 'p1', contentInfo: { handUnits: 1 } },
        { playerId: 'p2' },
      ],
    },
  }],
  ops: [
    { op: 'spec', idx: 0 },
    { op: 'spec', idx: 0 },
  ],
});

add('follow-scout', {
  order: ['p0', 'p1', 'p9'],
  players: [
    { playerId: 'p0', fieldId: null },
    { playerId: 'p1', fieldId: null },
    { playerId: 'p9', fieldId: null, alive: false },
  ],
  fields: [],
  ops: [
    { op: 'watch', pid: 'p9', fieldId: 'n:p1' },
    { op: 'followScout', pid: 'p9', keep: false },
    { op: 'state' },
    { op: 'watch', pid: 'p9', fieldId: 'n:p1' },
    { op: 'followScout', pid: 'p9', keep: true },
    { op: 'state' },
    { op: 'followScout', pid: 'p0', keep: false },
    { op: 'state' },
  ],
});

const items = [];
const probes = { scenarios: [] };
for (const sc of scenarios) {
  items.push({ name: 'scenario.' + sc.name, want: canon(runScenario(sc)) });
  probes.scenarios.push({
    name: sc.name, disposed: !!sc.disposed, clientCombat: !!sc.clientCombat, phase: sc.phase || 'PREP',
    order: sc.order || [], players: sc.players || [], fields: sc.fields || [], ops: sc.ops || [],
  });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchwatch: ' + items.length + ' items -> ' + OUT);
