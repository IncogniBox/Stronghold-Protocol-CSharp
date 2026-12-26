// server/sim/spec.js 的对拍基线（sanitize / buildBattleSpec / createBattleFromSpec / uniteLeft / battleProgress / LP 表）。
// 用法：node tools/dump-spec.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/spec.dump.json');
const dir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dir, f), 'utf8'));
const data = {
  chess: read('chess.json'), enemies: read('enemies.json'), tokens: read('tokens.json'),
  stages: read('stages.json'), waves: read('waves.json'), backups: read('backups.json'),
  effects: read('effects.json'),
};
const ds = new S.DataSource(data, null);

const origError = console.error;
console.error = () => {};
const SP = await import('../reference/app/server/sim/spec.js');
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

const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });
const stageId = Object.keys(data.stages).sort()[0];

// ---- sanitizeUnitLoadout ----
const units = [
  { uid: 1, chessId: 'a', skillIndex: 2, moduleId: 'uniequip_002_x' },
  { uid: 2, skillIndex: 12, moduleId: 'bad id!', standIn: false },
  { uid: 3, standIn: true, potential: 3, cultivate: 1 },
  { uid: 4, diy: { charId: 'char_x', skillIndex: 2, uniEquipId: 'u' } },
  { uid: 5, diy: { charId: 'bad id', skillIndex: 2 } },
  { uid: 6, potential: 9, cultivate: 4 },
  { uid: 7, kind: 'token', skillIndex: 1, moduleId: 'm', standIn: true, potential: 2, cultivate: 1, diy: { charId: 'c' } },
];
add('sanitize', units.map((u) => SP.sanitizeUnitLoadout({ ...u })), { units });

// ---- buildBattleSpec ----
const specCases = [
  { kind: 'normal', seed: 5, stageId, timeLimit: 60, players: [{ playerId: 'p1', units: [{ uid: 1, skillIndex: 2 }] }] },
  { kind: 'boss', seed: 7, stageId, timeLimit: 60, boss: { poolHp: 100, poolMax: 200 }, area: 2, cs: 'a'.repeat(64), vs: 'b'.repeat(64) },
  { kind: 'normal', seed: 0, stageId, spawns: [{ time: 1 }, { time: Infinity }], morphPairing: 'plus', mods: { x: 1 } },
  { kind: 'normal', stageId, bossHitLimit: null, content: 'generic' },
  { kind: 'normal', stageId, bossHitLimit: 1234, workshopKits: [{ id: 'k', pack: 'p', url: '/u', hash: 'h', callBudget: 5 }, { id: 'k2', url: '/u2', kind: 'token' }, { id: 1 }] },
];
add('build', specCases.map((c) => SP.buildBattleSpec(c)), { cases: specCases.map((c) => ({ ...c, spawns: (c.spawns || []).map((s) => (Number.isFinite(s.time) ? s : { ...s, time: 'Infinity' })) })) });

// ---- createBattleFromSpec ----
const mkSpec = (extra = {}) => ({
  v: 1, kind: 'normal', seed: 5, stageId, players: [], spawns: [], routes: [],
  flags: {}, enemyOverrides: {}, timeLimit: 60, ...extra,
});
const snapB = (b) => ({
  seed: b.seed, kind: b.kind, stageId: b.stageId, timeLimit: b.timeLimit,
  rect: b.rect, contentMode: b.contentMode, pending: b._pending.length,
  flags: { dpInit: b.flags.dpInit, layerGainsEnabled: b.flags.layerGainsEnabled },
  tiles: [b.grid.tile(5, 5)].map((t) => ({ key: t.key, build: t.build, pass: t.pass })),
  killed: b.killed, total: b.total, resolved: b.resolved,
});
const b1 = SP.createBattleFromSpec(mkSpec(), ds);
add('create.normal', snapB(b1), { spec: mkSpec() });
const b2 = SP.createBattleFromSpec(mkSpec({ kind: 'boss', timeLimit: null, boss: { poolHp: 100, poolMax: 200 } }), ds);
add('create.boss', { ...snapB(b2), boss: b2.sharedBoss ? { maxHp: b2.sharedBoss.maxHp, hp: b2.sharedBoss.hp } : null },
  { spec: mkSpec({ kind: 'boss', timeLimit: null, boss: { poolHp: 100, poolMax: 200 } }) });

// ---- uniteLeft / battleProgress ----
const bu = SP.createBattleFromSpec(mkSpec({
  kind: 'unite', timeLimit: null, total: 3,
  spawns: [
    { time: 2, key: 'k', route: 0, row: 1, col: 1, sourcePlayerId: 'p1', enemyKey: 'enemy_x' },
    { time: 3, key: 'k', route: 0, row: 2, col: 1, sourcePlayerId: 'p2', enemyKey: 'enemy_x' },
  ],
}), ds);
add('uniteLeft', SP.uniteLeft(bu), { stageId });
add('progress.unite', SP.battleProgress(bu), { stageId });
const bp = SP.createBattleFromSpec(mkSpec({ kind: 'boss', timeLimit: null, boss: { poolHp: 100, poolMax: 200 } }), ds);
add('progress.boss', SP.battleProgress(bp), { stageId });

// ---- attachLpMeter ----
const bl = SP.createBattleFromSpec(mkSpec(), ds);
const meter = SP.attachLpMeter(bl);
bl.emit('enemyLeak', { enemy: { lpr: 2 } });
bl.emit('enemyLeak', { enemy: {} });
bl.emit('lpLoss', { amount: 3 });
bl.emit('lpLoss', { amount: -1 });
const lp = meter.lp;
meter.detach();
bl.emit('enemyLeak', { enemy: { lpr: 5 } });
add('lpMeter', { lp, afterDetach: meter.lp }, { stageId });

// ---- buildBattleSpec 的 version（0.4：登记表校验 + 非默认才写键） ----
const versionSpecs = [
  { kind: 'normal', stageId, version: 'act2autochess' },
  { kind: 'normal', stageId, version: 'act3autochess@V3_1' },
  { kind: 'normal', stageId, version: 'nope' },
  { kind: 'normal', stageId, version: '' },
];
const versionOut = versionSpecs.map((c) => {
  try { return { spec: c, out: SP.buildBattleSpec(c), error: null }; }
  catch (e) { return { spec: c, out: null, error: { name: e.name, message: e.message } }; }
});
add('build.version', versionOut, { cases: versionSpecs });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
