// tools/dump-matchtestcommands.mjs
//
// server/match/match/testCommands.js 的对拍：g.test 的门禁 / 限流 / 审计 / 16 条命令的判据与落点
// / round 的细节串 / shop 的细节串 / timers 的 held·armed 交换。
// 用法：node tools/dump-matchtestcommands.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchtestcommands.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const TC = await import('../reference/app/server/match/match/testCommands.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
const { layerGainRoom, BOND_LAYER_CAP } = await import('../reference/app/shared/constants.js');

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

const FILES = [
  'config', 'tuning', 'chess', 'bonds', 'bands', 'garrisons', 'items', 'effects', 'choices',
  'enemies', 'factions', 'waves', 'stages', 'bosses', 'tokens', 'backups', 'support',
];
const data = {};
for (const f of FILES) data[f] = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f + '.json'), 'utf8'));
const gd = new GameData(data, 'mode_multi_hard');

const chessIds = gd.visibleChess;
const plainChess = chessIds.find((id) => { const r = gd.chess(id); return r && !r.isDiy && !r.isGolden; });
const goldenChess = chessIds.find((id) => gd.chess(id) && gd.chess(id).isGolden) || null;
const tokenChess = chessIds.find((id) => (gd.placeableTokens(id, {}) || []).length) || null;
const tokenId = tokenChess ? gd.placeableTokens(tokenChess, {})[0].tokenId : null;
const itemId = Object.keys(data.items).find((id) => gd.item(id));
const bandIds = Object.keys(data.bands).filter((id) => gd.bandAllowed(id));
const bandId = bandIds[0];
const bondId = gd.bondIds.find((id) => gd.bond(id) && !gd.modeInactiveBonds.has(id));
const enemyKey = Object.keys(data.enemies).find((k) => gd.enemy(k) && !gd.inactiveEnemies.has(k));
const inactiveEnemy = [...gd.inactiveEnemies][0] || 'enemy_none';
const cap = BOND_LAYER_CAP;

