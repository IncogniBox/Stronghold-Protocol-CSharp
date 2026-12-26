// 重返星尘：伊比利亚盟约相关干员批量改动（2026-12-22）
//   蓝毒：2阶，伊比利亚/激发，每 3 层伊比利亚+激发攻击力 +1%/+2%
//   深靛：1阶，伊比利亚，售出时获得 1/2 次免费刷新（伊比利亚 ≥50 层时翻倍为 2/4）
//   旅骨：3阶，伊比利亚/精准，休整期结束自身与身前一格按售出价格叠层（精锐 2 倍；身前一格为伊比利亚额外 +1/+2）
//   瑰盐 → 德·托莱多：2阶，伊比利亚/助力，进入休整期时身前一格干员售出价格 +1/+2（同一干员至多 +3/+6）
//   海沫：3阶，伊比利亚/灵巧，休整期结束自身售出价格 +1/+2（至多 +3/+7）
//   流明：3阶，伊比利亚/聚合，战斗结束每存活一名我方干员 +1/+2，伊比利亚存活额外 +1/+2
//   艾丽妮：4阶，伊比利亚/崩解/独行，每 3 层伊比利亚+崩解攻击力 +1%/+2%
// 用法：node mods-src/stardust-1/iberia-batch.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const CONFIG = join(VDIR, 'config.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds'], [GARRISONS, 'garrisons']]) {
  copyFileSync(src, join(process.env.TEMP, `before-iberia-${name}.json`));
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

// 1) 蓝毒：每 3 层伊比利亚+激发攻击力 +1%/+2%
for (const golden of [false, true]) {
  const suffix = golden ? 'b' : 'a';
  const rec = chess[`chess_char_2_02_${suffix}`];
  rec.bonds = ['iberiaShip', 'provokeShip'];
  const gid = `garrison_26_${suffix}`;
  const pct = golden ? 2 : 1;
  updateGarrison(gid, rec.chessId, {
    desc: `<战斗中>【伊比利亚】【激发】每叠加3层，本干员攻击力+${pct}%`,
    descRaw: `<战斗中>【伊比利亚】【激发】每叠加${up('3')}层，本干员攻击力${up(`+${pct}%`)}`,
    eventType: 'IN_BATTLE', eventTypeDesc: '作战能力', eventTypeIcon: 'icon_battle',
    effectType: 'GAIN_BUFF', effectKey: 'act1autochess_gar_eff_attrByBond',
    battleRuneKey: 'env_gbuff_new_with_verify',
    bb: { divide_num: 3, atk: pct / 100 },
    bbStr: { key: 'act1autochess_gar_eff_attrByBond', garrison_key: gid, bond_id: 'iberiaShip,provokeShip' },
  });
  console.log(`~ 蓝毒 ${rec.chessId} bonds=${rec.bonds.join(',')} atk=${pct}%`);
}

// 2) 深靛：售出时获得 1/2 次免费刷新（伊比利亚 ≥50 层时翻倍）
for (const golden of [false, true]) {
  const suffix = golden ? 'b' : 'a';
  const rec = chess[`chess_char_1_08_${suffix}`];
  const gid = `garrison_107_${suffix}`;
  const n = golden ? 2 : 1;
  updateGarrison(gid, rec.chessId, {
    desc: `<售出时>获得${n}次免费刷新（伊比利亚层数达到50层时升级为获得${n * 2}次免费刷新）`,
    descRaw: `<售出时>获得${up(String(n))}次免费刷新（伊比利亚层数达到${up('50')}层时升级为获得${up(String(n * 2))}次免费刷新）`,
    eventType: 'SERVER_CHESS_SOLD', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
    effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    bb: { free_refresh: n, threshold: 50, upgrade_mult: 2 },
    bbStr: { garrison_key: gid, bond: 'iberiaShip' },
  });
  console.log(`~ 深靛 ${rec.chessId} refresh=${n}`);
}

// 3) 旅骨：自身及身前一格按售出价格叠层，身前一格为伊比利亚额外 +1/+2
for (const golden of [false, true]) {
  const suffix = golden ? 'b' : 'a';
  const rec = chess[`chess_char_3_05_${suffix}`];
  const gid = `garrison_28_${suffix}`;
  const multi = golden ? 2 : 1;
  const bonus = golden ? 2 : 1;
  updateGarrison(gid, rec.chessId, {
    desc: `<休整期结束时>使自身及身前一格干员已激活的盟约叠加等同于其售出价格${multi === 2 ? '2倍' : ''}的层数（若身前一格干员为【伊比利亚】干员，叠加时额外+${bonus}）`,
    descRaw: `<休整期结束时>使自身及身前一格干员已激活的盟约叠加等同于其售出价格${multi === 2 ? up('2') + '倍' : ''}的层数（若身前一格干员为【伊比利亚】干员，叠加时额外${up(`+${bonus}`)}）`,
    eventType: 'SERVER_PREP_FIN', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
    effectType: 'SERVER_ADD_BOND_POSITION_COUNT_SELL_PRICE', effectKey: 'SERVER_ADD_BOND_POSITION_COUNT_SELL_PRICE',
    bb: { count: 1, multi, bonus },
    bbStr: { dir: 'front', bonus_bond: 'iberiaShip', conditionkey: 'character_target_inboard' },
  });
  console.log(`~ 旅骨 ${rec.chessId} multi=${multi} bonus=${bonus}`);
}

