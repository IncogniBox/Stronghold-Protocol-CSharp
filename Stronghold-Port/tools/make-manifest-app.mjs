// tools/make-manifest-app.mjs — 生成**清单形状层**（`shared/workshop.js normalizePackManifest`）对拍用的 app。
//
// 每个坏包只违反一条规则（其余声明都合法），期望：它们全部不装载，只有 okpack 装载。
//   unknownfield   —— pack.json 顶层写了一个装载器不认识的键 ⇒ PACK_UNKNOWN_FIELD；
//   badid          —— id 带空格 ⇒ BAD_PACK_ID；
//   idmismatch     —— id 与目录名不一致 ⇒ PACK_ID_MISMATCH；
//   badcontent     —— content: ["config"] ⇒ UNKNOWN_CONTENT_FILE（config 没有内容通道）；
//   badvoices      —— voices 的槽位不在词表里 ⇒ VOICE_SLOT_UNKNOWN；
//   nolicense      —— 有 assets/ 文件夹却没写 license ⇒ ASSETS_NEED_LICENSE；
//   emptypack      —— 只声明 variants（不是贡献项）⇒ EMPTY_PACK；
//   variantnocombat—— 声明 variants 却没写 combat: true ⇒ VARIANTS_NEED_COMBAT；
//   behaviournocombat —— 声明 behaviour 却没写 combat: true ⇒ BEHAVIOUR_NEEDS_COMBAT；
//   metanocombat   —— 声明 server.meta 却没写 combat: true ⇒ META_NEEDS_COMBAT；
//   enabledstr     —— enabled: "false"（字符串）⇒ ENABLED_BAD_SHAPE；
//   disabled       —— enabled: false ⇒ ENABLED_FALSE（装载期跳过，不是坏包）；
//   stardust       —— target: "stardust" ⇒ 认识、不装载（foreign，不是错误）；
//   pluginonly     —— 目录里只有 plugin.json（插件示例）⇒ 静默跳过；
//   nopackjson     —— 目录里没有 pack.json ⇒ "pack.json is missing"；
//   okpack         —— 一份合法的包（chess 内容）⇒ 装载。
import { mkdirSync, rmSync, symlinkSync, writeFileSync } from 'node:fs';
import path from 'node:path';

const appDir = process.argv[2] || 'D:\\Ark\\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\\app';
const root = process.argv[3] || path.join('artifacts');
const dir = path.join(root, 'manifest-app');

const baseManifest = (id, extra) => ({
  id,
  name: '清单 ' + id,
  version: '1.0.0',
  author: '清单形状对拍',
  gameVersion: '0.3.1',
  description: '清单形状层（normalizePackManifest）的对拍包。',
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
  return packDir;
}

const chess = (id) => JSON.stringify({ [id]: { chessId: id, profession: 'PIONEER', rarity: 1 } }, null, 2);
const CHESS = { 'chess.json': chess('c1') };

pack('unknownfield', baseManifest('unknownfield', { content: ['chess'], foo: true }), CHESS);
pack('badid', baseManifest('bad id', { content: ['chess'] }), CHESS);
pack('idmismatch', baseManifest('someoneelse', { content: ['chess'] }), CHESS);
pack('badcontent', baseManifest('badcontent', { content: ['config'] }), CHESS);
pack('badvoices', baseManifest('badvoices', {
  content: ['chess'],
  license: 'CC0-1.0',
  voices: { char_1: { nope: ['voice/a.mp3'] } },
}), CHESS);
pack('nolicense', baseManifest('nolicense', { content: ['chess'] }), CHESS);
mkdirSync(path.join(dir, 'workshop', 'nolicense', 'assets'), { recursive: true });
pack('emptypack', baseManifest('emptypack', { variants: [{ axis: 'deploy', default: 'max' }] }));
pack('variantnocombat', baseManifest('variantnocombat', {
  content: ['chess'],
  variants: [{ axis: 'deploy', default: 'max' }],
}), CHESS);
pack('behaviournocombat', baseManifest('behaviournocombat', {
  content: ['chess'],
  behaviour: [{ switch: 'morphPairing', option: 'plus' }],
}), CHESS);
pack('metanocombat', baseManifest('metanocombat', {
  content: ['chess'],
  server: { meta: { module: 'meta/m.mjs', registers: ['band:band_wuyouyoumeng'] } },
}), { ...CHESS, 'meta/m.mjs': 'export function registerMeta() {}\n' });
pack('enabledstr', baseManifest('enabledstr', { content: ['chess'], enabled: 'false' }), CHESS);
pack('disabled', baseManifest('disabled', { content: ['chess'], enabled: false }), CHESS);
pack('stardust', baseManifest('stardust', { target: 'stardust', type: 'mod', capabilities: [] }));
// 插件示例：目录里**只有** plugin.json（没有 pack.json）—— 工坊根里放一个插件示例不是坏包，静默跳过。
{
  const packDir = path.join(dir, 'workshop', 'pluginonly');
  mkdirSync(packDir, { recursive: true });
  writeFileSync(path.join(packDir, 'plugin.json'), JSON.stringify({ id: 'pluginonly' }) + '\n');
}
{
  // 有目录、没有任何清单：应当点名 "pack.json is missing"（不是静默跳过）。
  const packDir = path.join(dir, 'workshop', 'nopackjson');
  mkdirSync(packDir, { recursive: true });
  writeFileSync(path.join(packDir, 'README.md'), 'nothing but this file\n');
}
pack('okpack', baseManifest('okpack', { content: ['chess'] }), CHESS);

console.log('manifest-app ready:', dir);
