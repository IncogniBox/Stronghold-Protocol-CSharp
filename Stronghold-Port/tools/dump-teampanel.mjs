// tools/dump-teampanel.mjs
//
// public/js/ui/teamPanel.js 的纯助手对拍：rowLp / teammateFieldShown / teammateClickWatches / prepDblClickWatches /
// rowLpTip / AVATAR_CLICK_GAP_MS。整模块导入会拉进 emotes / hud / runner，这里按名字截函数，注入 PHASE 与
// uniteRemaining（原 hud.js）与 t。
// 用法：node --experimental-loader ./tools/detailpanel-stub-loader.mjs tools/dump-teampanel.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/teampanel.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/teamPanel.js'), 'utf8');
const HSRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/hud.js'), 'utf8');
const { PHASE } = await import('../reference/app/shared/constants.js');
const { t } = await import('../reference/app/shared/i18n.js');

const grabFrom = (src, name) => {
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
const uniteRemaining = new Function(grabFrom(HSRC, 'uniteRemaining') + '\nreturn uniteRemaining;')();
const line = SRC.split('\n').find((l) => l.startsWith('const AVATAR_CLICK_GAP_MS ='));

const TP = new Function('PHASE', 'uniteRemaining', 't',
  [line, grabFrom(SRC, 'rowLp'), grabFrom(SRC, 'teammateFieldShown'), grabFrom(SRC, 'teammateClickWatches'),
    grabFrom(SRC, 'prepDblClickWatches'), grabFrom(SRC, 'rowLpTip')].join('\n') +
  '\nreturn { rowLp, teammateFieldShown, teammateClickWatches, prepDblClickWatches, rowLpTip };')(
  PHASE, uniteRemaining, t);
const GAP = Number(SRC.match(/const AVATAR_CLICK_GAP_MS = (\d+)/)[1]);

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

const PLAYERS = [
  { playerId: 'p1', lp: 10 },
  { playerId: 'p2', lp: 8, pendingLp: 2 },
  { playerId: 'p2', lp: 8, uniteLeft: 3 },
  { playerId: 'p3', lp: 0, alive: false, pendingLp: 5 },
  { playerId: 'p4', lp: '7' },
  { playerId: 'p1', lp: 10, uniteLeft: -1 },
];
const PUBS = [
  null, {},
  { phase: 'COMBAT' },
  { phase: 'COMBAT', unite: { leakers: ['p1', 'p2'] } },
  { phase: 'UNITE', unite: { leakers: ['p1', 'p3'] } },
  { phase: 'PREP' },
  { phase: 'UNITE', unite: {} },
];
const SELFS = [null, { lp: 10, pending: 3, unite: false }, { lp: 12, pending: 2, unite: true, left: 4 }, { lp: 'x', pending: 1, unite: false }];
const ULOCAL = [null, { p1: 5, p2: 0 }, { p3: 7 }];

const LP_OUT = [];
for (const p of PLAYERS) for (const pub of PUBS) for (const self of SELFS) for (const ul of ULOCAL)
  LP_OUT.push(TP.rowLp(p, pub, self, { uniteLocal: ul, cap: 10 }));

const CLICK = [
  [{}, undefined, null],
  [{ observe: true }, 'f1', { playerId: 'p1', fieldId: 'f1' }],
  [{}, 'f1', { playerId: 'p1', fieldId: 'f1' }],
  [{}, 'n:p1', { playerId: 'p1', fieldId: 'f1' }],
  [{}, 'f2', { playerId: 'p1', fieldId: 'f1' }],
  [{ askedRecently: true }, 'f2', { playerId: 'p1', fieldId: 'f1' }],
  [{}, null, { playerId: 'p1' }],
  [{}, null, null],
];
const SHOWN = [
  [null, null], ['f1', { playerId: 'p1', fieldId: 'f1' }], ['n:p1', { playerId: 'p1', fieldId: 'f1' }],
  ['f2', { playerId: 'p1', fieldId: 'f1' }], ['', { playerId: 'p1' }], ['undefined', {}],
];
const DBL = [
  { phase: 'PREP', hasObserve: true, view: { fieldId: 'f9' }, player: { playerId: 'p1', fieldId: 'f1' } },
  { phase: 'FINAL_ASSAULT', hasObserve: true, view: { fieldId: 'f9' }, player: { playerId: 'p1' } },
  { phase: 'PREP', self: true, hasObserve: true, view: { fieldId: 'f9' }, player: { playerId: 'p1' } },
  { phase: 'PREP', hasObserve: false, view: null, player: { playerId: 'p1' } },
  { phase: 'PREP', hasObserve: true, view: {}, player: { playerId: 'p1' } },
  { phase: 'PREP', hasObserve: true, view: null, player: { playerId: 'p1' } },
  { phase: 'PREP', hasObserve: true, view: { fieldId: 'f1' }, watching: 'f1', player: { playerId: 'p1', fieldId: 'f1' } },
  { phase: 'PREP', hasObserve: true, view: { fieldId: 'f9' }, askedRecently: true, player: { playerId: 'p1' } },
];
const dblOut = DBL.map((c) => TP.prepDblClickWatches({
  phase: c.phase, self: !!c.self, player: c.player, watching: c.watching ?? null,
  askedRecently: !!c.askedRecently,
  observe: c.hasObserve ? { canObserve: () => c.view } : null,
}));
const TIPS = [
  null, {}, { pending: 0 }, { pending: 3, lp: 10 }, { pending: 3, lp: 10, unite: true },
  { pending: 3, lp: 10, unite: true, left: 4 }, { pending: 12, lp: 10, unite: false }, { pending: 3, lp: null },
];

const outs = {
  gap: GAP,
  rowLp: LP_OUT,
  shown: SHOWN.map(([w, p]) => TP.teammateFieldShown(w, p)),
  click: CLICK.map(([o, w, p]) => TP.teammateClickWatches({ ...o, watching: w, player: p })),
  dbl: dblOut,
  tips: TIPS.map((l) => TP.rowLpTip(l, 10)),
};

const checks = [{
  name: 'teampanel',
  out: canon(outs),
  spec: { players: PLAYERS, pubs: PUBS, selfs: SELFS, ulocal: ULOCAL, click: CLICK, shown: SHOWN, dbl: DBL, tips: TIPS },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
