// tools/dump-matchbanddraft.mjs
//
// server/match/match/phases.js 的策略起草助手对拍：humansFirst / draftTurn / bandTurnMs / bandTaken / defaultBand /
// timeoutBand / bandFocus / pickBand / skipBand / _applyBand。gd 用真实 GameData（mode_multi_hard）。
// 用法：node tools/dump-matchbanddraft.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbanddraft.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const PH = await import('../reference/app/server/match/match/phases.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const data = {
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  tokens: read('tokens.json'), chess: read('chess.json'), choices: read('choices.json'),
  items: read('items.json'), bands: read('bands.json'),
};
const gd = new GameData(data, 'mode_multi_hard');
const BANDS = gd.bandIds();
const B0 = BANDS[0], B1 = BANDS[1], DEF = gd.bandDraft.timeoutBandId;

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

const P = (pid, isBot) => ({ playerId: pid, isBot: !!isBot, bandId: null, lp: 0, alive: true });
const cases = [
  { order: ['p0', 'b0', 'p1', 'b1'], bots: ['b0', 'b1'], aiPicksLast: false, ops: [{ op: 'humans' }] },
  { order: ['p0', 'b0', 'p1', 'b1'], bots: ['b0', 'b1'], aiPicksLast: true, ops: [{ op: 'humans' }] },
  {
    players: [P('p0'), P('p1')], order: ['p0', 'p1'], idx: 0, ops: [{ op: 'turn' }],
  },
  {
    players: [P('p0'), P('p1')], order: ['p0', 'p1'], idx: 1, ops: [{ op: 'turn', idx: 0 }, { op: 'turn', idx: 5 }],
  },
  { players: [P('p0')], order: ['p0'], timerScale: 0.5, ops: [{ op: 'turnms', scale: 0.5 }, { op: 'turnms', scale: 1 }] },
  {
    players: [P('p0'), P('p1')], order: ['p0', 'p1'], picks: { p0: B0 },
    ops: [
      { op: 'taken', bandId: B0, pid: 'p1' }, { op: 'taken', bandId: B0, pid: 'p0' },
      { op: 'default', pid: 'p1' }, { op: 'timeout', pid: 'p1' },
      { op: 'focus', pid: 'p1', bandId: B1 }, { op: 'timeout', pid: 'p1' },
      { op: 'focus', pid: 'p1', bandId: null }, { op: 'timeout', pid: 'p1' },
    ],
  },
  {
    players: [P('p0'), P('p1')], order: ['p0', 'p1'], idx: 0,
    ops: [
      { op: 'pick', pid: 'p0', bandId: 'nope' },
      { op: 'pick', pid: 'p1', bandId: B1 },
      { op: 'pick', pid: 'p0', bandId: B1 },
      { op: 'pick', pid: 'p0', bandId: B0 },
      { op: 'pick', pid: 'p1', bandId: B1 },
      { op: 'pick', pid: 'p1', bandId: B1 },
    ],
  },
  {
    players: [P('p0'), P('p1')], order: ['p0', 'p1'], idx: 0, picks: { p0: DEF },
    ops: [{ op: 'pick', pid: 'p1', bandId: DEF }],
  },
  {
    players: [P('p0'), P('p1')], order: ['p0', 'p1'], idx: 0, isSolo: true,
    ops: [{ op: 'skip', pid: 'p0' }],
  },
  {
    players: [P('p0'), P('p1')], order: ['p0', 'p1'], idx: 0, skipsLeft: { p0: 0 },
    ops: [{ op: 'skip', pid: 'p0' }],
  },
  {
    players: [P('p0'), P('p1')], order: ['p0', 'p1'], idx: 1, skipsLeft: { p1: 1 },
    ops: [{ op: 'skip', pid: 'p1' }],
  },
  {
    players: [P('p0'), P('b0', true), P('p1')], bots: ['b0'], order: ['p0', 'b0', 'p1'], idx: 0,
    skipsLeft: { p0: 2 }, aiPicksLast: true,
    ops: [{ op: 'skip', pid: 'p0' }],
  },
  {
    players: [P('p0'), P('p1')], order: ['p0', 'p1'], idx: 0, picks: { p0: B0 },
    ops: [
      { op: 'apply', pid: 'p0', bandId: B1, dedupe: true },
      { op: 'apply', pid: 'p1', bandId: B0, dedupe: true },
      { op: 'apply', pid: 'p1', bandId: 'nope', dedupe: false },
    ],
  },
  {
    players: [P('p0')], order: ['p0'], phase: 'PREP',
    ops: [{ op: 'pick', pid: 'p0', bandId: B0 }, { op: 'focus', pid: 'p0', bandId: B0 }, { op: 'skip', pid: 'p0' }],
  },
];

