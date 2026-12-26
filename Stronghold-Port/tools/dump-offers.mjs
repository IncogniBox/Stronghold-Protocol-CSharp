// tools/dump-offers.mjs
//
// shared/plugins/offers.js 的对拍：常量 / readRounds / roundsMatch / roundsText / effectProblem /
// readOfferCards / readOfferFile / offerAt / offersAt / offerProblem。
// 用法：node tools/dump-offers.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/offers.dump.json');
const O = await import('../reference/app/shared/plugins/offers.js');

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

const valid = {
  offer: 1, id: 'draft', when: { at: 'battleCheck' }, options: { source: 'cards.json' },
};

// ---- 常量 ----------------------------------------------------------------------------------------------
const constants = canon({
  OFFERS_PART: O.OFFERS_PART,
  OFFERS_PERMISSION: O.OFFERS_PERMISSION,
  OFFER_FILE_VERSION: O.OFFER_FILE_VERSION,
  OFFER_WHEN: O.OFFER_WHEN,
  OFFER_QUORUM: O.OFFER_QUORUM,
  OFFER_TIMEOUT: O.OFFER_TIMEOUT,
  OFFER_DEFER: O.OFFER_DEFER,
  OFFER_EFFECTS: O.OFFER_EFFECTS,
  OFFER_ICONS: O.OFFER_ICONS,
  OFFER_CARDS_MAX: O.OFFER_CARDS_MAX,
  OFFER_NAMES: O.OFFER_NAMES,
  OFFER_ROUND_MAX: O.OFFER_ROUND_MAX,
});

// ---- readRounds ----------------------------------------------------------------------------------------
const roundInputs = [
  null, 'any', 'ANY', ' any', '', [], [1], [3, 1, 3, 2], [1, 99], [0], [100], [1.5], ['1'], [true],
  Array.from({ length: 64 }, (_, i) => (i % 99) + 1),
  Array.from({ length: 65 }, (_, i) => (i % 99) + 1),
  { every: 1 }, { every: 32 }, { every: 33 }, { every: 0 }, { every: 2.5 }, { every: '2' },
  { every: 2, extra: 1 }, { from: 1, to: 3 }, { from: 3, to: 1 }, { from: 1 }, { to: 2 },
  { from: 1, to: 99 }, { from: 0, to: 2 }, { from: 1, to: 100 }, { from: 1, to: 2, extra: 3 },
  42, true, '2',
];
const rounds = roundInputs.map((v) => ({ v: v ?? null, out: canon(O.readRounds(v)) }));

// ---- roundsMatch / roundsText --------------------------------------------------------------------------
const exprs = [
  null,
  O.readRounds('any'),
  O.readRounds([1, 3]),
  O.readRounds({ every: 2 }),
  O.readRounds({ from: 2, to: 4 }),
];
const roundValues = [0, 1, 2, 3, 4, 5, 6, 1.5, '2', null, true];
const match = [];
const text = [];
for (const expr of exprs) {
  text.push({ expr: expr ?? null, out: canon(O.roundsText(expr)) });
  for (const round of roundValues) {
    match.push({ expr: expr ?? null, round: round ?? null, out: canon(O.roundsMatch(expr, round)) });
  }
}

// ---- effectProblem -------------------------------------------------------------------------------------
const long = 'x'.repeat(65);
const effects = [
  null, 5, 'x', [], {}, { funds: 0 }, { funds: 1000 }, { funds: 1001 }, { funds: -1 }, { funds: 1.5 },
  { funds: '5' }, { pendingFunds: 5 }, { freeRefresh: 1 }, { freeRefresh: 0 }, { freeRefresh: 6 },
  { freeRefresh: 7 }, { layers: { bond: 'b', count: 1 } }, { layers: { bond: 'b', count: 0 } },
  { layers: { bond: 'b', count: 1000 } }, { layers: { bond: 1, count: 1 } },
  { layers: { bond: 'b', count: 1, extra: 1 } }, { layers: { bond: long, count: 1 } },
  { layers: { bond: 'b' } }, { item: '' }, { item: '  ' }, { item: 'a' }, { item: long }, { chess: 'a' },
  { item: 'a', funds: 1 }, { funds: 1, extra: 0 },
];
const effectCases = effects.map((effect) => ({
  effect: effect ?? null,
  at: 'cards[0].apply',
  out: canon(O.effectProblem(effect, 'cards[0].apply')),
}));

