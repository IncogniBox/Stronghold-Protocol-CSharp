// tools/dump-workshopserverchecks.mjs
//
// server/workshop.js 的其余装载期判据对拍：meta / battle / room / server.modules / i18n / fx.manifest。
// workshop.js 顶层要建目录，不能 import；这六个判据按源码逐字抄一份（i18n 的合并校验用 shared/workshop.js 的真函数）。
// 用法：node tools/dump-workshopserverchecks.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import path from 'node:path';
import { parsePackI18n, mergeWorkshopI18n } from '../reference/app/shared/workshop.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/workshopserverchecks.dump.json');

// ---- 抄自 server/workshop.js 的判据 ------------------------------------------------------------------------------

const parseJson = (text) => {
  if (text === '{ nope') throw new Error('parse failed');
  return JSON.parse(text);
};

function moduleIssues(decl, packDir, declPath, badPath, badModule, fs) {
  if (!decl || typeof packDir !== 'string' || !packDir) return [];
  const dir = path.posix.resolve(packDir);
  const moduleAbs = path.posix.join(dir, ...String(decl.module).split('/'));
  if (!(moduleAbs === dir || moduleAbs.startsWith(dir + '/'))) {
    return [{ code: badPath, reason: `${declPath} "${decl.module}" must resolve inside the pack` }];
  }
  let readable;
  try { readable = fs.statSync(moduleAbs).isFile(); } catch { readable = false; }
  if (!readable) {
    return [{ code: badModule, reason: `${declPath} "${decl.module}" is not a readable file inside the pack` }];
  }
  return [];
}

const metaIssues = (pack, packDir, fs) => moduleIssues(pack && pack.server && pack.server.meta, packDir, 'server.meta.module', 'META_BAD_PATH', 'META_BAD_MODULE', fs);
const battleIssues = (pack, packDir, fs) => moduleIssues(pack && pack.server && pack.server.battle, packDir, 'server.battle.module', 'BATTLE_BAD_PATH', 'BATTLE_BAD_MODULE', fs);
const roomIssues = (pack, packDir, fs) => moduleIssues(pack && pack.server && pack.server.room, packDir, 'server.room.module', 'ROOM_BAD_PATH', 'ROOM_BAD_MODULE', fs);

function serverModuleIssues(pack, packDir, fs) {
  const list = pack && pack.server && Array.isArray(pack.server.modules) ? pack.server.modules : [];
  if (!list.length || typeof packDir !== 'string' || !packDir) return [];
  const dir = path.posix.resolve(packDir);
  for (const mod of list) {
    const rel = String(mod.entry);
    const abs = path.posix.join(dir, ...rel.split('/'));
    if (abs !== dir && !abs.startsWith(dir + '/')) {
      return [{ code: 'MODULES_BAD_ENTRY', reason: `server.modules["${mod.id}"].entry "${rel}" must resolve inside the pack` }];
    }
    let readable;
    try { readable = fs.statSync(abs).isFile(); } catch { readable = false; }
    if (!readable) {
      return [{ code: 'MODULES_BAD_ENTRY', reason: `server.modules["${mod.id}"].entry "${rel}" is not a readable file inside the pack` }];
    }
  }
  return [];
}

function i18nIssues(pack, packDir, fs, readBase = () => null) {
  const decl = pack && pack.i18n;
  if (!decl || typeof packDir !== 'string' || !packDir) return [];
  const dir = path.posix.resolve(packDir);
  const { langs } = parsePackI18n([{ id: pack.id, i18n: decl }]);
  for (const lang of [...langs.keys()].sort()) {
    const rel = langs.get(lang).file;
    const abs = path.posix.join(dir, ...String(rel).split('/'));
    if (abs !== dir && !abs.startsWith(dir + '/')) {
      return [{ code: 'I18N_BAD_FILE', reason: `i18n["${lang}"] must resolve inside the pack (got "${rel}")` }];
    }
    let json;
    try { json = parseJson(fs.readFileSync(abs, 'utf8')); } catch (e) {
      return [{
        code: 'I18N_BAD_FILE',
        reason: e && e.code === 'ENOENT'
          ? `i18n["${lang}"] is declared in pack.json but "${rel}" is missing from the pack`
          : `i18n["${lang}"] ("${rel}") is not readable JSON: ${e && e.message ? e.message : String(e)}`,
      }];
    }
    const merged = mergeWorkshopI18n(readBase(lang), json, { pack: pack.id, lang });
    if (!merged.ok) return [{ code: merged.error, reason: merged.detail }];
  }
  return [];
}

