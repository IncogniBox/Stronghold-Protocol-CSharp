// tools/dump-ui-phases.mjs
//
// public/js/ui/gameLogic/phases.js + ui/matchStatus.js(bossLevelSeconds) + ui/gameLogic/draft.js(normalizeSp) 的对拍。
// 用法：node tools/dump-ui-phases.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uiphases.dump.json');
const P = await import('../reference/app/public/js/ui/gameLogic/phases.js');
const D = await import('../reference/app/public/js/ui/gameLogic/draft.js');
const M = await import('../reference/app/public/js/ui/matchStatus.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()]);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const PHASES = ['LOBBY', 'INFO_CHECK', 'BAND_DRAFT', 'CUSTOM_CHECK', 'BATTLE_CHECK', 'ROUND_START', 'SP_DRAFT', 'PREP',
  'COMBAT', 'UNITE', 'SETTLE', 'FINAL_ASSAULT', 'HIDDEN_CORE', 'RESULT', 'NOPE', null, ''];

const PUB = {
  round: 3,
  players: [{ playerId: 'p1', seat: 0, name: '甲' }, { playerId: 'p2', seat: 1, name: '' }, { playerId: 'p3', seat: 2 }],
  unite: { helpers: ['p1', 'p3', 'x'] },
};

const COSTS = [
  null, {}, { leaks: 3 }, { leaks: -2 }, { leaks: 3.7, cap: 2 }, { leaks: '3' }, { leaks: 3, cap: 0 },
  { leaks: 12, cap: 5, unite: true },
];
const SFX = [
  [null, null], [{ leaks: 2 }, null], [{ leaks: 0 }, null], [{ leaks: 0, unite: true }, null],
  [{ leaks: 4 }, 0], [{ leaks: 4 }, '0'], [{ leaks: 4 }, 2], [{ leaks: 0, unite: true }, 0], [{ leaks: 4 }, null],
];
const UNITES = [
  null, { through: 0 }, { through: 0, losses: { p1: 0 } }, { through: 1, losses: { p1: 3 } },
  { through: 2, losses: { p1: 0 } }, { through: 2, losses: { p1: 3, p2: 0 } }, { through: -1, losses: {} },
  { through: '1', losses: { p1: 2 } }, { through: 1, losses: {} }, { through: 1, losses: 'x' },
];

const BOARDS = [
  null,
  [],
  [
    { uid: 3, kind: 'token', row: 9, col: 2 },
    { uid: 1, kind: 'chess', row: 10, col: 3 },
    { uid: 2, kind: 'chess', row: 11, col: 2 },
    { uid: 4, kind: 'chess', row: 11, col: 2 },
    { uid: 9, kind: 'item', row: 9, col: 9 },
  ],
  [{ uid: 1.5, kind: 'chess', row: 1, col: 1 }, { uid: 5, kind: 'chess', row: 1 }],
];
const REPLAY = [
  { phase: 'ROUND_START', round: 2, replayed: null, ownBoard: true, board: BOARDS[2] },
  { phase: 'ROUND_START', round: 2, replayed: 2, ownBoard: true, board: BOARDS[2] },
  { phase: 'ROUND_START', round: 2.5, replayed: null, ownBoard: true, board: BOARDS[2] },
  { phase: 'PREP', round: 2, replayed: null, ownBoard: true, board: BOARDS[2] },
  { phase: 'ROUND_START', round: 2, replayed: null, ownBoard: false, board: BOARDS[2] },
  { phase: 'ROUND_START', round: 2, replayed: null, ownBoard: true, board: [] },
];
const COUNTS = [
  [null, 1000, 30, 10], [0, 1000, 30, 10], [13000, 10000, 30, 10], [14000, 10000, 30, 10],
  [10000, 10000, 30, 10], [20000, 10000, null, 10], [12000, 10000, 4, 3], [900, 1000, 30, 10],
];

