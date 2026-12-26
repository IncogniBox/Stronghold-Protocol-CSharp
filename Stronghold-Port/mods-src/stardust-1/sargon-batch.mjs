// mods-src/stardust-1/sargon-batch.mjs
// 重返星尘：萨尔贡盟约相关干员批量改动（2026-12-21）
//   艾丝黛尔：阶级1，萨尔贡/独行，击倒敌人使萨尔贡 +2/+4（每回合 4/8）
//   泡泡 → 菲莱：阶级2，萨尔贡/坚守/激发，阻挡敌人使自身已激活盟约 +5/+10（每回合 5/10）
//   至简：阶级2，萨尔贡/远见，售出时下一名购买的萨尔贡干员价格 -1（触发2次后升级，至多 -3）
//   卡涅利安：阶级3，莱塔尼亚/萨尔贡/迅捷，获得一件/两件迅捷作战粮（沿用现有特质）
//   森蚺 → 百炼嘉维尔：阶级4，萨尔贡/不屈，技能开启时击倒敌人使萨尔贡/不屈 +3/+6（每回合 15/30）
//   异客：阶级6，萨尔贡/迅捷，进入休整期时在场萨尔贡干员已激活盟约 +3/+6（同一盟约 15/30）
//   佩佩：阶级4，萨尔贡/灵巧，睡眠/眩晕触发自身及身后一格已激活盟约 +1/+2（每回合 7/14）
//   真言 → 缇缇：阶级3，萨尔贡/奥术，进入休整期时获得 1/2 件盟约之币或萨尔贡浓茶（小概率拟态物质）
//   鸿雪 → 娜仁图亚：阶级5，萨尔贡/精准，攻击范围内敌人被击倒时使萨尔贡/精准 +4/+8（每回合 16/32）
//   移除莎草。
// 用法：node mods-src/stardust-1/sargon-batch.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const CONFIG = join(VDIR, 'config.json');

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const clone = (v) => JSON.parse(JSON.stringify(v));

const chess = read(CHESS);
const bonds = read(BONDS);
const garrisons = read(GARRISONS);
const config = read(CONFIG);

const priceOf = (tier, golden) =>
  (config.economy.chessPrice[String(tier)] || {})[golden ? 'golden' : 'normal'] ?? 3;
const sellOf = (tier, golden) =>
  (config.economy.chessSell[String(tier)] || {})[golden ? 'golden' : 'normal'] ?? 1;
const statusOf = (tier, golden) => {
  const s = config.economy.chessStatus[String(tier)][golden ? 'golden' : 'normal'];
  return { phase: s.phase, level: s.level, skillLevel: s.skillLevel, equipLevel: s.equipLevel };
};
const up = (s) => `<@ba.vup>${s}</>`;

function mkGarrison(gid, owner, rec) {
  garrisons[gid] = {
    garrisonId: gid,
    desc: rec.desc,
    descRaw: rec.descRaw,
    eventType: rec.eventType,
    eventTypeDesc: rec.eventTypeDesc,
    eventTypeIcon: rec.eventTypeIcon,
    effectType: rec.effectType,
    effectKey: rec.effectKey,
    battleRuneKey: rec.battleRuneKey ?? null,
    charLevel: 0,
    bb: rec.bb || {},
    bbStr: rec.bbStr || {},
    owners: [owner],
  };
}

function updateGarrison(gid, owner, rec) {
  if (!garrisons[gid]) return mkGarrison(gid, owner, rec);
  Object.assign(garrisons[gid], {
    desc: rec.desc,
    descRaw: rec.descRaw,
    eventType: rec.eventType,
    eventTypeDesc: rec.eventTypeDesc,
    eventTypeIcon: rec.eventTypeIcon,
    effectType: rec.effectType,
    effectKey: rec.effectKey,
    battleRuneKey: rec.battleRuneKey ?? null,
    bb: rec.bb || {},
    bbStr: rec.bbStr || {},
    owners: [owner],
  });
}

