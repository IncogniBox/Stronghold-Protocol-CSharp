// mods-src/stardust-1/ops-remove-beagle-qingzhi.mjs
// 重返星尘：移除 米格鲁 / 青枳，并把「无畏米格鲁」的特质改为青枳原特质（2026-12-23）
//   移除 米格鲁 chess_x_stardust_122beagle_a/b（char_122_beagle）
//   移除 青枳   chess_char_3_26_a/b（char_488_buildr）及其 garrison_207_a/b
//   无畏米格鲁 chess_x_stardust_beagle2_a/b 新增特质：
//     <进入休整期时>使自身及身后一格干员已激活的盟约层数+3（精锐+6）
// 用法：node mods-src/stardust-1/ops-remove-beagle-qingzhi.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds'], [GARRISONS, 'garrisons']]) {
  copyFileSync(src, join(process.env.TEMP, `before-remove-beagle-qingzhi-${name}.json`));
}

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const chess = read(CHESS);
const bonds = read(BONDS);
const garrisons = read(GARRISONS);

// ---- 移除 米格鲁 / 青枳 ----
const REMOVE_CHESS = [
  'chess_x_stardust_122beagle_a', 'chess_x_stardust_122beagle_b',
  'chess_char_3_26_a', 'chess_char_3_26_b',
];
for (const id of REMOVE_CHESS) {
  if (chess[id]) { delete chess[id]; console.log(`- 移除棋子 ${id}`); }
}

// 青枳原特质（garrison_207）移交无畏米格鲁：先按原数据克隆，再删除旧条目
const OLD_A = garrisons.garrison_207_a;
const OLD_B = garrisons.garrison_207_b;
if (!OLD_A || !OLD_B) throw new Error('garrison_207_a/b 缺失');

const mkTrait = (old, gid, owner, n) => ({
  garrisonId: gid,
  desc: `<进入休整期时>使自身及身后一格干员已激活的盟约层数+${n}`,
  descRaw: `<进入休整期时>使自身及身后一格干员已激活的盟约层数<@ba.vup>+${n}</>`,
  eventType: old.eventType,
  eventTypeDesc: old.eventTypeDesc,
  eventTypeIcon: old.eventTypeIcon,
  effectType: old.effectType,
  effectKey: old.effectKey,
  battleRuneKey: old.battleRuneKey ?? null,
  charLevel: 0,
  bb: { count: n },
  bbStr: { dir: 'behind', conditionkey: 'character_target_inboard' },
  owners: [owner],
});

garrisons.garrison_x_stardust_beagle2_a = mkTrait(OLD_A, 'garrison_x_stardust_beagle2_a', 'chess_x_stardust_beagle2_a', 3);
garrisons.garrison_x_stardust_beagle2_b = mkTrait(OLD_B, 'garrison_x_stardust_beagle2_b', 'chess_x_stardust_beagle2_b', 6);
console.log('+ 新增 garrison_x_stardust_beagle2_a/b（<进入休整期时>自身及身后一格已激活盟约层数 +3/+6）');
delete garrisons.garrison_207_a;
delete garrisons.garrison_207_b;
console.log('- 移除 garrison_207_a/b');

// ---- 无畏米格鲁挂上特质 ----
for (const [id, gid] of [['chess_x_stardust_beagle2_a', 'garrison_x_stardust_beagle2_a'], ['chess_x_stardust_beagle2_b', 'garrison_x_stardust_beagle2_b']]) {
  const rec = chess[id];
  if (!rec) throw new Error(`缺少 ${id}`);
  rec.garrisonIds = [gid];
  console.log(`= ${id} garrisonIds -> [${gid}]`);
}

// ---- 从盟约成员里清掉被移除的棋子 ----
const removed = new Set(REMOVE_CHESS);
let cleaned = 0;
const cleanList = (list) => {
  if (!Array.isArray(list)) return list;
  const before = list.length;
  const out = list.filter((x) => !removed.has(x));
  cleaned += before - out.length;
  return out;
};
for (const b of Object.values(bonds)) {
  if (!b || typeof b !== 'object') continue;
  if (b.members) b.members = cleanList(b.members);
  if (b.visibleMembers) b.visibleMembers = cleanList(b.visibleMembers);
}
console.log(`- 盟约成员清理 ${cleaned} 项`);

write(CHESS, chess);
write(BONDS, bonds);
write(GARRISONS, garrisons);
console.log('done');