const CONFIG = {
  timers: { infoCheck: 20, bandTurn: 25, battleCheck: 4, spFirst: 40, spTurn: 12,
    enterSteps: [{ step: 'CUSTOM_CHECK', time: 45 }] },
  modes: { m1: { rounds: { '1': { prepTime: 60, combatTimeLimit: 90, levelMaxPlayTime: 150 }, '2': {} } } },
};
const SP_FIRST = { family: 'sp', cards: ['a', 'b'], order: ['p1', 'p2'], picks: {} };
const SP_PICKED = { cards: [{ id: 'a' }, { id: 'b' }], order: ['p1', 'p2'], picks: { p1: 1 } };
const PUB_CASES = [
  { phase: 'INFO_CHECK', modeId: 'm1', round: 1 },
  { phase: 'BAND_DRAFT', modeId: 'm1', round: 1, draft: { turnSeconds: 33 } },
  { phase: 'BATTLE_CHECK', modeId: 'm1', round: 1 },
  { phase: 'CUSTOM_CHECK', modeId: 'm1', round: 1 },
  { phase: 'SP_DRAFT', modeId: 'm1', round: 1, sp: SP_FIRST, players: [{ playerId: 'p1' }] },
  { phase: 'SP_DRAFT', modeId: 'm1', round: 1, sp: SP_PICKED, players: [{ playerId: 'p1' }] },
  { phase: 'PREP', modeId: 'm1', round: 1 },
  { phase: 'COMBAT', modeId: 'm1', round: 1 },
  { phase: 'UNITE', modeId: 'm1', round: 1 },
  { phase: 'FINAL_ASSAULT', modeId: 'm1', round: 1 },
  { phase: 'HIDDEN_CORE', modeId: 'm1', round: 2 },
  { phase: 'UNKNOWN', modeId: 'm1', round: 1 },
  null,
];
const BOSS_CASES = [
  { phase: 'FINAL_ASSAULT', modeId: 'm1', round: 1 },
  { phase: 'HIDDEN_CORE', modeId: 'm1', round: 2 },
  { phase: 'PREP', modeId: 'm1', round: 1 },
  null,
];

const SP_CASES = [
  null,
  {},
  SP_FIRST,
  SP_PICKED,
  { cards: ['a', 'b', 'c'], order: ['p1', 'p2'], picks: [{ playerId: 'p1', idx: 2 }, 1] },
  { cards: ['a'], order: ['p1'], picks: { p1: 0 }, taken: { 0: 'p1' }, turn: 'p1' },
  { cards: ['a', 'b'], order: ['p1', 'p2'], picks: { p1: 9 }, turn: 1 },
  { cards: [{ id: 'x', takenBy: 'p2' }], picks: { p2: 0 }, turn: 'p2', family: 'f', name: 'N', desc: 'D', untimed: true },
  { cards: ['a', 'b'], order: ['p1'], picks: [null, { playerId: 'p2', idx: 1 }], turn: 5 },
];
const SP_OUT = SP_CASES.map((sp) => {
  const s = D.normalizeSp(sp, [{ playerId: 'p1' }, { playerId: 'p2' }, null]);
  if (s === null) return null;
  return {
    family: s.family, name: s.name, desc: s.desc, untimed: s.untimed,
    cards: s.cards, order: s.order, turnPid: s.turnPid,
    pickOf: [...s.pickOf.entries()], takenBy: [...s.takenBy.entries()], pickedCount: s.pickedCount,
  };
});

const DRAFT_CASES = [
  null,
  {},
  { order: ['p2', 'p1'], turn: 0, picks: { p1: 'b1' } },
  { turn: 1, picks: ['b1', 'b2'] },
  { order: ['p1', 'p2'], turn: 'p2', picks: [{ playerId: 'p2', bandId: 'b9' }, null] },
  { order: ['p1', 'p2'], picks: ['b1', 'b2'], skips: { p1: 1, p2: 2.5, p3: 'x' } },
  { order: ['p1'], picks: [], skipsLeft: { p1: 0 } },
  { order: [], turn: 0, picks: { p1: 'b1' } },
  { order: ['p1', 'p2'], picks: { p1: '', p2: 'b2' }, region: 'x' },
];
const DRAFT_OUT = DRAFT_CASES.map((d) => {
  const r = D.normalizeDraft(d, [{ playerId: 'p1' }, { playerId: 'p2' }, null]);
  return {
    order: r.order, turnPid: r.turnPid ?? null,
    picks: [...r.picks.entries()], skipsLeft: [...r.skipsLeft.entries()], done: r.done,
  };
});

