// tools/dump-workshopi18n.mjs
//
// shared/workshop.js 第二组纯函数：包 i18n 解析/合并、语音索引、试玩直送索引、包 id 仲裁序。
// 用法：node tools/dump-workshopi18n.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'workshopi18n.dump.json');
const W = await import('../reference/app/shared/workshop.js');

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
  if (v instanceof Set) return '{' + JSON.stringify('__set') + ':[' + [...v].sort().map(canon).join(',') + ']}';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const jsonSafe = (v) => (v === undefined ? v : JSON.parse(JSON.stringify(v)));

const byCases = [
  [{ id: 'a' }, { id: 'b' }], [{ id: 'b' }, { id: 'a' }], [{ id: 'a' }, { id: 'a' }],
  [{ id: 'a-b' }, { id: 'a_b' }], [{ id: '10' }, { id: '2' }], [{ id: '' }, { id: 'a' }],
].map(([a, b]) => ({ a, b, out: W.byPackId(a, b) }));

const PACKS_I18N = [
  { id: 'b', i18n: { en: 'en.json', 'zh-TW': 'tw.json' } },
  { id: 'a', i18n: { en: 'a-en.json', ja: 'a-ja.json', _meta: 'x' } },
  { id: 'c', i18n: ['x'] },
  { id: 'd', i18n: { en: '' } },
  { i18n: { en: 'no-id.json' } },
  null, 'x',
];
const parseI18n = [PACKS_I18N, null, 'x'].map((packs) => {
  const r = W.parsePackI18n(jsonSafe(packs));
  return {
    packs: jsonSafe(packs),
    langs: [...r.langs].map(([lang, v]) => [lang, { pack: v.pack.id, file: v.file }]),
    overridden: r.overridden,
  };
});

const MERGE_CASES = [
  { base: { a: '甲', b: '乙' }, entries: { a: 'A', c: 'C' } },
  { base: { a: '甲' }, entries: { a: '甲', b: 'B' } },
  { base: null, entries: { b: 'B' } },
  { base: 'x', entries: { b: 'B' } },
  { base: {}, entries: { _meta: 'x', a: 'A' } },
  { base: {}, entries: { '': 'x' } },
  { base: {}, entries: { a: 5 } },
  { base: {}, entries: ['x'] },
  { base: {}, entries: null },
  { base: {}, entries: undefined },
];
const merges = MERGE_CASES.map((c) => {
  const entries = c.entries === undefined ? undefined : jsonSafe(c.entries);
  const r = W.mergeWorkshopI18n(jsonSafe(c.base), entries, { pack: 'p', lang: 'en' });
  return {
    base: jsonSafe(c.base), entries: entries === undefined ? null : entries, hasEntries: c.entries !== undefined,
    out: r,
  };
});

const FILES = {
  'a/en.json': { a: 'A', x: 'X' },
  'a/ja.json': { j: 'J' },
  'b/en.json': null,
  'b/zh-TW.json': { t: 'T' },
  'c/en.json': { c: 5 },
};
const BASES = { en: { a: '甲' }, ja: {}, 'zh-TW': null };
const i18nFiles = [
  { packs: PACKS_I18N, files: FILES, bases: BASES },
].map((c) => {
  const readFile = (pack, file) => (Object.prototype.hasOwnProperty.call(c.files, pack + '/' + file) ? jsonSafe(c.files[pack + '/' + file]) : null);
  const readBase = (lang) => (Object.prototype.hasOwnProperty.call(c.bases, lang) ? jsonSafe(c.bases[lang]) : null);
  const r = W.workshopI18nFiles(jsonSafe(c.packs), readFile, readBase);
  return {
    packs: jsonSafe(c.packs), files: c.files, bases: c.bases,
    out: { files: [...r.files], added: r.added, conflicts: r.conflicts, skippedSame: r.skippedSame, errors: r.errors },
  };
});

const VOICE_PACKS = [
  { id: 'b', voices: { char_1_a: { CN_1: ['v/1.mp3', 'v/2 #.mp3'] } }, voiceLangs: { en: { char_1_a: { CN_1: ['e/1.mp3'] } } } },
  { id: 'a', voices: { char_1_a: { CN_1: ['a.mp3'], CN_2: ['b.mp3'] }, char_2_b: { CN_1: ['c.mp3'] } }, voiceLangs: { en: { char_2_b: { CN_1: ['e2.mp3'] } }, cn: {}, jp: { x: { y: ['z'] } } } },
  { id: 'c', voices: 'x' },
  null,
];
const voiceIndex = [
  { opts: {}, out: W.workshopVoiceIndex(jsonSafe(VOICE_PACKS)) },
  { opts: { lang: 'en' }, out: W.workshopVoiceIndex(jsonSafe(VOICE_PACKS), { lang: 'en' }) },
  { opts: { prefix: '/x/' }, out: W.workshopVoiceIndex(jsonSafe(VOICE_PACKS), { prefix: '/x/' }) },
].map((c) => ({ packs: jsonSafe(VOICE_PACKS), opts: c.opts, out: c.out }));
const voiceLangIndex = [
  { opts: {}, out: W.workshopVoiceLangIndex(jsonSafe(VOICE_PACKS)) },
  { opts: { prefix: '/y/' }, out: W.workshopVoiceLangIndex(jsonSafe(VOICE_PACKS), { prefix: '/y/' }) },
].map((c) => ({ packs: jsonSafe(VOICE_PACKS), opts: c.opts, out: c.out }));

const PLAYTEST_PACKS = [
  { id: 'b', playtest: { directToHand: ['x', 'y', ''] } },
  { id: 'a', playtest: { directToHand: ['y', 'z', 'x', 5] } },
  { id: 'a', playtest: { directToHand: ['w'] } },
  { id: 'c' },
  null,
];
const playtestIndex = [PLAYTEST_PACKS].map((packs) => {
  const r = W.workshopPlaytestIndex(jsonSafe(packs));
  return { packs: jsonSafe(packs), out: r };
});

const spec = { byCases, parseI18n, merges, i18nFiles, voiceIndex, voiceLangIndex, playtestIndex };
const outs = {
  byCases: canon(byCases), parseI18n: canon(parseI18n), merges: canon(merges), i18nFiles: canon(i18nFiles),
  voiceIndex: canon(voiceIndex), voiceLangIndex: canon(voiceLangIndex), playtestIndex: canon(playtestIndex),
};
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'workshopi18n', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'outlen', canon(spec).length);
