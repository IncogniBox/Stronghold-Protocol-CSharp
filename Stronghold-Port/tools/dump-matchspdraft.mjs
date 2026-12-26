// tools/dump-matchspdraft.mjs
//
// server/match/match/spDraft.js 的机变草稿助手对拍：spTurn / spCardAvailable / pickCard 门禁 / _applyCard /
// addBounty。对局调度（计时、机器人、洗牌）不在这一批。
// 用法：node tools/dump-matchspdraft.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchspdraft.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const S = await import('../reference/app/server/match/match/spDraft.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
const { SharedPool, SharedItemPool } = await import('../reference/app/server/match/pool.js');
const { createRng } = await import('../reference/app/server/sim/rng.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const data = {
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  tokens: read('tokens.json'), chess: read('chess.json'), choices: read('choices.json'),
  items: read('items.json'), bands: read('bands.json'),
};
const gd = new GameData(data, 'mode_multi_hard');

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

const CARDS = [
  { idx: 0, kind: 'tactic', id: 'ch_a' },
  { idx: 1, kind: 'item', id: 'item_a' },
  { idx: 2, kind: 'tactic', id: 'ch_b' },
];

const spCases = [
  { phase: 'PREP', ops: [{ op: 'pick', idx: 0 }] },
  { phase: 'SP_DRAFT', sp: { order: ['p0', 'p1'], idx: 0, cards: CARDS, picks: {}, taken: {} }, ops: [{ op: 'pick', idx: 0 }] },
  { phase: 'SP_DRAFT', alive: false, sp: { order: ['p0'], idx: 0, cards: CARDS, picks: {}, taken: {} }, ops: [{ op: 'pick', idx: 0 }] },
  { phase: 'SP_DRAFT', sp: { order: ['p0'], idx: 0, cards: CARDS, picks: { p0: 1 }, taken: { 1: 'p0' } }, ops: [{ op: 'pick', idx: 0 }] },
  { phase: 'SP_DRAFT', sp: { order: ['p0', 'p1'], idx: 0, cards: CARDS, picks: {}, taken: {} }, ops: [{ op: 'pick', pid: 'p1', idx: 0 }] },
  { phase: 'SP_DRAFT', sp: { order: ['p0'], idx: 0, cards: CARDS, picks: {}, taken: {} }, ops: [{ op: 'pick', idx: 9 }, { op: 'pick', idx: -1 }, { op: 'pick', idx: 0.5 }] },
  {
    phase: 'SP_DRAFT', canGain: [],
    sp: { order: ['p0'], idx: 0, cards: CARDS, picks: {}, taken: {} },
    ops: [{ op: 'available', idx: 0 }, { op: 'available', idx: 1 }, { op: 'pick', idx: 1 }],
  },
  {
    phase: 'SP_DRAFT', canGain: ['item_a'],
    sp: { order: ['p0'], idx: 0, cards: CARDS, picks: {}, taken: {} },
    ops: [{ op: 'available', idx: 1 }, { op: 'pick', idx: 1 }, { op: 'pick', idx: 2 }, { op: 'state' }],
  },
  {
    phase: 'SP_DRAFT',
    sp: { order: ['p0'], idx: 0, cards: CARDS, picks: {}, taken: { 0: 'p1' } },
    ops: [{ op: 'available', idx: 0 }, { op: 'pick', idx: 0 }],
  },
  { phase: 'SP_DRAFT', sp: { order: [], idx: 0, cards: CARDS, picks: {}, taken: {} }, ops: [{ op: 'pick', idx: 2 }] },
];

const BOUNTY_CARDS = [
  { enemyKey: 'enemy_1422_lrsldr', coin: 3.7, payout: 'perfect', name: '悬赏A', desc: '描述', tier: 2, count: 5 },
  { enemyKey: 'enemy_1422_lrsldr', multiRound: true, coin: -2 },
  { enemyKey: 'enemy_1005_yokai', rounds: 120, payout: 'kill', count: 99 },
  { enemyKey: 'nope', coin: 1 },
  { enemyKey: 'enemy_1422_lrsldr' },
];

const items = [];
const probes = { sp: [], bounty: [], rollItem: [], rollPool: [], pc: [] };

