// tools/dump-serverdatastore.mjs
//
// server/data.js 的**进程级单例**判据对拍：getData 只装一次（后到的选项忽略）/ resetData 重新装载并丢掉官方上限 /
// setData 直接替换且**不** remember 官方上限 / 非对象入参的报错文案。
// 真正的装载走临时目录（每个用例之间 reset，避免共享单例互相污染）；工坊层用 `workshopDir: null` 关掉。
// 用法：node tools/dump-serverdatastore.mjs
import { writeFileSync, mkdirSync, rmSync } from 'node:fs';
import { resolve, join } from 'node:path';
import { tmpdir } from 'node:os';
import { getData, resetData, setData } from '../reference/app/server/data.js';
import { officialBoundsReady, officialBbMax } from '../reference/app/shared/plugins/officialBounds.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'serverdatastore.dump.json');
const REAL = join(tmpdir(), 'sp-datastore-fixture');

const A_DATA = { chess: { u1: { bb: [{ key: 'atk', value: 42 }] } }, config: { modes: {} } };
const B_DATA = { chess: { u2: { bb: [{ key: 'atk', value: 7 }] } } };
const S7_DATA = { chess: { u3: { bb: [{ key: 'atk', value: 77 }] } } };

rmSync(REAL, { recursive: true, force: true });
for (const [dir, data] of [['a', A_DATA], ['b', B_DATA]]) {
  mkdirSync(join(REAL, dir), { recursive: true });
  for (const [k, v] of Object.entries(data)) writeFileSync(join(REAL, dir, k + '.json'), JSON.stringify(v));
}

const log = { warn: () => {}, error: () => {}, info: () => {} };
const load = (which) => getData({ dir: join(REAL, which), log, workshopDir: null });
const keysOf = (d) => Object.keys(d).sort();
const rec = (name, extra) => ({ name, ready: officialBoundsReady(), atk: officialBbMax('atk'), ...extra });

const cases = [];

resetData();
{
  const d1 = load('a');
  const d2 = load('b');
  cases.push(rec('get-once', { reused: d1 === d2, keys: keysOf(d2), data: d2 }));
}

resetData();
{
  const d = load('b');
  cases.push(rec('after-reset', { keys: keysOf(d), data: d }));
}

load('a');
resetData();
cases.push(rec('reset-clears-bounds', {}));

resetData();
{
  const input = { config: { modes: {} }, chess: { z: {} } };
  const s = setData(input);
  cases.push(rec('setdata-ok', { sameInput: s === input, again: getData() === s, keys: keysOf(s), data: s }));
}

resetData();
{
  load('a');
  setData({});
  const d = getData();
  cases.push(rec('setdata-keeps-bounds', { keys: keysOf(d), data: d }));
}

resetData();
{
  const s = setData(S7_DATA);
  const g = load('a');
  cases.push(rec('setdata-then-get', { same: g === s, keys: keysOf(g), data: g }));
}

resetData();
const errors = [];
for (const bad of [[], null, 'x', 7]) {
  try { setData(bad); errors.push(null); }
  catch (e) { errors.push(e.message ?? String(e)); }
}
cases.push(rec('setdata-errors', { errors }));
resetData();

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
    name: 'serverdatastore',
    spec: { fixtures: { a: A_DATA, b: B_DATA, s7: S7_DATA }, bad: [[], null, 'x', 7] },
    out: canon({ cases }),
  }],
}, null, 1));
console.log('wrote', OUT);
