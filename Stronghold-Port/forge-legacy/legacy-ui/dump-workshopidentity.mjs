// tools/dump-workshopidentity.mjs
//
// server/workshop.js `identifyPack` + server/packFiles.js `listPackFiles` 的对拍：身份清单的七段贡献、
// kits 计数、layer / combat 推导。
// workshop.js 顶层要建目录，不能 import；两个函数按源码逐字抄一份，`sha256Hex` 用可控的假实现
// （`'h:' + input`），而**清单摘要** `modManifestDigest` 用 shared/modIdentity.js 的真函数。
// 用法：node tools/dump-workshopidentity.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import path from 'node:path';
import { modManifestDigest, canonicalJson, sha256Hex } from '../reference/app/shared/modIdentity.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/workshopidentity.dump.json');

// ---- 判据 ---------------------------------------------------------------------------------------------------------

function listPackFiles(packDir, fs) {
  const out = [];
  walk(packDir, '');
  return out.sort((a, b) => (a < b ? -1 : a > b ? 1 : 0));
  function walk(dir, prefix) {
    let entries;
    try { entries = fs.readdirSync(dir, { withFileTypes: true }); } catch { return; }
    for (const e of entries) {
      const rel = prefix ? `${prefix}/${e.name}` : e.name;
      if (e.isDirectory()) walk(path.posix.join(dir, e.name), rel);
      else if (e.isFile()) out.push(rel);
    }
  }
}

const ASSETS_DIGEST_PATH = 'assets.container.sha256';

