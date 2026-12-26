// tools/dump-matchsession.mjs
//
// server/match/Match.js 构造器的**实例装配**对拍（第 637 批）：座位 → PlayerState 的字段与容器、
// 观战席、整备区容量、禁用盟约 / 助战 / 池 / 自选库存、对局状态字段。
// 用法：node tools/dump-matchsession.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchsession.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { Match } = await import('../reference/app/server/match/Match.js');
const { VirtualScheduler } = await import('../reference/app/server/match/scheduler.js');
const { MetaRegistry } = await import('../reference/app/server/match/effectsMeta.js');
const { attachAudit } = await import('../reference/app/server/match/audit.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const DATA = {
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'), garrisons: read('garrisons.json'),
  choices: read('choices.json'), backups: read('backups.json'), support: read('support.json'),
};

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (typeof v === 'function') return '"fn"';
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  if (v instanceof Map) {
    const keys = [...v.keys()].map(String).sort();
    return 'M{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v.get([...v.keys()].find((x) => String(x) === k)))).join(',') + '}';
  }
  if (v instanceof Set) return 'S[' + [...v].map(canon).sort().join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const items = [];
const put = (name, value) => items.push({ name, want: canon(value) });

const noop = () => {};
const seatsOf = (n, botsFrom = 0) => Array.from({ length: n }, (_, i) => ({
  seat: i, playerId: `p${i}`, name: `P${i}`, isBot: i >= botsFrom, connected: true,
}));

const playerSnap = (p) => ({
  playerId: p.playerId, seat: p.seat, team: p.team, name: p.name, isBot: p.isBot,
  connected: p.connected, left: p.left, autoplay: p.autoplay, alive: p.alive, lp: p.lp,
  bandId: p.bandId ?? null, funds: p.funds, pendingFunds: p.pendingFunds,
  ready: p.ready, infoReady: p.infoReady,
  loadout: p.loadout, ops: p.ops, support: p.support, supportGranted: p.supportGranted,
  standIns: p.standIns, diy: p.diy, diyBanned: p.diyBanned, conflict: p.conflict, skins: p.skins,
  shop: p.shop, handSize: p.handSize, tempSize: p.tempSize, prepsEnded: p.prepsEnded,
  handLen: p.hand.length, tempLen: p.temp.length, boardLen: p.board.size,
  layers: p.layers, bonds: [...p.bonds.keys?.() ?? Object.keys(p.bonds)].sort(),
  deployCapBonus: p.deployCapBonus, deployCapMin: p.deployCapMin,
  round: p.round, stats: { ...p.stats, unitStats: Object.fromEntries(p.stats.unitStats ?? []) },
  eliminatedRound: p.eliminatedRound ?? null,
  creditedKills: p.creditedKills, lpAtFinal: p.lpAtFinal ?? null, counters: p.counters,
  removedBonds: p.removedBonds ? [...p.removedBonds].sort() : null,
});

const run = (name, opts) => {
  const sent = [];
  const bcast = [];
  const m = new Match({
    seats: seatsOf(4, 0), mode: 'coop', difficulty: 'NORMAL',
    send: (id, msg) => { sent.push({ to: id, msg }); return true; },
    broadcast: (msg) => { bcast.push(msg); },
    onEnd: noop,
    data: DATA, seed: 12345, now: () => 1000,
    scheduler: new VirtualScheduler({ start: 1000 }),
    ...opts,
  });
  const bansOf = (xs) => (xs || []).slice().sort();
  const idOf = (id) => {
    const x = m.players.get(id) || m.spectators.get(id);
    return x ? (m.players.has(id) ? playerSnap(x) : { spectator: true, playerId: x.playerId }) : null;
  };
  // 消息面：发送 / 广播 / 私有脏标记 / 强制整帧（与 636 的 MatchMessaging 走同一条链路）
  const sendHuman = m.sendTo('p0', { t: 'probe' });
  const sendBot = m.sendTo('p1', { t: 'probe' });
  const sendNone = m.sendTo('nope', { t: 'probe' });
  m.toast(m.players.get('p0'), 'info', 'hi');
  m.markPrivate(m.players.get('p0'));
  m.flush(true);

  put(name, {
    room: m.roomCode, mode: m.mode, difficulty: m.difficulty, modeId: m.modeId, seed: m.seed,
    isSolo: m.isSolo, aiPicksLast: m.aiPicksLast, seatCap: m.seatCap ?? null, eliteForm: m.eliteForm,
    loneHuman: m.loneHuman, participants: m.participants, variant: m.variant,
    stageId: m.stageId, factions: m.factions, bossId: m.bossId ?? null, hiddenBossId: m.hiddenBossId ?? null,
    bench: m.benchSize, uidSeq: m.uidSeq, phase: m.phase, round: m.round, deadline: m.deadline,
    overtimeAt: m.overtimeAt, startedAt: m.startedAt, ended: m.ended, disposed: m.disposed,
    disabled: bansOf(m.disabledBonds), staticOff: bansOf(m.staticInactiveBonds),
    banned: bansOf(m.bannedChess), removed: bansOf(m.removedBonds), support: (m.supportSupply || []).slice(),
    order: m.order.map((p) => ({ playerId: p.playerId, seat: p.seat })),
    spectators: [...m.spectators.keys()].sort(),
    pool: ['chess_char_1_01_a', 'chess_char_1_02_a', 'chess_char_6_01_a', 'chess_char_3_01_a'].map((id) => m.pool.left(id)),
    players: m.order.map((p) => idOf(p.playerId)),
    public: m.publicView(),
    sendHuman, sendBot, sendNone,
    sent, bcast,
    registryKeys: [...m.registry.keys()].sort(),
  });

  // 基础设施探针（infra.js）：时间规则 / 玩家列表 / 盟约存活 / 首领场地 / 布阵 / 截止
  let fired = 0;
  m.setDeadline(2, () => { fired++; });
  const p0 = m.order[0];
  const call = (fn, ...args) => (typeof fn === 'function' ? fn.apply(m, args) : null);
  const infra = {
    soloUntimed: m.soloUntimed, hasReadyableHuman: m.hasReadyableHuman,
    prepUntimed: m.prepUntimed, prepFallbackGuard: m.prepFallbackGuard,
    dualNormal: 'dualNormal' in m ? m.dualNormal : null,
    alive: m.alivePlayers().map((p) => p.playerId),
    humans: m.humans().map((p) => p.playerId),
    teamMedic: m.teamMedicGranted(),
    bonds: ['arcaneShip', 'victoriaShip', 'yanShip'].map((id) => [id, m.bondInPool(id), m.bondLive(id)]),
    bossGroup: m.bossGroupOf(p0), bossArea: call(m.bossAreaOf, p0),
    deployField: m.deployFieldOf(p0), deployLayoutIsMap: call(m.deployLayoutOf, p0) === m.layout,
    bossRect: call(m.bossAreaRectOf, p0), bossMid: call(m.bossAreaMidOf, p0),
    normalSide: call(m.normalSideOf, p0),
    normalGroups: call(m.normalGroups)?.map((g) => g.map((x) => ({ id: x.ps.playerId, side: x.side }))) ?? null,
    deployMap: Object.fromEntries(m.deployMapFor(p0)),
    scaled100: m.scaled(100), deadline: m.deadline, armed: !!m._phaseTimer,
  };
  m.sched.advance(2500);
  infra.fired = fired;
  infra.armedAfterFire = !!m._phaseTimer;
  infra.deadlineAfter = m.deadline;
  m.cancel(m._phaseTimer);
  infra.armedAfterCancel = !!m._phaseTimer;
  put(name + ':infra', infra);
};

// 内容集声明的交互窗口（MatchOffers 宿主）：开窗 → 一人选 → 超时收窗
const OFFER_CARDS = [
  { id: 'c0', name: '资金 5', desc: '+5', icon: 'funds', effect: { funds: 5 } },
  { id: 'c2', name: '延迟 3', desc: '+3 下回合', icon: 'funds', effect: { pendingFunds: 3 } },
  { id: 'c3', name: '刷新 1', desc: '+1 免费刷新', icon: 'refresh', effect: { freeRefresh: 1 } },
];
const mkOffer = (id, opts = {}) => ({
  pluginId: opts.pluginId || 'pgA', id, rel: id,
  when: { at: ['prep'], rounds: { kind: 'list', rounds: [] } },
  rounds: { kind: 'list', rounds: [] },
  windowSec: opts.windowSec ?? 5, quorum: 'all', onTimeout: 'auto', defer: [],
  slots: opts.slots ?? 2, refresh: opts.refresh ?? null, shared: null,
  options: { source: 'cards.json' }, cards: OFFER_CARDS,
});

const runOffers = () => {
  const m = new Match({
    seats: seatsOf(4, 0), mode: 'coop', difficulty: 'NORMAL',
    send: () => true, broadcast: noop, onEnd: noop,
    data: DATA, seed: 555, now: () => 1000, scheduler: new VirtualScheduler({ start: 1000 }),
    offers: [mkOffer('o1', { refresh: { perSlot: 1 } })],
  });
  const p0 = m.players.get('p0');
  const openRes = m.openOfferWindow('prep', 1);
  const before = m.offerViews();
  const blockingBefore = m.offerBlocking();
  const pickRes = m.requestOffer(p0, 'o1', 0);
  const after = m.offerViews();
  const blockingAfter = m.offerBlocking();
  m.sched.advance(6000);
  const closedViews = m.offerViews();
  const blockingClosed = m.offerBlocking();
  put('offers', {
    openRes, before, blockingBefore, pickRes, after, blockingAfter,
    closedViews, blockingClosed,
    funds: p0.funds, pending: p0.pendingFunds, free: p0.shop.freeRefreshes,
    pubOffers: m.publicView().offers, hasOffers: m.offers.length > 0,
  });
};

