// bonds/core.js 的对拍基线：效果黑板 / reached / 炎佑分摊 / PRD 常数，以及八条核心盟约在
// 部署 / 开技能事件后的 bond:* buff。
// 用法：node tools/dump-bonds.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/bonds.dump.json');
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
const CORE = await import('../reference/app/server/sim/content/bonds/core.js');
console.error = origError;
// 0.4：通用盟约（server/sim/content/bonds/dataDriven.js）已整块退场，没有任何盟约声明 genericBuffs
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
const BONDS = ['yanShip', 'sargonShip', 'victoriaShip', 'kjeragShip', 'lateranoShip', 'egirShip', 'siracusaShip', 'kazimierzShip'];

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
  // 每名干员一份独立 def：场景会按单位改 def.bonds，共用同一对象会让三人都变成成员
  const u = b._makeAlly(b.players[0], structuredClone(allyDef), 'op', r, c, { dir });
  b._deploy(u, { initial: false });
  return u;
};
const bondBuffSnap = (u) => u.buffs
  .filter((x) => String(x.key).startsWith('bond:'))
  .map((x) => ({
    key: x.key, mods: x.mods ?? null, flags: x.flags ?? null,
    duration: Number.isFinite(x.duration) ? x.duration : null,
    stacks: x.stacks ?? null, maxStacks: x.maxStacks ?? null,
  }))
  .sort((a, b) => String(a.key).localeCompare(String(b.key)));

// ---- 纯函数 ----
{
  const out = {};
  for (const id of BONDS) out[id] = CORE.bondBb(id);
  add('bonds.bb', out, {});
  const b = mkBattle();
  b.players[0].bonds = {
    yanShip: { count: 3, active: true, tier: 1, layers: 2 },
    egirShip: { count: 6, active: true, tier: 2, layers: 4 },
    preciShip: { count: 9, active: false, tier: 3, layers: 9 },
  };
  add('bonds.reached', {
    yan3: CORE.reached(b, 'p1', 'yanShip', 3),
    yan6: CORE.reached(b, 'p1', 'yanShip', 6),
    egir6: CORE.reached(b, 'p1', 'egirShip', 6),
    egir9: CORE.reached(b, 'p1', 'egirShip', 9),
    off: CORE.reached(b, 'p1', 'preciShip', 3),
    zero: CORE.reached(b, 'p1', 'yanShip', 0),
  }, {});
  add('bonds.share', { yan: CORE.yanyouShare() }, {});
  add('bonds.prd', [0, 0.03, 0.1, 0.25, 1].map((p) => [p, CORE.prdConstant(p)]), {});
}

// ---- 八条核心盟约：部署 / 开技能后的 bond:* buff ----
for (const bond of BONDS) {
  const b = mkBattle();
  const u1 = place(b, 10, 4);
  const u2 = place(b, 10, 5);
  for (const u of [u1, u2]) u.def.bonds = [bond];
  u1.items = ['chess_item_1_01_e_a'];
  u2.items = ['chess_item_1_01_e_b'];
  const p = b.players[0];
  p.bonds = {
    [bond]: { count: 3, active: true, tier: 1, layers: 2 },
    maniShip: { count: 1, active: true, tier: 1, layers: 0 },
  };
  CORE.install(b);
  b.emit('deploy', { unit: u1, initial: false });
  b.emit('deploy', { unit: u2, initial: false });
  b.emit('skillStart', { unit: u1, skill: u1.skill });
  add('bonds.install.' + bond, { u1: bondBuffSnap(u1), u2: bondBuffSnap(u2) }, { bond });
}

// ---- dataDriven：通用盟约加成的 0.3.1 用例已随 0.4 退场 ----

// ---- addon：15 条追加盟约的战斗侧 ----
const ADD = await import('../reference/app/server/sim/content/bonds/addon/battle.js');
const enemyKey = Object.keys(data.enemies).sort().find((k) => k === 'enemy_1000_gopro_2') ?? Object.keys(data.enemies).sort()[0];
const skillSnap = (u) => (u && u.skill ? { sp: u.skill.sp, charges: u.skill.charges, spCostMul: u.skill.spCostMul } : null);
{
  add('bonds.addon.procChance', [
    ADD.procChance({ base_prob: 0.2, prob_per_stack: 0.01 }, 30),
    ADD.procChance({ base_prob: 2, prob_per_stack: 0 }, 0),
    ADD.procChance({}, 5),
    ADD.procChance({ base_prob: 0.1, prob_per_stack: 0.5 }, 10),
  ], {});
  add('bonds.addon.bondBb', { preci: ADD.bondBb('preciShip'), none: ADD.bondBb('nope') }, {});
}

