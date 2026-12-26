// tools/dump-matchscheduler.mjs
//
// server/match/scheduler.js（VirtualScheduler 的虚拟时钟 / 定时器队列）与 server/match/match/common.js 的常量对拍。
// 用法：node tools/dump-matchscheduler.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchscheduler.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const S = await import('../reference/app/server/match/scheduler.js');
const C = await import('../reference/app/server/match/match/common.js');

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
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const got = {};
const put = (name, value) => { got[name] = canon(value); };

// ---- common.js -------------------------------------------------------------------------------------------------------
put('flow.OK', C.OK);
put('flow.fail', C.fail('E_CODE'));
put('flow.failDetail', C.fail('E_CODE', 'why'));
put('flow.DELAYS', Object.fromEntries(Object.entries(C.DELAYS)));
put('flow.consts', {
  FLOW_TICKER_PRIORITY: C.FLOW_TICKER_PRIORITY,
  BOSS_CLOCK_MS: C.BOSS_CLOCK_MS,
  BAND_TURN_SECONDS: C.BAND_TURN_SECONDS,
});

// ---- VirtualScheduler ------------------------------------------------------------------------------------------------
const log = [];
const snap = (s) => ({ now: s.now(), executed: s.executed, pending: s.pending(), nextAt: s.nextAt(), errors: s.errors.map((e) => String(e && e.message)) });

const s = new S.VirtualScheduler({ start: 1000, instantCombat: false });
put('vsock.flags', { virtual: s.virtual, instant: s.instant });
put('vsock.init', snap(s));
const hs = [];
hs.push(s.setTimeout(() => log.push(['a', s.now()]), 100));
const iv = s.setInterval(() => log.push(['iv', s.now()]), 50);
hs.push(s.setTimeout(() => log.push(['b', s.now()]), 0));
hs.push(s.setTimeout(() => { throw new Error('boom'); }, 10));
put('vsock.queued', snap(s));
s.advance(49);
put('vsock.advance49', { log: log.slice(), ...snap(s) });
s.advance(60);
put('vsock.advance109', { log: log.slice(), ...snap(s) });
s.clearInterval(iv);
put('vsock.clearInterval', snap(s));
s.advance(200);
put('vsock.advance309', { log: log.slice(), ...snap(s) });

// clearTimeout 早于到期
const s2 = new S.VirtualScheduler({ start: 0 });
const h2 = s2.setTimeout(() => log.push(['never']), 50);
s2.setTimeout(() => log.push(['after']), 80);
s2.clearTimeout(h2);
put('vsock.clearTimeout.before', snap(s2));
s2.runNext();
put('vsock.clearTimeout.after', { log: log.slice(-1), ...snap(s2) });

// 间隔回调里清掉自己
const s3 = new S.VirtualScheduler({ start: 0 });
const hits = [];
const h3 = s3.setInterval(() => { hits.push(s3.now()); if (hits.length === 3) s3.clearInterval(h3); }, 10);
s3.runAll();
put('vsock.intervalSelf', { hits, ...snap(s3) });

// clamp：负数 / NaN / 巨大 / 字符串
const s4 = new S.VirtualScheduler({ start: 10 });
[['neg', -5], ['zero', 0], ['nan', NaN], ['huge', 5e9], ['str', '20']].forEach(([k, ms]) => {
  s4.setTimeout(() => {}, ms);
  put(`vsock.clamp.${k}`, s4.nextAt());
  s4.runNext();
});

// runUntil / runAll
const s5 = new S.VirtualScheduler({ start: 0 });
let n5 = 0;
s5.setTimeout(() => n5++, 5);
s5.setTimeout(() => n5++, 15);
s5.setTimeout(() => n5++, 25);
put('vsock.runUntil', { ok: s5.runUntil(() => n5 >= 2), n5, ...snap(s5) });
put('vsock.runAll', { n: s5.runAll(), n5, ...snap(s5) });

// dispose
const s6 = new S.VirtualScheduler({ start: 0 });
s6.setTimeout(() => log.push(['disposed']), 1);
s6.dispose();
put('vsock.dispose', snap(s6));
put('vsock.afterDispose', s6.setTimeout(() => {}, 1));

// 没有回调时
const s7 = new S.VirtualScheduler();
put('vsock.empty', snap(s7));

writeFileSync(OUT, JSON.stringify({ items: Object.keys(got).sort().map((name) => ({ name, want: got[name] })) }, null, 1));
console.log('wrote', OUT, Object.keys(got).length, 'items');
