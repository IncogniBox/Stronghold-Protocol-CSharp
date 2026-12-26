// tools/dump-observe.mjs
//
// public/js/battle/observe.js 的纯逻辑对拍。
// 用法：node --experimental-loader ./tools/observe-stub-loader.mjs tools/dump-observe.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/observe.dump.json');
const O = await import('../reference/app/public/js/battle/observe.js');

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

const PUB = {
  phase: 'COMBAT',
  combatMode: 'client',
  players: [
    { playerId: 'p1', seat: 0, name: '甲', alive: true },
    { playerId: 'p2', seat: 1, name: '', alive: true },
    { playerId: 'p3', seat: 2, name: '丙', alive: false, status: 'left' },
    { playerId: 'p4', seat: 3, alive: true, isBot: true },
  ],
  fields: [
    { fieldId: 'n:p1', kind: 'normal', players: ['p1'], live: true, progress: { killed: 3, total: 9 } },
    { fieldId: 'n:p2', kind: 'normal', players: ['p2'], live: false, progress: { killed: 2, resolved: 4, total: 8, done: true } },
    { fieldId: 'u:1', kind: 'unite', players: ['p1', 'p2'], sides: { p1: 'L', p2: 'R' } },
    { fieldId: 'b:1', kind: 'boss', players: ['p1'] },
    { fieldId: 'n:p4', kind: 'normal', players: ['p4'], live: true },
  ],
};
const PUB_PREP = { ...PUB, phase: 'PREP' };
const TARGETS = [
  [null, PUB, 'p1', false, false],
  [{ playerId: 'p1' }, PUB, 'p1', false, false],
  [{ playerId: 'p1' }, PUB, 'p1', true, false],
  [{ playerId: 'p3', alive: false }, PUB, 'p1', false, false],
  [{ playerId: 'p4', status: 'left' }, PUB, 'p1', false, false],
  [{ playerId: 'p2' }, PUB_PREP, 'p1', false, false],
  [{ playerId: 'p2' }, PUB, 'p1', false, false],
  [{ playerId: 'p2' }, PUB, 'p1', false, true],
  [{ playerId: 'p1' }, PUB, 'p1', false, false],
  [{ playerId: 'p9' }, PUB, 'p1', false, false],
  [{ playerId: 'p2' }, PUB, 'p9', false, false],
  [{ playerId: 'p4' }, PUB, 'p1', false, true],
];
const RESUMED = [
  [{ battleId: 'b1', watch: true, kind: 'normal', fieldId: 'n:p2' }, { pub: PUB, myId: 'p1' }],
  [{ battleId: 'b1', loading: true }, { pub: PUB, myId: 'p1' }],
  [{ battleId: 'b1', loading: true }, { pub: PUB, myId: 'p1', watching: 'n:p2' }],
  [{ battleId: 'b1', watch: true, kind: 'normal', fieldId: 'n:p1' }, { pub: PUB, myId: 'p1' }],
  [{ battleId: 'b1', watch: true, kind: 'boss', fieldId: 'b:1' }, { pub: PUB, myId: 'p1' }],
  [{ battleId: 'b1', watch: true, kind: 'normal', fieldId: 'n:p2' }, { pub: PUB, myId: 'p1', alive: false }],
  [{ battleId: 'b1', watch: true, kind: 'normal', fieldId: 'n:p2' }, { pub: { ...PUB, phase: 'UNITE' }, myId: 'p1' }],
  [{ battleId: 'b1', watch: true, kind: 'normal', fieldId: 'n:p2' }, {}],
  [{ battleId: 'b1', watch: true, kind: 'normal', fieldId: 'n:p2' }, { pub: PUB, myId: 'p1', seen: 'b1' }],
];
const SCOUTS = [
  [{ field: { fieldId: 'n:p2', prep: true }, watching: null, alive: true, spectator: false, myId: 'p1' }],
  [{ field: { fieldId: 'n:p2', prep: true }, watching: null, alive: false, spectator: false, myId: 'p1' }],
  [{ field: { fieldId: 'n:p2', prep: true }, watching: 'n:p3', alive: false, spectator: true, myId: 'p1' }],
  [{ field: { fieldId: 'n:p1', prep: true }, watching: null, alive: false, spectator: true, myId: 'p1' }],
  [{ field: { fieldId: 'u:1', prep: true }, watching: null, alive: false, spectator: true, myId: 'p1' }],
  [{ field: { fieldId: 'n:p2' }, watching: null, alive: false, spectator: true, myId: 'p1' }],
  [{ field: null, watching: null, alive: false, spectator: true, myId: 'p1' }],
];
const SIDES = [
  { kind: 'unite', players: ['a', 'b'], sides: { a: 'R', b: 'L' } },
  { kind: 'unite', players: ['a', 'b'] },
  { kind: 'unite', players: ['a', 'b', 'c'] },
  null, {},
];
const LAYER_FIELDS = [
  { field: { kind: 'unite', players: ['p1', 'p2'], sides: { p1: 'L', p2: 'R' } }, layout: false },
  { field: { kind: 'boss', players: ['p1', 'p2'], sides: { p1: 'L', p2: 'R' } }, layout: false },
  { field: { kind: 'boss', players: ['p1'] }, layout: false },
  { field: { kind: 'normal', players: ['p1', 'p2'], prep: false, sides: { p1: 'L', p2: 'R' } }, layout: true },
  { field: { kind: 'normal', players: ['p1', 'p2'], prep: true, sides: { p1: 'L', p2: 'R' } }, layout: true },
  { field: { kind: 'normal', players: ['p1', 'p2'] }, layout: false },
  { field: { kind: 'hidden', players: ['p1', 'p2'], sides: { p1: 'L', p2: 'R' } }, layout: false },
  { field: null, layout: false },
];
const DUAL_LAYOUT = { deployRects: { normalLeft: [0, 1, 0, 1], normalRight: [0, 1, 2, 3] } };
const LONE = [
  { kind: 'unite', sides: { a: 'L' } }, { kind: 'unite', sides: { a: 'L', b: 'R' } },
  { kind: 'unite', players: ['a'] }, { kind: 'boss', sides: { a: 'L' } },
];
const SPECS = [
  [{ players: [{ playerId: 'p1', playerEffects: [{ id: 'x', source: 'band' }, { id: 'y', counter: 3 }] }] }, ['p1']],
  [{ players: [{ playerId: 'p1', playerEffects: [] }] }, ['p1']],
  [{ players: [] }, ['p1']],
  [{ players: [{ playerId: 'p1' }] }, ['p1']],
  [null, ['p1']],
  [{ players: [{ playerId: 'p1', playerEffects: [{ id: 'x' }] }] }, ['p1', 'p2']],
  [{ players: [{ playerId: 'p1', playerEffects: [{ id: 'x', source: 'item', counter: 0 }, 5, { id: '' }] }] }, ['p1']],
];

