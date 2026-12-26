// tools/dump-matchroundstart.mjs
//
// server/match/match/phases.js 的回合开始对拍（第 599 批）：startRound / _startRoundAfterOffers。
// 用法：node tools/dump-matchroundstart.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchroundstart.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const P = await import('../reference/app/server/match/match/phases.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
const { createRng, deriveSeed } = await import('../reference/app/server/sim/rng.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
}, 'mode_multi_hard');
const stageId = Object.keys(read('stages.json'))[0];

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

const mkPs = (id, over = {}) => {
  const ps = { playerId: id, alive: true, left: false, isBot: false, ...over };
  ps.startRound = (r) => log.push(['startRound', id, r]);
  return ps;
};
let log = [];
let timers = [];

const mkHost = (opts = {}) => {
  log = [];
  timers = [];
  const m = Object.assign(Object.create(P.MatchPhases.prototype), {
    gd, stageId: opts.stageId ?? null, seed: 4242, isSolo: false, soloUntimed: !!opts.soloUntimed,
    dev: !!opts.dev, round: 0, factionList: [],
    order: opts.order ?? [], bossPairs: null, bossWaves: null, devBossRound: null,
    devRoundKind: opts.devRoundKind ?? null,
    bossId: 'boss_1', hiddenBossId: 'boss_2', phase: null, wave: null,
    unitePlan: null, uniteResultView: null, sp: null,
    fields: [], offerWin: opts.offerWin ?? [], _offerResume: null,
    watchers: { clear() { log.push(['watchersClear']); } },
    rngWaves: createRng(deriveSeed(4242, 'waves')),
    get factions() { return this.factionList; },
    alivePlayers() { return (this.order ?? []).filter((p) => p.alive); },
    markPublic() { log.push(['markPublic']); },
    setDeadline(seconds, fn, o) { log.push(['deadline', seconds, !!(o && o.silent)]); timers.push({ seconds, fn }); },
    later(ms, fn) { const id = 't' + (timers.length + 1); timers.push({ id, ms, fn }); return id; },
    startRoundOne(ps, r) { ps.startRound(r); },
    dispatch(ps, hook, ev) { log.push(['dispatch', ps.playerId, hook, ev.round]); },
    dispatcher: { dispatchEliminated(ps, hook, ev) { log.push(['dispatchEliminated', ps.playerId, hook, ev.round]); } },
    reportError(label, e) { log.push(['reportError', label, String(e && e.message)]); },
    _viewers() { return opts.viewers ?? []; },
    _followScout(ps) { log.push(['followScout', ps.playerId]); },
    _closeOffer(w) { log.push(['closeOffer', w.id]); },
    offersDispose() { log.push(['offersDispose']); this.offerWin = []; },
    openOfferWindow(at, r) { log.push(['openOffer', at, r]); return opts.offerMode ?? 'none'; },
    grantDirectToHand(players) { log.push(['grant', players.map((p) => p.playerId)]); },
    reconTrialSpawnsFor(r, isBoss) {
      log.push(['reconTrialSpawnsFor', r, !!isBoss]);
      return [{ key: 'recon_trial_x' }];
    },
    reconBossSpawnKeyFor() { return null; },
    reconBossWaveFor(r, wave) { return wave; },
    enterSpDraft() { log.push(['enterSpDraft']); },
    enterPrep() { log.push(['enterPrep']); },
    // 逐座位回调
    ...(opts.stubPlayers === false ? {} : {}),
  });
  for (const p of m.order) {
    p.startRound = (r) => log.push(['startRound', p.playerId, r]);
    p.prepareSupports = () => log.push(['prepareSupports', p.playerId]);
    p.recompute = () => log.push(['recompute', p.playerId]);
  }
  return { m, log, timers };
};

