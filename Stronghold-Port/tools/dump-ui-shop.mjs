// tools/dump-ui-shop.mjs
//
// public/js/ui/gameLogic/shop.js 的纯逻辑对拍。
// 用法：node tools/dump-ui-shop.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uishop.dump.json');
const S = await import('../reference/app/public/js/ui/gameLogic/shop.js');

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

const CHESS = {
  c1: { chessId: 'c1', baseId: 'c1', upgradeNum: 3, goldenId: 'c1_b' },
  c2: { baseId: 'c1' },
  c1b: { chessId: 'c1_b', baseId: 'c1', isGolden: true },
  c3: { chessId: 'c3', upgradeNum: 2, goldenId: 'c3_b' },
};
const ITEM = {
  e1: { itemType: 'EQUIP', mergeable: true, upgradeNum: 2, upgradeChessId: 'e1g' },
  e1g: { itemType: 'EQUIP', isGolden: true },
  e2: { itemType: 'MAGIC' },
  e3: { itemType: 'EQUIP' },
};
const getChess = (id) => CHESS[id] ?? null;
const getItem = (id) => ITEM[id] ?? null;
const ch = (uid, id, extra = {}) => ({ uid, kind: 'chess', id, ...extra });
const it = (uid, id, extra = {}) => ({ uid, kind: 'item', id, ...extra });

const PRIVS = {
  p1: {
    board: [ch(1, 'c1', { row: 9, col: 2 }), ch(2, 'c1', { row: 9, col: 1 })],
    hand: [ch(3, 'c1'), null], temp: [], funds: 30,
    shop: { level: 2, maxLevel: 6, refreshPrice: 2, upgradePrice: 4 }, bandId: 'b1', ready: false,
  },
  p2: { hand: [null], funds: 0 },
  p3: { hand: [ch(3, 'c1'), ch(4, 'c1')], funds: '12' },
  p4: {
    board: [it(5, 'e1'), ch(6, 'c1', { row: 9, col: 3, items: [it(7, 'e1')] })],
    hand: [], temp: [], funds: 5,
    shop: { level: 6, maxLevel: 6 },
  },
  p5: { alive: false, hand: [], funds: 10 },
  p6: { hand: [], funds: 10, bandId: 'band_cannot', ready: false, canReady: false, personalChoice: { id: 'x' } },
  p7: { hand: [], funds: 10, bandId: 'b1', canReady: false },
};

const PRICE = [null, {}, { price: 0 }, { price: 2, basePrice: 3 }, { price: 3, basePrice: 2 },
  { price: 2, basePrice: 2 }, { price: '2', basePrice: 3 }, { price: 'x' }];
const PROG = [['p1', 'c1'], ['p1', 'c1b'], ['p1', 'c3'], ['p1', 'c2'], ['p4', 'c1']];
const TARGET = [['p1', 'c1'], ['p1', 'c3'], ['p1', 'c1b'], ['p2', 'c1']];
const FULL = ['p1', 'p2', 'p3', 'p4', 'p5'];
const MERGE = [
  { priv: 'p1', slot: { kind: 'item', id: 'e1' } },
  { priv: 'p4', slot: { kind: 'item', id: 'e1' } },
  { priv: 'p4', slot: { kind: 'item', id: 'e3' } },
  { priv: 'p4', slot: { kind: 'item', id: 'e2' } },
  { priv: 'p1', slot: { kind: 'chess', id: 'c1' } },
  { priv: 'p1', slot: { kind: 'chess', id: 'c3' } },
  { priv: 'p1', slot: { kind: 'chess', id: 'c1b' } },
  { priv: 'p1', slot: { kind: 5, id: 7 } },
  { priv: 'p1', slot: null },
  { priv: 'p3', slot: { kind: 'chess', id: 'c1' } },
];
const OFFERS = [
  { slots: [{ kind: 'chess' }] },
  { source: 'merge', slots: [] },
  { source: null, slots: [] },
  { source: 'special', slots: [{ kind: 'item' }], label: '定向投放', queued: 2 },
  { source: 'x', slots: [{ kind: 'chess' }] },
  { label: '信标', slots: [{ kind: 'item' }], queued: 0 },
  { queued: 3 },
  null,
];
const BLOCK = [
  { kind: 'buy', priv: null },
  { kind: 'buy', priv: 'p5' },
  { kind: 'ready', priv: 'p6' },
  { kind: 'ready', priv: 'p7' },
  { kind: 'ready', priv: 'p1' },
  { kind: 'reward', priv: 'p1', editable: false },
  { kind: 'buy', priv: 'p1', editable: false },
  { kind: 'buy', priv: 'p1', editable: true, slot: null },
  { kind: 'reward', priv: 'p1', editable: true, slot: { sold: true } },
  { kind: 'buy', priv: 'p1', editable: true, slot: { price: 40 } },
  { kind: 'buy', priv: 'p1', editable: true, slot: { price: 2 } },
  { kind: 'buy', priv: 'p3', editable: true, slot: { price: 2 } },
  { kind: 'refresh', priv: 'p1', editable: true },
  { kind: 'refresh', priv: 'p2', editable: true },
  { kind: 'levelUp', priv: 'p4', editable: true },
  { kind: 'levelUp', priv: 'p1', editable: true },
  { kind: 'levelUp', priv: 'p2', editable: true },
  { kind: 'other', priv: 'p1', editable: true },
];
const PROMPT = [
  { priv: 'p1' },
  { priv: 'p6' },
  { priv: 'p2' },
  { priv: 'p1', ready: false },
  { priv: 'p1', autoplay: true },
  { priv: 'p1', keptBands: ['b1'] },
  { priv: 'p1', keptBands: [] },
  { priv: 'p5' },
];
const FOLD = [
  [null, { round: 1, ready: true }],
  [{ round: 1, ready: false }, { round: 1, ready: true }],
  [{ round: 1, ready: true }, { round: 1, ready: false }],
  [{ round: 1, ready: true }, { round: 2, ready: false }],
  [{ round: 1, ready: true }, { round: 1, ready: true }],
];

const outs = {
  price: PRICE.map((p) => S.priceTone(p)),
  progress: PROG.map(([p, id]) => {
    const r = S.mergeProgress(PRIVS[p], id, getChess);
    return { copies: r.copies, need: r.need };
  }),
  target: TARGET.map(([p, id]) => S.mergeTarget(PRIVS[p], id, getChess)),
  full: FULL.map((p) => S.handFull(PRIVS[p])),
  merges: MERGE.map((c) => S.completesMerge(PRIVS[c.priv], c.slot, { getChess, getItem })),
  offers: OFFERS.map((o) => S.offerHeader(o)),
  blocks: BLOCK.map((c) => S.shopBlockReason(c.kind, { priv: c.priv ? PRIVS[c.priv] : null, editable: c.editable !== false, slot: c.slot ?? null })),
  prompts: PROMPT.map((c) => S.readyFundsPrompt(PRIVS[c.priv], c)),
  folds: FOLD.map(([a, b]) => S.readyShopFold(a, b)),
};

const checks = [{
  name: 'uishop', out: canon(outs),
  spec: {
    chess: CHESS, item: ITEM, privs: PRIVS, price: PRICE, prog: PROG, target: TARGET, full: FULL,
    merge: MERGE, offers: OFFERS, block: BLOCK, prompt: PROMPT, fold: FOLD,
  },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