function fxManifestIssues(pack, packDir, fs) {
  const rel = pack && pack.fx && typeof pack.fx.manifest === 'string' ? pack.fx.manifest : '';
  if (!rel || typeof packDir !== 'string' || !packDir) return [];
  const dir = path.posix.resolve(packDir, 'assets');
  const abs = path.posix.join(dir, ...rel.split('/'));
  if (abs === dir || !abs.startsWith(dir + '/')) {
    return [{ code: 'FX_BAD_MANIFEST', reason: `fx.manifest "${rel}" must resolve inside the pack's own assets/ folder` }];
  }
  let json;
  try { json = parseJson(fs.readFileSync(abs, 'utf8')); } catch (e) {
    return [{
      code: 'FX_MANIFEST_BAD',
      reason: e && e.code === 'ENOENT'
        ? `fx.manifest is declared in pack.json but "assets/${rel}" is missing from the pack`
        : `fx.manifest ("assets/${rel}") is not readable JSON: ${e && e.message ? e.message : String(e)}`,
    }];
  }
  if (!json || typeof json !== 'object' || Array.isArray(json) || !json.groups || typeof json.groups !== 'object' || Array.isArray(json.groups)) {
    return [{ code: 'FX_MANIFEST_BAD', reason: `fx.manifest ("assets/${rel}") must be a JSON object with a "groups" table — it is the fx file list the client reads` }];
  }
  return [];
}

// ---- 假文件系统 ----------------------------------------------------------------------------------------------------

const FILES = {
  '/w/p/hook.mjs': { isFile: true, text: '' },
  '/w/p/meta.mjs': { isFile: true, text: '' },
  '/w/p/i18n/en.json': { isFile: true, text: '{"hello":"Hello"}' },
  '/w/p/i18n/zh.json': { isFile: true, text: '{"hello":"你好"}' },
  '/w/p/i18n/array.json': { isFile: true, text: '[]' },
  '/w/p/i18n/meta.json': { isFile: true, text: '{"_meta":1,"hello":"x"}' },
  '/w/p/i18n/number.json': { isFile: true, text: '{"hello":5}' },
  '/w/p/i18n/bad.json': { isFile: true, text: '{ nope' },
  '/w/p/assets/fx.json': { isFile: true, text: '{"groups":{"a":{}}}' },
  '/w/p/assets/nogroups.json': { isFile: true, text: '{"groups2":{}}' },
  '/w/p/assets/array.json': { isFile: true, text: '[]' },
  '/w/p/assets/groupsarray.json': { isFile: true, text: '{"groups":[]}' },
  '/w/p/assets/bad.json': { isFile: true, text: '{ nope' },
};

const makeFs = (files) => ({
  statSync(abs) {
    const f = files[abs];
    if (!f) { const e = new Error('ENOENT'); e.code = 'ENOENT'; throw e; }
    return { isFile: () => f.isFile === true };
  },
  readFileSync(abs) {
    const f = files[abs];
    if (!f) { const e = new Error('ENOENT'); e.code = 'ENOENT'; throw e; }
    return f.text;
  },
});

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const SITE_CASES = [
  { fn: 'meta', name: 'no-decl', pack: {} },
  { fn: 'meta', name: 'no-dir', pack: { server: { meta: { module: 'meta.mjs' } } }, dir: '' },
  { fn: 'meta', name: 'outside', pack: { server: { meta: { module: '../meta.mjs' } } } },
  { fn: 'meta', name: 'missing', pack: { server: { meta: { module: 'nope.mjs' } } } },
  { fn: 'meta', name: 'ok', pack: { server: { meta: { module: 'meta.mjs' } } } },
  { fn: 'battle', name: 'outside', pack: { server: { battle: { module: '../b.mjs' } } } },
  { fn: 'battle', name: 'ok', pack: { server: { battle: { module: 'hook.mjs' } } } },
  { fn: 'room', name: 'missing', pack: { server: { room: { module: 'nope.mjs' } } } },
  { fn: 'room', name: 'ok', pack: { server: { room: { module: 'hook.mjs' } } } },
  { fn: 'modules', name: 'empty', pack: { server: { modules: [] } } },
  { fn: 'modules', name: 'outside', pack: { server: { modules: [{ id: 'a', entry: '../a.mjs' }] } } },
  { fn: 'modules', name: 'missing', pack: { server: { modules: [{ id: 'a', entry: 'nope.mjs' }] } } },
  { fn: 'modules', name: 'ok', pack: { server: { modules: [{ id: 'a', entry: 'hook.mjs' }, { id: 'b', entry: 'meta.mjs' }] } } },
  { fn: 'modules', name: 'second-bad', pack: { server: { modules: [{ id: 'a', entry: 'hook.mjs' }, { id: 'b', entry: 'nope.mjs' }] } } },
];

