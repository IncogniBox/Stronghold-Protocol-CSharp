// mods-src/stardust-1/add-kalts2.mjs
// 2026-12-11：新增干员 凯尔希·思衡托（char_1052_kalts2）
//   5 阶；盟约：调度员；特质：复制身前一格“售出时”特质，并在进入休整期时触发 1/2 次。
//   数据源：data/backups.json 的形态（2/1/4/0、2/60/7/1）。
// 用法：node mods-src/stardust-1/add-kalts2.mjs && node mods-src/stardust-1/build.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const CONFIG = join(VDIR, 'config.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const BACKUPS = join(APP, 'data', 'backups.json');
const TRADER = join(import.meta.dirname, 'bonds', 'traderShip.json');

const CHAR = 'char_1052_kalts2';
const idA = 'chess_x_stardust_1052kalts2_a';
const idB = 'chess_x_stardust_1052kalts2_b';
const TIER = 5;

const chess = JSON.parse(readFileSync(CHESS, 'utf8'));
const config = JSON.parse(readFileSync(CONFIG, 'utf8'));
const garrisons = JSON.parse(readFileSync(GARRISONS, 'utf8'));
const backups = JSON.parse(readFileSync(BACKUPS, 'utf8'));
const clone = (v) => JSON.parse(JSON.stringify(v));

const unit = backups.units[CHAR];
if (!unit) throw new Error('backups 里没有 ' + CHAR);

let maxIdentifier = 0, maxSort = 0;
for (const v of Object.values(chess)) {
  maxIdentifier = Math.max(maxIdentifier, Number(v.identifier) || 0);
  maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
}

const DESC = {
  a: '身前一格干员若为“售出时”特质，本干员的特质与其相同且在进入休整期时触发一次',
  b: '身前一格干员若为“售出时”特质，本干员的特质与其相同且在进入休整期时触发两次',
};
const gid = { a: 'garrison_x_stardust_1052kalts2_a', b: 'garrison_x_stardust_1052kalts2_b' };
for (const k of ['a', 'b']) {
  garrisons[gid[k]] = {
    garrisonId: gid[k],
    desc: DESC[k],
    descRaw: DESC[k],
    eventType: 'SERVER_PREP_START',
    eventTypeDesc: '整备能力',
    eventTypeIcon: 'icon_gold',
    effectType: 'STARDUST_DOC_TRAIT',
    effectKey: 'STARDUST_DOC_TRAIT',
    battleRuneKey: null,
    charLevel: 0,
    bb: {},
    bbStr: { garrison_key: gid[k] },
    owners: [k === 'a' ? idA : idB],
  };
}

function build(isGold, identifier, sort) {
  const formKey = isGold ? '2/60/7/1' : '2/1/4/0';
  const form = unit.forms[formKey];
  if (!form) throw new Error(`${CHAR}: 缺形态 ${formKey}`);
  const st = config.economy.chessStatus[String(TIER)][isGold ? 'golden' : 'normal'];
  const a = unit.assets || {};
  const skills = clone(form.skills);
  const skill = skills[0];
  return {
    chessId: isGold ? idB : idA,
    baseId: idA,
    goldenId: idB,
    isGolden: isGold,
    tier: TIER,
    identifier,
    isHidden: false,
    isDiy: false,
    visible: true,
    chessType: 'PRESET',
    backup: { charId: CHAR, tmplId: null, skillIndex: 0, uniEquipId: null, potRank: 0 },
    shopSortId: sort,
    charId: CHAR,
    name: unit.name,
    appellation: unit.appellation,
    rarity: unit.rarity,
    profession: unit.profession,
    subProfessionId: unit.subProfessionId,
    subProfessionName: unit.subProfessionName,
    position: unit.position,
    nationId: unit.nationId ?? null,
    bonds: ['traderShip'],
    garrisonIds: [isGold ? gid.b : gid.a],
    price: config.economy.chessPrice[String(TIER)][isGold ? 'golden' : 'normal'],
    sellPrice: config.economy.chessSell[String(TIER)][isGold ? 'golden' : 'normal'],
    upgradeNum: isGold ? 0 : (config.economy.mergeCount ?? 3),
    upgradeChessId: isGold ? null : idB,
    status: { phase: st.phase, level: st.level, skillLevel: st.skillLevel, equipLevel: st.equipLevel },
    stats: clone(form.stats),
    immunities: clone(form.immunities),
    rangeId: form.rangeId,
    rangeGrid: clone(form.rangeGrid),
    dmgType: form.dmgType,
    attackKind: form.attackKind,
    projectile: form.projectile,
    canHitFly: form.canHitFly,
    targetPriority: form.targetPriority,
    trait: clone(form.trait),
    skill,
    talents: clone(form.talents),
    tokens: clone(form.tokens),
    module: form.module ?? null,
    assets: {
      avatar: isGold ? (a.avatarGolden || a.avatar) : a.avatar,
      portrait: isGold ? (a.portraitGolden || a.portrait) : a.portrait,
      spine: a.spine,
      skillIcon: skill.iconId || skill.skillId,
      subProfIcon: a.subProfIcon,
    },
    skills,
    potDown: clone(form.potDown),
  };
}

const report = [];
for (const isGold of [false, true]) {
  const id = isGold ? idB : idA;
  if (chess[id]) { report.push(`exists ${id}`); continue; }
  const rec = build(isGold, ++maxIdentifier, ++maxSort);
  chess[id] = rec;
  report.push(`${id} ${rec.name} tier=${rec.tier} bonds=${rec.bonds.join(',')} garrison=${rec.garrisonIds.join(',')}`);
}

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(GARRISONS, JSON.stringify(garrisons));

// 调度员成员表。
const mod = JSON.parse(readFileSync(TRADER, 'utf8'));
mod.members = mod.members || {};
mod.members.ids = mod.members.ids || [];
if (!mod.members.ids.includes(idA)) mod.members.ids.push(idA);
writeFileSync(TRADER, JSON.stringify(mod, null, 2) + '\n');

console.log(report.join('\n'));
console.log('traderShip ids: ' + mod.members.ids.join(','));
