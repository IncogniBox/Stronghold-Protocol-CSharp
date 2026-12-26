// rehearsal.js 的对拍：tick 上限 / 漏怪计数 / 评分 / 一次排练。
// 用法：node tools/dump-rehearsal.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/rehearsal.dump.json');
const dir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dir, f), 'utf8'));
const data = {
  chess: read('chess.json'), enemies: read('enemies.json'), tokens: read('tokens.json'),
  stages: read('stages.json'), waves: read('waves.json'), backups: read('backups.json'),
  effects: read('effects.json'), bonds: read('bonds.json'), items: read('items.json'),
  garrisons: read('garrisons.json'), bands: read('bands.json'),
};

const origError = console.error;
console.error = () => {};
const { Battle } = await import('../reference/app/server/sim/Battle.js');
const REH = await import('../reference/app/server/sim/rehearsal.js');
console.error = origError;
const ds = new S.DataSource(data, null);
const stageId = Object.keys(data.stages).sort()[0];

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
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

const mkBattle = () => {
  const b = new Battle({
    data: ds, stageId, kind: 'normal', seed: 0, timeLimit: 0, autoFinish: false, content: 'kits',
    players: [{ playerId: 'p1', dp: 99 }],
  });
  b.start();
  return b;
};

add('rehearsal.cap', [null, 0, 30, 60, -5].map((t) => REH.rehearsalCap(t)), {});

// 评分：无漏怪、无击杀
{
  const b1 = mkBattle();
  const score = new REH.RehearsalScore('p1');
  const first = score.note(b1, 0);
  const second = score.note(b1, 1);
  const alive = score.alive(b1);
  add('rehearsal.score', {
    first, second, alive,
    state: { index: score.index, leaks: score.leaks, score: score.score },
    leaks: REH.rehearsalLeaks(b1, 'p1'),
  }, {});
}

// 一次排练：两个候选，cap 3
{
  const bats = [];
  const run = new REH.RehearsalRun([
    () => { const b = mkBattle(); bats.push(b); return b; },
    () => { const b = mkBattle(); bats.push(b); return b; },
  ], 'p1', 3);
  const done = run.run(null);
  add('rehearsal.run', {
    done,
    index: run.score.index,
    spent: run.spent,
    ticks: bats.map((b) => b.time),
    finished: bats.map((b) => b.finished),
    candidates: run.candidates.map((c) => c === null),
  }, {});
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
