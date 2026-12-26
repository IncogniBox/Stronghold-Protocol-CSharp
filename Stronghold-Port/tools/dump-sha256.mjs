// tools/dump-sha256.mjs
//
// shared/sha256.js 的纯逻辑对拍（UTF-8 字节 + 摘要 + 增量）。
// 用法：node tools/dump-sha256.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/sha256.dump.json');
const S = await import('../reference/app/shared/sha256.js');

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

const LONE_HI = String.fromCharCode(0xd800);
const LONE_LO = String.fromCharCode(0xdc00);
const TEXTS = ['', 'abc', 'abcdbcdecdefdefgefghfghighijhijkijkljklmklmnlmnomnopnopq', '中文', '😀',
  LONE_HI, LONE_LO, 'a'.repeat(55), 'a'.repeat(56), 'a'.repeat(63), 'a'.repeat(64), 'a'.repeat(65),
  'a'.repeat(1000), 'x' + LONE_HI + 'y'];
const PIECES = [['ab', 'c'], ['a'.repeat(60), 'b'.repeat(10)], ['x', '', 'yz']];
const BYTES = [[0, 1, 2, 255], []];
const enc = (s) => ({ units: Array.from({ length: s.length }, (_, i) => s.charCodeAt(i)) });

const outs = {
  utf8: TEXTS.map((t) => Array.from(S.utf8(t))),
  hex: TEXTS.map((t) => S.sha256Hex(t)),
  digest: [Array.from(S.sha256('abc'))],
  pieces: PIECES.map((ps) => {
    const h = S.createSha256();
    for (const p of ps) h.update(p);
    return h.hex();
  }),
  bytes: BYTES.map((b) => S.sha256Hex(new Uint8Array(b))),
  twice: (() => {
    const h = S.createSha256().update('abc');
    const a = h.hex();
    const b = h.hex();
    return [a, b];
  })(),
};

const checks = [{
  name: 'sha256', out: canon(outs),
  spec: { texts: TEXTS.map(enc), pieces: PIECES.map((ps) => ps.map(enc)), bytes: BYTES },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