spCases.forEach((c, i) => {
  const log = [];
  const sp = c.sp === undefined ? null : {
    order: c.sp.order.slice(), idx: c.sp.idx || 0, cards: c.sp.cards.map((x) => ({ ...x })),
    picks: { ...(c.sp.picks || {}) }, taken: { ...(c.sp.taken || {}) }, untimed: true, turnDeadline: 0,
  };
  let uid = 0;
  const m = Object.assign(Object.create(S.MatchSpDraft.prototype), {
    phase: c.phase, sp, gd,
    nextUid() { return ++uid; },
    itemPool: { canGain: (id) => (c.canGain || []).includes(id) },
    markPrivate(ps) { log.push(['markPrivate', ps.playerId]); },
    markPublic() { log.push(['markPublic']); },
    startSpTurn() { log.push(['startSpTurn']); },
    reportError(label, e) { log.push(['error', label, String(e && e.message)]); },
    alivePlayers() { return []; },
    dispatch() {},
  });
  const ps = { playerId: 'p0', alive: c.alive !== false, bounties: [], dirty() {} };
  (c.ops || []).forEach((op, k) => {
    if (op.op === 'pick') {
      items.push({ name: `sp.${i}.pick.${k}`, want: canon(m.pickCard(op.pid ? { playerId: op.pid, alive: true } : ps, op.idx)) });
    } else if (op.op === 'available') {
      items.push({ name: `sp.${i}.available.${k}`, want: canon(m.spCardAvailable(sp ? sp.cards[op.idx] : CARDS[op.idx])) });
    }
  });
  items.push({
    name: `sp.${i}.state`,
    want: canon({
      picks: Object.entries(sp ? sp.picks : {}).sort(),
      taken: Object.entries(sp ? sp.taken : {}).sort((a, b) => Number(a[0]) - Number(b[0])),
    }),
  });
  probes.sp.push({ phase: c.phase, alive: c.alive !== false, sp: c.sp === undefined ? null : {
    order: c.sp.order, idx: c.sp.idx || 0, cards: c.sp.cards, picks: c.sp.picks || {}, taken: c.sp.taken || {},
  }, canGain: c.canGain || [], ops: c.ops || [] });
});

BOUNTY_CARDS.forEach((card, i) => {
  let uid = 50;
  const m = Object.assign(Object.create(S.MatchSpDraft.prototype), {
    phase: 'PREP', sp: null, gd,
    nextUid() { return ++uid; },
  });
  const ps = { playerId: 'p0', alive: true, bounties: [], dirty() {} };
  const ret = m.addBounty(ps, card);
  items.push({ name: `bounty.${i}`, want: canon({ ret, bounties: ps.bounties }) });
  probes.bounty.push(card);
});

// ---- rollItemId / rollPool ---------------------------------------------------------------------------------------
const itemPool = new SharedItemPool(gd, () => []);
const piecePool = new SharedPool(gd);
const emptyPool = new SharedPool(gd, { banned: gd.visibleChess });

const rollItemCases = [
  {},
  { tier: 2 },
  { minTier: 3, maxTier: 5 },
  { tier: 9 },
  { tier: 0 },
  { maxTier: 3 },
  { pool: 'pool_equip_normal' },
  { pool: 'pool_equip_normal', shopLevel: 2 },
  { pool: 'pool_equip_shop_1' },
  { pool: 'pool_equip_kathe' },
  { pool: 'pool_equip_vict' },
  { pool: 'pool_equip_pepe' },
  { pool: 'pool_equip_rockr' },
  { tier: 2, exclude: ['item_1001', 'item_1002'] },
];
rollItemCases.forEach((opts, i) => {
  const rng = createRng(1000 + i);
  const m = Object.assign(Object.create(S.MatchSpDraft.prototype), {
    gd, rngMeta: rng, itemPool,
  });
  items.push({ name: 'rollItem.' + i, want: canon(m.rollItemId(opts)) });
  probes.rollItem.push({ opts, seed: 1000 + i });
});

const rollPoolCases = [
  { poolId: 'pool_equip_shop_1', opts: {} },
  { poolId: 'pool_equip_kathe', opts: { shopLevel: 3 } },
  { poolId: 'pool_chess_glady', opts: {} },
  { poolId: 'pool_char_pinus', opts: {} },
  { poolId: 'pool_chess_shop_1_reward', opts: {} },
  { poolId: 'pool_chess_shop_3_reward', opts: {} },
  { poolId: 'pool_char_later', opts: {} },
  { poolId: 'nope', opts: {} },
  { poolId: 'pool_chess_glady', opts: { pool: 'empty' } },
  { poolId: 'pool_chess_glady', opts: { exclude: [] } },
];
rollPoolCases.forEach((c, i) => {
  const rng = createRng(2000 + i);
  const m = Object.assign(Object.create(S.MatchSpDraft.prototype), {
    gd, rngMeta: rng, itemPool, pool: piecePool, chessExcluded: () => false,
  });
  const opts = { ...c.opts };
  if (opts.pool === 'empty') opts.pool = emptyPool;
  items.push({ name: 'rollPool.' + i, want: canon(m.rollPool(c.poolId, opts)) });
  probes.rollPool.push({ poolId: c.poolId, opts: c.opts, seed: 2000 + i });
});

