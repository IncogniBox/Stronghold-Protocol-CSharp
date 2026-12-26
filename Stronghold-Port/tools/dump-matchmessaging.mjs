// tools/dump-matchmessaging.mjs
//
// server/match/match/messaging.js 对拍（第 636 批）：单播 / 广播 / toast / ticker / 脏标记 / 私有的去重 /
// m.public 的整帧→增量→keepalive / 节流定时器 / 拒绝降级 / 单播整帧。
// 用法：node tools/dump-matchmessaging.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchmessaging.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const M = await import('../reference/app/server/match/match/messaging.js');
const { VirtualScheduler } = await import('../reference/app/server/match/scheduler.js');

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
const put = (name, value) => items.push({ name, want: canon(value) });

const summarize = (frame) => frame && ({
  t: frame.t, delta: !!frame.delta, keys: Object.keys(frame).sort(),
  gone: frame.gone || null, players: frame.players || null, fields: frame.fields || null,
  round: frame.round ?? null, serverNow: frame.serverNow ?? null,
});

const mkHost = () => {
  const host = Object.create(M.MatchMessaging.prototype);
  host.disposed = false;
  host.players = new Map();
  host.spectators = new Map();
  host.sends = [];
  host.bcasts = [];
  host.errors = [];
  host.scouts = [];
  host.sendResult = true;
  host.sendThrows = false;
  host.sendFn = (id, msg) => {
    if (host.sendThrows) throw new Error('socket down');
    host.sends.push([id, msg]);
    return host.sendResult;
  };
  host.broadcastFn = (msg) => host.bcasts.push(msg);
  host.reportError = (label, e) => host.errors.push([label, String((e && e.message) || e)]);
  host.sched = new VirtualScheduler({ start: 1000 });
  host.gd = {
    config: {
      broadcasts: [
        { id: 'shop', type: 'SHOP_LEVEL', text: '商店等级 {0}', priority: 2, params: ['3'] },
        { id: 'shop_hi', type: 'SHOP_LEVEL', text: '商店等级高 {0}', priority: 3, params: ['5'] },
        { id: 'boss', type: 'BOSS_HIT', text: '首领 {0}/{1}', priority: 1 },
      ],
    },
  };
  host.pubView = { phase: 'PREP', round: 1, players: [], fields: [], serverNow: 111 };
  host.publicView = () => host.pubView;
  host.mates = new Map();
  host._bossMateOf = (ps) => (host.mates.has(ps.playerId) ? { mate: host.mates.get(ps.playerId) } : null);
  host._notifyPrepScouts = (ps) => host.scouts.push(ps.playerId);
  host._lastPriv = new Map();
  host.privView = new Map();
  host.privateView = (ps) => host._lastPrivViewOf(ps);
  host._lastPrivViewOf = (ps) => host.privView.get(ps.playerId) || { t: 'm.private', playerId: ps.playerId };
  host._lastPriv = new Map();
  // privateView dedup uses ps._lastPriv (the mixin's field)
  // state fields, as the Match constructor sets them
  host._pubDirty = false;
  host._pubFull = true;
  host._pubPrev = null;
  host._pubFrames = 0;
  host._lastPubJson = '';
  host._lastPubAt = -Infinity;
  host._pubTimer = null;
  host._privDirty = new Set();
  return host;
};

const mkPs = (id, over = {}) => ({
  playerId: id, name: id.toUpperCase(), isBot: false, connected: true, left: false,
  _lastPriv: null, ...over,
});

// ---- 单播 / 广播 -----------------------------------------------------------------------------------
{
  const h = mkHost();
  const human = mkPs('p0'); const bot = mkPs('p1', { isBot: true }); const gone = mkPs('p2', { left: true });
  h.players.set('p0', human); h.players.set('p1', bot); h.players.set('p2', gone);
  const r1 = h.sendTo('p0', { t: 'x' });
  const r2 = h.sendTo('p1', { t: 'x' });
  const r3 = h.sendTo('p2', { t: 'x' });
  const r4 = h.sendTo('nope', { t: 'x' });
  h.sendThrows = true;
  const r5 = h.sendTo('p0', { t: 'x' });
  h.sendThrows = false;
  h.broadcast({ t: 'b' });
  h.disposed = true;
  const r6 = h.sendTo('p0', { t: 'x' });
  h.disposed = false;
  put('send', { r1, r2, r3, r4, r5, r6, sends: h.sends, bcasts: h.bcasts, errors: h.errors });
}

// ---- toast -----------------------------------------------------------------------------------------
{
  const h = mkHost();
  h.players.set('p0', mkPs('p0'));
  h.players.set('p1', mkPs('p1', { connected: false }));
  h.toast(h.players.get('p0'), 'info', '普通提示');
  h.toast(h.players.get('p0'), 'warn', { msgid: '获得{name}', params: { name: { dn: '玛恩纳' }, n: 3, bad: { x: 1 } } });
  h.toast(h.players.get('p1'), 'info', '断线的人收不到');
  h.toast(null, 'info', 'x');
  put('toast', { sends: h.sends });
}

