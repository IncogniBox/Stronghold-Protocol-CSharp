// tools/dump-ui2.mjs
//
// shared/plugins/ui.js 的第二面对拍：可见子集、事件净化、战斗推送、iframe 地址、宿主消息构造。
// 用法：node tools/dump-ui2.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'ui2.dump.json');
const U = await import('../reference/app/shared/plugins/ui.js');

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

const players9 = Array.from({ length: 9 }, (_, i) => ({
  playerId: 'p' + i, seat: i, name: 'n' + i, alive: i % 2 === 0, lp: 10 - i, shopLevel: i,
  secret: 'x',
}));
players9.push(5, null);

const pubCases = [
  null, 5,
  {},
  { phase: 'prep', round: 3, lastRound: 2, modeId: 'm', difficulty: 'hard', paused: true, players: players9 },
  { phase: 'x'.repeat(40), players: [] },
  { paused: 1, phase: 5 },
].map((v) => ({ v, out: canon(U.subsetPublic(v)) }));

const cards20 = Array.from({ length: 20 }, (_, i) => ({ uid: i, kind: 'k', id: 'i' + i, chessId: 'c', level: 1, extra: true }));
const privCases = [
  null, 5,
  {},
  {
    playerId: 'p1', seat: 2, alive: true, lp: 3, funds: 9, bandId: 'b', ready: true,
    shop: { level: 3, slots: Array.from({ length: 18 }, (_, i) => ({ kind: 'k', id: 'i', price: i, sold: false, extra: 1 })) },
    hand: cards20, board: cards20, stats: { dmgDealt: 10, kills: 2, leaks: 0, gold: 5, secret: 1 },
    bonds: Array.from({ length: 40 }, (_, i) => ({ bondId: 'b' + i, count: i, tier: 1, extra: 1 })),
    loadout: { secret: 1 },
  },
  { alive: 1, ready: 1, shop: 5 },
].map((v) => ({ v, out: canon(U.subsetPrivate(v)) }));

const events = [
  [], [5], ['dmg', 1, 10, 'phys'], ['dmg', 1, 10, 'phys', 'r'], ['heal', 2, 5], ['atk', 1, 2, 'phys'],
  ['skill', 3], ['cast', 1, 2], ['spawn', { loadout: 1 }], ['dmg', 1, 'x'], ['x'.repeat(40), 1], [''],
  [1, 2, 3], ['leak', 7], ['die', 8], ['engage', 9], ['status', 10],
  {}, { t: 'dmg', amount: 5, extra: 1 }, { t: 'x', t2: 'b.snap' }, { amount: '5' }, { amount: 5, dmg: 6 },
  { unitId: 1, sourceId: 'a', targetId: 'b', kind: 'k', id: 'i', defId: 'd', type: 't', t: 'x', amount: 1, dmg: 2, damage: 3 },
  { t: 'x'.repeat(100) }, { t: { a: 1 } }, { t: [1] },
  5, null, 'x',
];
const sanitized = events.map((ev) => ({ ev, out: canon(U.sanitizeEvent(ev)) }));

const manyKeysSnap = {};
for (let i = 0; i < 40; i++) manyKeysSnap['k' + i] = i;
let deepSnap = { n: 1 };
for (let i = 0; i < 6; i++) deepSnap = { d: deepSnap };
const manyEvents = Array.from({ length: 50 }, (_, i) => ['dmg', i, 1, 'phys']);
const hugeSnap = {};
for (let i = 0; i < 24; i++) hugeSnap['a' + i] = Array.from({ length: 32 }, () => 'y'.repeat(120));
const battleCases = [
  {},
  { fieldId: 'f'.repeat(80), gt: 1.5, events: [['dmg', 1, 2, 'phys']] },
  { events: manyEvents },
  { snap: { t: 'b.snap', a: 1 } },
  { snap: { s: 'x'.repeat(130) } },
  { snap: deepSnap },
  { snap: manyKeysSnap },
  { snap: { big: 'z'.repeat(60000) } },
  { snap: hugeSnap },
  { snap: [1, 2, 3] },
  { snap: 5 },
  { snap: null },
  { fieldId: 5, gt: 'x' },
].map((part) => ({ part, out: canon(U.battlePayload(part)) }));

const sha = 'a'.repeat(64);
const frameUrls = [
  ['demo-plugin', 'ui/index.html', sha],
  ['Demo', 'ui/index.html', sha],
  ['demo-plugin', '../x.html', sha],
  ['demo-plugin', '/ui/index.html', sha],
  ['demo-plugin', 'ui/index.html', 'abc'],
  ['demo-plugin', 'ui/index.html', 'zzzzzzzz'],
  ['demo-plugin', 'ui/x.txt', sha],
].map(([id, entry, hash]) => ({ id, entry, hash, out: canon(U.framePageUrl(id, entry, hash)) }));

const loadCounts = [0, 1, 2, 5].map((n) => ({ n, out: canon(U.frameLoadDecision(n)) }));

