// mods-src/stardust-1/add-morphs-chess.mjs
// 莫菲丝（char_4152_morphs）作为 6 阶干员加入星尘商店：
//   盟约：梦城堡 / 维多利亚 / 奥术；
//   特质：<获得时>获得一件「颂乐音符」（a / b 相同）。
// 棋子按 backups.units 的形态数据生成（与 add-operators.mjs 同一套字段），
// 特质走引擎的 SERVER_GAIN_EQUIP（获得时发放指定装备）。
// 用法：node mods-src/stardust-1/add-morphs-chess.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const CONFIG = join(VDIR, 'config.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const BACKUPS = join(VDIR, 'backups.json');
const ITEM = 'chess_item_stardust_musicnote_a';

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const chess = read(CHESS);
const config = read(CONFIG);
const bonds = read(BONDS);
const garrisons = read(GARRISONS);
const backups = read(BACKUPS);

const CHAR = 'char_4152_morphs';
const TIER = 6;
const BOND_LIST = ['dreamCastleShip', 'victoriaShip', 'arcaneShip'];
const shortId = (c) => c.replace(/^char_/, '').replace(/_/g, '');
const base = `chess_x_stardust_${shortId(CHAR)}`;
const idA = base + '_a', idB = base + '_b';
const gidA = `garrison_x_stardust_${shortId(CHAR)}_a`, gidB = `garrison_x_stardust_${shortId(CHAR)}_b`;

if (chess[idA] && chess[idB]) {
  console.log('skip (exists)', idA);
} else {
  const unit = backups.units[CHAR];
  if (!unit) throw new Error('backups.units 缺 ' + CHAR);
  let maxIdent = 0, maxSort = 0;
  for (const v of Object.values(chess)) {
    maxIdent = Math.max(maxIdent, Number(v.identifier) || 0);
    maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
  }
  const econ = (golden) => config.economy.chessStatus[String(TIER)][golden ? 'golden' : 'normal'];
  const formKey = (s) => `${s.phase}/${s.level}/${s.skillLevel}/${s.equipLevel}`;
  const price = (golden) => (config.economy.chessPrice[String(TIER)] || {})[golden ? 'golden' : 'normal'] ?? 4;
  const sell = (golden) => (config.economy.chessSell[String(TIER)] || {})[golden ? 'golden' : 'normal'] ?? 1;

  const build = (golden) => {
    const status = econ(golden);
    const form = unit.forms[formKey(status)];
    if (!form) throw new Error(`${CHAR}: 没有形态 ${formKey(status)}（有 ${Object.keys(unit.forms).join(' / ')}）`);
    const skills = JSON.parse(JSON.stringify(form.skills));
    const a = unit.assets || {};
    return {
      chessId: golden ? idB : idA, baseId: idA, goldenId: idB, isGolden: golden, tier: TIER,
      identifier: ++maxIdent, isHidden: false, isDiy: false, visible: true, chessType: 'PRESET',
      backup: { charId: CHAR, tmplId: null, skillIndex: 0, uniEquipId: null, potRank: 0 },
      shopSortId: ++maxSort, charId: CHAR, name: unit.name, appellation: unit.appellation,
      rarity: unit.rarity, profession: unit.profession, subProfessionId: unit.subProfessionId,
      subProfessionName: unit.subProfessionName, position: unit.position, nationId: unit.nationId ?? null,
      bonds: BOND_LIST.slice(), garrisonIds: [golden ? gidB : gidA],
      price: price(golden), sellPrice: sell(golden),
      upgradeNum: golden ? 0 : (config.economy.mergeCount ?? 3), upgradeChessId: golden ? null : idB,
      status: JSON.parse(JSON.stringify(status)),
      stats: form.stats, immunities: form.immunities,
      rangeId: form.rangeId, rangeGrid: form.rangeGrid,
      dmgType: form.dmgType, attackKind: form.attackKind, projectile: form.projectile,
      canHitFly: form.canHitFly, targetPriority: form.targetPriority,
      trait: form.trait, skill: skills[0], skills, talents: form.talents, tokens: form.tokens,
      module: null,
      assets: {
        avatar: golden ? (a.avatarGolden || a.avatar) : a.avatar,
        portrait: golden ? (a.portraitGolden || a.portrait) : a.portrait,
        spine: a.spine, skillIcon: skills[0].iconId || skills[0].skillId, subProfIcon: a.subProfIcon,
      },
      potDown: form.potDown,
    };
  };

  chess[idA] = build(false);
  chess[idB] = build(true);
  console.log(`+ ${idA} / ${idB} 莫菲丝 tier ${TIER}`);
}

// 特质：获得时发放一件颂乐音符
for (const [gid, owner] of [[gidA, idA], [gidB, idB]]) {
  garrisons[gid] = {
    garrisonId: gid,
    desc: '<获得时>获得一件「颂乐音符」',
    descRaw: '<获得时>获得<@ba.vup>一件</>「颂乐音符」',
    eventType: 'SERVER_GAIN', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
    effectType: 'SERVER_GAIN_EQUIP', effectKey: 'SERVER_GAIN_EQUIP',
    battleRuneKey: null, charLevel: 0,
    bb: { count: 1 }, bbStr: { chess: ITEM }, owners: [owner],
  };
}

// 盟约成员表：把莫菲丝补进她带的每条盟约
for (const bondId of BOND_LIST) {
  const bond = bonds[bondId];
  if (!bond) { console.log('! 缺盟约', bondId); continue; }
  for (const key of ['members', 'visibleMembers']) {
    const list = Array.isArray(bond[key]) ? bond[key] : (bond[key] = []);
    if (!list.includes(idA)) list.push(idA);
  }
}

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(GARRISONS, JSON.stringify(garrisons));
writeFileSync(BONDS, JSON.stringify(bonds));

const dream = bonds.dreamCastleShip;
console.log(`梦城堡成员 ${dream?.members?.length ?? 0}（weight ${dream?.weight}）；仍不足 2 人，抽签保持关闭`);
