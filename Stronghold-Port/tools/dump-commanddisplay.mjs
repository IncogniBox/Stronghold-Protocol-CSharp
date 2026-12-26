// tools/dump-commanddisplay.mjs
//
// shared/commandDisplay.js 的对拍：规程指令行、被替换的盟约效果行、保留的起始被动行，
// 以及准备计数（progress）挂到哪一行。effectOf 以 effects 表注入。
// 用法：node tools/dump-commanddisplay.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/commanddisplay.dump.json');

const C = await import('../reference/app/shared/commandDisplay.js');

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
  const keys = Object.keys(v).filter((k) => v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const EFFECTS = {
  e_cmd: { name: '指令甲', desc: '指令说明', descRaw: '指令原始' },
  e_cmd2: { name: '指令乙', desc: '第二条说明' },
  e_cmd3: { descRaw: '第三条原始' },
  e_bondA: { name: '效果A', desc: '盟约A说明', effectType: 'BOND' },
  e_bondB: { name: '效果B', descRaw: '盟约B原始', effectType: 'BOND' },
  e_notbond: { name: '非盟约', effectType: 'OTHER' },
  e_ret: { name: '保留被动', descRaw: '保留原始' },
};
const EFFECT_IDS = Object.keys(EFFECTS);
const effectOf = (id) => (Object.prototype.hasOwnProperty.call(EFFECTS, id) ? EFFECTS[id] : null);

const BONDS = {
  b1: { bondId: 'sargon', effectId: 'base1', name: '盟约一' },
  b2: { effectId: 'base2' },
  b3: { bondId: 'kjerag', effectId: 'base1', name: '' },
  b4: { bondId: 'laterano', effectId: 'base4', name: '盟约四' },
};

const bandA = {
  bandId: 'bandA', effectId: 'e_ret', effectName: '起始策略', name: '起始A', iconId: 'ia',
  skills: [
    { effectId: 'e_cmd', type: 'ACTIVE', descRaw: '主动描述', desc: '主动短描述',
      buffs: [{ key: 'refresh_shop_count_gain_coin_bond_char_chess' }] },
    { effectId: 'e_cmd2', type: 'NONE', desc: '第二条', buffs: [] },
    { effectId: 'e_cmd3', type: '', buffs: [{ key: 'other' }] },
  ],
  buffs: [{ key: 'gain_band_skill_from_pool_in_prep' }],
};
const bandB = {
  bandId: 'bandB', iconId: 'ib', name: '起始B',
  skills: [{ effectId: 'e_other', type: 'PASSIVE', descRaw: '别的' }],
  buffs: [],
};
const BANDS = { bandA, bandB };

const progress = { progress: { current: 2, total: 5 }, roundProgress: { current: 1, total: 3 } };
const bondStates = { sargon: { layers: 3.7 }, b2: { layers: -1 }, kjerag: { layers: '2' } };

const base = {
  bands: BANDS, originalBandId: 'bandA', commandEffectId: 'e_cmd', effectOf,
  progress, commandType: 'ACTIVE', bonds: BONDS, bondStates,
  effectOverrides: { base1: 'e_bondA', base2: 'e_bondB', base3: 'e_notbond', base4: '', base5: 5 },
};

const CASES = [
  { name: 'basic', opts: { ...base } },
  { name: 'noProgressBuff', opts: { ...base, commandEffectId: 'e_cmd2' } },
  { name: 'commandTypeEmpty', opts: { ...base, commandEffectId: 'e_cmd3', commandType: '' } },
  { name: 'bandsArray', opts: { ...base, bands: [bandB, bandA] } },
  { name: 'retainedSame', opts: { ...base, bands: { bandA: { ...bandA, effectId: 'e_cmd' }, bandB } } },
  { name: 'retainedMissing', opts: { ...base, bands: { bandA: { ...bandA, effectId: 'e_none' }, bandB } } },
  { name: 'noCommand', opts: { ...base, commandEffectId: 'e_xxx' } },
  { name: 'noSkills', opts: { ...base, bands: { bandA: { ...bandA, skills: [] } } } },
  { name: 'nullIds', opts: { ...base, originalBandId: null } },
  { name: 'noBonds', opts: { ...base, bonds: null } },
  { name: 'noOverrides', opts: { ...base, effectOverrides: null } },
  { name: 'progressNull', opts: { ...base, progress: null } },
  { name: 'bandsPrimitive', opts: { ...base, bands: 5 } },
];

const results = CASES.map((c) => ({ name: c.name, opts: { ...c.opts, effectOf: undefined }, out: C.commandDisplayEffects(c.opts) }));

const textCases = ['{@tag}A{@unlock}B', 'plain', '', null, 5, '{@tag}'];
const texts = textCases.map((v) => ({ desc: v, out: C.commandDisplayText(v) }));

const out = { cases: results.map((r) => ({ name: r.name, out: r.out })), texts };
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [{
    name: 'commanddisplay',
    spec: { effects: EFFECTS, cases: results.map((r) => ({ name: r.name, opts: r.opts })), texts: textCases },
    out: canon(out),
  }],
}, null, 1));
console.log('wrote', OUT, 'cases', results.length);