function removeGarrisonsOfChessIds(chessIds) {
  const dead = new Set(chessIds);
  for (const [gid, g] of Object.entries(garrisons)) {
    const owners = Array.isArray(g?.owners) ? g.owners : [];
    if (!owners.some((o) => dead.has(o))) continue;
    const left = owners.filter((o) => !dead.has(o));
    if (left.length > 0) { g.owners = left; console.log(`~ ${gid}.owners -> ${left.join(',')}`); continue; }
    // 还有其它棋子引用（历史模板复用）时保留并改挂到实际引用者，避免悬空引用
    const refs = [];
    for (const [cid, rec] of Object.entries(chess)) {
      if (Array.isArray(rec?.garrisonIds) && rec.garrisonIds.includes(gid)) refs.push(cid);
    }
    if (refs.length > 0) { g.owners = [...new Set(refs)]; console.log(`~ ${gid}.owners -> ${g.owners.join(',')}`); }
    else { delete garrisons[gid]; console.log(`- garrison ${gid}`); }
  }
}

function setBonds(rec, list) { rec.bonds = list.slice(); }

function applyTier(rec, tier, golden) {
  rec.tier = tier;
  rec.price = priceOf(tier, golden);
  rec.sellPrice = sellOf(tier, golden);
  rec.status = statusOf(tier, golden);
}

function replaceOperator(oldBase, spec) {
  const oldA = `${oldBase}_a`, oldB = `${oldBase}_b`;
  const srcA = chess[oldA], srcB = chess[oldB];
  if (!srcA || !srcB) throw new Error(`missing replace source ${oldBase}`);

  const short = spec.charId.replace(/^char_/, '').replace(/_/g, '');
  const idA = `chess_x_stardust_${short}_a`;
  const idB = `chess_x_stardust_${short}_b`;
  const mk = (src, golden, id) => {
    const v = clone(src);
    v.chessId = id;
    v.baseId = idA;
    v.goldenId = idB;
    v.isGolden = golden;
    v.upgradeChessId = golden ? null : idB;
    v.upgradeNum = golden ? 0 : (config.economy.mergeCount ?? 3);
    v.charId = spec.charId;
    v.name = spec.name;
    v.bonds = spec.bonds.slice();
    v.garrisonIds = [golden ? spec.gidB : spec.gidA];
    v.chessType = 'NORMAL';
    v.visible = true;
    v.isHidden = false;
    v.isDiy = false;
    v.backup = { charId: spec.charId, tmplId: null, skillIndex: 0, uniEquipId: null, potRank: 0 };
    // 让对齐脚本按官方数据重建技能 / 天赋 / 特性 / 模组
    v.skill = null;
    v.skills = [];
    v.talents = [];
    v.tokens = [];
    v.module = null;
    applyTier(v, spec.tier, golden);
    return v;
  };

  const recA = mk(srcA, false, idA);
  const recB = mk(srcB, true, idB);
  delete chess[oldA];
  delete chess[oldB];
  removeGarrisonsOfChessIds([oldA, oldB]);
  for (const [id, rec] of Object.entries(chess)) {
    for (const key of ['standInFor', 'diyFor']) {
      if (rec?.[key] === oldA || rec?.[key] === oldB) delete rec[key];
    }
  }
  chess[idA] = recA;
  chess[idB] = recB;
  console.log(`~ ${srcA.name} -> ${spec.name} (${spec.charId}) ${idA} / ${idB} tier=${spec.tier} bonds=${spec.bonds.join(',')}`);
  return { idA, idB, gidA: spec.gidA, gidB: spec.gidB };
}

// =============================================================================================================
// 1) 替换 / 移除干员

const philae = replaceOperator('chess_char_2_03', {
  charId: 'char_4148_philae', name: '菲莱', tier: 2,
  bonds: ['sargonShip', 'steadShip', 'provokeShip'],
  gidA: 'garrison_x_stardust_4148philae_a', gidB: 'garrison_x_stardust_4148philae_b',
});

