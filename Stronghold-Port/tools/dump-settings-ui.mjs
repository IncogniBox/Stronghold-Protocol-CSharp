// tools/dump-settings-ui.mjs
//
// public/js/ui/settings.js 的界面常量表对拍（模块顶层那些未导出的表用 grabConst 取出求值）：
// QUALITY / OFFICIAL_FX / TEXT_SCALES / VOICE_LANG_TAGS / HOTKEY_NAMES / ISSUES_URL / DIAG_NOTES。
// 用法：node tools/dump-settings-ui.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/settingsui.dump.json');
const APP = process.env.SP_UPSTREAM_040 || resolve(ROOT, 'reference/app');
const S = readFileSync(resolve(APP, 'public/js/ui/settings.js'), 'utf8');

const grabConst = (src, name) => {
  const at = src.indexOf('const ' + name + ' =');
  if (at < 0) throw new Error('missing ' + name);
  let i = at + ('const ' + name + ' =').length, depth = 0;
  for (; i < src.length; i++) {
    const ch = src[i];
    if (ch === '(' || ch === '{' || ch === '[') depth++;
    else if (ch === ')' || ch === '}' || ch === ']') depth--;
    else if (ch === ';' && depth === 0) break;
  }
  return src.slice(at, i + 1);
};
const pick = (name) => new Function('N_', grabConst(S, name) + '\nreturn ' + name + ';')((s) => s);

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()]);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const OUTS = {
  quality: pick('QUALITY'),
  officialFx: pick('OFFICIAL_FX'),
  textScales: pick('TEXT_SCALES'),
  voiceLangTags: pick('VOICE_LANG_TAGS'),
  hotkeyNames: pick('HOTKEY_NAMES'),
  issuesUrl: pick('ISSUES_URL'),
  diagNotes: pick('DIAG_NOTES'),
};

const checks = [{
  name: 'settingsui',
  spec: { names: Object.keys(OUTS) },
  out: canon(OUTS),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(OUTS).length);