function identifyPack(packDir, pack, files, fs, { assetsDigest = null } = {}) {
  const manifest = [];
  const seen = new Set();
  const add = (rel, hash) => { if (seen.has(rel)) return; seen.add(rel); manifest.push({ path: rel, hash }); };
  const addText = (rel, text) => add(rel, sha256Hex(text));
  const addBytes = (rel, buf) => add(rel, sha256Hex(buf));
  addText('pack.json', canonicalJson(pack));
  for (const [file, records] of Object.entries(files || {})) addText(`${file}.json`, canonicalJson(records));
  for (const rel of listPackFiles(packDir, fs)) {
    if (seen.has(rel)) continue;
    try { addBytes(rel, fs.readFileSync(path.posix.join(packDir, ...rel.split('/')))); } catch { /* skip */ }
  }
  let kits = 0;
  const kitDir = path.posix.join(packDir, 'kits');
  try {
    for (const name of fs.readdirSync(kitDir).sort()) {
      if (!name.endsWith('.js')) continue;
      const st = fs.statSync(path.posix.join(kitDir, name));
      if (!st.isFile()) continue;
      if (!name.startsWith('_')) kits++;
    }
  } catch { /* no kits/ */ }
  const clientPanels = (pack.client && Array.isArray(pack.client.panels)) ? pack.client.panels : [];
  const clientScreens = (pack.client && Array.isArray(pack.client.screens)) ? pack.client.screens : [];
  const clientDeclarations = [...clientPanels, ...clientScreens];
  const panelFiles = [...new Set(clientDeclarations
    .map((p) => (p && typeof p.module === 'string' ? p.module : ''))
    .filter(Boolean))].sort();
  for (const rel of panelFiles) {
    if (manifest.some((m) => m.path === rel)) continue;
    const abs = path.posix.join(packDir, ...rel.split('/'));
    if (abs === packDir || !abs.startsWith(packDir + '/')) continue;
    try { addBytes(rel, fs.readFileSync(abs)); } catch { /* skip */ }
  }
  const styleFiles = [...new Set(clientDeclarations
    .flatMap((p) => (p && Array.isArray(p.styles) ? p.styles : []))
    .filter((s) => typeof s === 'string' && s))].sort();
  for (const rel of styleFiles) {
    if (manifest.some((m) => m.path === rel)) continue;
    const abs = path.posix.join(packDir, ...rel.split('/'));
    if (abs === packDir || !abs.startsWith(packDir + '/')) continue;
    try { addBytes(rel, fs.readFileSync(abs)); } catch { /* skip */ }
  }
  const metaFiles = [...new Set([pack.server && pack.server.meta && typeof pack.server.meta.module === 'string'
    ? pack.server.meta.module : ''].filter(Boolean))];
  for (const rel of metaFiles) {
    if (manifest.some((m) => m.path === rel)) continue;
    const abs = path.posix.join(packDir, ...rel.split('/'));
    if (abs === packDir || !abs.startsWith(packDir + '/')) continue;
    try { addBytes(rel, fs.readFileSync(abs)); } catch { /* skip */ }
  }
  const battleFiles = [...new Set([pack.server && pack.server.battle && typeof pack.server.battle.module === 'string'
    ? pack.server.battle.module : ''].filter(Boolean))];
  for (const rel of battleFiles) {
    if (manifest.some((m) => m.path === rel)) continue;
    const abs = path.posix.join(packDir, ...rel.split('/'));
    if (abs === packDir || !abs.startsWith(packDir + '/')) continue;
    try { addBytes(rel, fs.readFileSync(abs)); } catch { /* skip */ }
  }
  const moduleFiles = [...new Set(((pack.server && Array.isArray(pack.server.modules)) ? pack.server.modules : [])
    .map((m) => (m && typeof m.entry === 'string' ? m.entry : ''))
    .filter(Boolean))];
  const roomFiles = [...new Set([pack.server && pack.server.room && typeof pack.server.room.module === 'string'
    ? pack.server.room.module : ''].filter(Boolean))];
  for (const rel of moduleFiles) {
    if (manifest.some((m) => m.path === rel)) continue;
    const abs = path.posix.join(packDir, ...rel.split('/'));
    if (abs === packDir || !abs.startsWith(packDir + '/')) continue;
    try { addBytes(rel, fs.readFileSync(abs)); } catch { /* skip */ }
  }
  for (const rel of roomFiles) {
    if (manifest.some((m) => m.path === rel)) continue;
    const abs = path.posix.join(packDir, ...rel.split('/'));
    if (abs === packDir || !abs.startsWith(packDir + '/')) continue;
    try { addBytes(rel, fs.readFileSync(abs)); } catch { /* skip */ }
  }
  const hasMedia = ['voices', 'voiceLangs', 'bondIcons', 'itemIcons', 'art'].some((k) => Object.keys(pack[k] || {}).length > 0);
  const hasTheme = !!(pack.client && pack.client.theme && Object.keys(pack.client.theme.vars || {}).length > 0);
  const hasServerModules = moduleFiles.length > 0;
  const hasServerLogic = metaFiles.length > 0 || battleFiles.length > 0 || roomFiles.length > 0;
  const layer = pack.layer || (kits || hasServerModules || hasServerLogic ? 'B' : (hasMedia || panelFiles.length || styleFiles.length || hasTheme) ? 'C' : 'A');
  const combat = pack.combat === null || pack.combat === undefined ? kits > 0 : pack.combat;
  if (typeof assetsDigest === 'string' && assetsDigest) add(ASSETS_DIGEST_PATH, assetsDigest);
  const langFiles = [...new Set(Object.values(pack.i18n && typeof pack.i18n === 'object' ? pack.i18n : {})
    .filter((rel) => typeof rel === 'string' && rel))].sort();
  const noticeFiles = [...new Set(Object.values(pack.notices && typeof pack.notices === 'object' ? pack.notices : {})
    .filter((rel) => typeof rel === 'string' && rel))].sort();
  const declaredTextFiles = [...new Set([...langFiles, ...noticeFiles])].sort();
  for (const rel of declaredTextFiles) {
    if (manifest.some((m) => m.path === rel)) continue;
    const abs = path.posix.join(packDir, ...rel.split('/'));
    if (abs === packDir || !abs.startsWith(packDir + '/')) continue;
    try { addBytes(rel, fs.readFileSync(abs)); } catch { /* skip */ }
  }
  manifest.sort((a, b) => (a.path < b.path ? -1 : a.path > b.path ? 1 : 0));
  return { hash: modManifestDigest(manifest), manifest, layer, combat, api: pack.api || null, game: pack.game || pack.gameVersion || null };
}

// ---- 假文件系统 ----------------------------------------------------------------------------------------------------

const TREE = {
  '/w/p': [
    { name: 'pack.json', kind: 'f' },
    { name: 'meta.mjs', kind: 'f' },
    { name: 'client', kind: 'd' },
    { name: 'kits', kind: 'd' },
  ],
  '/w/p/client': [{ name: 'helper.js', kind: 'f' }, { name: 'a.css', kind: 'f' }],
  '/w/p/kits': [{ name: 'a.js', kind: 'f' }, { name: '_helper.js', kind: 'f' }, { name: 'sub', kind: 'd' }],
  '/w/p/kits/sub': [{ name: 'x.js', kind: 'f' }],
};

const fileSet = new Set();
for (const [dir, entries] of Object.entries(TREE))
  for (const e of entries) if (e.kind === 'f') fileSet.add(path.posix.join(dir, e.name));

