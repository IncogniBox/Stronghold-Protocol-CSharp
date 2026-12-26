// tools/make-report-app.mjs — 生成 `applyWorkshop` **报告通道**（`report.errors`）对拍用的 app。
//
// `data/` 是**空目录**（没有 `assets.json`）：所有素材声明都走 `MANIFEST_MISSING`，这正是本批要钉的那几条
// 点名报告 —— 装上了却因为清单不在而静默无效，是最坏的失败形态。
//
// 包里有什么：
//   * `media` —— 一个包声明全部素材通道（voices / bondIcons / itemIcons / art 对象表 + 扁平表 / skins / forms /
//     fx.silentPhases），带 `assets/` 文件夹与 license（声明素材的前置条件）；
//   * `p-a` / `p-b` —— 各自带一条自己的 chess 记录，并在 `playtest.directToHand` 里都点名 `shared`
//     （`shared` 由 `overrides` 声明，满足装载期「试玩名单只能点名本包有的 id」那条判据）。
//     包 id 小的 `p-a` 赢，`p-b` 拿到一条 `PLAYTEST_ID_COLLISION`。
import { mkdirSync, rmSync, symlinkSync, writeFileSync } from 'node:fs';
import path from 'node:path';

const appDir = process.argv[2] || 'D:\\Ark\\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\\app';
const root = process.argv[3] || path.join('artifacts');
const dir = path.join(root, 'report-app');

const meta = (id, extra) => ({
  id,
  name: '报告 ' + id,
  version: '1.0.0',
  author: 'report smoke',
  gameVersion: '0.3.1',
  description: 'report.errors 通道（MANIFEST_MISSING / PLAYTEST_ID_COLLISION）的对拍包。',
  ...extra,
});

rmSync(dir, { recursive: true, force: true });
mkdirSync(dir, { recursive: true });
for (const d of ['public', 'server', 'shared']) symlinkSync(path.join(appDir, d), path.join(dir, d), 'junction');
mkdirSync(path.join(dir, 'workshop'), { recursive: true });
// 空 data/：官方数据一个文件都没有，素材清单也不在。
mkdirSync(path.join(dir, 'data'), { recursive: true });

function pack(id, manifest, files = {}, emptyAssets = false) {
  const packDir = path.join(dir, 'workshop', id);
  mkdirSync(packDir, { recursive: true });
  if (emptyAssets) mkdirSync(path.join(packDir, 'assets'), { recursive: true });
  writeFileSync(path.join(packDir, 'pack.json'), JSON.stringify(manifest, null, 2) + '\n');
  for (const [rel, content] of Object.entries(files)) {
    const abs = path.join(packDir, ...rel.split('/'));
    mkdirSync(path.dirname(abs), { recursive: true });
    writeFileSync(abs, content);
  }
}

// ---- 素材声明（全部通道；清单不在 ⇒ 每条通道各一句 MANIFEST_MISSING）------------------------------
pack('media', meta('media', {
  license: 'CC0-1.0',
  voices: { c_media: { place: ['voice/a.mp3'] } },
  bondIcons: { bond_icon_a: 'icons/bond.png' },
  itemIcons: { item_icon_a: 'icons/item.png' },
  art: {
    chars: { c_media: { avatar: 'art/avatar.png' } },
    skills: { sk_media: 'art/skill.png' },
    profSub: { sub_media: 'art/sub.png' },
    bonds: { bond_art_b: 'art/bond.png' },
    bands: { band_media: 'art/band.png' },
  },
  skins: [{ id: 'skin_media', charId: 'c_media', name: 'Media', art: { avatar: 'art/skin.png' } }],
  forms: { chars: { c_media: { alt: { roles: { idle: 'idle' } } } } },
  fx: { silentPhases: ['bombed'] },
}), {}, true);

// ---- 试玩名单撞车：两个包都点名 `shared`（各自 `overrides` 里声明，装载期判据放行）----------------
for (const [id, chessId] of [['p-a', 'pa_chess'], ['p-b', 'pb_chess']]) {
  pack(id, meta(id, {
    content: ['chess'],
    overrides: ['chess:shared'],
    playtest: { directToHand: ['shared'] },
  }), {
    'chess.json': JSON.stringify({ [chessId]: {} }, null, 2) + '\n',
  });
}

console.log('report-app ready:', dir);
