// mods-src/stardust-1/add-operators.mjs
// 第一批：把本机已齐全的 7 名干员组合成星尘版本的 chess 记录。
// 数据来源：data/backups.json（形态/技能/天赋）+ data/versions/stardust-1/config.json（阶级经济）。
// 用法：node mods-src/stardust-1/add-operators.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BACKUPS = join(APP, 'data', 'backups.json');
const CONFIG = join(VDIR, 'config.json');

const chess = JSON.parse(readFileSync(CHESS, 'utf8'));
const backups = JSON.parse(readFileSync(BACKUPS, 'utf8'));
const config = JSON.parse(readFileSync(CONFIG, 'utf8'));

const specs = [
  { charId: 'char_340_shwaz', tier: 4, bonds: ['columbiaShip', 'rimbillitonShip', 'quassusShip'] },
  { charId: 'char_2013_cerber', tier: 5, bonds: ['quassusShip', 'preciShip'] },
  { charId: 'char_1035_wisdel', tier: 6, bonds: ['quassusShip', 'provokeShip'] },
  { charId: 'char_1015_aglna2', tier: 6, bonds: ['siracusaShip', 'rimbillitonShip', 'skillfulShip'] },
  { charId: 'char_4235_thumpy', tier: 5, bonds: ['rimbillitonShip', 'steadShip'] },
  { charId: 'char_4117_ray', tier: 4, bonds: ['rimbillitonShip', 'swiftShip'] },
  { charId: 'char_4229_aphris', tier: 6, bonds: ['columbiaShip', 'arcaneShip'] },
];

let maxIdentifier = 0, maxSort = 0;
for (const v of Object.values(chess)) {
  maxIdentifier = Math.max(maxIdentifier, Number(v.identifier) || 0);
  maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
}

const shortId = (charId) => charId.replace(/^char_/, '').replace(/_/g, '');
const money = (tier, which) => (config.economy.chessPrice[String(tier)] || {})[which] ?? 3;
const sell = (tier, which) => (config.economy.chessSell[String(tier)] || {})[which] ?? 1;
const econStatus = (tier, which) => {
  const s = config.economy.chessStatus[String(tier)][which];
  return { phase: s.phase, level: s.level, skillLevel: s.skillLevel, equipLevel: s.equipLevel };
};

function formKey(status) {
  return `${status.phase}/${status.level}/${status.skillLevel}/${status.equipLevel}`;
}

function build(charId, tier, bonds, golden, ident, sort) {
  const unit = backups.units[charId];
  if (!unit) throw new Error('no backup unit ' + charId);
  const status = econStatus(tier, golden ? 'golden' : 'normal');
  const key = formKey(status);
  const form = unit.forms[key];
  if (!form) throw new Error(`${charId}: no form ${key} (have ${Object.keys(unit.forms).join(', ')})`);

  const skills = JSON.parse(JSON.stringify(form.skills));
  const skillIndex = 0;
  const skill = skills[skillIndex];
  if (!skill) throw new Error(charId + ': no skills');

  const a = unit.assets || {};
  const assets = {
    avatar: golden ? (a.avatarGolden || a.avatar) : a.avatar,
    portrait: golden ? (a.portraitGolden || a.portrait) : a.portrait,
    spine: a.spine,
    skillIcon: skill.iconId || skill.skillId,
    subProfIcon: a.subProfIcon,
  };

  const base = `chess_x_stardust_${shortId(charId)}`;
  const id = golden ? base + '_b' : base + '_a';
  const baseId = base + '_a';
  const goldenId = base + '_b';

  return {
    chessId: id,
    baseId,
    goldenId,
    isGolden: golden,
    tier,
    identifier: ident,
    isHidden: false,
    isDiy: false,
    visible: true,
    chessType: 'PRESET',
    backup: { charId, tmplId: null, skillIndex, uniEquipId: null, potRank: 0 },
    shopSortId: sort,
    charId,
    name: unit.name,
    appellation: unit.appellation,
    rarity: unit.rarity,
    profession: unit.profession,
    subProfessionId: unit.subProfessionId,
    subProfessionName: unit.subProfessionName,
    position: unit.position,
    nationId: unit.nationId ?? null,
    bonds: bonds.slice(),
    garrisonIds: [],
    price: money(tier, golden ? 'golden' : 'normal'),
    sellPrice: sell(tier, golden ? 'golden' : 'normal'),
    upgradeNum: golden ? 0 : (config.economy.mergeCount ?? 3),
    upgradeChessId: golden ? null : goldenId,
    status: JSON.parse(JSON.stringify(status)),
    stats: form.stats,
    immunities: form.immunities,
    rangeId: form.rangeId,
    rangeGrid: form.rangeGrid,
    dmgType: form.dmgType,
    attackKind: form.attackKind,
    projectile: form.projectile,
    canHitFly: form.canHitFly,
    targetPriority: form.targetPriority,
    trait: form.trait,
    skill,
    talents: form.talents,
    tokens: form.tokens,
    module: null,
    assets,
    skills,
    potDown: form.potDown,
  };
}

const added = [];
let ident = maxIdentifier, sort = maxSort;
for (const s of specs) {
  const base = `chess_x_stardust_${shortId(s.charId)}`;
  if (chess[base + '_a'] || chess[base + '_b']) { console.log('skip (exists)', base); continue; }
  const n = build(s.charId, s.tier, s.bonds, false, ++ident, ++sort);
  const g = build(s.charId, s.tier, s.bonds, true, ++ident, sort);
  chess[n.chessId] = n;
  chess[g.chessId] = g;
  added.push(`${n.chessId} ${n.name} tier=${s.tier} bonds=${s.bonds.join(',')}`);
}

writeFileSync(CHESS, JSON.stringify(chess));
console.log(added.join('\n'));
console.log(`added ${added.length} pairs`);
