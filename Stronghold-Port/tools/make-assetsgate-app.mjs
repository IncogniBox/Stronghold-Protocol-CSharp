// tools/make-assetsgate-app.mjs — 生成**资源声明门**（`server/workshop.js assetsIssues` / `assetsMirrorIssues`）
// 对拍用的 app。
//
// 每个坏包只违反一条规则：
//   nocontainer —— assets.container 指向包里没有的文件 ⇒ ASSETS_BAD_CONTAINER（整包拒绝）；
//   nomanifest  —— assets.manifest 指向包里没有的文件 ⇒ ASSETS_BAD_MANIFEST（整包拒绝）；
//   nosidecar   —— 声明了 verify（缺省 sha256）却没有旁挂 `<container>.sha256` ⇒ ASSETS_VERIFY_UNAVAILABLE；
//   badsidecar  —— 旁挂文件不是一份摘要（格式不对）⇒ ASSETS_VERIFY_UNAVAILABLE；
//   baddigest   —— 旁挂摘要与容器字节不符 ⇒ ASSETS_VERIFY_FAILED；
//   good        —— 容器 / 清单 / 旁挂摘要全对，且声明两条镜像：一条摘要正确（保留）、一条错（点名停用，但包仍装载）。
import { createHash } from 'node:crypto';
import { mkdirSync, rmSync, symlinkSync, writeFileSync } from 'node:fs';
import path from 'node:path';

const appDir = process.argv[2] || 'D:\\Ark\\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\\app';
const root = process.argv[3] || path.join('artifacts');
const dir = path.join(root, 'assetsgate-app');

const baseManifest = (id, extra) => ({
  id,
  name: '资源门 ' + id,
  version: '1.0.0',
  author: '资源声明门对拍',
  gameVersion: '0.3.1',
  description: '资源容器 / 清单 / 旁挂摘要与镜像摘要的对拍包。',
  ...extra,
});

rmSync(dir, { recursive: true, force: true });
mkdirSync(dir, { recursive: true });
for (const d of ['public', 'server', 'shared']) symlinkSync(path.join(appDir, d), path.join(dir, d), 'junction');
mkdirSync(path.join(dir, 'workshop'), { recursive: true });
mkdirSync(path.join(dir, 'data'), { recursive: true });

const CONTAINER_BYTES = 'Stronghold resource container fixture\n';
const DIGEST = createHash('sha256').update(CONTAINER_BYTES).digest('hex');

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

const assets = (id, extra) => baseManifest(id, {
  assets: { container: 'res/pack.spresources', manifest: 'res/manifest.json', ...extra },
});
const RES_FILES = {
  'res/pack.spresources': CONTAINER_BYTES,
  'res/manifest.json': '{}\n',
  'res/pack.spresources.sha256': `${DIGEST}  pack.spresources\n`,
};

pack('nocontainer', baseManifest('nocontainer', {
  assets: { container: 'res/missing.spresources', manifest: 'res/manifest.json' },
}), { 'res/manifest.json': '{}\n' });
pack('nomanifest', baseManifest('nomanifest', {
  assets: { container: 'res/pack.spresources', manifest: 'res/missing.json' },
}), { 'res/pack.spresources': CONTAINER_BYTES });
pack('nosidecar', assets('nosidecar'), {
  'res/pack.spresources': CONTAINER_BYTES,
  'res/manifest.json': '{}\n',
});
pack('badsidecar', assets('badsidecar'), {
  ...RES_FILES,
  'res/pack.spresources.sha256': 'this is not a digest\n',
});
pack('baddigest', assets('baddigest'), {
  ...RES_FILES,
  'res/pack.spresources.sha256': `${'a'.repeat(64)}  pack.spresources\n`,
});
// 进程级素材策略：一个包声明 `assets.serverPolicy: "cache-only"` ⇒ 全站 `/assets` `/fonts` 回 412（DESIGN §28.13.4）。
pack('cacheonly', baseManifest('cacheonly', {
  assets: { container: 'res/pack.spresources', manifest: 'res/manifest.json', serverPolicy: 'cache-only' },
}), RES_FILES);
pack('good', baseManifest('good', {
  // 镜像让这个包成了自己容器的再分发者：必须声明 license（`ASSETS_MIRROR_NEEDS_LICENSE`）。
  license: 'CC0-1.0',
  // 特效清单（`welcome.modFx`）：走 `/workshop-assets/<包>/<assets 下的路径>` 那条既有路由。
  fx: { manifest: 'fx/m.json' },
  assets: {
    container: 'res/pack.spresources',
    manifest: 'res/manifest.json',
    mirrors: [
      { id: 'okmirror', base: 'https://cdn.example.com/sp/', sha256: DIGEST },
      { id: 'badmirror', base: 'https://cdn.example.com/sp/', sha256: '0'.repeat(64) },
    ],
  },
}), {
  ...RES_FILES,
  'assets/fx/m.json': '{"groups":{}}\n',
});

console.log('assetsgate-app ready:', dir, 'digest=', DIGEST);
