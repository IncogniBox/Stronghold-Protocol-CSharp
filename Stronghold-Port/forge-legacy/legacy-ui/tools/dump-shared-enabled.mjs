// tools/dump-shared-enabled.mjs
//
// shared/enabled.js 的纯逻辑对拍。
// 用法：node tools/dump-shared-enabled.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/sharedenabled.dump.json');
const E = await import('../reference/app/shared/enabled.js');

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return '0x' + (v).toString(16).padStart(16, '0');
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const DECLS = [
  { declared: false },
  { declared: true, raw: true }, { declared: true, raw: false },
  { declared: true, raw: null }, { declared: true, raw: 'false' }, { declared: true, raw: 0 },
  { declared: true, raw: [] }, { declared: true, raw: {} },
];
const MANIFESTS = [
  null, {}, { enabled: true }, { enabled: false }, { enabled: 'false' }, { enabled: 1 }, { enabled: null },
];

const decl = (c) => E.parseEnabledDecl(c.declared ? c.raw : undefined);
const outs = {
  constants: { bad: E.ENABLED_BAD_SHAPE, skip: E.ENABLED_SKIP_CODE, field: E.ENABLED_FIELD },
  decls: DECLS.map(decl),
  packs: MANIFESTS.map((m) => E.packEnabled(m)),
};
const checks = [{
  name: 'sharedenabled', out: canon(outs),
  spec: { decls: DECLS, manifests: MANIFESTS },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
