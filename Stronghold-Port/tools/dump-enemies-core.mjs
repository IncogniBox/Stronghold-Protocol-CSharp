// content/enemies/helpers.js + content/enemies.js 运行时核心的对拍基线（能力簿记 / 分发表 / 选择与伤害助手）。
// 用法：node tools/dump-enemies-core.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/enemies.dump.json');
const dir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dir, f), 'utf8'));
const data = {
  chess: read('chess.json'), enemies: read('enemies.json'), tokens: read('tokens.json'),
  stages: read('stages.json'), waves: read('waves.json'), backups: read('backups.json'),
  effects: read('effects.json'),
};

const origError = console.error;
console.error = () => {};
const { Battle } = await import('../reference/app/server/sim/Battle.js');
const E = await import('../reference/app/server/sim/content/enemies.js');
console.error = origError;
const ds = new S.DataSource(data, null);
const stageId = Object.keys(data.stages).sort()[0];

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
const enemyKeys = Object.keys(data.enemies).sort();
const plainKey = enemyKeys.find((k) => k === 'enemy_1000_gopro_2') ?? enemyKeys[0];
const rngKey = 'enemy_1002_bigbo';

const mkBattle = (extra = {}) => {
  const b = new Battle({
    data: ds, stageId, kind: 'normal', seed: 0, timeLimit: 0, autoFinish: false,
    players: [{ playerId: 'p1', dp: 99 }], ...extra,
  });
  b.start();
  return b;
};
const allyDef = S.normalizeChess(data.chess['chess_char_3_01_a']);
const placeAlly = (b, r, c, dir = 'RIGHT') => {
  const u = b._makeAlly(b.players[0], allyDef, 'op', r, c, { dir });
  b._deploy(u, { initial: false });
  return u;
};

// ---- abOf：talent / 技能槽的合并 ----
{
  const ov = {
    talents: { bb: { 'attack@x': 5 }, bbStr: { 'attack@x': '5' } },
    skills: [{ prefabKey: 'Skill_2', cooldown: 7, initCooldown: 2, spCost: 3, bb: { atk_scale: 1.5 }, bbStr: { atk_scale: '1.5' } }],
  };
  const b = mkBattle({ enemyOverrides: { [plainKey]: ov } });
  const e = b.spawnEnemy(plainKey, { row: 10, col: 4 });
  const ab = E.abOf(b, e);
  add('ab.merge', {
    key: ab.key,
    tKeys: Object.keys(ab.t).sort(),
    tX: ab.t['attack@x'] ?? null,
    skills: Object.keys(ab.sk).sort().map((k) => [k, ab.sk[k].cd, ab.sk[k].icd, ab.sk[k].sp, ab.sk[k].slot, ab.sk[k].bb, ab.sk[k].bs]),
    origMaxHp: ab.origMaxHp,
  }, { key: plainKey, ov });
}

// ---- 分发表 + 每 tick / 技能冷却 ----
{
  const b = mkBattle();
  const u = placeAlly(b, 10, 4);
  const e = b.spawnEnemy(plainKey, { row: 10, col: 5 });
  const log = [];
  e.mem.ev = log;
  const a1 = {
    tick: (bb, ee, aa, dt) => log.push(['tick', dt > 0]),
    iv: 0.5,
  };
  const a2 = {
    sil: true,
    hitIn: () => log.push(['hitIn']),
    status: (c) => log.push(['status', c.status]),
  };
  const a3 = {
    cd: 1, left: 1,
    cond: () => true,
    fire: () => log.push(['fire']),
  };
  E.attach(b, e, [a1, a2, a3]);
  for (let i = 0; i < 60; i++) b.step();
  const after = log.slice();
  b.applyStatus(e, 'silence', { duration: 5 });
  for (let i = 0; i < 30; i++) b.step();
  add('ability.dispatch', {
    after,
    silent: log.slice(),
    casts: a3.casts ?? 0,
    left: a3.left,
  }, { key: plainKey, steps: 60, silSteps: 30 });
}

