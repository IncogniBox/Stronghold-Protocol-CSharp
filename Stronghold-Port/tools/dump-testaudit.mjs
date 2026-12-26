// tools/dump-testaudit.mjs
//
// public/js/ui/testAudit.js 的纯逻辑对拍：调度器时钟、倒序、拒绝 detail 的原因、拒绝文案与一行审计。
// 用法：node tools/dump-testaudit.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as A from '../reference/app/public/js/ui/testAudit.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/testaudit.dump.json');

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

const CLOCKS = [0, 999, 1000, 59999, 3600000, 86399000, -5, '1500', '', null, 'abc', true, 'NaN'];
const LOGS = [null, [], [1], [1, 2, 3]];
const DETAILS = [
  null, '', 'layers', 'timers', 'bond',
  'shop|{"chess":2,"item":3}', 'shop|{}', 'shop|not json', 'shop|[1,2]', 'shop',
  'round|{"hi":5}', 'round|{"hi":"7"}', 'round|{"hi":null}', 'unknown|x',
];
const REFUSALS = [
  null,
  {},
  { detail: 'layers' },
  { detail: 'shop|{"chess":1,"item":1}' },
  { detail: 'round|{"hi":9}' },
  { detail: 'nope' },
  { code: 'BAD_TARGET' },
  { code: 'NOPE', message: 'x' },
  { message: 'boom' },
  { detail: 'timers', code: 'BAD_TARGET' },
];
const LINES = [
  [{ seq: 3, playerId: 'p1', at: 125000, cmd: 'test.setGold', ok: true }, '甲'],
  [{ seq: 3, playerId: 'p1', at: 125000, cmd: 'test.setGold', ok: true }, ''],
  [{ seq: 4, at: 0, cmd: 'x', ok: false, detail: 'layers' }, null],
  [{ seq: 5, at: 0, cmd: 'x', ok: false, detail: 'round|{"hi":9}' }, ''],
  [{ seq: 6, at: 0, cmd: 'x', ok: false, code: 'BAD_TARGET' }, ''],
  [{ seq: 7, at: 0, cmd: 'x', ok: false, code: 'ZZZ' }, ''],
  [{ seq: 8, at: 0, cmd: 'x' }, ''],
  [{ seq: 9, at: 3661000, cmd: 'test.win', ok: true, playerId: 'p2' }, '乙'],
  [null, '丙'],
];

const outs = {
  clock: CLOCKS.map((ms) => A.matchClock(ms)),
  newest: LOGS.map((l) => A.newestFirst(l)),
  detail: DETAILS.map((d) => A.explainTestDetail(d)),
  refusal: REFUSALS.map((e) => A.testRefusalText(e)),
  line: LINES.map(([e, name]) => A.formatAuditLine(e, name)),
};

const checks = [{
  name: 'testaudit',
  out: canon(outs),
  spec: { clocks: CLOCKS, logs: LOGS, details: DETAILS, refusals: REFUSALS, lines: LINES },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
