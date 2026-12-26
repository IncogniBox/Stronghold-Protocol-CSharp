// mods-src/stardust-1/update-pine-traits.mjs
// 重返星尘：调整【红松骑士团】两名干员的特质
//   1) 焰尾（5 阶，红松骑士团/卡西米尔/迅捷）：
//      <休整期结束时>整备区每有一名干员，使已激活的【红松骑士团】【卡西米尔】层数+2，【迅捷】层数+1（精锐 +2）
//      → 合并为单条 SERVER_ADD_MULTIPLE_BOND 特质（整备区人数 × 每条盟约对应加层）。
//   2) 野鬃（1 阶，红松骑士团/卡西米尔/助力）：
//      <战斗中>部署时使已激活的【红松骑士团】【卡西米尔】层数+1（每回合至多叠加2层；精锐 +2/4）
//      → garrison_68 的 bond_id 扩展为 pineShip,kazimierzShip（逗号分隔双盟约）。
// 用法：node mods-src/stardust-1/update-pine-traits.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = join('D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1');
const CHESS = join(VDIR, 'chess.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const chess = JSON.parse(readFileSync(CHESS, 'utf8').replace(/^\uFEFF/, ''));
const garrisons = JSON.parse(readFileSync(GARRISONS, 'utf8').replace(/^\uFEFF/, ''));

// ---- 焰尾 ----
const FLAM_IDS = ['chess_char_5_24_a', 'chess_char_5_24_b'];
for (const id of FLAM_IDS) {
  const c = chess[id];
  if (!c) { console.error('缺少', id); process.exit(1); }
  c.tier = 5;
  c.bonds = ['pineShip', 'kazimierzShip', 'swiftShip'];
  c.garrisonIds = [id.endsWith('_b') ? 'garrison_100_b' : 'garrison_100_a'];
}
for (const [gid, elite] of [['garrison_100_a', false], ['garrison_100_b', true]]) {
  const g = garrisons[gid];
  if (!g) { console.error('缺少', gid); process.exit(1); }
  g.desc = `<休整期结束时>整备区每有一名干员，使已激活的【红松骑士团】【卡西米尔】层数+2，【迅捷】层数+${elite ? 2 : 1}`;
  g.descRaw = `<休整期结束时>整备区每有一名干员，使已激活的【红松骑士团】【卡西米尔】层数<@ba.vup>+2</>，【迅捷】层数<@ba.vup>+${elite ? 2 : 1}</>`;
  g.eventType = 'SERVER_PREP_FIN';
  g.effectType = 'SERVER_ADD_MULTIPLE_BOND';
  g.effectKey = 'SERVER_ADD_MULTIPLE_BOND';
  g.bb = {};
  g.bbStr = {
    add_method: 'hand_count',
    bond: 'pineShip,kazimierzShip,swiftShip',
    count: elite ? '2,2,2' : '2,2,1',
    conditionkey: 'character_target_inboard',
  };
  console.log(`~ ${gid} ${elite ? '精锐' : '普通'}: ${g.desc}`);
}

// ---- 野鬃 ----
const WILD_IDS = ['chess_char_1_04_a', 'chess_char_1_04_b'];
for (const id of WILD_IDS) {
  const c = chess[id];
  if (!c) { console.error('缺少', id); process.exit(1); }
  c.tier = 1;
  c.bonds = ['pineShip', 'kazimierzShip', 'deputShip'];
  if (!c.garrisonIds?.includes(id.endsWith('_b') ? 'garrison_68_b' : 'garrison_68_a')) {
    c.garrisonIds = [id.endsWith('_b') ? 'garrison_68_b' : 'garrison_68_a'];
  }
}
for (const [gid, elite] of [['garrison_68_a', false], ['garrison_68_b', true]]) {
  const g = garrisons[gid];
  if (!g) { console.error('缺少', gid); process.exit(1); }
  const add = elite ? 2 : 1;
  const cap = elite ? 4 : 2;
  g.desc = `<战斗中>部署时使已激活的【红松骑士团】【卡西米尔】层数+${add}（每回合至多叠加${cap}层）`;
  g.descRaw = `<战斗中>部署时使已激活的【红松骑士团】【卡西米尔】层数<@ba.vup>+${add}</>（每回合至多叠加${cap}层）`;
  g.bb = { ...(g.bb || {}), bond_add_count: add, max_add_count_per_battle: cap };
  g.bbStr = { ...(g.bbStr || {}), bond_id: 'pineShip,kazimierzShip' };
  console.log(`~ ${gid} ${elite ? '精锐' : '普通'}: ${g.desc}`);
}

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(GARRISONS, JSON.stringify(garrisons));
console.log('done');
