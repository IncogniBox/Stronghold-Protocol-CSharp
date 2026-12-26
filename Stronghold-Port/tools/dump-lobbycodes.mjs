// tools/dump-lobbycodes.mjs
//
// screens/lobby.js 的码助手对拍：normalizeCode / codeArg / parseRoomParam（0.4 已删 seatCap /
// hasRoomModPicker / LAYER_TEXT）。用 grab 取源码并把 ROOM_CODE_LEN / MAX_SEATS / N_ 注进去。
// 用法：node tools/dump-lobbycodes.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { ROOM_CODE_LEN, MAX_SEATS } from '../reference/app/shared/constants.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/lobbycodes.dump.json');
const APP = process.env.SP_UPSTREAM_040 || resolve(ROOT, 'reference/app');
const SRC = readFileSync(resolve(APP, 'public/js/screens/lobby.js'), 'utf8');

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

const L = new Function('ROOM_CODE_LEN', 'MAX_SEATS', 'N_', [
  grabConst(SRC, 'CODE_RE'),
  grab(SRC, 'normalizeCode'),
  grab(SRC, 'codeArg'),
  grab(SRC, 'parseRoomParam'),
  'return { normalizeCode, codeArg, parseRoomParam };',
].join('\n'))(ROOM_CODE_LEN, MAX_SEATS, (s) => s);

const CODES = [null, '', 'abcd', 'ABCD', 'ab-cd', 'a b c d', '?room=xy12', 'https://x/?room=ab12&y=1',
  '&room=zz99', 'room=12345', '中文ab12', 1234, true, 'ZZ-9999'];
const ARGS = [['ab12', 'zzzz'], [null, 'ab12'], ['12', 'ab12'], ['?room=cd34', 'zzzz'], ['', 'ab'], [5, 'ab12'],
  ['?room=ab', 'cd34'], ['  ', 'ef56']];
const SEARCHES = [null, '', '?room=ab12', '?room=AB12', '?room=ab', '?room=abcde', '?room=abcdef',
  '?room=abcdefg', '?room=%61b12', '?room=ab-12', '?room=ab12&x=1', 'room=ab12', '?ROOM=ab12',
  '?room=+ab12+', '?room=', '?xroom=ab12', '?room=%E4%B8%ADab'];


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
  roomCodeLen: ROOM_CODE_LEN,
  codes: CODES.map((c) => L.normalizeCode(c)),
  args: ARGS.map(([a, f]) => L.codeArg(a, f)),
  roomParam: SEARCHES.map((s) => L.parseRoomParam(s)),
};

const checks = [{
  name: 'lobbycodes',
  spec: { codes: CODES, args: ARGS, searches: SEARCHES },
  out: canon(OUTS),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(OUTS).length);
