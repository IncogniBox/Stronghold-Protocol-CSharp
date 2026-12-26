// tools/smoke-assetpack.mjs — 「大型资源」备用源的同源代理（`server/assetPack.js` → `/asset-pack/<file>`）的对拍。
//
// 合成 app 的 `data/asset-pack.json` 指向一个**本地假上游**（本脚本自己起的 127.0.0.1:3199）：
//   * `g.zip`        —— releaseBase 命中；
//   * `fallback.zip` —— releaseBase 404、mirror 命中（按序回退）；
//   * `big.zip`      —— 上游声明的体积超过 `bytes × 1.2` 的上限（拒）；
//   * `missing.zip`  —— 全部源 404（502 并逐源点名，含两条不合格 mirror 的理由）；
//   * `nope.zip` / 路径带分隔符 —— 白名单外的名字（404）；
//   * 限流：每客户端地址每秒 1、突发 2（第三个立刻 429）。
// 另有一个没有 `data/asset-pack.json` 的 app：端点必须回 404 NOT_CONFIGURED。
//
//   dotnet run --project src\Stronghold.Server -- --app artifacts\assetpack-app --port 3111
//   dotnet run --project src\Stronghold.Server -- --app artifacts\assetpack-no-config --port 3112
//   node tools/smoke-assetpack.mjs --port 3111 --no-config-port 3112
import http from 'node:http';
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
const port = argOf('--port') || '3111';
const noConfigPort = argOf('--no-config-port') || '3112';
const appDir = argOf('--app') || path.join('artifacts', 'assetpack-app');
const base = `http://127.0.0.1:${port}`;
const noConfigBase = `http://127.0.0.1:${noConfigPort}`;
const upstreamPort = 3199;

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const PAYLOAD = Buffer.alloc(4096, 7);
const upstream = http.createServer((req, res) => {
  const url = req.url || '';
  const send = (status, bytes) => {
    res.writeHead(status, { 'Content-Type': 'application/zip', 'Content-Length': bytes ? bytes.length : 0 });
    if (req.method === 'HEAD' || !bytes) res.end();
    else res.end(bytes);
  };
  if (url === '/up/v1/g.zip') return send(200, PAYLOAD);
  if (url === '/mirror/fallback.zip') return send(200, PAYLOAD);
  if (url === '/up/v1/big.zip') return send(200, Buffer.alloc(100, 1));
  return send(404, null);
});
await new Promise((resolve, reject) => {
  upstream.once('error', reject);
  upstream.listen(upstreamPort, '127.0.0.1', resolve);
});

