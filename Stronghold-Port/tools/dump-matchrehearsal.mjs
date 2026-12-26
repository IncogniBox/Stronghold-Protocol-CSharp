// tools/dump-matchrehearsal.mjs
//
// server/match/match/rehearsal.js 的委托排练对拍（第 625 批）：
// delegateRehearsal / _onRehearsalResult / 超时接管 / 换宿主 / 取消。
// 用法：node tools/dump-matchrehearsal.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchrehearsal.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { MatchRehearsal } = await import('../reference/app/server/match/match/rehearsal.js');
const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const stages = read('stages.json');
const stageId = Object.keys(stages).sort()[0];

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

const inputs = [0, 1, 2].map((i) => ({
  v: 1, kind: 'normal', seed: 42 + i, stageId, timeLimit: 45,
  players: [], spawns: [], routes: [], flags: {}, enemyOverrides: {}, content: 'generic',
}));
const chosen = [{ kind: 'chess', id: 'chess_char_1_01_a', uid: 1, items: [] }];
const mkPlan = (i) => new Map([[1, ['10,4', '10,8', '12,8'][i]]]);
const plans = [mkPlan(0), mkPlan(1), mkPlan(2)];
const newPlans = () => [mkPlan(0), mkPlan(1), mkPlan(2)];

const botPs = { playerId: 'bot1', seat: 0, isBot: true, left: false, connected: true };
const hostPs = { playerId: 'host1', seat: 1, isBot: false, left: false, connected: true };
const otherPs = { playerId: 'other', seat: 2, isBot: false, left: false, connected: true };

const mk = (over = {}) => {
  const sent = [];
  const timers = [];
  const logs = [];
  const m = {
    botRehearsalDelegate: true, disposed: false, ended: false, requireCs: false,
    hostId: 'host1', battlePrefix: 'M1', round: 7, battleContent: 'generic', rules: null,
    // 0.4 的 delegateRehearsal 读 `this.data.config?.version?.id`（官方数据 ⇒ 没有版本号）
    data: { config: null },
    botRehearsalDelegateMs: 3000, wave: { timeLimit: 45 },
    players: new Map([['bot1', botPs], ['host1', hostPs], ['other', otherPs]]),
    rehearsalStats: { delegated: 0, answered: 0, takeovers: 0 },
    _rehearsalTasks: new Map(), _rehearsalSeq: 0,
    newBattle() { throw new Error('not run in this dump'); },
    later(ms, fn) { const h = { ms, fn, cancelled: false }; timers.push(h); return h; },
    cancel(h) { if (h) h.cancelled = true; },
    scaled(ms) { return ms; },
    sendTo(pid, payload) { sent.push({ pid, payload }); return true; },
    log: { info: (s) => logs.push(s) },
    ...over,
  };
  const inst = new MatchRehearsal();
  Object.assign(inst, m);
  return { inst, m, sent, timers, logs };
};

const jobState = (job) => ({
  pending: !!job.pending, done: !!job.done,
  best: job.plans.indexOf(job.best),
  inputs: job.inputs ? job.inputs.length : 0,
  plans: job.plans ? job.plans.length : 0,
  cap: job.cap,
});
const taskState = (m) => [...m._rehearsalTasks.values()].map((t) => ({
  id: t.id, executor: t.executor, ...jobState(t.job), timer: !!t.timer && !t.timer.cancelled,
}));
const statsState = (m) => ({ ...m.rehearsalStats });
const frameState = (sent) => sent.map((s) => ({
  pid: s.pid, t: s.payload.t, taskId: s.payload.taskId, playerId: s.payload.playerId,
  cap: s.payload.cap, specs: s.payload.specs ? s.payload.specs.length : null,
}));

// ---- gates：委托关闭 / dispose / 结束 / 插件房 / 候选不足 / 非 AI / 没有可用宿主 -----------------
{
  const variants = {
    off: { botRehearsalDelegate: false },
    disposed: { disposed: true },
    ended: { ended: true },
    cs: { requireCs: true },
    noHost: { hostId: null },
    botHost: { hostId: 'bot1' },
    hostLeft: { players: new Map([['bot1', botPs], ['host1', { ...hostPs, left: true }], ['other', otherPs]]) },
    hostOffline: { players: new Map([['bot1', botPs], ['host1', { ...hostPs, connected: false }], ['other', otherPs]]) },
    sendFail: { sendTo: () => false },
  };
  const out = {};
  for (const [name, over] of Object.entries(variants)) {
    const { inst, m, sent } = mk(over);
    const job = inst.delegateRehearsal({ ps: botPs, chosen, plans: newPlans(), inputs });
    out[name] = { job: !!job, tasks: m._rehearsalTasks.size, sent: sent.length, delegated: m.rehearsalStats.delegated };
  }
  {
    const { inst, m } = mk();
    out.inputsOne = !!inst.delegateRehearsal({ ps: botPs, chosen, plans: newPlans(), inputs: inputs.slice(0, 1) });
    out.notBot = !!inst.delegateRehearsal({ ps: hostPs, chosen, plans: newPlans(), inputs });
    out.tasks = m._rehearsalTasks.size;
  }
  put('gates', out);
  probes.push({ name: 'gates' });
}

