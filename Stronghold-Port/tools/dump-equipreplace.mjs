// tools/dump-equipreplace.mjs
//
// public/js/ui/equipReplace.js 的两个纯函数对拍：replaceRequest（替换对话框的数据 / null）与
// replaceIntent（确认替换的 g.equip）。模块顶层导入 UI 组件与 data，用 detailpanel-stub-loader.mjs 兜住。
// 用法：node --experimental-loader ./tools/detailpanel-stub-loader.mjs tools/dump-equipreplace.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/equipreplace.dump.json');
const E = await import('../reference/app/public/js/ui/equipReplace.js');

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

const ITEMS = {
  i1: { name: '护甲' },
  i2: { name: '模组甲', canGiveBond: false },
  i3: { name: '盟约模组', canGiveBond: true },
  i4: { canGiveBond: false },
};
const CHESS = {
  c1: { name: '陈' },
  c2: { name: '补位', standInFor: 'c1' },
  c3: { name: '自选', diyFor: 'x' },
  c4: { name: '无名之形' },
};
const getItem = (id) => ITEMS[id] || null;
const getChess = (id) => CHESS[id] || null;

const P = (piece) => ({ piece });
const PIECES = new Map([
  [1, P({ uid: 1, id: 'c1', kind: 'chess', items: [{ uid: 11, id: 'i1' }, { uid: 12, id: 'i2' }] })],
  [2, P({ uid: 2, id: 'i1', kind: 'item' })],
  [3, P({ uid: 3, id: 'c2', kind: 'chess', golden: true, items: [{ uid: 21, id: 'i1' }] })],
  [4, P({ uid: 4, id: 'i3', kind: 'item' })],
  [5, P({ uid: 5, id: 'c1', kind: 'chess', items: [{ uid: 31, id: 'i3' }, { uid: 32, id: 'i3' }] })],
  [6, P({ uid: 6, id: 'i2', kind: 'item' })],
  [7, P({ uid: 7, id: 'c1', kind: 'chess', items: [{ uid: 41, id: 'i1' }, { uid: 'x', id: 'i2' }] })],
  [8, P({ uid: 8, id: 'c3', kind: 'chess', items: [] })],
  [9, P({ uid: 9, id: 'c1', kind: 'chess' })],
  [10, P({ uid: 10, id: 'c4', kind: 'chess', items: [{ uid: 101, id: 'i1' }, { uid: 102, id: 'i2' }] })],
  [11, P({ uid: 11, id: 'i4', kind: 'item' })],
  [12, P({ uid: 12, id: 'c1', kind: 'chess', items: [{ uid: 121, id: 'i3' }, { uid: 122, id: 'i2' }] })],
  [13, P({ uid: 13, id: 'i1', kind: 'item' })],
  [14, P({ uid: 14, id: 'c1', kind: 'chess', items: [{ uid: 141, id: 'i1' }, { uid: 142, id: 'i2' }] })],
  [15, P({ uid: 15, id: 'c1', kind: 'chess', items: [{ uid: 151, id: 'i1' }, { uid: 152, id: 'i2' }] })],
  [16, P({ uid: 16, id: 'i1', kind: 'item' })],
]);

const I = (targetUid, itemUid, extra = {}) => ({ t: 'g.equip', confirmReplace: true, fields: { itemUid, targetUid }, ...extra });
const CTX = { pieces: PIECES };
const PLUS = { pieces: PIECES, morphMode: 'plus' };

const REQS = [
  [CTX, null],
  [CTX, { t: 'g.drop', confirmReplace: true, fields: { itemUid: 2, targetUid: 1 } }],
  [CTX, { t: 'g.equip', fields: { itemUid: 2, targetUid: 1 } }],
  [CTX, { t: 'g.equip', confirmReplace: true, fields: null }],
  [CTX, { t: 'g.equip', confirmReplace: true, fields: { itemUid: 2, targetUid: 99 } }],
  [CTX, I(2, 1)],
  [CTX, I(1, 2)],
  [CTX, I(1, 3)],
  [CTX, I(1, 4)],
  [CTX, I(3, 2)],
  [CTX, I(7, 2)],
  [CTX, I(8, 2)],
  [CTX, I(9, 2)],
  [CTX, I(10, 2)],
  [CTX, I(12, 2)],
  [PLUS, I(1, 2)],
  [PLUS, I(1, 4)],
  [PLUS, I(1, 3)],
  [PLUS, I(12, 6)],
  [PLUS, I(12, 4)],
  [PLUS, I(14, 11)],
  [PLUS, I(15, 16)],
  [null, I(1, 2)],
  [{ pieces: null }, I(1, 2)],
];

const INTENTS = [
  [I(1, 2), 11],
  [I(1, 2), 11.5],
  [I(1, 2), null],
  [I(1, 2), '11'],
  [null, 5],
  [{ t: 'g.equip' }, 5],
  [{ t: 'g.equip', fields: { itemUid: 'i9', targetUid: 'c9' } }, 0],
];

const outs = {
  req: REQS.map(([ctx, intent]) => E.replaceRequest(ctx, intent, getChess, getItem)),
  intent: INTENTS.map(([intent, uid]) => E.replaceIntent(intent, uid)),
};

const checks = [{
  name: 'equipreplace',
  out: canon(outs),
  spec: {
    items: ITEMS, chess: CHESS, pieces: [...PIECES.entries()],
    reqs: REQS.map(([ctx, intent]) => ({
      ctx: ctx === null ? null : { morphMode: ctx.morphMode ?? null, noPieces: !ctx.pieces },
      intent,
    })),
    intents: INTENTS,
  },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
