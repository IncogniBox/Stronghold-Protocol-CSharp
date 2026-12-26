// tools/make-gates-app.mjs — 生成装载期**声明判据**（`server/workshop.js panelModuleIssues / metaIssues / …`）对拍用的 app。
//
// 每个包只违反一条判据（其余声明都合法），期望：它们全部被拒，只有 okpack / goodplaytest 装载。
//   badpanel   —— client.panels[0].module 指向包里没有的文件；
//   badstyle   —— client.screens[0].styles 指向包里没有的 .css；
//   badmeta    —— server.meta.module 指向包里没有的文件；
//   badbattle  —— server.battle.module 指向包里没有的文件；
//   badroom    —— server.room.module 指向包里没有的文件；
//   badmodule  —— server.modules[0].entry 指向包里没有的文件；
//   badi18n    —— i18n.en 指向包里没有的 .json；
//   badnotices —— notices.announcement 指向非法 JSON；
//   badfx      —— fx.manifest 指向包里没有的 .json；
//   badplaytest—— playtest.directToHand 点名了 chess.json 里没有的 id；
//   okpack     —— 一份真的存在的面板模块；
//   goodplaytest —— playtest 点名自己 chess.json 里真的有的 id。
import { mkdirSync, rmSync, symlinkSync, writeFileSync } from 'node:fs';
import path from 'node:path';

const appDir = process.argv[2] || 'D:\\Ark\\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\\app';
const root = process.argv[3] || path.join('artifacts');
const dir = path.join(root, 'gates-app');

const baseManifest = (id, extra) => ({
  id,
  name: '判据 ' + id,
  version: '1.0.0',
  author: '装载期判据对拍',
  gameVersion: '0.3.1',
  description: '声明判据（一条用不了的声明拒绝整个包）的对拍包。',
  ...extra,
});

rmSync(dir, { recursive: true, force: true });
mkdirSync(dir, { recursive: true });
for (const d of ['public', 'server', 'shared']) symlinkSync(path.join(appDir, d), path.join(dir, d), 'junction');
mkdirSync(path.join(dir, 'workshop'), { recursive: true });
mkdirSync(path.join(dir, 'data'), { recursive: true });

function pack(id, manifest, files = {}) {
  const packDir = path.join(dir, 'workshop', id);
  mkdirSync(packDir, { recursive: true });
  writeFileSync(path.join(packDir, 'pack.json'), JSON.stringify(manifest, null, 2) + '\n');
  for (const [rel, content] of Object.entries(files)) {
    const abs = path.join(packDir, ...rel.split('/'));
    mkdirSync(path.dirname(abs), { recursive: true });
    writeFileSync(abs, content);
  }
}

const chess = (id) => JSON.stringify({ [id]: { chessId: id, profession: 'PIONEER', rarity: 1 } }, null, 2);

pack('badpanel', baseManifest('badpanel', { client: { panels: [{ id: 'p', slot: 'root.overlays', module: 'ui/missing.js' }] } }));
pack('badstyle', baseManifest('badstyle', { client: { screens: [{ id: 's', route: 'lobby', module: 'ui/s.js', styles: ['ui/missing.css'] }] } }), {
  'ui/s.js': 'export function mount() {}\n',
});
pack('badmeta', baseManifest('badmeta', { combat: true, server: { meta: { module: 'meta/missing.mjs', registers: ['band:band_wuyouyoumeng'] } } }));
pack('badbattle', baseManifest('badbattle', { combat: true, server: { battle: { module: 'battle/missing.mjs' } } }));
pack('badroom', baseManifest('badroom', { server: { room: { module: 'room/missing.mjs' } } }));
pack('badmodule', baseManifest('badmodule', { server: { modules: [{ id: 'm', entry: 'server/missing.mjs', uses: ['boot'] }] } }));
pack('badi18n', baseManifest('badi18n', { i18n: { en: 'i18n/en.json' } }));
pack('badnotices', baseManifest('badnotices', { notices: { announcement: 'notices/a.json' } }), {
  'notices/a.json': '{ this is not json',
});
pack('badfx', baseManifest('badfx', { fx: { manifest: 'fx/missing.json' } }));
pack('badplaytest', baseManifest('badplaytest', { content: ['chess'], playtest: { directToHand: ['nope'] } }), {
  'chess.json': chess('real'),
});
pack('okpack', baseManifest('okpack', { client: { panels: [{ id: 'p', slot: 'root.overlays', module: 'ui/ok.js' }] } }), {
  'ui/ok.js': 'export function mount() {}\n',
});
pack('goodplaytest', baseManifest('goodplaytest', { content: ['chess'], playtest: { directToHand: ['real'] } }), {
  'chess.json': chess('real'),
});

console.log('gates-app ready:', dir);
