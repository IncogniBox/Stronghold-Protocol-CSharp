// tools/dump-forgeshim.mjs
//
// shared/plugins/forgePanel.js 的对拍：沙箱面板看到的 ctx（数据清洗、偏好读写、译文回退、apply 的状态机）。
// `installForgeShim(root)` 把 `__spForge` 装到传入的 root 上，所以 dump 里用一个假 root 驱动**真代码**。
// 夹具用带标签的描述（NaN / Infinity / 环 / 深链 / 宽表）写进 spec，两边按同一描述重建。
// 用法：node tools/dump-forgeshim.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { installForgeShim, forgeUnavailable } from '../reference/app/shared/plugins/forgePanel.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'forgeshim.dump.json');

const PREFS_JSON = '{"ok":1,"a b":2,"__proto__":3,"constructor":4,"x..y":5,"dotted.key-1":6,"' + 'k'.repeat(65) + '":7}';

const TABLE_SPEC = {
  chess: {
    ok: 'v', num: 3, nan: { $num: 'NaN' }, inf: { $num: 'Inf' }, nil: null,
    long: 'y'.repeat(600),
    cyc: { $cycle: true },
    deep: { $deep: 9 },
    wideArr: { $wideArr: 70 },
    wideObj: { $wideObj: 70 },
    special: { $json: '{"__proto__":{"p":1},"constructor":{"c":1},"prototype":{"t":1},"safe":1}' },
    nested: { a: [{ b: 1 }] },
  },
  assets: { ui: { a: '/a.png' } },
  other: { secret: 1 },
};

const buildValue = (v) => {
  if (Array.isArray(v)) return v.map(buildValue);
  if (v && typeof v === 'object') {
    if ('$num' in v) return v.$num === 'NaN' ? NaN : Infinity;
    if (v.$cycle) { const o = { name: 'cyc' }; o.self = o; return o; }
    if ('$deep' in v) { let o = { leaf: true }; for (let i = 0; i < v.$deep; i += 1) o = { next: o }; return o; }
    if ('$wideArr' in v) return Array.from({ length: v.$wideArr }, (_, i) => i);
    if ('$wideObj' in v) {
      const o = Object.fromEntries(Array.from({ length: v.$wideObj }, (_, i) => ['k' + i, i]));
      Object.defineProperty(o, '__proto__', { value: { polluted: true }, enumerable: true });
      return o;
    }
    if ('$json' in v) return JSON.parse(v.$json);
    const o = {};
    for (const k of Object.keys(v)) o[k] = buildValue(v[k]);
    return o;
  }
  return v;
};
const buildTables = (t) => {
  const out = {};
  for (const k of Object.keys(t)) out[k] = buildValue(t[k]);
  return out;
};

const mkRoot = () => ({ console: { info() {}, warn() {}, error() {} }, parent: { postMessage() {} } });
const api = installForgeShim(mkRoot());

const TABLES = buildTables(TABLE_SPEC);
const PREFS = JSON.parse(PREFS_JSON);
const DECLARED = ['chess', 'assets', 'other'];

const out = {};

out.unavailable = { separate: forgeUnavailable() !== forgeUnavailable(), value: forgeUnavailable() };

