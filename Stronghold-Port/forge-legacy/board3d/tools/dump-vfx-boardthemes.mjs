// tools/dump-vfx-boardthemes.mjs
//
// public/js/render/board3d/themes.js 的纯数据对拍：BOARD_THEMES / BOARD_THEME_IDS / DEFAULT_BOARD_THEME / boardTheme。
// 用法：node tools/dump-vfx-boardthemes.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxboardthemes.dump.json');
const T = await import('../reference/app/public/js/render/board3d/themes.js');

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

const IDS = ['autochess', 'skymirror', 'suilingcave', 'nope', '', null, 5, true];
const outs = {
  DEFAULT_BOARD_THEME: T.DEFAULT_BOARD_THEME,
  BOARD_THEME_IDS: T.BOARD_THEME_IDS,
  BOARD_THEMES: T.BOARD_THEMES,
  themes: IDS.map((id) => T.boardTheme(id)),
};
const checks = [{ name: 'vxboardthemes', out: canon(outs), spec: { ids: IDS } }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
