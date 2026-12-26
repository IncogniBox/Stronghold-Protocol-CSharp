// mods-src/stardust-1/ops-new-graceb-mantra-phatm2.mjs
// 重返星尘：维什戴尔移除【激发】 + 新增 3 名干员（2026-12-24）
//   维什戴尔 char_1035_wisdel：移除 provokeShip（激发），保留崩解
//   聆音 char_4187_graceb 2阶 激发/独行：<战斗中>开启技能时使已激活的【激发】层数+3/+6（每回合至多叠加6/12层）
//   真言 char_4204_mantra 4阶 激发/奥术：<战斗中>攻击范围内的敌人触发元素损伤爆发使自身已激活的盟约层数+2/+4（每回合至多叠加12/24层）
//   酒神 char_1042_phatm2 6阶 激发：<战斗开始时>【激发】每叠加20/10层，使场上所有敌人受到的元素伤害+1%
// 用法：node mods-src/stardust-1/ops-new-graceb-mantra-phatm2.mjs
// 之后运行：node mods-src/stardust-1/align-official-operators.mjs --extra=chess_x_stardust_4187graceb_a,chess_x_stardust_4187graceb_b,chess_x_stardust_4204mantra_a,chess_x_stardust_4204mantra_b,chess_x_stardust_1042phatm2_a,chess_x_stardust_1042phatm2_b
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const CONFIG = join(VDIR, 'config.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds'], [GARRISONS, 'garrisons']]) {
  copyFileSync(src, join(process.env.TEMP, `before-graceb-mantra-phatm2-${name}.json`));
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
    charLevel: 0, bb: rec.bb || {},
    bbStr: Object.keys(rec.bbStr || {}).length ? rec.bbStr : { garrison_key: gid },
    owners: [owner],
  };
}

// ---- 维什戴尔：移除【激发】 ----
for (const id of ['chess_x_stardust_1035wisdel_a', 'chess_x_stardust_1035wisdel_b']) {
  const rec = chess[id];
  if (!rec) throw new Error(`缺少 ${id}`);
  rec.bonds = rec.bonds.filter((b) => b !== 'provokeShip');
  console.log(`= ${id} ${rec.name} bonds -> ${rec.bonds.join(',')}`);
}

let maxIdent = 0, maxSort = 0;
for (const v of Object.values(chess)) {
  maxIdent = Math.max(maxIdent, Number(v.identifier) || 0);
  maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
}

const SPECS = [
  {
    key: '4187graceb', charId: 'char_4187_graceb', name: '聆音', tier: 2,
    bonds: ['provokeShip', 'soloShip'],
    template: ['chess_char_2_01_a', 'chess_char_2_01_b'],
    garrison: {
      desc: '<战斗中>开启技能时使已激活的【激发】层数+3（每回合至多叠加6层）',
      descRaw: `<战斗中>开启技能时使已激活的【激发】层数${up('+3')}（每回合至多叠加6层）`,
      eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    },
    garrisonElite: {
      desc: '<战斗中>开启技能时使已激活的【激发】层数+6（每回合至多叠加12层）',
      descRaw: `<战斗中>开启技能时使已激活的【激发】层数${up('+6')}（每回合至多叠加12层）`,
      eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    },
  },
  {
    key: '4204mantra', charId: 'char_4204_mantra', name: '真言', tier: 4,
    bonds: ['provokeShip', 'arcaneShip'],
    template: ['chess_char_4_24_a', 'chess_char_4_24_b'],
    garrison: {
      desc: '<战斗中>攻击范围内的敌人触发元素损伤爆发使自身已激活的盟约层数+2（每回合至多叠加12层）',
      descRaw: `<战斗中>攻击范围内的敌人触发元素损伤爆发使自身已激活的盟约层数${up('+2')}（每回合至多叠加12层）`,
      eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    },
    garrisonElite: {
      desc: '<战斗中>攻击范围内的敌人触发元素损伤爆发使自身已激活的盟约层数+4（每回合至多叠加24层）',
      descRaw: `<战斗中>攻击范围内的敌人触发元素损伤爆发使自身已激活的盟约层数${up('+4')}（每回合至多叠加24层）`,
      eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    },
  },
  {
    key: '1042phatm2', charId: 'char_1042_phatm2', name: '酒神', tier: 6,
    bonds: ['provokeShip'],
    template: ['chess_char_6_01_a', 'chess_char_6_01_b'],
    garrison: {
      desc: '<战斗开始时>【激发】每叠加20层，使场上所有敌人受到的元素伤害+1%',
      descRaw: `<战斗开始时>【激发】每叠加${up('20')}层，使场上所有敌人受到的元素伤害${up('+1%')}`,
      eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    },
    garrisonElite: {
      desc: '<战斗开始时>【激发】每叠加10层，使场上所有敌人受到的元素伤害+1%',
      descRaw: `<战斗开始时>【激发】每叠加${up('10')}层，使场上所有敌人受到的元素伤害${up('+1%')}`,
      eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    },
  },
];

// 先清理同 charId 的旧星尘记录
for (const spec of SPECS) {
  for (const [id, rec] of Object.entries(chess)) {
    if (rec && rec.charId === spec.charId && id.startsWith('chess_x_stardust_')) {
      delete chess[id];
      console.log(`- 清理旧记录 ${id}`);
    }
  }
}

for (const spec of SPECS) {
  const { charId, tier } = spec;
  const idA = `chess_x_stardust_${spec.key}_a`, idB = `chess_x_stardust_${spec.key}_b`;
  const gidA = `garrison_x_stardust_${spec.key}_a`, gidB = `garrison_x_stardust_${spec.key}_b`;
  const tplA = chess[spec.template[0]], tplB = chess[spec.template[1]];
  if (!tplA || !tplB) throw new Error(`模板缺失 ${spec.template.join(',')}`);
  const mk = (tpl, golden, id, gid) => {
    const v = clone(tpl);
    Object.assign(v, {
      chessId: id, baseId: idA, goldenId: idB, isGolden: golden,
      tier, visible: true, isHidden: false, isDiy: false, chessType: 'NORMAL',
      identifier: ++maxIdent, shopSortId: ++maxSort,
      charId, name: spec.name,
      bonds: spec.bonds.slice(),
      garrisonIds: [gid],
      price: priceOf(tier, golden), sellPrice: sellOf(tier, golden),
      upgradeNum: golden ? 0 : (config.economy.mergeCount ?? 3),
      upgradeChessId: golden ? null : idB,
      status: statusOf(tier, golden),
      backup: { charId, tmplId: null, skillIndex: 0, uniEquipId: null, potRank: 0 },
      skill: null, skills: [], talents: [], tokens: [], module: null,
    });
    delete v.standInFor; delete v.diyFor;
    return v;
  };
  chess[idA] = mk(tplA, false, idA, gidA);
  chess[idB] = mk(tplB, true, idB, gidB);
  mkGarrison(gidA, idA, spec.garrison);
  mkGarrison(gidB, idB, spec.garrisonElite);
  console.log(`+ ${spec.name} (${charId}) tier ${tier} → ${idA} / ${idB}  bonds=${spec.bonds.join(',')}`);
}

// 盟约成员同步（只记基础形态 _a）
for (const bondId of ['provokeShip', 'soloShip', 'arcaneShip']) {
  const bond = bonds[bondId];
  if (!bond) { console.log(`! 缺盟约 ${bondId}`); continue; }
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
