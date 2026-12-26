// tools/dump-ui-detailpanel.mjs
//
// public/js/ui/detailPanel.js 的纯逻辑对拍：RANGE_FIT / rangeGridStyle / cardRangeGrid /
// statTone / liveStat / traitText / chessTalents，外加 ui/loadoutStats.js 的 statsPreview。
// detailPanel 顶层依赖 vendor/preact 组件与缺失的 data.js，用 detailpanel-stub-loader.mjs 兜住（纯函数仍取自原文件）。
// 用法：node --experimental-loader ./tools/detailpanel-stub-loader.mjs tools/dump-ui-detailpanel.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uidetailpanel.dump.json');
const D = await import('../reference/app/public/js/ui/detailPanel.js');
const L = await import('../reference/app/public/js/ui/loadoutStats.js');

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
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const BOXES = [
  { cols: 1, rows: 1 }, { cols: 6, rows: 7 }, { cols: 7, rows: 7 }, { cols: 6, rows: 8 },
  { cols: 21, rows: 3 }, { cols: 3, rows: 9 }, { cols: 0, rows: 0 }, { cols: 10, rows: 10 },
];

const GRID_CASES = [
  [{ range: [[0, 0], [0, 1]] }, null, null],
  [{ range: [] }, null, { rangeGrid: [[0, 0], [0, 1]] }],
  [null, { rangeGrid: [[0, 0], [0, 1]] }, { rangeGrid: [[0, 0]] }],
  [null, { rangeGrid: [] }, { rangeGrid: [[0, 0]] }],
  [null, null, { rangeGrid: [[0, 0]] }],
  [null, null, null],
  [{ range: 'x' }, null, { rangeGrid: [[0, 0]] }],
  [{ range: [[1, -1]] }, { rangeGrid: [[0, 0]] }, null],
];

const TONE_CASES = [
  ['atk', 120, 100], ['atk', 100.2, 100], ['atk', 100.6, 100], ['atk', 99.6, 100],
  ['interval', 0.8, 1], ['interval', 1.2, 1], ['interval', 1.003, 1],
  ['res', 10.15, 10.1], ['res', 10.3, 10.1], ['res', 10.03, 10.1],
  ['moveSpeed', 1.13, 1], ['moveSpeed', 0.9, 1], ['blockCnt', 2, 3],
  ['atk', 'x', 100], ['atk', 120, null], [null, 120, 100],
];

const LIVE_CASES = [
  [null, 'atk', 100, null],
  [null, 'atk', null, null],
  [{ atk: 120, base: { atk: 100 } }, 'atk', 100, null],
  [{ atk: 90, base: { atk: 100 } }, 'atk', 100, null],
  [{ interval: 0.8, base: { interval: 1 } }, 'interval', 1, null],
  [{ interval: 1.2, base: { interval: 1 } }, 'interval', 1, null],
  [{ res: 10.3, base: { res: 10.1 } }, 'res', 10, null],
  [{ moveSpeed: 1.13, base: { moveSpeed: 1 } }, 'moveSpeed', 1, null],
  [{ atk: 100, base: { atk: 100 } }, 'atk', 100, null],
  [{ atk: 120 }, 'atk', 100, null],
  [{ atk: '120', base: { atk: 100 } }, 'atk', 100, null],
  [{ atk: 120, base: { atk: 100 } }, 'atk', 100, 'hash'],
];

const TRAIT_CASES = [
  [{ trait: { desc: 'D', descRaw: 'R' } }, false, null],
  [{ trait: { desc: 'D' } }, false, null],
  [{ trait: {} }, false, null],
  [{}, false, null],
  [{ trait: { desc: 'D' } }, true, null],
  [{ trait: { desc: 'D', moduleDesc: 'M' } }, true, null],
  [{ trait: { desc: 'D' } }, true, { record: { trait: { desc: 'X' } } }],
  [{ trait: { desc: 'D' } }, false, { record: { trait: { descRaw: 'Y' } } }],
  [{ trait: { desc: 'D' } }, false, { record: null }],
  [{ trait: { descRaw: '' } }, false, null],
];