function mkWorld(c) {
  const log = [];
  const timers = [];
  let timerSeq = 0;
  const p = {
    playerId: 'p0', spectator: !!c.spectator, alive: c.alive !== false,
    funds: c.funds ?? 0, lp: c.lp ?? 10, bandId: c.bandId === undefined ? bandId : c.bandId,
    layers: { ...(c.layers || {}) }, bondCountBonus: {}, shop: { level: c.shopLevel ?? 3 },
    hand: (c.hand || []).map((x) => ({ ...x })), temp: (c.temp || []).map((x) => ({ ...x })),
    _testShopNext: null, gd,
    addFunds(n, o) { p.funds += n; log.push(['addFunds', n, o && o.reason]); return n; },
    acquireChess(id, o) {
      log.push(['acquireChess', id, o && o.source]);
      if ((c.failGrant || []).includes(id)) return null;
      return { uid: 100, id, kind: 'chess' };
    },
    acquireItem(id, o) {
      log.push(['acquireItem', id, o && o.source, !!(o && o.displayed)]);
      if ((c.failItem || []).includes(id)) return null;
      return { uid: 101, id, kind: 'item' };
    },
    find(uid) {
      const piece = (c.owned || []).find((x) => x.uid === uid);
      return piece ? { piece } : null;
    },
    newPiece(kind, id, o) { log.push(['newPiece', kind, id, o && o.count, o && o.ownerUid]); return { kind, id, uid: 200 }; },
    stow(piece, o) { log.push(['stow', piece.id, !!(o && o.allowTemp)]); p.hand.push(piece); },
    dirty() { log.push(['dirty']); },
    addLayers(id, n, o) {
      const cur = p.layers[id] || 0;
      const got = layerGainRoom(cur, n);
      p.layers[id] = cur + got;
      log.push(['addLayers', id, n, o && o.reason, got]);
      return got;
    },
    recompute() { log.push(['recompute']); },
    levelUp() { log.push(['levelUp']); return { ok: true }; },
    loadoutFor() { return {}; },
    fieldsStandIn() { return false; },
  };
  const players = new Map([['p0', p]]);
  const m = Object.assign(Object.create(TC.MatchTestCommands.prototype), {
    test: c.test !== false, phase: c.phase || 'PREP', hostId: c.hostId || 'p0',
    sched: { now: () => c.now ?? 1000 },
    fields: (c.fields || []).map((f) => ({ live: !!f.live })),
    deadline: c.deadline ?? 0, _phaseTimer: null,
    teamLp: c.teamLp === undefined ? null : c.teamLp,
    bossPool: c.bossPool === undefined ? null : (c.bossPool ? { ...c.bossPool } : null),
    order: [p], players, gd,
    testTimers: c.testTimers === undefined ? true : !!c.testTimers,
    _testHeld: c.held ? { seconds: c.held.seconds, fn: () => log.push(['heldFn']), silent: !!c.held.silent } : null,
    _testArmed: c.armed ? { seconds: c.armed.seconds, fn: () => log.push(['armedFn']), silent: !!c.armed.silent } : null,
    _testSeq: 0, _testRate: new Map(), testLog: [], testActions: 0, _testOutcome: null,
    _turnTimer: null, _turnToken: 0, startedRounds: [],
    sp: c.sp === undefined ? null : c.sp, draft: c.draft === undefined ? null : c.draft,
    wave: { routes: c.routes || [] },
    log: { info() {}, warn() {} }, roomCode: 'R1',
    alivePlayers() { return this.order.filter((x) => x.alive); },
    markPublic() { log.push(['markPublic']); },
    markPrivate(ps) { log.push(['markPrivate', ps.playerId]); },
    reportError(label, e) { log.push(['error', label, String(e && e.message)]); },
    _broadcastPool(force) { log.push(['broadcastPool', !!force]); },
    setDeadline(s, fn, o) { log.push(['setDeadline', s, !!fn, !!(o && o.silent)]); this.deadline = s > 0 ? (c.now ?? 1000) + s * 1000 : 0; },
    cancel(h) { if (h) log.push(['cancel']); },
    later(ms, fn) { const hh = { id: ++timerSeq }; timers.push(hh); log.push(['later', ms]); return hh; },
    _testRateAllows2: null,
    eliminateBroken() { log.push(['eliminateBroken']); },
    startRound(round, cb) { log.push(['startRound', round]); this.startedRounds.push(round); if (cb) cb(); },
    _openTeamLp() { log.push(['openTeamLp']); if (this.teamLp === null) this.teamLp = 30; },
    finishBandDraft() { log.push(['finishBandDraft']); },
    enterPrep() { log.push(['enterPrep']); },
    finishSpDraft() { log.push(['finishSpDraft']); },
    enterSpDraft() { log.push(['enterSpDraft']); },
    prepDeadline() { log.push(['prepDeadline']); },
    pickBand(ps, id) { log.push(['pickBand', ps.playerId, id]); return { ok: true }; },
    bandTaken(id, pid) { log.push(['bandTaken', id, pid]); return !!(c.taken || []).includes(id); },
    addBounty(ps, src) { log.push(['addBounty', ps.playerId, src]); return c.bountyId === undefined ? 1 : c.bountyId; },
    pickPersonalChoice(ps, idx, choiceId) { log.push(['pickPersonalChoice', ps.playerId, idx, choiceId]); return { ok: true }; },
    pickCard(ps, idx) { log.push(['pickCard', ps.playerId, idx]); return { ok: true }; },
    finish(outcome) { log.push(['finish', outcome]); },
  });
  return { m, p, log, timers };
}

const snapshot = ({ m, p, log, timers }) => ({
  log,
  phase: m.phase, deadline: m.deadline, teamLp: m.teamLp, bossHp: m.bossPool ? m.bossPool.hp : null,
  testTimers: m.testTimers,
  held: m._testHeld ? { seconds: m._testHeld.seconds, silent: !!m._testHeld.silent } : null,
  armed: m._testArmed ? { seconds: m._testArmed.seconds, silent: !!m._testArmed.silent } : null,
  seq: m._testSeq, actions: m.testActions, logLen: m.testLog.length,
  rate: [...m._testRate.entries()].sort((a, b) => (a[0] < b[0] ? -1 : 1)).map(([k, v]) => [k, v.length]),
  startedRounds: m.startedRounds, timers: timers.map((t) => t.id),
  player: {
    funds: p.funds, lp: p.lp, bandId: p.bandId, layers: p.layers,
    bondCountBonus: p.bondCountBonus, shopLevel: p.shop.level,
    hand: p.hand, temp: p.temp, testShopNext: p._testShopNext,
  },
  testLog: m.testLog,
});

