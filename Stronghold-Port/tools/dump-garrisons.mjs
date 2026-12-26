// garrisons/battle.js 的对拍基线：ADD_BOND 授予 / 层数事件 / 属性读取器 / 命中修正。
// 用法：node tools/dump-garrisons.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/garrisons.dump.json');
const dir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dir, f), 'utf8'));
const data = {
  chess: read('chess.json'), enemies: read('enemies.json'), tokens: read('tokens.json'),
  stages: read('stages.json'), waves: read('waves.json'), backups: read('backups.json'),
  effects: read('effects.json'), bonds: read('bonds.json'), items: read('items.json'),
  garrisons: read('garrisons.json'), bands: read('bands.json'),
};

const origError = console.error;
console.error = () => {};
const { Battle } = await import('../reference/app/server/sim/Battle.js');
const GAR = await import('../reference/app/server/sim/content/garrisons/battle.js');
console.error = origError;
const ds = new S.DataSource(data, null);
const stageId = Object.keys(data.stages).sort()[0];
const enemyKey = Object.keys(data.enemies).sort().find((k) => k === 'enemy_1000_gopro_2') ?? Object.keys(data.enemies).sort()[0];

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

const mkBattle = () => {
  const b = new Battle({
    data: ds, stageId, kind: 'normal', seed: 0, timeLimit: 0, autoFinish: false,
    players: [{ playerId: 'p1', dp: 99 }],
  });
  b.start();
  return b;
};
const allyDef = S.normalizeChess(data.chess['chess_char_3_01_a']);
const place = (b, r, c, dir = 'RIGHT') => {
  const u = b._makeAlly(b.players[0], structuredClone(allyDef), 'op', r, c, { dir });
  b._deploy(u, { initial: false });
  return u;
};
const setGar = (u, ids) => { u.def.raw.garrisonIds = ids; return u; };
const bond = (layers = 0, tier = 1, count = 3) => ({ count, active: true, tier, layers });
const layersSnap = (b, ids) => {
  const out = {};
  for (const id of ids) out[id] = b.players[0].bonds?.[id]?.layers ?? 0;
  return out;
};
const garBuffSnap = (u) => u.buffs
  .filter((x) => String(x.key).startsWith('gar:'))
  .map((x) => ({ key: x.key, mods: x.mods ?? null, flags: x.flags ?? null, duration: Number.isFinite(x.duration) ? x.duration : null }))
  .sort((a, b) => String(a.key).localeCompare(String(b.key)));

// 技能开始 → 层数 +5（每场至多 5）
{
  const b = mkBattle();
  const u = setGar(place(b, 10, 4), ['garrison_42_a']);
  b.players[0].bonds = { sargonShip: bond(0) };
  GAR.install(b);
  b.emit('skillStart', { unit: u, skill: u.skill });
  const once = layersSnap(b, ['sargonShip']);
  b.emit('skillStart', { unit: u, skill: u.skill });
  add('garrisons.useskill', { once, twice: layersSnap(b, ['sargonShip']) }, {});
}

// 「每叠加 N 层」读取器
{
  const b = mkBattle();
  const u = setGar(place(b, 10, 4), ['garrison_05_a']);
  u.def.bonds = ['kjeragShip', 'arcaneShip'];
  b.players[0].bonds = { kjeragShip: bond(7), arcaneShip: bond(2) };
  GAR.install(b);
  add('garrisons.reader', { buffs: garBuffSnap(u) }, {});
}

// 属性被动（GAIN_BUFF / attr_common_global_buff）
{
  const b = mkBattle();
  const u1 = setGar(place(b, 10, 4), ['garrison_03_a']);
  const u2 = setGar(place(b, 10, 5), ['garrison_08_a']);
  GAR.install(b);
  add('garrisons.passives', { u1: garBuffSnap(u1), u2: garBuffSnap(u2) }, {});
}

// 部署时 +4（每场至多 12）
{
  const b = mkBattle();
  const u = setGar(place(b, 10, 4), ['garrison_106_a']);
  u.def.bonds = ['yanShip', 'egirShip'];
  b.players[0].bonds = { yanShip: bond(10), egirShip: bond(0) };
  GAR.install(b);
  b.emit('deploy', { unit: u, initial: false });
  add('garrisons.onstart', { layers: layersSnap(b, ['yanShip', 'egirShip']) }, {});
}

