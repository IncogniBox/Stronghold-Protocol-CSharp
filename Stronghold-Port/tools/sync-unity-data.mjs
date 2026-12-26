// tools/sync-unity-data.mjs — 把 app 的 data JSON 复制进 Unity StreamingAssets（生成物，不入库）。
//
// 用法：
//   node tools/sync-unity-data.mjs
//   node tools/sync-unity-data.mjs --app D:/Stronghold-Protocol/上游/v0.4.2 --versions stardust-1
//
//   --app <dir>        数据来源 app 目录（默认 reference/app）
//   --versions <list>  要一并同步的版本目录（逗号分隔；all = app/data/versions 下全部），
//                      复制到 stronghold-data/versions/<slug>/，供 PortData.LoadStreaming(version) 覆盖装载。
import { readdirSync, readFileSync, writeFileSync, mkdirSync, statSync, existsSync } from 'node:fs';
import { resolve, join } from 'node:path';

const args = process.argv.slice(2);
const opt = (name) => {
  const i = args.indexOf(name);
  return i >= 0 && i + 1 < args.length ? args[i + 1] : null;
};

const ROOT = resolve(import.meta.dirname, '..');
const APP = resolve(opt('--app') ?? resolve(ROOT, 'reference/app'));
const SRC = resolve(APP, 'data');
const DST = resolve(ROOT, 'unity/Port/Assets/StreamingAssets/stronghold-data');
mkdirSync(DST, { recursive: true });

let n = 0;
function copyJsonDir(src, dst) {
  for (const name of readdirSync(src)) {
    if (!name.endsWith('.json')) continue;
    const s = resolve(src, name);
    if (!statSync(s).isFile()) continue;
    writeFileSync(resolve(dst, name), readFileSync(s));
    n++;
  }
}

copyJsonDir(SRC, DST);

const versionsArg = opt('--versions');
if (versionsArg) {
  const vroot = resolve(SRC, 'versions');
  if (!existsSync(vroot)) throw new Error('missing versions dir: ' + vroot);
  const slugs = versionsArg === 'all'
    ? readdirSync(vroot).filter((d) => statSync(resolve(vroot, d)).isDirectory())
    : versionsArg.split(',').map((s) => s.trim()).filter(Boolean);
  for (const slug of slugs) {
    const vsrc = resolve(vroot, slug);
    if (!existsSync(vsrc)) throw new Error('missing version dir: ' + vsrc);
    const vdst = resolve(DST, 'versions', slug);
    mkdirSync(vdst, { recursive: true });
    copyJsonDir(vsrc, vdst);
  }
}

console.log('synced', n, 'json files ->', DST);
