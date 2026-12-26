// tools/dump-ui-effects.mjs
//
// public/js/ui/effectsList.js 的 bountyCounterText / effectDesc 与 ui/lang.js 的 sentText 对拍。
// effectsList 顶层导入 UI 组件与 lang.js，用 detailpanel-stub-loader.mjs 兜住。
// （0.4 删掉了 ui/bondStrip.js 的 bondBoardKey：盟约盘不再按 N_K 底图键取图。）
// 用法：node --experimental-loader ./tools/detailpanel-stub-loader.mjs tools/dump-ui-effects.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uieffects.dump.json');
const EL = await import('../reference/app/public/js/ui/effectsList.js');
const L = await import('../reference/app/public/js/ui/lang.js');
const { stubData } = await import('./stub-ui-detailpanel.mjs');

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

const TABLES = {
  effects: {
    e1: { name: '效果一', descRaw: '原文 一', desc: '本地 一' },
    e2: { name: '效果二', desc: '原文 二' },
    e3: { name: '效果三', descRaw: '', desc: '本地 三' },
  },
  bands: {
    b1: { desc: '策略原文' },
  },
  items: {
    i1: { descRaw: '道具原文' },
  },
  garrisons: {},
};
const RAW = {
  effects: {
    e1: { descRaw: '原文 一', desc: '原文 一' },
    e2: { desc: '原文 二' },
    e3: { descRaw: '', desc: '原文 三' },
  },
  bands: { b1: { desc: '策略原文' } },
  items: { i1: { descRaw: '道具原文' } },
  garrisons: {},
};
stubData.tables = TABLES;
stubData.rawTables = RAW;

const EFFS = [
  { id: 'e1', desc: '原文 一' },
  { id: 'e1', desc: '原文 一（改）' },
  { id: 'e2', desc: '原文 二' },
  { id: 'e3', desc: '原文 三' },
  { iconId: 'b1', desc: '策略原文' },
  { iconId: 'i1', desc: '道具原文' },
  { id: 'zzz', iconId: 'nope', desc: '保持原样' },
  { id: 'e1' },
  { desc: '' },
  {},
];
const COUNTERS = [{ counter: 3 }, { counter: 0 }, { counter: '2' }, {}, { counter: null }, { counter: false }];
const SENT = [
  ['原文', '原文', '本地'], ['原文', '别的', '本地'], ['', '原文', '本地'],
  [3, '3', '本地'], ['原文', '原文', ''], [null, null, '本地'],
];

const outs = {
  counter: COUNTERS.map((e) => EL.bountyCounterText(e)),
  desc: EFFS.map((e) => EL.effectDesc(e)),
  sent: SENT.map(([s, r, l]) => L.sentText(s, r, l)),
};

const checks = [{
  name: 'uieffects',
  out: canon(outs),
  spec: { tables: TABLES, raw: RAW, effects: EFFS, counters: COUNTERS, sent: SENT },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
