// tools/dump-lobbyextras.mjs
//
// screens/lobby.js 的 recentRooms / rememberRoom、screens/stats.js 的 HISTORY_PAGE 对拍
// （0.4 已删 recruitingRooms / records.js 的 lastLocalRecord；grab 源码 + 注入 loadPref / savePref）。
// 用法：node tools/dump-lobbyextras.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/lobbyextras.dump.json');
const APP = process.env.SP_UPSTREAM_040 || resolve(ROOT, 'reference/app');
const LOBBY = readFileSync(resolve(APP, 'public/js/screens/lobby.js'), 'utf8');
const STATS = readFileSync(resolve(APP, 'public/js/screens/stats.js'), 'utf8');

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
const line = (src, prefix) => src.split('\n').find((l) => l.startsWith(prefix));

const prefs = {};
const loadPref = (k, d) => (k in prefs ? prefs[k] : d);
const savePref = (k, v) => { prefs[k] = v; };

const L = new Function('loadPref', 'savePref', [
  'const ROOM_CODE_LEN = 4;',
  grabConst(LOBBY, 'CODE_RE'),
  grab(LOBBY, 'recentRooms'),
  grab(LOBBY, 'rememberRoom'),
  'return { recentRooms, rememberRoom };',
].join('\n'))(loadPref, savePref);

const HISTORY_PAGE = Number(line(STATS, 'export const HISTORY_PAGE =').match(/(\d+)/)[1]);

const RECENT = [
  null, [], ['ABCD', 'EFGH', 'IJKL', 'MNOP', 'QRST'], ['abcd', 'ABCD', 'A1B2', 'AB', 'ABCDEFG'], 'x',
  ['ABCD', 5, 'EFGH'],
];
const REMEMBER = [
  ['ABCD', 'EFGH'],
  [null, 'ABCD'],
  [['ABCD', 'EFGH'], 'ABCD'],
  [['ABCD', 'EFGH'], 'ZZZZ9'],
  [['ABCD', 'EFGH'], 'efgh'],
  [['AB', 'CD'], 'EFGH'],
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

const recentOut = RECENT.map((stored) => {
  for (const k of Object.keys(prefs)) delete prefs[k];
  prefs.recentRooms = stored;
  return L.recentRooms();
});
const rememberOut = REMEMBER.map(([stored, code]) => {
  for (const k of Object.keys(prefs)) delete prefs[k];
  prefs.recentRooms = stored;
  L.rememberRoom(code);
  return prefs.recentRooms === undefined ? null : prefs.recentRooms;
});
const OUTS = {
  historyPage: HISTORY_PAGE,
  recent: recentOut,
  remember: rememberOut,
};

const checks = [{
  name: 'lobbyextras',
  spec: { recent: RECENT, remember: REMEMBER },
  out: canon(OUTS),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(OUTS).length);
