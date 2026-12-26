// tools/dump-langui.mjs
//
// public/js/ui/lang.js（+ shared/i18n.js 的 translateWire）的纯逻辑对拍：htmlLang / langMenuModel /
// translateWire / tickerText。t 用简单插值，tName 加前缀，format 只填 {n} 下标（用例只用下标占位符）。
// 用法：node tools/dump-langui.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/langui.dump.json');
const LANG = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/lang.js'), 'utf8');
const I18N = readFileSync(resolve(ROOT, 'reference/app/shared/i18n.js'), 'utf8');

const grab = (src, name) => {
  const key = 'function ' + name + '(';
  const at = src.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length - 1, depth = 0;
  for (; i < src.length; i++) {
    if (src[i] === '(') depth++;
    else if (src[i] === ')' && --depth === 0) { i++; break; }
  }
  const open = src.indexOf('{', i);
  let d2 = 0;
  for (let j = open; j < src.length; j++) {
    if (src[j] === '{') d2++;
    else if (src[j] === '}' && --d2 === 0) return src.slice(at, j + 1);
  }
  throw new Error('unbalanced ' + name);
};
const grabConst = (src, name) => {
  const key = 'export const ' + name + ' =';
  const at = src.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length, depth = 0;
  for (; i < src.length; i++) {
    const ch = src[i];
    if (ch === '(' || ch === '{' || ch === '[') depth++;
    else if (ch === ')' || ch === '}' || ch === ']') depth--;
    else if (ch === ';' && depth === 0) break;
  }
  return src.slice(at + 'export '.length, i + 1);
};

let curLang = 'zh';
let broadcasts = [];
const t = (id, prms) => String(id).replace(/\{(\w+)\}/g, (m, k) => (prms && k in prms ? String(prms[k]) : m));
const tName = (s) => 'N(' + s + ')';
const format = (tpl, args) => String(tpl).replace(/\{(\d+)\}/g, (m, k) => (args && Number(k) < args.length ? String(args[Number(k)]) : m));
const dataGet = (k) => ({ broadcasts });

const RE = new Function('getLang', 'data', 'format', 'tName', 't', 'DEFAULT_LANG', 'SEGMENTED_MAX', [
  grabConst(LANG, 'htmlLang'),
  grab(LANG, 'langMenuModel'),
  grab(I18N, 'translateWire'),
  grab(LANG, 'tickerText'),
  'return { htmlLang, langMenuModel, translateWire, tickerText };',
].join('\n'))(() => curLang, { get: dataGet }, format, tName, t, 'zh', 4);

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

const HTML_LANG = ['zh', 'en', null, 5, ''];
const MENUS = [
  { langs: null, current: 'zh' },
  { langs: [], current: 'zh' },
  {
    langs: [null, false, { code: 'zh', name: '中文', englishName: 'Chinese' }, { code: 'en', name: 'English', englishName: 'English' },
      { code: 'ja', name: '日本語' }, { code: 'fr' }],
    current: 'en',
  },
  { langs: [{ code: 'zh', name: '' }, { code: 'en', name: 'English', englishName: '' }], current: 'zh' },
];
const WIRE = [
  null, {}, { msgid: 'NO_FUNDS' }, { msgid: 'hi {x}', params: { x: 2 } }, { msgid: '' },
  { text: 'hello' }, { text: '' }, { msgid: 'X', text: 'y' }, { msgid: 0, text: 'z' },
  { msgid: 'A', params: [7] },
];
const TICKS = [
  { lang: 'zh', broadcasts: [], msg: { msgid: 'NO_FUNDS' } },
  { lang: 'en', broadcasts: [{ id: 'b1', text: '{0} 击中 {1}' }], msg: { id: 'b1', args: ['Alice', 3] } },
  { lang: 'en', broadcasts: [{ id: 'b1', text: '{0} 击中 {1}' }], msg: { id: 'b2', args: ['Alice'] } },
  { lang: 'en', broadcasts: [], msg: { msgid: 'wire {0}', params: [1] } },
  { lang: 'en', broadcasts: [{ id: 'b1', text: 5 }], msg: { id: 'b1', args: ['Alice'] } },
  { lang: 'en', broadcasts: [{ id: 'b1', text: '{0} 击中 {1}' }], msg: { id: 'b1', args: ['A'], text: 'wire {0}' } },
  { lang: 'en', broadcasts: [{ id: 'b1', text: '{0}x{1}' }], msg: { id: 'b1', args: [null, null] } },
  { lang: 'en', broadcasts: [{ id: 'b1', text: '{0}' }], msg: { id: 'b1', args: 'x' } },
  { lang: 'zh', broadcasts: [{ id: 'b1', text: '{0}' }], msg: { id: 'b1', args: ['A'] } },
];

const tickOut = TICKS.map((c) => {
  curLang = c.lang;
  broadcasts = c.broadcasts;
  return RE.tickerText(c.msg);
});

const checks = [
  { name: 'htmllang', out: canon(HTML_LANG.map(RE.htmlLang)), spec: { cases: HTML_LANG } },
  { name: 'menu', out: canon(MENUS.map((c) => RE.langMenuModel(c.langs, c.current))), spec: { cases: MENUS } },
  { name: 'wire', out: canon(WIRE.map((f) => RE.translateWire(f))), spec: { cases: WIRE } },
  { name: 'ticker', out: canon(tickOut), spec: { cases: TICKS } },
];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks.reduce((n, c) => n + c.out.length, 0));
