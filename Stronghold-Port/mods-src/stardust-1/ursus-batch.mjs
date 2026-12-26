// 重返星尘：乌萨斯盟约相关干员批量改动（2026-12-22）
//   折桠 → 古米：1阶，乌萨斯学生自治团/乌萨斯/坚守，开技能转化 2/4 层学生+乌萨斯临时层数为固定（每回合 4/8）
//   烈夏：1阶，学生/乌萨斯，战斗开始使两者已激活临时层数 +4/+8
//   真理：2阶，学生/乌萨斯，购买价格为1；精锐售出时随机获得一名学生干员（≤调度中心等级）
//   乌啾：3阶，学生/乌萨斯/聚合，进入休整期按在场学生/乌萨斯人数转化 1/2 层两者临时层数
//   奥尔佳：3阶，乌萨斯/灵巧（保持）
//   赫拉格 → 弑君者：4阶，乌萨斯/叙拉古/突袭，攻击范围内敌人眩晕时自身已激活盟约 +4/+8（每场 12/24）
//   维伊 → 早露：4阶，学生/乌萨斯/奇迹，战斗开始使身前一格干员获得临时层数转化特质（1/2 层，每场 8/16）
//   怒潮凛冬：5阶，学生/乌萨斯/崩解，每 10/5 层学生+乌萨斯 → 技力自然回复 +0.1/秒、攻击力 +1%
//   冻河：5阶，乌萨斯/迅捷/精准，攻击范围内击倒敌人 → 乌萨斯 +1/+2（16/32），迅捷/精准 +1/+2（8/16）
// 用法：node mods-src/stardust-1/ursus-batch.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const CONFIG = join(VDIR, 'config.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds'], [GARRISONS, 'garrisons']]) {
  copyFileSync(src, join(process.env.TEMP, `before-ursus-${name}.json`));
}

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
    garrisonId: gid, desc: rec.desc, descRaw: rec.descRaw,
    eventType: rec.eventType, eventTypeDesc: rec.eventTypeDesc, eventTypeIcon: rec.eventTypeIcon,
    effectType: rec.effectType, effectKey: rec.effectKey, battleRuneKey: rec.battleRuneKey ?? null,
    charLevel: 0, bb: rec.bb || {}, bbStr: rec.bbStr || {}, owners: [owner],
  };
}
function updateGarrison(gid, owner, rec) {
  if (!garrisons[gid]) return mkGarrison(gid, owner, rec);
  Object.assign(garrisons[gid], {
    desc: rec.desc, descRaw: rec.descRaw,
    eventType: rec.eventType, eventTypeDesc: rec.eventTypeDesc, eventTypeIcon: rec.eventTypeIcon,
    effectType: rec.effectType, effectKey: rec.effectKey, battleRuneKey: rec.battleRuneKey ?? null,
    bb: rec.bb || {}, bbStr: rec.bbStr || {}, owners: [owner],
  });
}
function removeGarrisonsOfChessIds(chessIds) {
  const dead = new Set(chessIds);
  for (const [gid, g] of Object.entries(garrisons)) {
    const owners = Array.isArray(g?.owners) ? g.owners : [];
    if (!owners.some((o) => dead.has(o))) continue;
    const left = owners.filter((o) => !dead.has(o));
    if (left.length > 0) { g.owners = left; console.log(`~ ${gid}.owners -> ${left.join(',')}`); continue; }
    const refs = [];
    for (const [cid, rec] of Object.entries(chess)) {
      if (Array.isArray(rec?.garrisonIds) && rec.garrisonIds.includes(gid)) refs.push(cid);
    }
    if (refs.length > 0) { g.owners = [...new Set(refs)]; console.log(`~ ${gid}.owners -> ${g.owners.join(',')}`); }
    else { delete garrisons[gid]; console.log(`- garrison ${gid}`); }
  }
}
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
// 1) 替换干员

const gummy = replaceOperator('chess_char_1_01', {
  charId: 'char_196_sunbr', name: '古米', tier: 1,
  bonds: ['ursusStudentShip', 'ursusShip', 'steadShip'],
  gidA: 'garrison_x_stardust_196gummy_a', gidB: 'garrison_x_stardust_196gummy_b',
});
for (const golden of [false, true]) {
  const n = golden ? 4 : 2;
  const cap = golden ? 8 : 4;
  const gid = golden ? gummy.gidB : gummy.gidA;
  const desc = `<战斗中>开启技能时转化${n}层【乌萨斯学生自治团】【乌萨斯】临时层数为固定层数（每回合至多转化${cap}层）`;
  const descRaw = `<战斗中>开启技能时转化${up(String(n))}层【乌萨斯学生自治团】【乌萨斯】临时层数为固定层数（每回合至多转化${up(String(cap))}层）`;
  mkGarrison(gid, golden ? gummy.idB : gummy.idA, {
    desc, descRaw,
    eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
    effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    bb: { convert_count: n, max_convert_per_round: cap },
    bbStr: { garrison_key: gid, bond: 'ursusStudentShip,ursusShip' },
  });
}

