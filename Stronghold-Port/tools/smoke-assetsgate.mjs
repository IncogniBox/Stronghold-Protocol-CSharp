// tools/smoke-assetsgate.mjs — **资源声明门**（`server/workshop.js assetsIssues` / `assetsMirrorIssues`）的装载期对拍。
//
// 合成 app（`tools/make-assetsgate-app.mjs`）：容器 / 清单 / 旁挂 sha256 / 镜像摘要各有一个坏包，good 全对。
// 期望：JS `loadWorkshop` 与服务器装载的是同一组包（只有 good）；坏包逐条点名同一个拒绝码；
// good 的错摘要镜像只点名停用（`ASSETS_MIRROR_DIGEST_MISMATCH`），包仍装载。
//
//   dotnet run --project src\Stronghold.Server -- --app artifacts\assetsgate-app --port 3137
//   node tools/smoke-assetsgate.mjs --port 3137 --app artifacts/assetsgate-app [--server-log <服务器输出文件>]
import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const port = argOf('--port') || '3137';
const appDir = argOf('--app') || path.join('artifacts', 'assetsgate-app');
const serverLog = argOf('--server-log');
const base = `http://127.0.0.1:${port}`;

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const canon = (v) => (v === null || typeof v !== 'object' ? JSON.stringify(v)
  : Array.isArray(v) ? `[${v.map(canon).join(',')}]`
    : `{${Object.keys(v).sort().map((k) => `${JSON.stringify(k)}:${canon(v[k])}`).join(',')}}`);
const deepEqual = (a, b) => canon(a) === canon(b);

// ---- JS 期望 --------------------------------------------------------------------------------
const { loadWorkshop } = await import(pathToFileURL(path.join(appDir, 'server', 'workshop.js')).href);
const quiet = { warn() {}, error() {}, info() {} };
const loaded = loadWorkshop(path.join(appDir, 'workshop'), { log: quiet });
const jsKept = loaded.packs.map((p) => p.id).sort();
const jsErrors = (loaded.errors || []).map((e) => `${e.pack}:${String(e.reason).split(':')[0].trim()}`).sort();
check('JS 期望：cacheonly / good 装载（cache-only 是策略，不是坏包）', deepEqual(jsKept, ['cacheonly', 'good']), jsKept);
const expectedErrors = [
  'baddigest:ASSETS_VERIFY_FAILED',
  'badsidecar:ASSETS_VERIFY_UNAVAILABLE',
  'good:ASSETS_MIRROR_DIGEST_MISMATCH',
  'nocontainer:ASSETS_BAD_CONTAINER',
  'nomanifest:ASSETS_BAD_MANIFEST',
  'nosidecar:ASSETS_VERIFY_UNAVAILABLE',
];
check('JS 期望：六条拒绝 / 停用逐条点名', deepEqual(jsErrors, expectedErrors), jsErrors);

// ---- 服务器的身份面：与 JS 装载的是同一组包 ------------------------------------------------
const ws = new WebSocket(`ws://127.0.0.1:${port}/ws`);
const buffered = [];
const waiters = new Map();
const waitFor = (type, ms = 20000) => {
  const hit = buffered.findIndex((m) => m.t === type);
  if (hit >= 0) return Promise.resolve(buffered.splice(hit, 1)[0]);
  return new Promise((resolve, reject) => {
    const timer = setTimeout(() => { waiters.delete(type); reject(new Error('等不到 ' + type)); }, ms);
    waiters.set(type, (m) => { clearTimeout(timer); waiters.delete(type); resolve(m); });
  });
};
ws.onmessage = (ev) => {
  const m = JSON.parse(String(ev.data));
  const waiter = waiters.get(m.t);
  if (waiter) waiter(m); else buffered.push(m);
};
await new Promise((resolve, reject) => {
  const timer = setTimeout(() => reject(new Error('连接超时（服务器没起？）')), 8000);
  ws.onopen = () => { clearTimeout(timer); resolve(); };
  ws.onerror = () => reject(new Error('连接失败'));
});
ws.send(JSON.stringify({ t: 'hello', name: '资源门对拍' }));
let welcomeFrame = null;
{
  const welcome = await waitFor('welcome');
  welcomeFrame = welcome;
  const ids = (welcome.mods?.packs || []).map((p) => p.id).sort();
  check('welcome.mods.packs = JS 装载集合', deepEqual(ids, jsKept), ids);
}
ws.close();
{
  const catalog = await (await fetch(`${base}/mods/catalog.json`, { cache: 'no-store' })).json();
  const ids = (catalog.packs || []).map((p) => p.id).sort();
  check('/mods/catalog.json packs = JS 装载集合', deepEqual(ids, jsKept), ids);
}
{
  const health = await (await fetch(`${base}/healthz`, { cache: 'no-store' })).json();
  check('/healthz.modPacks = 2', health.modPacks === 2, health.modPacks);
}

