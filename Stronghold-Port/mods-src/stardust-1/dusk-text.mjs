// mods-src/stardust-1/dusk-text.mjs
// 重返星尘 · 夕：把天赋（含模组更新的点睛）与特性、技能里的专有术词按其他角色的写法统一：
//   · 天赋改成官方行文（「；」分句、（）括注、不再用自造的技术性括注），普攻/数值不加颜色（官方天赋只给潜能值上色）；
//   · 「眩晕」是错词，官方用「晕眩」并用 <$ba.stun> 包起来（技能描述里改）；
//   · 特性按其他角色用 <@ba.kw> 标关键词（法术伤害 / 召唤物 / 115%）；
// 只改文案，不动任何 bb / 数值 / 机制。同步写回 operators/dusk.json（下次 apply 不会回退旧文案）。
// 用法：node mods-src/stardust-1/dusk-text.mjs [--dry]
import { readFileSync, writeFileSync } from 'node:fs';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const DOC = join(here, 'operators', 'dusk.json');
const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const DRY = process.argv.includes('--dry');

const T0 = '攻击范围内敌人被击倒时生成一只小自在，最多同时存在2只；若无法再次召唤，重置生命值比例最低的一只小自在并回满生命；开启技能时重置并重新召唤场上的小自在，若场上没有小自在，则在攻击范围内生成一只小自在（优先选择有敌人的地块附近）';
const t1 = (scale, res) => `小自在被击倒或重置时，对自身攻击范围内所有敌人造成相当于夕攻击力${scale}%的法术伤害，并使受到伤害的目标移动速度-40%（可叠加3层）；夕技能持续期间，小自在的攻击范围扩大，攻击范围内受到来自夕或其小自在伤害的敌人法术抗性-${res}（可叠加3层）`;
const TRAIT = {
  desc: '攻击造成法术伤害，可以通过击倒敌人生成召唤物，可攻击到自身召唤物阻挡的敌人且攻击力提升至115%',
  descRaw: '攻击造成<@ba.kw>法术伤害</>，可以通过击倒敌人生成<@ba.kw>召唤物</>，可攻击到自身<@ba.kw>召唤物</>阻挡的敌人且攻击力提升至<@ba.kw>115%</>',
};
const TRAIT_BASE = {
  desc: '攻击造成法术伤害，可以通过击倒敌人生成小自在，可攻击到自身小自在阻挡的敌人',
  descRaw: '攻击造成<@ba.kw>法术伤害</>，可以通过击倒敌人生成<@ba.kw>小自在</>，可攻击到自身<@ba.kw>小自在</>阻挡的敌人',
};

const chess = read(CHESS);
const doc = read(DOC);
let changes = 0;

for (const [cid, normal] of [['chess_char_6_17_a', true], ['chess_char_6_17_b', false]]) {
  const rec = chess[cid];
  if (!rec) throw new Error(`missing ${cid}`);
  rec.trait = { ...rec.trait, ...TRAIT };
  if (rec.traitBase) rec.traitBase = { ...rec.traitBase, ...TRAIT_BASE };
  for (const mod of rec.modules ?? []) {
    if (mod.uniEquipId !== 'uniequip_002_dusk') continue;   // 只动默认模组「无题长卷」
    if (mod.traitOverride) mod.traitOverride = { ...mod.traitOverride, ...TRAIT };
    mod.talentChanges = (mod.talentChanges ?? []).map((tc) =>
      tc.talentIndex === 1 ? { ...tc, desc: t1(124, 8), descRaw: t1(124, 8) } : tc);
  }
  const scale = normal ? 110 : 124;
  const res = normal ? 6 : 8;
  const talent1 = { desc: t1(scale, res), descRaw: t1(scale, res) };
  rec.talents = (rec.talents ?? []).map((t, i) =>
    i === 0 ? { ...t, desc: T0, descRaw: T0 } : i === 1 ? { ...t, ...talent1 } : t);
  if (rec.talentsBase) {
    rec.talentsBase = rec.talentsBase.map((t, i) =>
      i === 0 ? { ...t, desc: T0, descRaw: T0 } : i === 1 ? { ...t, ...talent1 } : t);
  }
  for (const s of rec.skills ?? []) {
    if (typeof s.desc === 'string' && s.desc.includes('眩晕')) s.desc = s.desc.replaceAll('眩晕', '晕眩');
    if (typeof s.descRaw === 'string' && s.descRaw.includes('眩晕')) {
      s.descRaw = s.descRaw.replaceAll('眩晕', '<$ba.stun>晕眩</>');
    }
  }
  if (rec.skill) {
    if (typeof rec.skill.desc === 'string' && rec.skill.desc.includes('眩晕')) {
      rec.skill.desc = rec.skill.desc.replaceAll('眩晕', '晕眩');
    }
    if (typeof rec.skill.descRaw === 'string' && rec.skill.descRaw.includes('眩晕')) {
      rec.skill.descRaw = rec.skill.descRaw.replaceAll('眩晕', '<$ba.stun>晕眩</>');
    }
  }
  changes++;
  console.log(`  ${cid}（${rec.name}）：天赋 ${normal ? '110%/-6' : '124%/-8'}，特性关键词上色，技能「晕眩」标词`);
}

// ---- 同步 operators/dusk.json（文案来源，避免下次 apply-operator-skills 回退）----
doc.trait = { ...doc.trait, ...TRAIT_BASE };
doc.talents = (doc.talents ?? []).map((t, i) => i === 0
  ? { ...t, desc: T0, descRaw: T0 }
  : i === 1 ? { ...t, desc: t1(110, 6), descRaw: t1(110, 6) } : t);
if (doc.defaultModule) {
  doc.defaultModule.trait = { ...doc.defaultModule.trait, ...TRAIT };
  if (doc.defaultModule.golden?.talent) {
    doc.defaultModule.golden.talent = {
      ...doc.defaultModule.golden.talent,
      desc: t1(124, 8), descRaw: t1(124, 8),
    };
  }
}
for (const [key, cid] of [['normal', 'chess_char_6_17_a'], ['golden', 'chess_char_6_17_b']]) {
  const rec = chess[cid];
  for (const [sid, entry] of Object.entries(doc[key] ?? {})) {
    const skill = (rec.skills ?? []).find((s) => s.skillId === sid);
    if (!skill) continue;
    entry.desc = skill.desc;
    entry.descRaw = skill.descRaw;
  }
}

if (!DRY) {
  writeFileSync(CHESS, JSON.stringify(chess));
  writeFileSync(DOC, JSON.stringify(doc, null, 2) + '\n');
  console.log(`写入 chess.json 与 operators/dusk.json（${changes} 条记录）`);
} else {
  console.log('(dry run，未写入)');
}
