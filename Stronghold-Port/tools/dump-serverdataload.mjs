// tools/dump-serverdataload.mjs
//
// server/data.js `loadData` 的装载判据对拍：枚举 / 解析失败跳过 / 缺失清单 / 覆盖层写回。
// data.js 可以直接 import；用 `workshopDir: null` 关掉真正的工坊装载（那一层由 `workshopApply` 的对拍覆盖），
// 覆盖层写回单独用一个桩函数测。
// 用法：node tools/dump-serverdataload.mjs
import { writeFileSync, mkdirSync, rmSync } from 'node:fs';
import { resolve, join } from 'node:path';
import { tmpdir } from 'node:os';
import { loadData, DATA_FILES } from '../reference/app/server/data.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'serverdataload.dump.json');
const VROOT = '/fixture';
const REAL = join(tmpdir(), 'sp-dataload-fixture');

const FILES = {};
const writeFixture = (rel, text) => {
  const real = join(REAL, ...rel.split('/'));
  mkdirSync(join(real, '..'), { recursive: true });
  writeFileSync(real, text);
  FILES[VROOT + '/' + rel] = text;
};

rmSync(REAL, { recursive: true, force: true });
mkdirSync(REAL, { recursive: true });

writeFixture('d0/config.json', '{"ok":true}');
writeFixture('d0/chess.json', '{"a":1}');
writeFixture('d0/notes.txt', 'not json');
writeFixture('d0/local-fx.json', '{"ignored":true}');
writeFixture('d0/upper.JSON', '{"upper":1}');
writeFixture('d1/bad.json', '{ nope');
writeFixture('d1/config.json', '{"ok":true}');

const CASES = [
  { name: 'empty-dir', dir: 'missing' },
  { name: 'basic', dir: 'd0' },
  { name: 'bad-json', dir: 'd1' },
];

const realDir = (rel) => (rel === 'missing' ? join(REAL, 'nope') : join(REAL, rel));

const out = CASES.map((c) => {
  const logs = [];
  const log = { warn: (m) => logs.push('warn:' + m), error: (m) => logs.push('error:' + m), info: () => {} };
  const data = loadData(realDir(c.dir), { log, expected: ['config', 'chess'], workshopDir: null });
  // 归一化：真实临时目录 → 虚拟路径；库自带的 JSON 报错文案 → `parse failed`（与 C# 侧的假解析器一致）
  const norm = (m) => m.split(REAL).join(VROOT).split('\\').join('/').replace(/(skipping [^:]+: ).*/, '$1parse failed');
  return { keys: Object.keys(data).sort(), data, logs: logs.map(norm) };
});

// 覆盖层写回（桩）：只测「合并后的表逐键写回」
const overlayLogs = [];
const overlayData = loadData(realDir('d0'), {
  log: { warn: (m) => overlayLogs.push('warn:' + m), error: (m) => overlayLogs.push('error:' + m), info: () => {} },
  expected: ['config'],
  workshopDir: null,
});
const stub = { merged: { ...overlayData, chess: { merged: true }, extra: { x: 1 } } };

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
    name: 'serverdataload',
    spec: { cases: CASES, files: FILES, expected: ['config', 'chess'], overlay: stub.merged },
    out: canon({ cases: out, overlay: Object.keys(stub.merged).sort() }),
  }],
}, null, 1));
console.log('wrote', OUT);