try {
  // ---- 1. 正常下载 ------------------------------------------------------------------------
  {
    const res = await fetch(`${base}/asset-pack/g.zip`);
    const body = Buffer.from(await res.arrayBuffer());
    check('g.zip ⇒ 200', res.status === 200, res.status);
    check('g.zip 的字节与上游一致', body.length === PAYLOAD.length && body.equals(PAYLOAD), { got: body.length });
    check('g.zip 的 Content-Type = application/zip 且 no-store',
      res.headers.get('content-type') === 'application/zip' && /no-store/.test(res.headers.get('cache-control') || ''),
      { type: res.headers.get('content-type'), cache: res.headers.get('cache-control') });
    check('g.zip 带 Content-Length', res.headers.get('content-length') === String(PAYLOAD.length), res.headers.get('content-length'));
  }
  await sleep(1100);
  {
    const res = await fetch(`${base}/asset-pack/g.zip`, { method: 'HEAD' });
    const text = await res.text();
    check('HEAD g.zip ⇒ 200 且无正文', res.status === 200 && text.length === 0, { status: res.status, body: text.length });
  }
  await sleep(1100);
  // ---- 2. 按序回退 ------------------------------------------------------------------------
  {
    const res = await fetch(`${base}/asset-pack/fallback.zip`);
    const body = Buffer.from(await res.arrayBuffer());
    check('fallback.zip：releaseBase 404 后 mirror 命中（200）', res.status === 200 && body.equals(PAYLOAD), res.status);
  }
  await sleep(1100);
  // ---- 3. 体积上限 ------------------------------------------------------------------------
  {
    const res = await fetch(`${base}/asset-pack/big.zip`);
    const body = await res.json();
    check('big.zip：声明的体积超过上限 ⇒ 502', res.status === 502 && body.error === 'UPSTREAM_FAILED', { status: res.status, body });
    check('big.zip 的失败理由点名体积上限',
      (body.tried || []).some((t) => /over the 12 byte cap/.test(t.reason || '')), body.tried);
  }
  await sleep(1100);
  // ---- 4. 全源失败 ------------------------------------------------------------------------
  const missingBody = await (async () => {
    const res = await fetch(`${base}/asset-pack/missing.zip`);
    const body = await res.json();
    check('missing.zip：全部源 404 ⇒ 502 且体里点名文件', res.status === 502 && body.error === 'UPSTREAM_FAILED' && body.file === 'missing.zip',
      { status: res.status, body });
    const reasons = (body.tried || []).map((t) => t.reason || '');
    check('tried 同时含 releaseBase / mirror 与两条不合格前缀的理由',
      reasons.some((r) => r === 'HTTP 404')
      && reasons.filter((r) => r === 'HTTP 404').length >= 2
      && reasons.some((r) => r.includes('..'))
      && reasons.some((r) => r.includes('userinfo')),
      body.tried);
    return body;
  })();
  // ---- 4b. 候选表与 JS 的纯函数逐条一致（前缀锚定 / SSRF 判据）-----------------------------
  {
    const mod = await import(pathToFileURL(path.join(appDir, 'server', 'assetPack.js')).href);
    const config = JSON.parse(readFileSync(path.join(appDir, 'data', 'asset-pack.json'), 'utf8'));
    const jsCandidates = mod.upstreamCandidates(config, 'missing.zip');
    check('候选源数量与 JS upstreamCandidates 一致', (missingBody.tried || []).length === jsCandidates.length,
      { cs: (missingBody.tried || []).length, js: jsCandidates.length });
    let same = true;
    for (let i = 0; i < Math.max(jsCandidates.length, (missingBody.tried || []).length); i++) {
      const a = (missingBody.tried || [])[i] || {};
      const b = jsCandidates[i] || {};
      if (a.source !== b.source || a.url !== b.url) { same = false; break; }
      // 被拒的源理由逐字一致；合格的源在运行时是「取失败的理由」（HTTP 404），不比。
      if (b.reason != null && a.reason !== b.reason) { same = false; break; }
    }
    check('每个候选的 source / url / 被拒理由与 JS 一致', same, { cs: missingBody.tried, js: jsCandidates });
  }
  await sleep(1100);
  // ---- 5. 白名单 / 路径 -------------------------------------------------------------------
  {
    const nope = await fetch(`${base}/asset-pack/nope.zip`);
    check('未声明的文件名 ⇒ 404 NOT_FOUND', nope.status === 404 && (await nope.json()).error === 'NOT_FOUND', nope.status);
  }
  await sleep(1100);
  {
    const sep = await fetch(`${base}/asset-pack/sub/g.zip`);
    check('带路径分隔符的文件名 ⇒ 404', sep.status === 404, sep.status);
  }
  await sleep(1100);
  // ---- 6. 限流（每秒 1、突发 2）------------------------------------------------------------
  {
    const first = await fetch(`${base}/asset-pack/g.zip`);
    const second = await fetch(`${base}/asset-pack/g.zip`);
    check('突发内前两个请求放行', first.status === 200 && second.status === 200, { first: first.status, second: second.status });
    const third = await fetch(`${base}/asset-pack/g.zip`);
    const body = await third.json();
    check('第三个立刻 ⇒ 429 RATE（并带 Retry-After）',
      third.status === 429 && body.error === 'RATE' && third.headers.get('retry-after') === '1',
      { status: third.status, body, retry: third.headers.get('retry-after') });
  }
  // ---- 7. 没有配置 ------------------------------------------------------------------------
  {
    const res = await fetch(`${noConfigBase}/asset-pack/g.zip`);
    check('没有 data/asset-pack.json ⇒ 404 NOT_CONFIGURED', res.status === 404 && (await res.json()).error === 'NOT_CONFIGURED',
      res.status);
  }
} finally {
  upstream.close();
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