// 4) 瑰盐 → 德·托莱多：进入休整期时身前一格干员售出价格 +1/+2（同一干员至多 +3/+6）
const toledo = replaceOperator('chess_char_2_19', {
  charId: 'char_393_toledo', name: '德·托莱多', tier: 2,
  bonds: ['iberiaShip', 'deputShip'],
  gidA: 'garrison_x_stardust_393toledo_a', gidB: 'garrison_x_stardust_393toledo_b',
});
for (const golden of [false, true]) {
  const n = golden ? 2 : 1;
  const cap = golden ? 6 : 3;
  const gid = golden ? toledo.gidB : toledo.gidA;
  const desc = `<进入休整期时>身前一格干员的售出价格+${n}（该效果对同一干员至多+${cap}售出价格）`;
  const descRaw = `<进入休整期时>身前一格干员的售出价格${up(`+${n}`)}（该效果对同一干员至多${up(`+${cap}`)}售出价格）`;
  mkGarrison(gid, golden ? toledo.idB : toledo.idA, {
    desc, descRaw,
    eventType: 'SERVER_PREP_START', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
    effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    bb: { count: n, max: cap },
    bbStr: { garrison_key: gid },
  });
}

// 5) 海沫：休整期结束自身售出价格 +1/+2（至多 +3/+7）
for (const golden of [false, true]) {
  const suffix = golden ? 'b' : 'a';
  const rec = chess[`chess_char_3_04_${suffix}`];
  const gid = `garrison_27_${suffix}`;
  const n = golden ? 2 : 1;
  const cap = golden ? 7 : 3;
  updateGarrison(gid, rec.chessId, {
    desc: `<休整期结束时>自身售出价格+${n}（该效果至多使自身售出价格+${cap}）`,
    descRaw: `<休整期结束时>自身售出价格${up(`+${n}`)}（该效果至多使自身售出价格${up(`+${cap}`)}）`,
    eventType: 'SERVER_PREP_FIN', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
    effectType: 'SERVER_SELF_SELL_PRICE_DELTA', effectKey: 'SERVER_SELF_SELL_PRICE_DELTA',
    bb: { count: n, max: cap },
    bbStr: { conditionkey: 'character_target_inboard' },
  });
  console.log(`~ 海沫 ${rec.chessId} +${n} max +${cap}`);
}

// 6) 流明：3阶；战斗结束每存活一名我方干员 +1/+2，伊比利亚存活额外 +1/+2
for (const golden of [false, true]) {
  const suffix = golden ? 'b' : 'a';
  const rec = chess[`chess_char_4_06_${suffix}`];
  applyTier(rec, 3, golden);
  const gid = `garrison_31_${suffix}`;
  const n = golden ? 2 : 1;
  updateGarrison(gid, rec.chessId, {
    desc: `<战斗结束时>每有一名存活的我方干员，使已激活的【伊比利亚】【聚合】层数+${n}（若存活干员为【伊比利亚】干员则使获得的层数额外+${n}）`,
    descRaw: `<战斗结束时>每有一名存活的我方干员，使已激活的【伊比利亚】【聚合】层数${up(`+${n}`)}（若存活干员为【伊比利亚】干员则使获得的层数额外${up(`+${n}`)}）`,
    eventType: 'SERVER_BATTLE_FIN', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
    effectType: 'SERVER_ADD_ACTIVATED_BOND_BY_ALIVE_CHAR', effectKey: 'SERVER_ADD_ACTIVATED_BOND_BY_ALIVE_CHAR',
    bb: { count: n, extra_count: n },
    bbStr: { bond: 'iberiaShip,docShip', extra_bond: 'iberiaShip', conditionkey: 'character_target_inboard' },
  });
  console.log(`~ 流明 ${rec.chessId} tier=${rec.tier} +${n}`);
}

// 7) 艾丽妮：4阶，伊比利亚/崩解/独行，每 3 层伊比利亚+崩解攻击力 +1%/+2%
for (const golden of [false, true]) {
  const suffix = golden ? 'b' : 'a';
  const rec = chess[`chess_char_5_03_${suffix}`];
  applyTier(rec, 4, golden);
  rec.bonds = ['iberiaShip', 'quassusShip', 'soloShip'];
  const gid = `garrison_167_${suffix}`;
  const pct = golden ? 2 : 1;
  updateGarrison(gid, rec.chessId, {
    desc: `<战斗中>【伊比利亚】【崩解】每叠加3层，本干员攻击力+${pct}%`,
    descRaw: `<战斗中>【伊比利亚】【崩解】每叠加${up('3')}层，本干员攻击力${up(`+${pct}%`)}`,
    eventType: 'IN_BATTLE', eventTypeDesc: '作战能力', eventTypeIcon: 'icon_battle',
    effectType: 'GAIN_BUFF', effectKey: 'act1autochess_gar_eff_attrByBond',
    battleRuneKey: 'env_gbuff_new_with_verify',
    bb: { divide_num: 3, atk: pct / 100 },
    bbStr: { key: 'act1autochess_gar_eff_attrByBond', garrison_key: gid, bond_id: 'iberiaShip,quassusShip' },
  });
  console.log(`~ 艾丽妮 ${rec.chessId} tier=${rec.tier} bonds=${rec.bonds.join(',')} atk=${pct}%`);
}

// 8) 盟约成员同步
const AFFECTED_BONDS = [
  'iberiaShip', 'provokeShip', 'preciShip', 'skillfulShip', 'docShip', 'quassusShip', 'soloShip', 'deputShip',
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