// ---- tickerFor / tickerText ------------------------------------------------------------------------
{
  const h = mkHost();
  h.tickerFor('SHOP_LEVEL', [4], {});
  h.tickerFor('SHOP_LEVEL', [6], { param: '5' });
  h.tickerFor('BOSS_HIT', [250000, 500000], {});
  h.tickerFor('NOPE', [1], {});
  h.players.set('p0', mkPs('p0'));
  h.tickerFor('SHOP_LEVEL', [3], { to: 'p0', playerId: 'p0' });
  h.tickerText('自定义 {0}', 2);
  h.tickerText({ msgid: '【{label}】开始', params: { label: '联盟' } });
  h.tickerText(null);
  h.tickerText('x'.repeat(260), 0);
  put('ticker', {
    bcasts: h.bcasts.map((f) => ({
      t: f.t, id: f.id, type: f.type, priority: f.priority, text: f.text,
      msgid: f.msgid || null, params: f.params || null, args: f.args || null, playerId: f.playerId ?? null,
    })),
    sends: h.sends.map(([id, f]) => [id, f.t, f.type]),
  });
}

// ---- 私有的去重与侦察通知 ---------------------------------------------------------------------------
{
  const h = mkHost();
  const a = mkPs('p0'); const b = mkPs('p1', { isBot: true }); const mate = mkPs('p2');
  a.privateView = () => h.privView.get('p0') || { t: 'm.private', playerId: 'p0' };
  b.privateView = () => ({ t: 'm.private', playerId: 'p1' });
  mate.privateView = () => ({ t: 'm.private', playerId: 'p2' });
  h.players.set('p0', a); h.players.set('p1', b);
  h.mates.set('p0', mate);
  h.privView.set('p0', { t: 'm.private', playerId: 'p0', v: 1 });
  h.markPrivate(a);
  const dirtyAfterMark = [...h._privDirty].map((p) => p.playerId).sort();
  h.flush();
  const first = h.sends.length;
  h.privView.set('p0', { t: 'm.private', playerId: 'p0', v: 1 });
  h._privDirty.add(a);
  h.markPrivate(b);   // bot: 不发 m.private，但仍通知侦察
  h.flush();
  const second = h.sends.map(([id]) => id);
  put('private', {
    dirtyAfterMark, first, second, scouts: h.scouts.slice(), lastPriv: a._lastPriv,
  });
}

// ---- m.public：整帧 + 去重（0.4 没有增量 / keepalive）-------------------------------------------------
{
  const h = mkHost();
  const rows = (n) => [{ playerId: 'p0', seat: 0, lp: n }];
  h.pubView = { phase: 'PREP', round: 1, players: rows(3), fields: [], serverNow: 100 };
  h._maybeSendPublic(false);
  const f1 = summarize(h.bcasts[0]);
  h.sched.advance(100);
  h._maybeSendPublic(false);           // nothing changed → no frame
  const frames2 = h.bcasts.length;
  h.sched.advance(100);
  h.pubView = { phase: 'PREP', round: 2, players: rows(2), fields: [], serverNow: 200 };
  h._maybeSendPublic(false);
  const f3 = summarize(h.bcasts[1]);
  for (let i = 0; i < 31; i++) {
    h.sched.advance(100);
    h.pubView = { phase: 'PREP', round: 10 + i, players: rows(1), fields: [], serverNow: 300 + i };
    h._maybeSendPublic(false);
  }
  const framesAll = h.bcasts.map(summarize);
  h.sched.advance(100);
  h.pubView = { phase: 'PREP', round: 99, players: rows(1), fields: [], serverNow: 999 };
  h._maybeSendPublic(false);
  put('publicFlow', {
    f1, frames2, f3,
    deltaCount: framesAll.filter((f) => f && f.delta).length,
    fullAfter: framesAll.filter((f) => f && !f.delta).length,
    frames: framesAll,
    last: summarize(h.bcasts[h.bcasts.length - 1]),
    errors: h.errors,
  });
}

// ---- 节流：紧接着的第二次只排定时器，到点再发 ------------------------------------------------
{
  const h = mkHost();
  h.pubView = { phase: 'PREP', round: 1, players: [], fields: [], serverNow: 1 };
  h.markPublic();
  h.flush();                      // sends now
  const sentNow = h.bcasts.length;
  h.pubView = { phase: 'PREP', round: 2, players: [], fields: [], serverNow: 2 };
  h.markPublic();
  h.flush();                      // throttled → timer
  const pending = !!h._pubTimer;
  h.sched.advance(100);
  put('throttle', { sentNow, pending, after: h.bcasts.length, frames: h.bcasts.map(summarize) });
}

writeFileSync(OUT, JSON.stringify({ items }, null, 1));
console.log('matchmessaging: ' + items.length + ' items -> ' + OUT);
