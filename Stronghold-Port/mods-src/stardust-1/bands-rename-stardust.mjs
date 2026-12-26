// mods-src/stardust-1/bands-rename-stardust.mjs
// 重返星尘：策略改动（2026-12-24）
//   band_stardust_kaituo  开拓大地 → 予愿安洁莉娜（显示名）
//   band_stardust_hundun  混沌本质 → 谬因（显示名）
//   band_stardust_wuyou   无忧梦呓 → 丰川祥子，每回合只能使用 1 次
//   band_stardust_mogu    蕈菇幻境 → 刻俄柏，类型改为泛用型策略（GENERAL），每回合只能使用 1 次
//   band_stardust_meimeng 美梦成真 → 莫菲丝，类型改为泛用型策略（GENERAL），每回合只能使用 1 次
// 用法：node mods-src/stardust-1/bands-rename-stardust.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const BANDS = join(VDIR, 'bands.json');
const EFFECTS = join(VDIR, 'effects.json');

for (const [src, name] of [[BANDS, 'bands'], [EFFECTS, 'effects']]) {
  copyFileSync(src, join(process.env.TEMP, `before-bands-rename-${name}.json`));
}

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const bands = read(BANDS);
const effects = read(EFFECTS);

const renameText = (t, oldName, newName) => (typeof t === 'string' ? t.split(oldName).join(newName) : t);
const oncePerRound = (band) => {
  for (const s of band.skills || []) {
    s.availType = 'ROUND_RESET';
    s.availCount = 1;
  }
};
const appendOnce = (t, suffix = '（每回合限1次）') =>
  typeof t === 'string' && !t.includes(suffix) ? t + suffix : t;

const SPECS = [
  {
    bandId: 'band_stardust_kaituo', effectId: 'aceffect_stardust_kaituo',
    oldName: '开拓大地', newName: '予愿安洁莉娜',
  },
  {
    bandId: 'band_stardust_hundun', effectId: 'aceffect_stardust_hundun',
    oldName: '混沌本质', newName: '谬因',
  },
  {
    bandId: 'band_stardust_wuyou', effectId: 'aceffect_stardust_wuyou',
    oldName: '无忧梦呓', newName: '丰川祥子',
    once: true, general: false,
    descNote: '冷却回合数等同于获得干员阶级',
    descReplacement: '每回合限1次',
  },
  {
    bandId: 'band_stardust_mogu', effectId: 'aceffect_stardust_mogu',
    oldName: '蕈菇幻境', newName: '刻俄柏',
    once: true, general: true,
  },
  {
    bandId: 'band_stardust_meimeng', effectId: 'aceffect_stardust_meimeng',
    oldName: '美梦成真', newName: '莫菲丝',
    once: true, general: true,
  },
];

for (const spec of SPECS) {
  const band = bands[spec.bandId];
  if (!band) throw new Error(`缺少 ${spec.bandId}`);
  band.name = spec.newName;
  band.effectName = spec.newName;
  band.desc = renameText(band.desc, spec.oldName, spec.newName);
  band.descRaw = renameText(band.descRaw, spec.oldName, spec.newName);
  if (spec.descNote && spec.descReplacement) {
    band.desc = band.desc.replace(spec.descNote, spec.descReplacement);
    band.descRaw = band.descRaw.replace(spec.descNote, spec.descReplacement);
  }
  if (spec.general) band.bandType = 'GENERAL';
  if (spec.once) oncePerRound(band);
  if (spec.once) {
    if (!spec.descNote) {
      band.desc = appendOnce(band.desc);
      band.descRaw = appendOnce(band.descRaw);
    }
    for (const s of band.skills || []) {
      s.desc = appendOnce(renameText(s.desc, spec.oldName, spec.newName));
      s.descRaw = appendOnce(renameText(s.descRaw, spec.oldName, spec.newName));
    }
  } else {
    for (const s of band.skills || []) {
      s.desc = renameText(s.desc, spec.oldName, spec.newName);
      s.descRaw = renameText(s.descRaw, spec.oldName, spec.newName);
    }
  }
  console.log(`~ ${spec.bandId}: ${spec.oldName} → ${spec.newName}${spec.general ? ' [GENERAL]' : ''}${spec.once ? ' [ROUND_RESET×1]' : ''}`);

  const eff = effects[spec.effectId];
  if (eff) {
    eff.name = spec.newName;
    eff.desc = renameText(eff.desc, spec.oldName, spec.newName);
    eff.descRaw = renameText(eff.descRaw, spec.oldName, spec.newName);
    if (spec.descNote && spec.descReplacement) {
      eff.desc = eff.desc.replace(spec.descNote, spec.descReplacement);
      eff.descRaw = eff.descRaw.replace(spec.descNote, spec.descReplacement);
    }
    if (spec.once) {
      eff.desc = appendOnce(eff.desc);
      eff.descRaw = appendOnce(eff.descRaw);
    }
  } else {
    console.log(`  (effects 缺少 ${spec.effectId})`);
  }
}

write(BANDS, bands);
write(EFFECTS, effects);
console.log('done');
