// tools/dump-shared-assetpaths.mjs
//
// shared/assetPaths.js 与 shared/media.js 的纯逻辑对拍。
// 用法：node tools/dump-shared-assetpaths.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/sharedassetpaths.dump.json');
const A = await import('../reference/app/shared/assetPaths.js');
const M = await import('../reference/app/shared/media.js');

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

const SPLIT = [
  '/assets/~0123456789abcdef/x.png', '/assets/x.png', '/fonts/~deadBEEF/x', '/fonts/~deadbeef/x',
  '/media/~0123456789abcdef/bgm/a', '/media/~0123456789abcdef', '/assets/', '/',
  '/p/~0123456789abcdef/a.mp3', null, 5,
];
const HASHED = [
  ['/assets/x.png', '0123456789abcdef'], ['/assets/x.png', 'XYZ'], ['/assets/~aaaaaaaaaaaaaaaa/x', '0123456789abcdef'],
  ['/x', '0123456789abcdef'], ['/assets/', '0123456789abcdef'], ['/media/a.mp3', null],
  ['/fonts/f.woff', 'DEADBEEF01234567'], [null, '0123456789abcdef'],
];
const UNHASHED = ['/assets/~0123456789abcdef/x.png', '/assets/x.png', '/media/~0123456789abcdef/a', 5, null];
const TRAFFIC = [
  '/media/bgm/a', '/assets/~0123456789abcdef/audio/x', '/assets/audio/x.mp3', '/p/a.mp3', '/p/a.ogg', '/p/a.png',
  '/p/noext', '/p/a.bin', '/assets/char/x.png', '/fonts/f.woff', '/icons/i.png', '/packs/p/x.json', '/packs/p/x.png',
  '/data/x.json', '/i18n/en.json', '/x.json', '/', '/lobby/', '/app.js', '/x.mjs', '/a.css', '/a.html', '/a.map',
  '/x.webmanifest', '/vendor/x', '/sim/x', '/shared/x', '/healthz', '/other',
];

const outs = {
  hashHex: A.ASSET_HASH_HEX,
  roots: A.HASHED_ROOTS,
  cats: A.TRAFFIC_CATEGORIES,
  split: SPLIT.map((p) => A.splitHashedPath(p)),
  hashed: HASHED.map(([p, h]) => A.hashedPath(p, h)),
  unhashed: UNHASHED.map((u) => A.unhashedUrl(u)),
  traffic: TRAFFIC.map((p) => A.trafficCategory(p)),
  media: { prefix: M.MEDIA_PREFIX, exts: M.AUDIO_EXTS },
};
const checks = [{
  name: 'sharedassetpaths', out: canon(outs),
  spec: { split: SPLIT, hashed: HASHED, unhashed: UNHASHED, traffic: TRAFFIC },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
