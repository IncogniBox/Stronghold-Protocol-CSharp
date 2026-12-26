// bands/battle.js 的对拍基线：10 条有战斗部分的策略 + Touch 外勤医疗变体。
// 用法：node tools/dump-bands.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/bands.dump.json');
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
const ADD = await import('../reference/app/server/sim/content/bands/battle.js');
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

const mkBattle = (bandId = null) => {
  const b = new Battle({
    data: ds, stageId, kind: 'normal', seed: 0, timeLimit: 0, autoFinish: false, content: 'kits',
    players: [{ playerId: 'p1', dp: 99, bandId }],
  });
  b.start();
  return b;
};
const defOf = (id) => S.normalizeChess(data.chess[id]);
const placeDef = (b, def, r, c, dir = 'RIGHT') => {
  const u = b._makeAlly(b.players[0], structuredClone(def), 'op', r, c, { dir });
  b._deploy(u, { initial: false });
  return u;
};
const allyDef = defOf('chess_char_3_01_a');
const place = (b, r, c, dir = 'RIGHT') => placeDef(b, allyDef, r, c, dir);
const bandBuffSnap = (u) => u.buffs
  .filter((x) => String(x.key).startsWith('band:'))
  .map((x) => ({
    key: x.key, mods: x.mods ?? null, stacks: x.stacks ?? null,
    maxStacks: Number.isFinite(x.maxStacks) ? x.maxStacks : null,
    data: x.data ?? null, shield: x.shield ?? null,
  }))
  .sort((a, b) => String(a.key).localeCompare(String(b.key)));
const bond = (layers = 0, tier = 1, count = 3) => ({ count, active: true, tier, layers });

// 纯函数：哪些策略有战斗部分 / Touch 变体
{
  add('bands.parts', {
    keys: ADD.BATTLE_BUFF_KEYS.slice().sort(),
    has: Object.fromEntries(['band_amiya', 'band_emperor', 'band_amedic', 'band_orchid'].map((id) => [id, ADD.hasBattlePart(id)])),
  }, {});
  const variants = ADD.amedicVariants();
  add('bands.amedic', {
    variants: variants.map((v) => ({ cond: v.cond, cnt: v.cnt, chars: v.chars })),
    elites: [0, 1, 3, 6].map((e) => ADD.amedicCharsFor(e, variants)),
  }, {});
}

// 阿米娅 众志合一
{
  const b = mkBattle('band_amiya');
  const u1 = place(b, 10, 4);
  const u2 = place(b, 10, 5);
  b.players[0].bonds = { yanShip: bond(0), egirShip: bond(0), kjeragShip: bond(0), lateranoShip: bond(0) };
  ADD.install(b);
  add('bands.amiya', { u1: bandBuffSnap(u1), u2: bandBuffSnap(u2) }, {});
}

// 埃芒加德 命结之秘
{
  const b = mkBattle('band_ermengard');
  const u = place(b, 10, 4);
  ADD.install(b);
  const before = { alive: u.alive, r: u.tileR, c: u.tileC };
  b.kill(u);
  add('bands.ermengard', {
    before,
    after: { alive: u.alive, r: u.tileR, c: u.tileC, hp: u.hp, reason: u.removeReason ?? null },
  }, {});
}

// 克莱门莎 崇高牺牲
{
  const b = mkBattle('band_clementia');
  const u = place(b, 10, 4);
  u.def.bonds = ['egirShip'];
  b.players[0].bonds = { egirShip: bond(0) };
  ADD.install(b);
  b.emit('death', { unit: u, reason: 'killed' });
  add('bands.clementia', { layers: b.players[0].bonds.egirShip.layers }, {});
}

// 大帝 加急调派：每次部署叠一层
{
  const b = mkBattle('band_emperor');
  const u = place(b, 10, 4);
  ADD.install(b);
  b.emit('deploy', { unit: u, initial: false });
  b.emit('deploy', { unit: u, initial: false });
  add('bands.emperor', { buffs: bandBuffSnap(u) }, {});
}

// 桑葚 药枚实验：最右列单位攻击时概率获得护盾
{
  const b = mkBattle('band_mberry');
  const right = place(b, 10, 9);
  const left = place(b, 10, 4);
  ADD.install(b);
  b.emit('battleStart', {});
  for (let i = 0; i < 5; i++) b.emit('attack', { attacker: right });
  b.emit('attack', { attacker: left });
  add('bands.mberry', { right: bandBuffSnap(right), left: bandBuffSnap(left) }, {});
}

// 休谟斯 回收利用：地面干员技能结束 → 邻居 +SP
{
  const b = mkBattle('band_humus');
  const melee = placeDef(b, defOf('chess_char_1_02_a'), 10, 4);
  const near = place(b, 10, 5);
  near.skill.sp = 0;
  near.skill.charges = 0;
  ADD.install(b);
  b.emit('skillEnd', { unit: melee, skill: melee.skill, reason: 'duration' });
  add('bands.humus', { sp: near.skill.sp, charges: near.skill.charges }, {});
}

// 卡莱莎 食腐之蝶：击倒后其余单位攻速叠加
{
  const b = mkBattle('band_qalaisa');
  const d = place(b, 10, 4);
  const a = place(b, 10, 5);
  ADD.install(b);
  b.emit('death', { unit: d, reason: 'killed' });
  b.emit('death', { unit: d, reason: 'killed' });
  add('bands.qalaisa', { a: bandBuffSnap(a), d: bandBuffSnap(d) }, {});
}

// 陈 以己之长：物法变弱点伤害
{
  const b = mkBattle('band_chen');
  const u = place(b, 10, 4);
  ADD.install(b);
  const e = b.spawnEnemy(enemyKey, { row: 10, col: 9 });
  const d = b.makeDamage({ amount: 100, type: 'phys', canDodge: false });
  b.emit('hit', { source: u, target: e, dmg: d });
  add('bands.chen', { type: d.type }, {});
}

// 夕 墨色真颜：同名的两名干员
{
  const b = mkBattle('band_dusk');
  const u1 = place(b, 10, 4);
  const u2 = place(b, 10, 5);
  const u3 = placeDef(b, defOf('chess_char_1_02_a'), 10, 6);
  ADD.install(b);
  b.emit('battleStart', {});
  add('bands.dusk', { u1: bandBuffSnap(u1), u2: bandBuffSnap(u2), u3: bandBuffSnap(u3) }, {});
}

// 伊奥莱塔 统御号令：精锐数量
{
  const b = mkBattle('band_ioleta');
  const e1 = placeDef(b, defOf('chess_char_3_01_b'), 10, 4);
  const e2 = placeDef(b, defOf('chess_char_1_02_b'), 10, 5);
  const normal = place(b, 10, 6);
  ADD.install(b);
  b.emit('battleStart', {});
  add('bands.ioleta', {
    e1: bandBuffSnap(e1), e2: bandBuffSnap(e2), normal: bandBuffSnap(normal),
  }, {});
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