const state = (m) => ({
  log: log.map((x) => x),
  phase: m.phase, round: m.round, devBossRound: m.devBossRound ?? null, devRoundKind: m.devRoundKind ?? null,
  wave: m.wave ? { id: m.wave.templateId ?? null, spawns: m.wave.spawns ? m.wave.spawns.length : null } : null,
  bossWaves: (m.bossWaves ?? []).map((w) => ({
    players: w.players, waveId: w.wave.templateId ?? null,
    spawns: w.wave.spawns ? w.wave.spawns.length : null,
  })),
  resume: !!m._offerResume,
  fields: (m.fields ?? []).length, sp: m.sp === undefined ? null : m.sp,
  timers: timers.map((t) => t.id ?? [t.seconds]),
});

// ---- plain：无窗口，r3 普通波次 ------------------------------------------------------------------------------------
{
  const { m } = mkHost({ order: [mkPs('p0'), mkPs('p1', { isBot: true })] });
  m.startRound(3, () => log.push(['afterStart']));
  put('plain', state(m));
  probes.push({ name: 'plain' });
}

// ---- offersOpen：窗口挡住回合开始，续跑后才真正开始 ------------------------------------------------------------------
{
  const { m } = mkHost({
    order: [mkPs('p0')], offerMode: 'open',
    offerWin: [{ id: 'w1' }, { id: 'w2' }],
  });
  m.startRound(4, () => log.push(['afterStart']));
  const before = state(m);
  const resume = m._offerResume;
  m._offerResume = null;
  resume();
  put('offersOpen', { before, after: state(m) });
  probes.push({ name: 'offersOpen' });
}

// ---- bossRound：首领回合走配对与首领波次 ----------------------------------------------------------------------------
{
  const r = gd.bossRound;
  const { m } = mkHost({ order: [mkPs('p0'), mkPs('p1')] });
  m.startRound(r);
  put('bossRound', state(m));
  probes.push({ name: 'bossRound', r });
}

// ---- devForcedBoss：开发者强制首领（本回合号在官方表里没有模板） ----------------------------------------------------
{
  const { m } = mkHost({ order: [mkPs('p0')], devRoundKind: 'boss', round: 9 });
  m.startRound(9);
  put('devForcedBoss', state(m));
  probes.push({ name: 'devForcedBoss' });
}

// ---- devForcedNormal：开发者强制普通（即便是官方首领回合） ----------------------------------------------------------
{
  const r = gd.bossRound;
  const { m } = mkHost({ order: [mkPs('p0')], devRoundKind: 'normal' });
  m.startRound(r);
  put('devForcedNormal', state(m));
  probes.push({ name: 'devForcedNormal' });
}

// ---- round1：R1 的助战复核 / 直发手牌 / 已淘汰座位分派 / 观战侦察 ---------------------------------------------------
{
  const dead = mkPs('p2', { alive: false });
  const viewer = mkPs('p3', { alive: false, left: true });
  const { m } = mkHost({ order: [mkPs('p0'), mkPs('p1', { isBot: true }), dead], viewers: [viewer] });
  m.startRound(1);
  put('round1', state(m));
  probes.push({ name: 'round1' });
}

// ---- afterRoundStart：机变回合 → 机变起草；普通回合 → prep（无窗口） ----------------------------------------------
{
  const { m } = mkHost({ order: [] });
  m.round = gd.spRounds()[0];
  m.afterRoundStart();
  put('afterSpRound', state(m));
  probes.push({ name: 'afterSpRound' });
}
{
  const { m } = mkHost({ order: [] });
  m.round = 2;
  m.sp = { draft: true };
  m.afterRoundStart();
  put('prep', state(m));
  probes.push({ name: 'prep' });
}
{
  const { m } = mkHost({ order: [], offerMode: 'open' });
  m.round = 2;
  m.afterRoundStart();
  const before = state(m);
  const resume = m._offerResume;
  m._offerResume = null;
  resume();
  put('prepOpen', { before, after: state(m) });
  probes.push({ name: 'prepOpen' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchroundstart: ' + items.length + ' items -> ' + OUT);
