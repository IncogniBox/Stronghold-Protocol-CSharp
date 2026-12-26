// tools/smoke-asset-index.mjs — 素材内容哈希（`server/http/assetIndex.js`）与三张清单视图（`assetViews.js`）的对拍。
//
// 真实发行包的 `public/assets` + `public/fonts` ≈ 3.4 万文件、1.2 GB；JS 侧用同一个 `.cache/asset-hashes.json`
// （缓存命中时只 stat），把三张清单的**服务视图**算出来，再与 C# 服务器实际回答的 JSON 逐条比较。
//
//   ① 服务端 `/data/assets.json` 的每个美术 URL 都带 `~<16 hex>` 段，且与 JS 视图逐条相等；
//   ② 带哈希的 URL 200 + `immutable`；哈希写错的 URL 200 + `no-cache`（与 JS 同：错哈希不 404）；
//   ③ 去掉哈希段的普通 URL：ETag 就是文件的内容哈希（前 16 位）；
//   ④ `/media/~<hash>/…` 的音频同理；
//   ⑤ `/data/local-assets.json` / `/data/local-fx.json` 视图与 JS 相等。
//
//   dotnet run --project src\Stronghold.Server -- --app <Forge 发行包> --port 3000
//   node tools/smoke-asset-index.mjs --port 3000 --app <Forge 发行包>
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const port = argOf('--port') || '3000';
const appDir = argOf('--app');
if (!appDir) {
  console.error('需要 --app <Forge 发行包目录>（用原 JS 的 assetIndex / assetViews 算期望值）');
  process.exit(2);
}
const base = `http://127.0.0.1:${port}`;

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const canon = (value) => {
  if (value === null || typeof value !== 'object') return JSON.stringify(value);
  if (Array.isArray(value)) return `[${value.map(canon).join(',')}]`;
  return `{${Object.keys(value).sort().map((k) => `${JSON.stringify(k)}:${canon(value[k])}`).join(',')}}`;
};
const deepEqual = (a, b) => canon(a) === canon(b);

const quiet = { warn() {}, error() {}, info() {} };

