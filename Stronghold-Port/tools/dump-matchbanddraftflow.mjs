// tools/dump-matchbanddraftflow.mjs
//
// server/match/match/phases.js 的信息确认 / 策略起草**编排**对拍（第 600 批）：
// enterInfoCheck / maybeEndInfo / enterBandDraft / startDraftTurn / scheduleBandBot / finishBandDraft。
// 用法：node tools/dump-matchbanddraftflow.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbanddraftflow.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const P = await import('../reference/app/server/match/match/phases.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
const { createRng, deriveSeed } = await import('../reference/app/server/sim/rng.js');
const { botPickBand } = await import('../reference/app/server/match/bot.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const DATA = {
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'),
};
const gd = new GameData(DATA, 'mode_multi_hard');
const gdRecon = new GameData(DATA, 'mode_recon_abyss');
const bandIds = gd.bandIds();
const defaultBand = gd.bandDraft.timeoutBandId;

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

let log = [];
let timers = [];

const mkPs = (id, over = {}) => ({
  playerId: id, alive: true, left: false, isBot: false, botControlled: false,
  infoReady: false, bandId: null, lp: 0, ...over,
});

const mkHost = (opts = {}) => {
  log = [];
  timers = [];
  const order = opts.order ?? [];
  const m = Object.assign(Object.create(P.MatchPhases.prototype), {
    gd: opts.gd ?? gd, phase: opts.phase ?? null, order,
    isSolo: !!opts.isSolo, soloUntimed: !!opts.soloUntimed,
    aiPicksLast: !!opts.aiPicksLast, test: false, timerScale: 1,
    setupVote: !!opts.setupVote, deadline: 0, draft: opts.draft ?? null,
    _infoAdvanceTimer: null, _turnTimer: null, _turnToken: 0,
    _rerollStartAt: new Map(),
    players: { get(pid) { return order.find((p) => p.playerId === pid) ?? null; } },
    alivePlayers() { return order.filter((p) => p.alive); },
    rngBots() { return 0.37; },
    rngDraft: createRng(deriveSeed(4242, 'draft')),
    sched: { now() { return 1000; } },
    scaled(ms) { return ms; },
    setDeadline(seconds, fn) { log.push(['deadline', seconds]); },
    cancel(h) { if (h != null) log.push(['cancel', h]); },
    later(ms, fn) { const id = 't' + (timers.length + 1); timers.push({ id, ms, fn }); return id; },
    markPublic() { log.push(['markPublic']); },
    markPrivate(ps) { log.push(['private', ps.playerId]); },
    flush(all) { log.push(['flush', !!all]); },
    enterPreRecon() { log.push(['enterPreRecon']); },
    enterBattleCheck() { log.push(['enterBattleCheck']); },
    botFor() { return { pickBand: (mm, pp) => botPickBand(mm, pp) }; },
  });
  return { m, log, timers };
};

const fire = (timers, id) => {
  const t = timers.find((x) => x.id === id);
  if (t) t.fn();
};

const draftState = (m) => {
  const d = m.draft;
  if (!d) return null;
  return {
    order: [...d.order], idx: d.idx, picks: { ...d.picks }, skipsLeft: { ...d.skipsLeft },
    untimed: d.untimed, turnDeadline: d.turnDeadline,
    focus: d.focus instanceof Map ? Object.fromEntries(d.focus) : d.focus,
  };
};

const state = (m) => ({
  log: log.map((x) => x),
  timers: timers.map((t) => [t.id, t.ms]),
  phase: m.phase, deadline: m.deadline, setupVote: !!m.setupVote,
  draft: draftState(m),
  ps: (m.order ?? []).map((p) => ({ id: p.playerId, bandId: p.bandId, lp: p.lp, ready: !!p.infoReady })),
});

// ---- info：AI 席位自动确认，真人未齐则不推进 ---------------------------------------------------------------
{
  const { m } = mkHost({ order: [mkPs('p0'), mkPs('p1', { isBot: true, botControlled: true })] });
  m.enterInfoCheck();
  put('info', state(m));
  probes.push({ name: 'info' });
}