// ---- readOfferCards ------------------------------------------------------------------------------------
const cards = [
  { name: 'readOfferCards', raw: null, offer: { slots: 1 } },
  { name: 'empty object', raw: {}, offer: { slots: 1 } },
  { name: 'empty array', raw: [], offer: { slots: 1 } },
  { name: 'too few', raw: [{ id: 'a', name: 'A', desc: 'd', icon: 'funds' }], offer: { slots: 2 } },
  {
    name: 'one valid',
    raw: [{ id: 'a', name: 'A', desc: 'd', icon: 'funds', apply: { funds: 5 } }],
    offer: { slots: 1 },
  },
  {
    name: 'two valid via cards',
    raw: { cards: [
      { id: 'a', name: 'A', desc: 'd', icon: 'funds' },
      { id: 'b', name: 'B', desc: 'd', icon: 'item' },
    ] },
    offer: { slots: 2, apply: { item: 'x' } },
  },
  { name: 'not object card', raw: [5], offer: { slots: 1 } },
  { name: 'bad id', raw: [{ id: 'Bad', name: 'A', desc: 'd', icon: 'funds', apply: { funds: 1 } }], offer: { slots: 1 } },
  {
    name: 'duplicate id',
    raw: [
      { id: 'a', name: 'A', desc: 'd', icon: 'funds', apply: { funds: 1 } },
      { id: 'a', name: 'B', desc: 'd', icon: 'funds', apply: { funds: 1 } },
    ],
    offer: { slots: 1 },
  },
  { name: 'name empty', raw: [{ id: 'a', name: '  ', desc: 'd', icon: 'funds', apply: { funds: 1 } }], offer: { slots: 1 } },
  { name: 'name 81', raw: [{ id: 'a', name: 'n'.repeat(81), desc: 'd', icon: 'funds', apply: { funds: 1 } }], offer: { slots: 1 } },
  { name: 'name 80 emoji', raw: [{ id: 'a', name: '😀'.repeat(40), desc: 'd', icon: 'funds', apply: { funds: 1 } }], offer: { slots: 1 } },
  { name: 'name 82 emoji', raw: [{ id: 'a', name: '😀'.repeat(41), desc: 'd', icon: 'funds', apply: { funds: 1 } }], offer: { slots: 1 } },
  { name: 'desc 241', raw: [{ id: 'a', name: 'A', desc: 'd'.repeat(241), icon: 'funds', apply: { funds: 1 } }], offer: { slots: 1 } },
  { name: 'bad icon', raw: [{ id: 'a', name: 'A', desc: 'd', icon: 'x', apply: { funds: 1 } }], offer: { slots: 1 } },
  { name: 'bad apply', raw: [{ id: 'a', name: 'A', desc: 'd', icon: 'funds', apply: { funds: 5000 } }], offer: { slots: 1 } },
  { name: 'no apply anywhere', raw: [{ id: 'a', name: 'A', desc: 'd', icon: 'funds' }], offer: { slots: 1 } },
  {
    name: '129 cards',
    raw: Array.from({ length: 129 }, (_, i) => ({ id: 'c' + i, name: 'A', desc: 'd', icon: 'funds' })),
    offer: { slots: 1 },
  },
];
const cardCases = cards.map((c) => ({
  name: c.name, raw: c.raw ?? null, offer: c.offer,
  out: canon(O.readOfferCards(c.raw, c.offer)),
}));

