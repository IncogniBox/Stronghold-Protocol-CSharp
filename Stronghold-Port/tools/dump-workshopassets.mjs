// tools/dump-workshopassets.mjs
//
// server/workshop.js 的资源声明校验对拍：`assetsIssues` / `assetsMirrorIssues` / `readSha256Sidecar` / 包内路径解析。
// workshop.js 顶层要建目录，不能 import；判据按源码逐字抄一份，文件系统用假 fs。
// 用法：node tools/dump-workshopassets.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import path from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/workshopassets.dump.json');

// ---- 抄自 server/workshop.js 的判据 ------------------------------------------------------------------------------

const ASSETS_FILE_CODES = Object.freeze({
  CONTAINER: 'ASSETS_BAD_CONTAINER',
  MANIFEST: 'ASSETS_BAD_MANIFEST',
  VERIFY_FAILED: 'ASSETS_VERIFY_FAILED',
  VERIFY_UNAVAILABLE: 'ASSETS_VERIFY_UNAVAILABLE',
});

function resolveInsidePack(packDir, rel) {
  const dir = path.posix.resolve(packDir);
  const abs = path.posix.join(dir, ...String(rel).split('/'));
  return abs === dir || !abs.startsWith(dir + '/') ? null : abs;
}

function readSha256Sidecar(fs, containerAbs, verify) {
  let text;
  try { text = fs.readFileSync(`${containerAbs}.${verify}`, 'utf8'); } catch { return null; }
  const m = /^\s*([0-9a-fA-F]{64})(\s|$)/.exec(text);
  return m ? m[1].toLowerCase() : null;
}

function assetsIssues(pack, packDir, fs) {
  const issues = [];
  const decl = pack && pack.assets;
  if (!decl) return { issues, digest: null, containerAbs: null, manifestAbs: null };
  if (typeof packDir !== 'string' || !packDir) return { issues, digest: null, containerAbs: null, manifestAbs: null };
  const containerAbs = resolveInsidePack(packDir, decl.container);
  const manifestAbs = resolveInsidePack(packDir, decl.manifest);
  const isFile = (abs) => { try { return !!abs && fs.statSync(abs).isFile(); } catch { return false; } };
  if (!isFile(containerAbs)) {
    issues.push({
      code: ASSETS_FILE_CODES.CONTAINER,
      reason: `assets.container "${decl.container}" is declared in pack.json but is not a readable file inside the pack`
        + (containerAbs ? '' : ' (or it resolves outside the pack)'),
    });
  }
  if (!isFile(manifestAbs)) {
    issues.push({
      code: ASSETS_FILE_CODES.MANIFEST,
      reason: `assets.manifest "${decl.manifest}" is declared in pack.json but is not a readable file inside the pack`
        + (manifestAbs ? '' : ' (or it resolves outside the pack)'),
    });
  }
  if (issues.length) return { issues, digest: null, containerAbs, manifestAbs };
  const algorithm = decl.verify || 'sha256';
  const declared = readSha256Sidecar(fs, containerAbs, algorithm);
  if (!declared) {
    issues.push({
      code: ASSETS_FILE_CODES.VERIFY_UNAVAILABLE,
      reason: `assets.verify "${algorithm}" was declared but "${decl.container}.${algorithm}" is not a readable <${algorithm}> digest next to the container`,
    });
    return { issues, digest: null, containerAbs, manifestAbs };
  }
  let actual;
  try { actual = fs.hashFile(containerAbs); } catch (e) {
    issues.push({
      code: ASSETS_FILE_CODES.VERIFY_FAILED,
      reason: `assets.container "${decl.container}" could not be read for ${algorithm} verification: ${e && e.message ? e.message : String(e)}`,
    });
    return { issues, digest: null, containerAbs, manifestAbs };
  }
  if (actual !== declared) {
    issues.push({
      code: ASSETS_FILE_CODES.VERIFY_FAILED,
      reason: `assets.container "${decl.container}" does not match its declared ${algorithm}: "${decl.container}.${algorithm}" says ${declared}, the file hashes to ${actual}`,
    });
    return { issues, digest: null, containerAbs, manifestAbs };
  }
  return { issues, digest: declared, containerAbs, manifestAbs };
}

function assetsMirrorIssues(pack, digest) {
  const out = [];
  const mirrors = pack && pack.assets && Array.isArray(pack.assets.mirrors) ? pack.assets.mirrors : [];
  if (!mirrors.length) return out;
  const known = typeof digest === 'string' && /^[0-9a-f]{64}$/.test(digest) ? digest : null;
  for (const m of mirrors) {
    if (!m || typeof m.id !== 'string') continue;
    if (!known) {
      out.push({
        id: m.id, code: 'ASSETS_MIRROR_NO_DIGEST',
        reason: `assets.mirrors["${m.id}"] cannot be used: this pack's own container digest was not established, so there is nothing to compare its declared sha256 against`,
      });
      continue;
    }
    if (m.sha256 !== known) {
      out.push({
        id: m.id, code: 'ASSETS_MIRROR_DIGEST_MISMATCH',
        reason: `assets.mirrors["${m.id}"].sha256 is ${String(m.sha256)}, but the container inside the pack hashes to ${known} — a mirror may only serve the very bytes this pack ships, so this mirror is disabled`,
      });
    }
  }
  return out;
}