const makeFs = (tree) => ({
  readdirSync(dir, opts) {
    const entries = tree[dir];
    if (!entries) throw new Error('ENOENT');
    if (!(opts && opts.withFileTypes)) return entries.map((e) => e.name);
    return entries.map((e) => ({
      name: e.name,
      isDirectory: () => e.kind === 'd',
      isFile: () => e.kind === 'f',
    }));
  },
  statSync(abs) {
    const isDir = Object.entries(tree).some(([dir, entries]) => entries.some((e) => path.posix.join(dir, e.name) === abs && e.kind === 'd'));
    const isFile = Object.entries(tree).some(([dir, entries]) => entries.some((e) => path.posix.join(dir, e.name) === abs && e.kind === 'f'));
    if (!isDir && !isFile) throw new Error('ENOENT');
    return { isFile: () => isFile, isDirectory: () => isDir };
  },
  readFileSync(abs) {
    if (!fileSet.has(abs)) throw new Error('ENOENT');
    return 'bytes:' + abs;
  },
});

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const BASE = { id: 'p' };

const CASES = [
  { name: 'minimal', pack: { ...BASE } },
  { name: 'kit', pack: { ...BASE } },
  { name: 'kit-underscore-only', pack: { ...BASE }, tree: { '/w/p': [{ name: 'kits', kind: 'd' }], '/w/p/kits': [{ name: '_h.js', kind: 'f' }] } },
  { name: 'kit-subdir', pack: { ...BASE }, tree: { '/w/p': [{ name: 'kits', kind: 'd' }], '/w/p/kits': [{ name: 'sub', kind: 'd' }], '/w/p/kits/sub': [{ name: 'x.js', kind: 'f' }] } },
  { name: 'layer-declared', pack: { ...BASE, layer: 'C' } },
  { name: 'combat-declared-false', pack: { ...BASE, combat: false } },
  { name: 'media', pack: { ...BASE, voices: { 'char_1': { cn: 'a.mp3' } } } },
  { name: 'theme', pack: { ...BASE, client: { theme: { vars: { '--x': '#fff' } } } } },
  { name: 'panels', pack: { ...BASE, client: { panels: [{ id: 'a', module: 'client/helper.js', styles: ['client/a.css'] }] } } },
  { name: 'panels-outside', pack: { ...BASE, client: { panels: [{ id: 'a', module: '../evil.js' }] } } },
  { name: 'server-meta', pack: { ...BASE, server: { meta: { module: 'meta.mjs' } } } },
  { name: 'server-modules', pack: { ...BASE, server: { modules: [{ id: 'a', entry: 'meta.mjs' }] } } },
  { name: 'server-room', pack: { ...BASE, server: { room: { module: 'meta.mjs' } } } },
  { name: 'server-battle', pack: { ...BASE, server: { battle: { module: 'meta.mjs' } } } },
  { name: 'assets-digest', pack: { ...BASE, assets: { container: 'c', manifest: 'm' } }, assetsDigest: 'a'.repeat(64) },
  { name: 'i18n-notices', pack: { ...BASE, i18n: { en: 'client/helper.js' }, notices: { markdown: 'meta.mjs' } } },
  { name: 'content-files', pack: { ...BASE }, files: { chess: [{ id: 'x' }], units: {} } },
  { name: 'dedupe-module-decl', pack: { ...BASE, client: { panels: [{ id: 'a', module: 'meta.mjs' }] }, server: { meta: { module: 'meta.mjs' } } } },
  { name: 'api-game', pack: { ...BASE, api: '2', gameVersion: '0.3' } },
  { name: 'layer-empty-string', pack: { ...BASE, layer: '' } },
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

const out = CASES.map((c) => {
  const tree = c.tree || TREE;
  const fs = makeFs(tree);
  // 每个用例的假 fs 只看它自己的树
  const localSet = new Set();
  for (const [dir, entries] of Object.entries(tree))
    for (const e of entries) if (e.kind === 'f') localSet.add(path.posix.join(dir, e.name));
  const fs2 = { ...fs, readFileSync: (abs) => { if (!localSet.has(abs)) throw new Error('ENOENT'); return 'bytes:' + abs; } };
  return identifyPack('/w/p', c.pack, c.files || null, fs2, { assetsDigest: c.assetsDigest || null });
});

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [{ name: 'workshopidentity', spec: { cases: CASES, dir: '/w/p', tree: TREE }, out: canon(out) }],
}, null, 1));
console.log('wrote', OUT);
