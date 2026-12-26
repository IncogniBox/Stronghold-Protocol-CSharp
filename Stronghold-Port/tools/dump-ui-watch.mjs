// tools/dump-ui-watch.mjs
//
// public/js/ui/gameLogic/watch.js 的纯逻辑对拍。
// 用法：node tools/dump-ui-watch.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uiwatch.dump.json');
const W = await import('../reference/app/public/js/ui/gameLogic/watch.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()]);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const PUB = {
  phase: 'COMBAT',
  players: [
    { playerId: 'p1', seat: 0, name: '甲', alive: true, fieldId: 'n:p1' },
    { playerId: 'p2', seat: 1, name: '', alive: true },
    { playerId: 'p3', seat: 2, name: '丙', alive: false },
  ],
  fields: [
    { fieldId: 'n:p1', kind: 'normal', players: ['p1'], live: true },
    { fieldId: 'u:1', kind: 'unite', players: ['p1', 'p2'], live: true },
    { fieldId: 'b:1', kind: 'boss', players: ['p1', 'p2'], live: true },
    { fieldId: 'b:2', kind: 'boss', players: ['p3', 'p4'], live: true },
    { fieldId: 'h:1', kind: 'hidden', players: ['p3'], live: false },
    5,
  ],
};
const PUB_PREP = { phase: 'PREP', players: PUB.players, fields: PUB.fields };

const HOME = [
  ['u:1', PUB], ['b:2', PUB], ['n:p1', PUB], ['n:p2', PUB_PREP], ['n:p3', { players: [{ playerId: 'p3', fieldId: 'x' }] }],
];
const CYCLES = [
  [[], 'a', 1], [[{ fieldId: 'a' }, { fieldId: 'b' }, { fieldId: 'c' }], 'a', 1],
  [[{ fieldId: 'a' }, { fieldId: 'b' }, { fieldId: 'c' }], 'b', 1],
  [[{ fieldId: 'a' }, { fieldId: 'b' }, { fieldId: 'c' }], 'a', -1],
  [[{ fieldId: 'a' }, { fieldId: 'b' }, { fieldId: 'c' }], 'zz', 1],
  [[{ fieldId: 'a' }, { fieldId: 'b', live: false }, { fieldId: 'c', live: true }], 'a', 1],
  [null, 'a', 1],
];
const TARGETS = [
  [null, PUB, 'p1'], [{ playerId: 'p3', alive: false }, PUB, 'p1'],
  [{ playerId: 'p1', alive: true, fieldId: 'u:1' }, PUB, 'p1'],
  [{ playerId: 'p1', alive: true }, PUB_PREP, 'p1'],
  [{ playerId: 'p3', alive: true, fieldId: 'b:2' }, PUB, 'p1'],
  [{ playerId: 'p3', alive: true, fieldId: 'b:1' }, PUB, 'p1'],
  [{ playerId: 'p3', alive: true, fieldId: 'b:2' }, PUB, 'p2'],
  [{ playerId: 'p2', alive: true, fieldId: 'b:1' }, { ...PUB, phase: 'FINAL_ASSAULT' }, 'p1'],
];
const SWITCH = [
  [PUB, 'u:1', 'p1', false], [PUB, 'b:1', 'p1', false], [PUB, 'b:2', 'p1', false],
  [PUB, 'n:p2', 'p1', false], [PUB, 'n:p1', 'p1', false], [PUB, 'zz', 'p1', true],
  [PUB, 'zz', 'p1', false], [PUB, 'n:p3', 'p1', false],
];
const LABELS = [
  [null, PUB, 'p1'], [{ kind: 'unite', players: ['p1'] }, PUB, 'p1'],
  [{ kind: 'unite', players: ['p2'] }, PUB, 'p1'],
  [{ kind: 'boss', players: ['p1', 'p2'] }, PUB, 'p1'],
  [{ kind: 'boss', players: ['p1'] }, PUB, 'p1'],
  [{ kind: 'boss', players: ['p2', 'p3'] }, PUB, 'p1'],
  [{ kind: 'hidden', players: [] }, PUB, 'p1'],
  [{ kind: 'normal', fieldId: 'n:p2', players: ['p2'] }, PUB, 'p1'],
  [{ kind: 'normal', fieldId: 'n:p1', players: ['p1'] }, PUB, 'p1'],
  [{ kind: 'normal', fieldId: 'n:p3', players: [] }, PUB, 'p1'],
  [{ kind: 'normal', fieldId: 'zz', players: [] }, PUB, 'p1'],
  [{ kind: 'normal', fieldId: 'n:p9', players: [] }, PUB, 'p1'],
];
const EMOTES = [
  null,
  [{ playerId: 'p1', id: 'a', seq: 1, at: 1000 }],
  [{ playerId: 'p1', id: 'a', seq: 1, at: 1000 }, { playerId: 'p1', id: 'b', seq: 2, at: 1100 }],
  [{ playerId: 'p1', id: 'a', seq: 2, at: 1000 }, { playerId: 'p1', id: 'b', seq: 1, at: 1100 }],
  [{ playerId: 'p1', id: 'a', seq: 1, at: 200 }, { playerId: 'p2', id: 'c', seq: 1, at: 900 }],
  [{ playerId: 'p1', id: 'a', seq: 1, at: 5000 }, { playerId: 'p2', id: 'c', seq: 1, at: 900 }],
  [{ playerId: 'p2', id: 'c', seq: 1, at: 900 }, { playerId: 'p1', id: 'a', seq: 1, at: 1000 }, { playerId: 'p1', id: 'b', seq: 3, at: 1100 }],
  [5, { playerId: 'p1', id: 'a', seq: 1, at: 1000 }],
];

const outs = {
  own: ['p1', 5, null].map((x) => W.ownFieldId(x)),
  home: HOME.map(([id, pub]) => W.homeFieldId(pub, id)),
  cycle: CYCLES.map(([f, c, d]) => W.cycleField(f, c, d)),
  target: TARGETS.map(([p, pub, me]) => W.watchTarget(p, pub, me)),
  switch: SWITCH.map(([pub, w, me, sp]) => W.switcherLabel(pub, w, me, sp)),
  label: LABELS.map(([f, pub, me]) => W.fieldLabel(f, pub, me)),
  bubbles: EMOTES.map((e) => W.activeBubbles(e, 2000)),
};
const checks = [{
  name: 'uiwatch', out: canon(outs),
  spec: { pub: PUB, pubPrep: PUB_PREP, home: HOME, cycles: CYCLES, targets: TARGETS, switch: SWITCH, labels: LABELS, emotes: EMOTES },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
