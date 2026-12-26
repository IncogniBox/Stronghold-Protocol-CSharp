// content/dsl（validate / compile / vocab）的对拍：结构检查、值表达式、条件、编译结果与天赋动作。
// 用法：node tools/dump-dsl.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/dsl.dump.json');
const dir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dir, f), 'utf8'));
const data = {
  chess: read('chess.json'), enemies: read('enemies.json'), tokens: read('tokens.json'),
  stages: read('stages.json'), waves: read('waves.json'), backups: read('backups.json'),
  effects: read('effects.json'), bonds: read('bonds.json'), items: read('items.json'),
  garrisons: read('garrisons.json'), bands: read('bands.json'),
};
const chessRec = data.chess['chess_char_3_01_a'];

const origError = console.error;
console.error = () => {};
const { Battle } = await import('../reference/app/server/sim/Battle.js');
const V = await import('../reference/app/server/sim/content/dsl/vocab.js');
const C = await import('../reference/app/server/sim/content/dsl/validate.js');
const K = await import('../reference/app/server/sim/content/dsl/compile.js');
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
  if (typeof v === 'function') return '"fn"';
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });
const problems = (r) => r.problems.map((p) => ({ code: p.code, path: p.path, zh: p.zh }));

const mkBattle = () => {
  const b = new Battle({
    data: ds, stageId, kind: 'normal', seed: 0, timeLimit: 0, autoFinish: false, content: 'kits',
    players: [{ playerId: 'p1', dp: 99 }],
  });
  b.start();
  return b;
};
const allyDef = S.normalizeChess(structuredClone(chessRec));
const place = (b, r, c) => {
  const u = b._makeAlly(b.players[0], structuredClone(allyDef), 'op', r, c, { dir: 'RIGHT' });
  b._deploy(u, { initial: false });
  return u;
};

// ---- 结构检查 ----
{
  const good = {
    dsl: 1, pluginId: 'p1_test', budget: 100,
    skill: { kind: 'duration', duration: { bb: 'dur', default: 3 }, mods: { atkPct: { bb: 'atk' } } },
    talents: [{ when: 'deploy', do: [{ damage: { target: 'self', amount: 10 } }] }],
    trait: { mods: { defPct: 0.1 } },
  };
  add('dsl.validate.good', { ok: C.validateDsl(good).ok, problems: problems(C.validateDsl(good)) }, {});

  const cases = {
    shape: C.validateDsl(null),
    version: C.validateDsl({ dsl: 2 }),
    pluginId: C.validateDsl({ dsl: 1, pluginId: 'bad id!' }),
    budget: C.validateDsl({ dsl: 1, pluginId: 'p', budget: 0 }),
    trigger: C.validateDsl({ dsl: 1, pluginId: 'p', talents: [{ when: 'nope' }] }),
    every: C.validateDsl({ dsl: 1, pluginId: 'p', talents: [{ when: 'every', seconds: 0 }] }),
    hpBelow: C.validateDsl({ dsl: 1, pluginId: 'p', talents: [{ when: 'hpBelow', below: 2 }] }),
    cond: C.validateDsl({ dsl: 1, pluginId: 'p', talents: [{ when: 'deploy', if: { nope: 1 } }] }),
    action: C.validateDsl({ dsl: 1, pluginId: 'p', talents: [{ when: 'deploy', do: [{ damage: { amount: 1 }, heal: { amount: 1 } }] }] }),
    target: C.validateDsl({ dsl: 1, pluginId: 'p', talents: [{ when: 'deploy', do: [{ damage: { target: 'nope', amount: 1 } }] }] }),
    value: C.validateDsl({ dsl: 1, pluginId: 'p', talents: [{ when: 'deploy', do: [{ damage: { amount: { bb: 'x', mul: [1] } } }] }] }),
    div0: C.validateDsl({ dsl: 1, pluginId: 'p', talents: [{ when: 'deploy', do: [{ damage: { amount: { div: [1, 0] } } }] }] }),
    skill: C.validateDsl({ dsl: 1, pluginId: 'p', skill: { kind: 'nope' } }),
    meta: C.validateDsl({ dsl: 1, pluginId: 'p', meta: { key: 'bad', on: [] } }),
    loop: C.validateDsl({ dsl: 1, pluginId: 'p', loop: 1 }),
  };
  const out = {};
  for (const [k, r] of Object.entries(cases)) out[k] = { ok: r.ok, problems: problems(r) };
  add('dsl.validate.errors', out, {});
}

