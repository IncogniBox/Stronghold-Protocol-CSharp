// tools/dump-tilescreen.mjs
//
// public/js/ui/facingWheel.js 的 tileScreen 对拍：raw 解包 / raw.tileScreen 优先 / 调试投影回落 / 异常 → null。
// 用法：node tools/dump-tilescreen.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/tilescreen.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/facingWheel.js'), 'utf8');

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
const rawLine = SRC.split('\n').find((l) => l.startsWith('const rawOf ='));
const TS = new Function([rawLine, grab('tileScreen')].join('\n') + '\nreturn tileScreen;')();

const RECT = { x: 1.5, y: 2.5, s: 10, poly: [[0, 0], [1, 0], [1, 1], [0, 1]] };
const PROJECT = (c, r, z) => ({ x: c * 10 + z, y: r * -10, s: 5 });
const HEIGHT = (r, c) => r + c;

const VIEWS = {
  v1: { tileScreen: () => RECT },
  v2: { raw: { tileScreen: () => RECT } },
  v3: { tileScreen: () => ({ x: NaN, y: 2 }), debug: { cam: { project: PROJECT }, app: { view: { getBoundingClientRect: () => ({ left: 100, top: 50 }) } } } },
  v4: { debug: { cam: { project: PROJECT }, app: { view: { getBoundingClientRect: () => ({ left: 100, top: 50 }) } }, tiles: { heightAt: HEIGHT } } },
  v5: { tileScreen: () => { throw new Error('x'); }, debug: { cam: { project: PROJECT }, app: { view: { getBoundingClientRect: () => ({ left: 0, top: 0 }) } } } },
  v6: {},
  v7: null,
};
const CELLS = [[0, 0], [1, 2], [1.5, 0], ['1', 0], [null, 0]];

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

const outs = Object.keys(VIEWS).flatMap((k) => CELLS.map(([r, c]) => TS(VIEWS[k], r, c)));

const checks = [{
  name: 'tilescreen',
  out: canon(outs),
  spec: { views: Object.keys(VIEWS), cells: CELLS },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