// 效果派发（EffectDispatcher 宿主）：makeCtx → 强类型 ctx 根本没在 JS 里分叉，这里用同一个全局 handler 验行为
const runDispatch = () => {
  const reg = new MetaRegistry();
  const calls = [];
  reg.global('probe', {
    onRoundStart: (ctx) => {
      calls.push({ round: ctx.round, seat: ctx.seat, shopLevel: ctx.shopLevel(), counter: ctx.counter('probe') });
      ctx.addFunds(3, 'probe');
      ctx.toast('hi', 'info');
      ctx.incCounter('probe');
    },
  });
  reg.global('boom', { onRoundStart: () => { throw new Error('kaboom'); } });
  const sent = [];
  const m = new Match({
    seats: seatsOf(4, 0), mode: 'coop', difficulty: 'NORMAL',
    send: (id, msg) => { sent.push({ id, msg }); return true; }, broadcast: noop, onEnd: noop,
    data: DATA, seed: 321, now: () => 1000, scheduler: new VirtualScheduler({ start: 1000 }), registry: reg,
  });
  const p0 = m.players.get('p0');
  const ret = m.dispatch(p0, 'onRoundStart', {});
  const after1 = {
    calls: calls.slice(), funds: p0.funds, counters: p0.counters, sent: sent.slice(),
  };
  m.dispatch(p0, 'onRoundStart', {});
  const after2 = { calls: calls.length, funds: p0.funds, counters: p0.counters };
  const itemRet = m.dispatchItem(p0, null, null, 'onEquip', { x: 1 });
  put('dispatch', {
    retKeys: Object.keys(ret).sort(),
    after1, after2,
    errors: m.dispatcher.errors,
    errKeys: [...m.dispatcher.errorsByKey.keys()].sort(),
    itemRet,
  });
};

// 平台入口（platform.js 宿主，第 643 批）：start / handle 门禁 / setLoadout·setSupport·setSkins / 断线·重连·整帧重发 / dispose
const PLATFORM_SEATS = [
  { seat: 0, playerId: 'p0', name: 'P0', isBot: false, connected: true },
  { seat: 1, playerId: 'p1', name: 'P1', isBot: true, connected: true },
  { seat: 2, playerId: 'p2', name: 'P2', isBot: false, connected: true },
];
const mkPlatform = (opts = {}) => {
  const sent = [], bcast = [], ended = [];
  const m = new Match({
    seats: PLATFORM_SEATS, spectators: ['s1'], mode: 'coop', difficulty: 'NORMAL',
    send: (id, msg) => { sent.push({ id, msg }); return true; },
    broadcast: (msg) => bcast.push(msg),
    onEnd: (s) => ended.push(s),
    data: DATA, seed: 777, now: () => 1000,
    scheduler: new VirtualScheduler({ start: 1000 }),
    ...opts,
  });
  return { m, sent, bcast, ended };
};
const platformSnap = (m, sent, bcast, ended) => ({
  phase: m.phase, disposed: m.disposed, ended: m.ended, deadline: m.deadline,
  players: m.order.map((p) => ({
    id: p.playerId, connected: p.connected, left: p.left, ready: p.ready, infoReady: p.infoReady,
    bandId: p.bandId ?? null, lp: p.lp, skins: p.skins, loadout: p.loadout, support: p.support,
  })),
  sent, bcast, ended,
});

const runPlatformStart = () => {
  const { m, sent, bcast } = mkPlatform();
  m.start();
  m.start();
  put('platform:startInfo', platformSnap(m, sent, bcast, []));
};

const runPlatformError = () => {
  const { m, sent, bcast, ended } = mkPlatform({ data: { ...DATA, chess: {} } });
  m.start();
  put('platform:startError', { ...platformSnap(m, sent, bcast, ended), lastResult: m.lastResultMsg });
};

const runPlatformGates = () => {
  const { m, sent, bcast } = mkPlatform();
  const out = [];
  const step = (label, fn) => {
    let r;
    try { r = fn(); } catch (e) { r = { thrown: String(e && e.message) }; }
    out.push([label, r ?? null]);
  };
  step('h_none', () => m.handle('zzz', { t: 'g.buy' }));
  step('h_bot', () => m.handle('p1', { t: 'g.buy' }));
  step('h_spec', () => m.handle('s1', { t: 'g.buy' }));
  step('h_badmsg', () => m.handle('p0', { t: 'nope' }));
  step('h_null', () => m.handle('p0', null));
  m.ended = true;
  step('h_end_rehearsal', () => m.handle('p0', { t: 'b.rehearsalResult' }));
  step('h_end_progress', () => m.handle('p0', { t: 'b.progress' }));
  step('h_end_buy', () => m.handle('p0', { t: 'g.buy' }));
  m.ended = false;
  const LO = { chess_char_1_01_a: { skill: 1, module: 'none' } };
  step('lo_lobby', () => m.setLoadout('p0', LO));
  m.phase = 'INFO_CHECK';
  step('lo_info', () => m.setLoadout('p0', LO));
  step('lo_info_ops', () => m.setLoadout('p0', LO, { chess_char_1_01_a: { potential: 3, cultivate: 1 } }));
  step('lo_bad', () => m.setLoadout('p0', { nope: { skill: 1, module: 'none' } }));
  step('lo_bot', () => m.setLoadout('p1', LO));
  step('sup_ok', () => m.setSupport('p0', ['chess_char_1_01_a']));
  step('sup_bad', () => m.setSupport('p0', ['nope']));
  m.phase = 'LOBBY';
  step('skins_ok', () => m.setSkins('p0', {}));
  step('skins_bad', () => m.setSkins('p0', { nope: 'x' }));
  step('skins_bot', () => m.setSkins('p1', {}));
  step('disc', () => { m.onDisconnect('p2'); return null; });
  step('reconn', () => { m.onReconnect('p2'); return null; });
  step('resend', () => m.resendPublic('p0'));
  step('resend_spec', () => m.resendPublic('s1'));
  step('leave_spec', () => { m.onLeave('s1'); return null; });
  step('disp1', () => { m.dispose(); return null; });
  step('disp2', () => { m.dispose(); return null; });
  m.sched.advance(500);
  put('platform:gates', { out, ...platformSnap(m, sent, bcast, []) });
};

// 整局重抽投票（setupVote 宿主，第 644 批）
const voteSnap = (m, sent, bcast) => ({
  ...platformSnap(m, sent, bcast, []),
  revision: m.setupRevision,
  stageId: m.stageId,
  factions: m.factions,
  bossId: m.bossId ?? null,
  hiddenBossId: m.hiddenBossId ?? null,
  disabled: [...m.disabledBonds].sort(),
  staticOff: [...m.staticInactiveBonds].sort(),
  banned: [...m.bannedChess].sort(),
  removed: m.removedBonds ? [...m.removedBonds].sort() : null,
  pool: ['chess_char_1_01_a', 'chess_char_1_02_a', 'chess_char_6_01_a', 'chess_char_3_01_a'].map((id) => m.pool.left(id)),
  diy: m.order.map((p) => (p.diyStock ? p.diyStock.snapshot() : null)),
  pub: m.publicView(),
});

const runSetupVoteFlow = () => {
  const { m, sent, bcast } = mkPlatform();
  m.start();
  const out = [];
  const step = (label, fn) => {
    let r;
    try { r = fn(); } catch (e) { r = { thrown: String(e && e.message) }; }
    out.push([label, r ?? null]);
  };
  step('req', () => m.requestSetupReroll('p0', m.setupRevision));
  step('req2', () => m.requestSetupReroll('p0', m.setupRevision));
  const vote = m.setupVote ? {
    id: m.setupVote.id, voters: m.setupVote.voters.slice(), agreed: [...m.setupVote.agreed],
    remainingMs: m.setupVote.remainingMs,
  } : null;
  step('vote', () => m.voteSetupReroll(m.players.get('p2'), vote.id, true));
  step('voteStale', () => m.voteSetupReroll(m.players.get('p2'), vote.id, true));
  step('rate', () => m.requestSetupReroll('p0', m.setupRevision));
  put('setupvote:flow', { out, vote, ...voteSnap(m, sent, bcast) });
};

const runSetupVoteCancel = () => {
  const { m, sent, bcast } = mkPlatform();
  m.start();
  const out = [];
  const step = (label, fn) => {
    let r;
    try { r = fn(); } catch (e) { r = { thrown: String(e && e.message) }; }
    out.push([label, r ?? null]);
  };
  step('req1', () => m.requestSetupReroll('p0', m.setupRevision));
  const v1 = m.setupVote ? m.setupVote.id : null;
  m.sched.advance(1000);
  step('voteNo', () => m.voteSetupReroll(m.players.get('p2'), v1, false));
  const afterCancel = { deadline: m.deadline, armed: !!m._phaseTimer, vote: m.setupVote ? m.setupVote.id : null };
  step('disconnect', () => { m.onDisconnect('p2'); return null; });
  step('notReady', () => m.requestSetupReroll('p0', m.setupRevision));
  step('reconnect', () => { m.onReconnect('p2'); return null; });
  step('req2', () => m.requestSetupReroll('p0', m.setupRevision));
  const v2 = m.setupVote ? m.setupVote.id : null;
  step('cancelByOther', () => m.cancelSetupReroll('p2', v2));
  step('cancelStale', () => m.cancelSetupReroll('p0', v2));
  put('setupvote:cancel', { out, afterCancel, ...voteSnap(m, sent, bcast) });
};

