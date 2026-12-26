// tools/dump-matchintents.mjs
//
// server/match/match/intents.js 的意图路由（_handle）对拍：每种 g.* / b.* 转到哪里、阶段门禁、
// 参数缺省（undefined 与 null）、错误码透传、未知类型。
// 用法：node tools/dump-matchintents.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchintents.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const I = await import('../reference/app/server/match/match/intents.js');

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

const PLAYER_METHODS = [
  'reconTrain', 'reconTrainCancel', 'buy', 'refresh', 'freeze', 'levelUp', 'sell', 'move',
  'equip', 'useArt', 'destroy', 'unequip', 'pickReward', 'setReady',
];
const HOST_METHODS = [
  'voteSetupReroll', 'pickBand', 'skipBand', 'bandFocus', 'reconChoice', 'reconContinue',
  'pickPersonalChoice', 'pickCard', 'requestOffer', 'requestOfferRefresh', 'emote', 'watch',
  'setAutoplay', 'setPause', 'unitStats', 'devEdit', 'resendPublic', 'applyTestCommand',
  '_onProgress', '_onResult', '_onRehearsalResult',
];

function runCase(c) {
  const log = [];
  const ps = {
    playerId: 'p0', infoReady: !!c.infoReady, alive: c.alive !== false, spectator: false,
  };
  for (const name of PLAYER_METHODS) {
    ps[name] = (...args) => {
      log.push(['ps.' + name, ...args.map((x) => (x && x.playerId) || x)]);
      return { ok: true };
    };
  }
  const m = Object.assign(Object.create(I.MatchIntents.prototype), {
    phase: c.phase || 'PREP',
    setupVote: c.setupVote ? { id: 1 } : null,
    setupRevision: c.setupRevision ?? 0,
    markPublic() { log.push(['markPublic']); },
    maybeEndInfo() { log.push(['maybeEndInfo']); },
    onLeavePlayer: null,
  });
  for (const name of HOST_METHODS) {
    m[name] = (...args) => {
      log.push([name, ...args.map((x) => (x && x.playerId) || x)]);
      return c.failOn === name ? { error: c.failCode || 'BAD_TARGET' } : { ok: true };
    };
  }
  m.onLeave = (pid) => log.push(['onLeave', pid]);

  const results = [];
  for (const msg of c.msgs) {
    let res;
    try { res = m._handle(ps, msg); } catch (e) { res = { error: 'THROW:' + (e && e.message) }; }
    results.push({ msg, res, infoReady: ps.infoReady });
  }
  return { log, results, infoReady: ps.infoReady };
}

const allMessages = [
  { t: 'g.infoReady', setupRevision: 2 },
  { t: 'g.rerollVote', voteId: 3, agree: true },
  { t: 'g.band', bandId: 'b1' },
  { t: 'g.bandSkip' },
  { t: 'g.bandFocus', bandId: 'b2' },
  { t: 'g.bandFocus' },
  { t: 'g.reconChoice', major: ['x'] },
  { t: 'g.reconContinue' },
  { t: 'g.reconTrain', kind: 'a' },
  { t: 'g.reconTrainCancel', idx: 1 },
  { t: 'g.buy', slot: 0 },
  { t: 'g.refresh' },
  { t: 'g.freeze' },
  { t: 'g.levelUp' },
  { t: 'g.sell', uid: 12 },
  { t: 'g.move', uid: 12, to: { row: 1, col: 2 } },
  { t: 'g.move', uid: 12, to: 3, dir: -1 },
  { t: 'g.equip', itemUid: 5, targetUid: 6 },
  { t: 'g.equip', itemUid: 5, targetUid: 6, replaceUid: 7 },
  { t: 'g.art', itemUid: 5, row: 1, col: 2 },
  { t: 'g.destroy', uid: 9 },
  { t: 'g.unequip', itemUid: 5 },
  { t: 'g.reward', idx: 2 },
  { t: 'g.choice', idx: 1 },
  { t: 'g.choice', idx: 1, choiceId: 'c9' },
  { t: 'g.offer', offerId: 'o1', idx: 0 },
  { t: 'g.offerRefresh', offerId: 'o1', idx: 1 },
  { t: 'g.ready', ready: true },
  { t: 'g.ready' },
  { t: 'g.emote', id: 'hi' },
  { t: 'g.watch', fieldId: 'f1' },
  { t: 'g.watch', fieldId: 'f1', playerId: 'p2' },
  { t: 'g.autoplay', on: true },
  { t: 'g.autoplay' },
  { t: 'g.pause', on: false },
  { t: 'g.unitStats' },
  { t: 'g.unitStats', seq: 7 },
  { t: 'g.leave' },
  { t: 'g.dev', action: 'funds', funds: 100 },
  { t: 'g.publicFull' },
  { t: 'g.test', cmd: 'funds', args: { amount: 5 } },
  { t: 'b.progress', battleId: 'x' },
  { t: 'b.result', battleId: 'x' },
  { t: 'b.rehearsalResult', taskId: 't1', choice: 0 },
];

const cases = [];
const add = (name, c) => cases.push({ name, ...c });

add('all', { phase: 'INFO_CHECK', setupRevision: 2, msgs: allMessages });
add('info-ready-gates', {
  phase: 'PREP', setupRevision: 4,
  msgs: [
    { t: 'g.infoReady', setupRevision: 4 },
    { t: 'g.infoReady', setupRevision: 9 },
  ],
});
add('info-ready-vote', {
  phase: 'INFO_CHECK', setupVote: true, setupRevision: 4,
  msgs: [{ t: 'g.infoReady', setupRevision: 4 }],
});
add('unknown', {
  phase: 'PREP',
  msgs: [{ t: 'g.nope' }, {}, { t: 7 }],
});
add('fail-propagation', {
  phase: 'PREP', failOn: 'pickBand', failCode: 'WRONG_PHASE',
  msgs: [{ t: 'g.band', bandId: 'b1' }, { t: 'g.bandSkip' }],
});

const items = [];
const probes = { cases: [] };
for (const c of cases) {
  items.push({ name: 'case.' + c.name, want: canon(runCase(c)) });
  probes.cases.push({
    name: c.name, phase: c.phase || 'PREP', setupVote: !!c.setupVote,
    setupRevision: c.setupRevision ?? 0, infoReady: !!c.infoReady, alive: c.alive !== false,
    failOn: c.failOn || null, failCode: c.failCode || null, msgs: c.msgs,
  });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchintents: ' + items.length + ' items -> ' + OUT);
