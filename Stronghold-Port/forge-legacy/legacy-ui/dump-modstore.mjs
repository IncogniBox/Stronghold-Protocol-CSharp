// tools/dump-modstore.mjs
//
// public/js/mods/store.js 的可移植那半对拍：键规则、内存后端的读写复制语义、list 前缀与 usage。
// store.js 在 Node 里能直接 import（顶层不碰 navigator / indexedDB），所以这里用真的那份。
// 用法：node tools/dump-modstore.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { createMemoryBackend, safeModKey, MOD_PREFIX } from '../reference/app/public/js/mods/store.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/modstore.dump.json');

const KEYS = ['mods/a/b', '', '/a', 'a\\b', 'a/../b', 'a/./b', 'a//b', 'a/b/', '..', 'a'.repeat(1025), 'ok/路径', 5, null];
const KEY_A = 'mods/a/pack.json';
const KEY_B = 'mods/a/b.txt';
const KEY_C = 'mods/b/x';

async function script() {
  const s = createMemoryBackend();
  const log = [];
  log.push(await s.has(KEY_A));
  await s.write(KEY_A, new Uint8Array([1, 2, 3]));
  log.push(await s.has(KEY_A));
  const r = await s.read(KEY_A);
  log.push(r ? [...r] : null);
  r[0] = 9;
  const again = await s.read(KEY_A);
  log.push(again ? [...again] : null);
  await s.write(KEY_B, 'hello');
  await s.write(KEY_C, new Uint8Array(0));
  log.push(await s.list());
  log.push(await s.list('mods/a/'));
  log.push(await s.usage());
  await s.remove(KEY_A);
  log.push(await s.has(KEY_A));
  log.push(await s.read(KEY_A));
  log.push(await s.list());
  log.push(await s.usage());
  log.push(await s.name);
  return log;
}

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

const out = {
  prefix: MOD_PREFIX,
  safe: KEYS.map(safeModKey),
  script: await script(),
};
const spec = { keys: KEYS };
const checks = [{ name: 'modstore', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
