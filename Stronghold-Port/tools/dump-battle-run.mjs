// tools/dump-battle-run.mjs
//
// 端到端确定性基线：用真实数据 + 固定 seed 跑完一整场普通关卡（1 名干员 × 关卡波次），
// 记录 resultDigest（JSON 字节 + FNV 哈希）与关键计数。C# 侧复算同一 spec 必须逐字节一致。
// 用法：node tools/dump-battle-run.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/battlerun.dump.json');
const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const data = {
  chess: read('chess.json'), enemies: read('enemies.json'), tokens: read('tokens.json'),
  stages: read('stages.json'), waves: read('waves.json'), backups: read('backups.json'),
  effects: read('effects.json'), choices: read('choices.json'), items: read('items.json'),
  bonds: read('bonds.json'), garrisons: read('garrisons.json'), bands: read('bands.json'),
};

const origError = console.error;
console.error = () => {};
const S = await import('../reference/app/server/sim/simdata.js');
const SP = await import('../reference/app/server/sim/spec.js');
const { Battle } = await import('../reference/app/server/sim/Battle.js');
console.error = origError;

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

const ds = new S.DataSource(data, null);
const stageId = Object.keys(data.stages).sort()[0];

const spec = {
  v: 1, kind: 'normal', seed: 42, stageId, timeLimit: 45,
  players: [{
    playerId: 'p1', dp: 99,
    units: [{ chessId: 'chess_char_1_01_a', uid: 'u1', row: 10, col: 4, dir: 'RIGHT' }],
  }],
  spawns: [
    { time: 3, key: 'enemy_1000_gopro_2', route: 0, row: 10, col: 16 },
    { time: 8, key: 'enemy_1000_gopro_2', route: 0, row: 9, col: 16 },
    { time: 14, key: 'enemy_1000_gopro_2', route: 0, row: 11, col: 16 },
  ],
  routes: [{ id: 0, legs: [{ r: 10, c: 16 }, { r: 10, c: 2 }] }],
  flags: {}, enemyOverrides: {}, content: 'generic',
};

const b = SP.createBattleFromSpec(structuredClone(spec), ds);
b.start();
b.runToEnd();
const res = b.result();
add('run.normal', {
  finished: b.finished, reason: b.reason, time: b.time, tickCount: b.tickCount,
  killed: b.killed, total: b.total, errors: b.errorCount,
  digest: SP.resultDigest(res),
  compact: SP.compactResult(res),
}, { spec });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
// Unity 侧冒烟直接读这份 plain JSON（dump 本体是 canon 字符串，不好解析）
const runOut = JSON.parse(JSON.stringify({
  finished: b.finished, reason: b.reason, time: b.time, tickCount: b.tickCount,
  killed: b.killed, total: b.total, errors: b.errorCount,
  digest: SP.resultDigest(res),
}));
writeFileSync(resolve(ROOT, 'reference/parity/battlerun.expected.json'), JSON.stringify(runOut, null, 2), 'utf8');
console.log('wrote', OUT, 'checks', checks.length, 'digest', checks[0].out.slice(0, 120));
