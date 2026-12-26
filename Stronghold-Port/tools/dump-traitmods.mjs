// server/sim/content/traitMods.js 的对拍基线。
// 用法：node tools/dump-traitmods.mjs
import { resolve, dirname } from 'node:path';
import { writeFileSync, mkdirSync } from 'node:fs';
import { COLS, ROWS } from '../reference/app/server/sim/constants.js';
import { Unit } from '../reference/app/server/sim/units.js';
import { BattleStatus } from '../reference/app/server/sim/battle/status.js';
import { BattleQueries } from '../reference/app/server/sim/battle/queries.js';
import {
  TRAIT_ASPD_BUFF, plainText, conditionClause, traitAttackSpeedRule, installTraitAttackSpeed,
} from '../reference/app/server/sim/content/traitMods.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/traitmods.dump.json');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'function') return '"fn"';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const mergeDesc = (...protos) => {
  const d = {};
  for (const p of protos) Object.assign(d, Object.getOwnPropertyDescriptors(p));
  delete d.constructor;
  return d;
};

const mkB = () => {
  const b = Object.create(BattleQueries.prototype, mergeDesc(BattleStatus.prototype));
  Object.assign(b, {
    enemies: [], allies: [], units: [], time: 0, _packScope: null, _hooks: {},
    _eb: Array.from({ length: ROWS * COLS }, () => []), _et: Array.from({ length: ROWS * COLS }, () => []),
    _ebUsed: [], _etUsed: [],
    _ev() {}, _safe(fn) { try { return fn(); } catch { return null; } },
    fx() {}, log() {},
    on(name, fn, opts) { (this._hooks[name] ||= []).push({ fn, owner: opts && opts.owner }); },
    emit(name, ctx) { for (const h of (this._hooks[name] || []).slice()) h.fn(ctx); },
  });
  return b;
};

const mkUnit = (b, spec = {}) => {
  const u = new Unit({
    id: ++b._idSeq, side: spec.side ?? 'enemy', kind: spec.kind ?? (spec.side === 'ally' ? 'op' : 'enemy'),
    def: spec.def ?? { immune: new Set(), stats: {} }, defId: 'd' + b._idSeq, name: 'u',
    x: spec.x ?? 5, y: spec.y ?? 5, tileR: Math.round(spec.y ?? 5), tileC: Math.round(spec.x ?? 5),
    dir: 'RIGHT',
    base: {
      maxHp: 100, atk: 10, def: 0, res: 0, aspd: 100, bat: 1, blockCnt: 1, moveSpeed: 1,
      spRecovery: 1, tauntLevel: 0, massLevel: 0, hpRecoveryPerSec: 0, cost: 0, respawnTime: 0,
    },
    motion: 'WALK',
  });
  u.alive = true;
  u.deployed = true;
  u.profile = { dmgType: 'phys' };
  if (spec.rangeKeys) u.rangeKeys = spec.rangeKeys;
  (spec.side === 'ally' ? b.allies : b.enemies).push(u);
  b.units.push(u);
  return u;
};

// ---- 纯函数 / 规则 ----
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

const texts = [
  '<@ba.vup>+12</>攻击范围内存在2名及以上敌人时攻击速度+12',
  '攻击速度+18，攻击力+3%',
  '未阻挡敌人时攻击速度+8',
  '不阻挡敌人时，攻击速度+10',
  '能够阻挡一个敌人，生命值高于50%时攻击速度+10',
  '范围内存在地面敌人时攻击速度+8',
  '攻击范围内存在受到元素损伤的友方单位时攻击速度+8',
  '拥有已储存的攻击能量时，攻击速度+30',
  '在集成战略中，攻击范围内存在3名及以上敌人时攻击速度+50',
  '被击倒时不撤退，攻击速度+30（单次部署只触发1次）',
  '攻击范围内有4名敌人时攻击速度+7',
  '攻击范围内存在敌人时攻击速度+5',
  '攻击范围内存在2名及以上敌人时攻击速度+12 <$ba.dt.element>元素损伤</>',
  '攻击力+10%',
  '',
  null,
];

add('plainText', texts.map((t) => plainText(t)), { texts });
add('conditionClause', texts.map((t) => conditionClause(t)), { texts });

