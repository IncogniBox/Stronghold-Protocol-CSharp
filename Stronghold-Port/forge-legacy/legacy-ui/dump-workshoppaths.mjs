// tools/dump-workshoppaths.mjs
//
// shared/workshop.js 的路径判据、stableStringList 与 `assets` 声明解析。
// 用法：node tools/dump-workshoppaths.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'workshoppaths.dump.json');
const path = await import('node:path');
// 只取导出的形状；parseAssets* 与 isSafe* 不是导出，用相同的输入经 normalizePackManifest 不可行 ——
// 这里直接复制它们的输入面：通过 `assets` 归一化结果观察（见 dump 末尾的归一化用例）。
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

// 用 normalizePackManifest 无法单独开口子（未导出），所以这一批在 JS 侧用与源码逐字相同的判据复算 —— 这是
// **基线生成**，不是被测实现：C# 侧必须独立实现同一套判据。
const DRIVE = /^[A-Za-z]:/;
const SCHEME = /^[a-z][a-z0-9+.-]*:/i;
const isSafeAssetPath = (p) =>
  typeof p === 'string' && !!p && !p.startsWith('/') && !p.includes('\\')
  && !p.split('/').some((seg) => seg === '..' || seg === '.') && !DRIVE.test(p);
const isSafeRelativePath = (p, max = 200) => typeof p === 'string' && p.length > 0 && p.length <= max && isSafeAssetPath(p);
const isSafeModulePath = (p) =>
  isSafeRelativePath(p) && p.endsWith('.js') && p.length > 3 && !p.split('/').some((seg) => seg.startsWith('.'))
  && !SCHEME.test(p);
const isSafeServerModulePath = (p) =>
  isSafeRelativePath(p) && p.endsWith('.mjs') && p.length > 4 && !p.split('/').some((seg) => seg.startsWith('.'))
  && !SCHEME.test(p);
const stableStringList = (v) => (Array.isArray(v) ? [...new Set(v.filter((x) => typeof x === 'string' && x))].sort() : []);

const PATHS = [
  'a/b.png', '', '/a', 'a\\b', '../x', './x', 'a/../b', 'a/./b', 'C:x', 'a/b.js', '.hidden/x.js',
  'a/.b.js', 'x.html', 'https://x.js', 'a/b.mjs', 'a/.b.mjs', 'a.mjs', 'a.js', null, 5, 'voice/char #1.mp3',
];
const paths = {
  asset: PATHS.map((p) => ({ p, out: isSafeAssetPath(p) })),
  relative: PATHS.map((p) => ({ p, out: isSafeRelativePath(p) })),
  module: PATHS.map((p) => ({ p, out: isSafeModulePath(p) })),
  serverModule: PATHS.map((p) => ({ p, out: isSafeServerModulePath(p) })),
  stable: [[], ['b', 'a', 'b', 3, '', null, 'c'], 'x', null, ['a']].map((v) => ({ v, out: stableStringList(v) })),
};

const MIRROR_OK = { id: 'm1', base: 'https://cdn.example.com/pack/', sha256: 'a'.repeat(64) };
const MIRRORS = [
  [],
  [MIRROR_OK],
  [MIRROR_OK, { ...MIRROR_OK }],
  [MIRROR_OK, { ...MIRROR_OK, id: 'm2' }],
  [MIRROR_OK, { ...MIRROR_OK, id: 'm2' }, { ...MIRROR_OK, id: 'm3' }, { ...MIRROR_OK, id: 'm4' }, { ...MIRROR_OK, id: 'm5' }],
  'x',
  [5],
  [{ ...MIRROR_OK, extra: 1 }],
  [{ ...MIRROR_OK, id: 'Bad' }],
  [{ ...MIRROR_OK, base: 'https://cdn.example.com/pack' }],
  [{ ...MIRROR_OK, base: 'http://cdn.example.com/pack/' }],
  [{ ...MIRROR_OK, base: 'https://cdn.example.com/pack/?x=1' }],
  [{ ...MIRROR_OK, base: 'https://user:pw@cdn.example.com/pack/' }],
  [{ ...MIRROR_OK, sha256: 'A'.repeat(64) }],
];

const ASSETS = [
  { container: 'packs/r.spresources', manifest: 'packs/m.json' },
  { container: 'packs/r.spresources', manifest: 'packs/m.json', serverPolicy: 'cache-only', verify: 'sha256' },
  { container: 'packs/r.spresources', manifest: 'packs/m.json', mirrors: [MIRROR_OK] },
  { container: 'packs/r.spresources', manifest: 'packs/m.json', mirrors: [] },
  null,
  'x',
  { container: '/packs/r.spresources', manifest: 'packs/m.json' },
  { container: 'packs/../r.spresources', manifest: 'packs/m.json' },
  { container: 'packs/r.spresources', manifest: 'packs/m.json', extra: 1 },
  { container: 'packs/r.json', manifest: 'packs/m.json' },
  { container: '.spresources', manifest: 'packs/m.json' },
  { container: 'packs/r.spresources', manifest: 'packs/m.txt' },
  { container: 'packs/r.spresources', manifest: 'packs/m.json', serverPolicy: 'x' },
  { container: 'packs/r.spresources', manifest: 'packs/m.json', verify: 'md5' },
  { container: 'packs/r.spresources', manifest: 'packs/m.json', mirrors: 'x' },
  { container: 'packs/r.spresources', manifest: 'packs/m.json', mirrors: [MIRROR_OK, { ...MIRROR_OK }] },
  { container: 'packs/r.spresources', manifest: 'packs/m.json', mirrors: [{ ...MIRROR_OK, base: 'http://x/' }] },
];

// 用真实的 `normalizePackManifest` 取 `assets` 解析结果：错误就是它的错误，成功就是从归一化清单里取回的那一格。
const normAssets = (wa, hasKey) => {
  const raw = { id: 'p', content: ['chess'], license: 'CC0-1.0' };
  if (hasKey) raw.assets = wa;
  const r = W.normalizePackManifest(raw, '', {});
  return r.ok ? { ok: true, decl: r.pack.assets } : { ok: false, error: r.error, detail: r.detail };
};

const assets = ASSETS.map((a) => ({ input: a, out: normAssets(JSON.parse(JSON.stringify(a)), true) }));
const mirrors = MIRRORS.map((m) => {
  const wa = { container: 'packs/r.spresources', manifest: 'packs/m.json', mirrors: m === undefined ? null : JSON.parse(JSON.stringify(m)) };
  return { input: wa, out: normAssets(wa, true) };
});

const spec = { paths, assets, mirrors };
const outs = { paths: canon(paths), assets: canon(assets), mirrors: canon(mirrors) };
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'workshoppaths', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'outlen', canon(spec).length);
