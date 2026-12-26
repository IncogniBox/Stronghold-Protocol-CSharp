// tools/dump-fieldwatch.mjs
//
// ui/fieldHost.js 的 useFieldView 纯逻辑对拍：兜底重试条件、store 订阅里的 setMe / setSkins 判定、
// 挂载后告诉视图「我是谁 / 显示哪些皮肤」。
// 用法：node tools/dump-fieldwatch.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/fieldwatch.dump.json');

// useFieldView 里的原样表达式。
const shouldRetry = ({ dead, retrying, kind, pref, visibility, onLine, retries }) => {
  if (dead || retrying || kind !== 'fallback' || pref === 'fallback'
    || visibility !== 'visible' || onLine === false || retries >= 2) return false;
  return true;
};
const skinsPatch = (s, prev) => {
  const meChanged = s.me?.playerId !== prev.me?.playerId;
  const skinsChanged = s.match?.public?.players !== prev.match?.public?.players;
  return {
    meChanged,
    meValue: s.me?.playerId || null,
    skinsChanged,
    players: s.match?.public?.players ?? null,
  };
};
const applyIdentity = (view, mePlayerId, players, calls) => {
  if (typeof view.setMe === 'function') { view.setMe(mePlayerId || null); calls.push(['me', mePlayerId || null]); }
  if (typeof view.setSkins === 'function') { view.setSkins(players); calls.push(['skins', players]); }
};

const RETRIES = [
  { dead: false, retrying: false, kind: 'fallback', pref: 'auto', visibility: 'visible', onLine: true, retries: 0 },
  { dead: true, retrying: false, kind: 'fallback', pref: 'auto', visibility: 'visible', onLine: true, retries: 0 },
  { dead: false, retrying: true, kind: 'fallback', pref: 'auto', visibility: 'visible', onLine: true, retries: 0 },
  { dead: false, retrying: false, kind: 'engine', pref: 'auto', visibility: 'visible', onLine: true, retries: 0 },
  { dead: false, retrying: false, kind: 'fallback', pref: 'fallback', visibility: 'visible', onLine: true, retries: 0 },
  { dead: false, retrying: false, kind: 'fallback', pref: 'auto', visibility: 'hidden', onLine: true, retries: 0 },
  { dead: false, retrying: false, kind: 'fallback', pref: 'auto', visibility: 'visible', onLine: false, retries: 0 },
  { dead: false, retrying: false, kind: 'fallback', pref: 'auto', visibility: 'visible', onLine: null, retries: 0 },
  { dead: false, retrying: false, kind: 'fallback', pref: 'auto', visibility: 'visible', onLine: true, retries: 1 },
  { dead: false, retrying: false, kind: 'fallback', pref: 'auto', visibility: 'visible', onLine: true, retries: 2 },
  { dead: false, retrying: false, kind: 'fallback', pref: 'auto', visibility: 'visible', onLine: true, retries: 9 },
];

const TAG = (tag) => (tag == null ? null : { id: tag });
const SKINS = [
  { prev: { playerId: 'p1', players: 'A' }, next: { playerId: 'p1', players: 'A' } },
  { prev: { playerId: 'p1', players: 'A' }, next: { playerId: 'p2', players: 'A' } },
  { prev: { playerId: 'p1', players: 'A' }, next: { playerId: 'p1', players: 'B' } },
  { prev: {}, next: { playerId: null } },
  { prev: { playerId: 'p1', players: 'A' }, next: {} },
  { prev: { playerId: 0 }, next: { playerId: '' } },
  { prev: { playerId: 'p1' }, next: { playerId: 'p1', players: null } },
  { prev: { players: 'A' }, next: { players: 'B' } },
  { prev: { playerId: true }, next: { playerId: 1 } },
  { prev: { playerId: 'p1', players: null }, next: { playerId: 'p1' } },
];

const IDENTITIES = [
  { hasMe: true, hasSkins: true, me: 'p1', players: 'A' },
  { hasMe: true, hasSkins: true, me: '', players: 'A' },
  { hasMe: true, hasSkins: true, me: 0, players: 'B' },
  { hasMe: true, hasSkins: false, me: null, players: null },
  { hasMe: false, hasSkins: true, me: 'p1', players: 'C' },
  { hasMe: false, hasSkins: false, me: 'p1', players: 'D' },
];

const skinsOut = SKINS.map(({ prev, next }) => {
  const players = {};
  const s = {
    me: { playerId: next.playerId },
    match: { public: { players: next.players == null ? null : (players[next.players] ||= TAG(next.players)) } },
  };
  const p = {
    me: { playerId: prev.playerId },
    match: { public: { players: prev.players == null ? null : (players[prev.players] ||= TAG(prev.players)) } },
  };
  return skinsPatch(s, p);
});

const identityOut = IDENTITIES.map((c) => {
  const calls = [];
  const view = {};
  if (c.hasMe) view.setMe = () => {};
  if (c.hasSkins) view.setSkins = () => {};
  applyIdentity(view, c.me, c.players == null ? null : TAG(c.players), calls);
  return calls;
});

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

const outs = {
  retries: RETRIES.map((r) => shouldRetry(r)),
  skins: skinsOut,
  identities: identityOut,
};

const checks = [{
  name: 'fieldwatch',
  spec: { retries: RETRIES, skins: SKINS, identities: IDENTITIES },
  out: canon(outs),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
