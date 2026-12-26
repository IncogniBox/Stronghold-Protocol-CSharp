// tools/dump-workshophooks.mjs
//
// server/workshop.js `loadWorkshopHooks` 的装配链对拍：预派发判据复判 → 策略解析 → import → 工厂导出 → 模块自检。
// workshop.js 顶层要建目录，不能 import；判据按源码逐字抄一份，import 与工厂由假宿主给。
// 用法：node tools/dump-workshophooks.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import path from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/workshophooks.dump.json');
const WORKSHOP_DIR = '/w';
const byPackId = (a, b) => (a.id < b.id ? -1 : a.id > b.id ? 1 : 0);
const LOADER_BACKSTOP = ' (the loader already refuses the whole pack for this; reaching here means the pack changed on disk after it was listed, or the loader object was hand-built)';
const UNAVAILABLE = ' (the declared hook cannot be installed, so the startup assembly path drops this pack from the loaded set — a pack that declares a gate it does not have must not look loaded)';

const parseJson = (text) => {
  if (text === '{ nope') throw new Error('parse failed');
  return JSON.parse(text);
};

// ---- 抄自 server/workshop.js --------------------------------------------------------------------------------------

function preDispatchIssues(pack, packDir, fs, c2s) {
  const decl = pack && pack.server && pack.server.preDispatch;
  if (!decl || typeof packDir !== 'string' || !packDir) return [];
  const dir = path.posix.resolve(packDir);
  const moduleAbs = path.posix.join(dir, ...String(decl.module).split('/'));
  const policyAbs = path.posix.join(dir, ...String(decl.policy).split('/'));
  const inside = (abs) => abs === dir || abs.startsWith(dir + '/');
  if (!inside(moduleAbs) || !inside(policyAbs)) {
    return [{ code: 'PREDISPATCH_BAD_PATH', reason: `server.preDispatch paths must resolve inside the pack (module "${decl.module}", policy "${decl.policy}")` }];
  }
  const readable = (abs) => { try { return fs.statSync(abs).isFile(); } catch { return false; } };
  if (!readable(moduleAbs)) {
    return [{ code: 'PREDISPATCH_BAD_MODULE', reason: `server.preDispatch.module "${decl.module}" is not a readable file inside the pack` }];
  }
  if (!readable(policyAbs)) {
    return [{ code: 'PREDISPATCH_BAD_POLICY', reason: `server.preDispatch.policy "${decl.policy}" is not a readable file inside the pack` }];
  }
  let policy;
  try { policy = parseJson(fs.readFileSync(policyAbs, 'utf8')); } catch (e) {
    return [{ code: 'PREDISPATCH_BAD_POLICY', reason: `server.preDispatch.policy "${decl.policy}" is not readable JSON: ${e && e.message ? e.message : String(e)}` }];
  }
  if (!policy || typeof policy !== 'object' || Array.isArray(policy)) {
    return [{ code: 'PREDISPATCH_BAD_POLICY', reason: `server.preDispatch.policy "${decl.policy}" must be a JSON object (the hook's own data)` }];
  }
  const known = c2s && typeof c2s === 'object' ? c2s : {};
  const unknown = (Array.isArray(decl.intercepts) ? decl.intercepts : []).filter((t) => typeof t !== 'string' || !Object.hasOwn(known, t));
  if (unknown.length) {
    return [{ code: 'PREDISPATCH_UNKNOWN_TYPE', reason: `server.preDispatch.intercepts: ${unknown.map((t) => `"${String(t)}"`).join(', ')} — not a message type of the protocol this server runs (shared/protocol.js C2S)` }];
  }
  return [];
}

function validateHookPolicy(mod, policy) {
  const fn = mod && typeof mod.validatePolicy === 'function' ? mod.validatePolicy : null;
  if (!fn) return null;
  let verdict;
  try { verdict = fn(policy); } catch (e) { return `validatePolicy threw: ${e && e.message ? e.message : String(e)}`; }
  if (verdict === undefined || verdict === null || verdict === true) return null;
  if (verdict === false) return 'validatePolicy returned false';
  if (typeof verdict === 'string') return verdict.trim() || 'validatePolicy returned an empty string';
  if (verdict && typeof verdict === 'object' && !Array.isArray(verdict)) {
    if (verdict.ok === true) return null;
    if (verdict.ok === false) {
      const why = [verdict.detail, verdict.reason, verdict.error].find((v) => typeof v === 'string' && v.trim());
      return why || 'validatePolicy refused the policy (ok: false)';
    }
  }
  return `validatePolicy returned an unrecognised verdict (${JSON.stringify(verdict) ?? String(verdict)}) — return true / a rejection string / { ok: false, detail }`;
}