const runSetupVoteSolo = () => {
  const { m, sent, bcast } = mkPlatform({
    seats: [
      { seat: 0, playerId: 'p0', name: 'P0', isBot: false, connected: true },
      { seat: 1, playerId: 'p1', name: 'P1', isBot: true, connected: true },
    ],
    spectators: [],
  });
  m.start();
  const out = [];
  let r;
  try { r = m.requestSetupReroll('p0', m.setupRevision); } catch (e) { r = { thrown: String(e && e.message) }; }
  out.push(['req', r ?? null]);
  put('setupvote:solo', { out, ...voteSnap(m, sent, bcast) });
};

// 单人暂停（pause 宿主，第 645 批）
const runPauseSolo = () => {
  const { m, sent, bcast } = mkPlatform({
    seats: [{ seat: 0, playerId: 'p0', name: 'P0', isBot: false, connected: true }],
    spectators: [],
    mode: 'solo',
  });
  m.start();
  const out = [];
  const step = (label, fn) => {
    let r;
    try { r = fn(); } catch (e) { r = { thrown: String(e && e.message) }; }
    out.push([label, r ?? null]);
  };
  const p0 = m.players.get('p0');
  step('pauseLobby', () => m.setPause(p0, true));
  m.phase = 'COMBAT';
  step('pauseNoField', () => m.setPause(p0, true));
  step('resumeIdle', () => m.setPause(p0, false));
  m.paused = true; m._pausedAt = m.sched.now(); m.deadline = 26000;
  m.sched.advance(2500);
  step('resume', () => m.setPause(p0, false));
  const afterResume = {
    paused: m.paused, pausedMs: m.pausedMs, deadline: m.deadline, overtimeAt: m.overtimeAt, clock: m._clockNow(),
  };
  m.paused = true; m._pausedAt = m.sched.now();
  m.sched.advance(500);
  step('stopCombat', () => { m._stopClientCombat(); return null; });
  const afterClear = { paused: m.paused, pausedMs: m.pausedMs, clock: m._clockNow(), deadline: m.deadline };
  put('pause:solo', { out, afterResume, afterClear, ...platformSnap(m, sent, bcast, []) });
};

const runPauseCoop = () => {
  const { m, sent, bcast } = mkPlatform();
  m.phase = 'COMBAT';
  const p0 = m.players.get('p0');
  const out = [];
  const step = (label, fn) => {
    let r;
    try { r = fn(); } catch (e) { r = { thrown: String(e && e.message) }; }
    out.push([label, r ?? null]);
  };
  step('pauseCoop', () => m.setPause(p0, true));
  step('resumeCoop', () => m.setPause(p0, false));
  put('pause:coop', { out, ...platformSnap(m, sent, bcast, []) });
};

// 场地记录的宿主读面（clientCombat 第 646 批）：场地时钟 / b.start / 授权人 / 停跑
const runCcFieldHost = () => {
  const { m, sent, bcast } = mkPlatform();
  const f = {
    cc: true, fieldId: 'f1', kind: 'normal', players: ['p0'], battleId: 'b1',
    spec: { timeLimit: 30 }, battle: null, live: true, done: false, mode: 'client', authority: 'p0',
    startAt: 1000, result: null, timeline: null, endGt: null,
    progress: { gt: 0, killed: 0, total: 3, leaks: 0, resolved: null, done: false },
    lastProgressAt: 1000, demoted: new Set(),
  };
  m.fields = [f];
  const elapsed0 = m._fieldElapsed(f);
  m.sched.advance(5000);
  const elapsed1 = m._fieldElapsed(f);
  m.paused = true; m._pausedAt = m.sched.now();
  const elapsedPaused = m._fieldElapsed(f);
  m.paused = false; m._pausedAt = 0;
  const startP = m._startMsg(f, 'p0');
  const startW = m._startMsg(f, 'p0', { watch: true });
  const startSpec = m._startMsg(f, 's1');
  const auth = m._authorityFor(f);
  const authEx = m._authorityFor(f, 'p0');
  m._stopClientCombat();
  put('ccfield:host', {
    elapsed0, elapsed1, elapsedPaused, startP, startW, startSpec, auth, authEx,
    fields: m.fields.map((x) => ({ live: x.live, done: x.done, mode: x.mode, authority: x.authority })),
    ...platformSnap(m, sent, bcast, []),
  });
};

// 意图路由（intents 第 647 批）：确认 / 备战意图 / 表情 / 暂停 / 整帧重发
const runIntentsPrep = () => {
  const { m, sent, bcast } = mkPlatform();
  const p0 = m.players.get('p0');
  p0.funds = 30;
  const out = [];
  const step = (label, fn) => {
    let r;
    try { r = fn(); } catch (e) { r = { thrown: String(e && e.message) }; }
    out.push([label, r ?? null]);
  };
  const pSnap = (p) => ({
    funds: p.funds, pending: p.pendingFunds, ready: p.ready, infoReady: p.infoReady, autoplay: p.autoplay,
    lastEmoteAt: p.lastEmoteAt,
    level: p.shop.level,
    slots: p.shop.slots.map((s) => (s ? { id: s.id, sold: !!s.sold } : null)),
    hand: p.hand.map((x) => (x ? { id: x.id, uid: x.uid, kind: x.kind } : null)),
    temp: p.temp.map((x) => (x ? { id: x.id, uid: x.uid, kind: x.kind } : null)),
    board: [...p.board.keys()],
    stats: { buys: p.stats.buys, sells: p.stats.sells, refreshes: p.stats.refreshes, spent: p.stats.spent },
  });
  step('autoplayOn', () => m.handle('p0', { t: 'g.autoplay', on: true }));
  step('autoplayOff', () => m.handle('p0', { t: 'g.autoplay', on: false }));
  m.phase = 'INFO_CHECK';
  step('infoBadRev', () => m.handle('p0', { t: 'g.infoReady', setupRevision: 9 }));
  step('infoOk', () => m.handle('p0', { t: 'g.infoReady', setupRevision: 0 }));
  step('infoAgain', () => m.handle('p0', { t: 'g.infoReady', setupRevision: 0 }));
  m.phase = 'PREP';
  step('pause', () => m.handle('p0', { t: 'g.pause', on: true }));
  step('buy0', () => m.handle('p0', { t: 'g.buy', slot: 0 }));
  const bought = p0.hand.find((x) => x);
  step('sell', () => m.handle('p0', { t: 'g.sell', uid: bought ? bought.uid : -1 }));
  step('refresh', () => m.handle('p0', { t: 'g.refresh' }));
  step('freeze', () => m.handle('p0', { t: 'g.freeze' }));
  step('levelUp', () => m.handle('p0', { t: 'g.levelUp' }));
  step('ready', () => m.handle('p0', { t: 'g.ready', ready: true }));
  step('publicFull', () => m.handle('p0', { t: 'g.publicFull' }));
  step('emote', () => m.handle('p0', { t: 'g.emote', id: 'autochess_battle_happy' }));
  step('unknown', () => m.handle('p0', { t: 'g.bogus' }));
  put('intents:prep', { out, p0: pSnap(p0), pub: m.publicView(), sent, bcast });
};

// 服务端跑战（clientCombat 宿主，第 648 批）：_runOnServer 一口气跑完 → 战果在场地时钟上释放
const CCRUN_OPTS = {
  seed: 123, kind: 'normal', modeId: 'mode_multi_hard', round: 4, stageId: 'act1autochess_m01',
  rect: { r0: 9, r1: 12, c0: 0, c1: 10 }, timeLimit: 60,
  players: [{ playerId: 'p0', units: [] }],
  spawns: [
    { enemyKey: 'enemy_1422_lrsldr', time: 1, count: 2, routeIndex: 0 },
    { enemyKey: 'enemy_1005_yokai', time: 3, count: 2, routeIndex: 0 },
  ],
  routes: [], flags: {}, enemyOverrides: {}, waveId: 'w1',
};
const runCcRunHost = () => {
  const { m, sent, bcast } = mkPlatform();
  const f = m._ccField({ fieldId: 'n:p0', kind: 'normal', players: ['p0'], opts: CCRUN_OPTS });
  m.fields = [f];
  m._runOnServer(f, 'no-human');
  m.sched.advance(120000);
  const r = f.result || null;
  const perOf = (p) => ({
    perfect: p.perfect, resolved: p.resolved, killed: p.killed, total: p.total,
    killedInTotal: p.killedInTotal, leakedInTotal: p.leakedInTotal, creditedKills: p.creditedKills,
    leaked: p.leaked, unitsEnd: p.unitsEnd, unitStats: p.unitStats,
  });
  put('ccrun:host', {
    phase: m.phase, deadline: m.deadline,
    mode: f.mode, authority: f.authority ?? null, resultSource: f.resultSource ?? null,
    endGt: f.endGt ?? null, done: !!f.done, live: !!f.live,
    doneTimer: f.doneTimer ?? null, sliceTimer: f.sliceTimer ?? null, hasJob: !!f.job,
    takeovers: m.verifyStats.takeovers,
    progressDone: !!f.progress.done,
    progress: f.progress,
    timelineLen: Array.isArray(f.timeline) ? f.timeline.length : null,
    result: r ? {
      time: r.time, reason: r.reason, killed: r.killed, total: r.total, resolved: r.resolved,
      errors: r.errors,
      per: Object.keys(r.perPlayer).sort().map((k) => ({ k, ...perOf(r.perPlayer[k]) })),
    } : null,
    fields: m.fields.map((x) => ({ live: x.live, done: x.done, mode: x.mode, authority: x.authority })),
    sent, bcast,
  });
};

