// tools/dump-matchbotemotes.mjs
//
// server/match/botEmotes.js 的对拍（AI 队友表情反应）。
// 用法：node tools/dump-matchbotemotes.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotemotes.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const B = await import('../reference/app/server/match/botEmotes.js');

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
  if (v instanceof Map) return canon([...v.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)));
  if (v instanceof Set) return canon([...v].sort());
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const got = {};
const put = (name, value) => { got[name] = canon(value); };

const E = (n) => `autochess_battle_${n}`;
const mkP = (seat, o = {}) => Object.assign({
  playerId: 'p' + seat, seat, alive: true, isBot: false, lastEmoteAt: undefined,
}, o);
const mkM = (order, o = {}) => {
  const out = [];
  const m = Object.assign({
    order, round: 3, lastResults: new Map(), _botEmotesSettledRound: undefined,
    sched: { now: () => 1000 },
    alivePlayers: () => order.filter((p) => p.alive),
    broadcast: (payload) => out.push(payload),
  }, o);
  return { m, out };
};
const state = (m, out, extra = {}) => ({
  order: m.order.map((p) => ({ playerId: p.playerId, bot: p.isBot, alive: p.alive, lastEmoteAt: p.lastEmoteAt ?? null })),
  broadcasts: out.slice(),
  settled: m._botEmotesSettledRound ?? null,
  merges: m._botEmotesMerges ? [...m._botEmotesMerges.entries()].sort() : null,
  ...extra,
});

put('hasHumans', [
  B.hasHumans({ order: [mkP(0), mkP(1, { isBot: true })] }),
  B.hasHumans({ order: [mkP(0, { isBot: true })] }),
  B.hasHumans({ order: [mkP(0)] }),
  B.hasHumans(null),
]);

{
  const mixed = [mkP(0), mkP(1, { isBot: true })];
  const { m, out } = mkM(mixed);
  const ok = B.sendEmote(m, mixed[1], E('happy'));
  const again = B.sendEmote(m, mixed[1], E('happy'));
  const human = B.sendEmote(m, mixed[0], E('happy'));
  const bad = B.sendEmote(m, mixed[1], 'nope');
  put('sendEmote', [ok, again, human, bad, state(m, out)]);
  const dead = mkP(2, { isBot: true, alive: false });
  const { m: m2, out: o2 } = mkM([mkP(0), dead]);
  put('sendEmote.dead', [B.sendEmote(m2, dead, E('happy')), state(m2, o2)]);
  const { m: m3, out: o3 } = mkM([mkP(0), mkP(1, { isBot: true, lastEmoteAt: 900 })], { sched: { now: () => 1500 } });
  put('sendEmote.cooldown', [B.sendEmote(m3, m3.order[1], E('happy')), state(m3, o3)]);
}

{
  const order = [mkP(0), mkP(1, { isBot: true }), mkP(2, { isBot: true, lastEmoteAt: 950 })];
  const { m, out } = mkM(order, { sched: { now: () => 1000 } });
  put('onHumanEmote', [
    B.onHumanEmote(m, 'p0', E('thanks')),
    B.onHumanEmote(m, 'p0', E('call')),
    B.onHumanEmote(m, 'p0', E('sad')),
    B.onHumanEmote(m, 'p0', 'nope'),
    B.onHumanEmote(m, 'p1', E('happy')),
    state(m, out),
  ]);
}

{
  const bot = mkP(1, { isBot: true });
  const { m, out } = mkM([mkP(0), bot]);
  put('onPickCard', [
    B.onPickCard(m, bot, { kind: 'bounty' }),
    B.onPickCard(m, bot, { kind: 'shop' }),
    state(m, out),
  ]);
}
{
  const bot = mkP(1, { isBot: true });
  const human = mkP(0);
  const { m, out } = mkM([human, bot]);
  put('onStartUnite', [
    B.onStartUnite(m, { helpers: [bot] }),
    B.onStartUnite(m, { helpers: [human] }),
    B.onStartUnite(m, null),
    state(m, out),
  ]);
}
{
  const p0 = mkP(0, { isBot: true });
  const p1 = mkP(1, { isBot: true });
  const p2 = mkP(2);
  const p3 = mkP(3);
  const results = new Map([
    ['p0', { killed: 5, damageDealt: 900, leaked: [], perfect: true, coins: 3 }],
    ['p1', { killed: 5, damageDealt: 400, leaked: [{ enemyKey: 'x' }], perfect: false, coins: 0 }],
    ['p2', { killed: 0, damageDealt: 0, leaked: [], perfect: true, coins: 0 }],
    ['p3', { killed: 0, damageDealt: 0, leaked: [], perfect: false, coins: 0 }],
  ]);
  const order = [p0, p1, p2, p3];
  const { m, out } = mkM(order, { lastResults: results });
  put('pickSettleEmote', [p0, p1, p2, p3].map((p) => B.pickSettleEmote(m, p)));
  put('pickSettleEmote.none', B.pickSettleEmote(m, mkP(9)));
  const sent = B.onSettle(m);
  const again = B.onSettle(m);
  put('onSettle', [sent, again, state(m, out)]);
  m.round = 4;
  put('onSettle.nextRound', [B.onSettle(m), state(m, out)]);
}
{
  const bot = mkP(1, { isBot: true });
  const { m, out } = mkM([mkP(0), bot]);
  const a = B.onMerge(m, bot, { kind: 'chess' });
  const b = B.onMerge(m, bot, { kind: 'item' });
  const c = B.onMerge(m, bot, { kind: 'chess' });
  const d = B.onMerge(m, bot, { kind: 'chess' });
  put('onMerge', [a, b, c, d, state(m, out)]);
  B.resetRoundCounters(m);
  put('onMerge.reset', state(m, out));
}
{
  const human = mkP(0);
  const human2 = mkP(1);
  const bot = mkP(2, { isBot: true });
  const { m, out } = mkM([human, human2, bot]);
  put('onGiftTicker', [
    B.onGiftTicker(m, bot, 'p0'),
    B.onGiftTicker(m, bot, 'p1'),
    B.onGiftTicker(m, bot, 'p0'),
    B.onGiftTicker(m, human, 'p0'),
    B.onGiftTicker(m, bot, 'p2'),
    state(m, out),
  ]);
}

writeFileSync(OUT, JSON.stringify({ items: Object.entries(got).map(([name, want]) => ({ name, want })) }, null, 1));
console.log('matchbotemotes: ' + Object.keys(got).length + ' items -> ' + OUT);