// 消耗弹药：每 6 发 +1
{
  const b = mkBattle();
  const u = setGar(place(b, 10, 4), ['garrison_22_a']);
  u.def.bonds = ['lateranoShip'];
  b.players[0].bonds = { lateranoShip: bond(3) };
  GAR.install(b);
  for (let i = 0; i < 6; i++) b.emit('ammoUsed', { unit: u, left: 6 - i, skill: u.skill });
  add('garrisons.ammo', { layers: layersSnap(b, ['lateranoShip']) }, {});
}

// 每击倒 2 名单位 +1
{
  const b = mkBattle();
  const u = setGar(place(b, 10, 4), ['garrison_38_a']);
  u.def.bonds = ['egirShip'];
  b.players[0].bonds = { egirShip: bond(0) };
  GAR.install(b);
  const e = b.spawnEnemy(enemyKey, { row: 10, col: 9 });
  b.emit('kill', { killer: u, victim: e });
  const once = layersSnap(b, ['egirShip']);
  b.emit('kill', { killer: u, victim: e });
  add('garrisons.kill', { once, twice: layersSnap(b, ['egirShip']) }, {});
}

// 自身被击倒
{
  const b = mkBattle();
  const u = setGar(place(b, 10, 4), ['garrison_40_a']);
  u.def.bonds = ['egirShip', 'indomShip'];
  b.players[0].bonds = { egirShip: bond(0), indomShip: bond(0) };
  GAR.install(b);
  b.emit('death', { unit: u, reason: 'killed' });
  add('garrisons.selfdead', { layers: layersSnap(b, ['egirShip', 'indomShip']) }, {});
}

// 范围内敌人进入冻结
{
  const b = mkBattle();
  const u = setGar(place(b, 10, 7), ['garrison_28_a']);
  u.def.bonds = ['kjeragShip'];
  b.players[0].bonds = { kjeragShip: bond(0) };
  GAR.install(b);
  const e = b.spawnEnemy(enemyKey, { row: 10, col: 5 });
  for (let i = 0; i < 10; i++) b.emit('statusApplied', { target: e, status: 'freeze', entered: true });
  add('garrisons.statusApplied', { layers: layersSnap(b, ['kjeragShip']) }, {});
}

// ADD_BOND 授予：身前一格拿到「开启技能时 +1」
{
  const b = mkBattle();
  const u1 = setGar(place(b, 10, 4), ['garrison_72_a']);
  const u2 = place(b, 10, 5);
  u1.def.bonds = ['yanShip'];
  u2.def.bonds = ['yanShip'];
  b.players[0].bonds = { yanShip: bond(0) };
  GAR.install(b);
  b.emit('skillStart', { unit: u2, skill: u2.skill });
  add('garrisons.addbond', { layers: layersSnap(b, ['yanShip']) }, {});
}

// 命中修正：攻击 tag 敌人 ×1.5
{
  const b = mkBattle();
  const u = setGar(place(b, 10, 4), ['garrison_18_a']);
  GAR.install(b);
  const e = b.spawnEnemy('enemy_1148_dssbr', { row: 10, col: 9 });
  const d = b.makeDamage({ amount: 100, type: 'phys', canDodge: false });
  b.emit('hit', { source: u, target: e, dmg: d });
  add('garrisons.hit.tag', { amount: d.amount, mul: d.mul }, {});
}

// 命中修正：弱点伤害
{
  const b = mkBattle();
  const u = setGar(place(b, 10, 4), ['garrison_01_a']);
  GAR.install(b);
  const e = b.spawnEnemy(enemyKey, { row: 10, col: 9 });
  const d = b.makeDamage({ amount: 100, type: 'phys', canDodge: false });
  b.emit('hit', { source: u, target: e, dmg: d });
  add('garrisons.hit.chaos', { type: d.type }, {});
}

// 魔王：身前一格干员因特质加层时额外 +1
{
  const b = mkBattle();
  const u1 = setGar(place(b, 10, 4), ['garrison_59_a']);
  const u2 = place(b, 10, 5);
  u1.def.bonds = ['yanShip'];
  u2.def.bonds = ['yanShip'];
  b.players[0].bonds = { yanShip: bond(0) };
  GAR.install(b);
  const added = b.addLayers('p1', 'yanShip', 1, 'garrison', { source: u2 });
  add('garrisons.additionCnt', { added, layers: layersSnap(b, ['yanShip']) }, {});
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
