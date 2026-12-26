// tools/dump-botformationcandidates.mjs
//
// 上游 0.4 `server/match/botFormationCandidates.js` 的纯逻辑对拍：
// formationRelations / preservesFormation / refineFormationSteps。
// 用法：node tools/dump-botformationcandidates.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/botformationcandidates.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const F = await import(pathToFileURL(resolve(ROOT, '..', '..', '上游', 'v0.4.2',
  'server/match/botFormationCandidates.js')).href);

const buf = new ArrayBuffer(8), f64 = new Float64Array(buf), u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Set) return '{"__set":[' + [...v].sort().map(canon).join(',') + ']}';
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const MODEL = {
  routes: [
    { fly: false, n: 1, tiles: ['1,1', '1,2', '1,3', '1,4'] },
    { fly: true, n: 2, tiles: ['2,1', '2,2', '2,3'] },
  ],
};
const unit = (uid, key, over = {}) => ({
  uid, key, kind: 'op', heal: false, dps: 10, ground: true, air: false, block: 1,
  rec: { attackKind: 'normal', stats: { blockCnt: 1 } }, cover: new Set([key]),
  ...over,
});
const UNITS = [
  unit(1, '1,2', { cover: new Set(['1,1', '1,2', '1,3']) }),
  unit(2, '1,3', { cover: new Set(['1,3', '1,4']) }),
  unit(3, '2,1', { ground: false, air: true, cover: new Set(['2,1', '2,2']) }),
  unit(4, '4,4', { heal: true, dps: 0, block: 0, cover: new Set(['1,2']) }),
  unit(5, '1,1', { kind: 'token', cover: new Set(['1,1']) }),
];

const rel = (r) => ({
  contacts: r.contacts, active: r.active, held: r.held, air: r.air, healed: r.healed, rank: r.rank,
});

const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

add('relations', rel(F.formationRelations(MODEL, UNITS)), {});

const before = F.formationRelations(MODEL, UNITS);
const after = F.formationRelations(MODEL, [
  unit(1, '1,1', { cover: new Set(['1,1', '1,2']) }),
  ...UNITS.slice(1),
]);
add('preserves', [
  F.preservesFormation(before, after),
  F.preservesFormation(before, before),
  F.preservesFormation(after, before),
], {});

const places = (u) => {
  const out = [];
  for (const key of ['1,1', '1,2', '1,3', '1,4', '2,2']) {
    for (const dir of ['RIGHT', 'UP', 'DOWN', 'LEFT']) {
      out.push(unit(u.uid, key, {
        kind: u.kind, heal: u.heal, dps: u.dps, ground: u.ground, air: u.air, block: u.block,
        rec: u.rec, cover: new Set([key, dir === 'RIGHT' ? key : '0,0']), dir,
      }));
    }
  }
  return out;
};
const drain = (gen) => {
  let r = gen.next();
  while (!r.done) r = gen.next();
  return r.value;
};
const refined = drain(F.refineFormationSteps(MODEL, UNITS, places));
add('refine', refined.map((u) => ({ uid: u.uid, key: u.key, dir: u.dir })), {});
const refined1 = drain(F.refineFormationSteps(MODEL, UNITS, places, { passes: 1 }));
add('refine1', refined1.map((u) => ({ uid: u.uid, key: u.key, dir: u.dir })), {});
const none = drain(F.refineFormationSteps(MODEL, UNITS, places, { passes: 0 }));
add('refine0', none.map((u) => u.key), {});

writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'checks', checks.length);
