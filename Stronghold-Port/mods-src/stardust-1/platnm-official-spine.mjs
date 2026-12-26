// mods-src/stardust-1/platnm-official-spine.mjs
// 白金（char_204_platnm）官方 3.8 Spine 清单补全：读取 public/assets/spine/op/char_204_platnm 的
// front/back .skel，解析动画 / 事件 / 命中时间 / 边界并写回 data/assets.json（pma: true）。
// 用法：node mods-src/stardust-1/platnm-official-spine.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const ASSETS = join(APP, 'data', 'assets.json');
const PUBLIC = join(APP, 'public');
const CID = 'char_204_platnm';
const { parseSkel } = await import(pathToFileURL(join(APP, 'tools', 'assets', 'skel.mjs')).href);
const { resolveRoles } = await import(pathToFileURL(join(APP, 'tools', 'assets', 'anim-roles.mjs')).href);

const assets = JSON.parse(readFileSync(ASSETS, 'utf8').replace(/^\uFEFF/, ''));
const entry = assets.chars?.[CID];
if (!entry || !entry.spine) throw new Error('assets.json 缺少 ' + CID);

let frontBounds = null;
for (const face of ['front', 'back']) {
  const sp = entry.spine[face];
  if (!sp) continue;
  const skelPath = join(PUBLIC, sp.skel.replace(/^\//, ''));
  const info = parseSkel(new Uint8Array(readFileSync(skelPath)));
  if (!info.animations.length) throw new Error(`${face} skel 解析不到动画（Spine ${info.version}）`);
  const bounds = info.bounds ?? (face === 'back' ? frontBounds : null);
  if (face === 'front') frontBounds = bounds;
  sp.pma = true;
  sp.anims = resolveRoles(info.animations, { skillIndices: [0, 1, 2], durations: info.durations });
  sp.animations = info.durations;
  sp.events = info.events;
  sp.hits = info.hits;
  sp.bounds = bounds;
  console.log(`${face}: v${info.version} anims=${info.animations.join(',')} bounds=${JSON.stringify(bounds)}`);
}
writeFileSync(ASSETS, JSON.stringify(assets));
console.log('done');