// ---- infoAllBots：全员 AI ⇒ 排一次推进，触发后进起草 ---------------------------------------------------------
{
  const { m, timers } = mkHost({
    order: [mkPs('p0', { isBot: true, botControlled: true }), mkPs('p1', { isBot: true, botControlled: true })],
  });
  m.enterInfoCheck();
  const before = state(m);
  fire(timers, m._infoAdvanceTimer);
  put('infoAllBots', { before, after: state(m) });
  probes.push({ name: 'infoAllBots' });
}

// ---- bandDraft：洗牌 + AI 最后分组，建状态并开第一轮 ----------------------------------------------------------
{
  const { m } = mkHost({
    order: [mkPs('p0'), mkPs('p1', { isBot: true, botControlled: true }), mkPs('p2')],
    phase: 'INFO_CHECK', aiPicksLast: true,
  });
  m.enterBandDraft();
  put('bandDraft', state(m));
  probes.push({ name: 'bandDraft' });
}

// ---- draftTimeout：本轮超时按高亮落子 -----------------------------------------------------------------------
{
  const { m, timers } = mkHost({ order: [mkPs('p0'), mkPs('p1')] });
  m.phase = 'BAND_DRAFT';
  m.draft = {
    order: ['p0', 'p1'], idx: 0, picks: {}, skipsLeft: { p0: 1, p1: 1 }, untimed: false,
    turnDeadline: 0, focus: new Map([['p0', bandIds[2]]]),
  };
  m.startDraftTurn();
  const before = state(m);
  fire(timers, m._turnTimer);
  put('draftTimeout', { before, after: state(m) });
  probes.push({ name: 'draftTimeout' });
}

// ---- botTurn：AI 席位立刻挑（队友已选时重抽再退到第一条没人拿的） --------------------------------------------
{
  const { m, timers } = mkHost({
    order: [mkPs('p0'), mkPs('p1', { isBot: true, botControlled: true })],
  });
  m.phase = 'BAND_DRAFT';
  m.draft = {
    order: ['p1', 'p0'], idx: 0, picks: { p0: defaultBand }, skipsLeft: { p0: 1, p1: 1 }, untimed: false,
    turnDeadline: 0, focus: new Map(),
  };
  m.startDraftTurn();
  // 顺序：先装本轮计时（t1），再排 AI 立刻挑（t2）；这里只触发 AI 那一条
  const botTimer = timers[timers.length - 1];
  botTimer.fn();
  put('botTurn', state(m));
  probes.push({ name: 'botTurn' });
}

// ---- finish：没挑的按座位顺序补默认（去重），然后进战斗确认 -------------------------------------------------
{
  const { m } = mkHost({ order: [mkPs('p0'), mkPs('p1'), mkPs('p2')] });
  m.phase = 'BAND_DRAFT';
  m.draft = {
    order: ['p0', 'p1', 'p2'], idx: 1, picks: { p0: bandIds[0] },
    skipsLeft: { p0: 1, p1: 1, p2: 1 }, untimed: false, turnDeadline: 0, focus: new Map(),
  };
  m.finishBandDraft(false);
  put('finish', state(m));
  probes.push({ name: 'finish' });
}

// ---- finishRecon：重构对局收尾进预重构 ---------------------------------------------------------------------
{
  const { m } = mkHost({ order: [mkPs('p0')], gd: gdRecon });
  m.phase = 'BAND_DRAFT';
  m.draft = {
    order: ['p0'], idx: 1, picks: {}, skipsLeft: { p0: 0 }, untimed: false, turnDeadline: 0, focus: new Map(),
  };
  m.finishBandDraft(false);
  put('finishRecon', state(m));
  probes.push({ name: 'finishRecon' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbanddraftflow: ' + items.length + ' items -> ' + OUT);
