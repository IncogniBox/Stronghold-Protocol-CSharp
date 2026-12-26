// tools/dump-modsurface.mjs
//
// shared/modSurface.js 的对拍：包面清单（47 条）、id 索引、冻结账本、账本判据、锚点符号表。
// 用法：node tools/dump-modsurface.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'modsurface.dump.json');
const M = await import('../reference/app/shared/modSurface.js');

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

const table = M.MOD_SURFACE.map((s) => ({
  id: s.id,
  layer: s.layer,
  decl: s.decl,
  anchors: s.anchors.map((a) => {
    const o = { symbol: a.symbol };
    if (a.members !== undefined) o.members = a.members;
    if (a.module !== undefined) o.module = a.module;
    return o;
  }),
  requires: s.requires,
  files: s.files,
  tests: s.tests,
  spec: s.spec,
}));

const byIdKeys = [...M.MOD_SURFACE_BY_ID.keys()];
const ids = M.MOD_SURFACE_IDS.slice();
const frozen = Object.fromEntries(Object.entries(M.MOD_SURFACE_FROZEN).map(([k, v]) => [k, [...v]]));
const anchors = M.modSurfaceAnchorSymbols();

const LEDGER_CASES = [
  { ids: null, gen: 1 },
  { ids, gen: 1 },
  { ids, gen: 2 },
  { ids: ids.slice(0, 10), gen: 1 },
  { ids: ids.slice(1), gen: 1 },
  { ids: [], gen: 1 },
  { ids: ['content'], gen: 1 },
  { ids, gen: '1' },
  { ids, gen: '01' },
  { ids, gen: 0 },
  { ids, gen: 'x' },
];
const ledger = LEDGER_CASES.map((c) => ({
  ids: c.ids,
  gen: c.gen,
  out: M.surfaceLedgerIssues(c.ids, c.gen),
}));

const spec = { table, byIdKeys, ids, frozen, anchors, ledger };
const outs = {
  table: canon(table),
  byIdKeys: canon(byIdKeys),
  ids: canon(ids),
  frozen: canon(frozen),
  anchors: canon(anchors),
  ledger: canon(ledger),
};
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'modsurface', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'surfaces', table.length, 'anchors', anchors.length, 'ledger', ledger.length);
