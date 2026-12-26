// tools/dump-workshoploadchecks.mjs
//
// server/workshop.js 的三道装载期判据对拍：panelModuleIssues / preDispatchIssues / validateHookPolicy。
// workshop.js 顶层要建目录，不能 import；判据按源码逐字抄一份，文件系统与协议表都是假的。
// 用法：node tools/dump-workshoploadchecks.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import path from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/workshoploadchecks.dump.json');

// ---- 抄自 server/workshop.js --------------------------------------------------------------------------------------

function panelModuleIssues(pack, packDir, fs) {
  const out = [];
  const client = pack && pack.client;
  const panels = client && Array.isArray(client.panels) ? client.panels : [];
  const screens = client && Array.isArray(client.screens) ? client.screens : [];
  if ((!panels.length && !screens.length) || typeof packDir !== 'string' || !packDir) return out;
  const dir = path.posix.resolve(packDir);
  const fileIssue = (entry, kind, field, rel, ext, what) => {
    const segments = String(rel).split('/');
    const abs = path.posix.join(dir, ...segments);
    const bad = !rel || path.posix.isAbsolute(rel) || !String(rel).endsWith(ext)
      || segments.some((s) => !s || s === '..' || s === '.' || s.startsWith('.'))
      || (abs !== dir && !abs.startsWith(dir + '/'));
    const prefix = kind === 'screen' ? 'client.screens' : 'client.panels';
    const code = kind === 'screen'
      ? (field === 'module' ? 'CLIENT_BAD_SCREEN_MODULE' : 'CLIENT_BAD_SCREEN_STYLE')
      : (field === 'module' ? 'CLIENT_BAD_PANEL_MODULE' : 'CLIENT_BAD_PANEL_STYLE');
    if (bad) {
      return {
        id: entry.id, code,
        reason: `${prefix}["${entry.id}"].${field} "${rel}" is not a pack-relative ${ext} file inside the pack (this channel serves ${what}, and only the pack's own)`,
      };
    }
    let isFile = false;
    try { isFile = fs.statSync(abs).isFile(); } catch { /* stays false */ }
    if (!isFile) {
      return {
        id: entry.id, code,
        reason: `${prefix}["${entry.id}"].${field} "${rel}" is declared in pack.json but is not a readable file inside the pack`,
      };
    }
    return null;
  };
  const declarations = [
    ...panels.map((entry) => ({ entry, kind: 'panel' })),
    ...screens.map((entry) => ({ entry, kind: 'screen' })),
  ];
  for (const { entry, kind } of declarations) {
    const issue = fileIssue(entry, kind, 'module', entry && typeof entry.module === 'string' ? entry.module : '', '.js', 'code');
    if (issue) { out.push(issue); continue; }
    const styles = entry && Array.isArray(entry.styles) ? entry.styles : [];
    for (const style of styles) {
      const styleIssue = fileIssue(entry, kind, 'styles', typeof style === 'string' ? style : '', '.css', 'a stylesheet');
      if (styleIssue) { out.push(styleIssue); break; }
    }
  }
  return out;
}

// 假解析器：坏 JSON 的**库报错文案**不属于判据（Node 与 .NET 各说各话），两边统一成 classic 'parse failed'
const parseJson = (text) => { if (text === '{ nope') throw new Error('parse failed'); return JSON.parse(text); };

function preDispatchIssues(pack, packDir, fs, c2s) {
  const decl = pack && pack.server && pack.server.preDispatch;
  if (!decl || typeof packDir !== 'string' || !packDir) return [];
  const dir = path.posix.resolve(packDir);
  const moduleAbs = path.posix.join(dir, ...String(decl.module).split('/'));
  const policyAbs = path.posix.join(dir, ...String(decl.policy).split('/'));
  const inside = (abs) => abs === dir || abs.startsWith(dir + '/');
  if (!inside(moduleAbs) || !inside(policyAbs)) {
    return [{
      code: 'PREDISPATCH_BAD_PATH',
      reason: `server.preDispatch paths must resolve inside the pack (module "${decl.module}", policy "${decl.policy}")`,
    }];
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
    return [{
      code: 'PREDISPATCH_UNKNOWN_TYPE',
      reason: `server.preDispatch.intercepts: ${unknown.map((t) => `"${String(t)}"`).join(', ')} — not a message type of the protocol this server runs (shared/protocol.js C2S)`,
    }];
  }
  return [];
}

