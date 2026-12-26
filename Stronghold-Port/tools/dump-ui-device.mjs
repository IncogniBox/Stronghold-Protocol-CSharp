// tools/dump-ui-device.mjs
//
// public/js/ui/device.js 的纯部分对拍：screenLandscape / detectFeatures / featureClasses / reducedMotion / LONG_PRESS_MS。
// device.js 顶层导入 pwa / 组件 / i18n，这里按名字截出这几个函数 + `mq`，不加载整模块。
// 用法：node tools/dump-ui-device.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uidevice.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/device.js'), 'utf8');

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
const mqLine = SRC.split('\n').find((l) => l.startsWith('const mq ='));
const D = new Function([mqLine, grab('screenLandscape'), grab('detectFeatures'), grab('featureClasses'),
  grab('reducedMotion')].join('\n') + '\nreturn { screenLandscape, detectFeatures, featureClasses, reducedMotion };')();
const LONG_PRESS_MS = Number(SRC.match(/export const LONG_PRESS_MS = (\d+)/)[1]);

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

const WIN = (o = {}) => {
  const w = {
    matchMedia: (q) => ({ matches: !!(o.mq && o.mq[q]) }),
    navigator: { maxTouchPoints: o.touchPoints, standalone: o.standalone },
  };
  if (o.orientationType !== undefined) w.screen = { orientation: { type: o.orientationType } };
  if ('orientation' in o) w.orientation = o.orientation;
  if (!o.noDocument) w.document = { documentElement: {}, fullscreenEnabled: o.fsEnabled !== false };
  if (o.importMaps) w.HTMLScriptElement = { supports: (n) => n === 'importmap' };
  if (o.touchStart) w.ontouchstart = null;
  if (o.broadcast) w.BroadcastChannel = function () {};
  if (o.pointer) w.PointerEvent = function () {};
  if (o.gesture) w.GestureEvent = function () {};
  if (o.visualViewport) w.visualViewport = {};
  if (w.document?.documentElement && !o.noFsApi) w.document.documentElement.requestFullscreen = () => {};
  return w;
};

const WINS = [
  {}, { orientationType: 'landscape-primary' }, { orientationType: 'portrait-primary' },
  { orientationType: '' , orientation: 90 }, { orientationType: '', orientation: -90 },
  { orientation: 0 }, { orientation: 45 }, { orientation: '90' }, { orientation: null },
  { touchPoints: 5 }, { touchPoints: '2' }, { touchStart: true },
  { mq: { '(pointer: coarse)': true, '(any-pointer: coarse)': true, '(hover: hover)': true } },
  { mq: { '(any-pointer: fine)': true, '(any-hover: hover)': true, '(display-mode: standalone)': true } },
  { mq: { '(display-mode: fullscreen)': true }, standalone: true },
  { mq: { '(prefers-reduced-motion: reduce)': true } },
  { importMaps: true, broadcast: true, pointer: true, gesture: true, visualViewport: true },
  { noDocument: true },
  { fsEnabled: false },
];

const FEATURES = [
  { touch: true, coarse: true, coarsePrimary: true, hover: false, fullscreen: true, standalone: false, reducedMotion: false, screenLandscape: null },
  { touch: false, coarse: false, coarsePrimary: false, hover: true, fullscreen: false, standalone: true, reducedMotion: true, screenLandscape: true },
  { coarsePrimary: true, screenLandscape: false },
  { coarsePrimary: false, screenLandscape: false },
  {},
];

const wins = WINS.map((o) => WIN(o));

const outs = {
  longPress: LONG_PRESS_MS,
  landscape: wins.map((w) => D.screenLandscape(w)),
  reduced: wins.map((w) => D.reducedMotion(w)),
  features: wins.map((w) => D.detectFeatures(w)),
  classes: FEATURES.map((f) => D.featureClasses(f)),
};

const checks = [{
  name: 'uidevice',
  out: canon(outs),
  spec: { wins: WINS.map((o) => ({ ...o })), features: FEATURES },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