{
  const sent = [];
  const feed = api.create({
    id: 'p1', pack: 'pk', slot: 's1', order: 2, gate: 'g', hostKey: 'h',
    lang: 'en',
    strings: { en: { a: 'A {n}', b: 'B' }, zh: { a: '甲 {n}', c: '丙' } },
    declared: DECLARED, data: TABLES, prefs: PREFS,
    post: (m) => sent.push(m),
  });
  const c = feed.ctx;

  out.shape = {
    id: c.id, pack: c.pack, slot: c.slot, order: c.order, gate: c.gate, hostKey: c.hostKey,
    prefs: Object.keys(feed.prefs).sort(),
  };

  const get = (t) => c.data.get(t);
  out.data = {
    chess: get('chess'),
    assets: get('assets'),
    other: get('other'),
    undeclared: get('nope'),
    number: get(5),
  };

  out.translate = {
    vars: c.t('a', { n: 'X' }),
    plain: c.t('b'),
    zhFallback: c.t('c'),
    missing: c.t('zz'),
    nullMsgid: c.t(null),
    noVars: c.t('a'),
    zero: c.t('a', { n: 0 }),
    otherVar: c.t('a', { m: 1 }),
    nullVar: c.t('a', { n: null }),
  };

  out.prefsOps = {
    known: c.session.getPref('ok', 'fb'),
    unknown: c.session.getPref('nope', 'fb'),
    badKey: c.session.getPref('a b', 'fb'),
    setOk: c.session.setPref('new', true),
    setNull: c.session.setPref('ok', null),
    setLong: c.session.setPref('long', 'z'.repeat(4097)),
    setObject: c.session.setPref('obj', { a: 1 }),
    setBadKey: c.session.setPref('a b', 1),
    afterSet: Object.keys(feed.prefs).sort(),
    sent,
  };

  out.net = { beforeStatus: c.net.status(), beforeWelcome: c.net.welcome() };
  api.apply(feed, { v: 1, t: 'net', status: 'open', attempt: 2, retryAt: 5, rtt: 33, lastError: { code: 'x' } });
  out.net.status = c.net.status();
  api.apply(feed, { v: 1, t: 'welcome', version: 7, plugins: ['a', 2, 'b'], cs: 'a'.repeat(64) });
  out.net.welcome = c.net.welcome();
  out.net.me = c.me;
  api.apply(feed, { v: 1, t: 'welcome', version: '', plugins: 'x', cs: 'no' });
  out.net.welcome2 = c.net.welcome();
  out.net.me2 = c.me;

  const seen = [];
  const un1 = c.net.on('room.state', (r) => seen.push(['room', r]));
  const un2 = c.net.on('m.result', (r) => seen.push(['result', r]));
  const un3 = c.net.on('other', () => seen.push(['bad']));
  un3();
  api.apply(feed, {
    v: 1, t: 'state',
    private: { playerId: 'me' }, public: { players: [{ playerId: 'me', name: 'ME' }, { playerId: 'x', name: 'X' }] },
    room: { seats: [{ i: 0 }], cs: 'b'.repeat(64), plugins: ['p1', 3, 'p2'] },
  });
  api.apply(feed, { v: 1, t: 'result', result: { score: 1 } });
  un1();
  const beforeReplay = seen.length;
  api.replay(feed);
  out.events = { seen, beforeReplay, afterReplay: seen.length, me: c.me, welcome: c.net.welcome() };

  api.apply(feed, { v: 1, t: 'storage', ok: true, op: 'set', key: 'ext', value: 'v' });
  api.apply(feed, { v: 1, t: 'storage', ok: true, op: 'delete', key: 'ext' });
  api.apply(feed, { v: 1, t: 'storage', ok: true, op: 'set', key: 'a b', value: 1 });
  api.apply(feed, { v: 1, t: 'storage', ok: false, op: 'set', key: 'nope2', value: 1 });
  out.storage = { prefs: Object.keys(feed.prefs).sort() };
}

{
  const feed = api.create({});
  out.defaults = {
    shape: { id: feed.ctx.id, pack: feed.ctx.pack, slot: feed.ctx.slot, order: feed.ctx.order, gate: feed.ctx.gate, hostKey: feed.ctx.hostKey },
    prefs: Object.keys(feed.prefs).sort(),
    welcome: feed.ctx.net.welcome(),
    me: feed.ctx.me,
    status: feed.ctx.net.status(),
  };
}

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') {
    const buf = new ArrayBuffer(8), f = new Float64Array(buf), u = new BigUint64Array(buf);
    f[0] = v;
    return '0x' + u[0].toString(16).padStart(16, '0');
  }
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [{
    name: 'forgeshim',
    spec: { prefsJson: PREFS_JSON, tableSpec: TABLE_SPEC, declared: DECLARED },
    out: canon(out),
  }],
}, null, 1));
console.log('wrote', OUT);