// ---- 假文件系统 ----------------------------------------------------------------------------------------------------

const makeFs = (files) => ({
  statSync(abs) {
    const f = files[abs];
    if (!f) throw new Error('ENOENT');
    return { isFile: () => f.isFile === true };
  },
  readFileSync(abs) {
    const f = files[abs];
    if (!f || typeof f.text !== 'string') throw new Error('ENOENT');
    return f.text;
  },
  hashFile(abs) {
    const f = files[abs];
    if (!f) throw new Error('ENOENT');
    if (f.hashThrows) throw new Error(f.hashThrows);
    return f.hash;
  },
});

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const GOOD = 'a'.repeat(64);
const DIR = '/w/p';
const FILES = {
  '/w/p/res/pack.zip': { isFile: true, text: '', hash: GOOD },
  '/w/p/res/pack.zip.sha256': { isFile: true, text: GOOD + '  pack.zip\n' },
  '/w/p/res/pack.zip.sha1': { isFile: true, text: '  ' + GOOD.toUpperCase() + '\tpack.zip' },
  '/w/p/res/manifest.json': { isFile: true, text: '{}' },
};

const ASSET_CASES = [
  { name: 'no-decl', pack: {}, packDir: DIR },
  { name: 'no-dir', pack: { assets: { container: 'res/pack.zip', manifest: 'res/manifest.json' } }, packDir: '' },
  { name: 'container-missing', pack: { assets: { container: 'res/nope.zip', manifest: 'res/manifest.json' } }, packDir: DIR },
  { name: 'manifest-missing', pack: { assets: { container: 'res/pack.zip', manifest: 'res/nope.json' } }, packDir: DIR },
  { name: 'outside', pack: { assets: { container: '../pack.zip', manifest: 'res/manifest.json' } }, packDir: DIR },
  { name: 'sidecar-missing', pack: { assets: { container: 'res/pack.zip', manifest: 'res/manifest.json' } }, packDir: DIR, files: { '/w/p/res/pack.zip': { isFile: true, hash: GOOD }, '/w/p/res/manifest.json': { isFile: true } } },
  { name: 'sidecar-garbled', pack: { assets: { container: 'res/pack.zip', manifest: 'res/manifest.json' } }, packDir: DIR, files: { '/w/p/res/pack.zip': { isFile: true, hash: GOOD }, '/w/p/res/pack.zip.sha256': { isFile: true, text: 'not a digest' }, '/w/p/res/manifest.json': { isFile: true } } },
  { name: 'hash-throws', pack: { assets: { container: 'res/pack.zip', manifest: 'res/manifest.json' } }, packDir: DIR, files: { '/w/p/res/pack.zip': { isFile: true, hashThrows: 'EIO' }, '/w/p/res/pack.zip.sha256': { isFile: true, text: GOOD }, '/w/p/res/manifest.json': { isFile: true } } },
  { name: 'mismatch', pack: { assets: { container: 'res/pack.zip', manifest: 'res/manifest.json' } }, packDir: DIR, files: { '/w/p/res/pack.zip': { isFile: true, hash: 'b'.repeat(64) }, '/w/p/res/pack.zip.sha256': { isFile: true, text: GOOD }, '/w/p/res/manifest.json': { isFile: true } } },
  { name: 'ok', pack: { assets: { container: 'res/pack.zip', manifest: 'res/manifest.json' } }, packDir: DIR },
  { name: 'verify-sha1', pack: { assets: { container: 'res/pack.zip', manifest: 'res/manifest.json', verify: 'sha1' } }, packDir: DIR },
];

const MIRROR_CASES = [
  { name: 'no-mirrors', pack: {}, digest: GOOD },
  { name: 'no-digest', pack: { assets: { mirrors: [{ id: 'm1', sha256: GOOD }] } }, digest: null },
  { name: 'bad-digest', pack: { assets: { mirrors: [{ id: 'm1', sha256: GOOD }] } }, digest: 'XYZ' },
  { name: 'mismatch', pack: { assets: { mirrors: [{ id: 'm1', sha256: 'b'.repeat(64) }] } }, digest: GOOD },
  { name: 'match', pack: { assets: { mirrors: [{ id: 'm1', sha256: GOOD }] } }, digest: GOOD },
  { name: 'no-id', pack: { assets: { mirrors: [{ sha256: GOOD }, { id: 'm2', sha256: GOOD }] } }, digest: GOOD },
  { name: 'sha-non-string', pack: { assets: { mirrors: [{ id: 'm1', sha256: 5 }] } }, digest: GOOD },
];

// ---- 输出 ---------------------------------------------------------------------------------------------------------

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

const assetsOut = ASSET_CASES.map((c) => {
  const fs = makeFs(c.files || FILES);
  return assetsIssues(c.pack, c.packDir, fs);
});
const mirrorOut = MIRROR_CASES.map((c) => assetsMirrorIssues(c.pack, c.digest));

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [
    { name: 'workshopassets', spec: { assets: ASSET_CASES, mirrors: MIRROR_CASES, dir: DIR, good: GOOD, files: FILES }, out: canon(assetsOut) },
    { name: 'workshopmirrors', spec: { assets: ASSET_CASES, mirrors: MIRROR_CASES, dir: DIR, good: GOOD, files: FILES }, out: canon(mirrorOut) },
  ],
}, null, 1));
console.log('wrote', OUT);
