// tools/dump-guide.mjs
//
// ui/guide.js 的纯逻辑对拍：GUIDE_CHAPTERS / guidePages / guideStage / guidePreloadUrl，外加 openGuide 的页号
// 归一、查看器下标与按键处理（data.js 的 artUrls / nextArtUrl 注入替身）。
// 用法：node tools/dump-guide.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/guide.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/guide.js'), 'utf8');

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

const GUIDE_CHAPTERS = new Function('N_', grabConst(SRC, 'GUIDE_CHAPTERS') + '\nreturn GUIDE_CHAPTERS;')((s) => s);

const MISSING = ['autochess_home_4', 'autochess_shop_6'];
const artUrls = (group, key) => (MISSING.includes(key) ? [] : [`local/guide/${key}.png`, `mirror/guide/${key}.png`]);

// data.js 的 nextArtUrl 契约：第一张存在且没失败过的 URL，否则 null。
const nextArtUrl = (urls, failed) => (Array.isArray(urls) ? urls.find((u) => u && !(failed && failed.has(u))) ?? null : null);

const api = new Function('GUIDE_CHAPTERS', 'artUrls', 'nextArtUrl', [
  grab(SRC, 'guidePages'),
  grab(SRC, 'guideStage'),
  grab(SRC, 'guidePreloadUrl'),
  'return { guidePages, guideStage, guidePreloadUrl };',
].join('\n'))(GUIDE_CHAPTERS, artUrls, nextArtUrl);

const PAGES = api.guidePages();

const STAGE_CASES = [
  { page: null, failed: [] },
  { page: { urls: [] }, failed: [] },
  { page: { urls: ['a', 'b'] }, failed: [] },
  { page: { urls: ['a', 'b'] }, failed: ['a'] },
  { page: { urls: ['a', 'b'] }, failed: ['a', 'b'] },
  { page: {}, failed: [] },
  { page: { urls: ['a', null] }, failed: [] },
];

const PL = (urls) => ({ urls });
const PRELOAD_CASES = [
  { pages: null, i: 0, failed: [] },
  { pages: [], i: 0, failed: [] },
  { pages: [PL(['x'])], i: 0, failed: [] },
  { pages: [PL(['a']), PL(['b']), PL(['c'])], i: 0, failed: [] },
  { pages: [PL(['a']), PL(['b']), PL(['c'])], i: 2, failed: [] },
  { pages: [PL(['a']), PL(['b']), PL(['c'])], i: -1, failed: [] },
  { pages: [PL(['a']), PL(['b']), PL(['c'])], i: 1.5, failed: [] },
  { pages: [PL(['a']), PL(['b']), PL(['c'])], i: null, failed: [] },
  { pages: [PL(['a']), PL(['b']), PL(['c'])], i: 99, failed: ['a'] },
  { pages: [PL(['a']), PL(['b', 'c'])], i: 0, failed: ['b'] },
  { pages: [PL([]), PL(['b'])], i: 0, failed: [] },
];

const OPEN_CASES = [0, -3, 5, 2.9, '5', null, true];
const INDEX_CASES = [[0, 5], [4, 5], [9, 5], [-1, 5], [2.5, 5], [0, 0], ['3', 5], [null, 5]];
const KEY_CASES = [
  ['Escape', {}, 5, 2], ['ArrowRight', {}, 5, 2], ['d', {}, 5, 2], ['D', {}, 5, 2], ['PageDown', {}, 5, 2],
  ['ArrowLeft', {}, 5, 0], ['a', {}, 5, 0], ['PageUp', {}, 5, 0], ['Home', {}, 5, 3], ['End', {}, 5, 3],
  ['ArrowRight', {}, 0, 0], ['Home', {}, 0, 0], ['x', {}, 5, 2], [' ', {}, 5, 2], ['Shift', {}, 5, 2],
  ['', {}, 5, 2], ['Escape', { ctrl: true }, 5, 2], ['ArrowRight', { meta: true }, 5, 2], ['a', { alt: true }, 5, 2],
];

// openGuide / GuideHost 里的两行（原样表达式）。
const openPage = (page) => Math.max(0, page | 0);
const guideIndex = (page, n) => (n ? Math.min(Math.max(0, page), n - 1) : 0);
const guideKey = (k, mods, n, page) => {
  const handled0 = !(mods.ctrl || mods.meta || mods.alt);
  if (!handled0) return { handled: false, action: null, page: null };
  let handled = true;
  let action = null;
  let target = 0;
  if (k === 'Escape') action = 'close';
  else if (k === 'ArrowRight' || k === 'd' || k === 'D' || k === 'PageDown') { action = 'go'; target = page + 1; }
  else if (k === 'ArrowLeft' || k === 'a' || k === 'A' || k === 'PageUp') { action = 'go'; target = page - 1; }
  else if (k === 'Home') { action = 'go'; target = 0; }
  else if (k === 'End') { action = 'go'; target = n - 1; }
  else handled = (!!k && k.length === 1) || k === ' ';
  if (action === 'go') return { handled, action, page: n ? (((target % n) + n) % n) : null };
  return { handled, action, page: null };
};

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

const OUTS = {
  chapters: GUIDE_CHAPTERS,
  pages: PAGES,
  stages: STAGE_CASES.map(({ page, failed }) => api.guideStage(page, new Set(failed))),
  preload: PRELOAD_CASES.map(({ pages, i, failed }) => api.guidePreloadUrl(pages, i, new Set(failed))),
  open: OPEN_CASES.map(openPage),
  index: INDEX_CASES.map(([p, n]) => guideIndex(p, n)),
  keys: KEY_CASES.map(([k, mods, n, p]) => guideKey(k, mods, n, p)),
};

const checks = [{
  name: 'guide',
  spec: {
    missing: MISSING, stageCases: STAGE_CASES, preloadCases: PRELOAD_CASES,
    openCases: OPEN_CASES, indexCases: INDEX_CASES, keyCases: KEY_CASES,
  },
  out: canon(OUTS),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(OUTS).length);