function validateHookPolicy(mod, policy) {
  const fn = mod && typeof mod.validatePolicy === 'function' ? mod.validatePolicy : null;
  if (!fn) return null;
  let verdict;
  try { verdict = fn(policy); } catch (e) {
    return `validatePolicy threw: ${e && e.message ? e.message : String(e)}`;
  }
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

// ---- 假文件系统 ----------------------------------------------------------------------------------------------------

const FILES = {
  '/w/p/js/a.js': { isFile: true, text: '' },
  '/w/p/js/b.js': { isFile: true, text: '' },
  '/w/p/css/a.css': { isFile: true, text: '' },
  '/w/p/hook.mjs': { isFile: true, text: '' },
  '/w/p/policy.json': { isFile: true, text: '{ "version": 1 }' },
  '/w/p/policy-array.json': { isFile: true, text: '[1,2]' },
  '/w/p/policy-string.json': { isFile: true, text: '"x"' },
  '/w/p/bad.json': { isFile: true, text: '{ nope' },
};

const makeFs = (files) => ({
  statSync(abs) {
    const f = files[abs];
    if (!f) throw new Error('ENOENT');
    return { isFile: () => f.isFile === true };
  },
  readFileSync(abs) {
    const f = files[abs];
    if (!f) throw new Error('ENOENT');
    return f.text;
  },
});

const C2S = { 'room.join': 1, 'room.appearance': 1, 'g.move': 1 };

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const PANEL_CASES = [
  { name: 'no-decls', pack: {}, packDir: '/w/p' },
  { name: 'no-dir', pack: { client: { panels: [{ id: 'a', module: 'js/a.js' }] } }, packDir: '' },
  { name: 'panel-ok', pack: { client: { panels: [{ id: 'a', module: 'js/a.js' }] } }, packDir: '/w/p' },
  { name: 'panel-missing', pack: { client: { panels: [{ id: 'a', module: 'js/nope.js' }] } }, packDir: '/w/p' },
  { name: 'panel-not-js', pack: { client: { panels: [{ id: 'a', module: 'js/a.css' }] } }, packDir: '/w/p' },
  { name: 'panel-absolute', pack: { client: { panels: [{ id: 'a', module: '/js/a.js' }] } }, packDir: '/w/p' },
  { name: 'panel-dotdot', pack: { client: { panels: [{ id: 'a', module: '../a.js' }] } }, packDir: '/w/p' },
  { name: 'panel-hidden', pack: { client: { panels: [{ id: 'a', module: 'js/.a.js' }] } }, packDir: '/w/p' },
  { name: 'panel-empty-module', pack: { client: { panels: [{ id: 'a', module: 5 }] } }, packDir: '/w/p' },
  { name: 'panel-style-missing', pack: { client: { panels: [{ id: 'a', module: 'js/a.js', styles: ['css/nope.css'] }] } }, packDir: '/w/p' },
  { name: 'panel-style-ok', pack: { client: { panels: [{ id: 'a', module: 'js/a.js', styles: ['css/a.css'] }] } }, packDir: '/w/p' },
  { name: 'panel-style-second-missing', pack: { client: { panels: [{ id: 'a', module: 'js/a.js', styles: ['css/a.css', 'css/nope.css', 'css/more.css'] }] } }, packDir: '/w/p' },
  { name: 'screen-missing', pack: { client: { screens: [{ id: 's', module: 'js/nope.js' }] } }, packDir: '/w/p' },
  { name: 'screen-style-missing', pack: { client: { screens: [{ id: 's', module: 'js/a.js', styles: ['css/nope.css'] }] } }, packDir: '/w/p' },
  { name: 'two-panels-second-bad', pack: { client: { panels: [{ id: 'a', module: 'js/a.js' }, { id: 'b', module: 'js/nope.js' }] } }, packDir: '/w/p' },
];

const PRE_CASES = [
  { name: 'no-decl', pack: {} },
  { name: 'no-dir', pack: { server: { preDispatch: { module: 'hook.mjs', policy: 'policy.json' } } }, dir: '' },
  { name: 'outside', pack: { server: { preDispatch: { module: '../hook.mjs', policy: 'policy.json' } } } },
  { name: 'module-missing', pack: { server: { preDispatch: { module: 'nope.mjs', policy: 'policy.json' } } } },
  { name: 'policy-missing', pack: { server: { preDispatch: { module: 'hook.mjs', policy: 'nope.json' } } } },
  { name: 'policy-bad-json', pack: { server: { preDispatch: { module: 'hook.mjs', policy: 'bad.json' } } } },
  { name: 'policy-array', pack: { server: { preDispatch: { module: 'hook.mjs', policy: 'policy-array.json' } } } },
  { name: 'policy-string', pack: { server: { preDispatch: { module: 'hook.mjs', policy: 'policy-string.json' } } } },
  { name: 'unknown-type', pack: { server: { preDispatch: { module: 'hook.mjs', policy: 'policy.json', intercepts: ['room.join', 'nope.type'] } } } },
  { name: 'non-string-type', pack: { server: { preDispatch: { module: 'hook.mjs', policy: 'policy.json', intercepts: [5] } } } },
  { name: 'ok', pack: { server: { preDispatch: { module: 'hook.mjs', policy: 'policy.json', intercepts: ['room.join', 'g.move'] } } } },
  { name: 'ok-no-intercepts', pack: { server: { preDispatch: { module: 'hook.mjs', policy: 'policy.json' } } } },
];

const verdictFor = (c) => {
  switch (c.kind) {
    case 'undefined': return undefined;
    case 'null': return null;
    case 'true': return true;
    case 'false': return false;
    case 'string': return c.value;
    case 'object': return c.value;
    case 'array': return [];
    case 'number': return 5;
    case 'function': return () => {};
    case 'throw': throw new Error(c.msg || 'boom');
    default: return undefined;
  }
};

const HOOK_CASES = [
  { name: 'no-export', kind: 'none' },
  { name: 'undefined', kind: 'undefined' },
  { name: 'null', kind: 'null' },
  { name: 'true', kind: 'true' },
  { name: 'false', kind: 'false' },
  { name: 'empty-string', kind: 'string', value: '   ' },
  { name: 'trimmed-string', kind: 'string', value: '  nope  ' },
  { name: 'ok-true', kind: 'object', value: { ok: true } },
  { name: 'ok-false-detail', kind: 'object', value: { ok: false, detail: 'bad' } },
  { name: 'ok-false-reason', kind: 'object', value: { ok: false, detail: '   ', reason: 'why' } },
  { name: 'ok-false-bare', kind: 'object', value: { ok: false } },
  { name: 'ok-nonboolean', kind: 'object', value: { ok: 'yes' } },
  { name: 'array', kind: 'array' },
  { name: 'number', kind: 'number' },
  { name: 'throws', kind: 'throw', msg: 'kaput' },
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

const panelOut = PANEL_CASES.map((c) => panelModuleIssues(c.pack, c.packDir, makeFs(FILES)));
const preOut = PRE_CASES.map((c) => preDispatchIssues(c.pack, c.dir === undefined ? '/w/p' : c.dir, makeFs(FILES), C2S));
const hookOut = HOOK_CASES.map((c) => {
  const mod = c.kind === 'none' ? {} : { validatePolicy: () => verdictFor(c) };
  return validateHookPolicy(mod, { version: 1 });
});

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [
    { name: 'panelmoduleissues', spec: { cases: PANEL_CASES, dir: '/w/p', files: FILES }, out: canon(panelOut) },
    { name: 'predispatchissues', spec: { cases: PRE_CASES, dir: '/w/p', files: FILES, c2s: C2S }, out: canon(preOut) },
    { name: 'hookpolicy', spec: { cases: HOOK_CASES }, out: canon(hookOut) },
  ],
}, null, 1));
console.log('wrote', OUT);
