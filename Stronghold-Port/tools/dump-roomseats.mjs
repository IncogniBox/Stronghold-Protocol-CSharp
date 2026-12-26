// tools/dump-roomseats.mjs
//
// screens/room.js 的座位助手对拍：normalizeSeats / aiLastOption（0.4 已删 seatCapRoomRange /
// isAlignBlocked / hostStartAlignBlocked；roomFacts 依赖缺失的 store.js isSpectating，暂不对拍）。
// 函数私有依赖很少，用 grab 取源码 + 注入 shared/constants.js 的 MAX_SEATS。
// 用法：node tools/dump-roomseats.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { MAX_SEATS } from '../reference/app/shared/constants.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/roomseats.dump.json');
const APP = process.env.SP_UPSTREAM_040 || resolve(ROOT, 'reference/app');
const SRC = readFileSync(resolve(APP, 'public/js/screens/room.js'), 'utf8');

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

const R = new Function('MAX_SEATS', [
  grab(SRC, 'normalizeSeats'),
  grab(SRC, 'aiLastOption'),
  'return { normalizeSeats, aiLastOption };',
].join('\n'))(MAX_SEATS);

const ROOMS = [
  null, {}, { mode: 'solo' }, { mode: 'solo', seats: [{ playerId: 'p' }] },
  { mode: 'coop', seats: [{ playerId: 'p1' }, null, { playerId: 'p2', seat: 9 }] },
  { mode: 'coop', seatCap: 6, seats: [{ playerId: 'a' }, { playerId: 'b' }] },
  { mode: 'coop', seatCap: 0 }, { mode: 'coop', seatCap: -3 }, { mode: 'coop', seatCap: 1.5 },
  { mode: 'coop', seatCap: 1e9 }, { mode: 'coop', seatCap: 2, seats: 'x' },
  { mode: 'coop', seatCap: 3, seats: [5, 'x', [], { seat: 2.5 }] },
  { mode: 'coop', seatCap: 4, seats: [{ seat: 1 }, { seat: '2' }, { seat: 0 }] },
];
const FACT_MY = ['p1', null, 'zz'];

const AI = [
  [null, 'p1'], [{}, 'p1'], [{ mode: 'solo' }, 'p1'], [{ mode: 'coop' }, 'p1'],
  [{ mode: 'coop', aiPicksLast: true, hostId: 'p1' }, 'p1'],
  [{ mode: 'coop', aiPicksLast: true, hostId: 'p1' }, 'p2'],
  [{ mode: 'coop', aiPicksLast: 1, hostId: null }, 'p1'],
  [{ mode: 'coop', aiPicksLast: true }, 'p1'],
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
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const OUTS = {
  maxSeats: MAX_SEATS,
  seats: ROOMS.map((r) => R.normalizeSeats(r)),
  ai: AI.map(([r, me]) => R.aiLastOption(r, me)),
};

const checks = [{
  name: 'roomseats',
  spec: { rooms: ROOMS, myIds: FACT_MY, ai: AI },
  out: canon(OUTS),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(OUTS).length);
