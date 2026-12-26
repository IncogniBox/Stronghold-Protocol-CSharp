// content/tokens.js 的对拍基线：data/tokens.json 的每一条记录 × 每个 owner 变体，把 token kit 的结构投影成可逐位比较的
// JSON（spec 的纯数据字段 + 回调存在性 + trait 的纯数据值）。
// 用法：node tools/dump-tokens.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';
import * as T from '../reference/app/server/sim/content/tokens.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/tokens.dump.json');
const dir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dir, f), 'utf8'));
const tokens = read('tokens.json');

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

const numOrNull = (v) => (typeof v === 'number' && Number.isFinite(v) ? v : null);
const boolOrNull = (v) => (typeof v === 'boolean' ? v : null);

const hitStatusSnap = (s) => (s ? { key: s.key ?? null, duration: numOrNull(s.duration) } : null);
const chainSnap = (c) => (c ? {
  count: numOrNull(c.count), radius: numOrNull(c.radius), falloff: numOrNull(c.falloff), sluggish: numOrNull(c.sluggish),
} : null);

/** SkillSpec 的可对拍投影。 */
const specSnap = (sp) => {
  if (!sp) return null;
  return {
    kind: sp.kind ?? null,
    duration: numOrNull(sp.duration),
    ammo: numOrNull(sp.ammo),
    spCost: numOrNull(sp.spCost),
    spType: sp.spType ?? null,
    activateOnDeploy: !!sp.activateOnDeploy,
    trigger: typeof sp.trigger === 'string' ? sp.trigger
      : (sp.trigger && typeof sp.trigger === 'object'
        ? { rule: sp.trigger.rule ?? null, grid: sp.trigger.grid ?? null, allies: !!sp.trigger.allies }
        : null),
    mods: sp.mods ? { ...sp.mods } : null,
    flags: sp.flags ? { ...sp.flags } : null,
    heal: boolOrNull(sp.heal),
    allyTargets: boolOrNull(sp.allyTargets),
    targeting: sp.targeting ? {
      rangeGrid: sp.targeting.rangeGrid ?? null,
      maxTargets: numOrNull(sp.targeting.maxTargets),
      priority: sp.targeting.priority ?? null,
      allInRange: boolOrNull(sp.targeting.allInRange),
      canHitFly: boolOrNull(sp.targeting.canHitFly),
    } : null,
    attack: sp.attack ? {
      atkScale: numOrNull(sp.attack.atkScale),
      healScale: numOrNull(sp.attack.healScale),
      hits: numOrNull(sp.attack.hits),
      noAttack: boolOrNull(sp.attack.noAttack),
      dmgType: sp.attack.dmgType ?? null,
      projectile: sp.attack.projectile ?? null,
      heal: sp.attack.heal && typeof sp.attack.heal === 'object' ? { mode: sp.attack.heal.mode ?? null } : null,
      onHitStatus: hitStatusSnap(sp.attack.onHitStatus),
      chain: chainSnap(sp.attack.chain),
      cb: {
        onHit: typeof sp.attack.onHit === 'function',
        onEachHit: typeof sp.attack.onEachHit === 'function',
        afterHit: typeof sp.attack.afterHit === 'function',
      },
    } : null,
    cb: {
      onStart: typeof sp.onStart === 'function',
      onEnd: typeof sp.onEnd === 'function',
      onTick: typeof sp.onTick === 'function',
      onHit: typeof sp.onHit === 'function',
      onAttack: typeof sp.onAttack === 'function',
    },
  };
};

const traitSnap = (t) => {
  if (!t) return null;
  const out = {};
  for (const k of Object.keys(t)) out[k] = typeof t[k] === 'function' ? '__fn' : t[k];
  return out;
};

const kitSnap = (kit) => ({
  keys: Object.keys(kit).sort(),
  skill: specSnap(kit.skill),
  skills: kit.skills ? Object.fromEntries(Object.entries(kit.skills).map(([id, sp]) => [id, specSnap(sp)])) : null,
  talents: (kit.talents ?? []).map((t) => ({ install: typeof (t && t.install) === 'function' })),
  trait: traitSnap(kit.trait),
  install: typeof kit.install === 'function',
});

const checks = [];
for (const id of Object.keys(tokens)) {
  const build = T.kits[id];
  if (typeof build !== 'function') { checks.push({ name: id, missing: true }); continue; }
  const raw = tokens[id];
  const vs = raw && typeof raw.variants === 'object' && raw.variants ? Object.keys(raw.variants) : [];
  const variants = vs.length ? vs : [null];
  for (const variant of variants) {
    const def = S.normalizeToken(id, raw, null, variant ? raw.variants[variant] : null);
    const bb = def?.skill?.bb ?? {};
    const snap = kitSnap(build(bb, def?.raw ?? raw, def));
    checks.push({ name: id + (variant ? ':' + variant : ''), out: canon(snap), key: id, variant });
  }
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
