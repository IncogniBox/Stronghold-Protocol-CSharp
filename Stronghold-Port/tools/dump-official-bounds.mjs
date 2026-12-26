// shared/plugins/officialBounds.js + content/dsl/bounds.js 的对拍：官方上限快照与 DSL 钳制。
// 用法：node tools/dump-official-bounds.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/official-bounds.dump.json');
const dir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dir, f), 'utf8'));
const data = {
  chess: read('chess.json'), backups: read('backups.json'), enemies: read('enemies.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), effects: read('effects.json'),
  items: read('items.json'), waves: read('waves.json'), choices: read('choices.json'),
  garrisons: read('garrisons.json'), tokens: read('tokens.json'), stages: read('stages.json'),
};

const B = await import('../reference/app/shared/plugins/officialBounds.js');
const D = await import('../reference/app/server/sim/content/dsl/bounds.js');
B.rememberOfficialBounds(data);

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
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out) => checks.push({ name, out: canon(out) });

const BB = ['atk', 'attack_speed', 'interval', 'max_hp', 'magic_resistance', 'atk_scale', 'max_target', 'ammo', 'none_key',
  // kit / 敌人能力实际用作钳制上限的黑板键（bbCap；与 fieldCap 的循环字段表不同）
  'cnt', 'times', 'sp', 'attack@times', 'attack@cnt', 'attack@s3_max_hit_num', 'rush.dlancer_t[trigger].trig_cnt'];
const FIELD = ['skill.spCost', 'skill.charges', 'skill.maxCharges', 'enemy.sp.maxSp', 'enemy.sp.initSp'];
const TEXT = ['burst', 'attack-times', 'steal', 'combo', 'chain-attack', 'total-times', 'extra-targets',
  'at-most', 'at-most-pack', 'initial-pack', 'jump-ally', 'jump-enemy', 'own-max', 'exist-n', 'none-pattern'];

add('bounds.bb', Object.fromEntries(BB.map((k) => [k, B.officialBbMax(k)])));
add('bounds.fields', Object.fromEntries(FIELD.map((k) => [k, B.officialFieldMax(k)])));
add('bounds.text', Object.fromEntries(TEXT.map((k) => [k, B.officialTextMax(k)])));
add('bounds.caps', {
  bb: Object.fromEntries(BB.map((k) => [k, B.bbCap(k)])),
  fields: Object.fromEntries(FIELD.map((k) => [k, B.fieldCap(k)])),
  positiveMin: ['interval', 'cost', 'atk', 'none_key',
    'unbalanced_bleed.interval', 'rush.dlancer_t[trigger].interval', 'attack@demetr_s3[target_timer].interval',
    'ifrit_e_002[dice_sp].interval', 'indigo_s_2[damage].interval', 'attack@nasti_s2[update_shield].interval',
    'attack@cnt'].map((k) => [k, B.officialPositiveMin(k)]),
});

const PATHS = ['mods.atkPct', 'mods.atkFlat', 'mods.foo', 'flags.stun', 'attack.atkScale', 'attack.splashRadius',
  'attack.maxTargets', 'targeting.maxTargets', 'skill.ammo', 'skill.spCost', 'skill.initSp', 'skill.charges',
  'duration', 'skill.duration', 'mods.atkPct.extra'];
add('bounds.paths', PATHS.map((p) => [p, D.dslBoundForPath(p)]));
add('bounds.clamp', [
  ['mods.atkPct', 1000], ['mods.atkPct', -1000], ['mods.atkPct', 30], ['skill.spCost', 99999],
  ['duration', 1e9], ['mods.foo', 1e9], ['attack.maxTargets', 500], ['skill.charges', 3],
].map(([p, v]) => [p, v, D.clampDsl(p, v)]));
add('bounds.literal', [['mods.atkPct', 1000], ['mods.atkPct', 30], ['duration', 1e9]].map(([p, v]) => [p, v, D.dslLiteralProblem(p, v)]));

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
