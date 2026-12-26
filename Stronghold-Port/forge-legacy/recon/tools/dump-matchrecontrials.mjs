// tools/dump-matchrecontrials.mjs
//
// server/match/match/reconTrials.js 的对拍：重构试炼首领的候选解析（座位序优先 / 独占种子流）、
// 首领回合的 key 替换与分场、追加出怪列表。
// 用法：node tools/dump-matchrecontrials.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchrecontrials.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const T = await import('../reference/app/server/match/match/reconTrials.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
const { RECON_TRIAL_BOSSES } = await import('../reference/app/shared/reconModes.js');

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
data.config.modes.mode_recon_1 = { ...data.config.modes.mode_multi_hard, modeId: 'mode_recon_1' };
const gdRecon = new GameData(data, 'mode_recon_1');
const gdPlain = new GameData(data, 'mode_multi_hard');

const mk = (gd, opts) => Object.assign(Object.create(T.MatchReconTrials.prototype), {
  gd,
  order: (opts.order || []).map((pid, i) => ({ playerId: pid, seat: i })),
  reconChoices: opts.reconChoices || null,
  seed: opts.seed ?? 999,
});

const WAVE = {
  spawns: [
    { key: 'enemy_official_boss', enemyKey: 'enemy_official_boss', tag: 'boss', route: { start: [1, 2] }, actionIndex: 3, count: 1, interval: 0 },
    { key: 'enemy_escort', enemyKey: 'enemy_escort', tag: 'escort', route: { start: [3, 4] }, count: 2, interval: 1 },
    { key: 'enemy_part', enemyKey: 'enemy_part', tag: 'part', route: { start: [5, 6] }, count: 1, interval: 0, countInTotal: false },
  ],
  routes: [],
};

const cases = [];
const items = [];
const add = (name, fn, probe) => {
  cases.push({ name, probe });
  items.push({ name: 'case.' + name, want: canon(fn()) });
};

const order4 = ['p0', 'p1', 'p2', 'p3'];
const idOf = (r, i = 0) => RECON_TRIAL_BOSSES[r][i].id;
const validPick = (r, pid, index = 0) => ({ [pid]: { bosses: { [String(r)]: idOf(r, index) } } });

// 候选解析
add('for.r4.default', () => mk(gdRecon, { order: order4 }).reconTrialBossFor(4), { kind: 'bossFor', gd: 'recon', order: order4, round: 4 });
add('for.r4.pick', () => mk(gdRecon, { order: order4, reconChoices: validPick(4, 'p2') }).reconTrialBossFor(4),
  { kind: 'bossFor', gd: 'recon', order: order4, round: 4, reconChoices: validPick(4, 'p2') });
add('for.r4.invalid', () => mk(gdRecon, { order: order4, reconChoices: { p0: { bosses: { '4': 'nope' } } } }).reconTrialBossFor(4),
  { kind: 'bossFor', gd: 'recon', order: order4, round: 4, reconChoices: { p0: { bosses: { '4': 'nope' } } } });
const secondSeatPicks = { ...validPick(4, 'p1', 1), ...validPick(4, 'p3', 0) };
add('for.r4.second-seat', () => mk(gdRecon, {
  order: order4,
  reconChoices: secondSeatPicks,
}).reconTrialBossFor(4), { kind: 'bossFor', gd: 'recon', order: order4, round: 4, reconChoices: secondSeatPicks });
add('for.r21.minplayers', () => mk(gdRecon, { order: ['p0', 'p1'] }).reconTrialBossFor(21), { kind: 'bossFor', gd: 'recon', order: ['p0', 'p1'], round: 21 });
add('for.r21.enough', () => mk(gdRecon, { order: ['p0', 'p1', 'p2', 'p3'] }).reconTrialBossFor(21), { kind: 'bossFor', gd: 'recon', order: order4, round: 21 });
add('for.r2.none', () => mk(gdRecon, { order: order4 }).reconTrialBossFor(2), { kind: 'bossFor', gd: 'recon', order: order4, round: 2 });
add('for.plain', () => mk(gdPlain, { order: order4 }).reconTrialBossFor(4), { kind: 'bossFor', gd: 'plain', order: order4, round: 4 });

// 首领 key 与波次替换 / 分场
for (const r of [4, 8, 12, 16, 21]) {
  const choiceId = idOf(r, 0);
  const picks = { p0: { bosses: { [String(r)]: choiceId } } };
  add('key.r' + r, () => mk(gdRecon, { order: order4, reconChoices: picks }).reconBossSpawnKeyFor(r),
    { kind: 'bossKey', gd: 'recon', order: order4, round: r, reconChoices: picks });
  for (const area of [0, 1, 2, 3]) {
    add(`wave.r${r}.a${area}`, () => mk(gdRecon, { order: order4, reconChoices: picks }).reconBossWaveFor(r, WAVE, area),
      { kind: 'bossWave', gd: 'recon', order: order4, round: r, area, reconChoices: picks, wave: WAVE });
  }
}

// 追加出怪
add('spawns.r8', () => mk(gdRecon, { order: order4, reconChoices: validPick(8, 'p0') }).reconTrialSpawnsFor(8),
  { kind: 'spawns', gd: 'recon', order: order4, round: 8, reconChoices: validPick(8, 'p0') });
add('spawns.boss', () => mk(gdRecon, { order: order4, reconChoices: validPick(8, 'p0') }).reconTrialSpawnsFor(8, true),
  { kind: 'spawns', gd: 'recon', order: order4, round: 8, isBoss: true, reconChoices: validPick(8, 'p0') });
add('spawns.plain', () => mk(gdPlain, { order: order4 }).reconTrialSpawnsFor(8),
  { kind: 'spawns', gd: 'plain', order: order4, round: 8 });
add('spawns.none', () => mk(gdRecon, { order: order4 }).reconTrialSpawnsFor(3),
  { kind: 'spawns', gd: 'recon', order: order4, round: 3 });

writeFileSync(OUT, JSON.stringify({
  items,
  probes: {
    seed: 999,
    cases: cases.map((c) => ({ name: c.name, ...c.probe })),
  },
}, null, 1));
console.log('matchrecontrials: ' + items.length + ' items -> ' + OUT);
