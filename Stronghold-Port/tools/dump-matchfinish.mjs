// tools/dump-matchfinish.mjs
//
// server/match/match/settle.js 的终局对拍（第 603 批）：finish()。
// 结算帧走真实的 buildResult（空玩家表），验证清理顺序、帧内容、观战重发与 onEnd。
// 用法：node tools/dump-matchfinish.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchfinish.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const P = await import('../reference/app/server/match/match/settle.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const DATA = {
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'),
};
const gd = new GameData(DATA, 'mode_multi_hard');
const stageId = Object.keys(read('stages.json'))[0];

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
  if (v instanceof Map) return canon(Object.fromEntries(v));
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const items = [];
const probes = [];
const put = (name, value) => items.push({ name, want: canon(value) });

const mkHost = (opts = {}) => {
  const hist = [];
  const timers = new Set(opts.timers ?? ['tA', 'tB']);
  const m = Object.assign(Object.create(P.MatchSettle.prototype), {
    gd, players: new Map(), order: [], phase: 'COMBAT', deadline: 123, round: 10,
    startedAt: 40000, sched: { now() { return 100000; }, clearTimeout(h) { hist.push(['clearTimeout', h]); } },
    modeId: 'mode_multi_hard', difficulty: gd.difficulty, stageId,
    bossId: 'boss_1', hiddenBossId: 'boss_2', seed: 4242, variant: false, teamLp: null,
    test: !!opts.test, _testApplying: !!opts.testApplying, testActions: 7, testReplayable: opts.testReplayable !== false,
    ended: !!opts.ended, disposed: !!opts.disposed,
    runner: opts.runner === false ? null : { stop() { hist.push(['runnerStop']); } },
    _timers: timers, _phaseTimer: 'pt', _turnTimer: 'tt',
    fields: [{ live: true }, { live: true }], hiddenReached: true,
    outcome: null, lastResultMsg: null, _testOutcome: null,
    errorCount: 3, roomCode: 'room1', participants: 2,
    offerWin: [], _offerResume: null,
    offersDispose() { hist.push(['offersDispose']); },
    _stopClientCombat() { hist.push(['stopClientCombat']); },
    cancel(h) { if (h != null) hist.push(['cancel', h]); },
    markPublicFull() { hist.push(['markPublicFull']); },
    markPublic() { hist.push(['markPublic']); },
    flush(all) { hist.push(['flush', !!all]); },
    reportError(label, e) { hist.push(['reportError', label, String(e && e.message)]); },
    _viewers() { return opts.viewers ?? []; },
    sendTo(pid, msg) { hist.push(['sendTo', pid, msg.playerId, msg.t]); },
    log: { info(line) { hist.push(['logInfo', line]); } },
    onEndFn(summary) { hist.push(['onEnd', summary.reason, summary.errors]); },
  });
  return { m, hist };
};

const state = (m, hist) => ({
  log: hist.map((x) => x),
  ended: m.ended, disposed: !!m.disposed, phase: m.phase, deadline: m.deadline,
  outcome: m.outcome, last: m.lastResultMsg, testOutcome: m._testOutcome,
  fields: m.fields.map((f) => !!f.live), runner: m.runner ?? null,
});

// ---- normal：胜利，一位观战席收同一份 --------------------------------------------------------------
{
  const { m, hist } = mkHost({ viewers: [{ playerId: 'p9' }] });
  m.finish({ victory: true, reason: 'victory' });
  put('normal', state(m, hist));
  probes.push({ name: 'normal' });
}

// ---- defeat：失败（roundsPassed = min(round, bossRound) − 1） --------------------------------------
{
  const { m, hist } = mkHost({});
  m.finish({ victory: false, reason: 'defeat' });
  put('defeat', state(m, hist));
  probes.push({ name: 'defeat' });
}

// ---- hiddenCleared：隐秘核心也清掉 ------------------------------------------------------------------
{
  const { m, hist } = mkHost({});
  m.finish({ victory: true, hiddenCleared: true, reason: 'victory' });
  put('hiddenCleared', state(m, hist));
  probes.push({ name: 'hiddenCleared' });
}

// ---- test：测试房标记（奖励清零、带 testActions 与 testReplayable） -------------------------------
{
  const { m, hist } = mkHost({ test: true, testReplayable: false });
  m.finish({ victory: true, reason: 'test' });
  put('test', state(m, hist));
  probes.push({ name: 'test' });
}

// ---- testApplying：测试指令落账期间只记终局，不发布 ------------------------------------------------
{
  const { m, hist } = mkHost({ test: true, testApplying: true, runner: false });
  m.finish({ victory: false, hiddenCleared: true, reason: 'eliminated' });
  put('testApplying', state(m, hist));
  probes.push({ name: 'testApplying' });
}

// ---- alreadyEnded：已经结束 / 已释放 → 直接返回 ----------------------------------------------------
{
  const { m, hist } = mkHost({ ended: true, runner: false });
  m.finish({ victory: true, reason: 'victory' });
  put('alreadyEnded', state(m, hist));
  probes.push({ name: 'alreadyEnded' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchfinish: ' + items.length + ' items -> ' + OUT);
