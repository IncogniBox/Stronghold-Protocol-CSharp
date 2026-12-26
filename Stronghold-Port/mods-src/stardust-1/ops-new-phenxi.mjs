// mods-src/stardust-1/ops-new-phenxi.mjs
// 重返星尘：新增 菲亚梅塔（2026-12-23）
//   菲亚梅塔 char_300_phenxi 4阶 精准/崩解：
//     <战斗中>开启技能时使已激活的【精准】【崩解】层数+4（每回合至多叠加8层）
//     精锐化：+8（每回合至多叠加16层）
// 用法：node mods-src/stardust-1/ops-new-phenxi.mjs
// 之后运行：node mods-src/stardust-1/align-official-operators.mjs --extra=chess_x_stardust_300phenxi_a,chess_x_stardust_300phenxi_b
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const CONFIG = join(VDIR, 'config.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds'], [GARRISONS, 'garrisons']]) {
  copyFileSync(src, join(process.env.TEMP, `before-phenxi-${name}.json`));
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
    key: '300phenxi', charId: 'char_300_phenxi', name: '菲亚梅塔', tier: 4,
    bonds: ['preciShip', 'quassusShip'],
    template: ['chess_char_4_24_a', 'chess_char_4_24_b'],
    garrison: {
      desc: '<战斗中>开启技能时使已激活的【精准】【崩解】层数+4（每回合至多叠加8层）',
      descRaw: `<战斗中>开启技能时使已激活的【精准】【崩解】层数${up('+4')}（每回合至多叠加8层）`,
      eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    },
    garrisonElite: {
      desc: '<战斗中>开启技能时使已激活的【精准】【崩解】层数+8（每回合至多叠加16层）',
      descRaw: `<战斗中>开启技能时使已激活的【精准】【崩解】层数${up('+8')}（每回合至多叠加16层）`,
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
const AFFECTED_BONDS = ['preciShip', 'quassusShip'];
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
