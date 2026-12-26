// tools/dump-ui-misc.mjs
//
// public/js/ui/screenFit.js（异形屏适配）、notices.js（公告视图）与对局界面判定的纯逻辑对拍
// （0.4 已删 trophies.js 的奖杯等级）。模块顶层依赖 vendor/preact 组件与 store / data，用 detailpanel-stub-loader.mjs 兜住。
// 用法：node --experimental-loader ./tools/detailpanel-stub-loader.mjs tools/dump-ui-misc.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uimisc.dump.json');
const F = await import('../reference/app/public/js/ui/screenFit.js');
const MC = await import('../reference/app/public/js/ui/matchChrome.js');
const DP = await import('../reference/app/public/js/ui/downedPlate.js');
const PB = await import('../reference/app/public/js/ui/protocolBoot.js');
const OO = await import('../reference/app/public/js/ui/offerOverlay.js');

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

const FITS = [
  null, {}, { l: 0, r: 0, t: 0, b: 0 }, { l: 12, r: -12, t: 100, b: -100 },
  { l: 150, r: -150, t: 3.4, b: 3.6 }, { l: '20', r: 'x', t: null, b: true },
  [1, 2, 3], { l: 1e9, r: -1e9 },
];
const PXS = [0, 100, -100, 12, -12, 3, '40', null, 'x'];
const SLIDERS = [50, 0, 100, 56, 44, '60', null];

// ---- matchChrome / matchFlow / downedPlate / protocolBoot / offerOverlay ----
const AWAY_CASES = [
  [{ match: { public: {} } }, { match: { public: {} } }],
  [{}, { match: { public: {} } }],
  [{ match: { result: {} } }, {}],
  [{ match: { result: {}, public: {} } }, { match: { public: {} } }],
  [{ match: { result: {} } }, { match: { result: {} } }],
  [null, null],
  [{ match: { public: null } }, { match: { public: {} } }],
];
const BOOT_N = [0, 1, 2, 3, 4, 5, 6, 7, 2.5, -1];
const DOWNED_CASES = [
  { was: true, alive: false, spectator: false, pub: { players: [{ playerId: 'p2' }] }, myId: 'p1' },
  { was: true, alive: false, spectator: false, pub: { players: [{ playerId: 'p1', alive: false }, { playerId: 'p2', alive: false }] }, myId: 'p1' },
  { was: false, alive: false, spectator: false, pub: { players: [{ playerId: 'p2' }] }, myId: 'p1' },
  { was: true, alive: true, spectator: false, pub: { players: [{ playerId: 'p2' }] }, myId: 'p1' },
  { was: true, alive: false, spectator: true, pub: { players: [{ playerId: 'p2' }] }, myId: 'p1' },
  { was: true, alive: false, spectator: false, pub: null, myId: 'p1' },
  { was: true, alive: false, spectator: false, pub: { players: [{ playerId: 'p2' }, { playerId: 'p3', alive: false }] } },
  { was: true, alive: false, spectator: false, pub: { players: [{ playerId: 'p1', alive: false }, null] }, myId: 'p1' },
];
const OFFERS = [
  { id: 'o1', seq: 1, quorum: 'all', seats: [{ playerId: 'p1', picked: false }, { playerId: 'p2', picked: false }] },
  { id: 'o2', seq: 2, quorum: 'none', seats: [{ playerId: 'p1', picked: false }] },
  { id: 'o3', seq: 3, quorum: 'none', seats: [{ playerId: 'p1', picked: true }] },
  { id: 'o4', seq: 4, quorum: 'all', seats: [{ playerId: 'p2', picked: false }] },
];
const SEAT_CASES = [[OFFERS[0], 'p1'], [OFFERS[0], 'px'], [null, 'p1'], [{ seq: 1 }, 'p1']];
const PICK_CASES = [
  [OFFERS[0], 'p1', false, null], [OFFERS[0], 'p1', true, null], [OFFERS[0], 'p1', false, {}],
  [OFFERS[2], 'p1', false, null], [OFFERS[0], 'px', false, null], [OFFERS[3], 'p1', false, null],
];
const BLOCK_CASES = [null, [], [OFFERS[1]], [OFFERS[0]], [OFFERS[1], OFFERS[3]]];
const VISIBLE_CASES = [
  [OFFERS, 'p1', null, null],
  [[OFFERS[1], OFFERS[2]], 'p1', null, null],
  [[OFFERS[1], OFFERS[2]], 'p1', [2], null],
  [[OFFERS[2]], 'p1', null, null],
  [OFFERS, 'p1', [], { seq: 2, picked: false }],
  [OFFERS, 'p1', [], { seq: 3, picked: true }],
  [OFFERS, 'px', null, null],
  [[], 'p1', null, null],
];

const outs = {
  fitSides: F.FIT_SIDES,
  fitConst: { FIT_MIN: F.FIT_MIN, FIT_MAX: F.FIT_MAX, MID: F.MID, PX_PER_STEP: F.PX_PER_STEP },
  sanitize: FITS.map((v) => F.sanitizeFit(v)),
  slider: PXS.map((px) => F.sliderOf(px)),
  px: SLIDERS.map((v) => F.pxOf(v)),
  exitText: MC.EXIT_TEXT,
  away: AWAY_CASES.map(([s, prev]) => MC.awayEnds(s, prev)),
  bootLeave: PB.BOOT_LEAVE_MS,
  boot: BOOT_N.map((n) => PB.bootLayout(n)),
  downed: DOWNED_CASES.map((o) => DP.downedDue(o)),
  offerSeat: SEAT_CASES.map(([offer, id]) => OO.offerSeat(offer, id)),
  offerPickable: PICK_CASES.map(([offer, id, ro, busy]) => OO.offerPickable(offer, id, ro, busy)),
  offerBlocks: BLOCK_CASES.map((offers) => OO.offerBlocksPrep(offers)),
  offerVisible: VISIBLE_CASES.map(([offers, id, dismissed, selected]) => OO.offerVisible(offers, id, dismissed ?? [], selected)),
};

const checks = [{
  name: 'uimisc',
  out: canon(outs),
  spec: {
    fits: FITS, pxs: PXS, sliders: SLIDERS,
    awayCases: AWAY_CASES, bootN: BOOT_N, downedCases: DOWNED_CASES,
    offers: OFFERS, seatCases: SEAT_CASES, pickCases: PICK_CASES, blockCases: BLOCK_CASES,
    visibleCases: VISIBLE_CASES,
  },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
