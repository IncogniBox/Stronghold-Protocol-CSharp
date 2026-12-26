// tools/dump-battlesimload.mjs
//
// public/js/battle/ 三块装载判据的对拍：模拟数据缺件、干员特性运行时哈希钉、彩排 spec 的官方判定与宿主超时。
// SIM_DATA_FILES 与宿主常量从真模块 import；traitRuntimeHash / missing / rehearsal 的判据按源码抄一份
// （rehearsal.js 顶层 import runner，Node 里起不来）。
// 用法：node tools/dump-battlesimload.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { SIM_DATA_FILES } from '../reference/app/public/js/battle/simLoader.js';
import { WORKER_TIMEOUT_MS, WORKER_LOAD_TIMEOUT_MS } from '../reference/app/public/js/battle/simHost.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/battlesimload.dump.json');

const WORKER_URL = '/js/battle/rehearsalWorker.js';
const MAX_PENDING_TASKS = 3;

const traitRuntimeHash = (raw) => {
  const hashes = Object.values(raw.garrisons ?? {}).filter((g) => g.operatorTrait).map((g) => g.operatorTrait.runtime);
  if (!hashes.length) return null;
  if (hashes.some((h) => typeof h !== 'string' || !/^[a-f0-9]{64}$/.test(h) || h !== hashes[0])) {
    throw new Error('operator trait runtime pins differ');
  }
  return hashes[0];
};
const traitOrThrow = (raw) => {
  try { return traitRuntimeHash(raw); } catch { return 'THROW'; }
};
const missingData = (files) => SIM_DATA_FILES.filter((n, i) => !files[i] || typeof files[i] !== 'object');
const rehearsalSpecsAreOfficial = (specs) => !specs.some((s) => s && typeof s === 'object' && typeof s.cs === 'string' && s.cs !== '');

const H = (c) => c.repeat(64);
const FILES = [
  [],
  SIM_DATA_FILES.map(() => ({})),
  SIM_DATA_FILES.map((n, i) => (i === 2 ? null : i === 4 ? 'x' : {})),
  SIM_DATA_FILES.map((n, i) => (i === 0 ? [1, 2] : i === 1 ? 5 : {})),
];

const RAWS = [
  {},
  { garrisons: {} },
  { garrisons: { a: { operatorTrait: { runtime: H('a') } } } },
  { garrisons: { a: { operatorTrait: { runtime: H('a') } }, b: { operatorTrait: { runtime: H('a') } } } },
  { garrisons: { a: { operatorTrait: { runtime: H('a') } }, b: { operatorTrait: { runtime: H('b') } } } },
  { garrisons: { a: { operatorTrait: { runtime: 'xyz' } } } },
  { garrisons: { a: { operatorTrait: { runtime: 5 } } } },
  { garrisons: { a: { operatorTrait: true } } },
  { garrisons: { a: {}, b: { operatorTrait: { runtime: H('c') } } } },
];

const SPECS = [[], [{}], [{ cs: '' }], [{ cs: 'abc' }], [{ cs: 'abc' }, { cs: '' }], [{ cs: 5 }], [{}, { cs: 'z' }]];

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
  files: SIM_DATA_FILES,
  missing: FILES.map(missingData),
  traits: RAWS.map(traitOrThrow),
  official: SPECS.map(rehearsalSpecsAreOfficial),
  constants: { WORKER_TIMEOUT_MS, WORKER_LOAD_TIMEOUT_MS, WORKER_URL, MAX_PENDING_TASKS },
};

const spec = { fileCases: FILES, rawCases: RAWS, specCases: SPECS };
const checks = [{ name: 'battlesimload', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