const frameEntries = [
  ['demo-plugin', '/p/demo-plugin/abcdef01/ui/index.html'],
  ['demo-plugin', '/p/other-plugin/abcdef01/ui/index.html'],
  ['demo-plugin', '/p/demo-plugin/abcdef01/ui\\index.html'],
  ['demo-plugin', '/p/demo-plugin/abcdef01/../index.html'],
  ['demo-plugin', '/p/demo-plugin/abcdef01/ui/index.html?x'],
  ['demo-plugin', '/p/demo-plugin/abcdef01/ui/index.html#x'],
  ['demo-plugin', '/p/demo-plugin/abcdef01//ui/index.html'],
  ['demo-plugin', '/p/demo-plugin/abcdef01/ui/index.html '],
  ['demo-plugin', '/p/demo-plugin/abcdef01/ui/index.txt'],
  ['demo-plugin', '/p/demo-plugin/ABCDEF01/ui/index.html'],
].map(([id, entry]) => ({ id, entry, out: canon(U.frameEntryAllowed(id, entry)) }));

const validCs = 'c'.repeat(64);
const roomCases = [
  null, 5, {},
  { seats: [] },
  { seats: [{ seat: 0, playerId: 'p0', name: 'n', isBot: false, ready: true, connected: true, secret: 1 }, 5, null], content: { cs: validCs, plugins: [{ id: 'plug-a' }, 'plug-b', '', { id: 'hello' }, 5] } },
  { seats: [], content: { cs: 'short', plugins: 'x' } },
  { content: { plugins: Array.from({ length: 40 }, (_, i) => 'plug-' + i) } },
  { content: { plugins: [{ id: 'g.x' }] } },
].map((room) => ({ room, out: canon(U.subsetRoom(room)) }));

const resultCases = [
  null, 5, {},
  {
    victory: true, roundsPassed: 5, hiddenReached: true, hiddenCleared: false, reason: 'r', teamLp: 3,
    modeId: 'm', difficulty: 'd', stageId: 's', bossId: 'b', durationMs: 1234, seed: 1,
    players: [
      { playerId: 'p1', seat: 0, name: 'n', isBot: false, left: true, alive: true, victory: true, roundsPassed: 5,
        creditedKills: 2, eliminatedRound: 3, lp: 4, bandId: 'b', title: 't', trophies: 1, reward: 2,
        stats: { dmgDealt: 10, bossDamage: 5, kills: 2, leaks: 1, lpLost: 0, merges: 1, itemsEquipped: 2,
          activatedLayers: 1, refreshes: 0, perfectRounds: 1, gold: 9, secret: 1 }, lineup: [1] },
      5,
    ],
  },
].map((result) => ({ result, out: canon(U.subsetResult(result)) }));

const netCases = [
  [null, 1000, 1000], [0, 500, 1000], [0, 1000, 1000], [0, 2000, 1000],
  [100, 100, 0], [100, 100, -5], [100, 100, 'x'], [100, null, 1000],
].map(([lastAt, now, intervalMs]) => ({ lastAt, now, intervalMs, out: canon(U.netSlot(lastAt, now, intervalMs)) }));

const prefsIn = { a: 1, b: 'str', c: true, d: { x: 1 }, e: 1.5, 'bad key': 1, 'x..y': 1, 'g.x': 1, ['__proto__']: 1 };
for (let i = 0; i < 40; i++) prefsIn['k' + i] = i;
const welcomeCases = [
  { id: 'demo-plugin', slots: ['hud.right'], info: null },
  { id: 'demo-plugin', slots: ['hud.right'], info: { version: 3, lang: 'zh', cs: validCs, plugins: ['plug-a', 'g.x', 5, 'x'.repeat(80)], prefs: prefsIn } },
  { id: 'demo-plugin', slots: [], info: { version: '3', lang: '', cs: 'short', plugins: 5, prefs: 5 } },
].map((c) => ({ ...c, out: canon(U.hostWelcome(c.id, c.slots, c.info)) }));

const stateCases = [
  { pub: { phase: 'prep' }, priv: { lp: 1 }, hasRoom: false },
  { pub: { phase: 'prep' }, priv: { lp: 1 }, hasRoom: true, room: null },
  { pub: null, priv: null, hasRoom: true, room: {} },
  { pub: null, priv: null, hasRoom: true, room: { seats: [{ seat: 0 }] } },
].map((c) => ({
  ...c, out: canon(c.hasRoom ? U.hostState(c.pub, c.priv, c.room) : U.hostState(c.pub, c.priv)),
}));

const hostResults = [{ victory: true }, null].map((r) => ({ r, out: canon(U.hostResult(r)) }));

const netConns = [
  null, 5, {},
  { status: 'open', attempt: 2, retryAt: 100, ping: 42, lastError: { code: 'E', text: 'T' } },
  { status: 'x'.repeat(40), attempt: 'x', retryAt: null, ping: 'x', lastError: { code: 5, text: 6 } },
  { lastError: {} },
].map((conn) => ({ conn: conn ?? null, out: canon(U.hostNet(conn)) }));

const out = {
  pub: pubCases, priv: privCases, sanitized, battles: battleCases,
  frameUrls, loadCounts, frameEntries, rooms: roomCases, results: resultCases,
  netSlots: netCases, welcomes: welcomeCases, states: stateCases, hostResults, hostNets: netConns,
  rejected: [canon(U.hostRejected('intent'))],
  limits: [{ reason: 'rate', text: 'slow' }, { reason: 'rate' }, { reason: 'rate', text: '' }]
    .map((c) => ({ ...c, out: canon(U.hostLimit(c.reason, c.text)) })),
};
const checks = [{ name: 'ui2', out: canon(out), spec: out }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(out).length);