const items = [];
const probes = { cases: [] };

cases.forEach((c, i) => {
  const players = new Map((c.players || []).map((p) => [p.playerId, { ...p }]));
  // 机器人座位也进 players（humansFirst 读它），但不进 state.players（与 C# 侧的 psById 对齐）
  for (const b of c.bots || []) if (!players.has(b)) players.set(b, { playerId: b, isBot: true, bandId: null, lp: 0 });
  const draft = c.order === undefined ? null : {
    order: c.order.slice(), idx: c.idx || 0,
    picks: { ...(c.picks || {}) }, skipsLeft: { ...(c.skipsLeft || {}) },
    focus: null, untimed: false, turnDeadline: 0,
  };
  const log = [];
  const m = Object.assign(Object.create(PH.MatchPhases.prototype), {
    phase: c.phase || 'BAND_DRAFT',
    aiPicksLast: !!c.aiPicksLast, isSolo: !!c.isSolo,
    gd, draft, players,
    timerScale: 1,
    scaled(ms) { return Math.max(0, Math.round(ms * this.timerScale)); },
    markPrivate(ps) { log.push(['markPrivate', ps.playerId]); },
    markPublic() { log.push(['markPublic']); },
    startDraftTurn() { log.push(['startDraftTurn']); },
  });
  const psOf = (pid) => players.get(pid) || { playerId: pid, isBot: (c.bots || []).includes(pid), bandId: null, lp: 0, alive: true };
  const outs = [];
  for (const op of c.ops || []) {
    switch (op.op) {
      case 'humans': outs.push(['humans', m.humansFirst(draft.order)]); break;
      case 'turn':
        if (op.idx !== undefined) draft.idx = op.idx;
        outs.push(['turn', m.draftTurn()]);
        break;
      case 'turnms':
        m.timerScale = op.scale;
        outs.push(['turnms', m.bandTurnMs()]);
        break;
      case 'taken': outs.push(['taken', m.bandTaken(op.bandId, op.pid)]); break;
      case 'default': outs.push(['default', m.defaultBand(op.pid)]); break;
      case 'timeout': outs.push(['timeout', m.timeoutBand(op.pid)]); break;
      case 'focus': outs.push(['focus', m.bandFocus(psOf(op.pid), op.bandId)]); break;
      case 'pick': outs.push(['pick', m.pickBand(psOf(op.pid), op.bandId)]); break;
      case 'skip': outs.push(['skip', m.skipBand(psOf(op.pid))]); break;
      case 'apply': m._applyBand(psOf(op.pid), op.bandId, { dedupe: !!op.dedupe }); outs.push(['apply', op.pid, op.bandId]); break;
      default: throw new Error('unknown op ' + op.op);
    }
  }
  const state = {
    order: draft ? draft.order : null,
    idx: draft ? draft.idx : null,
    picks: draft ? Object.entries(draft.picks).sort() : null,
    skipsLeft: draft ? Object.entries(draft.skipsLeft).sort() : null,
    focus: draft && draft.focus ? Object.entries([...draft.focus.entries()]).sort() : null,
    players: (c.players || []).map((q) => {
      const p = players.get(q.playerId);
      return { playerId: p.playerId, bandId: p.bandId, lp: p.lp };
    }),
    log,
  };
  items.push({ name: 'band.' + i, want: canon({ outs, state }) });
  probes.cases.push({
    phase: c.phase || 'BAND_DRAFT', aiPicksLast: !!c.aiPicksLast, isSolo: !!c.isSolo, timerScale: c.timerScale === undefined ? 1 : c.timerScale,
    players: (c.players || []).map((p) => ({ playerId: p.playerId, isBot: !!p.isBot })),
    bots: c.bots || [],
    draft: c.order === undefined ? null : {
      order: c.order, idx: c.idx || 0, picks: c.picks || {}, skipsLeft: c.skipsLeft || {},
    },
    ops: c.ops || [],
  });
});

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbanddraft: ' + items.length + ' items -> ' + OUT);
