// tools/dump-panelproviders.mjs
//
// ui/extensions.js 的 appearance / sources 提供者注册判据对拍。
// extensions.js 不能 import，判据按源码逐字抄一份。
// 用法：node tools/dump-panelproviders.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelproviders.dump.json');

// ---- 抄自 extensions.js 的判据 ------------------------------------------------------------------------------------

function registerAppearance(rec, hasExport, currentProvider, threw, error, hasLookup, provided, setOk) {
  if (!hasExport) return { action: 'Skip', code: null, detail: null };
  if (currentProvider) {
    return { action: 'RefuseTaken', code: 'CLIENT_APPEARANCE_TAKEN',
      detail: `panel "${rec.key}" exports appearance(ctx) but "${currentProvider}" already provides one — at most ONE appearance provider may be active (which operator's art it answers must not depend on import order)` };
  }
  if (threw) {
    return { action: 'RefuseThrew', code: 'CLIENT_APPEARANCE_THREW',
      detail: `panel "${rec.key}" threw in appearance(ctx): ${error}` };
  }
  if (!hasLookup) {
    return { action: 'RefuseBadShape', code: 'CLIENT_APPEARANCE_BAD_SHAPE',
      detail: `panel "${rec.key}" appearance(ctx) must return { lookup(kind, charId, id) } (got ${provided === null ? 'null' : typeof provided})` };
  }
  if (!setOk) {
    return { action: 'RefuseTaken', code: 'CLIENT_APPEARANCE_TAKEN',
      detail: `panel "${rec.key}" could not register its appearance provider` };
  }
  return { action: 'Register', code: null, detail: null };
}

function registerSources(rec, hasExport, currentProvider, threw, error, hasOrder, provided, setOk) {
  if (!hasExport) return { action: 'Skip', code: null, detail: null };
  if (currentProvider) {
    return { action: 'RefuseTaken', code: 'CLIENT_SOURCES_TAKEN',
      detail: `panel "${rec.key}" exports sources(ctx) but "${currentProvider}" already provides one — at most ONE load-source provider may be active (which mirror speaks first must not depend on import order)` };
  }
  if (threw) {
    return { action: 'RefuseThrew', code: 'CLIENT_SOURCES_THREW',
      detail: `panel "${rec.key}" threw in sources(ctx): ${error}` };
  }
  if (!hasOrder) {
    return { action: 'RefuseBadShape', code: 'CLIENT_SOURCES_BAD_SHAPE',
      detail: `panel "${rec.key}" sources(ctx) must return { order(mirrors) } (got ${provided === null ? 'null' : typeof provided}) — the mirrors themselves are declared in pack.json, never here` };
  }
  if (!setOk) {
    return { action: 'RefuseTaken', code: 'CLIENT_SOURCES_TAKEN',
      detail: `panel "${rec.key}" could not register its load-source provider` };
  }
  return { action: 'Register', code: null, detail: null };
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const BASE = { export: true, current: '', threw: false, error: '', member: true, provided: {}, setOk: true };
const CASES = [
  { ...BASE, export: false },
  { ...BASE, current: 'p/b' },
  { ...BASE, threw: true, error: 'boom' },
  { ...BASE, member: false, provided: null },
  { ...BASE, member: false, provided: 'x' },
  { ...BASE, member: false, provided: 5 },
  { ...BASE, member: false, provided: true },
  { ...BASE, setOk: false },
  { ...BASE },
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

const REC = { key: 'p/a' };
const out = {
  appearance: CASES.map((c) => registerAppearance(REC, c.export, c.current, c.threw, c.error, c.member, c.provided, c.setOk)),
  sources: CASES.map((c) => registerSources(REC, c.export, c.current, c.threw, c.error, c.member, c.provided, c.setOk)),
};
const checks = [{ name: 'panelproviders', spec: { cases: CASES }, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
