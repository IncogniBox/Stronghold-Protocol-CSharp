// tools/dump-matchprerecon.mjs
//
// server/match/match/phases.js 的预重构阶段对拍（第 597 批）：
// enterPreRecon / reconDeadline / maybeEndPreRecon / enterReconSummary / reconContinue /
// maybeFinishReconSummary / finishPreRecon / fillReconChoices / reconChoice。
// 用法：node tools/dump-matchprerecon.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchprerecon.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const P = await import('../reference/app/server/match/match/phases.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
}, 'mode_recon_x');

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
const items = [];
const probes = [];
const put = (name, value) => items.push({ name, want: canon(value) });

const mkPs = (id, over = {}) => ({
  playerId: id, alive: true, left: false, isBot: false, autoplay: false,
  get botControlled() { return this.isBot || this.left || this.autoplay; },
  ...over,
});

const mkHost = (opts = {}) => {
  const log = [];
  const timers = [];
  const m = Object.assign(Object.create(P.MatchPhases.prototype || {}), {
    gd, seed: 4242, soloUntimed: !!opts.soloUntimed,
    phase: opts.phase ?? 'BAND_DRAFT',
    order: opts.order ?? [],
    reconChoices: opts.choices === undefined ? null : opts.choices,
    reconSummary: !!opts.summary,
    reconContinues: new Set(opts.continues ?? []),
    _reconAdvanceTimer: null,
    setDeadline(seconds, fn) { log.push(['deadline', seconds]); },
    later(ms, fn) { const id = 't' + (timers.length + 1); timers.push({ id, ms, fn }); return id; },
    markPublic() { log.push(['markPublic']); },
    flush(full) { log.push(['flush', !!full]); },
    applyReconSelfBans() { log.push(['applyBans']); },
    enterBattleCheck() { log.push(['enterBattleCheck']); },
  });
  return { m, log, timers };
};

const choicesJson = (c) => c == null ? null : Object.fromEntries(
  Object.entries(c).map(([k, v]) => [k, v && typeof v === 'object' ? { ...v } : v]));

const state = (m, log, timers) => ({
  log, timers: timers.map((t) => [t.id, t.ms]), phase: m.phase,
  choices: choicesJson(m.reconChoices), summary: m.reconSummary,
  continues: [...m.reconContinues].sort(), adv: m._reconAdvanceTimer ?? null,
});

// ---- enterPreRecon（机器人先记空选择；真人没交 ⇒ 不排进总览） ------------------------------------------------------
{
  const bot = mkPs('bot', { isBot: true });
  const human = mkPs('human');
  const { m, log, timers } = mkHost({ order: [bot, human] });
  m.enterPreRecon();
  put('enterPreRecon', state(m, log, timers));
  probes.push({ name: 'enterPreRecon' });
}

// ---- fillReconChoices（合法值保留、非法 / 缺失补选） ----------------------------------------------------------------
{
  const p0 = mkPs('p0');
  const p1 = mkPs('p1');
  const { m, log, timers } = mkHost({
    order: [p0, p1],
    phase: 'PRE_RECON',
    choices: { p0: { assist: 'recon_assist_bond' }, p1: { assist: 'bogus' } },
  });
  m.fillReconChoices();
  put('fill', state(m, log, timers));
  probes.push({ name: 'fill' });
}

// ---- reconDeadline：已经在总览 ⇒ 直接收尾 --------------------------------------------------------------------------
{
  const { m, log, timers } = mkHost({ order: [mkPs('p0')], phase: 'PRE_RECON', summary: true });
  m.reconDeadline();
  put('deadline.summary', state(m, log, timers));
  probes.push({ name: 'deadline.summary' });
}

// ---- reconDeadline：先进总览，再 15 秒兜底 --------------------------------------------------------------------------
{
  const p0 = mkPs('p0');
  const { m, log, timers } = mkHost({ order: [p0], phase: 'PRE_RECON', choices: { p0: {} } });
  m.reconDeadline();
  const entered = state(m, log, timers);
  timers[0].fn();
  put('deadline.force', { entered, forced: state(m, log, timers) });
  probes.push({ name: 'deadline.force' });
}

// ---- maybeEndPreRecon：全员交齐 ⇒ later(0) 进总览 ------------------------------------------------------------------
{
  const p0 = mkPs('p0');
  const { m, log, timers } = mkHost({ order: [p0], phase: 'PRE_RECON', choices: { p0: { major: ['a'] } } });
  m.maybeEndPreRecon();
  const scheduled = state(m, log, timers);
  timers[0].fn();
  put('maybeEnd', { scheduled, after: state(m, log, timers) });
  probes.push({ name: 'maybeEnd' });
}

// ---- 总览：机器人自动确认；真人点继续后收尾 ------------------------------------------------------------------------
{
  const bot = mkPs('bot', { isBot: true });
  const human = mkPs('human');
  const { m, log, timers } = mkHost({ order: [bot, human], phase: 'PRE_RECON', choices: { bot: {}, human: {} } });
  m.enterReconSummary();
  const entered = state(m, log, timers);
  const r1 = m.reconContinue(human);
  put('summary', { entered, continue: r1, after: state(m, log, timers) });
  probes.push({ name: 'summary' });
}

// ---- reconChoice：后到覆盖先到；总览锁定 ---------------------------------------------------------------------------
{
  const p0 = mkPs('p0');
  const { m, log, timers } = mkHost({ order: [p0], phase: 'PRE_RECON', choices: {} });
  const r1 = m.reconChoice(p0, { major: ['m1'], assist: 'recon_assist_data' });
  const r2 = m.reconChoice(p0, { minor: ['m2'], bosses: { boss_1: true } });
  m.reconSummary = true;
  const r3 = m.reconChoice(p0, { story: 'x' });
  put('choice', { r1, r2, r3, state: state(m, log, timers) });
  probes.push({ name: 'choice' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchprerecon: ' + items.length + ' items -> ' + OUT);
