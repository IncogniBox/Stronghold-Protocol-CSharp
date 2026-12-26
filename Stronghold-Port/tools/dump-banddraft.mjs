// tools/dump-banddraft.mjs
//
// screens/bandDraft.js 的纯逻辑对拍：allowedBands / timeoutBand / teammateBands / draftSelection /
// autoPickBand / draftClock / draftInfoStatus / draftTip（用 grab 取源码，注入 shared/i18n 的 t）。
// 用法：node tools/dump-banddraft.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { t } from '../reference/app/shared/i18n.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/banddraft.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/screens/bandDraft.js'), 'utf8');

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

const B = new Function('t', [
  grabConst(SRC, 'DEFAULT_TIMEOUT_BAND'),
  grab(SRC, 'allowedBands'),
  grab(SRC, 'timeoutBand'),
  grab(SRC, 'teammateBands'),
  grab(SRC, 'draftSelection'),
  grab(SRC, 'autoPickBand'),
  grab(SRC, 'draftTip'),
  grab(SRC, 'draftClock'),
  grab(SRC, 'draftInfoStatus'),
  'return { DEFAULT_TIMEOUT_BAND, allowedBands, timeoutBand, teammateBands, draftSelection, autoPickBand, draftTip, draftClock, draftInfoStatus };',
].join('\n'))(t);

const BANDS = [
  [
    { bandId: 'b', sortId: 2 }, { bandId: 'a', sortId: 1 }, { bandId: 'c' }, { bandId: 'd', sortId: 1 },
  ],
  [
    { bandId: 'single', sortId: 3, modeTypeList: ['SINGLE'] },
    { bandId: 'multi', sortId: 1, modeTypeList: ['MULTI'] },
    { bandId: 'both', sortId: 2, modeTypeList: ['SINGLE', 'MULTI'] },
    { bandId: 'none', sortId: 0 },
  ],
  [], null,
];
const MODE_TYPES = [null, 'SINGLE', 'MULTI'];
const TAKEN = [[], ['a'], ['band_bldsk'], ['a', 'b', 'c', 'd']];

const TIMEOUT = [
  { bands: [], taken: [] },
  { bands: [], taken: [], defaultId: '' },
  { bands: [{ bandId: 'band_bldsk', sortId: 1 }], taken: [] },
  { bands: [{ bandId: 'band_bldsk', sortId: 1 }, { bandId: 'x', sortId: 2 }], taken: ['band_bldsk'] },
  { bands: [{ bandId: 'a', sortId: 1 }, { bandId: 'band_bldsk', sortId: 2 }], taken: [] },
  { bands: [{ bandId: 'a', sortId: 1 }], taken: ['a'] },
  { bands: [{ bandId: 'a', sortId: 1 }], taken: [], defaultId: 'zzz' },
  { bands: [{ bandId: '', sortId: 1 }, { bandId: 'b' }], taken: [] },
];

const TEAMMATE = [
  { picks: [['p1', 'a'], ['p2', 'a'], ['p1', 'b'], ['p3', 5], ['p2', null]], myId: 'p1' },
  { picks: [['p1', 'a'], ['p2', 'a']], myId: null },
  { picks: [], myId: 'p1' },
];

const ORDER = B.allowedBands(BANDS[0], null);
const SEL = [
  { sel: null, bands: [], taken: [], myPick: null, myTurn: false },
  { sel: 'x', bands: [], taken: [], myPick: null, myTurn: false },
  { sel: null, bands: ORDER, taken: [], myPick: null, myTurn: false },
  { sel: null, bands: ORDER, taken: [], myPick: 'a', myTurn: false },
  { sel: 'a', bands: ORDER, taken: ['a'], myPick: null, myTurn: true },
  { sel: 'a', bands: ORDER, taken: ['a'], myPick: null, myTurn: false },
  { sel: 'b', bands: ORDER, taken: [], myPick: null, myTurn: true },
  { sel: null, bands: ORDER, taken: [], myPick: null, myTurn: false, defaultId: '' },
];