// ---- 备战规格 ----
{
  const good = {
    dsl: 1, pluginId: 'p1_test',
    meta: { key: 'effect:p1_test:foo', on: [{ when: 'roundStart', do: [{ funds: { amount: 2 } }] }] },
  };
  const bad = {
    dsl: 1, pluginId: 'p1_test',
    meta: { key: 'effect:other:foo', on: [] },
  };
  add('dsl.prep', {
    good: { ok: C.validatePrepSpec(good, 'p1_test').ok },
    bad: { ok: C.validatePrepSpec(bad, 'p1_test').ok, problems: problems(C.validatePrepSpec(bad, 'p1_test')) },
  }, {});
}

// ---- 值表达式 ----
{
  const b = mkBattle();
  const u = place(b, 10, 4);
  const env = { bb: { atk: 0.25, dur: 4 }, chess: chessRec, def: null, pluginId: 'p1_test', budget: 8000, spec: {} };
  const rt = V.makeRuntime(b, u, env, {});
  const expr = {
    number: 2.5, bool: true, nil: null, string: '1.5',
    bb: { bb: 'atk' }, bbDefault: { bb: 'none', default: 0.7 },
    talent: { talent: [0, 'atk'] }, trait: { trait: 'atk' },
    stat: { stat: 'atk' }, statTarget: { stat: 'maxHp', of: 'target' },
    mul: { mul: [2, { bb: 'atk' }, 3] }, add: { add: [1, 2, { bb: 'dur' }] },
    sub: { sub: [10, 3, 2] }, div: { div: [9, 3, 2] }, div0: { div: [1, 0] },
    min: { min: [3, 1, 2] }, max: { max: [3, 1, 2] }, unknown: { nope: 1 },
    emptyArr: { add: [] },
  };
  const out = {};
  for (const [k, e] of Object.entries(expr)) out[k] = V.resolveValue(e, env, rt);
  add('dsl.value', out, {});

  add('dsl.mods', {
    mods: V.resolveMods({ atkPct: { bb: 'atk' }, flat: 3, bad: { nope: 1 } }, env, rt),
  }, {});
}

// ---- 条件 ----
{
  const b = mkBattle();
  const u = place(b, 10, 4);
  const e = b.spawnEnemy(enemyKey, { pos: [10, 5] });
  b.step(); // 敌人空间索引在 step 里建立
  b.players[0].bonds = { yanShip: { count: 3, active: true, tier: 2, layers: 1 } };
  const env = { bb: { below: 2 }, chess: null, def: null, pluginId: 'p1_test', budget: 8000, spec: {} };
  const rt = V.makeRuntime(b, u, env, {});
  const conds = {
    none: null,
    selfHpBelowFalse: { selfHpBelow: 0.5 },
    enemies: { enemiesInRange: 1 },
    enemiesMany: { enemiesInRange: 99 },
    bond: { bondActive: 'yanShip' },
    bondTier: { bondActive: { id: 'yanShip', tier: 3 } },
    bondMissing: { bondActive: 'nope' },
    skillActiveNo: { skillActive: true },
    targetHasNo: { targetHas: 'stun' },
  };
  const out = {};
  for (const [k, c] of Object.entries(conds)) out[k] = V.evalCond(c, rt);
  add('dsl.cond', out, {});
}

// ---- 编译 ----
{
  const spec = {
    dsl: 1, pluginId: 'p1_test', budget: 50,
    skill: {
      kind: 'duration', duration: { bb: 'dur', default: 3 },
      mods: { atkPct: { bb: 'atk' } }, flags: { stun: { bb: 'stun' } },
      targeting: { maxTargets: 2, rangeExtend: 1 }, attack: { atkScale: 1.5, onHitStatus: { key: 'stun', duration: 1 } },
      on: { start: [{ damage: { target: 'self', amount: 10 } }] },
    },
    skills: { default: { kind: 'instant', duration: 2 }, other: { kind: 'ammo', ammo: 3 } },
    talents: [{ when: 'deploy', do: [{ damage: { amount: 5 } }] }],
    trait: { mods: { defPct: 0.1 }, onHitStatus: { key: 'cold' } },
  };
  const kit = K.compileDsl(spec, { bb: { atk: 0.2, dur: 4, stun: 0 }, chess: null, pluginId: 'p1_test' });
  const sk = kit.skill;
  add('dsl.compile', {
    skill: {
      kind: sk.kind, id: sk.id ?? null, duration: sk.duration ?? null, ammo: sk.ammo ?? null,
      mods: sk.mods ?? null, flags: sk.flags ?? null,
      targeting: sk.targeting ? { maxTargets: sk.targeting.maxTargets ?? null, rangeExtend: sk.targeting.rangeExtend ?? null } : null,
      attack: sk.attack ? { atkScale: sk.attack.atkScale ?? null, onHitStatus: sk.attack.onHitStatus ?? null } : null,
      hasStart: typeof sk.onStart === 'function',
    },
    skills: Object.keys(kit.skills ?? {}).sort(),
    skillCount: Object.keys(kit.skills ?? {}).length,
    talents: (kit.talents ?? []).length,
    trait: kit.trait ?? null,
  }, {});
}