const gvial2 = replaceOperator('chess_char_4_08', {
  charId: 'char_1026_gvial2', name: '百炼嘉维尔', tier: 4,
  bonds: ['sargonShip', 'indomShip'],
  gidA: 'garrison_x_stardust_1026gvial2_a', gidB: 'garrison_x_stardust_1026gvial2_b',
});

const titi = replaceOperator('chess_char_6_09', {
  charId: 'char_4056_titi', name: '缇缇', tier: 3,
  bonds: ['sargonShip', 'arcaneShip'],
  gidA: 'garrison_x_stardust_4056titi_a', gidB: 'garrison_x_stardust_4056titi_b',
});

const narant = replaceOperator('chess_char_5_23', {
  charId: 'char_4138_narant', name: '娜仁图亚', tier: 5,
  bonds: ['sargonShip', 'preciShip'],
  gidA: 'garrison_x_stardust_4138narant_a', gidB: 'garrison_x_stardust_4138narant_b',
});

// 移除莎草
{
  const dead = ['chess_char_2_04_a', 'chess_char_2_04_b'];
  const names = [];
  for (const id of dead) {
    if (!chess[id]) continue;
    names.push(`${chess[id].name}(${id})`);
    delete chess[id];
  }
  removeGarrisonsOfChessIds(dead);
  console.log(`- ${names.join('、')}`);
}

// =============================================================================================================
// 2) 新干员的特质（放入 data 供 UI 显示；行为见 C# StardustTraits / StardustBondsMeta / 官方 garrison 处理器）

// 2.1 菲莱：阻挡敌人时使自身已激活盟约 +5/+10（每回合至多 5/10）
for (const [gid, owner, n, cap, golden] of [
  [philae.gidA, philae.idA, 5, 5, false],
  [philae.gidB, philae.idB, 10, 10, true],
]) {
  mkGarrison(gid, owner, {
    desc: `<战斗中>阻挡敌人时使自身已激活的盟约层数+${n}（每回合至多叠加${cap}层）`,
    descRaw: `<战斗中>阻挡敌人时使自身已激活的盟约层数${up(`+${n}`)}（每回合至多叠加${cap}层）`,
    eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
    effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    bb: { bond_add_count: n, max_add_count_per_battle: cap },
    bbStr: { garrison_key: gid },
  });
}

// 2.2 百炼嘉维尔：技能开启时击倒敌人使萨尔贡/不屈 +3/+6（每回合至多 15/30）
for (const [gid, owner, n, cap] of [
  [gvial2.gidA, gvial2.idA, 3, 15],
  [gvial2.gidB, gvial2.idB, 6, 30],
]) {
  mkGarrison(gid, owner, {
    desc: `<战斗中>技能开启时每击倒一名敌人使已激活的【萨尔贡】【不屈】盟约层数+${n}（每回合至多叠加${cap}层）`,
    descRaw: `<战斗中>技能开启时每击倒一名敌人使已激活的【萨尔贡】【不屈】盟约层数${up(`+${n}`)}（每回合至多叠加${cap}层）`,
    eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
    effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    bb: { bond_add_count: n, max_add_count_per_battle: cap },
    bbStr: { garrison_key: gid, bond: 'sargonShip,indomShip' },
  });
}

// 2.3 缇缇：进入休整期时获得 1/2 件盟约之币或萨尔贡浓茶（小概率拟态物质）
for (const [gid, owner, n, golden] of [
  [titi.gidA, titi.idA, 1, false],
  [titi.gidB, titi.idB, 2, true],
]) {
  mkGarrison(gid, owner, {
    desc: `<进入休整期时>获得${n}件“盟约之币”或“萨尔贡浓茶”，有小概率发现“拟态物质”`,
    descRaw: `<进入休整期时>获得${n}件“盟约之币”或“萨尔贡浓茶”，有小概率发现“拟态物质”`,
    eventType: 'SERVER_PREP_START', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
    effectType: 'SERVER_POOL_EQUIP', effectKey: 'SERVER_POOL_EQUIP',
    bb: { count: n },
    bbStr: { pool: 'pool_equip_pasngr', conditionkey: 'character_target_inboard' },
  });
}

