// content/kits/ops/chess_char_1_*.js 的对拍基线：tier-1 的 19 个注册键（含 1_15 的精锐记录）× 普通 / 精英两份棋子记录，
// 把 kit 的结构投影成可逐位比较的 JSON（spec 的纯数据字段 + 回调存在性 + trait 的纯数据值）。
// 用法：node tools/dump-kits.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';
import * as K from '../reference/app/server/sim/content/kits/index.js';
import * as SI from '../reference/app/shared/standIn.js';
import * as D from '../reference/app/shared/diy.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/kits.dump.json');
const dir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dir, f), 'utf8'));
const chess = read('chess.json');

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

// tier-1 的注册键（1_15 与 tier-6 组一起登记，但它属于这一批文件）
const KEYS = [
  'chess_char_1_01_a', 'chess_char_1_02_a', 'chess_char_1_03_a', 'chess_char_1_04_a', 'chess_char_1_05_a',
  'chess_char_1_06_a', 'chess_char_1_07_a', 'chess_char_1_08_a', 'chess_char_1_09_a', 'chess_char_1_10_a',
  'chess_char_1_11_a', 'chess_char_1_12_a', 'chess_char_1_13_a', 'chess_char_1_14_a', 'chess_char_1_16_a',
  'chess_char_1_17_a', 'chess_char_1_18_a', 'chess_char_1_19_a', 'chess_char_1_20_a',
  'chess_char_2_01_a', 'chess_char_2_02_a', 'chess_char_2_03_a', 'chess_char_2_04_a', 'chess_char_2_05_a',
  'chess_char_2_06_a', 'chess_char_2_07_a', 'chess_char_2_08_a', 'chess_char_2_09_a', 'chess_char_2_10_a',
  'chess_char_2_11_a', 'chess_char_2_12_a', 'chess_char_2_13_a', 'chess_char_2_14_a', 'chess_char_2_15_a',
  'chess_char_2_16_a', 'chess_char_2_17_a', 'chess_char_2_18_a', 'chess_char_2_19_a',
  'chess_char_3_01_a', 'chess_char_3_02_a', 'chess_char_3_03_a', 'chess_char_3_04_a', 'chess_char_3_05_a',
  'chess_char_3_06_a', 'chess_char_3_07_a', 'chess_char_3_08_a', 'chess_char_3_09_a', 'chess_char_3_10_a',
  'chess_char_3_11_a', 'chess_char_3_12_a', 'chess_char_3_13_a', 'chess_char_3_14_a', 'chess_char_3_15_a',
  'chess_char_3_16_a', 'chess_char_3_17_a', 'chess_char_3_18_a', 'chess_char_3_19_a', 'chess_char_3_20_a',
  'chess_char_3_21_a',
  'chess_char_4_01_a', 'chess_char_4_02_a', 'chess_char_4_03_a', 'chess_char_4_04_a', 'chess_char_4_05_a',
  'chess_char_4_06_a', 'chess_char_4_07_a', 'chess_char_4_08_a', 'chess_char_4_09_a', 'chess_char_4_10_a',
  'chess_char_4_11_a', 'chess_char_4_12_a', 'chess_char_4_13_a', 'chess_char_4_14_a', 'chess_char_4_15_a',
  'chess_char_4_16_a', 'chess_char_4_17_a', 'chess_char_4_18_a', 'chess_char_4_19_a', 'chess_char_4_20_a',
  'chess_char_4_21_a', 'chess_char_4_22_a', 'chess_char_4_23_a', 'chess_char_4_24_a', 'chess_char_4_25_a',
  'chess_char_4_26_a',
  'chess_char_5_01_a', 'chess_char_5_02_a', 'chess_char_5_03_a', 'chess_char_5_04_a',
  'chess_char_5_05_a', 'chess_char_5_06_a', 'chess_char_5_07_a', 'chess_char_5_08_a',
  'chess_char_5_09_a', 'chess_char_5_10_a', 'chess_char_5_11_a', 'chess_char_5_12_a',
  'chess_char_5_13_a', 'chess_char_5_14_a', 'chess_char_5_15_a', 'chess_char_5_16_a',
  'chess_char_5_17_a', 'chess_char_5_18_a', 'chess_char_5_19_a', 'chess_char_5_20_a',
  'chess_char_5_21_a', 'chess_char_5_22_a', 'chess_char_5_23_a',
  'chess_char_1_15_a', 'chess_char_6_01_a', 'chess_char_6_02_a', 'chess_char_6_03_a',
  'chess_char_6_04_a', 'chess_char_6_05_a', 'chess_char_6_06_a', 'chess_char_6_07_a',
  'chess_char_6_08_a', 'chess_char_6_09_a', 'chess_char_6_10_a', 'chess_char_6_11_a',
  'chess_char_6_12_a', 'chess_char_6_13_a', 'chess_char_6_14_a', 'chess_char_6_15_a',
  'chess_char_6_16_a', 'chess_char_6_17_a', 'chess_char_6_18_a', 'chess_char_6_19_a',
  'chess_char_6_20_a',
];

