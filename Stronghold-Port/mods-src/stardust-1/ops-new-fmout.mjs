// mods-src/stardust-1/ops-new-fmout.mjs
// 重返星尘：新增 远山（2026-12-24）
//   远山 char_109_fmout 2阶 调度员：<售出时>【调度员】层数+2（触发2次后升级，至多使层数+8）
// 用法：node mods-src/stardust-1/ops-new-fmout.mjs
// 之后运行：node mods-src/stardust-1/align-official-operators.mjs --extra=chess_x_stardust_109fmout_a,chess_x_stardust_109fmout_b
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const CONFIG = join(VDIR, 'config.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds'], [GARRISONS, 'garrisons']]) {
  copyFileSync(src, join(process.env.TEMP, `before-fmout-${name}.json`));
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

const DESC = '<售出时>【调度员】层数+2（触发2次后升级，至多使层数+8）';
const DESC_RAW = `<售出时>【调度员】层数${up('+2')}（触发2次后升级，至多使层数${up('+8')}）`;
const SPEC = {
  key: '109fmout', charId: 'char_109_fmout', name: '远山', tier: 2,
  bonds: ['traderShip'],
  template: ['chess_char_2_01_a', 'chess_char_2_01_b'],
  garrison: {
    desc: DESC, descRaw: DESC_RAW,
    eventType: 'SERVER_CHESS_SOLD', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
    effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
  },
  garrisonElite: {
    desc: DESC, descRaw: DESC_RAW,
    eventType: 'SERVER_CHESS_SOLD', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
    effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
  },
};

// 清理旧记录
for (const [id, rec] of Object.entries(chess)) {
  if (rec && rec.charId === SPEC.charId && id.startsWith('chess_x_stardust_')) {
    delete chess[id];
    console.log(`- 清理旧记录 ${id}`);
  }
}

const { charId, tier } = SPEC;
const idA = `chess_x_stardust_${SPEC.key}_a`, idB = `chess_x_stardust_${SPEC.key}_b`;
const gidA = `garrison_x_stardust_${SPEC.key}_a`, gidB = `garrison_x_stardust_${SPEC.key}_b`;
const tplA = chess[SPEC.template[0]], tplB = chess[SPEC.template[1]];
if (!tplA || !tplB) throw new Error(`模板缺失 ${SPEC.template.join(',')}`);
const mk = (tpl, golden, id, gid) => {
  const v = clone(tpl);
  Object.assign(v, {
    chessId: id, baseId: idA, goldenId: idB, isGolden: golden,
    tier, visible: true, isHidden: false, isDiy: false, chessType: 'NORMAL',
    identifier: ++maxIdent, shopSortId: ++maxSort,
    charId, name: SPEC.name,
    bonds: SPEC.bonds.slice(),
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
mkGarrison(gidA, idA, SPEC.garrison);
mkGarrison(gidB, idB, SPEC.garrisonElite);
console.log(`+ ${SPEC.name} (${charId}) tier ${tier} → ${idA} / ${idB}  bonds=${SPEC.bonds.join(',')}`);

// 盟约成员同步（只记基础形态 _a）
for (const bondId of ['traderShip']) {
  const bond = bonds[bondId];
  if (!bond) throw new Error(`缺少盟约 ${bondId}`);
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