const crosly = replaceOperator('chess_char_4_03', {
  charId: 'char_1502_crosly', name: '弑君者', tier: 4,
  bonds: ['ursusShip', 'siracusaShip', 'raidShip'],
  gidA: 'garrison_x_stardust_1502crosly_a', gidB: 'garrison_x_stardust_1502crosly_b',
});
for (const golden of [false, true]) {
  const n = golden ? 8 : 4;
  const cap = golden ? 24 : 12;
  const gid = golden ? crosly.gidB : crosly.gidA;
  const desc = `<战斗中>攻击范围内敌人陷入眩晕时使自身已激活的盟约层数+${n}（每场战斗至多叠加${cap}层）`;
  const descRaw = `<战斗中>攻击范围内敌人陷入眩晕时使自身已激活的盟约层数${up(`+${n}`)}（每场战斗至多叠加${cap}层）`;
  mkGarrison(gid, golden ? crosly.idB : crosly.idA, {
    desc, descRaw,
    eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
    effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    bb: { bond_add_count: n, max_add_count_per_battle: cap },
    bbStr: { garrison_key: gid },
  });
}

const poca = replaceOperator('chess_char_4_04', {
  charId: 'char_197_poca', name: '早露', tier: 4,
  bonds: ['ursusStudentShip', 'ursusShip', 'miraShip'],
  gidA: 'garrison_x_stardust_197poca_a', gidB: 'garrison_x_stardust_197poca_b',
});
for (const golden of [false, true]) {
  const n = golden ? 2 : 1;
  const cap = golden ? 16 : 8;
  const gid = golden ? poca.gidB : poca.gidA;
  const desc = `<战斗开始时>使身前一格干员获得特质“<战斗中>获得临时层数时转化${n}层为固定层数（每场战斗至多转化${cap}层）”`;
  const descRaw = `<战斗开始时>使身前一格干员获得特质“<战斗中>获得临时层数时转化${up(String(n))}层为固定层数（每场战斗至多转化${up(String(cap))}层）”`;
  mkGarrison(gid, golden ? poca.idB : poca.idA, {
    desc, descRaw,
    eventType: 'IN_BATTLE', eventTypeDesc: '作战能力', eventTypeIcon: 'icon_battle',
    effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    bb: { convert_count: n, max_convert_per_battle: cap },
    bbStr: { garrison_key: gid },
  });
}

// =============================================================================================================
// 2) 已有干员更新

// 烈夏：战斗开始时使已激活的学生/乌萨斯临时层数 +4/+8
for (const golden of [false, true]) {
  const suffix = golden ? 'b' : 'a';
  const rec = chess[`chess_char_1_16_${suffix}`];
  const gid = `garrison_13_${suffix}`;
  const n = golden ? 8 : 4;
  updateGarrison(gid, rec.chessId, {
    desc: `<战斗开始时>使已激活的【乌萨斯学生自治团】【乌萨斯】临时层数+${n}`,
    descRaw: `<战斗开始时>使已激活的【乌萨斯学生自治团】【乌萨斯】临时层数${up(`+${n}`)}`,
    eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
    effectType: 'ADD_BOND', effectKey: 'act3autochess_gar_event_battlestart',
    battleRuneKey: 'env_gbuff_new_with_verify',
    bb: { bond_add_count: n, bond_add_as_tmp: 1 },
    bbStr: {
      key: 'act3autochess_gar_event_battlestart', garrison_key: gid,
      garrison_event_key: 'gar_event_battlestart', garrison_type: 'garrison_add_bond',
      bond_type: 'bond_by_id', bond_add_type: 'by_count', bond_id: 'ursusStudentShip,ursusShip',
    },
  });
  console.log(`~ 烈夏 ${rec.chessId} bond_id=${garrisons[gid].bbStr.bond_id}`);
}

