// tools/dump-matchoffers.mjs
//
// server/match/match/offers.js 的对拍：声明式插件交互窗口的整条生命周期
// （开窗抽签 / 刷新 / 落袋 / 超时默认 / 法定人数 / 被挡住时的续跑 / 清理）。
// 做法：把 MatchOffers 的原型挂到一个桩对局上（假时钟 + 假定时器 + 桩玩家），
// 按场景重放一串操作，记录事件流与终态；C# 侧用同名 API + 同形桩复算。
// 用法：node tools/dump-matchoffers.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchoffers.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { MatchOffers, OFFER_CLOSED } = await import('../reference/app/server/match/match/offers.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)));
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

// ---- 内容：卡片（每种效果原语至少一张）-------------------------------------------------------------------------
const CARDS = [
  { id: 'c0', name: '资金 5', desc: '+5', icon: 'funds', effect: { funds: 5 } },
  { id: 'c1', name: '资金 7', desc: '+7', icon: 'funds', effect: { funds: 7 } },
  { id: 'c2', name: '延迟 3', desc: '+3 下回合', icon: 'funds', effect: { pendingFunds: 3 } },
  { id: 'c3', name: '刷新 1', desc: '+1 免费刷新', icon: 'refresh', effect: { freeRefresh: 1 } },
  { id: 'c4', name: '盟约 2', desc: '+2 层', icon: 'layers', effect: { layers: { bond: 'yanShip', count: 2 } } },
  { id: 'c5', name: '装备 i1', desc: '获得 i1', icon: 'item', effect: { item: 'i1' } },
  { id: 'c6', name: '干员 chess_a', desc: '获得 chess_a', icon: 'chess', effect: { chess: 'chess_a' } },
  { id: 'c7', name: '自选槽', desc: 'diy', icon: 'chess', effect: { chess: 'chess_diy' } },
  { id: 'c8', name: '自选已开', desc: 'diyFor', icon: 'chess', effect: { chess: 'chess_diy2' } },
  { id: 'c9', name: '坏装备', desc: 'i9', icon: 'item', effect: { item: 'i9' } },
];
const GD_ITEMS = { i1: { id: 'i1' } };
const GD_CHESS = {
  chess_a: { id: 'chess_a' },
  chess_diy: { id: 'chess_diy', isDiy: true },
  chess_diy2: { id: 'chess_diy2', isDiy: true, diyFor: 'p1' },
};

function mkOffer(id, opts = {}) {
  const rounds = opts.rounds || { kind: 'list', rounds: [] };
  return {
    pluginId: opts.pluginId || 'pgA', id, rel: id,
    when: { at: opts.at || ['prep'], rounds },
    rounds, windowSec: opts.windowSec ?? 5, quorum: opts.quorum || 'all',
    onTimeout: opts.onTimeout || 'auto', defer: [], slots: opts.slots ?? 2,
    refresh: opts.refresh === undefined ? null : opts.refresh, shared: null,
    options: { source: 'cards.json' }, cards: opts.cards || CARDS,
  };
}

