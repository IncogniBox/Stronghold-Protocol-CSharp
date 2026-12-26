// mods-src/stardust-1/ave-mujica-desc.mjs
// 颂乐人偶盟约描述格式调整（同时覆盖详情 desc/descRaw 与盟约报告 effectDesc/effectDescRaw）：
//   <在场2名不同【颂乐人偶】干员><休整期结束时>... → <在场2名不同的【颂乐人偶】干员>：<休整期结束时>...
//   <【祐天寺若麦】在场时>... → <【祐天寺若麦】在场时>：...
// 用法：node mods-src/stardust-1/ave-mujica-desc.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const MOD = 'D:/Stronghold-Protocol/工作区/Stronghold-Port/mods-src/stardust-1/bonds/aveMujica.json';
const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';

const fix = (s) => {
  if (typeof s !== 'string') return s;
  return s
    // 在场人数标题：不同 → 不同的，并加冒号（兼容 descRaw 里的 <@ba.vup> 标记）
    .replace(/<在场([^【]*?)名不同【颂乐人偶】干员>(?!：)/g, '<在场$1名不同的【颂乐人偶】干员>：')
    // 1 名干员标题也补冒号
    .replace(/<在场([^【]*?)名【颂乐人偶】干员>(?!：)/g, '<在场$1名【颂乐人偶】干员>：')
    // 干员名在场标题加冒号
    .replace(/<【(祐天寺若麦|八幡海铃|若叶睦|三角初华|丰川祥子)】在场时>(?!：)/g, '<【$1】在场时>：');
};

// 盟约报告（effectDesc / effectDescRaw）：旧的「N人数：」「干员名：」格式改为 <在场…>： / <【…】在场时>：
const effectDesc = `<在场1名【颂乐人偶】干员>：每回合首次出售干员时获得1次免费刷新
<在场2名不同的【颂乐人偶】干员>：休整期结束时所有已激活盟约层数+1
<在场3名不同的【颂乐人偶】干员>：进入休整期时额外获得1资金
<在场4名不同的【颂乐人偶】干员>：战斗中颂乐人偶干员攻击无视10%防御力和法术抗性
<在场5名不同的【颂乐人偶】干员>：颂乐人偶盟约的所有效果翻倍
<【祐天寺若麦】在场时>：颂乐人偶干员攻击力提升{0:0.0%}（受层数影响）
<【八幡海铃】在场时>：攻击时有{1:0.0%}（受层数影响）使目标恐惧/停顿/眩晕0.5秒
<【若叶睦】在场时>：攻击额外造成{2:0.0%}（受层数影响）凋亡损伤
<【三角初华】在场时>：颂乐人偶干员获得的Fever+{3:0.0}（受层数影响）
<【丰川祥子】在场时>：其余干员获得颂乐人偶盟约{4:0.0%}（受层数影响）的效果`;

const effectDescRaw = `<在场<@ba.vup>1</>名【颂乐人偶】干员>：每回合首次出售干员时获得<@ba.vup>1</>次免费刷新
<在场<@ba.vup>2</>名不同的【颂乐人偶】干员>：休整期结束时所有已激活盟约层数<@ba.vup>+1</>
<在场<@ba.vup>3</>名不同的【颂乐人偶】干员>：进入休整期时额外获得<@ba.vup>1</>资金
<在场<@ba.vup>4</>名不同的【颂乐人偶】干员>：战斗中颂乐人偶干员攻击无视<@ba.vup>10%</>防御力和法术抗性
<在场<@ba.vup>5</>名不同的【颂乐人偶】干员>：颂乐人偶盟约的所有效果<@ba.vup>翻倍</>
<【祐天寺若麦】在场时>：颂乐人偶干员攻击力提升<@ba.vup>{0:0.0%}</><@ba.acrem>（受层数影响）</>
<【八幡海铃】在场时>：攻击时有<@ba.vup>{1:0.0%}</><@ba.acrem>（受层数影响）</>使目标恐惧/停顿/眩晕<@autochess.dgreen>0.5</>秒
<【若叶睦】在场时>：攻击额外造成<@ba.vup>{2:0.0%}</><@ba.acrem>（受层数影响）</>凋亡损伤
<【三角初华】在场时>：颂乐人偶干员获得的Fever<@ba.vup>+{3:0.0}</><@ba.acrem>（受层数影响）</>
<【丰川祥子】在场时>：其余干员获得颂乐人偶盟约<@ba.vup>{4:0.0%}</><@ba.acrem>（受层数影响）</>的效果`;

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));

const mod = read(MOD);
mod.bond.desc = fix(mod.bond.desc);
mod.bond.descRaw = fix(mod.bond.descRaw);
mod.bond.effectDesc = effectDesc;
mod.bond.effectDescRaw = effectDescRaw;
mod.effect.desc = fix(mod.effect.desc);
mod.effect.descRaw = fix(mod.effect.descRaw);
writeFileSync(MOD, JSON.stringify(mod));

const bonds = read(join(VDIR, 'bonds.json'));
const effects = read(join(VDIR, 'effects.json'));
if (bonds.aveMujica) {
  bonds.aveMujica.desc = fix(bonds.aveMujica.desc);
  bonds.aveMujica.descRaw = fix(bonds.aveMujica.descRaw);
  bonds.aveMujica.effectDesc = effectDesc;
  bonds.aveMujica.effectDescRaw = effectDescRaw;
}
if (effects.bondeffect_avemujica) {
  effects.bondeffect_avemujica.desc = fix(effects.bondeffect_avemujica.desc);
  effects.bondeffect_avemujica.descRaw = fix(effects.bondeffect_avemujica.descRaw);
}
writeFileSync(join(VDIR, 'bonds.json'), JSON.stringify(bonds));
writeFileSync(join(VDIR, 'effects.json'), JSON.stringify(effects));
console.log(bonds.aveMujica.effectDesc);
