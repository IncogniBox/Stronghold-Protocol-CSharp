// tools/make-assetpack-app.mjs — 生成 `/asset-pack/` 代理对拍用的合成 app。
//
//   * `artifacts/assetpack-app`      —— `data/asset-pack.json` 指向本地假上游（127.0.0.1:3199），
//                                      四个组：g.zip（正常）/ fallback.zip（releaseBase 404、mirror 命中）/
//                                      big.zip（上游声明的体积超过上限）/ missing.zip（全部源 404）；
//                                      另加两个**不合法**的 mirror（`..` 段 / userinfo）验证前缀锚定。
//   * `artifacts/assetpack-no-config` —— 没有 `data/asset-pack.json`：端点必须回 NOT_CONFIGURED。
//
// `public` / `server` / `shared` 都是指向发行包的目录联接；`workshop` 为空（不做数据叠加）。
import { cpSync, mkdirSync, rmSync, symlinkSync, writeFileSync } from 'node:fs';
import path from 'node:path';

const appDir = process.argv[2] || 'D:\\Ark\\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\\app';
const root = process.argv[3] || path.join('artifacts');

const PAYLOAD = 4096;

function scaffold(dir, { withData }) {
  rmSync(dir, { recursive: true, force: true });
  mkdirSync(dir, { recursive: true });
  for (const d of ['public', 'server', 'shared']) {
    symlinkSync(path.join(appDir, d), path.join(dir, d), 'junction');
  }
  mkdirSync(path.join(dir, 'workshop'), { recursive: true });
  mkdirSync(path.join(dir, 'data'), { recursive: true });
  if (withData) {
    rmSync(path.join(dir, 'data'), { recursive: true, force: true });
    cpSync(path.join(appDir, 'data'), path.join(dir, 'data'), { recursive: true });
  }
}

const proxyApp = path.join(root, 'assetpack-app');
scaffold(proxyApp, { withData: true });
writeFileSync(path.join(proxyApp, 'data', 'asset-pack.json'), JSON.stringify({
  v: 1,
  repo: 'synth/assetpack',
  tag: 'v1',
  releaseBase: 'http://127.0.0.1:3199/up',
  mirrors: [
    'http://127.0.0.1:3199/mirror',
    'http://127.0.0.1:3199/bad/../x',
    'https://user@127.0.0.1:3199/nope',
  ],
  groups: [
    { id: 'g', name: 'g', file: 'g.zip', bytes: PAYLOAD, files: 1 },
    { id: 'f', name: 'f', file: 'fallback.zip', bytes: PAYLOAD, files: 1 },
    { id: 'big', name: 'big', file: 'big.zip', bytes: 10, files: 1 },
    { id: 'missing', name: 'missing', file: 'missing.zip', bytes: PAYLOAD, files: 1 },
  ],
}, null, 2) + '\n');

const noConfigApp = path.join(root, 'assetpack-no-config');
scaffold(noConfigApp, { withData: false });

console.log('assetpack apps ready:', proxyApp, noConfigApp);
