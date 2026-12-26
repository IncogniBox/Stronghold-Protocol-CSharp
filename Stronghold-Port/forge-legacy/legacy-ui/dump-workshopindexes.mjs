// tools/dump-workshopindexes.mjs
//
// shared/workshop.js：包图标索引（bondIcons / itemIcons）、跨包依赖裁决（adjudicatePackGraph）、报告摘要
// （workshopSummary）。用法：node tools/dump-workshopindexes.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'workshopindexes.dump.json');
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

const ICON_PACKS = [
  { id: 'b', bondIcons: { b1: 'icons/b1.png', b3: 'x #.png' }, itemIcons: { i2: 'i/two.png' } },
  { id: 'a', bondIcons: { b1: 'icons/a1.png', b2: 'x #2.png' }, itemIcons: { i1: 'i/one.png', i2: 'i/o2.png' } },
  { id: 'c', bondIcons: 'nope', itemIcons: { i3: 5 } },
  { id: 'd' },
];
const bondIcons = [
  { packs: ICON_PACKS, opts: {}, out: W.workshopBondIconIndex(jsonSafe(ICON_PACKS)) },
  { packs: ICON_PACKS, opts: { prefix: '/y/' }, out: W.workshopBondIconIndex(jsonSafe(ICON_PACKS), { prefix: '/y/' }) },
].map((c) => ({ packs: jsonSafe(c.packs), opts: c.opts, out: c.out }));
const itemIcons = [
  { packs: ICON_PACKS, opts: {}, out: W.workshopItemIconIndex(jsonSafe(ICON_PACKS)) },
  { packs: ICON_PACKS, opts: { prefix: '/z/' }, out: W.workshopItemIconIndex(jsonSafe(ICON_PACKS), { prefix: '/z/' }) },
].map((c) => ({ packs: jsonSafe(c.packs), opts: c.opts, out: c.out }));

const GRAPHS = [
  [{ id: 'a' }, { id: 'b', dependencies: [{ id: 'a' }] }],
  [{ id: 'a' }, { id: 'b', dependencies: [{ id: 'missing' }] }],
  [{ id: 'a', version: '1.0.0' }, { id: 'b', dependencies: [{ id: 'a', range: '>=2.0.0' }] }],
  [{ id: 'a', version: '2.1.0' }, { id: 'b', dependencies: [{ id: 'a', range: '>=2.0.0' }] }],
  [{ id: 'a' }, { id: 'b', dependencies: [{ id: 'a', range: '>=2.0.0' }] }],
  [{ id: 'a', version: '0.0.0' }, { id: 'b', dependencies: [{ id: 'a', range: '>=2.0.0' }] }],
  [{ id: 'a', conflicts: [{ id: 'b' }] }, { id: 'b' }],
  [{ id: 'b', conflicts: [{ id: 'a' }] }, { id: 'a' }],
  [{ id: 'a', version: '1.0.0', conflicts: [{ id: 'b', range: '>=2.0.0' }] }, { id: 'b', version: '1.0.0' }],
  [{ id: 'c', dependencies: [{ id: 'b' }] }, { id: 'b', dependencies: [{ id: 'a' }] },
    { id: 'a', dependencies: [{ id: 'missing' }] }],
  [{ id: 'a', dependencies: [{ id: 'b' }] }, { id: 'b', dependencies: [{ id: 'c' }] },
    { id: 'c', dependencies: [{ id: 'a' }] }],
  [{ id: 'a', version: '1.0.0' }, { id: 'a', version: '9.9.9' }, { id: 'b', dependencies: [{ id: 'a' }] }],
  [{ id: 'z' }, { id: 'y' }, { id: 'x', dependencies: [{ id: 'z' }, { id: 'y' }] }],
  null,
];
const adjudicate = GRAPHS.map((packs) => ({
  packs: jsonSafe(packs),
  out: jsonSafe(W.adjudicatePackGraph(jsonSafe(packs))),
}));

const RICH_REPORT = {
  packs: [
    { id: 'a', name: 'Alpha', files: { chess: { added: 2, overridden: 1 }, items: { added: 1, overridden: 0 }, skip: { added: 0, overridden: 0 } } },
    { id: 'b', name: 'Beta', files: {} },
    { id: 'c', name: 'Gamma', files: { stages: { added: 3, overridden: 2 } } },
  ],
  voices: { a: 3, b: 2, c: 1 },
  voiceLangs: { a: { jp: 2, en: 1 }, c: { cn: 1 } },
  bondIcons: { a: ['b1', 'b2'], b: ['b3'] },
  itemIcons: { a: ['i1'], c: ['i3'] },
  art: { a: ['chars.x', 'enemies.y'], b: ['tokens.z'] },
  skinsByPack: { a: 1, b: 2 },
  flatArt: { a: ['skills.s1', 'skills.s2', 'bonds.b1', 'audio.sfx.units.u1'], c: ['prof.sub.p1'] },
  support: { a: ['c1'] },
  operators: { b: ['op1', 'op2'] },
  looks: [{ pack: 'a', kind: 'enemy' }, { pack: 'a', kind: 'unit' }, { pack: 'b', kind: 'enemy' }],
  supportOff: false,
  errors: [{}, {}],
};
const RICH_REPORT_OFF = { ...RICH_REPORT, supportOff: true, errors: [] };
const summaries = [null, {}, { packs: [] }, RICH_REPORT, RICH_REPORT_OFF]
  .map((r) => ({ report: jsonSafe(r), out: W.workshopSummary(jsonSafe(r)) }));

const spec = { bondIcons, itemIcons, adjudicate, summaries };
const outs = {
  bondIcons: canon(bondIcons), itemIcons: canon(itemIcons), adjudicate: canon(adjudicate), summaries: canon(summaries),
};
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'workshopindexes', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'outlen', canon(spec).length);