// 被动（全员 / 成员 / 精锐）
{
  const b = mkBattle();
  const u1 = place(b, 10, 4);
  const u2 = place(b, 10, 5);
  const u3 = place(b, 10, 6);
  u1.def.bonds = ['preciShip', 'steadShip', 'deputShip', 'raidShip', 'emptyShip', 'soloShip', 'suntShip', 'arcaneShip', 'skillfulShip'];
  u2.def.bonds = ['preciShip', 'steadShip', 'deputShip', 'raidShip', 'emptyShip', 'suntShip', 'arcaneShip', 'skillfulShip'];
  const p = b.players[0];
  p.bonds = {
    preciShip: { count: 3, active: true, tier: 2, layers: 2 },
    steadShip: { count: 3, active: true, tier: 1, layers: 2 },
    deputShip: { count: 3, active: true, tier: 1, layers: 2 },
    raidShip: { count: 3, active: true, tier: 1, layers: 60 },
    emptyShip: { count: 3, active: true, tier: 1, layers: 0 },
    soloShip: { count: 3, active: true, tier: 1, layers: 0 },
    suntShip: { count: 5, active: true, tier: 2, layers: 0 },
    arcaneShip: { count: 3, active: true, tier: 2, layers: 2 },
    skillfulShip: { count: 3, active: true, tier: 1, layers: 2 },
    indomShip: { count: 3, active: true, tier: 1, layers: 300 },
  };
  ADD.install(b);
  add('bonds.addon.passives', {
    u1: bondBuffSnap(u1), u2: bondBuffSnap(u2), u3: bondBuffSnap(u3),
    sk1: skillSnap(u1), sk3: skillSnap(u3),
  }, {});
}

// 灵巧 光环
{
  const b = mkBattle();
  const m = place(b, 10, 4);
  m.def.bonds = ['skillfulShip'];
  const near = place(b, 10, 5);
  const far = place(b, 10, 9);
  b.players[0].bonds = { skillfulShip: { count: 3, active: true, tier: 1, layers: 2 } };
  ADD.install(b);
  b.emit('battleStart', {});
  add('bonds.addon.aura', { m: bondBuffSnap(m), near: bondBuffSnap(near), far: bondBuffSnap(far) }, {});
}

// 独行：部署 +SP
{
  const b = mkBattle();
  const u = place(b, 10, 4);
  u.def.bonds = ['soloShip'];
  b.players[0].bonds = { soloShip: { count: 3, active: true, tier: 1, layers: 0 } };
  ADD.install(b);
  u.skill.sp = 0;
  u.skill.charges = 0;
  b.emit('deploy', { unit: u, initial: false });
  add('bonds.addon.soloSp', skillSnap(u), {});
}

// 迅捷：技能结束 +SP
{
  const b = mkBattle();
  const u = place(b, 10, 4);
  u.def.bonds = ['swiftShip'];
  b.players[0].bonds = { swiftShip: { count: 3, active: true, tier: 1, layers: 999 } };
  ADD.install(b);
  u.skill.sp = 0;
  u.skill.charges = 0;
  b.emit('skillEnd', { unit: u, skill: u.skill, reason: 'duration' });
  add('bonds.addon.swiftSp', skillSnap(u), {});
}

// 不屈：击倒后立刻免费再部署
{
  const b = mkBattle();
  const u = place(b, 10, 4);
  u.def.bonds = ['indomShip'];
  b.players[0].bonds = { indomShip: { count: 3, active: true, tier: 1, layers: 300 } };
  ADD.install(b);
  const before = { alive: u.alive, r: u.tileR, c: u.tileC };
  b.kill(u);
  add('bonds.addon.indom', {
    before,
    after: { alive: u.alive, r: u.tileR, c: u.tileC, reason: u.removeReason ?? null, hp: u.hp },
  }, {});
}

// 坚守（2 档）：分流 + 反伤 + 脆弱
{
  const b = mkBattle();
  const u1 = place(b, 10, 4);
  const u2 = place(b, 10, 5);
  u1.def.bonds = ['steadShip'];
  b.players[0].bonds = { steadShip: { count: 3, active: true, tier: 2, layers: 2 } };
  ADD.install(b);
  const e = b.spawnEnemy(enemyKey, { row: 10, col: 9 });
  const hp1 = u1.hp, hp2 = u2.hp, hpE = e.hp;
  b.dealDamage(e, u2, b.makeDamage({ amount: 1000, type: 'phys', canDodge: false }));
  add('bonds.addon.stead', {
    hp1: [hp1, u1.hp], hp2: [hp2, u2.hp], hpE: [hpE, e.hp],
    frag: e.buffs.filter((x) => x.key === 'fragile').map((x) => ({
      key: x.key, duration: Number.isFinite(x.duration) ? x.duration : null, stacks: x.stacks ?? null,
    })),
  }, {});
}

// 奥术：成员法术命中 → 目标易伤（满血 / 低血）
{
  const b = mkBattle();
  const u = place(b, 10, 4);
  u.def.bonds = ['arcaneShip'];
  b.players[0].bonds = { arcaneShip: { count: 3, active: true, tier: 2, layers: 2 } };
  ADD.install(b);
  const e = b.spawnEnemy(enemyKey, { row: 10, col: 9 });
  const arcSnap = () => e.buffs.filter((x) => x.key === 'bond:arcaneShip').map((x) => ({
    key: x.key, mods: x.mods ?? null, duration: Number.isFinite(x.duration) ? x.duration : null, stacks: x.stacks ?? null,
  }));
  b.dealDamage(u, e, b.makeDamage({ amount: 100, type: 'arts', canDodge: false }));
  const full = arcSnap();
  e.hp = e.s.maxHp * 0.3;
  b.dealDamage(u, e, b.makeDamage({ amount: 100, type: 'arts', canDodge: false }));
  add('bonds.addon.arcane', { full, low: arcSnap(), hp: e.hp }, {});
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
