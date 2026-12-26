// tools/dump-renderappbits.mjs
//
// render/app 剩余纯助手的对拍：`playback.js advanceEffectClock` 与 `pick.js pieceDirOf`。
// 两个模块都只 import 纯依赖，可以直接跑。
// 用法：node tools/dump-renderappbits.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { advanceEffectClock } from '../reference/app/public/js/render/app/playback.js';
import { pieceDirOf } from '../reference/app/public/js/render/app/pick.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'renderappbits.dump.json');

const SECONDS = [
  { name: 'zero', in: { which: 'num', v: 0 } },
  { name: 'negative', in: { which: 'num', v: -1 } },
  { name: 'nan', in: { which: 'nan' } },
  { name: 'inf', in: { which: 'inf' } },
  { name: 'string', in: { which: 'str', v: '0.5' } },
  { name: 'small', in: { which: 'num', v: 0.1 } },
  { name: 'quarter', in: { which: 'num', v: 0.25 } },
  { name: 'just-over', in: { which: 'num', v: 0.3 } },
  { name: 'three-quarters', in: { which: 'num', v: 0.75 } },
  { name: 'one', in: { which: 'num', v: 1 } },
  { name: 'big', in: { which: 'num', v: 2.6 } },
];

const inputOf = (t) => (t.which === 'num' ? t.v : t.which === 'nan' ? NaN : t.which === 'inf' ? Infinity : t.v);

const PIECES = [
  { name: 'up', piece: { dir: 'up' } },
  { name: 'down', piece: { dir: 'Down' } },
  { name: 'left', piece: { dir: 'LEFT' } },
  { name: 'right', piece: { dir: 'RIGHT' } },
  { name: 'unknown', piece: { dir: 'north' } },
  { name: 'empty', piece: { dir: '' } },
  { name: 'number', piece: { dir: 5 } },
  { name: 'no-dir', piece: {} },
  { name: 'null-piece', piece: null },
  { name: 'padded', piece: { dir: ' UP' } },
];

const clockCases = SECONDS.map((c) => {
  const calls = [];
  const effects = { update: (dt) => calls.push(dt) };
  advanceEffectClock(effects, inputOf(c.in));
  return { name: c.name, calls };
});

const pickCases = PIECES.map((c) => ({ name: c.name, got: pieceDirOf(c.piece) ?? null }));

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

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [{
    name: 'renderappbits',
    spec: { seconds: SECONDS, pieces: PIECES },
    out: canon({ clock: clockCases, pick: pickCases }),
  }],
}, null, 1));
console.log('wrote', OUT);