// ---- 桩对局 ----------------------------------------------------------------------------------------------------
function runScenario(sc) {
  const log = [];
  const clock = { t: 0 };
  const timers = [];
  let timerSeq = 0;
  const gd = { item: (id) => GD_ITEMS[id] || null, chess: (id) => GD_CHESS[id] || null };
  const failItem = (sc.failAcquire && sc.failAcquire.item) || [];
  const failChess = (sc.failAcquire && sc.failAcquire.chess) || [];
  const players = (sc.players || []).map((spec) => {
    const p = {
      playerId: spec.playerId, seat: spec.seat, alive: spec.alive !== false, left: !!spec.left,
      botControlled: !!spec.bot, funds: 0, pendingFunds: 0, layers: {}, items: [], chess: [],
      shop: { freeRefreshes: 0 }, gd,
      addFunds(n, o) { p.funds += n; log.push(['funds', p.playerId, n, o && o.reason]); },
      addLayers(b, n, o) { p.layers[b] = (p.layers[b] || 0) + n; log.push(['layers', p.playerId, b, n, o && o.reason]); },
      acquireItem(id, o) {
        if (failItem.includes(id)) return null;
        p.items.push(id); log.push(['item', p.playerId, id, o && o.source]); return { id };
      },
      acquireChess(id, o) {
        if (failChess.includes(id)) return null;
        p.chess.push(id); log.push(['chess', p.playerId, id, o && o.source]); return { id };
      },
      dirty() { log.push(['dirty', p.playerId]); },
    };
    return p;
  });
  const m = Object.assign(Object.create(MatchOffers.prototype), {
    offers: sc.offers || [], offerSeq: 0, offerWin: [], _offerTimers: new Map(),
    _offerResume: null, _offerResumeTimer: null,
    seed: sc.seed ?? 12345, disposed: false, ended: false,
    sched: { now: () => clock.t },
    scaled(ms) { return Math.max(0, Math.round(ms * 1)); },
    later(ms, fn) { const hh = { id: ++timerSeq, due: clock.t + ms, fn }; timers.push(hh); log.push(['later', hh.id, ms]); return hh; },
    cancel(hh) { if (!hh) return; log.push(['cancel', hh.id]); const i = timers.indexOf(hh); if (i >= 0) timers.splice(i, 1); },
    alivePlayers: () => players.filter((p) => p.alive),
    markPublic: () => log.push(['public']),
    itemPool: { canGain: (id) => (sc.canGain || ['i1']).includes(id) },
    // 0.4 offers._offerBot：botFor(ps).decide?.(…) 不存在时回落到 _offerDefault
    botFor: () => ({}),
  });

  const snap = () => ({
    windows: m.offerWin.map((w) => ({
      id: w.id, seq: w.seq, closed: w.closed, deadline: w.deadline, slots: w.slots,
      picks: [...w.picks.entries()].sort((a, b) => (a[0] < b[0] ? -1 : 1))
        .map(([pid, p]) => [pid, p.idx === undefined ? 'u' : p.idx === null ? 'n' : p.idx, !!p.timeout]),
      refreshUsed: [...w.refreshUsed.entries()].sort((a, b) => (a[0] < b[0] ? -1 : 1)).map(([pid, a]) => [pid, a]),
      options: [...w.options.entries()].sort((a, b) => (a[0] < b[0] ? -1 : 1)).map(([pid, a]) => [pid, a.map((c) => c.id)]),
    })),
    players: players.map((p) => ({
      playerId: p.playerId, funds: p.funds, pending: p.pendingFunds, free: p.shop.freeRefreshes,
      layers: p.layers, items: p.items, chess: p.chess,
    })),
    resume: !!m._offerResume, resumeTimer: !!m._offerResumeTimer, timers: timers.map((t) => t.id),
  });

  const byId = (pid) => players.find((p) => p.playerId === pid);
  for (const op of sc.ops || []) {
    switch (op.op) {
      case 'open': log.push(['open', m.openOfferWindow(op.at, op.round)]); break;
      case 'tick': clock.t += op.ms; break;
      case 'fire': {
        let guard = 0;
        for (;;) {
          const i = timers.findIndex((x) => x.due <= clock.t);
          if (i < 0 || guard++ > 500) break;
          const [hh] = timers.splice(i, 1);
          log.push(['fire', hh.id]);
          hh.fn();
        }
        break;
      }
      case 'view': log.push(['views', m.offerViews()]); break;
      case 'blocking': log.push(['blocking', m.offerBlocking()]); break;
      case 'pick': {
        const identity = op.identity || (op.cardId !== undefined
          ? { pluginId: op.pluginId || 'pgA', seq: op.seq ?? 0, cardId: op.cardId } : null);
        log.push(['pick', op.pid, m.requestOffer(byId(op.pid), op.offer, op.idx, identity)]);
        break;
      }
      case 'refresh': log.push(['refresh', op.pid, m.requestOfferRefresh(byId(op.pid), op.offer, op.idx)]); break;
      case 'changed': m.offersChanged(); log.push(['changed']); break;
      case 'setBot': byId(op.pid).botControlled = op.bot; log.push(['setBot', op.pid, op.bot]); break;
      case 'declared': log.push(['declared', op.at, op.round, m.offersDeclared(op.at, op.round)]); break;
      case 'resume': m._offerResume = () => log.push(['resume']); log.push(['arm']); break;
      case 'dispose': m.offersDispose(); log.push(['dispose']); break;
      case 'state': log.push(['state', snap()]); break;
      default: throw new Error('unknown op ' + op.op);
    }
  }
  return { log, final: snap() };
}