// 真理：学生/乌萨斯；精锐售出随机获得学生干员（≤调度中心等级）
for (const golden of [false, true]) {
  const suffix = golden ? 'b' : 'a';
  const rec = chess[`chess_char_2_20_${suffix}`];
  rec.bonds = ['ursusStudentShip', 'ursusShip'];
  const gid = `garrison_18_${suffix}`;
  const soldGid = `garrison_x_stardust_195glassb_sold_${suffix}`;
  if (!golden) {
    updateGarrison(gid, rec.chessId, {
      desc: '购买价格为1', descRaw: '购买价格为1',
      eventType: 'SERVER_PRICE', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
      effectType: 'SERVER_CHESS_PRICE', effectKey: 'SERVER_CHESS_PRICE',
      bb: { price: 2 }, bbStr: {},
    });
    rec.garrisonIds = [gid];
  } else {
    updateGarrison(gid, rec.chessId, {
      desc: '购买价格为1；<售出时>随机获得一名【乌萨斯学生自治团】干员（不高于当前调度中心等级）',
      descRaw: '购买价格为1；<售出时>随机获得一名【乌萨斯学生自治团】干员（不高于当前调度中心等级）',
      eventType: 'SERVER_PRICE', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
      effectType: 'SERVER_CHESS_PRICE', effectKey: 'SERVER_CHESS_PRICE',
      bb: { price: 2 }, bbStr: {},
    });
    mkGarrison(soldGid, rec.chessId, {
      desc: '<售出时>随机获得一名【乌萨斯学生自治团】干员（不高于当前调度中心等级）',
      descRaw: '<售出时>随机获得一名【乌萨斯学生自治团】干员（不高于当前调度中心等级）',
      eventType: 'SERVER_CHESS_SOLD', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
      effectType: 'SERVER_GAIN_RANDOM_BOND_CHESS', effectKey: 'SERVER_GAIN_RANDOM_BOND_CHESS',
      bb: { count: 1 }, bbStr: { bond: 'ursusStudentShip' },
    });
    rec.garrisonIds = [gid, soldGid];
  }
  console.log(`~ 真理 ${rec.chessId} bonds=${rec.bonds.join(',')} gids=${rec.garrisonIds.join(',')}`);
}

// 乌啾：学生/乌萨斯/聚合；进入休整期按在场学生/乌萨斯人数转化两者临时层数
for (const golden of [false, true]) {
  const suffix = golden ? 'b' : 'a';
  const rec = chess[`chess_char_3_03_${suffix}`];
  rec.bonds = ['ursusStudentShip', 'ursusShip', 'docShip'];
  const n = golden ? 2 : 1;
  const gid = `garrison_21_${suffix}`;
  const stuGid = `garrison_x_stardust_4224turdus_student_${suffix}`;
  updateGarrison(gid, rec.chessId, {
    desc: `<进入休整期时>场上每有一名【乌萨斯学生自治团】/【乌萨斯】干员，转化${n}层【乌萨斯学生自治团】/【乌萨斯】临时层数为固定层数`,
    descRaw: `<进入休整期时>场上每有一名【乌萨斯学生自治团】/【乌萨斯】干员，转化${up(String(n))}层【乌萨斯学生自治团】/【乌萨斯】临时层数为固定层数`,
    eventType: 'SERVER_BATTLE_FIN', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
    effectType: 'SERVER_CONVERT_TEMP_BOND_BY_BOND_CHAR', effectKey: 'SERVER_CONVERT_TEMP_BOND_BY_BOND_CHAR',
    bb: { count: n },
    bbStr: { bond: 'ursusShip', bond2: 'ursusShip', conditionkey: 'character_target_inboard' },
  });
  mkGarrison(stuGid, rec.chessId, {
    desc: `<进入休整期时>场上每有一名【乌萨斯学生自治团】/【乌萨斯】干员，转化${n}层【乌萨斯学生自治团】临时层数为固定层数`,
    descRaw: `<进入休整期时>场上每有一名【乌萨斯学生自治团】/【乌萨斯】干员，转化${up(String(n))}层【乌萨斯学生自治团】临时层数为固定层数`,
    eventType: 'SERVER_BATTLE_FIN', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
    effectType: 'SERVER_CONVERT_TEMP_BOND_BY_BOND_CHAR', effectKey: 'SERVER_CONVERT_TEMP_BOND_BY_BOND_CHAR',
    bb: { count: n },
    bbStr: { bond: 'ursusStudentShip', bond2: 'ursusShip', conditionkey: 'character_target_inboard' },
  });
  rec.garrisonIds = [gid, stuGid];
  console.log(`~ 乌啾 ${rec.chessId} bonds=${rec.bonds.join(',')} gids=${rec.garrisonIds.join(',')}`);
}

