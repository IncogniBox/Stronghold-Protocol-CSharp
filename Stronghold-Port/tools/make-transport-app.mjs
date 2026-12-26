// tools/make-transport-app.mjs — `pack.json.server.transport` 的收敛对拍用的两个 app。
//
//   transport-app    —— 三个包都声明 `server.transport`：`alpha-off`（deflate:false）赢（包 id 小的赢），
//                       `mid-on` / `zeta-on` 各一条「被忽略」日志；
//   transport-on-app —— 只有一个 `solo-on`（deflate:true + threshold/level/memLevel）。
//
// 用法：node tools/make-transport-app.mjs [Forge 发行包] [artifacts 根]
import { mkdirSync, rmSync, symlinkSync, writeFileSync } from 'node:fs';
import path from 'node:path';

const appDir = process.argv[2] || 'D:\\Ark\\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\\app';
const root = process.argv[3] || 'artifacts';

const baseManifest = (id, extra) => ({
  id,
  name: '传输配置 ' + id,
  version: '1.0.0',
  author: 'transport 对拍',
  gameVersion: '0.3.1',
  description: 'server.transport（声明式传输配置）的收敛对拍包。',
  ...extra,
});

function makeApp(dirName, packs) {
  const dir = path.join(root, dirName);
  rmSync(dir, { recursive: true, force: true });
  mkdirSync(dir, { recursive: true });
  for (const d of ['public', 'server', 'shared']) symlinkSync(path.join(appDir, d), path.join(dir, d), 'junction');
  mkdirSync(path.join(dir, 'workshop'), { recursive: true });
  mkdirSync(path.join(dir, 'data'), { recursive: true });
  for (const [id, manifest] of Object.entries(packs)) {
    const packDir = path.join(dir, 'workshop', id);
    mkdirSync(packDir, { recursive: true });
    writeFileSync(path.join(packDir, 'pack.json'), JSON.stringify(manifest, null, 2) + '\n');
  }
  console.log(dirName + ' ready:', dir);
}

makeApp('transport-app', {
  'alpha-off': baseManifest('alpha-off', { server: { transport: { deflate: false } } }),
  'mid-on': baseManifest('mid-on', { server: { transport: { deflate: true, threshold: 512 } } }),
  'zeta-on': baseManifest('zeta-on', { server: { transport: { deflate: true, level: 6 } } }),
});

makeApp('transport-on-app', {
  'solo-on': baseManifest('solo-on', {
    server: { transport: { deflate: true, threshold: 512, level: 6, memLevel: 7, serverNoContextTakeover: true } },
  }),
});