const TALENT_CASES = [
  null,
  { talents: [] },
  { talents: [{ name: 'A' }, { name: 'B', hidden: true }, { desc: 'x' }, null, { name: '' }, { name: 'C', hidden: false }] },
  { talents: 'x' },
];

const CHESS = {
  n1: {
    chessId: 'n1', baseId: 'n1', charId: 'char_n1', goldenId: 'g1',
    skill: { index: 0, name: 'S0' },
    skills: [{ index: 0, name: 'S0', isDefault: true }, { index: 1, name: 'S1' }],
    stats: { atk: 100, maxHp: 1000 }, rangeGrid: [[0, 0], [0, 1]],
    trait: { desc: '职业特性' },
    talents: [{ name: '天赋一' }, { name: '隐藏', hidden: true }],
  },
  g1: {
    chessId: 'g1', baseId: 'n1', charId: 'char_n1', isGolden: true,
    skills: [{ index: 0, name: 'S0', isDefault: true }, { index: 2, name: 'S2' }],
    modules: [{ uniEquipId: 'm1', isDefault: true, name: 'M1' }, { uniEquipId: 'm2', name: 'M2' }],
    module: { active: true, id: 'm1' },
    statsBase: { atk: 200, maxHp: 2000 }, rangeGrid: [[0, 0], [1, 0]],
    trait: { desc: '精锐特性', moduleDesc: '模组追加' },
    talents: [{ name: '精锐天赋' }],
  },
  n2: { chessId: 'n2', baseId: 'n2', charId: 'char_n2', stats: { atk: 50 } },
};
const getChess = (id) => CHESS[id] ?? null;

const PREVIEW_CASES = [
  { base: 'n1', golden: 'g1', entries: { n1: { skill: 1 } }, level: 'elite', ops: null },
  { base: 'n1', golden: 'g1', entries: { n1: { skill: 1, module: 'm2' } }, level: 'normal', ops: null },
  { base: 'n1', golden: null, entries: null, level: 'elite', ops: null },
  { base: null, golden: null, entries: null, level: 'elite', ops: null },
  { base: 'n1', golden: 'g1', entries: { n1: { module: 'none' } }, level: 'elite', ops: null },
  { base: 'n1', golden: null, entries: null, level: 'normal', ops: { char_n1: { potential: 3, cultivate: 2 } } },
  { base: 'n2', golden: null, entries: null, level: 'normal', ops: null },
  { base: 'n1', golden: null, entries: null, level: 'normal', ops: null },
];

const hashFmt = (v) => '#' + v;
const outs = {
  rangeFit: D.RANGE_FIT,
  styles: BOXES.map((b) => D.rangeGridStyle(b)),
  grid: GRID_CASES.map(([live, rec, chess]) => D.cardRangeGrid(live, rec, chess)),
  tone: TONE_CASES.map(([k, c, b]) => D.statTone(k, c, b)),
  live: LIVE_CASES.map(([live, k, fb, fmt]) => D.liveStat(live, k, fb, fmt === 'hash' ? hashFmt : undefined)),
  trait: TRAIT_CASES.map(([c, g, lo]) => D.traitText(c, g, lo)),
  talents: TALENT_CASES.map((r) => D.chessTalents(r)),
  preview: PREVIEW_CASES.map((c) => L.statsPreview(
    c.base ? CHESS[c.base] : null, c.golden ? CHESS[c.golden] : null,
    c.entries, c.level, getChess, c.ops ?? null)),
};

const checks = [{
  name: 'uidetailpanel',
  out: canon(outs),
  spec: {
    boxes: BOXES, gridCases: GRID_CASES, toneCases: TONE_CASES, liveCases: LIVE_CASES,
    traitCases: TRAIT_CASES, talentCases: TALENT_CASES, chess: CHESS, previewCases: PREVIEW_CASES,
  },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
