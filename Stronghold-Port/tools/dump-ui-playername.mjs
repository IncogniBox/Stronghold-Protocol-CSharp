// tools/dump-ui-playername.mjs
//
// public/js/ui/playerName.js 的纯逻辑对拍（昵称归一化与孤立代理项）。
// 用法：node tools/dump-ui-playername.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uiplayername.dump.json');
const P = await import('../reference/app/public/js/ui/playerName.js');
const Constants = await import('../reference/app/shared/constants.js');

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

const LONE = String.fromCharCode(0xd800);
const LOW = String.fromCharCode(0xdc00);
const PAIR = '😀';
const INPUTS = [
  null, '', '   ', '  a  b ', 'a\t\nb', 'a\u00a0b', 'a\ufeffb', 'a\u200bb', 'a\u0007b', 'a\u0085b',
  'e\u0301', 'é', '一二三四五六七八九十十一十二', '😀😀😀😀😀😀', 'a' + '😀'.repeat(6), '😀'.repeat(7),
  LONE, 'a' + LONE + 'b', LONE + LOW, LOW + LONE, 5, true, { a: 1 }, [1, 2, [3]],
];
const STRIPS = [LONE, 'a' + LONE + 'b', LONE + LOW, LOW + LONE, PAIR, 'a' + PAIR + 'b', LOW, ''];

// 输出按 UTF-16 码元给出：孤立代理项无法安全经过 JSON 往返。
const units = (s) => Array.from({ length: s.length }, (_, i) => s.charCodeAt(i));

const outs = {
  nameMaxLen: Constants.NAME_MAX_LEN,
  sanitize: INPUTS.map((x) => units(P.sanitizeName(x))),
  valid: INPUTS.map((x) => P.isValidName(x)),
  strip: STRIPS.map((x) => units(P.stripLoneSurrogates(x))),
};
const enc = (v) => (typeof v === 'string' ? { units: units(v) } : { value: v });
const checks = [{ name: 'playername', out: canon(outs), spec: { inputs: INPUTS.map(enc), strips: STRIPS.map(enc) } }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
