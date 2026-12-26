// tools/dump-matchplatformflow.mjs
//
// server/match/match/platform.js 的平台入口对拍：start / handle 门禁 / setLoadout / setSupport / setSkins /
// 断线·重连·整帧重发 / _resync。fakes 记录每一步与顺序。
// 用法：node tools/dump-matchplatformflow.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchplatformflow.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const P = await import('../reference/app/server/match/match/platform.js');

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

function mkPlayer(spec, ctx) {
  const loadouts = { ...(ctx.loadouts || {}) };
  const p = {
    playerId: spec.playerId, name: spec.name || spec.playerId,
    isBot: !!spec.isBot, left: !!spec.left,
    connected: spec.connected !== false, ready: !!spec.ready, spectator: !!spec.spectator,
    autoplay: !!spec.autoplay, alive: spec.alive !== false,
    lp: spec.lp === undefined ? 10 : spec.lp, bandId: spec.bandId === undefined ? null : spec.bandId,
    eliminated: false,    gd: { chess: (id) => ({ id }) },
    _lastPriv: undefined,
    setLoadout(loadout, ops, o) {
      ctx.log.push(['ps.setLoadout', p.playerId, loadout, ops === undefined ? 'undef' : ops, !!(o && o.merge)]);
      if (ctx.failLoadout) return false;
      if (ctx.loadoutAfter) Object.assign(loadouts, ctx.loadoutAfter);
      return true;
    },
    setSupport(entries) { ctx.log.push(['ps.setSupport', p.playerId, entries]); return !ctx.failSupport; },
    setSkins(skins) { ctx.log.push(['ps.setSkins', p.playerId, skins]); return !ctx.failSkins; },
    allChess() { return (ctx.owners || []).map((id) => ({ id })); },
    loadoutFor(rec) { return loadouts[(rec && rec.id) || rec]; },
    _reconcileTokensFor(owner) { ctx.log.push(['reconcile', p.playerId, owner.id]); },
    recompute() { ctx.log.push(['recompute', p.playerId]); },
    eliminate(round) { p.eliminated = round; p.alive = false; ctx.log.push(['ps.eliminate', p.playerId, round]); },
  };
  return p;
}

