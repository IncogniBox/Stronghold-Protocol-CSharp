// tools/dump-modalign.mjs
//
// public/js/mods/align.js 的对拍：这一局用哪张数据面、以及「我到底有没有这个房间的包」（含未知包与缺件计数）。
// align.js 在 Node 里能直接 import（sync / store 都是惰性的），所以这里用真的那份；本地字节用真 sha256 造。
// 用法：node tools/dump-modalign.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { planAlignment, missingPackIds, roomDataBase } from '../reference/app/public/js/mods/align.js';
import { modDigest, modManifestDigest, sha256Hex } from '../reference/app/shared/modIdentity.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/modalign.dump.json');

const MOD_PREFIX = 'mods/';
const modKey = (packId, path) => `${MOD_PREFIX}${packId}/${path}`;
const enc = (s) => new TextEncoder().encode(s);

const FILES = {
  aaa: [
    { path: 'pack.json', bytes: enc('{"id":"aaa"}') },
    { path: 'kits/x.js', bytes: enc('export default 1') },
    { path: 'assets/a b.bin', bytes: new Uint8Array([0, 1, 2, 255]) },
  ],
  bbb: [{ path: 'pack.json', bytes: enc('{"id":"bbb"}') }],
};
const packs = Object.keys(FILES).map((id) => {
  const files = FILES[id].map((f) => ({
    path: f.path, bytes: f.bytes.length, sha256: sha256Hex(f.bytes), canonical: sha256Hex('canon:' + id + ':' + f.path),
  }));
  return { id, files, hash: modManifestDigest(files.map((f) => ({ path: f.path, hash: f.canonical }))) };
});
const catalog = { packs };
const [PACK_A, PACK_B] = packs;
const FULL_DIGEST = modDigest([{ id: 'aaa', hash: PACK_A.hash }, { id: 'bbb', hash: PACK_B.hash }]);

const storeOf = (present, corrupt = []) => {
  const map = new Map();
  for (const id of Object.keys(FILES)) for (const f of FILES[id]) {
    const key = modKey(id, f.path);
    if (present.includes(key)) map.set(key, corrupt.includes(key) ? new Uint8Array([9, 9, 9]) : f.bytes);
  }
  return { has: (k) => map.has(k), read: async (k) => (map.has(k) ? map.get(k) : null) };
};

const allKeys = Object.keys(FILES).flatMap((id) => FILES[id].map((f) => modKey(id, f.path)));
const STORE_CASES = [
  { name: 'all', present: allKeys, corrupt: [] },
  { name: 'partial', present: ['mods/aaa/pack.json', 'mods/aaa/kits/x.js'], corrupt: [] },
  { name: 'empty', present: [], corrupt: [] },
  { name: 'corrupt', present: allKeys, corrupt: ['mods/bbb/pack.json'] },
];

const MODS_CASES = [
  null,
  { packs: [] },
  { digest: FULL_DIGEST, packs: [{ id: 'aaa', hash: PACK_A.hash }, { id: 'bbb', hash: PACK_B.hash }] },
  { digest: '0'.repeat(64), packs: [{ id: 'aaa', hash: PACK_A.hash }, { id: 'bbb', hash: PACK_B.hash }] },
  { digest: FULL_DIGEST, packs: [{ id: 'ccc', hash: 'h' }] },
  { digest: modDigest([{ id: 'aaa', hash: PACK_A.hash }]), packs: [{ id: 'aaa', hash: PACK_A.hash }] },
  { digest: FULL_DIGEST, packs: [{ id: 'bbb', hash: PACK_A.hash }] },
];

const ROOM_DATA = [
  [null, null],
  [{ digest: FULL_DIGEST }, null],
  [{ digest: FULL_DIGEST }, { digest: FULL_DIGEST }],
  [{ digest: 'x' }, null],
  [{ digest: '0'.repeat(64) }, null],
  [null, { digest: FULL_DIGEST }],
  [{ digest: FULL_DIGEST.toUpperCase() }, null],
];

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') {
    const buf = new ArrayBuffer(8), f = new Float64Array(buf), u = new BigUint64Array(buf);
    f[0] = v;
    return '0x' + u[0].toString(16).padStart(16, '0');
  }
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const plans = [];
for (const sc of STORE_CASES) {
  const store = storeOf(sc.present, sc.corrupt);
  const row = [];
  for (const m of MODS_CASES) {
    const plan = await planAlignment({ catalog, mods: m, store });
    row.push({ plan, missing: missingPackIds(plan) });
  }
  plans.push(row);
}

const out = {
  roomData: ROOM_DATA.map(([m, w]) => roomDataBase(m, w)),
  plans,
  prefixes: { ROOM_DATA_PREFIX: '/room-data/', DATA_PREFIX: '/data/' },
};

const spec = {
  catalog,
  files: Object.fromEntries(Object.keys(FILES).flatMap((id) => FILES[id].map((f) => [modKey(id, f.path),
    Buffer.from(f.bytes).toString('hex')]))),
  storeCases: STORE_CASES,
  modsCases: MODS_CASES,
  roomData: ROOM_DATA,
};
const checks = [{ name: 'modalign', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
