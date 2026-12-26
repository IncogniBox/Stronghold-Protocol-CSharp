// mods-src/stardust-1/higashi2-batch.mjs
// 重返星尘：东盟约新增 5 名干员（2026-12-22）
//   缠丸    1阶 东/不屈     <售出时>与调度中心中随机一名干员交换（精锐：优先交换【东】盟约干员）
//   嵯峨    4阶 东/迅捷     <休整期结束时>本回合每售出一名干员，使已激活的【东】【迅捷】盟约+3/+6（每回合至多12/24层）
//   麒麟R夜刀 6阶 东/突袭   <战斗中>攻击命中时减少1%/2%当前生命值，通过该方式减少的生命值达到100%时立刻重新部署
//   绮良    2阶 东/奥术     <售出时>获得随机一件/所有当前调度中心出现的装备
//   贝娜    2阶 梦城堡/不屈 <战斗中>自身被击倒或与替身发生替换时使已激活的【梦城堡】【不屈】层数+2（每场至多10层）
// 用法：node mods-src/stardust-1/higashi2-batch.mjs
// 之后运行：node mods-src/stardust-1/align-official-operators.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const CONFIG = join(VDIR, 'config.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds'], [GARRISONS, 'garrisons']]) {
  copyFileSync(src, join(process.env.TEMP, `before-higashi2-${name}.json`));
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

let maxIdent = 0, maxSort = 0;
for (const v of Object.values(chess)) {
  maxIdent = Math.max(maxIdent, Number(v.identifier) || 0);
  maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
}

const SPECS = [
  {
    key: '289gyuki', charId: 'char_289_gyuki', name: '缠丸', tier: 1,
    bonds: ['higashiShip', 'indomShip'],
    template: ['chess_char_1_06_a', 'chess_char_1_06_b'],
    garrison: {
      desc: '<售出时>与调度中心中随机一名干员交换',
      descRaw: '<售出时>与调度中心中随机一名干员交换',
      eventType: 'SERVER_CHESS_SOLD', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    },
    garrisonElite: {
      desc: '<售出时>与调度中心中随机一名干员交换（优先交换【东】盟约干员）',
      descRaw: '<售出时>与调度中心中随机一名干员交换（优先交换【东】盟约干员）',
      eventType: 'SERVER_CHESS_SOLD', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    },
  },
  {
    key: '362saga', charId: 'char_362_saga', name: '嵯峨', tier: 4,
    bonds: ['higashiShip', 'swiftShip'],
    template: ['chess_char_4_24_a', 'chess_char_4_24_b'],
    garrison: {
      desc: '<休整期结束时>本回合每售出一名干员，使已激活的【东】【迅捷】盟约+3（每回合至多叠加12层）',
      descRaw: `<休整期结束时>本回合每售出一名干员，使已激活的【东】【迅捷】盟约${up('+3')}（每回合至多叠加12层）`,
      eventType: 'SERVER_PREP_FIN', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    },
    garrisonElite: {
      desc: '<休整期结束时>本回合每售出一名干员，使已激活的【东】【迅捷】盟约+6（每回合至多叠加24层）',
      descRaw: `<休整期结束时>本回合每售出一名干员，使已激活的【东】【迅捷】盟约${up('+6')}（每回合至多叠加24层）`,
      eventType: 'SERVER_PREP_FIN', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    },
  },
  {
    key: '1029yato2', charId: 'char_1029_yato2', name: '麒麟R夜刀', tier: 6,
    bonds: ['higashiShip', 'raidShip'],
    template: ['chess_char_6_01_a', 'chess_char_6_01_b'],
    garrison: {
      desc: '<战斗中>攻击命中时减少1%当前生命值，通过该方式减少的生命值达到100%时立刻重新部署',
      descRaw: `<战斗中>攻击命中时减少${up('1%')}当前生命值，通过该方式减少的生命值达到${up('100%')}时立刻重新部署`,
      eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    },
    garrisonElite: {
      desc: '<战斗中>攻击命中时减少2%当前生命值，通过该方式减少的生命值达到100%时立刻重新部署',
      descRaw: `<战斗中>攻击命中时减少${up('2%')}当前生命值，通过该方式减少的生命值达到${up('100%')}时立刻重新部署`,
      eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    },
  },
  {
    key: '478kirara', charId: 'char_478_kirara', name: '绮良', tier: 2,
    bonds: ['higashiShip', 'arcaneShip'],
    template: ['chess_char_2_01_a', 'chess_char_2_01_b'],
    garrison: {
      desc: '<售出时>获得随机一件当前调度中心出现的装备',
      descRaw: '<售出时>获得随机一件当前调度中心出现的装备',
      eventType: 'SERVER_CHESS_SOLD', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    },
    garrisonElite: {
      desc: '<售出时>获得所有当前调度中心出现的装备',
      descRaw: '<售出时>获得所有当前调度中心出现的装备',
      eventType: 'SERVER_CHESS_SOLD', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    },
  },
  {
    key: '369bena', charId: 'char_369_bena', name: '贝娜', tier: 2,
    bonds: ['dreamCastleShip', 'indomShip'],
    template: ['chess_char_2_02_a', 'chess_char_2_02_b'],
    garrison: {
      desc: '<战斗中>自身被击倒或与替身发生替换时使已激活的【梦城堡】【不屈】层数+2（每场战斗至多叠加10层）',
      descRaw: `<战斗中>自身被击倒或与替身发生替换时使已激活的【梦城堡】【不屈】层数${up('+2')}（每场战斗至多叠加10层）`,
      eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    },
    garrisonElite: {
      desc: '<战斗中>自身被击倒或与替身发生替换时使已激活的【梦城堡】【不屈】层数+2（每场战斗至多叠加10层）',
      descRaw: `<战斗中>自身被击倒或与替身发生替换时使已激活的【梦城堡】【不屈】层数${up('+2')}（每场战斗至多叠加10层）`,
      eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    },
  },
];

// 先移除可能残留的同 charId 记录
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
const AFFECTED_BONDS = ['higashiShip', 'indomShip', 'swiftShip', 'raidShip', 'arcaneShip', 'dreamCastleShip'];
for (const bondId of AFFECTED_BONDS) {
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
