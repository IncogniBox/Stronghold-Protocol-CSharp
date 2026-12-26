// tools/dump-matchsetupvote.mjs
//
// server/match/match/setupVote.js 的对拍：INFO_CHECK 的整局重抽投票
// （发起 / 一致同意 / 拒绝恢复倒计时 / 取消 / 各种拒绝分支 / 重抽失败回滚 / 重抽后的整局字段）。
// 用法：node tools/dump-matchsetupvote.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchsetupvote.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const SV = await import('../reference/app/server/match/match/setupVote.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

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

const FILES = [
  'config', 'tuning', 'chess', 'bonds', 'bands', 'garrisons', 'items', 'effects', 'choices',
  'enemies', 'factions', 'waves', 'stages', 'bosses', 'tokens', 'backups', 'support',
];
const data = {};
for (const f of FILES) data[f] = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f + '.json'), 'utf8'));
const gd = new GameData(data, 'mode_multi_hard');

function runScenario(sc) {
  const log = [];
  let clock = 0;
  let timerSeq = 0;
  const timers = [];
  const failStock = new Set(sc.failStock || []);

  const players = (sc.players || []).map((spec) => {
    const p = {
      playerId: spec.playerId, isBot: !!spec.isBot, left: !!spec.left,
      connected: spec.connected !== false, botControlled: !!spec.botControlled,
      diyStock: null, diyBanned: null, infoReady: !spec.isBot,
      buildDiyStock(off) {
        const list = [...off].sort();
        log.push(['stock', p.playerId, list]);
        if (failStock.has(p.playerId)) throw new Error('stock failed for ' + p.playerId);
        return { stock: { playerId: p.playerId, off: list }, banned: ['bank_' + p.playerId] };
      },
      invalidateDeployMap() { log.push(['invalidate', p.playerId]); },
    };
    return p;
  });

  const m = Object.assign(Object.create(SV.MatchSetupVote.prototype), {
    gd, seed: sc.seed ?? 12345, phase: sc.phase || 'INFO_CHECK',
    disposed: !!sc.disposed, ended: !!sc.ended,
    order: players, deadline: sc.deadline ?? 0,
    setupRevision: sc.setupRevision ?? 0, setupVote: null,
    _setupVoteSeq: sc.setupVoteSeq ?? 0,
    _rerollStartAt: new Map(Object.entries(sc.rerollStartAt || {})),
    _infoAdvanceTimer: null, _phaseTimer: null,
    stageId: 'keep_stage', stage: { keep: true }, factions: ['keep'], bossId: 'keep_boss', hiddenBossId: 'keep_hidden',
    disabledBonds: ['keep_disabled'], staticInactiveBonds: ['keep_static'], bannedChess: ['keep_banned'],
    pool: { keep: true }, _botPath: 'keep',
    players: new Map(players.map((p) => [p.playerId, p])),
    sched: { now: () => clock },
    humans() { return this.order.filter((p) => !p.isBot && !p.left); },
    cancel(hh) { if (!hh) return; log.push(['cancel', hh.id]); const i = timers.indexOf(hh); if (i >= 0) timers.splice(i, 1); },
    later(ms, fn) { const hh = { id: ++timerSeq, due: clock + ms, fn }; timers.push(hh); log.push(['later', hh.id, ms]); return hh; },
    setDeadline(seconds) {
      log.push(['setDeadline', seconds]);
      if (this._phaseTimer) { this.cancel(this._phaseTimer); this._phaseTimer = null; }
      this.deadline = seconds > 0 ? clock + Math.round(seconds * 1000) : 0;
    },
    markPublic() { log.push(['public']); },
    flush(full) { log.push(['flush', !!full]); },
    reportError(label, e) { log.push(['error', label, String(e && e.message ? e.message : e)]); },
    enterInfoCheck() { log.push(['enterInfoCheck']); },
    enterBandDraft() { log.push(['enterBandDraft']); },
    maybeEndInfo() { log.push(['maybeEndInfo']); },
  });

  const snap = () => ({
    stageId: m.stageId, stage: m.stage, factions: m.factions, bossId: m.bossId, hiddenBossId: m.hiddenBossId,
    disabledBonds: m.disabledBonds, staticInactiveBonds: m.staticInactiveBonds, bannedChess: m.bannedChess,
    poolSize: m.pool && m.pool.entries ? m.pool.entries.size : null,
    botPath: m._botPath, setupRevision: m.setupRevision,
    vote: m.setupVote ? {
      id: m.setupVote.id, proposerId: m.setupVote.proposerId,
      voters: m.setupVote.voters, agreed: [...m.setupVote.agreed].sort(), remainingMs: m.setupVote.remainingMs,
    } : null,
    deadline: m.deadline, rerollAt: [...m._rerollStartAt.entries()].sort(), seq: m._setupVoteSeq, phase: m.phase,
    timers: timers.map((t) => t.id),
    players: players.map((p) => ({
      playerId: p.playerId, connected: p.connected, left: p.left, isBot: p.isBot,
      infoReady: p.infoReady,
      banned: p.diyBanned, stock: p.diyStock,
    })),
  });

  const byId = (pid) => players.find((p) => p.playerId === pid);
  for (const op of sc.ops || []) {
    switch (op.op) {
      case 'tick': clock += op.ms; break;
      case 'request': log.push(['request', op.pid, op.revision, m.requestSetupReroll(op.pid, op.revision)]); break;
      case 'vote': log.push(['vote', op.pid, op.voteId, op.agree, m.voteSetupReroll(byId(op.pid), op.voteId, op.agree)]); break;
      case 'cancelRequest': log.push(['cancelRequest', op.pid, op.voteId, m.cancelSetupReroll(op.pid, op.voteId)]); break;
      case 'cancelOwn': log.push(['cancelOwn', m.cancelSetupVote()]); break;
      case 'setConnected': byId(op.pid).connected = op.value; log.push(['setConnected', op.pid, op.value]); break;
      case 'setPhase': m.phase = op.value; log.push(['setPhase', op.value]); break;
      case 'setDisposed': m.disposed = op.value; log.push(['setDisposed', op.value]); break;
      case 'setEnded': m.ended = op.value; log.push(['setEnded', op.value]); break;
      case 'infoTimer':
        m._infoAdvanceTimer = m.later(op.ms, () => { m._infoAdvanceTimer = null; log.push(['infoAdvance']); });
        break;
      case 'fire': {
        let guard = 0;
        for (;;) {
          const i = timers.findIndex((x) => x.due <= clock);
          if (i < 0 || guard++ > 500) break;
          const [hh] = timers.splice(i, 1);
          log.push(['fire', hh.id]);
          hh.fn();
        }
        break;
      }
      case 'state': log.push(['state', snap()]); break;
      default: throw new Error('unknown op ' + op.op);
    }
  }
  return { log, final: snap() };
}