const outs = {
  isClient: [PUB, { combatMode: 'server' }, null, {}].map((p) => O.isClientCombat(p)),
  fieldOf: ['p1', 'p2', 'p9'].map((id) => O.fieldOf(PUB, id)?.fieldId ?? null),
  nameOf: ['p1', 'p2', 'p9'].map((id) => O.nameOf(PUB, id)),
  target: TARGETS.map(([t, pub, me, obs, done]) => O.observeTarget(t, pub, me, { observing: obs, ownDone: done })),
  resumed: RESUMED.map(([b, o]) => O.resumedWatch(b, o)),
  scout: SCOUTS.map(([o]) => O.followedScout(o)),
  progress: O.teammateProgress(PUB, 'p1'),
  sides: SIDES.map((f) => O.sidesOf(f)),
  layers: LAYER_FIELDS.map(({ field, layout }) => O.cameraLayers(field, PUB, 'p1', layout ? DUAL_LAYOUT : null)),
  layerCam: [
    O.layerCamera({ rect: { a: 1 } }, 'L'), O.layerCamera({ rect: { a: 1 } }, 'ALL'),
    O.layerCamera({ rect: null }, 'R', 'R'), O.layerCamera(null, 'L'),
  ],
  lone: LONE.map((f) => O.loneHalf(f)),
  spectate: SPECS.map(([s, m]) => O.spectateEffects(s, m) ?? null),
};
const checks = [{
  name: 'observe', out: canon(outs),
  spec: { pub: PUB, pubPrep: PUB_PREP, targets: TARGETS, resumed: RESUMED, scouts: SCOUTS, sides: SIDES,
    layerFields: LAYER_FIELDS, lone: LONE, specs: SPECS },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
