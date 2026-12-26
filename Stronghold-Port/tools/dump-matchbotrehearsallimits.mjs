// tools/dump-matchbotrehearsallimits.mjs
//
// 上游 0.4 `server/match/bot.js` §37.37 adaptive 演练预算对拍：`createRehearsalJob(..., limits)` 的
// stage / tickBudget 停止、zeroComplete 与 stats（totalTicks / completed / considered / stopReason / choice）。
// 私有函数用源文件副本追加导出（同一目录，相对导入不变）。数据仍用 reference/app/data。
// 用法：node tools/dump-matchbotrehearsallimits.mjs
import { readFileSync, writeFileSync, mkdirSync, unlinkSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotrehearsallimits.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const U = (p) => pathToFileURL(resolve(UP, p)).href;

const PROBE = resolve(UP, 'server/match/__probe_botlimits.mjs');
writeFileSync(PROBE, readFileSync(resolve(UP, 'server/match/bot.js'), 'utf8'));
process.on('exit', () => { try { unlinkSync(PROBE); } catch { /* ignore */ } });
const B = await import(pathToFileURL(PROBE).href);

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const data = {
  chess: read('chess.json'), enemies: read('enemies.json'), tokens: read('tokens.json'),
  stages: read('stages.json'), waves: read('waves.json'), backups: read('backups.json'),
  effects: read('effects.json'), choices: read('choices.json'), items: read('items.json'),
  bonds: read('bonds.json'), garrisons: read('garrisons.json'), bands: read('bands.json'),
};
const { DataSource } = await import(U('server/sim/simdata.js'));
const { Battle } = await import(U('server/sim/Battle.js'));
const ds = new DataSource(data, null);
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
  if (v instanceof Map) return canon(Object.fromEntries(v));
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const items = [];
const put = (name, value) => items.push({ name, want: canon(value) });

const spawns = [
  { time: 3, key: 'enemy_1000_gopro_2', route: 0, row: 10, col: 16 },
  { time: 8, key: 'enemy_1000_gopro_2', route: 0, row: 9, col: 16 },
  { time: 14, key: 'enemy_1000_gopro_2', route: 0, row: 11, col: 16 },
];
const routes = [{ id: 0, legs: [{ r: 10, c: 16 }, { r: 10, c: 2 }] }];
const baseOpts = {
  data: ds, seed: 42, kind: 'normal', stageId, timeLimit: 45,
  spawns, routes, flags: {}, enemyOverrides: {}, content: 'generic',
};
const ps = { playerId: 'p0' };
const piece = (uid, id) => ({ kind: 'chess', id, uid, items: [], dir: 'RIGHT' });
const chosen = [piece(1, 'chess_char_1_01_a')];
const m = {
  wave: { templateId: 'w_test', timeLimit: 45, routes },
  botRehearsal: 3,
  _normalOpts(p, { preview, board }) {
    const units = [];
    for (const [key, q] of board) {
      const [row, col] = key.split(',').map(Number);
      units.push({ chessId: q.id, uid: String(q.uid), row, col, dir: q.dir || 'RIGHT' });
    }
    return { ...baseOpts, players: [{ playerId: p.playerId, dp: 99, units }], preview: !!preview };
  },
  newBattle(opts) {
    return new Battle(opts);
  },
};

const mkPlan = (entries, dirs = {}) => {
  const plan = new B.LayoutPlan(entries);
  for (const [uid, dir] of Object.entries(dirs)) plan.dirs.set(Number(uid), dir);
  return plan;
};
const planState = (plan) => (plan ? Object.fromEntries(plan.entries()) : null);

const plans = [mkPlan([[1, '10,4']]), mkPlan([[1, '12,8']]), mkPlan([[1, '10,8']])];
// `candidateOpts`：把候选布阵映成一份预览输入（与 bot.js 的私有函数同一实现）
const candidateOpts = (plan) => {
  const board = new Map();
  for (const [uid, key] of plan) {
    const p = chosen.find((q) => q.uid === uid);
    if (!p) continue;
    board.set(key, { ...p, dir: plan.dirs.get(uid) || 'RIGHT' });
  }
  return { ...m._normalOpts(ps, { preview: true, board }), fieldId: 'r:' + ps.playerId };
};
const inputs = plans.map(candidateOpts);

const cases = [
  ['budget', { stage: 0, tickBudget: 100 }],
  ['stage', { stage: 2, tickBudget: 0 }],
  ['combo', { stage: 1, tickBudget: 60 }],
  ['early', { stage: 3, tickBudget: 20 }],
];
for (const [name, limits] of cases) {
  const job = B.createRehearsalJob(m, ps, chosen, plans, inputs, null, null, limits);
  job.run();
  put('limits.' + name, {
    cap: job.cap, done: job.done, stats: job.stats, best: planState(job.best),
  });
}

writeFileSync(OUT, JSON.stringify({ items, probes: [] }, null, 1));
console.log('matchbotrehearsallimits: ' + items.length + ' items -> ' + OUT);
