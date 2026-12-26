// tools/dump-battle-waves.mjs
//
// 端到端确定性基线（波次版）：真实数据 + 真实波次模板（waves.json 的 routes/spawns 经 spawnsFromTemplate 展开）
// 跑完整场，记录 resultDigest。与 dump-battle-run.mjs 的区别：路线/敌人/波次全部来自数据，
// 覆盖多路线寻路、count/interval 展开与多种敌人，而不是手写的 3 只怪。
// 用法：node tools/dump-battle-waves.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/battlewaves.dump.json');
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
const stageId = 'act1autochess_escaped_multi';
const waveId = 'act1autochess_01';
const tpl = data.waves[waveId];
const built = S.spawnsFromTemplate(tpl);

const spec = {
  v: 1, kind: 'normal', seed: 7, stageId, timeLimit: tpl.maxPlayTime ?? 45,
  players: [{
    playerId: 'p1', dp: 99,
    units: [{ chessId: 'chess_char_1_01_a', uid: 'u1', row: 9, col: 6, dir: 'RIGHT' }],
  }],
  spawns: built.spawns,
  routes: built.routes,
  flags: {}, enemyOverrides: {}, content: 'generic',
};

const b = SP.createBattleFromSpec(structuredClone(spec), ds);
b.start();
b.runToEnd();
const res = b.result();
add('run.waves', {
  finished: b.finished, reason: b.reason, time: b.time, tickCount: b.tickCount,
  killed: b.killed, total: b.total, errors: b.errorCount,
  digest: SP.resultDigest(res),
  compact: SP.compactResult(res),
}, { spec });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
const runOut = JSON.parse(JSON.stringify({
  finished: b.finished, reason: b.reason, time: b.time, tickCount: b.tickCount,
  killed: b.killed, total: b.total, errors: b.errorCount,
  digest: SP.resultDigest(res),
}));
writeFileSync(resolve(ROOT, 'reference/parity/battlewaves.expected.json'), JSON.stringify(runOut, null, 2), 'utf8');
console.log('wrote', OUT, 'checks', checks.length, 'digest', checks[0].out.slice(0, 120));
