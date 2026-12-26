// tools/dump-fxfonts.mjs
//
// public/js/render/fx/fonts.js 的对拍：伤害数字位图字体传给 PIXI 的那份规格（族 / 字号 / 填充 / 描边 / 阴影 / 字符集）。
// 用假的 `globalThis.PIXI.BitmapFont.from` 记录参数，再调真 `ensureDamageFonts`；第二次调用应是 no-op。
// 用法：node tools/dump-fxfonts.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'fxfonts.dump.json');

const calls = [];
globalThis.PIXI = {
  BitmapFont: {
    from(name, opts, extra) { calls.push({ name, opts, extra }); return {}; },
  },
};

const { ensureDamageFonts } = await import('../reference/app/public/js/render/fx/fonts.js');
ensureDamageFonts();
const first = calls.length;
ensureDamageFonts();
const second = calls.length;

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
  checks: [{ name: 'fxfonts', spec: {}, out: canon({ calls, first, second }) }],
}, null, 1));
console.log('wrote', OUT);