function runCase(c) {
  const log = [];
  const ctx = {
    log, failLoadout: !!c.failLoadout, failSupport: !!c.failSupport, failSkins: !!c.failSkins,
    owners: c.owners || [], loadouts: c.loadouts || {}, loadoutAfter: c.loadoutAfter || null,
  };
  const players = new Map();
  for (const spec of c.players || []) players.set(spec.playerId, mkPlayer(spec, ctx));
  const spectators = new Map();
  for (const spec of c.spectators || []) {
    spectators.set(spec.playerId, mkPlayer({ ...spec, spectator: true }, ctx));
  }
  let finished = null;
  const fields = (c.fields || []).map((f) => ({
    fieldId: f.fieldId, kind: f.kind || 'normal', players: f.players || [], cc: !!f.cc, live: !!f.live,
    result: f.result === undefined ? null : f.result,
    battle: { forceEnd(reason) { log.push(['forceEnd', f.fieldId, reason]); } },
  }));
  const m = Object.assign(Object.create(P.MatchPlatform.prototype), {
    // 0.4.1 的 onDisconnect 会清掉 g.peek 订阅；夹具没有速查状态。
    _peekForget() {},
    disposed: !!c.disposed, ended: !!c.ended, dev: !!c.dev,
    clientCombat: !!c.clientCombat, test: !!c.test,
    phase: c.phase || 'INFO_CHECK', roomCode: 'R1',
    behaviour: c.behaviour === undefined ? null : c.behaviour,
    rules: c.rules === undefined ? null : c.rules,
    pool: { entries: new Map(Array.from({ length: c.poolSize ?? 3 }, (_, i) => ['c' + i, {}])) },
    gd: { visibleChess: c.visibleChess === undefined ? ['c0'] : c.visibleChess },
    players, spectators, order: [...players.values()],
    watchers: new Map(c.watchers || []),
    fields,
    lastResultMsg: c.lastResultMsg === undefined ? null : c.lastResultMsg,
    round: c.round ?? 5,
    draft: c.draft === undefined ? null : c.draft,
    sp: c.sp === undefined ? null : c.sp,
    bossWaves: c.bossWaves === undefined ? null : c.bossWaves,
    teamLp: c.teamLp === undefined ? null : c.teamLp,
    runner: c.runner === undefined ? null : { stop() { log.push(['runnerStop']); } },
    _timers: new Set((c.timers || []).map((id) => ({ id }))),
    _rerollStartAt: new Map(),
    emergencyFrozen: false,
    externalAI: null,
    _pubTimer: c.pubTimer === undefined ? null : { id: c.pubTimer },
    ownsScheduler: !!c.ownsScheduler,
    sched: { clearTimeout(h) { log.push(['clearTimeout', h && h.id]); }, dispose() { log.push(['schedDispose']); } },
    guard(fn) { log.push(['guard']); fn(); },
    publicView() { log.push(['publicView']); return { rid: 1 }; },
    log: { error(line) { log.push(['errorLog', line]); }, info() {} },
    markPublic() { log.push(['markPublic']); },
    markPrivate(ps) { log.push(['markPrivate', ps.playerId]); },
    flush(full) { log.push(['flush', !!full]); },
    finish(o) { finished = o; log.push(['finish']); },
    enterInfoCheck() { log.push(['enterInfoCheck']); },
    reportError(label, e) { log.push(['reportError', label, String(e && e.message)]); },
    _handle(ps, msg) {
      log.push(['_handle', ps.playerId, msg && msg.t]);
      if (c.throwOn && msg && c.throwOn.includes(msg.t)) throw new Error('boom ' + msg.t);
      return (c.intentFails || []).includes(msg && msg.t) ? { error: 'BAD_TARGET' } : { ok: true };
    },
    applyTestCommand(ps, msg) {
      log.push(['applyTestCommand', ps.playerId, msg && msg.t]);
      return c.testFail ? { error: 'BAD_TARGET' } : { ok: true };
    },
    cancelSetupVote() { log.push(['cancelSetupVote']); },
    _resume() { log.push(['resume']); },
    _authorityLost(ps, why) { log.push(['authorityLost', ps.playerId, why]); },
    _rehearsalHostChanged() { log.push(['rehearsalHostChanged']); },
    markMembershipChanged() { log.push(['membership']); },
    _sendFullPublic(ps) { log.push(['fullPublic', ps.playerId]); },
    _sendPrivate(ps, full) { log.push(['sendPrivate', ps.playerId, !!full]); },
    _resendBattle(ps) { log.push(['resendBattle', ps.playerId]); },
    _follows(ps) { log.push(['follows', ps.playerId]); return !!c.follows; },
    _followScout(ps, o) { log.push(['followScout', ps.playerId, !!(o && o.keep)]); },
    _watchTargetField(ps, fs) { log.push(['watchTargetField', ps.playerId]); return fs && fs.length ? fs[0] : null; },
    _sendField(pid, fid) { log.push(['sendField', pid, fid]); },
    sendTo(pid, payload) { log.push(['send', pid, payload]); },
    alivePlayers() { return this.order.filter((p) => p.alive); },
    _viewers() {
      const out = this.order.filter((p) => !p.isBot && !p.left);
      for (const s of spectators.values()) out.push(s);
      return out;
    },
    maybeFinishReconSummary() { log.push(['maybeFinishReconSummary']); },
    maybeEndInfo() { log.push(['maybeEndInfo']); },
    maybeEndPrep() { log.push(['maybeEndPrep']); },
    maybeEndCustom() { log.push(['maybeEndCustom']); },
    offersChanged() { log.push(['offersChanged']); },
    tickerText(message, pri) { log.push(['ticker', message, pri]); },
    _planBossWaves() { log.push(['planBossWaves']); },
    _syncTeamLp() { log.push(['syncTeamLp']); },
    draftTurn() { return this.draft && this.draft.turn !== undefined ? this.draft.turn : null; },
    startDraftTurn() { log.push(['startDraftTurn']); },
    defaultBand(pid) { log.push(['defaultBand', pid]); return c.defaultBand || 'band_default'; },
    spTurn() { return this.sp && this.sp.turn !== undefined ? this.sp.turn : null; },
    startSpTurn() { log.push(['startSpTurn']); },
    _stopClientCombat() { log.push(['stopClientCombat']); },
    _cancelRehearsal() { log.push(['cancelRehearsal']); },
    offersDispose() { log.push(['offersDispose']); },
    _fieldDone(f) { log.push(['fieldDone', f.fieldId]); },
  });

  const snap = () => ({
    phase: m.phase, disposed: m.disposed, ended: m.ended,
    players: [...players.values()].map((p) => ({
      playerId: p.playerId, connected: p.connected, left: p.left, ready: p.ready, autoplay: p.autoplay,
      lastPriv: p._lastPriv === undefined ? 'undef' : p._lastPriv,
      alive: p.alive, lp: p.lp, bandId: p.bandId, eliminated: p.eliminated,
    })),
    watchers: [...m.watchers.entries()],
    fields: fields.map((f) => ({ fieldId: f.fieldId, live: f.live, kind: f.kind, cc: f.cc, result: f.result })),
    timers: [...m._timers].map((t) => t.id), pubTimer: m._pubTimer ? m._pubTimer.id : null,
    finished,
  });

  const byId = (pid) => players.get(pid) || spectators.get(pid);
  const results = [];
  for (const op of c.ops || []) {
    switch (op.op) {
      case 'start': m.start(); results.push(['start']); break;
      case 'handle': results.push(['handle', op.pid, m.handle(op.pid, op.msg)]); break;
      case 'setLoadout': results.push(['setLoadout', op.pid, m.setLoadout(op.pid, op.loadout, op.ops === undefined ? undefined : op.ops)]); break;
      case 'setSkins': results.push(['setSkins', op.pid, m.setSkins(op.pid, op.skins)]); break;
      case 'disconnect': m.onDisconnect(op.pid); results.push(['disconnect', op.pid]); break;
      case 'reconnect': m.onReconnect(op.pid); results.push(['reconnect', op.pid]); break;
      case 'resync': m._resync(byId(op.pid)); results.push(['resync', op.pid]); break;
      case 'leave': m.onLeave(op.pid); results.push(['leave', op.pid]); break;
      case 'quit': m._quit(byId(op.pid)); results.push(['quit', op.pid]); break;
      case 'dispose': m.dispose(); results.push(['dispose']); break;
      case 'setPhase': m.phase = op.value; results.push(['setPhase', op.value]); break;
      case 'state': results.push(['state', snap()]); break;
      default: throw new Error('unknown op ' + op.op);
    }
  }
  return { results, final: snap(), log };
}