const PERSONAL_CASES = [
  { pub: { phase: 'PREP', round: 2 }, myId: 'p1',
    priv: { playerId: 'p1', personalChoice: { kind: 'recon', round: 2, id: 'c1', cards: ['a', 'b', 'c'] } } },
  { pub: { phase: 'PREP', round: 2 }, myId: 'p1',
    priv: { playerId: 'p1', personalChoice: { round: 2, id: 'c2', cards: [{ id: 'a' }, { id: 'b' }] } } },
  { pub: { phase: 'PREP', round: 2 }, myId: 'p1',
    priv: { playerId: 'p1', alive: true, personalChoice: { kind: 'recon', round: 2, id: 'c3', cards: [] } } },
  { pub: { phase: 'COMBAT', round: 2 }, myId: 'p1',
    priv: { playerId: 'p1', personalChoice: { kind: 'recon', round: 2, id: 'c4', cards: ['a'] } } },
  { pub: { phase: 'PREP', round: 3 }, myId: 'p1',
    priv: { playerId: 'p1', personalChoice: { kind: 'recon', round: 2, id: 'c5', cards: ['a'] } } },
  { pub: { phase: 'PREP', round: 2 }, myId: 'p1',
    priv: { playerId: 'p1', personalChoice: { kind: 'recon', round: '2', id: 'c6', cards: ['a'] } } },
  { pub: { phase: 'PREP', round: 2 }, myId: 'p1',
    priv: { playerId: 'p2', personalChoice: { kind: 'recon', round: 2, id: 'c7', cards: ['a'] } } },
  { pub: { phase: 'PREP', round: 2 }, myId: 'p1',
    priv: { playerId: 'p1', alive: false, personalChoice: { kind: 'recon', round: 2, id: 'c8', cards: ['a'] } } },
  { pub: { phase: 'PREP', round: 2 }, myId: 'p1', priv: { playerId: 'p1' } },
  { pub: { phase: 'PREP', round: 2 }, myId: 'p1', priv: null },
  { pub: null, myId: 'p1', priv: { playerId: 'p1', personalChoice: { kind: 'recon', round: 2, id: 'c9' } } },
  { pub: { phase: 'PREP' }, myId: 'p1', priv: { playerId: 'p1', personalChoice: { id: 'c10' } } },
];
const PERSONAL_OUT = PERSONAL_CASES.map((c) => {
  const r = D.normalizePersonalChoice(c.pub, c.priv, c.myId);
  if (r === null) return null;
  return {
    family: r.family, name: r.name, desc: r.desc, untimed: r.untimed,
    cards: r.cards, order: r.order, turnPid: r.turnPid,
    pickOf: [...r.pickOf.entries()], takenBy: [...r.takenBy.entries()], pickedCount: r.pickedCount, id: r.id,
  };
});

const outs = {
  modes: PHASES.map((p) => P.phaseMode(p)),
  combat: PHASES.map((p) => P.isCombatPhase(p)),
  dead: PHASES.map((p) => [P.showDeadPill(true, p), P.showDeadPill(false, p)]),
  boss: PHASES.map((p) => P.isBossPhase(p)),
  banners: PHASES.map((p) => P.phaseBanner(p, PUB)),
  bannerViewer: [
    P.phaseBanner('ROUND_START', PUB, { alive: false }),
    P.phaseBanner('ROUND_START', PUB, { spectator: true }),
    P.phaseBanner('UNITE', { round: 1, players: [{ playerId: 'p1', name: '甲' }], unite: { helpers: ['p1'] } }),
    P.phaseBanner('UNITE', { round: 1, players: [], unite: { helpers: ['zz'] } }),
  ],
  resultMs: P.RESULT_BOX_MS,
  loss: COSTS.map((c) => P.ownRoundLoss(c)),
  sfx: SFX.map(([c, u]) => P.battleOverSfx(c, u)),
  box: [0, 2, 2.9, -1].map((n) => P.roundResultBox(n)),
  uniteBox: UNITES.map((res) => ({ a: P.uniteResultBox(res, 'p1'), b: P.uniteResultBox(res, null) })),
  battleBox: COSTS.map((c) => P.battleResultBox(c)),
  capsule: PHASES.map((p) => P.prepCapsuleLabel(p)),
  order: BOARDS.map((b) => P.deployOrder(b)),
  replay: REPLAY.map((r) => P.roundStartReplay(r)),
  countdown: COUNTS.map(([d, n, t, w]) => P.countdownState(d, n, t, w)),
  total: PUB_CASES.map((p) => P.phaseTotalSeconds(p, CONFIG, 'p1')),
  bossSeconds: BOSS_CASES.map((p) => M.bossLevelSeconds(p, CONFIG)),
  sp: SP_OUT,
  draft: DRAFT_OUT,
  personal: PERSONAL_OUT,
};

const checks = [{
  name: 'uiphases', out: canon(outs),
  spec: {
    phases: PHASES, pub: PUB, costs: COSTS, sfx: SFX, unites: UNITES, boards: BOARDS, replay: REPLAY,
    counts: COUNTS, config: CONFIG, pubCases: PUB_CASES, bossCases: BOSS_CASES, spCases: SP_CASES,
    draftCases: DRAFT_CASES,
    personalCases: PERSONAL_CASES,
    players: [{ playerId: 'p1' }, { playerId: 'p2' }, null],
  },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