function runCase(c) {
  const world = mkWorld(c);
  const results = [];
  for (const msg of c.msgs) {
    let res;
    try { res = world.m.applyTestCommand(world.p, msg); }
    catch (e) { res = { error: 'THROW:' + (e && e.message) }; }
    results.push({ msg, res });
  }
  const snap = snapshot(world);
  return { results, final: snap };
}

const cases = [];
const add = (name, c) => cases.push({ name, ...c });
const T = (cmd, args) => ({ t: 'g.test', cmd, args });

add('gates', {
  test: false,
  msgs: [
    T('funds', { amount: 5 }),
  ],
});
add('gates-host', {
  hostId: 'pX',
  msgs: [T('funds', { amount: 5 })],
});
add('gates-spectator', {
  spectator: true,
  msgs: [T('funds', { amount: 5 })],
});
add('gates-shape', {
  msgs: [
    { t: 'g.test', cmd: 'funds', args: { amount: 5 }, oversize: 'BAD_TARGET' },
    { t: 'g.test', cmd: 'funds', args: { amount: 5 }, oversize: 'BAD_MSG' },
    { t: 'g.test', cmd: 'funds', args: { amount: 5 }, extra: 1 },
    { t: 'g.test', cmd: 'nope' },
    { t: 'g.test', cmd: 'funds' },
    { t: 'g.test', cmd: 'funds', args: { amount: -1 } },
    { t: 'g.test', cmd: 'funds', args: { amount: 5, x: 1 } },
    { t: 'g.test', cmd: 'phase', args: { name: 'nope' } },
  ],
});

add('quiet', {
  phase: 'COMBAT',
  msgs: [T('funds', { amount: 5 }), T('lp', { value: 3 })],
});
add('quiet-field', {
  phase: 'PREP', fields: [{ live: true }],
  msgs: [T('funds', { amount: 5 }), T('strategy', { id: bandId })],
});

add('funds-lp-bond', {
  funds: 3, lp: 7, layers: { [bondId]: 2 },
  msgs: [
    T('funds', { amount: 11 }),
    T('lp', { value: 4 }),
    T('bond', { id: bondId, layers: 5 }),
    T('bond', { id: bondId, layers: 3 }),
    T('bond', { id: bondId, layers: 5, count: 2 }),
    T('bond', { id: bondId, layers: 4, count: 1 }),
    T('bond', { id: 'bond_nope', layers: 1 }),
  ],
});
add('bond-cap', {
  layers: { [bondId]: cap - 1 },
  msgs: [T('bond', { id: bondId, layers: cap }), T('bond', { id: bondId, layers: cap }), T('bond', { id: bondId, layers: cap + 5 })],
});

add('strategy-level', {
  msgs: [
    T('strategy', { id: bandId }),
    T('strategy', { id: bandId, resetLp: true }),
    T('strategy', { id: 'band_nope' }),
    T('level', {}),
  ],
});
add('strategy-draft', {
  phase: 'BAND_DRAFT', draft: { picks: {} },
  msgs: [T('strategy', { id: bandId, resetLp: true })],
});
add('strategy-taken', {
  taken: [bandId],
  msgs: [T('strategy', { id: bandId })],
});

add('grant-chess', {
  msgs: [
    T('chess', { id: plainChess }),
    T('chess', { id: 'chess_nope' }),
    T('chess', { id: goldenChess || 'chess_nope' }),
  ],
});
add('grant-item', {
  msgs: [T('item', { id: itemId }), T('item', { id: 'item_nope' })],
  failItem: [itemId],
});
add('grant-token', {
  owned: tokenChess ? [{ uid: 7, kind: 'chess', id: tokenChess, count: 1 }] : [],
  msgs: [
    T('token', { id: tokenId || 'tk', ownerUid: 7 }),
    T('token', { id: tokenId || 'tk', ownerUid: 7 }),
    T('token', { id: 'tk_nope', ownerUid: 7 }),
    T('token', { id: tokenId || 'tk', ownerUid: 8 }),
  ],
});
add('bounty', {
  msgs: [T('bounty', { enemyKey }), T('bounty', { enemyKey: inactiveEnemy }), T('bounty', { enemyKey: 'enemy_nope' })],
});

