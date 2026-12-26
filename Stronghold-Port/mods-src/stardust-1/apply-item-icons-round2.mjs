// mods-src/stardust-1/apply-item-icons-round2.mjs
// 把用户上传的装备图标复制到 public/assets/item/<iconId>.png，
// 更新 7 件新装备的 trapId/iconId，并替换源石辅助仪图标；登记 assets.items。
// 用法：node mods-src/stardust-1/apply-item-icons-round2.mjs
import { readFileSync, writeFileSync, copyFileSync, mkdirSync } from 'node:fs';
import { join, dirname } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const ITEMS = join(VDIR, 'items.json');
const ASSETS = join(APP, 'data', 'assets.json');
const ATT = 'c:/Users/7pro/.trae-cn/attachments/6b2888db07a138dd838d5056';

const MAP = [
  ['a3a72f87-7d05-4a96-a57e-a2870b5ead69_f2b01518-6ae1-4f1d-b4b1-3fe1e226a431_红树林竞技票券.png', 'stardust_pineticket', 'chess_item_stardust_pineticket_a'],
  ['ed1677e1-417c-481e-ab0d-5fb617422ed8_010524d3-699a-45d4-ab7f-1bfdc902055c_梦城堡仙女赠礼.png', 'stardust_dreamgift', 'chess_item_stardust_dreamgift_a'],
  ['30d6e8b6-3673-4814-be60-b928a1255d83_0c96b90d-44d0-415b-8af3-7680c2ce0576_深海猎人模型.png', 'stardust_deepseamodel', 'chess_item_stardust_deepseamodel_a'],
  ['0985ab09-747a-4574-919c-3716681aa4a1_34b94a34-0641-4f8f-b44e-f0f6e547b510_塔拉歌谣集.png', 'stardust_taraballad', 'chess_item_stardust_taraballad_a'],
  ['d3571574-741e-4882-86b7-03990199d141_b6bdd5a5-49cb-4107-9ebd-01b900de85c8_源石辅助仪.png', 'stardust_device', 'chess_item_stardust_device_a'],
  ['9e28054a-8aed-4b3f-8ba9-292b4269b791_f828ac93-416b-4021-a4f2-db4db303c522_整合运动立牌柜.png', 'stardust_reunionstand', 'chess_item_stardust_reunionstand_a'],
  ['5184ccb3-9918-4f44-aea1-9bb0bc968f0b_5ab4649a-3547-45f9-ac69-4aca03b7382f_乌萨斯学生绸缎带.png', 'stardust_ursusribbon', 'chess_item_stardust_ursusribbon_a'],
  ['f5aa21ff-0ad1-4259-bd3d-22e62beb4d11_59685a29-5093-45df-b771-971d639da558_”莱茵生命流“.png', 'stardust_rhineflow', 'chess_item_stardust_rhineflow_a'],
];

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const items = read(ITEMS);
const assets = read(ASSETS);
assets.items = assets.items || {};

for (const [file, iconId, baseItemId] of MAP) {
  const dst = join(APP, 'public', 'assets', 'item', `${iconId}.png`);
  mkdirSync(dirname(dst), { recursive: true });
  copyFileSync(join(ATT, file), dst);
  assets.items[iconId] = `/assets/item/${iconId}.png`;
  const baseKey = baseItemId.replace(/_a$/, '');
  for (const id of [baseItemId, baseItemId.replace(/_a$/, '_b')]) {
    const it = items[id];
    if (!it) continue;
    it.trapId = iconId;
    it.iconId = iconId;
  }
  // 兜底：同 baseId 的所有形态
  for (const [id, it] of Object.entries(items)) {
    if (it && (it.id === baseItemId || it.baseId === baseItemId || it.id === baseItemId.replace(/_a$/, '_b'))) {
      it.trapId = iconId;
      it.iconId = iconId;
    }
  }
  console.log(`~ ${iconId}.png ← ${file.split('_').slice(-1)[0]} (${baseKey})`);
}

writeFileSync(ITEMS, JSON.stringify(items));
writeFileSync(ASSETS, JSON.stringify(assets));
console.log('done');
