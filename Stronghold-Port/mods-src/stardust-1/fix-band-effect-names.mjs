// mods-src/stardust-1/fix-band-effect-names.mjs
// 重返星尘：5 张自定义策略按官方格式拆分「显示名（干员）」与「效果名」：
//   band.name       = 干员显示名（卡片大标题）
//   band.effectName = 效果名（标题下小字）
//   desc / descRaw / skills[].desc / effects.effectId.desc 的首行统一为【效果名】
// 例：官方 band_iberia = name 引星棘刺 / effectName 出航时刻 / 描述首行【出航时刻】。
// 用法：node mods-src/stardust-1/fix-band-effect-names.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const BANDS = join(VDIR, 'bands.json');
const EFFECTS = join(VDIR, 'effects.json');
const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));

const SPECS = [
  { bandId: 'band_stardust_kaituo', effectId: 'aceffect_stardust_kaituo', operator: '予愿安洁莉娜', effect: '开拓大地' },
  { bandId: 'band_stardust_wuyou', effectId: 'aceffect_stardust_wuyou', operator: '丰川祥子', effect: '无忧梦呓' },
  { bandId: 'band_stardust_hundun', effectId: 'aceffect_stardust_hundun', operator: '谬因', effect: '混沌本质' },
  { bandId: 'band_stardust_meimeng', effectId: 'aceffect_stardust_meimeng', operator: '莫菲丝', effect: '美梦成真' },
  { bandId: 'band_stardust_mogu', effectId: 'aceffect_stardust_mogu', operator: '刻俄柏', effect: '蕈菇幻境' },
];

/** 把文本首行替换为【效果名】；原本没有标题行的，补一行标题。 */
function withHeader(text, effect) {
  if (typeof text !== 'string') return text;
  const h = `【${effect}】`;
  const i = text.indexOf('\n');
  const first = i < 0 ? text : text.slice(0, i);
  const rest = i < 0 ? '' : text.slice(i);
  if (/^【[^】\r\n]+】$/.test(first.trim())) return h + (rest || (i < 0 ? '' : '\n'));
  return h + '\n' + text;
}
/** 清理旧脚本重复追加的回合限制（每回合限1次）（每回合限1次）。 */
const dedup = (t) => (typeof t === 'string' ? t.replace(/每回合限1次）（每回合限1次）/g, '每回合限1次）') : t);

const bands = read(BANDS);
const effects = read(EFFECTS);

for (const s of SPECS) {
  const b = bands[s.bandId];
  if (!b) { console.error(`! 缺少 ${s.bandId}`); continue; }
  b.name = s.operator;
  b.effectName = s.effect;
  b.desc = withHeader(dedup(b.desc), s.effect);
  b.descRaw = withHeader(dedup(b.descRaw), s.effect);
  for (const sk of b.skills || []) {
    sk.desc = withHeader(dedup(sk.desc), s.effect);
    sk.descRaw = withHeader(dedup(sk.descRaw), s.effect);
  }
  const eff = effects[s.effectId];
  if (eff) {
    eff.name = s.effect;
    eff.desc = withHeader(dedup(eff.desc), s.effect);
    eff.descRaw = withHeader(dedup(eff.descRaw), s.effect);
  } else console.log(`  (effects 缺少 ${s.effectId})`);
  console.log(`${s.bandId}: ${s.operator} / ${s.effect}`);
}

writeFileSync(BANDS, JSON.stringify(bands));
writeFileSync(EFFECTS, JSON.stringify(effects));
console.log('done');
