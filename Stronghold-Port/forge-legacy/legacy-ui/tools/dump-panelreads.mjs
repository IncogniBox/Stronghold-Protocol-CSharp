// tools/dump-panelreads.mjs
//
// ui/extensions.js 的只读读数对拍：`ctx.me.snapshot()` / `ctx.me.voice` / `ctx.net.status()` /
// `ctx.net.transport()` / `ctx.battle.damage()` 的形状收窄。extensions.js 不能 import（vendor preact / store / net），
// 判据按源码逐字抄一份（与 dump-paneldecls.mjs / dump-panelnormalize.mjs 同一做法）。
// 用法：node tools/dump-panelreads.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelreads.dump.json');

// ---- 抄自 extensions.js 的判据 ------------------------------------------------------------------------------------

const VOICE_LANGS = ['cn', 'jp', 'en', 'kr'];
const VOICE_PICKS = [...VOICE_LANGS, 'native'];
const VOICE_CHAR_ID_RE = /^char_[0-9]+_[a-z0-9]+$/;

const readMe = (state) => {
  const snap = state || {};
  const me = snap.me && typeof snap.me === 'object' ? snap.me : null;
  const meId = me && typeof me.playerId === 'string' && me.playerId ? me.playerId : null;
  const meName = me && typeof me.name === 'string' && me.name ? me.name : null;
  const rawRoom = snap.room && typeof snap.room === 'object' ? snap.room : null;
  const seats = rawRoom && Array.isArray(rawRoom.seats) ? rawRoom.seats : null;
  const seatIdx = seats ? seats.findIndex((s) => s && s.playerId === meId) : -1;
  const room = rawRoom ? Object.freeze({
    code: typeof rawRoom.code === 'string' ? rawRoom.code : null,
    mode: typeof rawRoom.mode === 'string' ? rawRoom.mode : null,
    difficulty: typeof rawRoom.difficulty === 'string' ? rawRoom.difficulty : null,
    inMatch: !!rawRoom.inMatch,
    mySeat: seatIdx >= 0 ? seatIdx : null,
    spectating: !!(rawRoom.spectators && Array.isArray(rawRoom.spectators)
      && rawRoom.spectators.some((s) => s && s.playerId === meId)),
    mods: Array.isArray(rawRoom.mods) ? Object.freeze([...rawRoom.mods]) : null,
  }) : null;
  return Object.freeze({ playerId: meId, name: meName, room });
};

const readVoice = (s) => {
  if (!s || typeof s !== 'object') return null;
  const byChar = {};
  const raw = s.voiceOverrides;
  if (raw && typeof raw === 'object') {
    for (const [k, v] of Object.entries(raw)) if (VOICE_CHAR_ID_RE.test(k) && VOICE_PICKS.includes(v)) byChar[k] = v;
  }
  return Object.freeze({
    global: VOICE_LANGS.includes(s.voiceLang) ? s.voiceLang : null,
    byChar: Object.freeze(byChar),
  });
};

const netStatus = (snap) => {
  if (!snap || typeof snap !== 'object' || typeof snap.status !== 'string') return null;
  const err = snap.lastError && typeof snap.lastError === 'object'
    ? Object.freeze({
      code: typeof snap.lastError.code === 'string' ? snap.lastError.code : null,
      text: typeof snap.lastError.text === 'string' ? snap.lastError.text : null,
    })
    : null;
  return Object.freeze({
    status: snap.status,
    attempt: Number.isFinite(snap.attempt) ? snap.attempt : 0,
    retryAt: Number.isFinite(snap.retryAt) ? snap.retryAt : 0,
    ping: Number.isFinite(snap.ping) ? snap.ping : null,
    lastError: err,
  });
};

const netTransport = (welcomeSnapshot) => {
  if (!welcomeSnapshot) return { rec: null, gap: null };
  const raw = welcomeSnapshot.transport;
  if (!raw || typeof raw !== 'object' || Array.isArray(raw)) return { rec: null, gap: 'absent' };
  const maxPayload = raw.maxPayload;
  if (!Number.isFinite(maxPayload) || maxPayload < 0) return { rec: null, gap: 'bad-max' };
  return {
    rec: Object.freeze({
      deflate: typeof raw.deflate === 'boolean' ? raw.deflate : null,
      params: typeof raw.params === 'string' ? raw.params : null,
      maxPayload,
      threshold: Number.isFinite(raw.threshold) ? raw.threshold : null,
    }),
    gap: null,
  };
};