// ---- readOfferFile -------------------------------------------------------------------------------------
const noOffer = { id: 'draft', when: { at: 'prep' }, options: { source: 'c.json' } };
const files = [
  { name: 'null', raw: null },
  { name: 'number', raw: 5 },
  { name: 'rel only', raw: null, rel: 'window-a' },
  { name: 'minimal', raw: valid },
  {
    name: 'full',
    raw: {
      offer: 1, id: 'draft', when: { at: ['prep', 'battleCheck'], rounds: 'any' },
      windowSec: 30, quorum: 'majority', onTimeout: 'skip', defer: ['prepSettle'], slots: 2,
      refresh: { perSlot: 1 }, options: { source: 'cards.json' }, apply: { funds: 10 },
    },
  },
  {
    name: 'rounds list and apply',
    raw: {
      offer: 1, id: 'draft', when: { at: ['prep'], rounds: [3, 1, 3] },
      options: { source: 'pools/cards.json' },
    },
  },
  { name: 'offer missing', raw: noOffer },
  { name: 'offer null', raw: { ...valid, offer: null } },
  { name: 'offer string', raw: { ...valid, offer: '1' } },
  { name: 'offer 2', raw: { ...valid, offer: 2 } },
  { name: 'id missing', raw: { ...valid, id: undefined } },
  { name: 'id upper', raw: { ...valid, id: 'ABC' } },
  { name: 'id padded', raw: { ...valid, id: '  abc  ' } },
  { name: 'id one', raw: { ...valid, id: 'a' } },
  { name: 'id 33', raw: { ...valid, id: 'a' + 'b'.repeat(32) } },
  { name: 'when missing', raw: { ...valid, when: undefined } },
  { name: 'when null', raw: { ...valid, when: null } },
  { name: 'when string', raw: { ...valid, when: 'prep' } },
  { name: 'when empty', raw: { ...valid, when: {} } },
  { name: 'at empty', raw: { ...valid, when: { at: [] } } },
  { name: 'at string', raw: { ...valid, when: { at: 'prep' } } },
  { name: 'at both', raw: { ...valid, when: { at: ['prep', 'battleCheck'] } } },
  { name: 'at dup', raw: { ...valid, when: { at: ['prep', 'prep'] } } },
  { name: 'at bad', raw: { ...valid, when: { at: ['prep', 'x'] } } },
  { name: 'at null', raw: { ...valid, when: { at: null } } },
  { name: 'rounds any', raw: { ...valid, when: { at: 'prep', rounds: 'any' } } },
  { name: 'rounds null', raw: { ...valid, when: { at: 'prep', rounds: null } } },
  { name: 'rounds nope', raw: { ...valid, when: { at: 'prep', rounds: 'nope' } } },
  { name: 'rounds list', raw: { ...valid, when: { at: 'prep', rounds: [5, 2] } } },
  { name: 'rounds every', raw: { ...valid, when: { at: 'prep', rounds: { every: 3 } } } },
  { name: 'when extra', raw: { ...valid, when: { at: 'prep', extra: 1 } } },
  { name: 'window zero', raw: { ...valid, windowSec: 0 } },
  { name: 'window negative', raw: { ...valid, windowSec: -1 } },
  { name: 'window max', raw: { ...valid, windowSec: 300 } },
  { name: 'window too big', raw: { ...valid, windowSec: 301 } },
  { name: 'window fraction', raw: { ...valid, windowSec: 1.5 } },
  { name: 'window string', raw: { ...valid, windowSec: '5' } },
  { name: 'window null', raw: { ...valid, windowSec: null } },
  { name: 'quorum all', raw: { ...valid, quorum: 'all' } },
  { name: 'quorum upper', raw: { ...valid, quorum: 'ALL' } },
  { name: 'quorum number', raw: { ...valid, quorum: 5 } },
  { name: 'quorum null', raw: { ...valid, quorum: null } },
  { name: 'timeout bot', raw: { ...valid, onTimeout: 'bot' } },
  { name: 'timeout later', raw: { ...valid, onTimeout: 'later' } },
  { name: 'defer ok', raw: { ...valid, defer: ['prepSettle'] } },
  { name: 'defer empty', raw: { ...valid, defer: [] } },
  { name: 'defer dup', raw: { ...valid, defer: ['prepSettle', 'prepSettle'] } },
  { name: 'defer string', raw: { ...valid, defer: 'prepSettle' } },
  { name: 'defer bad', raw: { ...valid, defer: ['x'] } },
  { name: 'defer null', raw: { ...valid, defer: null } },
  { name: 'slots one', raw: { ...valid, slots: 1 } },
  { name: 'slots zero', raw: { ...valid, slots: 0 } },
  { name: 'slots max', raw: { ...valid, slots: 6 } },
  { name: 'slots too big', raw: { ...valid, slots: 7 } },
  { name: 'slots fraction', raw: { ...valid, slots: 1.5 } },
  { name: 'slots null', raw: { ...valid, slots: null } },
  { name: 'refresh zero', raw: { ...valid, refresh: { perSlot: 0 } } },
  { name: 'refresh two', raw: { ...valid, refresh: { perSlot: 2 } } },
  { name: 'refresh three', raw: { ...valid, refresh: { perSlot: 3 } } },
  { name: 'refresh extra', raw: { ...valid, refresh: { perSlot: 1, extra: 1 } } },
  { name: 'refresh empty', raw: { ...valid, refresh: {} } },
  { name: 'refresh number', raw: { ...valid, refresh: 5 } },
  { name: 'refresh null', raw: { ...valid, refresh: null } },
  { name: 'shared object', raw: { ...valid, shared: {} } },
  { name: 'shared null', raw: { ...valid, shared: null } },
  { name: 'options null', raw: { ...valid, options: null } },
  { name: 'options empty', raw: { ...valid, options: {} } },
  { name: 'options blank', raw: { ...valid, options: { source: '' } } },
  { name: 'options padded', raw: { ...valid, options: { source: '  a.json  ' } } },
  { name: 'options dotdot', raw: { ...valid, options: { source: '../x.json' } } },
  { name: 'options absolute', raw: { ...valid, options: { source: '/x.json' } } },
  { name: 'options backslash', raw: { ...valid, options: { source: 'a\\x.json' } } },
  { name: 'options colon', raw: { ...valid, options: { source: 'C:x.json' } } },
  { name: 'options txt', raw: { ...valid, options: { source: 'a.txt' } } },
  { name: 'options tiers', raw: { ...valid, options: { source: 'a.json', tiers: [1] } } },
  { name: 'options extra', raw: { ...valid, options: { source: 'a.json', extra: 1 } } },
  { name: 'options string', raw: { ...valid, options: 'a.json' } },
  { name: 'apply null', raw: { ...valid, apply: null } },
  { name: 'apply funds', raw: { ...valid, apply: { funds: 5 } } },
  { name: 'apply too big', raw: { ...valid, apply: { funds: 1001 } } },
  { name: 'apply empty', raw: { ...valid, apply: {} } },
  { name: 'apply layers', raw: { ...valid, apply: { layers: { bond: 'b', count: 2 } } } },
  { name: 'top extra', raw: { ...valid, extra: true } },
  {
    name: 'warnings only',
    raw: { ...valid, when: { at: 'prep', extra: 1 }, options: { source: 'a.json', tiers: [1] }, note: 'x' },
  },
  { name: 'rel and plugin', raw: valid, rel: 'win-a', pluginId: 'demo-plugin' },
];
const fileCases = files.map((f) => ({
  name: f.name, raw: f.raw ?? null, rel: f.rel ?? '', pluginId: f.pluginId ?? '',
  out: canon(O.readOfferFile(f.raw, { pluginId: f.pluginId ?? '', rel: f.rel ?? '' })),
}));

