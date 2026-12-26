// tools/dump-seatart.mjs
//
// public/js/ui/seatArt.js 的纯逻辑对拍：cardOperators（去重 / 精锐优先 / 6★ 在前 / zh 同名排序）、
// hash32（私有的 FNV-1a，按名字截源码求值）、seatPortrait（本人选择 → 座位卡 → playerId 哈希挑池）。
// seatArt.js 只导入 portraitChain.js（无 DOM），直接引用原文件。
// 用法：node tools/dump-seatart.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/seatart.dump.json');
const SA = await import('../reference/app/public/js/ui/seatArt.js');

const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/seatArt.js'), 'utf8');
const grab = (name) => {
  const key = 'function ' + name + '(';
  const at = SRC.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  const open = SRC.indexOf('{', at + key.length);
  let depth = 0;
  for (let i = open; i < SRC.length; i++) {
    if (SRC[i] === '{') depth++;
    else if (SRC[i] === '}' && --depth === 0) return SRC.slice(at, i + 1);
  }
  throw new Error('unbalanced ' + name);
};
const { hash32 } = new Function(grab('hash32') + '\nreturn { hash32 };')();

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

const CHESS = [
  { charId: 'chen', name: '陈', rarity: 6 },
  { charId: 'chen', name: '陈', rarity: 6, isGolden: true },
  { charId: 'chen', name: '陈', rarity: 6, isGolden: true, visible: false },
  { charId: 'amiya', name: '阿米娅', rarity: 5 },
  { charId: 'silver', name: '银灰', rarity: 6 },
  { charId: 'w', name: 'W', rarity: 6 },
  { charId: 'f12', name: '12F', rarity: 3 },
  { charId: 'diy', name: '自制', rarity: 6, isDiy: true },
  { charId: 'noid' },
  { name: '无charId', rarity: 6 },
  { charId: 'noname', rarity: 2 },
  { charId: 'strRarity', name: '字符串稀有', rarity: '7' },
  { charId: 'nanRarity', name: 'NaN稀有', rarity: 'x' },
  { charId: 'plain', name: '普通', rarity: 4 },
  { charId: 'sameA', name: '同名', rarity: 4 },
  { charId: 'sameB', name: '同名', rarity: 4 },
  null, 'x',
];

const HASHES = ['p1', 'p2', 'player-9', '', '陈', '😀', 'a😀b', null, 7];

const CHESS2 = [
  { charId: 'charA', name: 'A', rarity: 6, assets: { portrait: 'charA' } },
  { charId: 'charB', name: 'B', rarity: 5, assets: { portrait: 'charB' } },
  { charId: 'charC', name: 'C', rarity: 5, assets: { portrait: 'charC' } },
];
const CARDS = SA.cardOperators(CHESS2);
const CTX = SA.cardContext(CARDS);

const SEATS = [
  [null, {}],
  [{}, {}],
  [{ playerId: null }, {}],
  [{ playerId: 'p1' }, { myId: 'p1', myCard: 'charA' }],
  [{ playerId: 'p1' }, { myId: 'p1', myCard: '' }],
  [{ playerId: 'p1', card: 'charB' }, { myId: 'p1', myCard: 'charA' }],
  [{ playerId: 'p2', card: 'charB' }, { myId: 'p1', myCard: 'charA' }],
  [{ playerId: 'p3' }, {}],
  [{ playerId: 'p4', card: 'nope' }, {}],
  [{ playerId: 'p5', card: '' }, {}],
  [{ playerId: 'p6', card: 'charC' }, {}],
];

const SRC_CASES = [
  [[null, '', '/a.png', '/b.png'], []],
  [['/a.png', '/b.png'], ['/a.png']],
  [['/a.png'], ['/a.png', '/b.png']],
  [null, []],
];

const outs = {
  pref: SA.CARD_PREF,
  cards: SA.cardOperators(CHESS),
  hash: HASHES.map((s) => hash32(s)),
  seats: SEATS.map(([seat, ctx]) => SA.seatOperator(seat, CTX, {
    myId: ctx.myId ?? null, myCard: ctx.myCard ?? '',
  })),
  srcs: SRC_CASES.map(([srcs, failed]) => SA.seatArtSrc(srcs, failed)),
};

const checks = [{
  name: 'seatart',
  out: canon(outs),
  spec: { chess: CHESS, hashes: HASHES, chess2: CHESS2, seats: SEATS, srcCases: SRC_CASES },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length, 'cards', CARDS.length);
