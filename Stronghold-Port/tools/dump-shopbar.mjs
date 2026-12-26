// tools/dump-shopbar.mjs
//
// public/js/ui/shopBar.js 的纯助手对拍：mergeHint / slotFrozen / armKey / armedSlotOf。整模块导入太重（组件 / runner），
// 这里按名字截函数 + 两行 export const，把 mergeProgress / mergeTarget（原 gameLogic.js）与 LOOKUPS / t 注入。
// 用法：node --experimental-loader ./tools/detailpanel-stub-loader.mjs tools/dump-shopbar.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/shopbar.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/shopBar.js'), 'utf8');
const G = await import('../reference/app/public/js/ui/gameLogic.js');
const { t } = await import('../reference/app/shared/i18n.js');
const { stubData } = await import('./stub-ui-detailpanel.mjs');

const grab = (name) => {
  const key = 'function ' + name + '(';
  const at = SRC.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length - 1, depth = 0;
  for (; i < SRC.length; i++) {
    if (SRC[i] === '(') depth++;
    else if (SRC[i] === ')' && --depth === 0) { i++; break; }
  }
  const open = SRC.indexOf('{', i);
  let d2 = 0;
  for (let j = open; j < SRC.length; j++) {
    if (SRC[j] === '{') d2++;
    else if (SRC[j] === '}' && --d2 === 0) return SRC.slice(at, j + 1);
  }
  throw new Error('unbalanced ' + name);
};
const line = (prefix) => {
  const l = SRC.split('\n').find((x) => x.startsWith(prefix));
  if (!l) throw new Error('missing ' + prefix);
  return l.replace(/^export /, '');
};

const CHESS = {
  a: { upgradeNum: 3 },
  b: { upgradeNum: 4, baseId: 'a' },
  gold: { isGolden: true, upgradeNum: 2 },
  one: { upgradeNum: 1 },
};
const ITEMS = { i1: {} };
const LOOKUPS = { getChess: (id) => CHESS[id] || null, getItem: (id) => ITEMS[id] || null };
stubData.tables.chess = CHESS;
stubData.tables.items = ITEMS;

// 0.4.1：mergeHint 移到 gameLogic/shop.js，由 gameLogic.js 转出；shopBar 只做 re-export。
const SB = new Function('mergeHint', 'mergeProgress', 'mergeTarget', 'LOOKUPS', 't',
  [grab('armedSlotOf'), line('export const slotFrozen'), line('export const armKey')].join('\n') +
  '\nreturn { mergeHint, slotFrozen, armKey, armedSlotOf };')(
  G.mergeHint, G.mergeProgress, G.mergeTarget, LOOKUPS, t);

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

const piece = (id, extra = {}) => ({ kind: 'chess', id, ...extra });
const PRIVS = [
  null, {},
  { hand: [piece('a'), piece('a')] },
  { hand: [piece('a'), piece('a'), piece('a')] },
  { hand: [piece('a'), piece('a')], board: [piece('a', { row: 5, col: 3 })] },
  { hand: [piece('a'), piece('a'), piece('b')] },
  { hand: [piece('gold'), piece('gold')] },
  { hand: [piece('one'), piece('one')] },
  { hand: [piece('a'), piece('a')], temp: [piece('a')] },
  { hand: [piece('z'), piece('z')] },
];
const IDS = ['a', 'b', 'gold', 'one', 'z'];

const SLOTS = [{ id: 'c1' }, { id: 'c2', sold: true }, { id: 7 }, null, { id: 'c5' }];
const REWARDS = [{ id: 'r1' }, { id: 'r2', sold: true }];
const KEYS = [
  'c:0:c1', 'c:1:c2', 'c:2:7', 'c:3:', 'c:4:c5', 'c:9:c1', 'r:0:r1', 'r:1:r2',
  'i:0:c1', 'x:0:c1', 'c:0:', ':0:c1', 'c:00:c1', 'c:-1:c1', 'c:0:c1 ', null, 7,
];

const ARM = [['c', 0, { id: 'x1' }], ['i', 3, null], ['r', 1, {}], ['c', 0, { id: 9 }]];

const outs = {
  hint: PRIVS.flatMap((p) => IDS.map((id) => SB.mergeHint(p, id))),
  frozen: [[null], [{ frozen: true }], [{ frozen: false }, true], [{}, false], [{ frozen: 0 }]].map(
    ([s, tg]) => SB.slotFrozen(s, tg)),
  arm: ARM.map(([k, i, s]) => SB.armKey(k, i, s)),
  armed: KEYS.map((k) => SB.armedSlotOf(k, SLOTS, REWARDS)),
};

const checks = [{
  name: 'shopbar',
  out: canon(outs),
  spec: { chess: CHESS, items: ITEMS, privs: PRIVS, ids: IDS, slots: SLOTS, rewards: REWARDS, keys: KEYS,
    frozen: [[null], [{ frozen: true }], [{ frozen: false }, true], [{}, false], [{ frozen: 0 }]],
    arm: ARM },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