// 战斗收尾（combat 宿主，第 649 批）：_finishCombat 记 lastResults / 层数 / 标记，场地停活，COMBAT_END 排队
const runCcFinishHost = () => {
  const { m, sent, bcast } = mkPlatform();
  m.phase = 'COMBAT';
  const per0 = {
    killed: 2, total: 3, leaked: [], perfect: true,
    layerGains: { bond_arcane: 1 }, coins: 5, damageDealt: 10,
    unitsEnd: [], unitStats: [], resolved: 3, killedInTotal: 2, leakedInTotal: 1,
    creditedKills: 2, marks: { counter: 2 },
  };
  const f = {
    cc: true, fieldId: 'n:p0', kind: 'normal', players: ['p0'], battleId: 'b1',
    spec: { timeLimit: 30 }, battle: null, live: true, done: true, mode: 'server', authority: null,
    startAt: 1000, endGt: 2,
    result: { time: 2, reason: 'cleared', perPlayer: { p0: per0 }, killed: 2, total: 3, resolved: 3, errors: 0 },
    resultSource: 'server', timeline: null,
    progress: { gt: 2, killed: 2, total: 3, leaks: 0, resolved: 3, done: true },
    lastProgressAt: 1000, demoted: new Set(),
  };
  m.fields = [f];
  m._finishCombat((x) => x.result);
  const p0 = m.players.get('p0');
  put('ccfinish:host', {
    phase: m.phase, deadline: m.deadline,
    lastResults: [...m.lastResults.entries()].sort((a, b) => (a[0] < b[0] ? -1 : 1)),
    pending: p0.pendingLayerGains ?? null,
    marks: p0.marks ?? null,
    simErrors: m.simErrors,
    simErrorLog: [...m.simErrorLog.entries()].sort((a, b) => (a[0] < b[0] ? -1 : 1)),
    live: m.fields.map((x) => x.live),
    sent, bcast,
  });
};
// 回合结算（settle 宿主，第 650 批）：COMBAT_END 之后没有联防计划 → settle(null, null)
const runCcSettleHost = () => {
  const { m, sent, bcast } = mkPlatform();
  m.phase = 'COMBAT';
  for (const p of m.order) p.lp = 10;
  const per0 = {
    killed: 2, total: 3, leaked: [], perfect: true,
    layerGains: { bond_arcane: 1 }, coins: 5, damageDealt: 10,
    unitsEnd: [], unitStats: [], resolved: 3, killedInTotal: 2, leakedInTotal: 1,
    creditedKills: 2,
  };
  const f = {
    cc: true, fieldId: 'n:p0', kind: 'normal', players: ['p0'], battleId: 'b1',
    spec: { timeLimit: 30 }, battle: null, live: true, done: true, mode: 'server', authority: null,
    startAt: 1000, endGt: 2,
    result: { time: 2, reason: 'cleared', perPlayer: { p0: per0 }, killed: 2, total: 3, resolved: 3, errors: 0 },
    resultSource: 'server', timeline: null,
    progress: { gt: 2, killed: 2, total: 3, leaks: 0, resolved: 3, done: true },
    lastProgressAt: 1000, demoted: new Set(),
  };
  m.fields = [f];
  m._finishCombat((x) => x.result);
  m.sched.advance(1500);
  const players = m.order.map((p) => ({
    id: p.playerId, alive: p.alive, lp: p.lp, pendingFunds: p.pendingFunds,
    creditedKills: p.creditedKills,
    layers: Object.fromEntries(Object.entries(p.layers).sort((a, b) => (a[0] < b[0] ? -1 : 1))),
    stats: {
      lpLost: p.stats.lpLost, leaks: p.stats.leaks, kills: p.stats.kills,
      dmgDealt: p.stats.dmgDealt, fundsGained: p.stats.fundsGained, perfectRounds: p.stats.perfectRounds,
    },
  }));
  put('ccsettle:host', {
    phase: m.phase, deadline: m.deadline, unite: m.uniteResultView ?? null,
    fields: m.fields.length, fieldsLen: m.fields.length, players, sent, bcast,
  });
};
// 联防开场（unitePhase 宿主，第 651 批）：_afterCombat → planUnite → _startUniteClient（cc 场地 + b.start）
const runCcUniteHost = () => {
  const { m, sent, bcast } = mkPlatform();
  m.phase = 'COMBAT';
  m.lastResults.set('p0', {
    killed: 0, total: 1, leaked: [{ enemyKey: 'enemy_1422_lrsldr', counted: true, lpr: 1 }],
    perfect: false, layerGains: {}, coins: 0, damageDealt: 0, unitsEnd: [], unitStats: [],
  });
  m.lastResults.set('p2', {
    killed: 1, total: 1, leaked: [], perfect: true, layerGains: {}, coins: 0, damageDealt: 0,
    unitsEnd: [], unitStats: [],
  });
  m._afterCombat();
  const plan = m.unitePlan;
  put('ccunite:host', {
    phase: m.phase, deadline: m.deadline,
    plan: plan ? {
      helpers: plan.helpers.map((p) => p.playerId), leakers: plan.leakers.map((p) => p.playerId),
      leaked: plan.leaked, notReentered: Object.fromEntries(plan.notReentered),
    } : null,
    fields: m.fields.map((f) => ({
      fieldId: f.fieldId, kind: f.kind, players: f.players, mode: f.mode ?? null,
      authority: f.authority ?? null, live: !!f.live, hasSpec: !!f.spec, battleId: f.battleId ?? null,
    })),
    watchers: [...m.watchers.entries()],
    sent, bcast,
  });
};
// 回合开始 / 进休整期（phases.js + prep.js 宿主，第 652 批）：startRound(1) → 2 秒后 enterPrep
const runRoundHost = () => {
  const sent = [];
  const bcast = [];
  const m = new Match({
    seats: [
      { seat: 0, playerId: 'p0', name: 'P0', isBot: false, connected: true },
      { seat: 1, playerId: 'p1', name: 'P1', isBot: false, connected: true },
      { seat: 2, playerId: 'p2', name: 'P2', isBot: false, connected: true },
    ],
    spectators: ['s1'], mode: 'coop', difficulty: 'NORMAL',
    send: (id, msg) => { sent.push({ id, msg }); return true; },
    broadcast: (msg) => bcast.push(msg),
    onEnd: noop,
    data: DATA, seed: 777, now: () => 1000,
    scheduler: new VirtualScheduler({ start: 1000 }),
  });
  m.startRound(1);
  const wave = m.wave;
  const afterStart = {
    phase: m.phase, round: m.round, deadline: m.deadline,
    wave: wave ? {
      templateId: wave.templateId, timeLimit: wave.timeLimit,
      spawnLen: wave.spawns.length, routeLen: wave.routes.length,
      spawns: wave.spawns.map((s) => ({ k: s.enemyKey, t: s.time, c: s.count })),
    } : null,
    fields: m.fields.length,
    players: m.order.map((p) => ({
      id: p.playerId, funds: p.funds, shopLevel: p.shop.level,
      hand: p.hand.filter(Boolean).length, support: p.supportGranted,
    })),
    pub: m.publicView(), sent: sent.slice(), bcast: bcast.slice(),
  };
  m.sched.advance(2000);
  put('round:host', {
    _wave: wave ? { templateId: wave.templateId, pick: wave.pick, spawns: wave.spawns } : null,
    afterStart,
    prep: {
      phase: m.phase, deadline: m.deadline,
      ready: m.order.map((p) => p.ready),
      sent, bcast,
    },
  });
};
// 机器人整备（bot.js 宿主，第 653 批）：enterPrep 之后 scheduleBotPrep → BotPrep 同步跑完
const runPrepBotHost = () => {
  const sent = [];
  const bcast = [];
  const m = new Match({
    seats: [
      { seat: 0, playerId: 'p0', name: 'P0', isBot: false, connected: true },
      { seat: 1, playerId: 'p1', name: 'P1', isBot: true, connected: true },
      { seat: 2, playerId: 'p2', name: 'P2', isBot: false, connected: true },
    ],
    mode: 'coop', difficulty: 'NORMAL',
    send: (id, msg) => { sent.push({ id, msg }); return true; },
    broadcast: (msg) => bcast.push(msg),
    onEnd: noop,
    data: DATA, seed: 777, now: () => 1000,
    scheduler: new VirtualScheduler({ start: 1000 }),
  });
  m.startRound(1);
  m.sched.advance(2000);
  m.sched.advance(3000);
  const p1 = m.players.get('p1');
  put('prepBot:host', {
    phase: m.phase, round: m.round, deadline: m.deadline,
    bot: {
      ready: p1.ready, funds: p1.funds, level: p1.shop.level,
      hand: p1.hand.filter(Boolean).map((x) => ({ id: x.id, uid: x.uid, kind: x.kind })),
      board: [...p1.board.keys()],
      tempLen: p1.temp.filter(Boolean).length,
      stats: {
        buys: p1.stats.buys, sells: p1.stats.sells, refreshes: p1.stats.refreshes, spent: p1.stats.spent,
      },
      bonds: [...(p1.bonds.keys ? p1.bonds.keys() : Object.keys(p1.bonds))].sort(),
    },
    sent, bcast,
  });
};
// 策略起草（phases.js 宿主，第 654 批）：INFO_CHECK → BAND_DRAFT（亮选 / 挑 / 放弃 / AI 席位）→ BATTLE_CHECK
const mkDraft = () => {
  const sent = [];
  const bcast = [];
  const m = new Match({
    seats: [
      { seat: 0, playerId: 'p0', name: 'P0', isBot: false, connected: true },
      { seat: 1, playerId: 'p1', name: 'P1', isBot: false, connected: true },
      { seat: 2, playerId: 'p2', name: 'P2', isBot: true, connected: true },
    ],
    mode: 'coop', difficulty: 'NORMAL', aiPicksLast: true,
    send: (id, msg) => { sent.push({ id, msg }); return true; },
    broadcast: (msg) => { bcast.push(msg); },
    onEnd: noop,
    data: DATA, seed: 4242, now: () => 1000,
    scheduler: new VirtualScheduler({ start: 1000 }),
  });
  return { m, sent, bcast };
};
const draftStateSnap = (m) => {
  const d = m.draft;
  return d ? {
    order: d.order.slice(), idx: d.idx, turn: m.draftTurn(),
    picks: Object.fromEntries(Object.entries(d.picks).sort()),
    skipsLeft: Object.fromEntries(Object.entries(d.skipsLeft).sort()),
    turnDeadline: d.turnDeadline, untimed: d.untimed,
    focus: d.focus instanceof Map ? [...d.focus.entries()].sort() : null,
  } : null;
};
const draftSnap = (m) => ({
  phase: m.phase, deadline: m.deadline, turnToken: m._turnToken,
  draft: draftStateSnap(m),
  bands: m.order.map((p) => ({ id: p.playerId, band: p.bandId ?? null, lp: p.lp })),
  pubDraft: m.publicView().draft ?? null,
});
const toDraft = (m) => {
  m.start();
  m.handle('p0', { t: 'g.infoReady', setupRevision: 0 });
  m.handle('p1', { t: 'g.infoReady', setupRevision: 0 });
  m.sched.advance(0);
};
const runBandDraftHost = () => {
  const { m, sent, bcast } = mkDraft();
  const out = [];
  const step = (label, fn) => {
    let r;
    try { r = fn(); } catch (e) { r = { thrown: String(e && e.message) }; }
    out.push([label, r ?? null]);
  };
  const ids = m.gd.bandIds();
  toDraft(m);
  const start = draftSnap(m);
  const t0 = m.draftTurn();
  const other = m.order.find((p) => p.playerId !== t0).playerId;
  step('focus', () => m.handle(t0, { t: 'g.bandFocus', bandId: ids[2] ?? ids[0] }));
  step('focusBad', () => m.handle(t0, { t: 'g.bandFocus', bandId: 'nope' }));
  step('notTurn', () => m.handle(other, { t: 'g.band', bandId: ids[1] }));
  step('badBand', () => m.handle(t0, { t: 'g.band', bandId: 'nope' }));
  step('pick', () => m.handle(t0, { t: 'g.band', bandId: ids[1] }));
  const afterPick = draftSnap(m);
  const t1 = m.draftTurn();
  step('skip', () => m.handle(t1, { t: 'g.bandSkip' }));
  const afterSkip = draftSnap(m);
  // 轮到 AI 席位时先让它挑，再让下一位真人挑完
  m.sched.advance(0);
  const afterBot = draftSnap(m);
  const t2 = m.draftTurn();
  const takenNow = new Set(Object.values(m.draft.picks));
  const pick2 = ids.find((x) => !takenNow.has(x)) ?? ids[0];
  if (t2 && !m.players.get(t2).isBot)
    step('pick2', () => m.handle(t2, { t: 'g.band', bandId: pick2 }));
  m.sched.advance(0);
  const done = draftSnap(m);
  put('bandDraft:host', {
    start, afterPick, afterSkip, afterBot, done, out,
    sentLen: sent.length, bcastLen: bcast.length,
  });
};
const runBandDraftTimeout = () => {
  const { m, sent, bcast } = mkDraft();
  toDraft(m);
  const ids = m.gd.bandIds();
  const start = draftSnap(m);
  const t0 = m.draftTurn();
  m.handle(t0, { t: 'g.bandFocus', bandId: ids[2] ?? ids[0] });
  m.sched.advance(50000);
  const afterT0 = draftSnap(m);
  m.sched.advance(50000);
  const afterT1 = draftSnap(m);
  m.sched.advance(0);
  const afterBot = draftSnap(m);
  m.sched.advance(0);
  const done = draftSnap(m);
  put('bandDraft:timeout', {
    start, afterT0, afterT1, afterBot, done,
    sentLen: sent.length, bcastLen: bcast.length,
  });
};
const runBandDraftQuit = () => {
  const { m, sent, bcast } = mkDraft();
  toDraft(m);
  const start = draftSnap(m);
  const t0 = m.draftTurn();
  m.onLeave(t0);
  const afterQuit = draftSnap(m);
  put('bandDraft:quit', { start, afterQuit, sentLen: sent.length, bcastLen: bcast.length });
};
// 机变草稿（spDraft.js 宿主，第 656 批）：enterSpDraft → 挑卡（真人 / AI 席位）→ 收尾进休整期
const spSnap = (m) => ({
  phase: m.phase, deadline: m.deadline,
  sp: m.sp ? {
    family: m.sp.family ?? null, name: m.sp.name ?? null, desc: m.sp.desc ?? null,
    eventId: m.sp.eventId ?? null,
    order: m.sp.order.slice(), idx: m.sp.idx, turn: m.spTurn(),
    picks: Object.fromEntries(Object.entries(m.sp.picks).sort()),
    taken: Object.fromEntries(Object.entries(m.sp.taken).sort()),
    untimed: m.sp.untimed, turnDeadline: m.sp.turnDeadline,
    cards: m.sp.cards.map((c) => ({ idx: c.idx, id: c.id ?? null, kind: c.kind ?? null })),
  } : null,
  pubSp: m.publicView().sp ?? null,
});
const runSpDraftHost = () => {
  const sent = [];
  const bcast = [];
  const m = new Match({
    seats: [
      { seat: 0, playerId: 'p0', name: 'P0', isBot: false, connected: true },
      { seat: 1, playerId: 'p1', name: 'P1', isBot: false, connected: true },
      { seat: 2, playerId: 'p2', name: 'P2', isBot: true, connected: true },
    ],
    mode: 'coop', difficulty: 'NORMAL', aiPicksLast: true,
    send: (id, msg) => { sent.push({ id, msg }); return true; },
    broadcast: (msg) => { bcast.push(msg); },
    onEnd: noop, data: DATA, seed: 4242, now: () => 1000,
    scheduler: new VirtualScheduler({ start: 1000 }),
  });
  const out = [];
  const step = (label, fn) => {
    let r;
    try { r = fn(); } catch (e) { r = { thrown: String(e && e.message) }; }
    out.push([label, r ?? null]);
  };
  const avail = () => (m.sp ? m.sp.cards.filter((c) => m.spCardAvailable(c)).map((c) => c.idx) : []);
  m.enterSpDraft();
  const start = spSnap(m);
  const t0 = m.spTurn();
  const other = m.order.find((p) => p.playerId !== t0).playerId;
  step('notTurn', () => m.handle(other, { t: 'g.choice', idx: avail()[0] }));
  step('badIdx', () => m.handle(t0, { t: 'g.choice', idx: 99 }));
  step('pick0', () => m.handle(t0, { t: 'g.choice', idx: avail()[0] }));
  const afterPick = spSnap(m);
  for (let k = 0; k < 12 && m.phase === 'SP_DRAFT'; k++) {
    const t = m.spTurn();
    if (!t) break;
    if (m.players.get(t).isBot) m.sched.advance(900);
    else m.handle(t, { t: 'g.choice', idx: avail()[0] });
  }
  m.sched.advance(0);
  const done = spSnap(m);
  put('spDraft:host', {
    start, afterPick, done, out,
    sentLen: sent.length, bcastLen: bcast.length,
  });
};
// 休整期收尾（prep.js 宿主，第 657 批）：startRound(1) → PREP → 全员准备 → 排队的 endPrep → 开战
const prepSnap = (m) => ({
  phase: m.phase, deadline: m.deadline, round: m.round,
  ready: m.order.map((p) => ({ id: p.playerId, ready: p.ready })),
  funds: m.order.map((p) => ({
    id: p.playerId, funds: p.funds, pending: p.pendingFunds,
    temp: p.temp.filter(Boolean).length,
  })),
  fields: m.fields.map((f) => ({
    fieldId: f.fieldId, kind: f.kind, players: f.players.slice(),
    live: !!f.live, mode: f.mode ?? null,
  })),
  pub: {
    phase: m.publicView().phase, deadline: m.publicView().deadline,
    fields: m.publicView().fields.length,
  },
});
const runPrepEndHost = () => {
  const sent = [];
  const bcast = [];
  const m = new Match({
    seats: [
      { seat: 0, playerId: 'p0', name: 'P0', isBot: false, connected: true },
      { seat: 1, playerId: 'p1', name: 'P1', isBot: false, connected: true },
      { seat: 2, playerId: 'p2', name: 'P2', isBot: true, connected: true },
    ],
    mode: 'coop', difficulty: 'NORMAL',
    send: (id, msg) => { sent.push({ id, msg }); return true; },
    broadcast: (msg) => { bcast.push(msg); },
    onEnd: noop, data: DATA, seed: 777, now: () => 1000,
    scheduler: new VirtualScheduler({ start: 1000 }),
  });
  const out = [];
  const step = (label, fn) => {
    let r;
    try { r = fn(); } catch (e) { r = { thrown: String(e && e.message) }; }
    out.push([label, r ?? null]);
  };
  m.startRound(1);
  m.sched.advance(2000);
  m.sched.advance(3000);
  const atPrep = prepSnap(m);
  step('ready0', () => m.handle('p0', { t: 'g.ready', ready: true }));
  step('ready1', () => m.handle('p1', { t: 'g.ready', ready: true }));
  const queued = {
    phase: m.phase, deadline: m.deadline,
    ready: m.order.map((p) => (p.ready ? 1 : 0)),
    queued: !!m._prepEndQueued,
  };
  m.sched.advance(0);
  const done = prepSnap(m);
  put('prepEnd:host', {
    atPrep, queued, done, out,
    sentLen: sent.length, bcastLen: bcast.length,
  });
};
// 最终攻势开场（bossRounds.js 宿主，第 658 批）：startFinalAssault(false) → 配对 / 共享血池 / 首领场地 / b.pool
const runFinalAssaultHost = () => {
  const sent = [];
  const bcast = [];
  const m = new Match({
    seats: [
      { seat: 0, playerId: 'p0', name: 'P0', isBot: false, connected: true },
      { seat: 1, playerId: 'p1', name: 'P1', isBot: false, connected: true },
      { seat: 2, playerId: 'p2', name: 'P2', isBot: true, connected: true },
    ],
    mode: 'coop', difficulty: 'NORMAL',
    send: (id, msg) => { sent.push({ id, msg }); return true; },
    broadcast: (msg) => { bcast.push(msg); },
    onEnd: noop, data: DATA, seed: 777, now: () => 1000,
    scheduler: new VirtualScheduler({ start: 1000 }),
  });
  const out = [];
  const step = (label, fn) => {
    let r;
    try { r = fn(); } catch (e) { r = { thrown: String(e && e.message) }; }
    out.push([label, r ?? null]);
  };
  m.round = m.gd.bossRound;
  for (const p of m.order) p.lp = 10;
  m.startFinalAssault(false);
  const pub = m.publicView();
  const snap = {
    phase: m.phase, deadline: m.deadline, overtimeAt: m.overtimeAt, round: m.round,
    teamLp: m.teamLp ?? null,
    pairs: m.bossPairs,
    pool: m.bossPool ? {
      hp: m.bossPool.hp, max: m.bossPool.maxHp,
      by: Object.fromEntries([...m.bossPool.byPlayer.entries()].sort()),
    } : null,
    fields: m.fields.map((f) => ({
      fieldId: f.fieldId, kind: f.kind, players: f.players.slice(),
      live: !!f.live, mode: f.mode ?? null, cc: !!f.cc, hasSpec: !!f.spec,
      authority: f.authority ?? null,
    })),
    pub: {
      phase: pub.phase, bossHp: pub.bossHp ?? null, teamLp: pub.teamLp ?? null,
      fields: pub.fields.length,
    },
    bossClockOn: !!m._bossClockOn, bossStartAt: m._bossStartAt ?? null,
    sentLen: sent.length, bcastLen: bcast.length,
  };
  m.sched.advance(250);
  const afterTick = {
    phase: m.phase, bossClockOn: !!m._bossClockOn, teamLp: m.teamLp ?? null,
    poolHp: m.bossPool ? m.bossPool.hp : null,
    fields: m.fields.map((f) => ({ fieldId: f.fieldId, live: !!f.live, done: !!f.done })),
  };
  step('tick', () => null);
  put('final:host', { snap, afterTick, out });
};
// 首领战客户端战报（reports.js 宿主，第 659 批）：b.progress 记账 / b.result 的可信度与挂起 / 池空收尾
const runBossReportHost = () => {
  const { m, sent, bcast } = mkPlatform();
  const out = [];
  const step = (label, fn) => {
    let r;
    try { r = fn(); } catch (e) { r = { thrown: String(e && e.message) }; }
    out.push([label, r ?? null]);
  };
  m.round = m.gd.bossRound;
  for (const p of m.order) p.lp = 10;
  m.startFinalAssault(false);
  const f = m.fields.find((x) => x.authority);
  const auth = f.authority;
  const other = m.order.find((p) => !p.isBot && p.playerId !== auth).playerId;
  const per = {};
  for (const pid of f.players) {
    per[pid] = {
      killed: 0, total: 0, leaked: [], perfect: true, layerGains: {}, coins: 0,
      damageDealt: 0, bossDamage: 1e9, healingDone: 0, deaths: 0, unitsEnd: [], unitStats: [],
    };
  }
  const cleared = { time: 1, reason: 'cleared', perPlayer: per };
  const snap = () => ({
    phase: m.phase, ended: m.ended, finalEnding: m._finalEnding ?? null,
    teamLp: m.teamLp ?? null,
    pool: m.bossPool ? {
      hp: m.bossPool.hp, max: m.bossPool.maxHp,
      by: Object.fromEntries([...m.bossPool.byPlayer.entries()].sort()),
    } : null,
    fields: m.fields.map((x) => ({
      fieldId: x.fieldId, kind: x.kind, done: !!x.done, live: !!x.live,
      authority: x.authority ?? null, mode: x.mode ?? null,
      bossAcked: x.bossAcked, lpAcked: x.lpAcked, lpReported: x.lpReported ?? null,
      held: x.heldResult ? x.heldResult.reason : null,
      resultReason: x.result ? x.result.reason : null,
      resultSource: x.resultSource ?? null,
      progress: { gt: x.progress.gt, total: x.progress.total, killed: x.progress.killed, resolved: x.progress.resolved },
    })),
    verifyStats: { ...m.verifyStats },
    sentLen: sent.length, bcastLen: bcast.length,
  });
  m.sched.advance(1000);
  const start = snap();
  step('impersonate', () => m.handle(other, {
    t: 'b.progress', battleId: f.battleId, gt: 2, total: 10, killed: 2, resolved: 2,
    bossDmg: 9e8, by: { [other]: 9e8 }, leaks: 1, leaksBy: { [other]: 1 },
  }));
  step('progress', () => m.handle(auth, {
    t: 'b.progress', battleId: f.battleId, gt: 2, total: 10, killed: 2, resolved: 2,
    bossDmg: 1000, by: { [auth]: 1000 }, leaks: 1, leaksBy: { [auth]: 1 },
  }));
  const afterProgress = snap();
  step('resultOther', () => m.handle(other, { t: 'b.result', battleId: f.battleId, result: cleared }));
  step('resultHeld', () => m.handle(auth, { t: 'b.result', battleId: f.battleId, result: cleared }));
  const afterResult = snap();
  step('drain', () => {
    m.bossPool.damage(f.players[0], m.bossPool.hp);
    m._checkFinalEnd();
    return null;
  });
  const afterEnd = snap();
  m.sched.advance(6000);
  const done = snap();
  put('bossReport:host', {
    auth, other, start, afterProgress, afterResult, afterEnd, done, out,
    sentLen: sent.length, bcastLen: bcast.length,
  });
};

