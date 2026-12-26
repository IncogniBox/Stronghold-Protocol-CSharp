// mods-src/stardust-1/adjust-vulcan.mjs
// 重返星尘（2026-12-25）：火神（char_163_hpsts，chess_x_stardust_163hpsts_a / _b）调整
//   2 阶；盟约改为 不屈（indomShip）
//   特质：<进入休整期时>身后一格干员每携带1件装备使其已激活的盟约层数+2（精锐 +4）
// 行为实现见 C# StardustBondsMeta.VulcanPrepStart / VulcanEffect。
// 用法：node mods-src/stardust-1/adjust-vulcan.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds'], [GARRISONS, 'garrisons']]) {
  copyFileSync(src, join(process.env.TEMP, `before-vulcan-${name}.json`));
}

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const chess = read(CHESS);
const bonds = read(BONDS);
const garrisons = read(GARRISONS);

const up = (s) => `<@ba.vup>${s}</>`;
const NEW_BONDS = ['indomShip'];

const targets = Object.entries(chess).filter(([, r]) => r && r.charId === 'char_163_hpsts');
if (targets.length === 0) throw new Error('没有找到火神记录');

for (const [id, rec] of targets) {
  rec.tier = 2;
  rec.bonds = NEW_BONDS.slice();
  const golden = !!rec.isGolden;
  const gid = `garrison_x_stardust_163hpsts_${golden ? 'b' : 'a'}`;
  rec.garrisonIds = [gid];
  const n = golden ? 4 : 2;
  garrisons[gid] = {
    garrisonId: gid,
    desc: `<进入休整期时>身后一格干员每携带1件装备使其已激活的盟约层数+${n}`,
    descRaw: `<进入休整期时>身后一格干员每携带1件装备使其已激活的盟约层数${up('+' + n)}`,
    eventType: 'SERVER_PREP_START',
    eventTypeDesc: '持续叠加',
    eventTypeIcon: 'icon_bond',
    effectType: 'STARDUST_DOC_TRAIT',
    effectKey: 'STARDUST_DOC_TRAIT',
    battleRuneKey: null,
    charLevel: 0,
    bb: { count: n },
    bbStr: { garrison_key: gid },
    owners: [id],
  };
  console.log(`= ${id} ${rec.name} tier=${rec.tier} bonds=${rec.bonds.join(',')} garrison=${gid} +${n}`);
}

// 盟约成员同步（只记基础形态 _a）
for (const bondId of ['quassusShip', 'steadShip', 'indomShip']) {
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