const basePlayers = [{ playerId: 'p0' }, { playerId: 'p1' }];
const cases = [];
const add = (name, c) => cases.push({ name, ...c });

add('start', {
  phase: 'LOBBY',
  players: basePlayers,
  ops: [{ op: 'start' }, { op: 'state' }],
});
add('start-empty', {
  phase: 'LOBBY', poolSize: 0,
  players: basePlayers,
  ops: [{ op: 'start' }, { op: 'state' }],
});
add('start-dev', {
  phase: 'LOBBY', dev: true,
  players: basePlayers,
  ops: [{ op: 'start' }, { op: 'state' }],
});
add('start-wrong-phase', {
  phase: 'PREP',
  players: basePlayers,
  ops: [{ op: 'start' }, { op: 'state' }],
});

add('handle-gates', {
  players: [...basePlayers, { playerId: 'p2', isBot: true }, { playerId: 'p3', left: true }],
  spectators: [{ playerId: 's1' }],
  ops: [
    { op: 'handle', pid: 'nope', msg: { t: 'g.buy' } },
    { op: 'handle', pid: 'p2', msg: { t: 'g.buy' } },
    { op: 'handle', pid: 'p3', msg: { t: 'g.buy' } },
    { op: 'handle', pid: 's1', msg: { t: 'g.watch' } },
    { op: 'handle', pid: 's1', msg: { t: 'g.buy' } },
    { op: 'handle', pid: 'p0', msg: { t: 'g.unknown' } },
    { op: 'handle', pid: 'p0', msg: {} },
    { op: 'handle', pid: 'p0', msg: { t: 'g.buy' } },
    { op: 'state' },
  ],
});
add('handle-test-spectator', {
  test: true,
  players: basePlayers,
  spectators: [{ playerId: 's1' }],
  ops: [
    { op: 'handle', pid: 's1', msg: { t: 'g.test' } },
    { op: 'state' },
  ],
  testFail: false,
});
add('handle-ended', {
  disposed: true, clientCombat: true,
  players: basePlayers,
  ops: [
    { op: 'handle', pid: 'p0', msg: { t: 'b.rehearsalResult' } },
    { op: 'handle', pid: 'p0', msg: { t: 'b.progress' } },
    { op: 'handle', pid: 'p0', msg: { t: 'g.buy' } },
    { op: 'state' },
  ],
});
add('handle-fail-throw', {
  intentFails: ['g.sell'], throwOn: ['g.buy'],
  players: basePlayers,
  ops: [
    { op: 'handle', pid: 'p0', msg: { t: 'g.sell' } },
    { op: 'handle', pid: 'p0', msg: { t: 'g.buy' } },
    { op: 'state' },
  ],
});

