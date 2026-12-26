// tools/dump-workshoptouched.mjs
//
// server/workshop.js `workshopTouchedFiles(loaded)` 的对拍：已加载包碰过的数据文件之并集（插入顺序）。
// workshop.js 顶层要建目录，不能 import；判据按源码逐字抄一份。
// 用法：node tools/dump-workshoptouched.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/workshoptouched.dump.json');

function workshopTouchedFiles(loaded) {
  const out = new Set();
  for (const p of (loaded && loaded.packs) || []) {
    for (const f of Object.keys(p.files || {})) out.add(f === 'units' ? 'backups' : f);
    if (Object.keys(p.voices || {}).length || Object.keys(p.voiceLangs || {}).length) out.add('assets');
    if (p.bondIcons && Object.keys(p.bondIcons).length) out.add('assets');
    if (p.itemIcons && Object.keys(p.itemIcons).length) out.add('assets');
    if (p.art && Object.keys(p.art).length) out.add('assets');
    if (Array.isArray(p.skins) && p.skins.length) out.add('assets');
    if (p.forms && Object.keys(p.forms).length) out.add('assets');
    if (p.fx && Array.isArray(p.fx.silentPhases) && p.fx.silentPhases.length) out.add('assets');
    if (p.support && p.support.length) out.add('support');
    if (p.operators && Object.keys(p.operators).length) out.add('backups');
    if (p.stripDiyOverlaps === true) out.add('backups');
  }
  return out;
}

const CASES = [
  { name: 'empty', loaded: {} },
  { name: 'files', loaded: { packs: [{ files: { chess: {}, bonds: {} } }] } },
  { name: 'units-exception', loaded: { packs: [{ files: { units: {} } }] } },
  { name: 'voices', loaded: { packs: [{ voices: { char_1: {} } }] } },
  { name: 'voiceLangs', loaded: { packs: [{ voiceLangs: { char_1: {} } }] } },
  { name: 'bondIcons', loaded: { packs: [{ bondIcons: { b1: 'x' } }] } },
  { name: 'itemIcons', loaded: { packs: [{ itemIcons: { i1: 'x' } }] } },
  { name: 'art', loaded: { packs: [{ art: { chars: {} } }] } },
  { name: 'skins', loaded: { packs: [{ skins: [{ charId: 'c', skinId: 's' }] }] } },
  { name: 'forms', loaded: { packs: [{ forms: { f1: {} } }] } },
  { name: 'silentPhases', loaded: { packs: [{ fx: { silentPhases: ['a'] } }] } },
  { name: 'support', loaded: { packs: [{ support: [{ id: 's' }] }] } },
  { name: 'operators', loaded: { packs: [{ operators: { c1: {} } }] } },
  { name: 'strip-true', loaded: { packs: [{ stripDiyOverlaps: true }] } },
  { name: 'strip-false', loaded: { packs: [{ stripDiyOverlaps: false }] } },
  { name: 'union', loaded: { packs: [{ files: { chess: {} }, voices: { a: 1 } }, { files: { units: {}, bonds: {} }, stripDiyOverlaps: true }] } },
  { name: 'empty-values', loaded: { packs: [{ voices: {}, bondIcons: {}, skins: [], support: [], operators: {} }] } },
  { name: 'empty-table', loaded: { packs: [{ files: {} }] } },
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

const out = CASES.map((c) => [...workshopTouchedFiles(c.loaded)]);
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [{ name: 'workshoptouched', spec: { cases: CASES }, out: canon(out) }],
}, null, 1));
console.log('wrote', OUT);
