// tools/dump-checkbuttons.mjs
//
// public/js/ui/hud.js 的 checkButtons 对拍（两个 🔍 按钮的贴图与文案）。
// 用法：node tools/dump-checkbuttons.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/checkbuttons.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/hud.js'), 'utf8');
const { t } = await import('../reference/app/shared/i18n.js');

const grab = (name) => {
  const key = 'function ' + name + '(';
  const at = SRC.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length - 1, depth = 0;
  for (; i < SRC.length; i++) {
    if (SRC[i] === '(') depth++;
    else if (SRC[i] === ')' && --depth === 0) { i++; break; }
  }
  const open = SRC.indexOf('{', i);
  let d2 = 0;
  for (let j = open; j < SRC.length; j++) {
    if (SRC[j] === '{') d2++;
    else if (SRC[j] === '}' && --d2 === 0) return SRC.slice(at, j + 1);
  }
  throw new Error('unbalanced ' + name);
};
const CB = new Function('t', grab('checkButtons') + '\nreturn checkButtons;')(t);

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return JSON.stringify(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const STATES = [];
for (const pen of [false, true]) for (const penAvail of [false, true]) for (const infoOpen of [false, true])
  STATES.push({ pen, penAvail, infoOpen });

const outs = STATES.map((s) => CB(s));

const checks = [{ name: 'checkbuttons', out: canon(outs), spec: { states: STATES } }];
mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
