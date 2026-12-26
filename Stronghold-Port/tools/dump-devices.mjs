// content/devices.js 的对拍基线：真实 data/stages.json 的几张地形 / 装置图 × （可选）地图卡覆盖。
// 用法：node tools/dump-devices.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/devices.dump.json');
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
const { Battle } = await import('../reference/app/server/sim/Battle.js');
const D = await import('../reference/app/server/sim/content/devices.js');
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

// ---- 纯函数：覆盖 / 气流关系 ----
const mapObj = (m) => Object.fromEntries([...m.entries()].sort((a, b2) => String(a[0]).localeCompare(String(b2[0]))));
const ps1 = {
  playerId: 'p1',
  input: { deviceOverrides: { 'a#0': true, 'b#1': 0, 'plain': true } },
  playerEffects: [{ params: { 'c#2': 'false', 'd#3': 1, 'e#4': 'x' } }],
};
const ps2 = { playerId: 'p2', input: { deviceOverrides: { 'b#1': true } }, playerEffects: [] };
add('overrides.player', [mapObj(D.playerDeviceOverrides(ps1)), mapObj(D.playerDeviceOverrides(ps2)), mapObj(D.playerDeviceOverrides(null))], { ps: [ps1, ps2] });
add('overrides.battle', mapObj(D.deviceOverridesOf({
  players: [ps1, ps2], opts: { deviceOverrides: { 'a#0': false, 'z#9': true } },
})), { ps: [ps1, ps2], opts: { deviceOverrides: { 'a#0': false, 'z#9': true } } });

const DIRS = ['UP', 'RIGHT', 'DOWN', 'LEFT'];
add('airflow.relation', DIRS.flatMap((a) => DIRS.map((b) => [a, b, D.airflowRelationOf(a, b)])), {});

// ---- 真实舞台：地形 + 装置 ----
const STAGES = [
  'act1autochess_m01',
  'act1autochess_m04', // 活性源石
  'act1autochess_m03', // 平台
  'act2autochess_m01', // 气流
  'act2autochess_m02', // 沼泽
  'act2autochess_m03', // 烟雾
  'act2autochess_m04', // 深水
];

const snap = (b) => {
  const R = b.rect;
  const terrain = [];
  for (let r = R.r0; r <= R.r1; r++)
    for (let c = R.c0; c <= R.c1; c++) {
      const t = D.terrainAt(b, r, c);
      if (t) terrain.push([r, c, t]);
    }
  const devices = b.allyUnits
    .filter((u) => u.kind === 'device')
    .map((u) => ({
      defId: u.defId, r: u.tileR, c: u.tileC, alive: u.alive, hp: u.hp, dir: u.dir,
      ownerId: u.ownerId ?? null, obstacle: !!u.obstacle,
    }))
    .sort((a, b2) => a.r - b2.r || a.c - b2.c || String(a.defId).localeCompare(String(b2.defId)));
  const turrets = b.allyUnits
    .filter((u) => u.mem && u.mem.turret)
    .map((u) => ({ defId: u.defId, r: u.tileR, c: u.tileC, baseAspd: u.base.aspd, keys: u.mem.turret.keys }))
    .sort((a, b2) => a.r - b2.r || a.c - b2.c);
  return { rect: [R.r0, R.r1, R.c0, R.c1], terrain, devices, turrets };
};

const mkBattle = (stageId, overrides) => {
  const opts = { data: ds, stageId, kind: 'normal', seed: 0, timeLimit: 0, autoFinish: false,
    players: [{ playerId: 'p1', dp: 10 }] };
  if (overrides) opts.deviceOverrides = overrides;
  const b = new Battle(opts);
  b.start();
  return b;
};

for (const stageId of STAGES) {
  if (!data.stages[stageId]) continue;
  add('stage.' + stageId, snap(mkBattle(stageId)), { stageId });
}

