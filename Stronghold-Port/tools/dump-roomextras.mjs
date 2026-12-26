// tools/dump-roomextras.mjs
//
// screens/title.js 与 screens/room.js 的小纯逻辑对拍：enterSession / findUiAsset / inviteLink / canEditRoomMods。
// sanitizeName 用真实的 ui/playerName.js；room 的 normalizeSeats 按源码原样抄出（已移植到 RoomSeats）。
// 用法：node tools/dump-roomextras.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { sanitizeName } from '../reference/app/public/js/ui/playerName.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/roomextras.dump.json');
const MAX_SEATS = 4;
const MAX_RENDERED_SEATS = 256;

const enterSession = (rawName, rec) => {
  const name = sanitizeName(rawName);
  if (!name) return false;
  rec.push(['save', name]);
  rec.push(['entered', true]);
  rec.push(['store', name]);
  rec.push(['net', name]);
  return true;
};

const asUrl = (v) => {
  if (typeof v === 'string') return v;
  if (v && typeof v === 'object') return v.url || v.path || v.src || null;
  return null;
};
const findUiAsset = (assets, names) => {
  if (!assets || typeof assets !== 'object') return null;
  const ui = assets.ui;
  if (ui && typeof ui === 'object' && !Array.isArray(ui)) {
    for (const n of names) {
      const u = asUrl(ui[n]);
      if (u) return u;
    }
  }
  const lists = [Array.isArray(ui) ? ui : null, Array.isArray(assets.files) ? assets.files : null].filter(Boolean);
  for (const list of lists) {
    for (const n of names) {
      const hit = list.map(asUrl).find((u) => typeof u === 'string' && u.includes('/ui/')
        && u.toLowerCase().split('/').pop().startsWith(n.toLowerCase()));
      if (hit) return hit;
    }
  }
  return null;
};

const inviteLink = (loc, code, federation, node) => {
  const base = loc ? `${loc.origin}${loc.pathname}` : '';
  return `${base}?room=${encodeURIComponent(code)}${federation ? '&node=' + node : ''}`;
};

const normalizeSeats = (room) => {
  const declared = room?.seatCap;
  const cap = room?.mode === 'solo' ? 1
    : (Number.isInteger(declared) && declared >= 1 ? Math.min(declared, MAX_RENDERED_SEATS) : MAX_SEATS);
  const src = Array.isArray(room?.seats) ? room.seats : [];
  const out = [];
  for (let i = 0; i < cap; i++) {
    const s = src[i];
    out.push(s && typeof s === 'object' ? { ...s, seat: Number.isInteger(s.seat) ? s.seat : i } : null);
  }
  return out;
};
const canEditRoomMods = (room, myId) => {
  if (!room || room.inMatch) return false;
  if (!(room.hostId != null && room.hostId === myId)) return false;
  return !normalizeSeats(room).some((s) => s && !s.isBot && s.ready === true);
};

const NAMES = [null, '', '   ', 'ab', ' 张三 ', 'a\nb', '\u0000x', '😀', 5];
const ASSETS = [
  null, [], {}, { ui: { titleBackdrop: '/ui/title.png' } },
  { ui: { titleBackdrop: { url: '/ui/t.png' } } },
  { ui: { titleBackdrop: { path: '' }, 'entry/bkg_01': { src: '/ui/b1.png' } } },
  { ui: ['/x/ui/entry_bkg_02.png', '/y/other.png'] },
  { files: ['/a/ui/titleBackdrop.webp'] },
  { ui: [{ url: '/a/ui/TITLE.png' }], files: ['/b/ui/entry.png'] },
  { ui: { other: '/ui/o.png' }, files: ['/c/ui/entry_bkg_01.png'] },
];
const ASSET_NAMES = [['titleBackdrop', 'entry/bkg_01'], ['entry'], ['nomatch']];
const LINKS = [
  [{ origin: 'https://x.test', pathname: '/game' }, 'ABCD', false, 'n1'],
  [{ origin: 'https://x.test', pathname: '/game' }, 'A B&?', false, 'n1'],
  [{ origin: 'https://x.test', pathname: '/' }, '码#1', true, 'nodeA'],
  [null, 'ABCD', true, 'nodeB'],
  [{ origin: 'o', pathname: '' }, '', false, 'x'],
  [{ origin: 'o' }, 'A!()*~', true, 'z'],
];
const ROOMS = [
  { hostId: 'me', seats: [{ playerId: 'me' }, { isBot: true, ready: true }] },
  { hostId: 'me', seats: [{ playerId: 'me', ready: true }] },
  { hostId: 'me', seats: [{ playerId: 'other', ready: true }] },
  { hostId: 'me', seats: [{ playerId: 'other', ready: 1 }] },
  { hostId: 'me', inMatch: true, seats: [] },
  { hostId: 'other', seats: [] },
  { seats: [] },
  null,
  { hostId: 'me', mode: 'solo', seats: [{ ready: true }] },
  { hostId: 'me', seatCap: 2, seats: [null, { playerId: 'x' }] },
];
const MY_IDS = ['me', 'other', 1, null];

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
  enters: NAMES.map((n) => { const rec = []; const ok = enterSession(n, rec); return { ok, calls: rec }; }),
  assets: ASSETS.map((a) => ASSET_NAMES.map((names) => findUiAsset(a, names))),
  links: LINKS.map(([loc, code, fed, node]) => inviteLink(loc, code, fed, node)),
  edits: ROOMS.map((room) => MY_IDS.map((me) => canEditRoomMods(room, me))),
};

const checks = [{
  name: 'roomextras',
  spec: { names: NAMES, assets: ASSETS, assetNames: ASSET_NAMES, links: LINKS, rooms: ROOMS, myIds: MY_IDS },
  out: canon(outs),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