// ---- 选择助手 ----
{
  const b = mkBattle();
  const a1 = placeAlly(b, 10, 4);
  const a2 = placeAlly(b, 11, 4);
  const a3 = placeAlly(b, 10, 7);
  a3.hidden = true;
  const e = b.spawnEnemy(plainKey, { row: 10, col: 5 });
  const ids = (xs) => xs.map((u) => u.id).sort((x, y) => x - y);
  add('helpers.selection', {
    tiles: ids(E.alliesInTiles(b, 10, 4, 'plus', 1)),
    box: ids(E.alliesInTiles(b, 10, 4, 'box', 1)),
    near: ids(E.targetsNear(b, e, 3)),
    all: ids(E.allTargets(b, e)),
    area: ids(E.areaAllies(b, e, 10, 4, 2)),
    aura: ids(E.auraAllies(b, e, 10, 4, 2)),
    field: ids(E.fieldAllies(b, e)),
    locked: ids(E.targetAndArea(a1, [a2, a3])),
    prio: ids(E.byPriority(e, [a2, a1])),
  }, { key: plainKey });
}

// ---- 伤害 / 技能助手 ----
{
  const b = mkBattle();
  const u = placeAlly(b, 10, 4);
  const e = b.spawnEnemy(plainKey, { row: 10, col: 5 });
  const hp0 = u.hp, ehp0 = e.hp;
  const d1 = E.hurt(b, e, u, 37, 'phys');
  const d2 = E.elem(b, e, u, 'erosion', 21);
  const d3 = E.hurt(b, e, u, 11, 'arts');
  add('helpers.damage', {
    d1, d2, d3,
    dh: hp0 - u.hp, eh: ehp0 - e.hp, alive: [u.alive, e.alive],
  }, { key: plainKey });
}

// ---- zone / 频次 / 形态 / lpLoss / expose ----
{
  const b = mkBattle();
  const u = placeAlly(b, 10, 4);
  const e = b.spawnEnemy(plainKey, { row: 10, col: 5 });
  E.setHits(e, 5);
  const before = { maxHp: e.base.maxHp, hp: e.hp };
  E.hitCount(b, e, true, false);
  const flags = { ...E.isHitCount(e) ? { hit: true } : {} };
  E.setForm(b, e, 'form2');
  E.expose(b, u, 3, 1.5);
  const h = E.zone(b, { x: 4, y: 10, r: 1, life: 1.0, iv: 0.5, pick: (x, y, r) => b.alliesInRadius(x, y, r), tick: (xs) => xs.forEach((a) => E.hurt(b, e, a, 5)) });
  for (let i = 0; i < 40; i++) b.step();
  add('helpers.misc', {
    before, form: e.form, hit: E.isHitCount(e),
    exposed: u.buffs.filter((x) => x.key === 'ab:exposed').map((x) => [x.timeLeft, x.mods]),
    zoneCancelled: h.cancelled,
    uHpLoss: u.hp < u.s.maxHp,
  }, { key: plainKey });
}

// ---- 子体 / 路线 ----
{
  const b = mkBattle();
  const e = b.spawnEnemy(plainKey, { row: 10, col: 4, route: { motion: 'WALK', start: [10, 4], end: [10, 12], checkpoints: [{ r: 10, c: 9 }] } });
  const kids = E.spawnChildren(b, e, plainKey, 3);
  const rem = E.remainingRoute(e);
  const stay = E.stayRoute(e, 9);
  add('helpers.children', {
    n: kids.length,
    tiles: kids.map((k) => [Math.round(k.y * 100) / 100, Math.round(k.x * 100) / 100]),
    remKeys: Object.keys(rem).sort(),
    remEnd: rem.end,
    staySteps: stay.steps,
    sameKey: kids.every((k) => k.defId === e.defId),
  }, { key: plainKey });
}

// ---- canCast / 失衡 / 沉默 / 眩晕 ----
{
  const b = mkBattle();
  const e = b.spawnEnemy(plainKey, { row: 10, col: 4 });
  const out = [];
  out.push(E.canCast(e, false, b));
  e.unbalanceUntil = 2;
  b.time = 1;
  out.push(E.canCast(e, false, b));
  b.time = 3;
  out.push(E.canCast(e, false, b));
  b.applyStatus(e, 'silence', { duration: 2 });
  out.push(E.canCast(e, false, b), E.canCast(e, true, b));
  add('ability.canCast', out.map((x) => !!x), { key: plainKey });
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);


