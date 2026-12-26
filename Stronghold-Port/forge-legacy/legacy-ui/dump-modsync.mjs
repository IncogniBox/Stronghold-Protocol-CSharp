// tools/dump-modsync.mjs
//
// public/js/mods/sync.js 的纯判据对拍：文件 URL、缺文件清单、「我真的有这些包」的重算哈希、整组摘要。
// mods/sync.js 本身 import 浏览器 fetch / store，Node 里起不来；判据按源码抄一份，
// 真值（modManifestDigest / modDigest / sha256Hex）从 shared/modIdentity.js import。
// 用法：node tools/dump-modsync.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { modDigest, modManifestDigest, sha256Hex } from '../reference/app/shared/modIdentity.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/modsync.dump.json');

const MOD_PREFIX = 'mods/';
const modKey = (packId, path) => `${MOD_PREFIX}${packId}/${path}`;
const fileUrl = (packId, path, prefix = '/mods/file/') => prefix + [packId, ...String(path).split('/')].map(encodeURIComponent).join('/');
const filesOfPack = (pack, packId) => (Array.isArray(pack?.files) ? pack.files : [])
  .filter((f) => f && typeof f.path === 'string').map((f) => ({ ...f, packId }));

const missing = (catalog, packIds, store) => {
  const wanted = packIds == null ? null : new Set(packIds);
  const files = [];
  for (const pack of Array.isArray(catalog?.packs) ? catalog.packs : []) {
    if (!pack || typeof pack.id !== 'string') continue;
    if (wanted && !wanted.has(pack.id)) continue;
    for (const file of filesOfPack(pack, pack.id)) if (typeof file.sha256 === 'string') files.push(file);
  }
  return files.filter((f) => !store.has(modKey(f.packId, f.path)));
};

const localPackHash = (packId, store, catalog = null, { verifyBytes = false } = {}) => {
  const pack = (Array.isArray(catalog?.packs) ? catalog.packs : []).find((p) => p && p.id === packId);
  if (!pack) return null;
  const files = filesOfPack(pack, packId);
  const pairs = [];
  for (const file of files) {
    if (typeof file.canonical !== 'string') return null;
    const stored = store.read(modKey(packId, file.path));
    if (stored == null) return null;
    if (verifyBytes && (typeof file.sha256 !== 'string' || sha256Hex(stored) !== file.sha256)) return null;
    pairs.push({ path: file.path, hash: file.canonical });
  }
  return modManifestDigest(pairs);
};

const localSetDigest = (entries, store, catalog = null) => {
  const list = Array.isArray(entries) ? entries : [];
  if (!list.length) return null;
  const verified = [];
  for (const entry of list) {
    if (!entry || typeof entry.id !== 'string') return null;
    const hash = localPackHash(entry.id, store, catalog);
    if (hash === null) return null;
    verified.push({ id: entry.id, hash });
  }
  const sorted = [...verified].sort((a, b) => (a.id < b.id ? -1 : a.id > b.id ? 1 : 0));
  return { digest: modDigest(sorted), packs: sorted };
};

// ---- 数据 ---------------------------------------------------------------------------------------------------------

const enc = (s) => new TextEncoder().encode(s);
const bytesOf = (s) => enc(s);

const FILES = {
  'aaa': [
    { path: 'pack.json', bytes: bytesOf('{"id":"aaa"}') },
    { path: 'kits/x.js', bytes: bytesOf('export default 1') },
    { path: 'assets/a b.bin', bytes: new Uint8Array([0, 1, 2, 255]) },
  ],
  'bbb': [
    { path: 'pack.json', bytes: bytesOf('{"id":"bbb"}') },
  ],
};

const packs = Object.keys(FILES).map((id) => {
  const files = FILES[id].map((f) => ({
    path: f.path,
    bytes: f.bytes.length,
    sha256: sha256Hex(f.bytes),
    canonical: sha256Hex('canon:' + id + ':' + f.path),
  }));
  return { id, files, hash: modManifestDigest(files.map((f) => ({ path: f.path, hash: f.canonical }))) };
});
const catalog = { packs };

const storeOf = (present, corrupt = []) => {
  const map = new Map();
  for (const id of Object.keys(FILES)) {
    for (const f of FILES[id]) {
      const key = modKey(id, f.path);
      if (!present.includes(key)) continue;
      map.set(key, corrupt.includes(key) ? new Uint8Array([9, 9, 9]) : f.bytes);
    }
  }
  return { has: (k) => map.has(k), read: (k) => (map.has(k) ? map.get(k) : null) };
};

const allKeys = Object.keys(FILES).flatMap((id) => FILES[id].map((f) => modKey(id, f.path)));
const STORE_CASES = [
  { name: 'empty', present: [], corrupt: [] },
  { name: 'one', present: ['mods/aaa/pack.json'], corrupt: [] },
  { name: 'all', present: allKeys, corrupt: [] },
  { name: 'corrupt', present: allKeys, corrupt: ['mods/aaa/pack.json'] },
  { name: 'noaaa', present: allKeys.filter((k) => !k.startsWith('mods/aaa/')), corrupt: [] },
];

const URLS = [
  ['aaa', 'pack.json'],
  ['aaa', 'assets/a b.bin'],
  ['中文', 'x/y+z.txt'],
  ['aaa', '100%/a&b'],
];

const ENTRIES = [
  [{ id: 'aaa', hash: 'h1' }, { id: 'bbb', hash: 'h2' }],
  [{ id: 'bbb', hash: 'h2' }, { id: 'aaa', hash: 'h1' }],
  [{ id: 'aaa', hash: 'h1' }],
  [],
  [{ id: 'ccc', hash: 'h3' }],
  [{ hash: 'h1' }],
];

const caseOut = STORE_CASES.map((c) => {
  const store = storeOf(c.present, c.corrupt);
  return {
    missingAll: missing(catalog, null, store),
    missingAaa: missing(catalog, ['aaa'], store),
    missingBbb: missing(catalog, ['bbb'], store),
    hashAaa: localPackHash('aaa', store, catalog),
    hashAaaVerify: localPackHash('aaa', store, catalog, { verifyBytes: true }),
    hashBbb: localPackHash('bbb', store, catalog),
    hashUnknown: localPackHash('ccc', store, catalog),
    hashNoCatalog: localPackHash('aaa', store, null),
    setDigest: localSetDigest(ENTRIES[0], store, catalog),
    setDigestBbb: localSetDigest(ENTRIES[2], store, catalog),
  };
});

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

const out = {
  urls: URLS.map(([p, f]) => fileUrl(p, f)),
  filesOfPack: { aaa: filesOfPack(packs[0], 'aaa'), none: filesOfPack(null, 'x') },
  cases: caseOut,
  emptySet: STORE_CASES.map((c) => localSetDigest([], storeOf(c.present, c.corrupt), catalog)),
  badEntry: STORE_CASES.map((c) => localSetDigest(ENTRIES[5], storeOf(c.present, c.corrupt), catalog)),
  digests: [localSetDigest(ENTRIES[0], storeOf(allKeys), catalog), localSetDigest(ENTRIES[1], storeOf(allKeys), catalog)],
  missingNoCatalog: missing(null, null, storeOf(allKeys)),
};

const spec = {
  catalog,
  files: Object.fromEntries(Object.keys(FILES).flatMap((id) => FILES[id].map((f) => [modKey(id, f.path),
    Buffer.from(f.bytes).toString('hex')]))),
  storeCases: STORE_CASES,
  urls: URLS,
  entries: ENTRIES,
};
const checks = [{ name: 'modsync', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