const P3 = [
  { playerId: 'p1', seat: 0 },
  { playerId: 'p2', seat: 1 },
  { playerId: 'p3', seat: 2 },
];

const scenarios = [];
const add = (name, sc) => scenarios.push({ name, ...sc });

add('open-basic', {
  offers: [mkOffer('o1', { refresh: { perSlot: 1 } })],
  players: P3,
  ops: [
    { op: 'open', at: 'prep', round: 1 },
    { op: 'view' },
    { op: 'state' },
    { op: 'blocking' },
    { op: 'tick', ms: 5000 },
    { op: 'fire' },
    { op: 'view' },
    { op: 'blocking' },
    { op: 'state' },
  ],
});

add('picks', {
  offers: [mkOffer('o1', { refresh: { perSlot: 1 } })],
  players: P3,
  ops: [
    { op: 'open', at: 'prep', round: 1 },
    { op: 'pick', pid: 'p1', offer: 'o1', idx: 0 },
    { op: 'pick', pid: 'p1', offer: 'o1', idx: 1 },
    { op: 'pick', pid: 'p3', offer: 'o1', idx: 5 },
    { op: 'pick', pid: 'p3', offer: 'o1', idx: 0, cardId: 'nope' },
    { op: 'pick', pid: 'p2', offer: 'o1', idx: 1 },
    { op: 'view' },
    { op: 'state' },
  ],
});

add('refresh', {
  offers: [mkOffer('o1', { refresh: { perSlot: 1 }, slots: 3 })],
  players: P3,
  ops: [
    { op: 'open', at: 'prep', round: 1 },
    { op: 'refresh', pid: 'p1', offer: 'o1', idx: 0 },
    { op: 'refresh', pid: 'p1', offer: 'o1', idx: 0 },
    { op: 'refresh', pid: 'p2', offer: 'o1', idx: 2 },
    { op: 'refresh', pid: 'p2', offer: 'o1', idx: 2 },
    { op: 'refresh', pid: 'p3', offer: 'o1', idx: 1 },
    { op: 'view' },
    { op: 'state' },
  ],
});

add('refresh-none', {
  offers: [mkOffer('o1', { refresh: null })],
  players: P3,
  ops: [
    { op: 'open', at: 'prep', round: 1 },
    { op: 'refresh', pid: 'p1', offer: 'o1', idx: 0 },
    { op: 'state' },
  ],
});

add('quorum-majority', {
  offers: [mkOffer('o1', { quorum: 'majority', slots: 1 })],
  players: P3,
  ops: [
    { op: 'open', at: 'prep', round: 1 },
    { op: 'pick', pid: 'p1', offer: 'o1', idx: 0 },
    { op: 'view' },
    { op: 'blocking' },
    { op: 'pick', pid: 'p2', offer: 'o1', idx: 0 },
    { op: 'view' },
    { op: 'blocking' },
    { op: 'pick', pid: 'p3', offer: 'o1', idx: 0 },
    { op: 'state' },
  ],
});

add('timeout-auto', {
  offers: [mkOffer('o1', { onTimeout: 'auto' })],
  players: [
    { playerId: 'p1', seat: 0 },
    { playerId: 'p2', seat: 1, bot: true },
    { playerId: 'p3', seat: 2, left: true },
  ],
  ops: [
    { op: 'open', at: 'prep', round: 1 },
    { op: 'view' },
    { op: 'state' },
    { op: 'tick', ms: 5000 },
    { op: 'fire' },
    { op: 'view' },
    { op: 'state' },
  ],
});

add('timeout-skip', {
  offers: [mkOffer('o1', { onTimeout: 'skip' })],
  players: [
    { playerId: 'p1', seat: 0 },
    { playerId: 'p2', seat: 1, bot: true },
  ],
  ops: [
    { op: 'open', at: 'prep', round: 1 },
    { op: 'state' },
    { op: 'tick', ms: 5000 },
    { op: 'fire' },
    { op: 'state' },
  ],
});