// 测试指令（testCommands.js 宿主，第 660 批）：g.test 的门禁 / 限流 / 改值 / 阶段跳转
const runTestHost = () => {
  const { m, sent, bcast } = mkPlatform({ test: true, hostId: 'p0' });
  const p0 = m.players.get('p0');
  const chessId = m.gd.visibleChess[0];
  const itemId = 'chess_item_1_01_e_a';
  const bondId = m.gd.bondIds.find((id) => !m.gd.modeInactiveBonds.has(id));
  const out = [];
  const step = (label, fn) => {
    let r;
    try { r = fn(); } catch (e) { r = { thrown: String(e && e.message) }; }
    out.push([label, r ?? null]);
  };
  const snap = () => ({
    phase: m.phase, deadline: m.deadline, testTimers: m.testTimers,
    held: m._testHeld ? { s: m._testHeld.seconds, silent: !!m._testHeld.silent } : null,
    armed: m._testArmed ? { s: m._testArmed.seconds, silent: !!m._testArmed.silent } : null,
    actions: m.testActions,
    log: m.testLog.map((e) => ({
      seq: e.seq, cmd: e.cmd, ok: !!e.ok, code: e.code ?? null,
      args: e.args ?? null,
    })),
    p0: {
      funds: p0.funds, lp: p0.lp, band: p0.bandId ?? null,
      hand: p0.hand.filter(Boolean).map((x) => ({ kind: x.kind, id: x.id })),
      temp: p0.temp.filter(Boolean).map((x) => ({ kind: x.kind, id: x.id })),
      layers: Object.fromEntries(Object.entries(p0.layers).sort((a, b) => (a[0] < b[0] ? -1 : 1))),
      bonus: Object.fromEntries(Object.entries(p0.bondCountBonus || {}).sort((a, b) => (a[0] < b[0] ? -1 : 1))),
    },
    sentLen: sent.length, bcastLen: bcast.length,
  });
  m.start();
  const start = snap();
  step('bot', () => m.handle('p1', { t: 'g.test', cmd: 'funds', args: { amount: 10 } }));
  step('spec', () => m.handle('s1', { t: 'g.test', cmd: 'funds', args: { amount: 10 } }));
  step('funds', () => m.handle('p0', { t: 'g.test', cmd: 'funds', args: { amount: 10 } }));
  step('chess', () => m.handle('p0', { t: 'g.test', cmd: 'chess', args: { id: chessId } }));
  step('item', () => m.handle('p0', { t: 'g.test', cmd: 'item', args: { id: itemId } }));
  step('lp', () => m.handle('p0', { t: 'g.test', cmd: 'lp', args: { value: 7 } }));
  step('bond', () => m.handle('p0', { t: 'g.test', cmd: 'bond', args: { id: bondId, layers: 2 } }));
  step('badCmd', () => m.handle('p0', { t: 'g.test', cmd: 'nope', args: {} }));
  const afterCmds = snap();
  step('timersOff', () => m.handle('p0', { t: 'g.test', cmd: 'timers', args: { on: false } }));
  const held = snap();
  step('advance', () => m.handle('p0', { t: 'g.test', cmd: 'advance' }));
  const afterAdvance = snap();
  for (let i = 0; i < 8; i++)
    step('rate' + i, () => m.handle('p0', { t: 'g.test', cmd: 'funds', args: { amount: 10 } }));
  const done = snap();
  put('test:host', {
    start, afterCmds, held, afterAdvance, done, out,
    sentLen: sent.length, bcastLen: bcast.length,
  });
};