// 2.4 娜仁图亚：攻击范围内敌人被击倒时使萨尔贡/精准 +4/+8（每回合至多 16/32）
for (const [gid, owner, n, cap] of [
  [narant.gidA, narant.idA, 4, 16],
  [narant.gidB, narant.idB, 8, 32],
]) {
  mkGarrison(gid, owner, {
    desc: `<战斗中>攻击范围内敌人被击倒时使已激活的【萨尔贡】【精准】层数+${n}（每回合至多叠加${cap}层）`,
    descRaw: `<战斗中>攻击范围内敌人被击倒时使已激活的【萨尔贡】【精准】层数${up(`+${n}`)}（每回合至多叠加${cap}层）`,
    eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
    effectType: 'ADD_BOND', effectKey: 'act1autochess_gar_event_enemykilled_inrange',
    battleRuneKey: 'char_dynamic_ability_new',
    bb: { kill_count: 1, bond_add_count: n, max_add_count_per_battle: cap, bond_use_char_range: 1 },
    bbStr: {
      key: 'act1autochess_gar_event_enemykilled_inrange', bond_type: 'bond_by_id',
      bond_id: 'sargonShip,preciShip', bond_add_type: 'by_count',
      garrison_type: 'garrison_add_bond', garrison_key: gid,
      garrison_event_key: 'gar_event_enemykilled_inrange',
    },
  });
}

// =============================================================================================================
// 3) 已有干员：阶级 / 盟约 / 特质调整

// 3.1 艾丝黛尔：击倒敌人使已激活萨尔贡 +2/+4（每回合至多 4/8）
for (const [gid, owner, n, cap] of [
  ['garrison_42_a', 'chess_char_1_02_a', 2, 4],
  ['garrison_42_b', 'chess_char_1_02_b', 4, 8],
]) {
  updateGarrison(gid, owner, {
    desc: `<战斗中>击倒敌人时使已激活的【萨尔贡】层数+${n}（每回合至多叠加${cap}层）`,
    descRaw: `<战斗中>击倒敌人时使已激活的【萨尔贡】层数${up(`+${n}`)}（每回合至多叠加${cap}层）`,
    eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
    effectType: 'ADD_BOND', effectKey: 'act1autochess_gar_event_selfkillenemy',
    battleRuneKey: 'env_gbuff_new_with_verify',
    bb: { check_cnt: 1, bond_add_count: n, max_add_count_per_battle: cap },
    bbStr: {
      key: 'act1autochess_gar_event_selfkillenemy', garrison_event_key: 'gar_event_selfkillenemy',
      garrison_type: 'garrison_add_bond', bond_type: 'bond_by_id', bond_id: 'sargonShip',
      bond_add_type: 'by_count', garrison_key: gid,
    },
  });
}

// 3.2 至简：萨尔贡/远见；售出时下一名购买的萨尔贡干员价格 -1（触发2次后升级，至多 -3）
for (const golden of [false, true]) {
  const rec = chess[`chess_char_3_24_${golden ? 'b' : 'a'}`];
  if (rec) setBonds(rec, ['sargonShip', 'visiShip']);
}
for (const [gid, owner] of [
  ['garrison_46_a', 'chess_char_3_24_a'],
  ['garrison_46_b', 'chess_char_3_24_b'],
]) {
  updateGarrison(gid, owner, {
    desc: '<出售时>下一名购买的【萨尔贡】干员的价格-1（触发2次后升级，至多使价格-3）',
    descRaw: `<出售时>下一名购买的【萨尔贡】干员的价格${up('-1')}（触发2次后升级，至多使价格${up('-3')}）`,
    eventType: 'SERVER_CHESS_SOLD', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
    effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    bb: { count: 1, delta_count: 1, max_count: 2, n: 2 },
    bbStr: { garrison_key: gid, bond: 'sargonShip' },
  });
}

