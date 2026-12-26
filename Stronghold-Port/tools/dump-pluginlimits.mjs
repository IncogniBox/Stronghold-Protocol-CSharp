// tools/dump-pluginlimits.mjs
//
// shared/plugins/manifest.js 的字节上限：`PLUGIN_MAX_BYTES`、`pluginByteLimit(cls)`，以及
// `checkPluginFiles` 按 class 取上限（cosmetic 512 MiB，其余 200 MiB；未知 class 回落 200 MiB）。
// 用法：node tools/dump-pluginlimits.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import * as M from '../reference/app/shared/plugins/manifest.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/pluginlimits.dump.json');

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

const MB = 1048576;
const CLASSES = ['lang', 'cosmetic', 'content', 'script', 'ui', 'trusted', null, 'nope'];
const FILE_CASES = [
  // cosmetic 的 512 MiB 上限：300 MiB 通过、512 MiB 恰好通过、512 MiB + 1 字节拒绝
  { class: 'cosmetic', files: [{ rel: 'a.png', bytes: 300 * MB }] },
  { class: 'cosmetic', files: [{ rel: 'a.png', bytes: 512 * MB }] },
  { class: 'cosmetic', files: [{ rel: 'a.png', bytes: 512 * MB + 1 }] },
  // content / ui / script / trusted 仍走 200 MiB
  { class: 'content', files: [{ rel: 'a.png', bytes: 200 * MB }] },
  { class: 'content', files: [{ rel: 'a.png', bytes: 200 * MB + 1 }] },
  { class: 'ui', files: [{ rel: 'a.png', bytes: 200 * MB + 1 }] },
  // 未知 class：kind 回落 content，上限回落 200 MiB
  { class: 'nope', files: [{ rel: 'a.png', bytes: 300 * MB }] },
  // lang 只收 .json：300 个 1 MiB 的文件合计 300 MiB，超过 200 MiB
  { class: 'lang', files: Array.from({ length: 300 }, (_, i) => ({ rel: `a${i}.json`, bytes: MB })) },
];

// ---- app 兼容 / versions 校验 / 按版本支持 ----
const COMPAT = [
  ['>=0.4.0 <0.5.0', null],
  ['>=0.3.0 <0.4.0', null],
  ['0.3.x', null],
  ['^0.3.1', null],
  ['>=0.5.0', null],
  ['*', null],
  ['0.4.x', '0.4.1'],
  ['>=0.3.0 <0.4.0', '0.5.0'],
  ['>=0.3.0 <0.4.0', '0.3.5'],
  ['x', null],
  ['', null],
];
const VERSIONS = [
  ['act2autochess'],
  ['act2autochess', 'act1autochess'],
  [],
  ['act2autochess', 'act2autochess'],
  ['nope'],
  'act2autochess',
  null,
];
const SUPPORTS = [
  [{ class: 'lang' }, null],
  [{ class: 'content' }, null],
  [{ class: 'content', versions: ['act1autochess'] }, null],
  [{ class: 'content', versions: ['act1autochess'] }, 'act1autochess'],
  [{ class: 'script', versions: [] }, null],
  [{ class: 'ui' }, 'act3autochess@V3_1'],
  [{ class: 'trusted', versions: ['act3autochess@V3_1'] }, 'act3autochess@V3_1'],
  [{ class: 'trusted', versions: ['act3autochess@V3_1'] }, null],
];

const checks = [{
  name: 'pluginlimits',
  out: canon({
    pluginMaxBytes: M.PLUGIN_MAX_BYTES,
    limits: CLASSES.map((c) => M.pluginByteLimit(c)),
    files: FILE_CASES.map((c) => M.checkPluginFiles({ class: c.class }, c.files)),
    compat: COMPAT.map(([r, v]) => (v === null ? M.appCompatible(r) : M.appCompatible(r, v))),
    versions: VERSIONS.map((v) => M.validPluginVersions(v)),
    supports: SUPPORTS.map(([m, v]) => (v === null ? M.pluginSupportsVersion(m) : M.pluginSupportsVersion(m, v))),
  }),
  spec: { classes: CLASSES, fileCases: FILE_CASES, compat: COMPAT, versions: VERSIONS, supports: SUPPORTS },
}];

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'classes', CLASSES.length, 'fileCases', FILE_CASES.length,
  'compat', COMPAT.length, 'versions', VERSIONS.length, 'supports', SUPPORTS.length);