add('round', {
  bandId: bandId, phase: 'PREP', teamLp: null,
  msgs: [
    T('round', { round: 3 }),
    T('round', { round: 99 }),
  ],
});
add('round-no-band', {
  bandId: '', phase: 'PREP',
  msgs: [T('round', { round: 3 })],
});
add('phase', {
  phase: 'ROUND_START', held: { seconds: 5, silent: false }, armed: { seconds: 5, silent: false },
  msgs: [
    T('phase', { name: 'sp' }),
    T('phase', { name: 'prep' }),
    T('phase', { name: 'battleCheck' }),
    T('phase', { name: 'nope' }),
  ],
});
add('phase-battlecheck', {
  phase: 'BAND_DRAFT', draft: { picks: {} },
  msgs: [T('phase', { name: 'battleCheck' })],
});
add('phase-spdraft', {
  phase: 'SP_DRAFT', sp: { order: ['p0'], picks: {} },
  msgs: [T('phase', { name: 'prep' })],
});
add('phase-spdraft-done', {
  phase: 'SP_DRAFT', sp: { order: ['p0'], picks: { p0: 'c1' } },
  msgs: [T('phase', { name: 'prep' })],
});
add('phase-combat', {
  phase: 'PREP',
  msgs: [T('phase', { name: 'combat' })],
});
add('advance', {
  phase: 'SETTLE', held: { seconds: 0, silent: true },
  msgs: [T('phase', { name: 'advance' })],
});
add('advance-none', {
  phase: 'SETTLE',
  msgs: [T('phase', { name: 'advance' })],
});
add('timers', {
  phase: 'PREP', testTimers: true, armed: { seconds: 4, silent: true },
  msgs: [
    T('timers', { on: true }),
    T('timers', { on: false }),
    T('timers', { on: true }),
  ],
});
add('timers-phase', {
  phase: 'COMBAT',
  msgs: [T('timers', { on: false })],
});

add('shop', {
  shopLevel: 3,
  msgs: [
    T('shop', { slots: [] }),
    T('shop', { slots: [{ kind: 'chess', id: plainChess }, { kind: 'item', id: itemId }] }),
  ],
});

add('hp', {
  phase: 'FINAL_ASSAULT', bossPool: { hp: 100, maxHp: 200 },
  msgs: [T('hp', { value: 150 }), T('hp', { value: 250 }), T('hp', { value: 0 })],
});
add('hp-none', {
  phase: 'PREP', bossPool: null,
  msgs: [T('hp', { value: 10 })],
});
add('teamLp', {
  phase: 'SETTLE', teamLp: 12, bossPool: { hp: 5, maxHp: 9 },
  msgs: [T('teamLp', { value: 7 })],
});
add('teamLp-none', {
  phase: 'SETTLE', teamLp: null,
  msgs: [T('teamLp', { value: 7 })],
});

add('rate', {
  msgs: Array.from({ length: 10 }, () => T('funds', { amount: 5 })),
});

const items = [];
const probes = { gd: { tokenChess, tokenId, itemId, bandId, bondId, enemyKey, inactiveEnemy, plainChess, goldenChess, cap }, cases: [] };
for (const c of cases) {
  items.push({ name: 'case.' + c.name, want: canon(runCase(c)) });
  probes.cases.push({
    name: c.name, test: c.test !== false, phase: c.phase || 'PREP', hostId: c.hostId || 'p0',
    spectator: !!c.spectator, alive: c.alive !== false,
    funds: c.funds ?? 0, lp: c.lp ?? 10, bandId: c.bandId === undefined ? bandId : c.bandId,
    layers: c.layers || {}, shopLevel: c.shopLevel ?? 3, hand: c.hand || [], temp: c.temp || [],
    owned: c.owned || [], failGrant: c.failGrant || [], failItem: c.failItem || [], taken: c.taken || [],
    now: c.now ?? 1000, deadline: c.deadline ?? 0,
    teamLp: c.teamLp === undefined ? null : c.teamLp,
    bossPool: c.bossPool === undefined ? null : c.bossPool,
    fields: c.fields || [], testTimers: c.testTimers === undefined ? true : !!c.testTimers,
    held: c.held || null, armed: c.armed || null,
    sp: c.sp === undefined ? null : c.sp, draft: c.draft === undefined ? null : c.draft,
    routes: c.routes || [], bountyId: c.bountyId === undefined ? null : c.bountyId,
    msgs: c.msgs,
  });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchtestcommands: ' + items.length + ' items -> ' + OUT);
