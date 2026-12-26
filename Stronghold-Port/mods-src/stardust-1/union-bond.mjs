// mods-src/stardust-1/union-bond.mjs
// 新增第三类盟约「联合盟约」：把颂乐人偶（aveMujica）从核心盟约移入该类，
// 并安装该类图标 public/assets/bond/union.png。
//   * bonds.json：aveMujica 加 bondCategory:"UNION"（isCore 保持 true，联合盟约不参与核心抽签与分组）；
//   * mods-src/stardust-1/bonds/aveMujica.json：同步该字段，重跑 build.mjs 不会丢；
//   * 图标：data/assets.json 的 bonds.union 指向 /assets/bond/union.png（简报 / 报告的类图标）。
// 用法：node mods-src/stardust-1/union-bond.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..');
const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const BONDS = join(VDIR, 'bonds.json');
const MOD_BOND = join(ROOT, 'mods-src', 'stardust-1', 'bonds', 'aveMujica.json');
const ASSETS = join(APP, 'data', 'assets.json');
const ICON_SRC = 'c:/Users/7pro/.trae-cn/attachments/7c590022-81a9-4022-a4d1-12ec904d6d1a_c1f7dc49-8474-429e-b958-3808967a2f36_联合盟约.png';
const ICON_DST = join(APP, 'public', 'assets', 'bond', 'union.png');

const readJson = (p) => JSON.parse(readFileSync(p, 'utf8'));
const writeJson = (p, v) => writeFileSync(p, JSON.stringify(v));

const bonds = readJson(BONDS);
const rec = bonds.aveMujica;
if (!rec) throw new Error('bonds.json: aveMujica missing');
rec.bondCategory = 'UNION';

const mod = readJson(MOD_BOND);
if (mod?.bond?.bondId !== 'aveMujica') throw new Error('mod bond: aveMujica missing');
mod.bond.bondCategory = 'UNION';

const assets = readJson(ASSETS);
assets.bonds = assets.bonds || {};
assets.bonds.union = '/assets/bond/union.png';

copyFileSync(ICON_SRC, ICON_DST);

writeJson(BONDS, bonds);
writeJson(MOD_BOND, mod);
writeJson(ASSETS, assets);
console.log('aveMujica → UNION; icon →', ICON_DST);