const scenarios = [];
const add = (name, sc) => scenarios.push({ name, ...sc });

const twoHumans = [
  { playerId: 'p0', connected: true },
  { playerId: 'p1', connected: true },
  { playerId: 'p2', isBot: true },
];

add('single-human', {
  deadline: 25000,
  players: [{ playerId: 'p0' }, { playerId: 'p1', isBot: true }],
  ops: [
    { op: 'infoTimer', ms: 5000 },
    { op: 'request', pid: 'p0', revision: 0 },
    { op: 'state' },
  ],
});

add('multi-vote', {
  deadline: 25000,
  players: twoHumans,
  ops: [
    { op: 'infoTimer', ms: 5000 },
    { op: 'request', pid: 'p0', revision: 0 },
    { op: 'state' },
    { op: 'vote', pid: 'p1', voteId: 1, agree: true },
    { op: 'state' },
    { op: 'vote', pid: 'p0', voteId: 1, agree: true },
    { op: 'state' },
  ],
});

add('decline', {
  deadline: 20000,
  players: twoHumans,
  ops: [
    { op: 'tick', ms: 4000 },
    { op: 'request', pid: 'p0', revision: 0 },
    { op: 'vote', pid: 'p1', voteId: 1, agree: false },
    { op: 'state' },
    { op: 'tick', ms: 20000 },
    { op: 'fire' },
    { op: 'state' },
  ],
});

