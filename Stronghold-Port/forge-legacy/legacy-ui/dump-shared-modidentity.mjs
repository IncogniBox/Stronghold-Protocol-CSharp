// tools/dump-shared-modidentity.mjs
//
// shared/modIdentity.js 的纯逻辑对拍。
// 用法：node tools/dump-shared-modidentity.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/sharedmodidentity.dump.json');
const M = await import('../reference/app/shared/modIdentity.js');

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

const H64 = 'a'.repeat(64);
const ENTRY_A = { id: 'pack-a', hash: H64, layer: 'A', combat: false };
const ENTRY_B = { id: 'pack-b', hash: 'b'.repeat(64), layer: 'C', combat: true, api: '>=0.3.0' };
const IDS = ['abc', 'a', '-bad', 'a b', '', 5, 'a'.repeat(33), 'A_1-x'];
const ENTRIES = [
  ENTRY_A, ENTRY_B, null, 'x', { id: 'p', hash: H64 },
  { id: 'p', hash: H64, layer: 'D', combat: true },
  { id: 'p', hash: 'XYZ', layer: 'A', combat: true },
  { id: 'p', hash: H64, layer: 'A', combat: 'true' },
  { id: 'p', hash: H64, layer: 'A', combat: true, api: 5 },
  { id: 'p', hash: H64, layer: 'A', combat: true, api: null },
  { id: 'p', hash: H64, layer: 'A', combat: true, api: 'x'.repeat(61) },
];
const LONG_LIST = Array.from({ length: 65 }, (_, i) => ({ id: 'p' + i, hash: H64, layer: 'A', combat: false }));
const LISTS = [[], null, [ENTRY_A], [ENTRY_A, ENTRY_A], [ENTRY_B, ENTRY_A], [null], LONG_LIST];
const STRINGS = ['', 'abc', '中文', 'x'.repeat(100)];
const CANON = [null, 5, 'x', true, [1, 'a'], { b: 1, a: [2], c: null }, { z: { y: [ { x: 1 } ] } }];
const MANIFESTS = [
  null, [],
  [{ path: 'b.js', hash: 'b' }, { path: 'a.js', hash: 'a' }],
  [{ path: 'a.js', hash: 'a' }, { path: 'a.js', hash: 'c' }],
  [{ path: 5, hash: 'a' }, { path: 'a.js' }],
];
const DIGESTS = [null, [], [ENTRY_A], [ENTRY_B, ENTRY_A], [{ id: 'p', hash: 'x' }, ENTRY_A]];
const PINS = [
  [null, []],
  [{ packs: [] }, [ENTRY_A]],
  [{ packs: [{ id: 'pack-a', hash: H64 }] }, [ENTRY_A]],
  [{ packs: [{ id: 'pack-a', hash: 'c'.repeat(64) }, { id: 'pack-b', hash: ENTRY_B.hash }] }, [ENTRY_A]],
  [{ packs: [{ id: 'pack-a', hash: '' }] }, [ENTRY_A]],
  [{ packs: [{ id: 'pack-a' }] }, [{ id: 'pack-a', hash: '' }]],
  [{ packs: [{ id: '-bad', hash: H64 }] }, []],
];

const outs = {
  limits: M.MOD_LIMITS,
  layers: M.MOD_LAYERS,
  ids: IDS.map((v) => M.isModId(v)),
  entries: ENTRIES.map((v) => M.isModEntry(v)),
  lists: LISTS.map((v) => M.isModList(v)),
  digestable: [H64, 'x', 5, null].map((v) => M.isModDigest(v)),
  sha: STRINGS.map((s) => M.sha256Hex(s)),
  canonical: CANON.map((v) => M.canonicalJson(v)),
  manifestDigest: MANIFESTS.map((m) => M.modManifestDigest(m)),
  digest: DIGESTS.map((d) => M.modDigest(d)),
  set: [[], [ENTRY_A], [ENTRY_B, ENTRY_A], [ENTRY_A, null, { id: '-bad', hash: H64, layer: 'A', combat: false }]].map((l) => M.modSetOf(l)),
  drift: PINS.map(([p, l]) => M.modSetDrift(p, l)),
};
const checks = [{
  name: 'sharedmodidentity', out: canon(outs),
  spec: { ids: IDS, entries: ENTRIES, lists: LISTS, strings: STRINGS, canon: CANON, manifests: MANIFESTS, digests: DIGESTS, pins: PINS },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
