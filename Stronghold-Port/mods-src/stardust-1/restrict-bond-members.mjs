// mods-src/stardust-1/restrict-bond-members.mjs
// 按《新增干员》文档收窄六个星尘盟约的成员：文档未提到的干员从对应盟约中移除。
// 用法：node mods-src/stardust-1/restrict-bond-members.mjs && node mods-src/stardust-1/build.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..');
const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BOND_DIR = join(ROOT, 'mods-src', 'stardust-1', 'bonds');

// 文档中的普通（非精锐）棋子 id
const ROSTER = {
  aveMujica: [
    'chess_x_stardust_4182oblvns_a', // 丰川祥子
    'chess_x_stardust_4183mortis_a', // 若叶睦
    'chess_x_stardust_4184dolris_a', // 三角初华
    'chess_x_stardust_4186tmoris_a', // 八幡海铃
    'chess_x_stardust_4185amoris_a', // 祐天寺若麦
  ],
  rimbillitonShip: [
    'chess_x_stardust_4183mortis_a', // 若叶睦
    'chess_x_stardust_340shwaz_a',   // 黑
    'chess_x_stardust_1015aglna2_a', // 予愿安洁莉娜
    'chess_x_stardust_4235thumpy_a', // 珊比
    'chess_x_stardust_4117ray_a',    // 莱伊
    'chess_x_stardust_230savage_a',  // 暴行
    'chess_x_stardust_449glider_a',  // 蜜莓
    'chess_x_stardust_1021kroos2_a', // 寒芒克洛丝
    'chess_char_1_13_a',             // 霜叶
    'chess_char_5_26_a',             // 阿米娅
  ],
  quassusShip: [
    'chess_x_stardust_4185amoris_a', // 祐天寺若麦
    'chess_x_stardust_301cutter_a',  // 刻刀
    'chess_x_stardust_163hpsts_a',   // 火神
    'chess_x_stardust_340shwaz_a',   // 黑
    'chess_x_stardust_311mudrok_a',  // 泥岩
    'chess_x_stardust_2013cerber_a', // 刻俄柏
    'chess_x_stardust_1035wisdel_a', // 维什戴尔
  ],
  provokeShip: [
    'chess_x_stardust_4183mortis_a', // 若叶睦
    'chess_x_stardust_1035wisdel_a', // 维什戴尔
  ],
  columbiaShip: [
    'chess_x_stardust_301cutter_a',  // 刻刀
    'chess_x_stardust_340shwaz_a',   // 黑
    'chess_x_stardust_348ceylon_a',  // 锡兰
    'chess_x_stardust_4229aphris_a', // 谬因
    'chess_x_stardust_214kafka_a',   // 卡夫卡
    'chess_char_2_18_a',             // 星极（0.4.2 轮替后槽位）
    'chess_char_2_22_a',             // 星源（0.4.2 轮替后槽位）
    'chess_char_4_18_a',             // 霍尔海雅
    'chess_char_4_14_a',             // 涤火杰西卡
    'chess_char_5_18_a',             // 溯光星源
  ],
  traderShip: [
    'chess_x_stardust_102texas_a',   // 德克萨斯
    'chess_x_stardust_4019ncdeer_a', // 九色鹿
    'chess_x_stardust_204platnm_a',  // 白金
    'chess_char_5_21_a',             // 可露希尔
    'chess_x_stardust_1052kalts2_a', // 凯尔希·思衡托
  ],
};

const chess = JSON.parse(readFileSync(CHESS, 'utf8'));
const allowedByBond = new Map();
for (const [bondId, ids] of Object.entries(ROSTER)) {
  for (const id of ids) {
    if (!chess[id]) throw new Error(`missing chess record: ${id}`);
    if (chess[id].isGolden) throw new Error(`roster must use normal id: ${id}`);
  }
  allowedByBond.set(bondId, new Set(ids));
}

// 1) 从棋子的 bonds 数组里移除文档未列出的成员（普通 + 精锐）
let removed = 0;
for (const [bondId, allowed] of allowedByBond) {
  for (const rec of Object.values(chess)) {
    if (!rec || !Array.isArray(rec.bonds) || !rec.bonds.includes(bondId)) continue;
    const base = rec.isGolden ? (rec.baseId || rec.chessId.replace(/_b$/, '_a')) : rec.chessId;
    if (allowed.has(base)) continue;
    rec.bonds = rec.bonds.filter((b) => b !== bondId);
    removed++;
  }
}

// 2) 六个盟约改为显式成员表，build.mjs 不再按 nationId 自动补人
for (const [bondId, allowed] of allowedByBond) {
  const file = join(BOND_DIR, `${bondId}.json`);
  const mod = JSON.parse(readFileSync(file, 'utf8'));
  mod.members = { mode: 'explicit', ids: [...allowed] };
  writeFileSync(file, JSON.stringify(mod, null, 2) + '\n');
}

writeFileSync(CHESS, JSON.stringify(chess));
console.log(`removed ${removed} bond entries; rosters written`);
for (const [bondId, ids] of Object.entries(ROSTER)) console.log(` ${bondId}: ${ids.length}`);
