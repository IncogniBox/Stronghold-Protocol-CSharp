// tools/dump-matchbotrehearsal.mjs
//
// server/match/bot.js 的布阵排练对拍（第 622 批）：distinctPlans / candidateOpts / createRehearsal / rehearse。
// 候选布阵真的跑一遍战斗（sim 本身已有 battlerun 基线）；_normalOpts / newBattle 由 dump 的宿主面提供。
// 用法：node tools/dump-matchbotrehearsal.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotrehearsal.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const B = await import('../reference/app/server/match/bot.js');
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

const ds = new S.DataSource(data, null);
const stageId = Object.keys(data.stages).sort()[0];

const SRC = readFileSync(resolve(ROOT, 'reference/app/server/match/bot.js'), 'utf8');
const grabFn = (name) => {
  const m = SRC.match(new RegExp('^function ' + name + '\\([^\\n]*\\n?[\\s\\S]*?\\n}', 'm'));
  if (!m) throw new Error('bot.js: function ' + name + ' not found');
  return m[0];
};
const grabConst = (name) => {
  const m = SRC.match(new RegExp('^const ' + name + ' = [^\\n]*;', 'm'));
  if (!m) throw new Error('bot.js: const ' + name + ' not found');
  return m[0];
};
const V = new Function(grabConst('planDir') + '\n' + grabFn('distinctPlans')
  + '\nreturn { distinctPlans };')();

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
const probes = [];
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

// ---- distinctPlans：同 uid / 同格 / 同朝向的一份只留一次 ------------------------------------
{
  const p1 = mkPlan([[1, '10,4'], [2, '11,4']]);
  const p1b = mkPlan([[2, '11,4'], [1, '10,4']]);
  const p2 = mkPlan([[1, '10,4'], [2, '11,4']], { 2: 'LEFT' });
  const p3 = mkPlan([[1, '12,8']]);
  const out = V.distinctPlans([p1, p1b, p2, p3]);
  put('distinct', out.map(planState));
  probes.push({ name: 'distinct' });
}

// ---- createRehearsal：三份不同的布阵各跑一次，藏到路线外的漏怪 ------------------------------
{
  const plans = [
    mkPlan([[1, '10,4']]),
    mkPlan([[1, '12,8']]),
    mkPlan([[1, '10,8']]),
  ];
  const job = B.createRehearsal(m, ps, chosen, plans);
  const before = { inputs: job.inputs.length, plans: job.plans.length, cap: job.cap, done: job.done };
  job.run();
  put('rehearsal', {
    before,
    inputs: job.inputs.map((o) => o.players.map((pl) => pl.units)),
    done: job.done,
    best: planState(job.best),
  });
  probes.push({ name: 'rehearsal' });
}

// ---- rehearse：同步形态给出同一份最好布阵 -----------------------------------------------------
{
  const plans = [
    mkPlan([[1, '10,4']]),
    mkPlan([[1, '12,8']]),
    mkPlan([[1, '10,8']]),
  ];
  put('rehearse', planState(B.rehearse(m, ps, chosen, plans)));
  probes.push({ name: 'rehearse' });
}

// ---- 门槛：没有波次 / 少于两份不同布阵 / 关闭演练 → null；rehearse 回默认 ---------------------
{
  const plans = [mkPlan([[1, '10,4']]), mkPlan([[1, '12,8']])];
  const noWave = B.createRehearsal({ ...m, wave: null }, ps, chosen, plans);
  const onePlan = B.createRehearsal(m, ps, chosen, [plans[0]]);
  const off = B.createRehearsal({ ...m, botRehearsal: 0 }, ps, chosen, plans);
  const fb = B.rehearse({ ...m, botRehearsal: 0 }, ps, chosen, plans);
  put('gates', {
    noWave: !!noWave, onePlan: !!onePlan, off: !!off,
    fallback: planState(fb),
  });
  probes.push({ name: 'gates' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbotrehearsal: ' + items.length + ' items -> ' + OUT);
