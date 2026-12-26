// tools/dump-ui-ticker.mjs
//
// public/js/ui/ticker.js 的队列规则对拍：tickerLineLive / tickerSupersedes / enqueueTickerLines /
// pruneTickerLines / nextTickerLine。ticker 顶层依赖 vendor/preact 组件与 store / audio，用
// detailpanel-stub-loader.mjs 兜住（纯函数仍取自原文件）。
// 用法：node --experimental-loader ./tools/detailpanel-stub-loader.mjs tools/dump-ui-ticker.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uiticker.dump.json');
const T = await import('../reference/app/public/js/ui/ticker.js');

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

const L = (id, type, round, playerId, priority) => ({ id, text: 'L' + id, type, round, playerId, priority });
const BOSS = (id, playerId, round, priority = 30) => L(id, 'BOSS_HIT', round, playerId, priority);
const CHAR = (id, priority = 20) => L(id, 'CHAR_DAMAGE', 1, null, priority);

const LIVE_CASES = [
  [null, 3], [BOSS(1, 'p1', 3), 3], [BOSS(1, 'p1', 3), 4], [BOSS(1, 'p1', null), 4], [BOSS(1, 'p1', 3), null],
  [BOSS(1, 'p1', '3'), 3], [CHAR(2), 9], [L(3, 'SHOP_LEVEL', null, null, 11), null],
];

const SUPER_CASES = [
  [BOSS(2, 'p1', 3), BOSS(1, 'p1', 3)],
  [BOSS(2, 'p1', 3), BOSS(1, 'p2', 3)],
  [BOSS(2, 'p1', 3), BOSS(1, 'p1', 4)],
  [BOSS(2, null, 3), BOSS(1, null, 3)],
  [CHAR(2), CHAR(1)],
  [BOSS(2, 'p1', null), BOSS(1, 'p1', null)],
  [null, BOSS(1, 'p1', 3)],
  [BOSS(2, 'p1', 3), null],
];

const ENQ_CASES = [
  [[], null, [CHAR(1)]],
  [[CHAR(1)], null, [BOSS(2, 'p1', 1), L(3, 'GOLDEN_CHAR', 1, null, 2)]],
  [[CHAR(1)], BOSS(9, 'p1', 2), [BOSS(10, 'p1', 2)]],
  [[CHAR(1), BOSS(9, 'p1', 2)], null, [BOSS(10, 'p1', 2)]],
  [[L(1, 'A', 1, null, 1), L(2, 'B', 1, null, 2), L(3, 'C', 1, null, 3), L(4, 'D', 1, null, 4)], null, [L(5, 'E', 1, null, 0)]],
  [[L(1, 'A', 1, null, 5), L(2, 'B', 1, null, 5)], null, [L(3, 'C', 1, null, 5)]],
  [[CHAR(1)], null, [null, CHAR(2), null]],
  [[L(1, 'A', 1, null, 1)], null, [L(2, 'B', 1, null, 3), L(3, 'C', 1, null, 2), L(4, 'D', 1, null, 1)]],
];

const PRUNE_CASES = [
  [[BOSS(1, 'p1', 3), BOSS(2, 'p2', 4), CHAR(3)], null, 3],
  [[BOSS(1, 'p1', 3), BOSS(2, 'p2', 4), CHAR(3)], BOSS(9, 'p1', 3), 3],
  [[BOSS(1, 'p1', 3), BOSS(2, 'p2', 4), CHAR(3)], BOSS(9, 'p1', 4), 3],
  [[BOSS(1, 'p1', null), BOSS(2, 'p2', 4)], CHAR(9), null],
  [[], null, 5],
];

const NEXT_CASES = [
  [[BOSS(1, 'p1', 3), BOSS(2, 'p2', 4), CHAR(3)], 3],
  [[BOSS(1, 'p1', 4), CHAR(3)], 3],
  [[], 3],
  [[null, CHAR(4)], 3],
  [[BOSS(1, 'p1', null), BOSS(2, 'p2', 4)], 4],
];

const ENQ_MAX_CASES = [
  { q: [CHAR(1), CHAR(2)], c: null, f: [BOSS(3, 'p1', 1)], max: 2 },
];

const outs = {
  live: LIVE_CASES.map(([l, r]) => T.tickerLineLive(l, r)),
  super: SUPER_CASES.map(([a, b]) => T.tickerSupersedes(a, b)),
  enqueue: ENQ_CASES.map(([q, c, f]) => T.enqueueTickerLines(q, c, f)),
  enqueue2: ENQ_MAX_CASES.map(({ q, c, f, max }) => T.enqueueTickerLines(q, c, f, max)),
  prune: PRUNE_CASES.map(([q, c, r]) => T.pruneTickerLines(q, c, r)),
  next: NEXT_CASES.map(([q, r]) => T.nextTickerLine(q, r)),
};

const checks = [{
  name: 'uiticker',
  out: canon(outs),
  spec: {
    liveCases: LIVE_CASES, superCases: SUPER_CASES, enqCases: ENQ_CASES, enqMaxCases: ENQ_MAX_CASES,
    pruneCases: PRUNE_CASES, nextCases: NEXT_CASES,
  },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