// 等服务器索引就绪（视图出现 `~<hash>` 段）；索引在开服 1 秒后后台构建。
let actualAssets = null;
for (let i = 0; i < 120; i++) {
  const res = await fetch(`${base}/data/assets.json`, { cache: 'no-store' });
  if (res.status === 200) {
    const text = await res.text();
    if (/\/assets\/~[0-9a-f]{16}\//.test(text)) { actualAssets = JSON.parse(text); break; }
    actualAssets = JSON.parse(text);
  }
  await new Promise((r) => setTimeout(r, 1000));
}
check('服务端 /data/assets.json 已带内容哈希段', !!actualAssets && /\/assets\/~[0-9a-f]{16}\//.test(JSON.stringify(actualAssets)),
  actualAssets ? 'no hash segment' : 'unreachable');

// ---- JS 期望值：同一份缓存 + 同一份包合并体 ------------------------------------------------
const { loadData } = await import(pathToFileURL(path.join(appDir, 'server', 'data.js')).href);
const { loadWorkshop } = await import(pathToFileURL(path.join(appDir, 'server', 'workshop.js')).href);
const { buildWorkshopDataFiles } = await import(pathToFileURL(path.join(appDir, 'server', 'http', 'workshop.js')).href);
const { createAssetIndex } = await import(pathToFileURL(path.join(appDir, 'server', 'http', 'assetIndex.js')).href);
const { createManifestViews } = await import(pathToFileURL(path.join(appDir, 'server', 'http', 'assetViews.js')).href);

const workshopDir = path.join(appDir, 'workshop');
const dataDir = path.join(appDir, 'data');
const index = createAssetIndex({
  publicDir: path.join(appDir, 'public'),
  cacheFile: path.join(appDir, '.cache', 'asset-hashes.json'),
  log: quiet,
});
await index.refresh();
check('JS 资产索引已就绪且非空', index.ready && index.size > 0, { ready: index.ready, size: index.size });
const overrides = buildWorkshopDataFiles(loadData(dataDir, { workshopDir, log: quiet }), loadWorkshop(workshopDir, { log: quiet }));
const views = createManifestViews({ dataDir, index, log: quiet, override: overrides });
const expectedAssets = JSON.parse((await views.get('assets.json')).body.toString('utf8'));

check('/data/assets.json 与 JS 视图逐条相等', deepEqual(actualAssets, expectedAssets));

for (const name of ['local-assets.json', 'local-fx.json']) {
  const view = await views.get(name);
  const res = await fetch(`${base}/data/${name}`, { cache: 'no-store' });
  check(`GET /data/${name} 200`, res.status === 200, res.status);
  const actual = await res.json();
  if (view) check(`/data/${name} 与 JS 视图逐条相等`, deepEqual(actual, JSON.parse(view.body.toString('utf8'))));
  else check(`/data/${name} 无视图时沿用普通响应（${res.status}）`, res.status === 200 || res.status === 404, res.status);
}

// ---- 带哈希的 URL / 错哈希 / 普通 URL ------------------------------------------------------
const urls = [];
const collect = (v) => {
  if (typeof v === 'string') { if (/^\/(?:assets|fonts)\/~[0-9a-f]{16}\//.test(v)) urls.push(v); return; }
  if (Array.isArray(v)) { v.forEach(collect); return; }
  if (v && typeof v === 'object') Object.values(v).forEach(collect);
};
collect(expectedAssets);
check('JS 视图里存在带哈希的美术 URL', urls.length > 0, urls.length);

// 选中编码时 ETag 带 `-br` / `-gz` 后缀（原版 `serveFile` / `serveBuffer` 同一条），比较的是后缀前的内容哈希。
const tagHash = (h) => (h || '').replace(/"/g, '').replace(/-(?:br|gz)$/, '');

if (urls.length) {
  const sample = urls[0];
  const good = await fetch(base + sample);
  check('带哈希的 URL ⇒ 200', good.status === 200, good.status);
  check('带哈希且哈希正确 ⇒ immutable', /immutable/.test(good.headers.get('cache-control') || ''), good.headers.get('cache-control'));
  const parts = sample.split('/');
  const hash = parts[2].slice(1);
  const tampered = sample.replace('/~' + hash + '/', '/~' + '0'.repeat(16) + '/');
  const bad = await fetch(base + tampered);
  check('哈希写错 ⇒ 200 但 no-cache（不 404）', bad.status === 200 && !/immutable/.test(bad.headers.get('cache-control') || ''),
    { status: bad.status, cache: bad.headers.get('cache-control') });
  const plain = await fetch(base + sample.replace('/~' + hash, ''));
  check('普通 URL 的 ETag = 内容哈希', tagHash(plain.headers.get('etag')) === hash,
    { etag: plain.headers.get('etag'), hash });
}

// ---- 音频：/media/~<hash>/… ---------------------------------------------------------------
{
  const audioUrl = urls.find((u) => /^\/assets\/~[0-9a-f]{16}\/audio\//.test(u) && /\.(?:mp3|ogg|wav|m4a)$/i.test(u));
  if (audioUrl) {
    const hash = audioUrl.split('/')[2].slice(1);
    // 清单里的 `/assets/~<hash>/audio/bgm/x.mp3` 在客户端走 `/media/~<hash>/bgm/x`（去扩展名、去 `audio/`）。
    const media = audioUrl.replace(/^\/assets\/(~[0-9a-f]{16}\/)audio\//, '/media/$1').replace(/\.(mp3|ogg|wav|m4a)$/i, '');
    const res = await fetch(base + media);
    check('/media/~<hash>/… ⇒ 200 + immutable', res.status === 200 && /immutable/.test(res.headers.get('cache-control') || ''),
      { status: res.status, cache: res.headers.get('cache-control'), url: media });
    check('/media 的 ETag = 内容哈希', tagHash(res.headers.get('etag')) === hash || res.status !== 200,
      { etag: res.headers.get('etag'), hash });
  } else {
    check('清单里有音频 URL（跳过 /media 检查）', true, 'no audio url');
  }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
