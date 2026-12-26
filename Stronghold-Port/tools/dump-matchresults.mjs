// tools/dump-matchresults.mjs
//
// server/match/results.js 的对拍（评语分配 / MVP / 奖杯 / 奖励 / m.result 结算帧）。
// 真实 config.json（titles / trophies / rewards）+ tuning.json 的评语覆盖；三位合成棋手。
// 用法：node tools/dump-matchresults.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchresults.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const R = await import('../reference/app/server/match/results.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));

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

const config = read('config.json');
const tuning = read('tuning.json');
const bonds = { b1: { identifier: 1, name: 'B1' }, b2: { identifier: 2, name: 'B2' } };
const chess = {
  c1: { baseId: 'c1', chessId: 'c1', charId: 'ch1', tier: 3, bonds: ['b1'] },
  c2: { baseId: 'c2', chessId: 'c2', charId: 'ch2', tier: 2, bonds: [] },
  c3: { baseId: 'c3', chessId: 'c3', charId: 'ch3', tier: 4, bonds: ['b2'] },
};
const gd = new GameData({ config, tuning, bonds, chess, items: {}, tokens: {} }, 'mode_multi_hard');
gd.standIn = (id) => (id === 'c3' ? { standInFor: 'ch3' } : null);
const gdSolo = new GameData({ config, tuning, bonds, chess, items: {}, tokens: {} }, 'mode_single_funny');
gdSolo.standIn = gd.standIn;

const stats = (o) => Object.assign({
  dmgDealt: 0, kills: 0, leaks: 0, gold: 0, refreshes: 0, merges: 0, itemsEquipped: 0,
  bossDamage: 0, lpLost: 0, perfectRounds: 0, unitStats: new Map(),
}, o);
const mk = (seat, o = {}) => Object.assign({
  playerId: 'p' + seat, seat, alive: true, isBot: false, left: false, name: 'N' + seat,
  lp: 10, lpAtFinal: null, bandId: 'band_bldsk', eliminatedRound: null, creditedKills: 0,
  stats: stats(), bonds: {}, board: new Map(), diyPickOf: () => null, fieldsStandIn: () => false,
}, o, {
  activatedLayers() {
    let n = 0;
    for (const b of Object.values(this.bonds)) if (b && b.active) n += b.layers || 0;
    return n;
  },
});

const P = [
  mk(0, {
    lp: 12, lpAtFinal: null, creditedKills: 7,
    stats: stats({
      dmgDealt: 1234.6, kills: 9, leaks: 1, gold: 40, refreshes: 4, merges: 3, itemsEquipped: 2,
      bossDamage: 500.4, lpLost: 3, perfectRounds: 2,
      unitStats: new Map([['c1', { dmg: 100, kills: 2 }], ['c3', { dmg: 100, kills: 3 }], ['c2', { dmg: 0, kills: 0 }]]),
    }),
    bonds: { b1: { active: true, count: 2, layers: 1, tier: 1 }, b2: { active: false, count: 0, layers: 0 } },
    board: new Map([
      ['10,4', { kind: 'chess', id: 'c1', uid: 1, dir: 'UP', items: [{ id: 'e1' }] }],
      ['11,5', { kind: 'chess', id: 'c3', uid: 2, dir: 'DOWN', items: [] }],
      ['12,6', { kind: 'token', id: 'tk', uid: 3, items: [] }],
    ]),
    diyPickOf: (id) => (id === 'c1' ? { charId: 'ch1', skillIndex: 2, uniEquipId: 'm1' } : null),
    fieldsStandIn: (id) => id === 'c3',
  }),
  mk(1, {
    alive: false, eliminatedRound: 8, lp: 0,
    stats: stats({ dmgDealt: 300, kills: 2, merges: 1, lpLost: 9 }),
    bonds: { b1: { active: true, count: 1, layers: 0, tier: 1 } },
  }),
  mk(2, {
    lp: 20, lpAtFinal: 7,
    stats: stats({ dmgDealt: 50, kills: 1, bossDamage: 900, lpLost: 1, gold: 12 }),
    bonds: {},
  }),
];

put('assignTitles.win', [...R.assignTitles(gd, P, true).entries()].sort((a, b) => (a[0] < b[0] ? -1 : 1)));
put('assignTitles.lose', [...R.assignTitles(gd, P, false).entries()].sort((a, b) => (a[0] < b[0] ? -1 : 1)));

const mkMatch = (o = {}) => Object.assign({
  gd, players: new Map(P.map((p) => [p.playerId, p])), round: 14, bossRound: 14, teamLp: 120.7,
  modeId: 'mode_multi_hard', difficulty: 'HARD', stageId: 'act1autochess_m02',
  bossId: 'boss_1', hiddenBossId: 'boss_8', seed: 42, variant: false,
  sched: { now: () => 5000 }, startedAt: 1000, test: false, testActions: 0,
}, o);
const OUTCOME = { victory: true, hiddenReached: true, hiddenCleared: true, reason: 'CLEAR' };
put('buildResult.win', R.buildResult(mkMatch(), OUTCOME));
put('buildResult.lose', R.buildResult(mkMatch({ round: 9, teamLp: null }), { victory: false, hiddenReached: false, hiddenCleared: false, reason: 'LP' }));
put('buildResult.test', R.buildResult(mkMatch({ teamLp: null, test: true, testActions: 12, testReplayable: false }),
  { victory: true, hiddenReached: false, hiddenCleared: false, reason: 'CLEAR' }));
put('buildResult.solo', R.buildResult(mkMatch({ gd: gdSolo, difficulty: 'FUNNY', modeId: 'mode_single_funny', teamLp: null }), OUTCOME));

writeFileSync(OUT, JSON.stringify({ items: Object.entries(got).map(([name, want]) => ({ name, want })) }, null, 1));
console.log('matchresults: ' + Object.keys(got).length + ' items -> ' + OUT);
