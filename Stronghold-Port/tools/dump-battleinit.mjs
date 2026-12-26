// server/sim/Battle.js 构造器（_init）的对拍基线。真实 data/*.json + 一个真实舞台。
// 用法：node tools/dump-battleinit.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/battleinit.dump.json');
const dir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dir, f), 'utf8'));
const data = {
  chess: read('chess.json'), enemies: read('enemies.json'), tokens: read('tokens.json'),
  stages: read('stages.json'), waves: read('waves.json'), backups: read('backups.json'),
  effects: read('effects.json'),
};
const ds = new S.DataSource(data, null);

// Battle.js 构造期会 installContent（领域模块在 reference 副本里可能加载失败并打日志）；静音这段
const origError = console.error;
console.error = () => {};
const { Battle } = await import('../reference/app/server/sim/Battle.js');
console.error = origError;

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
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const stageIds = Object.keys(data.stages).sort();
const stageId = stageIds[0];

const snap = (b) => ({
  seed: b.seed, kind: b.kind, modeId: b.modeId, round: b.round, fieldId: b.fieldId,
  stageId: b.stageId, rect: b.rect,
  timeLimit: b.timeLimit, dt: b.dt, time: b.time, tickCount: b.tickCount,
  contentMode: b.contentMode,
  flags: ['layerGainsEnabled', 'dpInit', 'dpPerSec', 'dpMax', 'startOpCooldown']
    .reduce((o, k) => (o[k] = b.flags[k], o), {}),
  players: b.players.map((p) => ({ playerId: p.playerId ?? null, dp: p.dp ?? null })),
  routes: b.routes.map((r) => ({
    motion: r.motion ?? null, start: r.start ?? null, end: r.end ?? null,
    cps: (r.checkpoints ?? []).length,
  })),
  pending: b._pending.map((p) => ({ time: p.time, seq: p.seq, key: p.key ?? null })),
  counts: {
    units: b.units.length, enemies: b.enemies.length, allies: b.allyUnits.length,
    occ: b._occ.filter((x) => x).length,
  },
  seqs: { id: b._idSeq, attack: b._attackSeq, deploy: b._deploySeq, spawn: b._spawnSeq },
  totals: { killed: b.killed, total: b.total, killedInTotal: b.killedInTotal, leakedInTotal: b.leakedInTotal, leaked: b.leakedCount },
  tiles: [b.grid.tile(0, 0), b.grid.tile(5, 5), b.grid.tile(10, 10), b.grid.tile(18, 20)].map((t) => ({
    key: t.key, height: t.height, build: t.build, pass: t.pass, terrain: t.terrain ?? null,
  })),
  started: b.started, finished: b.finished, reason: b.reason,
});

const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

const optsCommon = {
  seed: 42, kind: 'boss', modeId: 'mode_x', round: 3, fieldId: 'f1',
  stageId, players: [{ playerId: 'p1', dp: 5 }],
  flags: { dpInit: 7 }, timeLimit: 0,
  routes: [{ id: 0, legs: [{ r: 1, c: 1 }] }],
  enemyOverrides: { k: { stats: { hp: 2 } } },
  spawns: [
    { time: 2, key: 'k', route: 0, row: 1, col: 1 },
    { time: 0.5, key: 'k', route: 0, row: 1, col: 2 },
  ],
};
const b1 = new Battle({ ...optsCommon, data: ds });
add('init.boss', snap(b1), { opts: { ...optsCommon, stageId } });

const b2 = new Battle({ data: ds, stageId, kind: 'normal', seed: 0 });
add('init.defaults', snap(b2), { opts: { stageId, kind: 'normal', seed: 0 } });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