function loadWorkshopHooks(loaded, fs, c2s) {
  const hooks = [];
  const errors = [];
  const known = c2s && typeof c2s === 'object' ? c2s : {};
  for (const pack of ((loaded && loaded.packs) || []).slice().sort(byPackId)) {
    const decl = pack && pack.server && pack.server.preDispatch;
    if (!decl) continue;
    const dir = path.posix.resolve(pack.dir || path.posix.join(WORKSHOP_DIR, pack.id));
    const issues = preDispatchIssues(pack, dir, fs, known);
    if (issues.length) {
      errors.push({ pack: pack.id, code: issues[0].code, reason: `${issues[0].reason}${LOADER_BACKSTOP}` });
      continue;
    }
    const moduleAbs = path.posix.join(dir, ...String(decl.module).split('/'));
    const policyAbs = path.posix.join(dir, ...String(decl.policy).split('/'));
    let policy;
    try { policy = parseJson(fs.readFileSync(policyAbs, 'utf8')); } catch (e) {
      errors.push({ pack: pack.id, code: 'PREDISPATCH_BAD_POLICY', reason: `server.preDispatch.policy "${decl.policy}" is not readable JSON: ${e && e.message ? e.message : String(e)}` });
      continue;
    }
    let mod;
    try {
      const v = Math.round(fs.statSync(moduleAbs).mtimeMs);
      mod = fs.importModule(moduleAbs, v);
    } catch (e) {
      errors.push({ pack: pack.id, code: 'PREDISPATCH_BAD_MODULE', reason: `server.preDispatch.module "${decl.module}" failed to import: ${e && e.message ? e.message : String(e)}${UNAVAILABLE}` });
      continue;
    }
    const create = typeof mod.createPreDispatch === 'function' ? mod.createPreDispatch
      : (typeof mod.default === 'function' ? mod.default : null);
    if (!create) {
      errors.push({ pack: pack.id, code: 'PREDISPATCH_BAD_MODULE', reason: `server.preDispatch.module "${decl.module}" must export createPreDispatch(deps) (or default-export that function)${UNAVAILABLE}` });
      continue;
    }
    const policyRefusal = validateHookPolicy(mod, policy);
    if (policyRefusal) {
      errors.push({ pack: pack.id, code: 'PREDISPATCH_BAD_POLICY', reason: `server.preDispatch.module "${decl.module}" refused its own policy "${decl.policy}": ${policyRefusal}${UNAVAILABLE}` });
      continue;
    }
    hooks.push({ pack: pack.id, module: decl.module, policyFile: decl.policy, policy, intercepts: [...decl.intercepts], create: 'FN' });
  }
  return { hooks, errors };
}

// ---- 假宿主 --------------------------------------------------------------------------------------------------------

const FILES = {
  '/w/a/hook.mjs': { isFile: true, text: '' },
  '/w/a/policy.json': { isFile: true, text: '{"version":1}' },
  '/w/a/bad.json': { isFile: true, text: '{ nope' },
  '/w/b/hook.mjs': { isFile: true, text: '' },
  '/w/b/policy.json': { isFile: true, text: '{"version":1}' },
};

const makeFs = (files, script) => ({
  statSync(abs) {
    const f = files[abs];
    if (!f) { const e = new Error('ENOENT'); e.code = 'ENOENT'; throw e; }
    return { isFile: () => true, mtimeMs: 1 };
  },
  readFileSync(abs) {
    const f = files[abs];
    if (!f) { const e = new Error('ENOENT'); e.code = 'ENOENT'; throw e; }
    return f.text;
  },
  importModule(abs) {
    if (script[abs] && script[abs].throws) throw new Error(script[abs].throws);
    const spec = script[abs] || {};
    const mod = {};
    if (spec.exports === 'create' || spec.exports === 'both') mod.createPreDispatch = () => ({});
    if (spec.exports === 'default' || spec.exports === 'both') mod.default = () => ({});
    if (spec.validate === 'ok') mod.validatePolicy = () => true;
    if (spec.validate === 'string') mod.validatePolicy = () => 'nope';
    if (spec.validate === 'throw') mod.validatePolicy = () => { throw new Error('kaput'); };
    return mod;
  },
});

const C2S = { 'room.join': 1, 'g.move': 1 };

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const PACK = (id, decl, over = {}) => ({ id, dir: `/w/${id}`, server: { preDispatch: { module: 'hook.mjs', policy: 'policy.json', intercepts: ['room.join'], ...decl } }, ...over });

const CASES = [
  { name: 'no-decl', loaded: { packs: [{ id: 'a' }] } },
  { name: 'ok-create', loaded: { packs: [PACK('a')] }, script: { '/w/a/hook.mjs': { exports: 'create' } } },
  { name: 'ok-default', loaded: { packs: [PACK('a')] }, script: { '/w/a/hook.mjs': { exports: 'default' } } },
  { name: 'path-outside', loaded: { packs: [PACK('a', { module: '../hook.mjs' })] } },
  { name: 'module-missing', loaded: { packs: [PACK('a', { module: 'nope.mjs' })] } },
  { name: 'policy-missing', loaded: { packs: [PACK('a', { policy: 'nope.json' })] } },
  { name: 'policy-bad-json', loaded: { packs: [PACK('a', { policy: 'bad.json' })] } },
  { name: 'unknown-type', loaded: { packs: [PACK('a', { intercepts: ['nope.type'] })] } },
  { name: 'import-throws', loaded: { packs: [PACK('a')] }, script: { '/w/a/hook.mjs': { throws: 'boom' } } },
  { name: 'no-factory', loaded: { packs: [PACK('a')] }, script: { '/w/a/hook.mjs': { exports: 'none' } } },
  { name: 'policy-refused', loaded: { packs: [PACK('a')] }, script: { '/w/a/hook.mjs': { exports: 'create', validate: 'string' } } },
  { name: 'policy-throws', loaded: { packs: [PACK('a')] }, script: { '/w/a/hook.mjs': { exports: 'create', validate: 'throw' } } },
  { name: 'validate-ok', loaded: { packs: [PACK('a')] }, script: { '/w/a/hook.mjs': { exports: 'create', validate: 'ok' } } },
  {
    name: 'two-packs',
    loaded: { packs: [PACK('b'), PACK('a')] },
    script: { '/w/a/hook.mjs': { exports: 'create' }, '/w/b/hook.mjs': { exports: 'create' } },
  },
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

const out = CASES.map((c) => loadWorkshopHooks(c.loaded, makeFs(FILES, c.script || {}), C2S));

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [{ name: 'workshophooks', spec: { cases: CASES, files: FILES, c2s: C2S }, out: canon(out) }],
}, null, 1));
console.log('wrote', OUT);
