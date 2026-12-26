// mods-src/stardust-1/add-morphs.mjs
// 第七批：莫菲丝（char_4152_morphs）+ 召唤物卡尔顿（token_10073_morphs_ghost）。
//
// 背景：0.4.2 的第三期下半（act3autochess@V3_1_1）把莫菲丝加进了「自选编队」；星尘版本的
// backups 仍是第三期上半（V3_1）的快照，三类数据都比官方少这一条：
//   units / tokens / diy.ownedPool / diy.operators —— 官方 v3_1_1 与星尘的差异就只有她。
// 按需求「目前只作为自选编队干员」：只补这四处，不动 chess（不进商店、不做棋子），
// 也不改任何官方目录（只写 data/versions/stardust-1/ 与 public/assets/）。
//
// 数据来源：data/versions/act3autochess-v3_1_1/backups.json（官方 0.4.2 发布包）。
// 召唤物战斗模型：公开素材源没有，取自本机官方客户端解包（工作区\解包\莫菲丝\spine\token\…，
// assets.json 的 tokens.token_10073_morphs_ghost.spineLocal 已经指向 spine/token/<tokenId>）。
//
// 用法：node mods-src/stardust-1/add-morphs.mjs
import { readFileSync, writeFileSync, mkdirSync, existsSync, copyFileSync } from 'node:fs';
import { join, dirname } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const SRC_VERSION = join(APP, 'data', 'versions', 'act3autochess-v3_1_1');
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const BACKUPS = join(VDIR, 'backups.json');
const ASSETS = join(APP, 'data', 'assets.json');
const PUBLIC = join(APP, 'public');
// 本机从官方客户端解包的召唤物 Spine（skel / atlas / 贴图）
const UNPACK = 'D:/Stronghold-Protocol/工作区/解包/莫菲丝/spine/token';

const CHAR = 'char_4152_morphs';
const TOKEN = 'token_10073_morphs_ghost';

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const official = read(join(SRC_VERSION, 'backups.json'));
const backups = read(BACKUPS);
const assets = read(ASSETS);

if (backups.units[CHAR]) {
  console.log(`${CHAR} 已在星尘版本 backups 里，跳过数据合并`);
} else {
  if (!official.units[CHAR] || !official.tokens[TOKEN]) {
    console.error(`官方 v3_1_1 里找不到 ${CHAR} / ${TOKEN}，退出`);
    process.exit(1);
  }
  backups.units[CHAR] = official.units[CHAR];
  backups.tokens[TOKEN] = official.tokens[TOKEN];
  const op = official.diy.operators[CHAR];
  if (!op) {
    console.error(`官方 v3_1_1 的 diy.operators 里没有 ${CHAR}，退出`);
    process.exit(1);
  }
  backups.diy.operators[CHAR] = op;
  const want = official.diy.ownedPool.indexOf(CHAR);
  if (!backups.diy.ownedPool.includes(CHAR)) {
    if (want >= 0) backups.diy.ownedPool.splice(want, 0, CHAR);
    else backups.diy.ownedPool.push(CHAR);
  }

  writeFileSync(BACKUPS, JSON.stringify(backups));
  console.log(`+ units.${CHAR}（${backups.units[CHAR].name}，形态 ${Object.keys(backups.units[CHAR].forms).join(' / ')}）`);
  console.log(`+ tokens.${TOKEN}（${backups.tokens[TOKEN].name}）`);
  console.log(`+ diy.operators / diy.ownedPool（自选池 ${backups.diy.ownedPool.length} 人）`);
}

// 自选池的展示顺序就是 ownedPool 的顺序：与官方对齐（她排在死芒之后）
{
  const want = official.diy.ownedPool.indexOf(CHAR);
  const at = backups.diy.ownedPool.indexOf(CHAR);
  if (want >= 0 && at >= 0 && at !== want) {
    backups.diy.ownedPool.splice(at, 1);
    backups.diy.ownedPool.splice(want, 0, CHAR);
    writeFileSync(BACKUPS, JSON.stringify(backups));
    console.log(`~ diy.ownedPool 顺序对齐官方（第 ${want + 1} 位）`);
  }
}

// ---- 召唤物战斗模型（公开素材源缺，取自官方客户端解包） ----
const spineLocal = assets.tokens?.[TOKEN]?.spineLocal;
if (!spineLocal) {
  console.log(`! assets.json 没有 tokens.${TOKEN}.spineLocal，跳过模型安装`);
} else {
  const dir = join(PUBLIC, 'assets', 'spine', 'token', TOKEN);
  const files = [spineLocal.skel, spineLocal.atlas, ...(spineLocal.textures || [])];
  let added = 0;
  for (const f of files) {
    const src = join(UNPACK, TOKEN, f);
    const dst = join(dir, f);
    if (!existsSync(src)) {
      console.log(`! 解包目录缺 ${src}，跳过`);
      continue;
    }
    if (existsSync(dst)) continue;
    mkdirSync(dirname(dst), { recursive: true });
    copyFileSync(src, dst);
    added++;
  }
  console.log(added ? `+ ${added} 个召唤物模型文件 → ${dir}` : `召唤物模型已就位（${dir}）`);
}

// ---- 素材自检：自选编队卡片、技能图标、技能/天赋图标由 assets.json 指向 public/assets ----
const missing = [];
const wantChar = assets.chars?.[CHAR];
if (!wantChar) missing.push(`assets.chars.${CHAR}`);
else for (const [k, p] of [['avatar', wantChar.avatar], ['avatarE2', wantChar.avatarE2],
  ['portrait', wantChar.portrait], ['portraitE2', wantChar.portraitE2]]) {
  if (p && !existsSync(join(APP, 'public', p.replace(/^\//, '')))) missing.push(`${k}: ${p}`);
}
for (const p of [wantChar?.spine?.front?.skel, wantChar?.spine?.back?.skel]) {
  if (p && !existsSync(join(APP, 'public', p.replace(/^\//, '')))) missing.push(p);
}
for (const id of [`skchr_morphs_1`, `skchr_morphs_2`, `skchr_morphs_3`]) {
  const p = assets.skills?.[id];
  if (!p) missing.push(`assets.skills.${id}`);
  else if (!existsSync(join(APP, 'public', p.replace(/^\//, '')))) missing.push(p);
}
if (!assets.tokens?.[TOKEN]?.avatar) missing.push(`assets.tokens.${TOKEN}.avatar`);
console.log(missing.length ? `! 缺素材：${missing.join(', ')}` : '素材自检通过（头像 / 立绘 / Spine / 技能图标 / 召唤物头像齐全）');