add('cancel-request', {
  deadline: 12000,
  players: twoHumans,
  ops: [
    { op: 'request', pid: 'p0', revision: 0 },
    { op: 'cancelRequest', pid: 'p1', voteId: 1 },
    { op: 'state' },
    { op: 'request', pid: 'p1', revision: 0 },
    { op: 'cancelRequest', pid: 'p2', voteId: 2 },
    { op: 'state' },
  ],
});

add('reject-proposer', {
  players: [
    { playerId: 'p0' },
    { playerId: 'p1', isBot: true },
    { playerId: 'p2', left: true },
    { playerId: 'p3', connected: false },
  ],
  ops: [
    { op: 'request', pid: 'p1', revision: 0 },
    { op: 'request', pid: 'p2', revision: 0 },
    { op: 'request', pid: 'p3', revision: 0 },
    { op: 'request', pid: 'nobody', revision: 0 },
    { op: 'request', pid: 'p0', revision: 3 },
    { op: 'state' },
  ],
});

add('reject-flag', {
  players: twoHumans,
  ops: [
    { op: 'setDisposed', value: true },
    { op: 'request', pid: 'p0', revision: 0 },
    { op: 'setDisposed', value: false },
    { op: 'setEnded', value: true },
    { op: 'request', pid: 'p0', revision: 0 },
    { op: 'setEnded', value: false },
    { op: 'setPhase', value: 'PREP' },
    { op: 'request', pid: 'p0', revision: 0 },
    { op: 'setPhase', value: 'INFO_CHECK' },
    { op: 'state' },
  ],
});

add('reject-rate', {
  players: [{ playerId: 'p0' }],
  deadline: 9000,
  ops: [
    { op: 'tick', ms: 1000 },
    { op: 'request', pid: 'p0', revision: 0 },
    { op: 'tick', ms: 29999 },
    { op: 'request', pid: 'p0', revision: 1 },
    { op: 'tick', ms: 1 },
    { op: 'request', pid: 'p0', revision: 1 },
    { op: 'state' },
  ],
});

add('reject-humans-disconnected', {
  players: [
    { playerId: 'p0' },
    { playerId: 'p1', connected: false },
  ],
  deadline: 9000,
  ops: [
    { op: 'request', pid: 'p0', revision: 0 },
    { op: 'state' },
  ],
});

add('reject-vote', {
  players: twoHumans,
  ops: [
    { op: 'vote', pid: 'p0', voteId: 1, agree: true },
    { op: 'request', pid: 'p0', revision: 0 },
    { op: 'vote', pid: 'p1', voteId: 9, agree: true },
    { op: 'vote', pid: 'p2', voteId: 1, agree: true },
    { op: 'setConnected', pid: 'p1', value: false },
    { op: 'vote', pid: 'p1', voteId: 1, agree: true },
    { op: 'setConnected', pid: 'p1', value: true },
    { op: 'setPhase', value: 'PREP' },
    { op: 'vote', pid: 'p0', voteId: 1, agree: true },
    { op: 'cancelRequest', pid: 'p0', voteId: 9 },
    { op: 'state' },
  ],
});

add('reroll-failure', {
  players: twoHumans,
  deadline: 30000,
  failStock: ['p1'],
  ops: [
    { op: 'request', pid: 'p0', revision: 0 },
    { op: 'vote', pid: 'p1', voteId: 1, agree: true },
    { op: 'state' },
  ],
});

add('cancel-no-remaining', {
  deadline: 0,
  players: twoHumans,
  ops: [
    { op: 'request', pid: 'p0', revision: 0 },
    { op: 'vote', pid: 'p1', voteId: 1, agree: false },
    { op: 'state' },
  ],
});

const items = [];
const probes = { scenarios: [] };
for (const sc of scenarios) {
  items.push({ name: 'scenario.' + sc.name, want: canon(runScenario(sc)) });
  probes.scenarios.push({
    name: sc.name, seed: sc.seed ?? 12345, phase: sc.phase || 'INFO_CHECK',
    disposed: !!sc.disposed, ended: !!sc.ended, deadline: sc.deadline ?? 0,
    setupRevision: sc.setupRevision ?? 0, setupVoteSeq: sc.setupVoteSeq ?? 0,
    rerollStartAt: sc.rerollStartAt || {},
    failStock: sc.failStock || [], players: sc.players || [], ops: sc.ops || [],
  });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchsetupvote: ' + items.length + ' items -> ' + OUT);