// ---- offerAt / offersAt --------------------------------------------------------------------------------
const atOffers = [
  null,
  { when: { at: ['prep'] }, rounds: O.readRounds('any') },
  { when: { at: ['battleCheck'] }, rounds: O.readRounds({ every: 2 }) },
  { when: { at: ['prep', 'battleCheck'] }, rounds: O.readRounds({ from: 2, to: 4 }) },
  { when: { at: ['prep'] }, rounds: null },
];
const qs = [
  { at: 'prep', round: 1 }, { at: 'prep', round: 2 }, { at: 'prep', round: 4 },
  { at: 'prep', round: 5 }, { at: 'prep', round: 1.5 }, { at: 'battleCheck', round: 3 },
  { at: 'other', round: 3 }, { at: 'battleCheck', round: 0 },
];
const at = [];
for (const offer of atOffers) {
  for (const q of qs) at.push({ offer: offer ?? null, q, out: canon(O.offerAt(offer, q)) });
}

const plugins = [
  {
    id: 'plug-a',
    offers: [
      { when: { at: ['prep'] }, rounds: O.readRounds('any') },
      { when: { at: ['battleCheck'] }, rounds: O.readRounds({ from: 2, to: 3 }) },
    ],
  },
  {
    pluginId: 'plug-b',
    offers: [{ when: { at: ['prep'] }, rounds: O.readRounds([2]) }],
  },
  { pluginId: 'plug-c', when: { at: ['prep'] }, rounds: O.readRounds([1, 3]) },
  { pluginId: 'plug-d', when: { at: ['prep'] }, rounds: O.readRounds({ every: 2 }) },
  { id: 'plug-e' },
  null,
  5,
];
const ats = [
  { plugins, q: { at: 'prep', round: 2 } },
  { plugins, q: { at: 'battleCheck', round: 2 } },
  { plugins, q: { at: 'prep', round: 3 } },
  { plugins: null, q: { at: 'prep', round: 1 } },
];
const atsCases = ats.map((c) => ({
  plugins: c.plugins ?? null, q: c.q, out: canon(O.offersAt(c.plugins, c.q)),
}));

const out = {
  constants,
  rounds,
  match,
  text,
  effects: effectCases,
  cards: cardCases,
  files: fileCases,
  at,
  ats: atsCases,
  problem: [canon(O.offerProblem('PLUGIN_OFFER_SHAPE', 'p', 'm'))],
};

const checks = [{ name: 'offers', out: canon(out), spec: out }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(out).length);
