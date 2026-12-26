// tools/dump-settle.mjs
//
// screens/settle.js（0.4）的纯逻辑对拍：levelOf / dayKey / dailyPointsFor / levelProgress / opLevel / aceOf /
// fmtDuration / fmtDate / rowCleared。自身行与玩法插件判定用 ui/stats.js 的源码（selfRowOf / isModdedRecord /
// recordsOfSeason）。0.4 删了 leaderOf（结算卡不再画领袖），不再对拍。
// 用法：SP_UPSTREAM_040=D:/Stronghold-Protocol/上游/v0.4.2 node tools/dump-settle.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname, join } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/settle.dump.json');
const UP = process.env.SP_UPSTREAM_040 || resolve(ROOT, 'reference/app');
const up = (rel) => join(UP, rel);

const SRC = readFileSync(up('public/js/screens/settle.js'), 'utf8');
const { recordsOfSeason, selfRowOf, isModdedRecord } = await import(pathToFileURL(up('public/js/ui/stats.js')).href);

const grab = (src, name) => {
  const key = 'function ' + name + '(';
  const at = src.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length - 1, depth = 0;
  for (; i < src.length; i++) {
    if (src[i] === '(') depth++;
    else if (src[i] === ')' && --depth === 0) { i++; break; }
  }
  const open = src.indexOf('{', i);
  let d2 = 0;
  for (let j = open; j < src.length; j++) {
    if (src[j] === '{') d2++;
    else if (src[j] === '}' && --d2 === 0) return src.slice(at, j + 1);
  }
  throw new Error('unbalanced ' + name);
};
const line = (src, prefix) => src.split('\n').find((l) => l.startsWith(prefix));

const t = (id, prms) => String(id).replace(/\{(\w+)\}/g, (m, k) => (prms && k in prms ? String(prms[k]) : m));

const S = new Function('t', 'isModdedRecord', 'selfRowOf', 'recordsOfSeason', [
  line(SRC, 'const pad2 ='), line(SRC, 'const int ='),
  grab(SRC, 'levelOf'), grab(SRC, 'dayKey'), grab(SRC, 'dailyPointsFor'), grab(SRC, 'levelProgress'),
  grab(SRC, 'opLevel'), grab(SRC, 'aceOf'), grab(SRC, 'fmtDuration'), grab(SRC, 'fmtDate'), grab(SRC, 'rowCleared'),
  'return { levelOf, dayKey, dailyPointsFor, levelProgress, opLevel, aceOf, fmtDuration, fmtDate, rowCleared };',
].join('\n'))(t, isModdedRecord, selfRowOf, recordsOfSeason);
const INTRO_MS = Number(line(SRC, 'export const INTRO_MS =').match(/(\d+)/)[1]);

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') {
    const buf = new ArrayBuffer(8), f = new Float64Array(buf), u = new BigUint64Array(buf);
    f[0] = v;
    return '0x' + u[0].toString(16).padStart(16, '0');
  }
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const MILESTONES = [{ tokens: 10, level: 1 }, { tokens: 25 }, { tokens: 60, level: 5 }];
const LEVELS = [0, 9, 10, 24, 25, 59, 60, 100, '12'].map((n) => ({ total: n }));
const DAYS = [{ ts: 0, reset: 4 }, { ts: 1700000000000, reset: 4 }, { ts: 1730000000000, reset: 4 }, { ts: 1700000000000, reset: 0 }];
const TABLE = [{ round: 0, dailyPoint: 10 }, { round: 5, dailyPoint: 20 }, { round: 10, dailyPoint: 30 }];
const ROUNDS = [0, 4, 5, 9, 10, 20, '5'];

