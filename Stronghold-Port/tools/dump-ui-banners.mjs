// tools/dump-ui-banners.mjs
//
// public/js/ui/connBanner.js 的 `bannerVisible` 对拍（0.4 已删 goalBanner.js）。
// 模块顶层导入 UI 组件 / net / store / device，用 detailpanel-stub-loader.mjs 兜住。
// 用法：node --experimental-loader ./tools/detailpanel-stub-loader.mjs tools/dump-ui-banners.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uibanners.dump.json');
const C = await import('../reference/app/public/js/ui/connBanner.js');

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

const CONNS = [
  undefined, null, {},
  { status: 'idle' }, { status: 'idle', everOnline: true },
  { status: 'connecting' }, { status: 'connecting', everOnline: true },
  { status: 'handshaking' }, { status: 'handshaking', everOnline: true },
  { status: 'connected' }, { status: 'connected', everOnline: true },
  { status: 'online' }, { status: 'online', everOnline: true },
  { status: 'reconnecting', everOnline: true },
  { status: 'closed' }, { status: 'closed', everOnline: true },
  { status: 'weird', everOnline: true },
];
const FLAGS = [
  [false, false, false], [true, false, false], [true, true, false],
  [true, false, true], [true, true, true],
];

const outs = {
  visible: FLAGS.flatMap(([entered, restoring, stale]) =>
    CONNS.map((conn) => C.bannerVisible(conn, entered, restoring, stale))),
};

const checks = [{
  name: 'uibanners',
  out: canon(outs),
  spec: { conns: CONNS, flags: FLAGS },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
