// tools/dump-viewplan.mjs
//
// public/js/render/app/view.js 的对拍：相机种类归一、3D 区 / 2D 行带、预览区与首领可见性、
// 静止与飞行两套视图、棋盘偏好。0.4：固定 19×21，没有布局参数。
// view.js 是纯模块（Node 里能直接 import），所以这里 import 真的那份，不抄判据。
// 用法：node tools/dump-viewplan.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import {
  showsPen, viewKind, boardArea, bandFor, fieldRows, penShown, leaderShown, restView, flightView,
  boardPreference,
} from '../reference/app/public/js/render/app/view.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/viewplan.dump.json');

const KINDS = ['prep', 'normal', 'unite', 'boss', 'bossPrep', 'pen', 'hidden', 'weird', null];
const OPTS = [{}, { side: 'R' }, { rect: { r0: 0, r1: 5, c0: 0, c1: 10 } }, { area: 2, side: 'R' }];
const FLIGHTS = [
  ['prep', 'normal'], ['normal', 'prep'], ['prep', 'boss'], ['pen', 'prep'], ['bossPrep', 'boss'], ['normal', 'unite'],
  ['bossPrep', 'normal'], ['pen', 'normal'],
];
const BOARD_PREFS = [[null, null], [null, '2d'], ['2d', '3d'], ['3d', null], ['auto', '2d'], ['x', '3d'], ['2d', 'weird']];

// `?board=` 来自 location.search：在 Node 里临时挂一个再调真的 boardPreference。
const withQuery = (search, opt) => {
  const had = Object.prototype.hasOwnProperty.call(globalThis, 'location');
  const prev = globalThis.location;
  Object.defineProperty(globalThis, 'location', { value: search == null ? undefined : { search: '?board=' + search }, configurable: true });
  let r;
  try { r = boardPreference(opt === null ? undefined : opt); } finally {
    if (had) Object.defineProperty(globalThis, 'location', { value: prev, configurable: true });
    else delete globalThis.location;
  }
  return r;
};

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

const views = KINDS.map((kind) => OPTS.map((opts) => {
  const vk = viewKind(kind, opts);
  return {
    kind: vk,
    pen: showsPen(vk),
    penShown: penShown(vk, null),
    leader: leaderShown(vk, null),
    area: boardArea(vk),
    band: bandFor(vk),
    field: fieldRows(vk),
    rest: restView(vk),
  };
}));

const flights = FLIGHTS.map(([prev, vk]) => flightView(prev, vk));
const boardPrefs = BOARD_PREFS.map(([q, opt]) => withQuery(q, opt));

const out = { views, flights, boardPrefs };
const spec = { kinds: KINDS, opts: OPTS, flights: FLIGHTS, boardPrefs: BOARD_PREFS };
const checks = [{ name: 'viewplan', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
