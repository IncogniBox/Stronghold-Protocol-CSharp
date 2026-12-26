// tools/dump-matchphaseflow.mjs
//
// server/match/match/phases.js 的阶段切换 / 回合前准备对拍（第 598 批）：
// enterBattleCheck / afterBattleCheck / grantDirectToHand / _planBossWaves。
// 用法：node tools/dump-matchphaseflow.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchphaseflow.dump.json');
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
const chessId = gd.visibleChess.find((id) => {
  const r = gd.chess(id);
  return r && !r.isGolden;
});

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
  playerId: id, alive: true, left: false, isBot: false, infoReady: false, bandId: null, lp: 0,
  ...over,
});

const mkHost = (opts = {}) => {
  const log = [];
  const timers = [];
  const m = Object.assign(Object.create(P.MatchPhases.prototype), {
    gd, stageId: opts.stageId ?? null, seed: 4242, isSolo: false, soloUntimed: false,
    dev: !!opts.dev, round: opts.round ?? 1, factionList: [],
    order: opts.order ?? [], bossPairs: null, bossWaves: null, devBossRound: null,
    bossId: 'boss_1', hiddenBossId: 'boss_2',
    rngWaves: createRng(deriveSeed(4242, 'waves')),
    get factions() { return this.factionList; },
    alivePlayers() { return (opts.order ?? []).filter((p) => p.alive); },
    defaultBand() { return 'band_default'; },
    markPrivate(ps) { log.push(['private', ps.playerId]); },
    markPublic() { log.push(['markPublic']); },
    setDeadline(seconds, fn) { log.push(['deadline', seconds]); },
    later(ms, fn) { const id = 't' + (timers.length + 1); timers.push({ id, ms, fn }); return id; },
    flush() {},
    startRound(r) { log.push(['startRound', r]); },
    toast(ps, kind, message) { log.push(['toast', ps.playerId, kind, message]); },
    reportError(label, e) { log.push(['reportError', label, String(e && e.message)]); },
    reconBossSpawnKeyFor() { return null; },
    reconBossWaveFor(r, wave) { return wave; },
  });
  return { m, log, timers };
};

const state = (m, log, timers) => ({
  log, timers: timers.map((t) => [t.id, t.ms]),
  bossPairs: m.bossPairs, bossId: m.bossId, hiddenBossId: m.hiddenBossId, devBossRound: m.devBossRound,
  waves: (m.bossWaves ?? []).map((w) => ({ players: w.players, waveId: w.wave.templateId ?? null,
    spawns: w.wave.spawns ? w.wave.spawns.length : null })),
  ps: (m.order ?? []).map((p) => ({ id: p.playerId, bandId: p.bandId, lp: p.lp, infoReady: p.infoReady })),
  hands: (m.order ?? []).map((p) => (p.hand ?? []).map((x) => (x ? { id: x.id, poolCopies: x.poolCopies } : null))),
});

// ---- enterBattleCheck / afterBattleCheck --------------------------------------------------------------------------
{
  const { m, log, timers } = mkHost({ order: [] });
  m.enterBattleCheck();
  const entered = state(m, log, timers);
  // 直接调用 afterBattleCheck（计时回调）
  m.afterBattleCheck();
  put('battleCheck', { entered, after: state(m, log, timers) });
  probes.push({ name: 'battleCheck' });
}

// ---- _planBossWaves -----------------------------------------------------------------------------------------------
{
  const { m, log, timers } = mkHost({ order: [mkPs('p0'), mkPs('p1')], round: 1 });
  m._planBossWaves();
  put('planBoss', state(m, log, timers));
  probes.push({ name: 'planBoss' });
}

// ---- grantDirectToHand：Forge 试玩开关，0.4 上游已移除（不再对拍） --------------------------------

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchphaseflow: ' + items.length + ' items -> ' + OUT);