add('loadout-info', {
  phase: 'INFO_CHECK',
  players: basePlayers,
  ops: [
    { op: 'setLoadout', pid: 'p0', loadout: { op1: { skill: 1 } } },
    { op: 'setLoadout', pid: 'nope', loadout: {} },
    { op: 'setLoadout', pid: 'p1', loadout: {}, ops: { op1: { potential: 2 } } },
    { op: 'state' },
  ],
});
add('loadout-locked', {
  phase: 'PREP', rules: null, behaviour: null,
  players: basePlayers,
  ops: [{ op: 'setLoadout', pid: 'p0', loadout: {} }, { op: 'state' }],
});
add('loadout-prep-rule', {
  phase: 'PREP', rules: { prepLoadout: 'prep' },
  players: basePlayers,
  owners: ['op1', 'op2'],
  loadouts: { op1: { skillIndex: 1 }, op2: { skillIndex: 2 } },
  loadoutAfter: { op1: { skillIndex: 3 } },
  ops: [
    { op: 'setLoadout', pid: 'p0', loadout: { op1: { skill: 2 } } },
    { op: 'state' },
  ],
});
add('loadout-prep-behaviour', {
  phase: 'PREP', behaviour: [{ switch: 'prepLoadout', option: 'prep' }],
  players: basePlayers,
  ops: [{ op: 'setLoadout', pid: 'p0', loadout: {} }, { op: 'state' }],
});
add('loadout-prep-ready', {
  phase: 'PREP', rules: { prepLoadout: 'prep' },
  players: [{ playerId: 'p0', ready: true }, { playerId: 'p1' }],
  ops: [{ op: 'setLoadout', pid: 'p0', loadout: {} }, { op: 'state' }],
});
add('loadout-fail', {
  phase: 'INFO_CHECK', failLoadout: true,
  players: basePlayers,
  ops: [{ op: 'setLoadout', pid: 'p0', loadout: {} }, { op: 'state' }],
});

add('skins', {
  phase: 'PREP',
  players: basePlayers,
  ops: [
    { op: 'setSkins', pid: 'p0', skins: { a: 'b' } },
    { op: 'setSkins', pid: 'p1', skins: null },
    { op: 'state' },
  ],
});
add('skins-fail', {
  phase: 'PREP', failSkins: true,
  players: basePlayers,
  ops: [{ op: 'setSkins', pid: 'p0', skins: { a: 'b' } }, { op: 'state' }],
});

add('disconnect', {
  phase: 'PREP',
  players: basePlayers,
  ops: [
    { op: 'disconnect', pid: 'p0' },
    { op: 'disconnect', pid: 'nope' },
    { op: 'state' },
  ],
});
add('disconnect-bot', {
  players: [{ playerId: 'p0' }, { playerId: 'p1', isBot: true }],
  ops: [{ op: 'disconnect', pid: 'p1' }, { op: 'state' }],
});
add('reconnect', {
  phase: 'PREP',
  players: [{ playerId: 'p0', connected: false }, { playerId: 'p1' }],
  ops: [
    { op: 'reconnect', pid: 'p0' },
    { op: 'reconnect', pid: 'p0' },
    { op: 'state' },
  ],
});

add('resync', {
  phase: 'PREP', follows: true,
  players: basePlayers,
  ops: [
    { op: 'resync', pid: 'p0' },
    { op: 'state' },
  ],
});
add('resync-fields', {
  phase: 'PREP',
  fields: [{ fieldId: 'f1', players: ['p0'] }],
  watchers: [['p0', 'f1']],
  players: basePlayers,
  ops: [{ op: 'resync', pid: 'p0' }, { op: 'state' }],
});
add('resync-spectator', {
  phase: 'PREP',
  fields: [{ fieldId: 'f1', players: ['p0'] }],
  players: basePlayers,
  spectators: [{ playerId: 's1' }],
  ops: [{ op: 'resync', pid: 's1' }, { op: 'state' }],
});
add('resync-ended', {
  ended: true, lastResultMsg: { t: 'm.result', victory: true },
  players: basePlayers,
  ops: [{ op: 'resync', pid: 'p0' }, { op: 'state' }],
});

