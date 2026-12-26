// choices.js 的对拍基线：纯函数（赏金 / 门禁 / 战斗计划）+ 战斗侧（自愈 / 无瑕 / 同行门禁 / 敌人减益）。
// 用法：node tools/dump-choices.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/choices.dump.json');
const dir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dir, f), 'utf8'));
const data = {
  chess: read('chess.json'), enemies: read('enemies.json'), tokens: read('tokens.json'),
  stages: read('stages.json'), waves: read('waves.json'), backups: read('backups.json'),
  effects: read('effects.json'), bonds: read('bonds.json'), items: read('items.json'),
  garrisons: read('garrisons.json'), bands: read('bands.json'), choices: read('choices.json'),
};

const origError = console.error;
console.error = () => {};
const { Battle } = await import('../reference/app/server/sim/Battle.js');
const CH = await import('../reference/app/server/sim/content/choices.js');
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

const mkBattle = (effects = []) => {
  const b = new Battle({
    data: ds, stageId, kind: 'normal', seed: 0, timeLimit: 0, autoFinish: false, content: 'kits',
    players: [{ playerId: 'p1', dp: 99, playerEffects: effects }],
  });
  b.start();
  return b;
};
const allyDef = S.normalizeChess(data.chess['chess_char_3_01_a']);
const place = (b, r, c) => {
  const u = b._makeAlly(b.players[0], structuredClone(allyDef), 'op', r, c, { dir: 'RIGHT' });
  b._deploy(u, { initial: false });
  return u;
};
const refOf = (id) => ({ id: `choice:${id}#7`, key: `choice:${id}`, params: {} });
const planSnap = (p) => (p ? {
  effectId: p.effectId, key: p.key, gate: p.gate, heal: p.heal,
  flawless: p.flawless ?? null, opMods: p.opMods ?? null, enemy: p.enemy,
} : null);
const choiceBuffSnap = (u) => u.buffs
  .filter((x) => String(x.key).startsWith('choice:'))
  .map((x) => ({ key: x.key, mods: x.mods ?? null }))
  .sort((a, b) => String(a.key).localeCompare(String(b.key)));

// ---- 纯函数 ----
{
  const ids = CH.choiceCardIds(data);
  add('choices.ids', {
    bounty: ids.bounty.length, tactic: ids.tactic.length, items: ids.items.length,
    firstBounty: ids.bounty.slice(0, 3), firstTactic: ids.tactic.slice(0, 3), firstItem: ids.items.slice(0, 3),
  }, {});

  const eff = (id) => data.effects[id];
  add('choices.bounty', {
    bounty: CH.bountyOf(eff('enemyeffect_3_2')),
    none: CH.bountyOf(eff('allybuff_select_11')),
  }, {});

  const gate = (id) => CH.gateOf(eff(id));
  const g13 = gate('allybuff_select_13');
  const g19 = gate('allybuff_select_19');
  add('choices.gate', {
    benchLeast: g13, benchMost: g19, sameRow: gate('allybuff_select_14'), always: gate('allybuff_select_11'),
    bench: [
      [CH.benchGate(g13, 0), CH.benchGate(g13, 3), CH.benchGate(g13, 9)],
      [CH.benchGate(g19, 0), CH.benchGate(g19, 3), CH.benchGate(g19, 9)],
    ],
    battleParts: ['allybuff_select_11', 'allybuff_select_13', 'allybuff_select_14', 'aceffect_enemy_2', 'map_m01_1']
      .map((id) => [id, CH.hasBattlePart(eff(id))]),
    aliases: CH.mapAliases(eff('map_m01_1')),
  }, {});

  add('choices.plan', {
    heal: planSnap(CH.battlePlanOf(refOf('allybuff_select_11'))),
    flawless: planSnap(CH.battlePlanOf(refOf('allybuff_select_18'))),
    sameRow: planSnap(CH.battlePlanOf(refOf('allybuff_select_14'))),
    enemyMul: planSnap(CH.battlePlanOf(refOf('aceffect_enemy_2'))),
    enemyAdd: planSnap(CH.battlePlanOf(refOf('enemydebuff_select_2'))),
    mapOnly: planSnap(CH.battlePlanOf(refOf('map_m01_1'))),
  }, {});
}

// ---- 战斗侧 ----
// 自愈：受到伤害时回血
{
  const b = mkBattle([refOf('allybuff_select_11')]);
  const u = place(b, 10, 4);
  CH.install(b);
  const before = u.hp;
  b.dealDamage(null, u, b.makeDamage({ amount: 500, type: 'true', canDodge: false }));
  add('choices.install.heal', { before, after: u.hp }, {});
}

// 无瑕：满血持有；受伤后移除
{
  const b = mkBattle([refOf('allybuff_select_18')]);
  const u = place(b, 10, 4);
  CH.install(b);
  b.emit('battleStart', {});
  const full = choiceBuffSnap(u);
  b.dealDamage(null, u, b.makeDamage({ amount: 300, type: 'true', canDodge: false }));
  add('choices.install.flawless', { full, hurt: choiceBuffSnap(u), hp: u.hp, maxHp: u.s.maxHp }, {});
}

// 征召：同行数量门禁
{
  const b = mkBattle([refOf('allybuff_select_14')]);
  const u1 = place(b, 10, 4);
  const u2 = place(b, 10, 5);
  const u3 = place(b, 10, 6);
  const u4 = place(b, 11, 4);
  CH.install(b);
  b.emit('battleStart', {});
  add('choices.install.sameRow', {
    u1: choiceBuffSnap(u1), u2: choiceBuffSnap(u2), u3: choiceBuffSnap(u3), u4: choiceBuffSnap(u4),
  }, {});
}

// 敌人减益：出生时挂上
{
  const b = mkBattle([refOf('aceffect_enemy_2'), refOf('enemydebuff_select_2')]);
  CH.install(b);
  const e = b.spawnEnemy(enemyKey, { row: 10, col: 9 });
  add('choices.install.enemy', { buffs: choiceBuffSnap(e) }, {});
}

// 战术决策的干员增益：开战时被动
{
  const b = mkBattle([refOf('aceffect_band_35')]);
  const u = place(b, 10, 4);
  CH.install(b);
  b.emit('battleStart', {});
  add('choices.install.opMods', { buffs: choiceBuffSnap(u) }, {});
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