// 地图卡覆盖：关掉第一只箱子 + 打开某只隐藏箱子（若数据里有）
{
  const raw = data.stages['act1autochess_m01'];
  const crates = (raw.devices || []).filter((d) => d.role === 'crate' && d.alias);
  const overrides = {};
  if (crates.length) overrides[crates[0].alias] = false;
  add('stage.act1autochess_m01.crateOff', snap(mkBattle('act1autochess_m01', overrides)), { stageId: 'act1autochess_m01', overrides });
}

// 机械援助：打开一只“双眼皮”炮台
{
  const raw = data.stages['act2autochess_m01'];
  const turret = (raw.devices || []).find((d) => (d.key === 'trap_1104_aclasert' || d.role === 'turret') && d.alias);
  const overrides = {};
  if (turret) overrides[turret.alias] = true;
  add('stage.act2autochess_m01.turretOn', snap(mkBattle('act2autochess_m01', overrides)), { stageId: 'act2autochess_m01', overrides });
}

// ---- 真实舞台上的地面效果：干员站在地形 / 气流格上跑 2 秒 ----
const allyDef = S.normalizeChess(data.chess['chess_char_3_01_a']);
const terrainBuffSnap = (u) => ({
  terrain: u.mem.terrain ?? null,
  mireStacks: u.mem.mireStacks ?? null,
  hp: u.hp,
  buffs: u.buffs
    .filter((b) => String(b.key).startsWith('terrain:'))
    .map((b) => ({ key: b.key, mods: b.mods ?? null, flags: b.flags ?? null, timeLeft: b.timeLeft ?? null }))
    .sort((a, b2) => String(a.key).localeCompare(String(b2.key))),
});

const terrainAllyCase = (name, stageId, key) => {
  const b = mkBattle(stageId);
  const R = b.rect;
  let tile = null;
  for (let r = R.r0; r <= R.r1 && !tile; r++)
    for (let c = R.c0; c <= R.c1; c++)
      if (D.terrainAt(b, r, c) === key) { tile = [r, c]; break; }
  if (!tile) { add(name, { skipped: true }, { stageId, kind: 'terrainAlly', key }); return; }
  const u = b._makeAlly(b.players[0], allyDef, 'op', tile[0], tile[1], { dir: 'RIGHT' });
  b._deploy(u, { initial: false });
  for (let i = 0; i < 60; i++) b.step();
  add(name, terrainBuffSnap(u), { stageId, kind: 'terrainAlly', key, tile, dir: 'RIGHT' });
};

terrainAllyCase('tick.mire', 'act2autochess_m02', 'mire');
terrainAllyCase('tick.smog', 'act2autochess_m03', 'smog');
terrainAllyCase('tick.infection', 'act1autochess_m04', 'infection');

// 气流：找第一格带流场的格，干员朝与鼓风机同向站上去（equal ⇒ ATK 加成）
{
  const b = mkBattle('act2autochess_m01');
  const R = b.rect;
  let tile = null, flowDir = null;
  const flowByKey = new Map();
  for (const d of b.stage.devices || []) {
    if (d.role !== 'blower' || !d.raw || !d.raw.rangeTiles) continue;
    for (const p of d.raw.rangeTiles) flowByKey.set(p[0] * 21 + p[1], String(d.dir || 'UP').toUpperCase());
  }
  for (let r = R.r0; r <= R.r1 && !tile; r++)
    for (let c = R.c0; c <= R.c1; c++)
      if (flowByKey.has(r * 21 + c)) { tile = [r, c]; flowDir = flowByKey.get(r * 21 + c); break; }
  if (!tile) { add('tick.airflow', { skipped: true }, { stageId: 'act2autochess_m01', kind: 'airflowAlly' }); }
  else {
    const u = b._makeAlly(b.players[0], allyDef, 'op', tile[0], tile[1], { dir: flowDir });
    b._deploy(u, { initial: false });
    for (let i = 0; i < 30; i++) b.step();
    add('tick.airflow', terrainBuffSnap(u), { stageId: 'act2autochess_m01', kind: 'airflowAlly', tile, dir: flowDir });
  }
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