// 属性预览（intents.js `unitStats` 宿主，第 661 批）：g.unitStats 的预览战斗 → m.unitStats 推送
const runUnitStatsHost = () => {
  const { m, sent, bcast } = mkPlatform();
  const out = [];
  const step = (label, fn) => {
    let r;
    try { r = fn(); } catch (e) { r = { thrown: String(e && e.message) }; }
    out.push([label, r ?? null]);
  };
  const p1 = m.players.get('p1');
  step('early', () => m.unitStats(p1, 3));
  m.startRound(1);
  m.sched.advance(2000);
  m.sched.advance(3000);
  step('ok', () => m.unitStats(p1, 7));
  step('cached', () => m.unitStats(p1));
  step('emptyBoard', () => m.unitStats(m.players.get('p0'), 8));
  put('unitStats:host', {
    phase: m.phase, round: m.round,
    sent, out,
    sentLen: sent.length, bcastLen: bcast.length,
  });
};

// 委托演练（rehearsal.js 宿主，第 662 批）：b.rehearsal → 宿主回答 / 宿主迁移接管
const rehearseSnap = (m, sent, bcast) => ({
  phase: m.phase, round: m.round,
  tasks: [...m._rehearsalTasks.values()].map((t) => ({
    id: t.id, exec: t.executor, pending: !!t.job.pending, done: !!t.job.done,
    inputs: t.job.inputs ? t.job.inputs.length : 0, plans: t.job.plans.length,
  })),
  stats: { ...m.rehearsalStats },
  ready: m.order.map((p) => ({ id: p.playerId, ready: p.ready })),
  board: [...m.players.get('p1').board.keys()].sort(),
  rehFrames: sent.filter((x) => x.msg.t === 'b.rehearsal').map((x) => ({
    to: x.id, taskId: x.msg.taskId, playerId: x.msg.playerId, cap: x.msg.cap,
    specs: x.msg.specs.length,
  })),
  cancelFrames: sent.filter((x) => x.msg.t === 'b.rehearsalCancel').map((x) => ({
    to: x.id, taskId: x.msg.taskId,
  })),
  sentLen: sent.length, bcastLen: bcast.length,
});
const mkRehearsal = () => mkPlatform({
  hostId: 'p0', botRehearsalDelegate: true, botRehearsalDelegateMs: 3000,
});
const runRehearsalHost = () => {
  const { m, sent, bcast } = mkRehearsal();
  const out = [];
  const step = (label, fn) => {
    let r;
    try { r = fn(); } catch (e) { r = { thrown: String(e && e.message) }; }
    out.push([label, r ?? null]);
  };
  m.startRound(1);
  m.sched.advance(2000);
  m.sched.advance(3000);
  const pending = rehearseSnap(m, sent, bcast);
  const task = [...m._rehearsalTasks.values()][0];
  step('answer', () => m.handle('p0', {
    t: 'b.rehearsalResult', taskId: task.id,
    choice: Math.min(1, (task.job.inputs ? task.job.inputs.length : 1) - 1),
  }));
  const done = rehearseSnap(m, sent, bcast);
  put('rehearsal:host', { pending, done, out });
};
const runRehearsalTakeover = () => {
  const { m, sent, bcast } = mkRehearsal();
  const out = [];
  const step = (label, fn) => {
    let r;
    try { r = fn(); } catch (e) { r = { thrown: String(e && e.message) }; }
    out.push([label, r ?? null]);
  };
  m.startRound(1);
  m.sched.advance(2000);
  m.sched.advance(3000);
  const pending = rehearseSnap(m, sent, bcast);
  step('setHost', () => { m.setHost('p2'); return null; });
  const afterHost = rehearseSnap(m, sent, bcast);
  m.sched.advance(0);
  const done = rehearseSnap(m, sent, bcast);
  put('rehearsal:takeover', { pending, afterHost, done, out });
};