const NOW = 1700000000000;
const RECORDS = [
  null,
  { id: 'r1', t: NOW - 1000, selfId: 'p1', players: [{ playerId: 'p1', reward: 30, trophies: 2, roundsPassed: 5 }] },
  { id: 'r2', t: NOW - 2000, selfId: 'p9', players: [{ playerId: 'p2', isBot: true, reward: 5 }, { playerId: 'p9', reward: 7, trophies: 1, roundsPassed: 10 }] },
  { id: 'r3', t: NOW - 3000, players: [{ reward: 4 }] },
  { id: 'r4', t: NOW - 4000, end: 'quit', players: [{ reward: 100 }] },
  { id: 'r5', t: NOW - 5000, test: true, players: [{ reward: 100 }] },
  { id: 'r6', t: NOW - 6000, content: {}, players: [{ reward: 100 }] },
  { id: 'cur', t: NOW - 7000, players: [{ reward: 100 }] },
  { id: 'r7', t: NOW + 1000, players: [{ reward: 100 }] },
  { id: 'r8', t: 'x', players: [{ reward: 100 }] },
  { id: 'r9', t: NOW - 8000, version: 'act3autochess@V3_1', players: [{ reward: 50, trophies: 4, roundsPassed: 5 }] },
];
const DAILY = { name: '每日目标', need: 25, bonus: 10, resetHour: 4 };
const REWARDS = { daily: DAILY, baseByRoundsPassed: TABLE };
const PROGRESS = [
  { records: RECORDS, opts: { id: 'cur', gain: 12, rounds: 10, trophies: 3, at: NOW, counted: true, rewards: REWARDS } },
  { records: RECORDS, opts: { id: 'cur', gain: 12, rounds: 0, trophies: 3, at: NOW, counted: false, rewards: REWARDS } },
  { records: RECORDS, opts: { id: 'cur', gain: 12, rounds: 5, at: NOW, rewards: { daily: { ...DAILY, need: 0 }, baseByRoundsPassed: TABLE } } },
  { records: [], opts: { at: NOW, rewards: null } },
  { records: RECORDS, opts: { id: 'cur', gain: 0, rounds: 10, at: NOW, rewards: REWARDS } },
  { records: RECORDS, opts: { id: 'cur', gain: 12, rounds: 10, at: NOW, rewards: REWARDS, season: 'act2autochess' } },
  { records: RECORDS, opts: { id: 'cur', gain: 12, rounds: 10, at: NOW, rewards: REWARDS, season: 'act3autochess' } },
];

const corrLevel = LEVELS.map((c) => S.levelOf(c.total, MILESTONES));
const corrDay = DAYS.map((c) => S.dayKey(c.ts, c.reset));
const corrPoints = ROUNDS.map((r) => S.dailyPointsFor(r, TABLE));
const corrProgress = PROGRESS.map((c) => S.levelProgress(c.records, c.opts));
const OP = [null, {}, { status: null }, { status: {} }, { status: { phase: 2, level: 55 } },
  { status: { phase: 0, level: 0 } }, { status: { level: '60' } }, { status: { phase: 'E2' } }];
const corrOp = OP.map((rec) => S.opLevel(rec));
const LINEUPS = [
  null, [],
  [{ kind: 'token', tier: 6, golden: true }, { tier: 1 }],
  [{ tier: 2, golden: false }, { tier: 1, golden: true }, { tier: 2, golden: true }],
  [{ tier: '3' }, {}],
];
const corrAce = LINEUPS.map((l) => S.aceOf(l));
const DUR = [0, 999, 1000, 4254000, -1, 'x', null, 3599999];
const corrDur = DUR.map((m) => S.fmtDuration(m));
const DATES = [0, 1700000000000, 'x', null, 4102444800000];
const corrDates = DATES.map((x) => S.fmtDate(x));

const ROWS = [
  [null, null, true],
  [{ victory: false }, { alive: true }, true],
  [{ victory: true }, { alive: false, left: true }, false],
  [{ victory: 'x' }, { alive: false }, true],
  [null, { alive: false }, true],
  [null, { left: 1 }, true],
  [null, { alive: true, left: false }, false],
  [{}, { alive: true, left: 0 }, true],
];
const corrRows = ROWS.map(([raw, row, victory]) => S.rowCleared(raw, row, victory));

const checks = [
  { name: 'level', out: canon(corrLevel), spec: { milestones: MILESTONES, cases: LEVELS } },
  { name: 'day', out: canon(corrDay), spec: { cases: DAYS } },
  { name: 'points', out: canon(corrPoints), spec: { table: TABLE, cases: ROUNDS } },
  { name: 'progress', out: canon(corrProgress), spec: { records: RECORDS, cases: PROGRESS } },
  { name: 'oplevel', out: canon(corrOp), spec: { cases: OP } },
  { name: 'ace', out: canon(corrAce), spec: { cases: LINEUPS } },
  { name: 'dur', out: canon(corrDur), spec: { cases: DUR } },
  { name: 'date', out: canon(corrDates), spec: { cases: DATES } },
  { name: 'intro', out: canon(INTRO_MS), spec: {} },
  { name: 'row', out: canon(corrRows), spec: { cases: ROWS } },
];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks.reduce((n, c) => n + c.out.length, 0));