add('unavailable', {
  offers: [mkOffer('o1', { slots: 3, cards: [CARDS[9], CARDS[7], CARDS[5]] })],
  players: P3,
  canGain: [],
  ops: [
    { op: 'open', at: 'prep', round: 1 },
    { op: 'view' },
    { op: 'pick', pid: 'p1', offer: 'o1', idx: 0 },
    { op: 'tick', ms: 5000 },
    { op: 'fire' },
    { op: 'state' },
  ],
});

add('acquire-fail', {
  offers: [mkOffer('o1', { slots: 2, onTimeout: 'auto', cards: [CARDS[6], CARDS[5]] })],
  players: P3,
  failAcquire: { chess: ['chess_a'] },
  ops: [
    { op: 'open', at: 'prep', round: 1 },
    { op: 'view' },
    { op: 'tick', ms: 5000 },
    { op: 'fire' },
    { op: 'state' },
  ],
});

add('held-resume', {
  offers: [mkOffer('o1', { quorum: 'all' })],
  players: P3,
  ops: [
    { op: 'resume' },
    { op: 'open', at: 'prep', round: 1 },
    { op: 'blocking' },
    { op: 'pick', pid: 'p1', offer: 'o1', idx: 0 },
    { op: 'state' },
    { op: 'pick', pid: 'p2', offer: 'o1', idx: 1 },
    { op: 'state' },
    { op: 'pick', pid: 'p3', offer: 'o1', idx: 0 },
    { op: 'view' },
    { op: 'blocking' },
    { op: 'state' },
    { op: 'fire' },
    { op: 'state' },
  ],
});

add('rounds-and-declared', {
  offers: [
    mkOffer('o1', { at: ['prep'], rounds: { kind: 'list', rounds: [1] } }),
    mkOffer('o2', { at: ['battleCheck'], rounds: { kind: 'every', every: 2 } }),
  ],
  players: P3,
  ops: [
    { op: 'declared', at: 'prep', round: 1 },
    { op: 'declared', at: 'prep', round: 2 },
    { op: 'declared', at: 'battleCheck', round: 2 },
    { op: 'declared', at: 'battleCheck', round: 3 },
    { op: 'open', at: 'battleCheck', round: 2 },
    { op: 'state' },
    { op: 'open', at: 'prep', round: 2 },
    { op: 'state' },
  ],
});

add('dispose', {
  offers: [mkOffer('o1', { windowSec: 3 })],
  players: P3,
  ops: [
    { op: 'resume' },
    { op: 'open', at: 'prep', round: 1 },
    { op: 'state' },
    { op: 'dispose' },
    { op: 'state' },
    { op: 'blocking' },
    { op: 'pick', pid: 'p1', offer: 'o1', idx: 0 },
  ],
});

add('multiple-windows', {
  offers: [
    mkOffer('o1', { pluginId: 'pgA', windowSec: 6 }),
    mkOffer('o2', { pluginId: 'pgB', windowSec: 4, quorum: 'none' }),
  ],
  players: P3,
  ops: [
    { op: 'open', at: 'prep', round: 1 },
    { op: 'view' },
    { op: 'state' },
    { op: 'pick', pid: 'p1', offer: 'o1', idx: 0, identity: { pluginId: 'pgA', seq: 0 } },
    { op: 'pick', pid: 'p2', offer: 'o1', idx: 1, identity: { pluginId: 'pgB', seq: 0 } },
    { op: 'state' },
    { op: 'tick', ms: 4000 },
    { op: 'fire' },
    { op: 'state' },
    { op: 'tick', ms: 2000 },
    { op: 'fire' },
    { op: 'state' },
  ],
});

// ---- 产出：每个场景一项（事件流 + 终态）-----------------------------------------------------------------------
const items = [];
items.push({ name: 'OFFER_CLOSED', want: canon(OFFER_CLOSED) });
const probes = { scenarios: [] };
for (const sc of scenarios) {
  const result = runScenario(sc);
  items.push({ name: 'scenario.' + sc.name, want: canon(result) });
  probes.scenarios.push({
    name: sc.name, offers: sc.offers, players: sc.players, canGain: sc.canGain,
    failAcquire: sc.failAcquire || null, ops: sc.ops, seed: sc.seed ?? 12345,
  });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchoffers: ' + items.length + ' items -> ' + OUT);