add('leave', {
  phase: 'PREP', round: 5,
  players: basePlayers,
  ops: [{ op: 'leave', pid: 'p0' }, { op: 'state' }],
});
add('leave-abandoned', {
  phase: 'PREP', round: 5,
  players: [{ playerId: 'p0' }],
  ops: [{ op: 'leave', pid: 'p0' }, { op: 'state' }],
});
add('leave-ended', {
  phase: 'PREP', round: 5, ended: true,
  players: basePlayers,
  ops: [{ op: 'leave', pid: 'p0' }, { op: 'state' }],
});
add('leave-bot', {
  players: [{ playerId: 'p0' }, { playerId: 'p1', isBot: true }],
  ops: [{ op: 'leave', pid: 'p1' }, { op: 'state' }],
});
add('quit-draft', {
  phase: 'BAND_DRAFT', round: 5, draft: { picks: {}, turn: 'p0' },
  players: basePlayers,
  ops: [{ op: 'quit', pid: 'p0' }, { op: 'state' }],
});
add('quit-fields', {
  phase: 'PREP', round: 5, clientCombat: true,
  players: basePlayers,
  fields: [
    { fieldId: 'f1', kind: 'normal', players: ['p0'], live: true, cc: false },
    { fieldId: 'f2', kind: 'normal', players: ['p0'], live: true, cc: true },
  ],
  ops: [{ op: 'quit', pid: 'p0' }, { op: 'state' }],
});
add('quit-last', {
  phase: 'PREP', round: 5,
  players: [{ playerId: 'p0' }],
  ops: [{ op: 'quit', pid: 'p0' }, { op: 'state' }],
});
add('quit-scout', {
  phase: 'PREP', round: 5,
  players: basePlayers,
  watchers: [['p1', 'n:p0']],
  ops: [{ op: 'quit', pid: 'p0' }, { op: 'state' }],
});
add('dispose', {
  phase: 'PREP', ownsScheduler: true, timers: [1, 2], pubTimer: 3,
  players: basePlayers,
  ops: [{ op: 'dispose' }, { op: 'dispose' }, { op: 'state' }],
});

const items = [];
const probes = { cases: [] };
for (const c of cases) {
  const probeCase = JSON.parse(JSON.stringify(c));
  items.push({ name: 'case.' + c.name, want: canon(runCase(c)) });
  probes.cases.push({
    name: probeCase.name, disposed: !!probeCase.disposed, ended: !!probeCase.ended, dev: !!probeCase.dev,
    clientCombat: !!probeCase.clientCombat, test: !!probeCase.test, phase: probeCase.phase || 'INFO_CHECK',
    behaviour: probeCase.behaviour === undefined ? null : probeCase.behaviour,
    rules: probeCase.rules === undefined ? null : probeCase.rules,
    poolSize: probeCase.poolSize ?? 3, visibleChess: probeCase.visibleChess === undefined ? ['c0'] : probeCase.visibleChess,
    players: probeCase.players || [], spectators: probeCase.spectators || [],
    watchers: probeCase.watchers || [], fields: probeCase.fields || [],
    lastResultMsg: probeCase.lastResultMsg === undefined ? null : probeCase.lastResultMsg,
    follows: !!probeCase.follows, failLoadout: !!probeCase.failLoadout, failSupport: !!probeCase.failSupport, failSkins: !!probeCase.failSkins,
    owners: probeCase.owners || [], loadouts: probeCase.loadouts || {}, loadoutAfter: probeCase.loadoutAfter || null,
    intentFails: probeCase.intentFails || [], throwOn: probeCase.throwOn || [], testFail: !!probeCase.testFail,
    round: probeCase.round ?? 5, draft: probeCase.draft === undefined ? null : probeCase.draft, sp: probeCase.sp === undefined ? null : probeCase.sp,
    bossWaves: probeCase.bossWaves === undefined ? null : probeCase.bossWaves,
    runner: probeCase.runner === undefined ? null : probeCase.runner,
    timers: probeCase.timers || [], pubTimer: probeCase.pubTimer === undefined ? null : probeCase.pubTimer,
    ownsScheduler: !!probeCase.ownsScheduler, defaultBand: probeCase.defaultBand || 'band_default',
    ops: probeCase.ops || [],
  });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchplatformflow: ' + items.length + ' items -> ' + OUT);