// ---- 天赋动作（含预算） ----
{
  const runTalent = (budget) => {
    const b = mkBattle();
    const u = place(b, 10, 4);
    const e = b.spawnEnemy(enemyKey, { pos: [10, 5] });
    const env = { bb: {}, chess: null, def: null, pluginId: 'p1_test', budget, spec: {} };
    V.installTrigger({
      when: 'deploy',
      do: [
        { damage: { target: { enemiesInRadius: 3 }, amount: 100, type: 'true' } },
        { damage: { target: { enemiesInRadius: 3 }, amount: 100, type: 'true' } },
      ],
    }, b, u, env);
    const hp0 = e.hp;
    b.emit('deploy', { unit: u, initial: false });
    return { hp0, hp: e.hp };
  };
  add('dsl.run', { normal: runTalent(8000), budget1: runTalent(1) }, {});
}

// ---- kitOf 的 DSL 通道 ----
{
  const INDEX = await import('../reference/app/server/sim/content/index.js');
  const def = S.normalizeChess(structuredClone(chessRec));
  def.raw = def.raw || {};
  def.raw.pluginId = 'p1_test';
  def.raw.dsl = {
    dsl: 1, pluginId: 'p1_test',
    skill: { kind: 'duration', duration: { bb: 'dur', default: 3 } },
    talents: [{ when: 'deploy', do: [{ damage: { amount: 5 } }] }],
  };
  const build = INDEX.kitOf(def);
  const kit = build({ atk: 0.2, dur: 4 }, chessRec, def);
  add('dsl.kitOf', {
    hasBuilder: typeof build === 'function',
    kind: kit.skill?.kind ?? null,
    duration: kit.skill?.duration ?? null,
    talents: (kit.talents ?? []).length,
  }, {});
}

// ---- JSON SkillSpec 通道 ----
{
  const INDEX = await import('../reference/app/server/sim/content/index.js');
  const spec = { kind: 'duration', duration: 2, spCost: 10, mods: { atkPct: 0.1 }, targeting: { maxTargets: 2 }, attack: { dmgType: 'arts', atkScale: 1.2 } };
  const chess2 = structuredClone(chessRec);
  chess2.talentMods = { atkPct: 0.1 };
  const makeDef = (rawSpec) => {
    const def = S.normalizeChess(structuredClone(chessRec));
    def.raw = def.raw || {};
    def.raw.skillSpec = rawSpec;
    return def;
  };
  const build = INDEX.kitOf(makeDef(spec));
  const kit = build({}, chess2, makeDef(spec));
  const sk = kit.skills?.[Object.keys(kit.skills)[0]];
  let badCode = null;
  try { INDEX.kitOf(makeDef({ kind: 'nope' }))({}, chess2, makeDef({ kind: 'nope' })); }
  catch (e) { badCode = e.code ?? 'no-code'; }
  add('dsl.skillSpec', {
    hasBuilder: typeof build === 'function',
    skillKeys: Object.keys(kit.skills ?? {}),
    kind: sk?.kind ?? null, duration: sk?.duration ?? null,
    maxTargets: sk?.targeting?.maxTargets ?? null,
    dmgType: sk?.attack?.dmgType ?? null, atkScale: sk?.attack?.atkScale ?? null,
    talents: (kit.talents ?? []).length,
    badCode,
  }, {});
}

// ---- DSL 内容故障：不回落通用 kit ----
{
  const INDEX = await import('../reference/app/server/sim/content/index.js');
  const b = mkBattle();
  const def = S.normalizeChess(structuredClone(chessRec));
  def.raw = def.raw || {};
  def.raw.dsl = { dsl: 2, pluginId: 'p1_test' };
  const u = b._makeAlly(b.players[0], def, 'op', 10, 4, { dir: 'RIGHT' });
  let threw = false;
  try { INDEX.setupUnitKit(b, u); } catch { threw = true; }
  add('dsl.contentFault', {
    threw,
    fault: b.contentFault ? { layer: b.contentFault.layer, code: b.contentFault.code } : null,
  }, {});
}


mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