const I18N_CASES = [
  { name: 'no-decl', pack: {} },
  { name: 'no-dir', pack: { i18n: { en: 'i18n/en.json' } }, dir: '' },
  { name: 'outside', pack: { id: 'p', i18n: { en: '../en.json' } } },
  { name: 'missing', pack: { id: 'p', i18n: { en: 'i18n/nope.json' } } },
  { name: 'bad-json', pack: { id: 'p', i18n: { en: 'i18n/bad.json' } } },
  { name: 'array', pack: { id: 'p', i18n: { en: 'i18n/array.json' } } },
  { name: 'meta-key', pack: { id: 'p', i18n: { en: 'i18n/meta.json' } } },
  { name: 'number-value', pack: { id: 'p', i18n: { en: 'i18n/number.json' } } },
  { name: 'ok', pack: { id: 'p', i18n: { en: 'i18n/en.json' } } },
  { name: 'ok-two-langs', pack: { id: 'p', i18n: { en: 'i18n/en.json', zh: 'i18n/zh.json' } } },
  { name: 'base-conflict', pack: { id: 'p', i18n: { en: 'i18n/en.json' } }, base: { hello: 'Official' } },
  { name: 'second-lang-bad', pack: { id: 'p', i18n: { en: 'i18n/en.json', zh: 'i18n/nope.json' } } },
];

const FX_CASES = [
  { name: 'no-manifest', pack: {} },
  { name: 'no-dir', pack: { fx: { manifest: 'fx.json' } }, dir: '' },
  { name: 'outside', pack: { fx: { manifest: '../fx.json' } } },
  { name: 'missing', pack: { fx: { manifest: 'nope.json' } } },
  { name: 'bad-json', pack: { fx: { manifest: 'bad.json' } } },
  { name: 'array', pack: { fx: { manifest: 'array.json' } } },
  { name: 'no-groups', pack: { fx: { manifest: 'nogroups.json' } } },
  { name: 'groups-array', pack: { fx: { manifest: 'groupsarray.json' } } },
  { name: 'ok', pack: { fx: { manifest: 'fx.json' } } },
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

const siteOut = SITE_CASES.map((c) => {
  const fs = makeFs(FILES);
  const dir = c.dir === undefined ? '/w/p' : c.dir;
  if (c.fn === 'meta') return metaIssues(c.pack, dir, fs);
  if (c.fn === 'battle') return battleIssues(c.pack, dir, fs);
  if (c.fn === 'room') return roomIssues(c.pack, dir, fs);
  return serverModuleIssues(c.pack, dir, fs);
});

const i18nOut = I18N_CASES.map((c) => {
  const fs = makeFs(FILES);
  const dir = c.dir === undefined ? '/w/p' : c.dir;
  const base = c.base || null;
  return i18nIssues(c.pack, dir, fs, () => base);
});

const fxOut = FX_CASES.map((c) => {
  const fs = makeFs(FILES);
  const dir = c.dir === undefined ? '/w/p' : c.dir;
  return fxManifestIssues(c.pack, dir, fs);
});

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [
    { name: 'workshopsitemodules', spec: { cases: SITE_CASES, dir: '/w/p', files: FILES }, out: canon(siteOut) },
    { name: 'workshopi18nissues', spec: { cases: I18N_CASES, dir: '/w/p', files: FILES }, out: canon(i18nOut) },
    { name: 'workshopfxmanifest', spec: { cases: FX_CASES, dir: '/w/p', files: FILES }, out: canon(fxOut) },
  ],
}, null, 1));
console.log('wrote', OUT);