// ---- 个人选择（教鞭） ------------------------------------------------------------------------------------------------
const PC_CARDS = [
  { id: 'bc_1', enemyKey: 'enemy_1422_lrsldr', coin: 2 },
  { id: 'bc_2', enemyKey: 'enemy_1005_yokai', coin: 3 },
  { id: 'bc_3', enemyKey: 'enemy_1422_lrsldr', coin: 4 },
  { id: 'bc_4', enemyKey: 'enemy_1422_lrsldr', coin: 5 },
];
const pcCases = [
  { phase: 'PREP', op: 'offerBounty', candidates: PC_CARDS },
  { phase: 'COMBAT', op: 'offerBounty', candidates: PC_CARDS },
  { phase: 'PREP', op: 'offerBounty', candidates: PC_CARDS, ready: true },
  { phase: 'PREP', op: 'offerBounty', candidates: PC_CARDS, pending: { id: 'x', round: 5, cards: [] } },
  { phase: 'PREP', op: 'offerBounty', candidates: [] },
  {
    phase: 'PREP', op: 'pick', choiceId: 'wrong', idx: 0,
    pending: { id: 'M1.choice.1', round: 5, cards: PC_CARDS.slice(0, 3) },
  },
  {
    phase: 'PREP', op: 'pick', choiceId: 'M1.choice.1', idx: 0,
    pending: { id: 'M1.choice.1', round: 4, cards: PC_CARDS.slice(0, 3) },
  },
  {
    phase: 'PREP', op: 'pick', choiceId: 'M1.choice.1', idx: 9,
    pending: { id: 'M1.choice.1', round: 5, cards: PC_CARDS.slice(0, 3) },
  },
  {
    phase: 'PREP', op: 'pick', choiceId: 'M1.choice.1', idx: 1,
    pending: { id: 'M1.choice.1', round: 5, cards: PC_CARDS.slice(0, 3) },
  },
  { phase: 'PREP', op: 'auto', mode: 'random' },
  { phase: 'PREP', op: 'auto', mode: 'random', pending: { id: 'M1.choice.1', round: 5, cards: PC_CARDS.slice(0, 3) } },
];
pcCases.forEach((c, i) => {
  const log = [];
  let uid = 0;
  const m = Object.assign(Object.create(S.MatchSpDraft.prototype), {
    phase: c.phase, battlePrefix: 'M1', round: 5, gd, rngMeta: createRng(5000 + i),
    chessExcluded: () => false,
    nextUid() { return ++uid; },
    dispatcher: {
      runKey(ps, key, hook, payload, ev) { log.push(['runKey', ps.playerId, key, ev.kind]); return true; },
    },
    dispatch(ps, hook, ev) { log.push(['dispatch', ps.playerId, hook, ev.kind]); },
  });
  const ps = {
    playerId: 'p0', alive: true, ready: !!c.ready,
    personalChoice: c.pending === undefined ? null : c.pending,
    bounties: [],
    dirty() { log.push(['dirty', this.playerId]); },
  };
  let ret;
  if (c.op === 'offerBounty') ret = m.offerBountyChoice(ps, c.candidates, 'item_whip');
  else if (c.op === 'pick') ret = m.pickPersonalChoice(ps, c.idx, c.choiceId);
  else ret = m.autoPickPersonalChoice(ps, c.mode);
  items.push({
    name: 'pc.' + i,
    want: canon({ ret: ret === undefined ? null : ret, personalChoice: ps.personalChoice, bounties: ps.bounties, log }),
  });
  probes.pc.push({
    phase: c.phase, op: c.op, ready: !!c.ready,
    pending: c.pending === undefined ? null : c.pending,
    candidates: c.candidates || null, cards: c.cards || null,
    idx: c.idx === undefined ? null : c.idx, choiceId: c.choiceId || null, mode: c.mode || null,
    seed: 5000 + i,
  });
});

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchspdraft: ' + items.length + ' items -> ' + OUT);