const AUTO = [
  { sel: null, bands: ORDER, taken: [], myPick: null },
  { sel: 'a', bands: ORDER, taken: [], myPick: null },
  { sel: 'a', bands: ORDER, taken: ['a'], myPick: null },
  { sel: 'zz', bands: ORDER, taken: [], myPick: null },
  { sel: 'a', bands: ORDER, taken: [], myPick: 'b' },
  { sel: null, bands: [], taken: [], myPick: null },
  { sel: null, bands: ORDER, taken: [], myPick: null, defaultId: '' },
];

const CLOCKS = [
  null, {}, { draft: null }, { draft: 'x' }, { draft: { untimed: true } },
  { draft: { turnDeadline: 5000, turnSeconds: 30 }, deadline: 6000 },
  { draft: { turnDeadline: 5000 }, deadline: 0 },
  { draft: { turnDeadline: '5000' }, deadline: '7000' },
  { draft: { turnDeadline: 0 } },
  { draft: { turnDeadline: 5000 }, deadline: -1 },
  { draft: { turnDeadline: 100, turnSeconds: -5 } },
  { draft: { turnDeadline: 100, turnSeconds: '30' } },
];

const INFO = [
  { myPick: 'a', pickName: '华法琳', myTurn: false, waiting: true },
  { myPick: 'a', pickName: null, myTurn: false, waiting: false },
  { myPick: null, myTurn: true, secs: 30 },
  { myPick: null, myTurn: true, secs: 10 },
  { myPick: null, myTurn: true, secs: 10.6 },
  { myPick: null, myTurn: true, secs: null },
  { myPick: null, myTurn: false, turnName: '甲', secs: 5 },
  { myPick: null, myTurn: false, turnName: null, secs: null },
  { myPick: null, myTurn: false, turnName: '乙', secs: '7' },
];

const TIPS = [
  { timed: false },
  { timed: true, turnSeconds: null },
  { timed: true, turnSeconds: 30 },
  { timed: true, turnSeconds: 30.4 },
  { timed: true, turnSeconds: '30', autoName: '甲', selected: true },
  { timed: true, turnSeconds: 30, autoName: '甲', selected: false },
  { timed: true, turnSeconds: 30, autoName: '' },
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
  if (v instanceof Map) return canon([...v.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)));
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const OUTS = {
  defaultTimeoutBand: B.DEFAULT_TIMEOUT_BAND,
  allowed: BANDS.flatMap((bs) => MODE_TYPES.map((mt) => B.allowedBands(bs, mt))),
  timeout: TIMEOUT.map((c) => B.timeoutBand(c.bands, new Set(c.taken), c.defaultId === undefined ? undefined : c.defaultId)),
  teammate: TEAMMATE.map((c) => B.teammateBands(new Map(c.picks), c.myId)),
  selection: SEL.map((c) => B.draftSelection(c.sel, {
    bands: c.bands, taken: new Set(c.taken), myPick: c.myPick, myTurn: c.myTurn,
    ...(c.defaultId === undefined ? {} : { defaultId: c.defaultId }),
  })),
  auto: AUTO.map((c) => B.autoPickBand(c.sel, {
    bands: c.bands, taken: new Set(c.taken), myPick: c.myPick,
    ...(c.defaultId === undefined ? {} : { defaultId: c.defaultId }),
  })),
  clock: CLOCKS.map((p) => B.draftClock(p)),
  info: INFO.map((c) => B.draftInfoStatus({
    myPick: c.myPick ?? null, pickName: c.pickName ?? null, myTurn: c.myTurn,
    turnName: c.turnName ?? null, secs: c.secs === undefined ? null : c.secs, waiting: !!c.waiting,
  })),
  tip: TIPS.map((c) => B.draftTip({
    timed: c.timed, turnSeconds: c.turnSeconds === undefined ? null : c.turnSeconds,
    autoName: c.autoName === undefined ? null : c.autoName, selected: c.selected === undefined ? true : c.selected,
  })),
};

const checks = [{
  name: 'banddraft',
  spec: {
    bands: BANDS, modeTypes: MODE_TYPES, taken: TAKEN, order: ORDER,
    timeout: TIMEOUT, teammate: TEAMMATE, selection: SEL, auto: AUTO,
    clocks: CLOCKS, info: INFO, tips: TIPS,
  },
  out: canon(OUTS),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(OUTS).length);
