// mods-src/stardust-1/apply-band-desc.mjs
// 2026-12-11：把 5 个「重返星尘」策略的描述对齐官方写法（desc 纯文本 + descRaw 彩色标记）。
//   约定（取自官方策略）：
//     动作行/被动标签 → <@autochess.dgreen>…</>；数值与关键词（含 <获得时> 这类）→ <@ba.vup>…</>；
//     缺席提示 → <@autochess.gray>…</>。
// 用法：node mods-src/stardust-1/apply-band-desc.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const BANDS = join(VDIR, 'bands.json');
const EFFECTS = join(VDIR, 'effects.json');

const bands = JSON.parse(readFileSync(BANDS, 'utf8'));
const effects = JSON.parse(readFileSync(EFFECTS, 'utf8'));
const list = Array.isArray(bands) ? bands : Object.values(bands);

const DESC = {
  band_stardust_kaituo: {
    desc: '【开拓大地】\n被动效果：首次激活【雷姆必拓】盟约时，立即获得1名阶级等同于调度中心的精锐化【雷姆必拓】干员\n在【雷姆必拓】部分干员缺席时体验可能不完整',
    descRaw: '【开拓大地】\n<@autochess.dgreen>被动效果</>：首次激活【雷姆必拓】盟约时，立即获得<@ba.vup>1</>名阶级等同于调度中心的精锐化【雷姆必拓】干员\n<@autochess.gray>在【雷姆必拓】部分干员缺席时体验可能不完整</>',
  },
  band_stardust_hundun: {
    desc: '【混沌本质】\n点击使用（消耗3）：获得1件<沙盘·α>或<沙盘·β>，每次购买【哥伦比亚】干员时指令消耗资金-1，使用后指令重置并可再次使用',
    descRaw: '【混沌本质】\n<@autochess.dgreen>点击使用（消耗3）</>：获得<@ba.vup>1</>件<沙盘·α>或<沙盘·β>，每次购买【哥伦比亚】干员时指令消耗资金<@ba.vup>-1</>，使用后指令重置并可再次使用',
  },
  band_stardust_wuyou: {
    desc: '【无忧梦呓】\n拖拽使用（消耗0）：选择一名我方干员，将其出售并获得1名【颂乐人偶】干员（等阶不高于当前调度中心；冷却回合数等同于获得干员阶级）',
    descRaw: '【无忧梦呓】\n<@autochess.dgreen>拖拽使用（消耗0）</>：选择一名我方干员，将其出售并获得<@ba.vup>1</>名【颂乐人偶】干员（等阶不高于当前调度中心；冷却回合数等同于获得干员阶级）',
  },
  band_stardust_mogu: {
    name: '蕈菇幻境',
    desc: '【蕈菇幻境】\n拖拽使用（消耗0）：选择一名我方干员，触发该干员的<售出时>类特质',
    descRaw: '【蕈菇幻境】\n<@autochess.dgreen>拖拽使用（消耗0）</>：选择一名我方干员，触发该干员的<@ba.vup><售出时></>类特质',
  },
  band_stardust_meimeng: {
    desc: '【美梦成真】\n拖拽使用（消耗1）：选择一名我方干员，下场战斗中的每次攻击都会同时对身前一格地块的敌方及我方单位造成伤害',
    descRaw: '【美梦成真】\n<@autochess.dgreen>拖拽使用（消耗1）</>：选择一名我方干员，下场战斗中的每次攻击都会同时对身前一格地块的敌方及我方单位造成伤害',
  },
};

const report = [];
for (const b of list) {
  const d = DESC[b.bandId];
  if (!d) continue;
  b.desc = d.desc;
  b.descRaw = d.descRaw;
  if (d.name) {
    b.name = d.name;
    b.effectName = d.name;
  }
  // 指令卡/弹窗读的是 effects.json 的 BAND_SKILL 记录，同步同一份文本。
  const eff = effects[b.effectId];
  if (eff) {
    eff.desc = d.desc;
    eff.descRaw = d.descRaw;
    if (d.name) eff.name = d.name;
  }
  report.push(`${b.bandId} ${b.name}`);
}

writeFileSync(BANDS, JSON.stringify(bands));
writeFileSync(EFFECTS, JSON.stringify(effects));
console.log(report.join('\n'));