// ---- 资源服务面：`/workshop-resources/` + `welcome.modAssets` / `modFx` ------------------------
{
  const workshopDir = path.join(appDir, 'workshop');
  const containerBytes = readFileSync(path.join(workshopDir, 'good', 'res', 'pack.spresources'));
  const digest = createHash('sha256').update(containerBytes).digest('hex');
  const packs = loaded.packs.map((p) => (p.id === 'good' ? { ...p, assetsDigest: digest } : p));
  const { workshopResourceFilesFor, workshopModAssetsFrom, workshopModFxFrom, resourceServerPolicy } =
    await import(pathToFileURL(path.join(appDir, 'server', 'http', 'workshop.js')).href);
  const files = workshopResourceFilesFor(packs, workshopDir, { digests: new Map([['good', digest]]) });
  const jsAssets = workshopModAssetsFrom(files, packs);
  const jsFx = workshopModFxFrom(packs);
  const stripV = (u) => String(u).replace(/([?&])v=[^&]*/, '$1').replace(/[?&]$/, '');
  const norm = (list) => list.map((a) => ({
    pack: a.pack,
    container: stripV(a.container),
    manifest: stripV(a.manifest),
    digest: a.digest,
    serverPolicy: a.serverPolicy,
    verify: a.verify,
    ...(a.mirrors ? { mirrors: a.mirrors.map((m) => ({ id: m.id, base: m.base, sha256: m.sha256 })) } : {}),
  }));
  check('welcome.modAssets 与 JS workshopModAssetsFrom 一致（忽略 ?v= 缓存键）',
    deepEqual(norm(welcomeFrame.modAssets || []), norm(jsAssets)), welcomeFrame.modAssets);
  check('welcome.modFx 与 JS workshopModFxFrom 一致', deepEqual(welcomeFrame.modFx || [], jsFx), welcomeFrame.modFx);

  const expected = jsAssets[0] || {};
  {
    const res = await fetch(new URL(expected.container, base));
    const body = Buffer.from(await res.arrayBuffer());
    check('GET /workshop-resources 容器 200 + 字节一致',
      res.status === 200 && body.equals(containerBytes), { status: res.status, bytes: body.length });
    check('容器带装载期核对过的 X-SP-Resource-Sha256',
      res.headers.get('x-sp-resource-sha256') === digest, res.headers.get('x-sp-resource-sha256'));
    check('容器 Content-Type = application/octet-stream', res.headers.get('content-type') === 'application/octet-stream',
      res.headers.get('content-type'));
    check('容器 Cache-Control = no-cache', res.headers.get('cache-control') === 'no-cache', res.headers.get('cache-control'));
  }
  {
    const res = await fetch(new URL(expected.manifest, base));
    const text = await res.text();
    check('GET /workshop-resources 清单 200 + JSON 内容', res.status === 200 && text === '{}\n', text);
    check('清单不带 X-SP-Resource-Sha256', res.headers.get('x-sp-resource-sha256') === null,
      res.headers.get('x-sp-resource-sha256'));
  }
  {
    const res = await fetch(new URL(expected.container, base), { method: 'HEAD' });
    check('容器 HEAD 200 且无正文', res.status === 200 && (await res.arrayBuffer()).byteLength === 0, res.status);
  }
  {
    const res = await fetch(`${base}/workshop-resources/good/res/other.bin`);
    check('未注册的资源路径 404', res.status === 404, res.status);
  }

  // 进程级 `serverPolicy: "cache-only"`：`/assets` `/fonts` 整棵树 412，且连文件系统都不碰。
  const policies = new Map(loaded.packs.filter((p) => p && p.assets).map((p) => [p.id, p.assets.serverPolicy]));
  check('JS 期望：进程级 serverPolicy = cache-only', resourceServerPolicy(policies, { log: quiet }) === 'cache-only');
  for (const url of ['/assets/chars/char_1.png', '/assets', '/fonts/x.woff2']) {
    const res = await fetch(base + url);
    check(`cache-only ⇒ ${url} 412`, res.status === 412 && /Resource pack required/.test(await res.text()), res.status);
  }
  {
    const res = await fetch(`${base}/assets-status.json`, { cache: 'no-store' });
    check('cache-only 不影响 /assets-status.json', res.status === 200, res.status);
  }
}