// 怒潮凛冬：学生/乌萨斯/崩解；每 10/5 层学生+乌萨斯
for (const golden of [false, true]) {
  const suffix = golden ? 'b' : 'a';
  const rec = chess[`chess_char_5_02_${suffix}`];
  rec.bonds = ['ursusStudentShip', 'ursusShip', 'quassusShip'];
  const gid = `garrison_189_${suffix}`;
  const div = golden ? 5 : 10;
  updateGarrison(gid, rec.chessId, {
    desc: `<战斗中>【乌萨斯学生自治团】【乌萨斯】每叠加${div}层，本干员技力自然回复速度+0.1/秒，攻击力+1%`,
    descRaw: `<战斗中>【乌萨斯学生自治团】【乌萨斯】每叠加${up(String(div))}层，本干员技力自然回复速度${up('+0.1')}/秒，攻击力${up('+1%')}`,
    eventType: 'IN_BATTLE', eventTypeDesc: '作战能力', eventTypeIcon: 'icon_battle',
    effectType: 'GAIN_BUFF', effectKey: 'act1autochess_gar_eff_attrByBond',
    battleRuneKey: 'env_gbuff_new_with_verify',
    bb: { divide_num: div, atk: 0.01, sp_recovery_per_sec: 0.1 },
    bbStr: { key: 'act1autochess_gar_eff_attrByBond', garrison_key: gid, bond_id: 'ursusStudentShip,ursusShip' },
  });
  console.log(`~ 怒潮凛冬 ${rec.chessId} bonds=${rec.bonds.join(',')} divide=${div}`);
}

// 冻河：乌萨斯/迅捷/精准
for (const golden of [false, true]) {
  const suffix = golden ? 'b' : 'a';
  const rec = chess[`chess_char_5_25_${suffix}`];
  rec.bonds = ['ursusShip', 'swiftShip', 'preciShip'];
  const n = golden ? 2 : 1;
  const capU = golden ? 32 : 16;
  const capS = golden ? 16 : 8;
  const gidU = `garrison_190_${suffix}`;
  const gidS = `garrison_246_${suffix}`;
  updateGarrison(gidU, rec.chessId, {
    desc: `<战斗中>攻击范围内每有一名敌人被击倒使已激活的【乌萨斯】层数+${n}（每场战斗至多叠加${capU}层），【迅捷】【精准】层数+${n}（每场战斗至多叠加${capS}层）`,
    descRaw: `<战斗中>攻击范围内每有一名敌人被击倒使已激活的【乌萨斯】层数${up(`+${n}`)}（每场战斗至多叠加${capU}层），【迅捷】【精准】层数${up(`+${n}`)}（每场战斗至多叠加${capS}层）`,
    eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
    effectType: 'ADD_BOND', effectKey: 'act1autochess_gar_event_enemykilled_inrange',
    battleRuneKey: 'env_gbuff_new_with_verify',
    bb: { bond_add_count: n, max_add_count_per_battle: capU, kill_count: 2, at_root: 1 },
    bbStr: {
      key: 'act1autochess_gar_event_enemykilled_inrange', garrison_key: gidU,
      garrison_event_key: 'gar_event_enemykilled_inrange', garrison_type: 'garrison_add_bond',
      bond_type: 'bond_by_id', bond_id: 'ursusShip', bond_add_type: 'by_count',
    },
  });
  updateGarrison(gidS, rec.chessId, {
    desc: `<战斗中>攻击范围内每有一名敌人被击倒使已激活的【迅捷】【精准】层数+${n}（每场战斗至多叠加${capS}层）`,
    descRaw: `<战斗中>攻击范围内每有一名敌人被击倒使已激活的【迅捷】【精准】层数${up(`+${n}`)}（每场战斗至多叠加${capS}层）`,
    eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
    effectType: 'ADD_BOND', effectKey: 'act1autochess_gar_event_enemykilled_inrange',
    battleRuneKey: 'env_gbuff_new_with_verify',
    bb: { bond_add_count: n, max_add_count_per_battle: capS, kill_count: 2, at_root: 1 },
    bbStr: {
      key: 'act1autochess_gar_event_enemykilled_inrange', garrison_key: gidS,
      garrison_event_key: 'gar_event_enemykilled_inrange', garrison_type: 'garrison_add_bond',
      bond_type: 'bond_by_id', bond_id: 'swiftShip,preciShip', bond_add_type: 'by_count',
    },
  });
  console.log(`~ 冻河 ${rec.chessId} bonds=${rec.bonds.join(',')}`);
}

// =============================================================================================================
// 3) 盟约成员同步
const AFFECTED_BONDS = [
  'ursusStudentShip', 'ursusShip', 'arcaneShip', 'docShip', 'siracusaShip', 'raidShip',
  'miraShip', 'quassusShip', 'swiftShip', 'preciShip', 'steadShip',
];
for (const bondId of AFFECTED_BONDS) {
  const bond = bonds[bondId];
  if (!bond) continue;
  const members = [];
  for (const rec of Object.values(chess)) {
    if (!rec || rec.isGolden || rec.visible === false || rec.isHidden) continue;
    if (Array.isArray(rec.bonds) && rec.bonds.includes(bondId)) members.push(rec.chessId);
  }
  bond.members = members;
  bond.visibleMembers = members.slice();
  console.log(`~ ${bondId} members=${members.length}: ${members.join(',')}`);
}

write(CHESS, chess);
write(BONDS, bonds);
write(GARRISONS, garrisons);
console.log('done');
