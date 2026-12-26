// tools/dump-workshopoperators.mjs
//
// shared/workshop.js 的自选池干员条目（workshopOperatorEntries）与助战池条目（workshopSupportEntries）。
// 用法：node tools/dump-workshopoperators.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'workshopoperators.dump.json');
const W = await import('../reference/app/shared/workshop.js');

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
const jsonSafe = (v) => (v === undefined ? undefined : JSON.parse(JSON.stringify(v)));

const FORMS = { '0/1/1/0': { a: 1 }, '2/60/7/3': { b: 2 } };
const DATA = {
  backups: {
    units: {
      op1: { name: 'Op One', rarity: 6, profession: 'WARRIOR', subProfessionId: 'sub1', forms: FORMS },
      op2: { name: 'Op Two', rarity: 5, profession: 'SNIPER', subProfessionId: 'sub2', forms: FORMS },
      op3: { name: 'Op Three', rarity: 6, profession: 'CASTER', subProfessionId: 'sub3', forms: { '0/1/1/0': {} } },
      op4: { name: 'Op Four', rarity: 6, profession: 'TANK', subProfessionId: 'sub4', forms: FORMS },
      op5: { name: 'Op Five', profession: 'MEDIC', subProfessionId: 'sub5', forms: FORMS },
      op6: 'nope',
    },
    diy: {
      slots: {
        slot_a: { tier: 6, goldenId: 'slot_b' },
        slot_b: { tier: 6 },
      },
      ownedPool: ['op1'],
    },
  },
  chess: {
    slot_a: { status: { phase: 0, level: 1, skillLevel: 1, equipLevel: 0 } },
    slot_b: { status: { phase: 2, level: 60, skillLevel: 7, equipLevel: 3 } },
  },
  bonds: { egirShip: {} },
};

const OP_PACKS = [
  {
    id: 'b',
    operators: {
      op1: { powers: ['p1'], bonds: ['egirShip'] },
      op2: {},
      op3: {},
      op4: { bonds: ['nope'] },
      op5: {},
      op6: {},
      missing: {},
    },
  },
  { id: 'a', operators: { op1: { powers: ['dup'] }, op2: {} } },
  { id: 'c' },
  null,
];

const SUPPORT_DATA = {
  ...DATA,
  chess: {
    ...DATA.chess,
    sup1: { tier: 3 },
    sup2: {},
    sup3: { tier: 7 },
  },
};
const SUPPORT_PACKS = [
  { id: 'b', support: ['sup1', 'foreign'], files: { chess: { sup1: {}, foreignX: {} } } },
  { id: 'a', support: ['sup2', 'sup3', 'sup4'], files: { chess: { sup2: {}, sup3: {}, sup4: { tier: 4 } } } },
  { id: 'd', support: ['sup5'], files: { chess: { sup5: 'x' } } },
  { id: 'c', support: 'nope', files: { chess: {} } },
  null,
];

const operators = [
  { data: DATA, packs: OP_PACKS },
  { data: null, packs: OP_PACKS },
  { data: DATA, packs: null },
].map((c) => ({ data: jsonSafe(c.data), packs: jsonSafe(c.packs), out: jsonSafe(W.workshopOperatorEntries(jsonSafe(c.data), jsonSafe(c.packs))) }));

const support = [
  { data: SUPPORT_DATA, packs: SUPPORT_PACKS },
  { data: null, packs: SUPPORT_PACKS },
  { data: SUPPORT_DATA, packs: [] },
].map((c) => ({ data: jsonSafe(c.data), packs: jsonSafe(c.packs), out: jsonSafe(W.workshopSupportEntries(jsonSafe(c.data), jsonSafe(c.packs))) }));

const spec = { operators, support };
const outs = { operators: canon(operators), support: canon(support) };
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'workshopoperators', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'outlen', canon(spec).length);