// ---- 身份哈希：合成条 `assets.container.sha256` 进包 hash 与目录清单 ---------------------------
{
  const catalog = await (await fetch(`${base}/mods/catalog.json`, { cache: 'no-store' })).json();
  const byId = new Map((catalog.packs || []).map((p) => [p.id, p]));
  const jsById = new Map(loaded.packs.map((p) => [p.id, p]));
  const { modManifestDigest } = await import(pathToFileURL(path.join(appDir, 'shared', 'modIdentity.js')).href);

  check('catalog 包 hash = JS identifyPack 的 hash（两个包）',
    byId.get('good')?.hash === jsById.get('good')?.hash
      && byId.get('cacheonly')?.hash === jsById.get('cacheonly')?.hash,
    { good: [byId.get('good')?.hash, jsById.get('good')?.hash], cacheonly: [byId.get('cacheonly')?.hash, jsById.get('cacheonly')?.hash] });

  const digest = createHash('sha256')
    .update(readFileSync(path.join(appDir, 'workshop', 'good', 'res', 'pack.spresources'))).digest('hex');
  const good = byId.get('good');
  const row = (good?.files || []).find((f) => f.path === 'assets.container.sha256');
  check('catalog 列出合成条 assets.container.sha256', !!row, null);
  check('合成条 canonical = 容器摘要 / bytes = 64 / sha256 = sha256(摘要文本)',
    !!row && row.canonical === digest && row.bytes === 64
      && row.sha256 === createHash('sha256').update(digest).digest('hex'),
    row);
  {
    const res = await fetch(`${base}/mods/file/good/assets.container.sha256`);
    const text = await res.text();
    check('/mods/file 合成条载荷 = 摘要文本', res.status === 200 && text === digest, { status: res.status, text });
  }
  {
    const pairs = (good?.files || []).map((f) => ({ path: f.path, hash: f.canonical }));
    const rebuilt = modManifestDigest(pairs);
    check('客户端口径（目录 canonical 重建）复现 catalog hash', rebuilt === good?.hash, { rebuilt, hash: good?.hash });
    const without = modManifestDigest(pairs.filter((p) => p.path !== 'assets.container.sha256'));
    check('合成条参与包 hash（去掉它 hash 会变）', without !== good?.hash, { without, hash: good?.hash });
  }
}

// ---- 启动日志逐条点名（给了 --server-log 才比）---------------------------------------------
if (serverLog) {
  let log = readFileSync(serverLog, 'utf8');
  // cache-only 那一句走 `log.info`（stdout）：给了 `.err.log` 时把同目录的 `.out.log` 一并读进来。
  if (serverLog.endsWith('.err.log')) {
    try { log += '\n' + readFileSync(serverLog.slice(0, -'.err.log'.length) + '.out.log', 'utf8'); } catch { /* 没有 stdout 文件 */ }
  }
  for (const expected of expectedErrors) {
    const [packName, code] = expected.split(':');
    check(`日志点名 ${packName}: ${code}`,
      new RegExp(`\\[workshop\\] ${packName}: ${code}:`).test(log), null);
  }
  check('日志点名 serverPolicy cache-only 的声明者',
    /\[workshop\] serverPolicy "cache-only" declared by "cacheonly"/.test(log), null);
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