// 开发者面板（intents.js `devEdit` 宿主，第 663 批）：g.dev 的门禁 / 旧形状 funds / action 化改值
const runDevHost = () => {
  const { m, sent, bcast } = mkPlatform({ dev: true });
  const p0 = m.players.get('p0');
  const chessId = m.gd.visibleChess[0];
  const itemId = 'chess_item_1_01_e_a';
  const bondId = m.gd.bondIds.find((id) => !m.gd.modeInactiveBonds.has(id));
  const bandId = m.gd.bandIds()[0];
  const enemyKey = Object.keys(DATA.enemies)[0];
  const bossId = Object.keys(DATA.bosses)[0];
  const stageId = Object.keys(DATA.stages).find((id) => id !== m.stageId) ?? m.stageId;
  const out = [];
  const step = (label, fn) => {
    let r;
    try { r = fn(); } catch (e) { r = { thrown: String(e && e.message) }; }
    out.push([label, r ?? null]);
  };
  const snap = () => ({
    phase: m.phase, round: m.round, dev: m.dev, stageId: m.stageId,
    devRoundKind: m.devRoundKind ?? null,
    bossId: m.bossId ?? null, hiddenBossId: m.hiddenBossId ?? null,
    extra: m.devExtraEnemies.map((e) => ({
      enemyKey: e.enemyKey, time: e.time, count: e.count, interval: e.interval, routeIndex: e.routeIndex,
    })),
    enemyOv: Object.keys(m.devEnemyOverrides).sort(),
    bossOv: Object.keys(m.devBossOverrides).sort(),
    shopOverride: m.gd.shopSlotOverride ?? null,
    bossPairs: m.bossPairs ?? null,
    bossWaves: m.bossWaves ? m.bossWaves.length : null,
    p0: {
      funds: p0.funds, lp: p0.lp, band: p0.bandId ?? null, level: p0.shop.level,
      hand: p0.hand.filter(Boolean).map((x) => ({ kind: x.kind, id: x.id })),
      temp: p0.temp.filter(Boolean).map((x) => ({ kind: x.kind, id: x.id })),
      layers: Object.fromEntries(Object.entries(p0.layers).sort((a, b) => (a[0] < b[0] ? -1 : 1))),
      devExt: Object.fromEntries([...p0.hand, ...p0.temp]
        .filter((x) => x && x.meta && x.meta.data && x.meta.data.devExt)
        .map((x) => [x.id, x.meta.data.devExt])),
    },
    toasts: sent.filter((x) => x.msg.t === 'm.toast').map((x) => ({
      to: x.id, kind: x.msg.kind, msgid: x.msg.msgid ?? null, text: x.msg.text ?? null,
    })),
    sentLen: sent.length, bcastLen: bcast.length,
  });
  m.start();
  const start = snap();
  step('bad', () => m.handle('p0', { t: 'g.dev', action: 'nope' }));
  step('fundsZero', () => m.handle('p0', { t: 'g.dev', action: 'funds', funds: 0 }));
  step('fundsFrac', () => m.handle('p0', { t: 'g.dev', action: 'funds', funds: 2.5 }));
  step('funds', () => m.handle('p0', { t: 'g.dev', action: 'funds', funds: 25 }));
  step('legacyFunds', () => m.handle('p0', { t: 'g.dev', funds: 5 }));
  const afterFunds = snap();
  step('lpBad', () => m.handle('p0', { t: 'g.dev', action: 'lp', lp: 'x' }));
  step('lp', () => m.handle('p0', { t: 'g.dev', action: 'lp', lp: 120 }));
  step('lpLow', () => m.handle('p0', { t: 'g.dev', action: 'lp', lp: -3 }));
  step('shopLevelBad', () => m.handle('p0', { t: 'g.dev', action: 'shopLevel', shopLevel: 'x' }));
  step('shopLevel', () => m.handle('p0', { t: 'g.dev', action: 'shopLevel', shopLevel: 99 }));
  step('shopSlotsBad', () => m.handle('p0', { t: 'g.dev', action: 'shopSlots' }));
  step('shopSlots', () => m.handle('p0', { t: 'g.dev', action: 'shopSlots', chessSlots: 5, itemSlots: 2 }));
  step('layersBad', () => m.handle('p0', { t: 'g.dev', action: 'layers', bondId: 5, layers: 2 }));
  step('layers', () => m.handle('p0', { t: 'g.dev', action: 'layers', bondId, layers: 3 }));
  step('bandBad', () => m.handle('p0', { t: 'g.dev', action: 'band', bandId: 'nope' }));
  step('band', () => m.handle('p0', { t: 'g.dev', action: 'band', bandId }));
  step('itemBad', () => m.handle('p0', { t: 'g.dev', action: 'item', itemId: 'nope' }));
  step('item', () => m.handle('p0', { t: 'g.dev', action: 'item', itemId }));
  step('chessBad', () => m.handle('p0', { t: 'g.dev', action: 'grantChess', chessId: 'nope' }));
  step('chess', () => m.handle('p0', {
    t: 'g.dev', action: 'grantChess', chessId, overrides: { atk: 5, hp: 99 },
  }));
  step('enemyBad', () => m.handle('p0', { t: 'g.dev', action: 'spawnEnemy', enemyKey: 'nope' }));
  step('enemy1', () => m.handle('p0', {
    t: 'g.dev', action: 'spawnEnemy', enemyKey, count: 2, overrides: { atk: 3 },
  }));
  step('enemy2', () => m.handle('p0', { t: 'g.dev', action: 'spawnEnemy', enemyKey, routeIndex: 1 }));
  step('enemyOverride', () => m.handle('p0', {
    t: 'g.dev', action: 'enemyOverride', enemyKey, overrides: { atk: 7 },
  }));
  step('roundKindBad', () => m.handle('p0', { t: 'g.dev', action: 'roundKind', kind: 'x' }));
  step('roundKind', () => m.handle('p0', { t: 'g.dev', action: 'roundKind', kind: 'boss' }));
  step('stageBad', () => m.handle('p0', { t: 'g.dev', action: 'stage', stageId: 'nope' }));
  step('stage', () => m.handle('p0', { t: 'g.dev', action: 'stage', stageId }));
  step('bossBad', () => m.handle('p0', { t: 'g.dev', action: 'boss', bossId: 'nope' }));
  step('boss', () => m.handle('p0', {
    t: 'g.dev', action: 'boss', bossId, overrides: { stats: { maxHp: 654 } },
  }));
  m.round = m.gd.bossRound;
  step('bossNow', () => m.handle('p0', { t: 'g.dev', action: 'boss', bossId }));
  const done = snap();
  put('dev:host', { start, afterFunds, done, out });
};

