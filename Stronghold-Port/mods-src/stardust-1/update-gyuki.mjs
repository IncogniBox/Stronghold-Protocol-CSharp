// mods-src/stardust-1/update-gyuki.mjs
// 重返星尘：缠丸调整为 1 阶【东】干员：
//   · 盟约只保留【东】（从【不屈】移除，并同步 bonds.json 成员表）
//   · 普通 / 精锐售出价格均为 0
//   · 特质文案补上「售出价格为0；」
// 玩法（<售出时>与调度中心随机一名干员交换；精锐优先【东】）已在 StardustBondsMeta.GYUKI 分支实现。
// 用法：node mods-src/stardust-1/update-gyuki.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const CHESS = join(VDIR, 'chess.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const BONDS = join(VDIR, 'bonds.json');
const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));

const chess = read(CHESS);
const garrisons = read(GARRISONS);
const bonds = read(BONDS);
const NORMAL = 'chess_x_stardust_289gyuki_a';
const ELITE = 'chess_x_stardust_289gyuki_b';

for (const id of [NORMAL, ELITE]) {
  const rec = chess[id];
  if (!rec) { console.error(`缺少 ${id}`); process.exit(1); }
  rec.tier = 1;
  rec.bonds = ['higashiShip'];
  rec.sellPrice = 0;
  console.log(`~ ${id} ${rec.name}: tier=${rec.tier} bonds=${rec.bonds.join('/')} sellPrice=${rec.sellPrice}`);
}

const TEXTS = {
  garrison_x_stardust_289gyuki_a: {
    desc: '售出价格为0；<售出时>与调度中心中随机一名干员交换（每回合仅一次）',
    descRaw: '售出价格为0；<售出时>与调度中心中随机一名干员交换（每回合仅一次）',
  },
  garrison_x_stardust_289gyuki_b: {
    desc: '售出价格为0；<售出时>与调度中心中随机一名干员交换（每回合仅一次；优先交换【东】盟约干员）',
    descRaw: '售出价格为0；<售出时>与调度中心中随机一名干员交换（每回合仅一次；优先交换【东】盟约干员）',
  },
};
for (const [gid, text] of Object.entries(TEXTS)) {
  const g = garrisons[gid];
  if (!g) { console.error(`缺少 ${gid}`); process.exit(1); }
  g.desc = text.desc;
  g.descRaw = text.descRaw;
  console.log(`~ ${gid}: ${text.desc}`);
}

for (const bid of ['higashiShip', 'indomShip']) {
  const b = bonds[bid];
  if (!b) continue;
  for (const key of ['members', 'visibleMembers']) {
    if (!Array.isArray(b[key])) b[key] = [];
    const has = b[key].includes(NORMAL);
    if (bid === 'higashiShip' && !has) b[key].push(NORMAL);
    if (bid === 'indomShip' && has) b[key] = b[key].filter((x) => x !== NORMAL);
  }
}
console.log('~ bonds: higashiShip 保留缠丸；indomShip 移除缠丸');

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(GARRISONS, JSON.stringify(garrisons));
writeFileSync(BONDS, JSON.stringify(bonds));
console.log('done');