// 3.3 异客：阶级6，萨尔贡/迅捷；进入休整期时在场萨尔贡干员已激活盟约 +3/+6（同一盟约 15/30）
for (const golden of [false, true]) {
  const rec = chess[`chess_char_4_24_${golden ? 'b' : 'a'}`];
  if (!rec) continue;
  applyTier(rec, 6, golden);
  setBonds(rec, ['sargonShip', 'swiftShip']);
}
for (const [gid, owner, n, cap] of [
  ['garrison_161_a', 'chess_char_4_24_a', 3, 15],
  ['garrison_161_b', 'chess_char_4_24_b', 6, 30],
]) {
  updateGarrison(gid, owner, {
    desc: `<进入休整期时>在场【萨尔贡】干员已激活的盟约层数+${n}（同一盟约至多叠加${cap}层）`,
    descRaw: `<进入休整期时>在场【萨尔贡】干员已激活的盟约层数${up(`+${n}`)}（同一盟约至多叠加${cap}层）`,
    eventType: 'SERVER_PREP_START', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
    effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    bb: { count: n, max: cap },
    bbStr: { garrison_key: gid, bond: 'sargonShip' },
  });
}

// 3.4 佩佩：阶级4，萨尔贡/灵巧；睡眠/眩晕触发自身及身后一格已激活盟约 +1/+2（每回合 7/14）
for (const golden of [false, true]) {
  const rec = chess[`chess_char_5_06_${golden ? 'b' : 'a'}`];
  if (!rec) continue;
  applyTier(rec, 4, golden);
  setBonds(rec, ['sargonShip', 'skillfulShip']);
}
for (const [gid, owner, n, cap, suffix, combined] of [
  ['garrison_49_a', 'chess_char_5_06_a', 1, 7, 'a', true],
  ['garrison_49_b', 'chess_char_5_06_b', 2, 14, 'b', true],
  ['garrison_237_a', 'chess_char_5_06_a', 1, 7, 'a', false],
  ['garrison_237_b', 'chess_char_5_06_b', 2, 14, 'b', false],
]) {
  const g = garrisons[gid];
  if (!g) continue;
  const target = combined ? '自身及身后一格干员' : '身后一格干员';
  const desc = `<战斗中>周围八格每有一名敌人或干员进入沉睡或眩晕时使${target}已激活的盟约层数+${n}（每回合至多叠加${cap}层）`;
  const descRaw = `<战斗中>周围八格每有一名敌人或干员进入沉睡或眩晕时使${target}已激活的盟约层数${up(`+${n}`)}（每回合至多叠加${cap}层）`;
  g.desc = desc;
  g.descRaw = descRaw;
  g.bb = { ...(g.bb || {}), bond_add_count: n, max_add_count_per_battle: cap };
  g.owners = [owner];
}

// =============================================================================================================
// 4) 盟约成员名单同步（受影响的盟约）

const affectedBonds = [
  'sargonShip', 'soloShip', 'steadShip', 'provokeShip', 'visiShip', 'swiftShip',
  'indomShip', 'arcaneShip', 'preciShip', 'docShip', 'skillfulShip',
];
for (const bondId of affectedBonds) {
  const bond = bonds[bondId];
  if (!bond) continue;
  const members = [];
  for (const rec of Object.values(chess)) {
    if (!rec || rec.isGolden || rec.visible === false || rec.isHidden) continue;
    if (Array.isArray(rec.bonds) && rec.bonds.includes(bondId)) members.push(rec.chessId);
  }
  bond.members = members;
  bond.visibleMembers = members.slice();
  console.log(`~ ${bondId} members=${members.length}`);
}

write(CHESS, chess);
write(BONDS, bonds);
write(GARRISONS, garrisons);
console.log('done');