// 100 席联防变体（unitePhase.js 宿主，第 664 批）：startUnite(plans) → 每队一块 cc 场地 → 收尾
const runUniteVariantHost = () => {
  const { m, sent, bcast } = mkPlatform({ seats: seatsOf(6, 6), seed: 4242 });
  const p = (id) => m.players.get(id);
  const planOf = (squad, helpers, leaker) => ({
    squad, helpers: helpers.map(p), leakers: [p(leaker)],
    leaked: [{
      enemyKey: 'enemy_1422_lrsldr', sourcePlayerId: leaker, counted: true, lpr: 1, count: 1, time: 0,
    }],
    notReentered: new Map(),
  });
  const plans = [planOf(0, ['p0', 'p1'], 'p2'), planOf(1, ['p3', 'p4'], 'p5')];
  const snap = () => ({
    phase: m.phase, uniteRound: m.uniteRound, token: m._uniteToken, relayToken: m._relayToken,
    handoff: m._uniteHandoff ? m._uniteHandoff.length : null,
    plans: m.unitePlans ? m.unitePlans.length : null,
    union: m.unitePlan ? {
      helpers: m.unitePlan.helpers.map((x) => x.playerId),
      leakers: m.unitePlan.leakers.map((x) => x.playerId),
      leaked: m.unitePlan.leaked.map((l) => l.enemyKey),
    } : null,
    deadline: m.deadline,
    fields: m.fields.map((f) => ({
      id: f.fieldId, kind: f.kind, players: f.players, live: !!f.live, cc: !!f.cc,
    })),
    watchers: [...m.watchers.entries()].sort((a, b) => (a[0] < b[0] ? -1 : 1)),
    starts: sent.filter((x) => x.msg.t === 'b.start').map((x) => ({
      to: x.id, fieldId: x.msg.fieldId, kind: x.msg.kind, watch: !!x.msg.watch,
      authoritative: !!x.msg.authoritative,
    })),
    sentLen: sent.length, bcastLen: bcast.length,
  });
  const out = [];
  const step = (label, fn) => {
    let r;
    try { r = fn(); } catch (e) { r = { thrown: String(e && e.message) }; }
    out.push([label, r ?? null]);
  };
  step('start', () => { m.startUnite(plans); return null; });
  const started = snap();
  for (const f of m.fields) f.result = { synthetic: true, perPlayer: {} };
  step('finish', () => { m._finishUniteClient(); return null; });
  const done = snap();
  put('unite:variantHost', { started, done, out });
};

// 规则审计（audit.js 宿主，第 665 批）：attachAudit → 阶段 / 备战处理器钩子 → 违规与抽签直方图
const runAuditHost = () => {
  const { m, sent, bcast } = mkPlatform({ spectators: [] });
  const audit = attachAudit(m, { invariants: false });
  const p0 = m.players.get('p0');
  const out = [];
  const step = (label, fn) => {
    let r;
    try { r = fn(); } catch (e) { r = { thrown: String(e && e.message) }; }
    out.push([label, r ?? null]);
  };
  m.start();
  step('band', () => m.enterBandDraft());
  step('battleCheck', () => m.enterBattleCheck());
  step('round', () => m.startRound(1));
  m.phase = 'PREP';
  step('buy', () => m.handle('p0', { t: 'g.buy', slot: 0 }));
  const bought = p0.hand.find(Boolean);
  step('sell', () => m.handle('p0', { t: 'g.sell', uid: bought ? bought.uid : -1 }));
  step('refresh', () => m.handle('p0', { t: 'g.refresh' }));
  step('levelUp', () => m.handle('p0', { t: 'g.levelUp' }));
  step('merges', () => {
    const id = m.gd.visibleChess[0];
    for (let i = 0; i < 3; i++) p0.acquireChess(id, { source: 'test', silent: true });
    return null;
  });
  step('ready', () => m.handle('p0', { t: 'g.ready', ready: true }));
  put('audit:host', {
    checks: audit.checks, phases: audit.phases, violations: audit.violations, odds: audit.odds,
    out, sentLen: sent.length, bcastLen: bcast.length,
  });
};

run('coop', {});
run('mixed', {
  seats: [
    { seat: 0, playerId: 'p0', name: 'P0', isBot: false, connected: true, team: 2,
      loadout: { chess_char_1_01_a: { skill: 1, module: 'none' } }, ops: { chess_char_1_01_a: { potential: 4, cultivate: 1 } },
      notOwned: ['chess_char_5_01_a'], support: ['chess_char_1_01_a'], diy: {} },
    { seat: 1, playerId: 'p1', name: 'P1', isBot: true, connected: true },
    { seat: 3, playerId: 'p2', name: 'P2', isBot: false, connected: false,
      skins: {}, conflict: {}, notOwned: ['nope'] },
  ],
  spectators: ['s1', 's2'], seed: 909,
});
run('variant', {
  seats: seatsOf(5, 3), seatCap: 20, seed: 4242, aiPicksLast: true, matchNo: 3, timerScale: 2,
});
// 0.4 起部分宿主子系统（开发者面板 / 重构 / 演练……）已被删除：缺失的段直接跳过，基线只保留能跑的用例。
const HOSTS = [
  ['offers', runOffers], ['dispatch', runDispatch], ['platformStart', runPlatformStart],
  ['platformError', runPlatformError], ['platformGates', runPlatformGates],
  ['setupVoteFlow', runSetupVoteFlow], ['setupVoteCancel', runSetupVoteCancel],
  ['setupVoteSolo', runSetupVoteSolo], ['pauseSolo', runPauseSolo], ['pauseCoop', runPauseCoop],
  ['ccFieldHost', runCcFieldHost], ['intentsPrep', runIntentsPrep], ['ccRunHost', runCcRunHost],
  ['ccFinishHost', runCcFinishHost], ['ccSettleHost', runCcSettleHost], ['ccUniteHost', runCcUniteHost],
  ['roundHost', runRoundHost], ['prepBotHost', runPrepBotHost], ['bandDraftHost', runBandDraftHost],
  ['bandDraftTimeout', runBandDraftTimeout], ['bandDraftQuit', runBandDraftQuit],
  ['spDraftHost', runSpDraftHost], ['prepEndHost', runPrepEndHost],
  ['finalAssaultHost', runFinalAssaultHost], ['bossReportHost', runBossReportHost], ['testHost', runTestHost],
  ['unitStatsHost', runUnitStatsHost], ['rehearsalHost', runRehearsalHost], ['rehearsalTakeover', runRehearsalTakeover],
  ['devHost', runDevHost], ['uniteVariantHost', runUniteVariantHost], ['auditHost', runAuditHost],
];
for (const [name, fn] of HOSTS) {
  try { fn(); } catch (e) { console.log('skip ' + name + ': ' + String(e && e.message).slice(0, 120)); }
}

writeFileSync(OUT, JSON.stringify({ items }, null, 1));
console.log('matchsession: ' + items.length + ' items -> ' + OUT);