const checks = [];
for (const key of KEYS) {
  const build = K.KITS[key];
  if (typeof build !== 'function') { checks.push({ name: key, missing: true }); continue; }
  for (const suffix of ['_a', '_b']) {
    const raw = chess[key.replace(/_a$/, suffix)];
    if (!raw) continue;
    const def = S.normalizeChess(raw);
    const bb = def?.skill?.bb ?? {};
    const snap = kitSnap(build(bb, def?.raw ?? raw, def));
    checks.push({ name: key + suffix, out: canon(snap), key, record: key.replace(/_a$/, suffix) });
  }
}

// 补位 stand-in kits（standin-*.js，注册键 = stand-in 的 charId）：def 由 shared/standIn.standInRecord 组成
const backups = read('backups.json');
const byChar = {};
for (const id of Object.keys(chess)) {
  const b = chess[id].backup;
  if (!b || !b.charId) continue;
  (byChar[b.charId] ??= []).push(id);
}
for (const ch of Object.keys(K.STANDIN_KITS)) {
  const build = K.STANDIN_KITS[ch];
  if (typeof build !== 'function') { checks.push({ name: ch, missing: true }); continue; }
  for (const id of byChar[ch] ?? []) {
    const rec = SI.standInRecord(chess[id], backups);
    const def = S.normalizeChess(rec);
    if (!def) continue;
    const bb = def?.skill?.bb ?? {};
    const snap = kitSnap(build(bb, def?.raw ?? rec, def));
    checks.push({ name: ch + ':' + id, out: canon(snap), key: ch, record: id, kind: 'standin' });
  }
}

// 自选 operator kits（op-*.js，注册键 = 干员的 charId）：def 由 shared/diy.diyRecord 组成（槽位 + 该干员的选择）
const diyData = { chess, backups };
const diySlots = D.diySlotIds(diyData);
const statusKeyOf = (st) => `${st?.phase ?? 0}/${st?.level ?? 1}/${st?.skillLevel ?? 1}/${st?.equipLevel ?? 0}`;
for (const ch of Object.keys(K.OPERATOR_KITS)) {
  const build = K.OPERATOR_KITS[ch];
  if (typeof build !== 'function') { checks.push({ name: ch, missing: true }); continue; }
  for (const elite of [false, true]) {
    for (const id of diySlots) {
      const slot = D.diySlot(id, diyData);
      if (!slot) continue;
      const rec0 = elite || slot.elite ? slot.golden : slot.normal;
      const form = backups.units?.[ch]?.forms?.[statusKeyOf(rec0?.status)];
      if (!form || !form.skills?.length) continue;
      const pick = { charId: ch, skillIndex: form.skills[0].index };
      const rec = D.diyRecord(id, pick, { data: diyData, elite });
      if (!rec) continue;
      const def = S.normalizeChess({ ...rec, chessId: id });
      if (!def || def.charId !== ch) continue;
      const bb = def?.skill?.bb ?? {};
      const snap = kitSnap(build(bb, def?.raw ?? rec, def));
      checks.push({
        name: ch + ':' + id + (elite ? ':e' : ''), out: canon(snap), key: ch, record: id, elite,
        pick, kind: 'op',
      });
      break;
    }
  }
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