// ---- success：登记任务、发帧、计时 --------------------------------------------------------------
{
  const { inst, m, sent, timers } = mk();
  const job = inst.delegateRehearsal({ ps: botPs, chosen, plans: newPlans(), inputs });
  put('success', {
    job: jobState(job), tasks: taskState(m), stats: statsState(m),
    frames: frameState(sent), timers: timers.map((t) => ({ ms: t.ms, cancelled: t.cancelled })),
    seq: inst._rehearsalSeq,
  });
  probes.push({ name: 'success' });
}

// ---- accept：宿主给出合法序号 ----------------------------------------------------------------
{
  const { inst, m, sent } = mk();
  const job = inst.delegateRehearsal({ ps: botPs, chosen, plans: newPlans(), inputs });
  let settled = 0;
  job.onSettled = () => settled++;
  const taskId = [...m._rehearsalTasks.keys()][0];
  inst._onRehearsalResult(hostPs, { taskId, choice: 1 });
  put('accept', {
    job: jobState(job), tasks: taskState(m), stats: statsState(m), settled,
    frames: sent.map((s) => s.payload.t),
  });
  probes.push({ name: 'accept' });
}

// ---- 无效回答：越界 / 非整数 / 宿主自报跑不了 → 服务端接管 --------------------------------------
{
  const out = {};
  const cases = {
    outOfRange: { taskId: null, choice: 5 },
    negative: { taskId: null, choice: -1 },
    fraction: { taskId: null, choice: 1.5 },
    error: { taskId: null, error: 'cannot run' },
    wrongExecutor: { taskId: null, choice: 1, byOther: true },
    unknown: { taskId: 'nope', choice: 1 },
  };
  for (const [name, c] of Object.entries(cases)) {
    const { inst, m, sent } = mk();
    const job = inst.delegateRehearsal({ ps: botPs, chosen, plans: newPlans(), inputs });
    let settled = 0;
    job.onSettled = () => settled++;
    const realId = [...m._rehearsalTasks.keys()][0];
    const msg = { taskId: c.taskId === null ? realId : c.taskId };
    if (c.choice !== undefined) msg.choice = c.choice;
    if (c.error !== undefined) msg.error = c.error;
    inst._onRehearsalResult(c.byOther ? otherPs : hostPs, msg);
    out[name] = {
      job: jobState(job), tasks: taskState(m), stats: statsState(m), settled,
      frames: sent.map((s) => s.payload.t),
    };
  }
  put('invalid', out);
  probes.push({ name: 'invalid' });
}

// ---- 超时：计时器到点 → 服务端接管 ------------------------------------------------------------
{
  const { inst, m, sent, timers } = mk();
  const job = inst.delegateRehearsal({ ps: botPs, chosen, plans: newPlans(), inputs });
  let settled = 0;
  job.onSettled = () => settled++;
  timers[0].fn();
  put('timeout', { job: jobState(job), tasks: taskState(m), stats: statsState(m), settled,
    frames: sent.map((s) => s.payload.t) });
  probes.push({ name: 'timeout' });
}

// ---- 换宿主 / 取消 ---------------------------------------------------------------------------
{
  const { inst, m } = mk();
  inst.delegateRehearsal({ ps: botPs, chosen, plans: newPlans(), inputs });
  inst.setHost('host1');
  const same = { tasks: taskState(m), stats: statsState(m) };
  inst.setHost('other');
  const changed = { tasks: taskState(m), stats: statsState(m), hostId: inst.hostId };
  put('hostChanged', { same, changed });
  probes.push({ name: 'hostChanged' });
  {
    const x = mk();
    x.inst.delegateRehearsal({ ps: botPs, chosen, plans: newPlans(), inputs });
    x.inst._cancelRehearsal();
    const live = { tasks: taskState(x.m), frames: x.sent.map((s) => s.payload.t) };
    const y = mk({ disposed: true });
    y.inst._rehearsalTasks.set('t', { id: 't', job: { takeOver() {}, onSettled: null }, executor: 'host1', timer: null });
    y.inst._cancelRehearsal();
    const dead = { tasks: y.m._rehearsalTasks.size, frames: y.sent.map((s) => s.payload.t) };
    put('cancel', { live, dead });
    probes.push({ name: 'cancel' });
  }
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchrehearsal: ' + items.length + ' items -> ' + OUT);