const battleDamage = (snap) => {
  if (snap === null || snap === undefined) return { rec: null, gap: null };
  if (typeof snap !== 'object' || Array.isArray(snap)) return { rec: null, gap: 'bad-shape' };
  const num = (v) => (Number.isFinite(Number(v)) ? Number(v) : 0);
  const units = [];
  for (const u of Array.isArray(snap.units) ? snap.units : []) {
    if (!u || typeof u !== 'object') continue;
    units.push(Object.freeze({
      id: Number.isInteger(u.id) ? u.id : null,
      uid: Number.isInteger(u.uid) ? u.uid : null,
      defId: typeof u.defId === 'string' ? u.defId : null,
      ownerId: typeof u.ownerId === 'string' ? u.ownerId : null,
      kind: typeof u.kind === 'string' ? u.kind : null,
      dmg: num(u.dmg), kills: num(u.kills), heal: num(u.heal),
    }));
  }
  const players = [];
  for (const p of Array.isArray(snap.players) ? snap.players : []) {
    if (!p || typeof p !== 'object' || typeof p.playerId !== 'string') continue;
    players.push(Object.freeze({
      playerId: p.playerId, dmg: num(p.dmg), bossDmg: num(p.bossDmg), kills: num(p.kills), heal: num(p.heal),
    }));
  }
  return {
    rec: Object.freeze({
      battleId: typeof snap.battleId === 'string' ? snap.battleId : null,
      fieldId: typeof snap.fieldId === 'string' ? snap.fieldId : null,
      kind: typeof snap.kind === 'string' ? snap.kind : null,
      authoritative: !!snap.authoritative,
      own: !!snap.own,
      gt: num(snap.gt),
      t0: num(snap.t0),
      players: Object.freeze(players),
      units: Object.freeze(units),
    }),
    gap: null,
  };
};

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const STATES = [
  null, {}, { me: { playerId: 'p1', name: '博士' } }, { me: { playerId: '', name: '' } },
  { me: null }, { me: [] }, { me: { playerId: 5 } }, { me: 'x' },
  { room: { code: 'AB12', mode: 'm', difficulty: 'd', inMatch: true,
    seats: [{ playerId: 'p1' }, { playerId: 'p2' }], spectators: [{ playerId: 'p2' }], mods: ['a', { b: 1 }] } },
  { room: { seats: [{ playerId: 'p2' }] } },
  { room: [] },
  { room: { seats: 'x', mods: 'x', inMatch: 0, code: 5 } },
  { me: { playerId: 'p1' }, room: { seats: [null, { playerId: 'p1' }], spectators: [] } },
];

const VOICES = [
  null, {}, [], 's',
  { voiceLang: 'jp', voiceOverrides: { char_1_a: 'en', bad: 'en', char_2_b: 'xx', char_3_c: 5 } },
  { voiceLang: 'xx' },
  { voiceOverrides: [['char_1_a', 'cn']] },
];

const STATUSES = [
  null, {}, { status: 5 }, { status: 'online' },
  { status: 'online', attempt: 2, retryAt: '3', ping: null },
  { status: 'x', lastError: { code: 'E', text: 'T' } },
  { status: 'x', lastError: 'e' },
  { status: 'x', lastError: [] },
  { status: 'x', attempt: 3, retryAt: 4, ping: 5, lastError: { code: 1, text: 2 } },
];

const WELCOMES = [
  null, {}, { transport: null }, { transport: [] }, { transport: 'x' }, { transport: {} },
  { transport: { maxPayload: -1 } }, { transport: { maxPayload: '7' } },
  { transport: { maxPayload: 65536 } },
  { transport: { maxPayload: 1, deflate: true, params: 'p', threshold: 2 } },
  { transport: { maxPayload: 1, deflate: 'yes', params: 5, threshold: 'x' } },
];

const DAMAGES = [
  null, [], 'x', 5, {},
  { battleId: 'b1' },
  { battleId: 'b1', fieldId: 'f', kind: 'boss', authoritative: 1, own: 0, gt: '12.5', t0: null,
    units: [
      { id: 1, uid: 2, defId: 'd', ownerId: 'o', kind: 'op', dmg: 10.4, kills: '2', heal: null },
      { id: 1.5, uid: null, defId: 5, ownerId: null, kind: [] },
      {}, null, [], 'x',
    ],
    players: [
      { playerId: 'p1', dmg: 5, bossDmg: '2', kills: 1, heal: 0 },
      { playerId: 5, dmg: 9 }, {}, null,
    ] },
];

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

const out = {
  me: STATES.map(readMe),
  voice: VOICES.map(readVoice),
  status: STATUSES.map(netStatus),
  transport: WELCOMES.map(netTransport),
  damage: DAMAGES.map(battleDamage),
};

const spec = { states: STATES, voices: VOICES, statuses: STATUSES, welcomes: WELCOMES, damages: DAMAGES };
const checks = [{ name: 'panelreads', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