const mkDef = (traitText, bbA, opts = {}) => {
  const raw = { trait: {} };
  if (traitText != null) raw.trait.desc = traitText;
  if (bbA != null) raw.trait.bb = { attack_speed: bbA };
  if (opts.moduleDesc != null) raw.trait.moduleDesc = opts.moduleDesc;
  if (opts.talents != null) raw.talents = opts.talents;
  return { raw };
};
const ruleOut = (def) => {
  const r = traitAttackSpeedRule(def);
  if (!r) return null;
  return { value: r.value, clause: r.clause, source: r.source, reason: r.reason, hasCondition: !!r.condition };
};

const defs = [
  mkDef('攻击范围内存在2名及以上敌人时攻击速度+12', 12),
  mkDef('攻击范围内存在3名及以上敌人时攻击速度+9', 9),
  mkDef('攻击范围内存在敌人时攻击速度+5', 5),
  mkDef('攻击速度+18，攻击力+3%', 18),
  mkDef('未阻挡敌人时攻击速度+8', 8),
  mkDef('拥有已储存的攻击能量时，攻击速度+30', 30),
  mkDef('在集成战略中，攻击范围内存在3名及以上敌人时攻击速度+50', 50),
  mkDef('攻击力+10%', 12),
  mkDef('攻击范围内存在2名及以上敌人时攻击速度+12', null),
  mkDef('攻击范围内存在2名及以上敌人时攻击速度+12', 0),
  // 隐藏模组天赋（index −1）携带数值
  mkDef('攻击范围内存在2名及以上敌人时攻击速度+12', null, {
    talents: [{ index: -1, bb: { attack_speed: 12 } }],
  }),
  // 具名天赋（index 0）不算
  mkDef('攻击范围内存在2名及以上敌人时攻击速度+12', null, {
    talents: [{ index: 0, bb: { attack_speed: 12 } }],
  }),
  // 模组句优先于 trait.desc
  mkDef('攻击速度+8', 8, { moduleDesc: '攻击范围内存在2名及以上敌人时攻击速度+12' }),
];
add('rules', defs.map(ruleOut), { defs });

// ---- 安装 / tick ----
const TICK = { dt: 0.1 };
const buffsOf = (u) => u.buffs.map((x) => x.key);
const install = (name, def, layout) => {
  const b = mkB();
  b._idSeq = 0;
  const keys = [5 * COLS + 5, 5 * COLS + 6, 5 * COLS + 7];
  const hero = mkUnit(b, { side: 'ally', kind: layout.kind, def, x: 5, y: 5, rangeKeys: keys });
  const es = (layout.initial || []).map((x) => mkUnit(b, { x, y: 5 }));
  const rule = installTraitAttackSpeed(b, hero);
  const steps = [];
  const snap = () => steps.push({
    buffs: buffsOf(hero), installed: !!hero._traitAspdInstalled, aspd: hero.s.aspd,
    rule: rule ? { value: rule.value, clause: rule.clause, source: rule.source, reason: rule.reason, hasCondition: !!rule.condition } : null,
  });
  snap();
  b._buildEnemyIndex();
  b.emit('tick', TICK);
  snap();
  for (const e of es) e.alive = false;
  b._buildEnemyIndex();
  b.emit('tick', TICK);
  snap();
  // 再活回来 + 部署事件
  for (const e of es) e.alive = true;
  b._buildEnemyIndex();
  b.emit('deploy', { unit: hero });
  snap();
  // 死亡（deploy 但 alive=false）
  hero.alive = false;
  b._buildEnemyIndex();
  b.emit('tick', TICK);
  snap();
  add('install.' + name, {
    steps, buffKeys: buffsOf(hero), key: TRAIT_ASPD_BUFF,
    aspd: hero.s.aspd,
  }, { def, kind: layout.kind ?? 'op', initial: layout.initial || [], keys });
};

const crowdDef = mkDef('攻击范围内存在2名及以上敌人时攻击速度+12', 12);
install('crowd.met', crowdDef, { initial: [5, 6] });
install('crowd.unmet', crowdDef, { initial: [5] });
install('crowd.none', crowdDef, { initial: [] });
install('kitOwned', mkDef('未阻挡敌人时攻击速度+8', 8), { initial: [5, 6] });
install('unknown', mkDef('攻击范围内存在友方单位时攻击速度+10', 10), { initial: [5, 6] });
install('mode', mkDef('在集成战略中，攻击范围内存在2名及以上敌人时攻击速度+50', 50), { initial: [5, 6] });
install('notOp', mkDef('攻击范围内存在2名及以上敌人时攻击速度+12', 12), { initial: [5, 6], kind: 'enemy' });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
