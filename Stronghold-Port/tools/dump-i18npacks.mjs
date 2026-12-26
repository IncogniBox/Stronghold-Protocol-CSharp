// tools/dump-i18npacks.mjs
//
// shared/i18nPacks.js 的纯逻辑对拍（语言码、清单语言字段、回退链、脚本族）。
// 用法：node tools/dump-i18npacks.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/i18npacks.dump.json');
const I = await import('../reference/app/shared/i18nPacks.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).filter((k) => v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const LANGS = ['EN', 'pt_br', 'zh-hant-tw', 'en-US', 'sr-latn-RS', 'x', 'english', 'en-', '-en', 'en--us',
  'zh', '', 'zh_TW', 'es-419', 'de-CH-1901', 'a-b', null, 5, 'EN-us', ' fr '];
const LISTS = [null, 'en', ['en', 'EN', 'zh', 'en'], 'bad!', ['ja', 'ja-JP'], ['zh'], 5];
const META = [
  {}, { base: 'pt' }, { base: null }, { base: 'zh' }, { base: 'en' }, { base: 'bad!' }, { base: 5 },
  { fallback: 'en' }, { fallback: ['en', 'fr', 'en', 'zh'] }, { fallback: 'zh' },
  { complete: true }, { complete: 1 }, { machineTranslated: true },
  { numberUnits: ['万', '亿'] }, { numberUnits: ['万'] }, { numberUnits: ['万', 5] },
  { numberUnits: ['  万  ', '亿'] }, { numberUnits: ['123456789', '亿'] },
  { base: 'pt', fallback: ['en', 'fr'], complete: true, machineTranslated: true, numberUnits: ['万', '億'] },
];
const STRINGS = [null, {}, { _meta: {}, a: 'x', b: '', c: 5, _x: 'y' }, { a: '中' }, [], 'x', { _a: 'x' }];
const CHAIN_META = {
  en: { fallback: ['fr'] }, fr: { base: 'pt' }, 'pt-BR': { base: 'pt' }, pt: { fallback: ['en'] },
  ja: {}, 'zh-TW': {}, de: { fallback: ['zh', 'en'] }, cyc1: { base: 'cyc2' }, cyc2: { base: 'cyc1' },
  deep0: { fallback: ['deep1'] }, deep1: { fallback: ['deep2'] }, deep2: { fallback: ['deep3'] },
  deep3: { fallback: ['deep4'] }, deep4: { fallback: ['deep5'] }, deep5: { fallback: ['deep6'] },
  deep6: { fallback: ['deep7'] }, deep7: { fallback: ['deep8'] }, deep8: { fallback: ['deep9'] },
  deep9: { fallback: ['deep10'] }, deep10: {},
};
const metaOf = (c) => CHAIN_META[c] || {};
const knownAll = () => true;
const knownNoFr = (c) => c !== 'fr';
const CHAINS = ['en', 'fr', 'pt-BR', 'ja', 'zh-TW', 'zh', 'de', 'cyc1', 'xx', 'deep0', 'en-US', null];
const SCRIPTS = ['abc', '中文', 'こんにちは', '한국', '１２３', 'ＦＵＬＬ', 'Ω', '', null, 5, 'abc中'];

const outs = {
  sourceLang: I.SOURCE_LANG,
  canonical: LANGS.map((x) => I.canonicalLang(x)),
  isLang: LANGS.map((x) => I.isLangCode(x)),
  primary: ['pt-BR', 'en', null, 'zh-Hant-TW'].map((x) => I.primaryLang(x)),
  langList: LISTS.map((x) => I.langList(x)),
  langFields: META.map((m) => I.langFields('en', m)),
  countStrings: STRINGS.map((x) => I.countStrings(x)),
  chains: CHAINS.map((c) => I.computeChain(c, metaOf, knownAll)),
  chainsNoFr: CHAINS.map((c) => I.computeChain(c, metaOf, knownNoFr)),
  scripts: SCRIPTS.map((x) => I.scriptOf(x)),
};

const checks = [{
  name: 'i18npacks', out: canon(outs),
  spec: { langs: LANGS, lists: LISTS, meta: META, strings: STRINGS, chains: CHAINS, chainMeta: CHAIN_META, scripts: SCRIPTS },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
