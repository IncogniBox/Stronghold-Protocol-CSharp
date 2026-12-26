// tools/smoke-csp.mjs — 每条 HTTP 回答的安全头与站点 CSP（`server/http/common.js setSecurityHeaders` +
// `server/http/csp.js siteCsp`）。
//
//   node tools/smoke-csp.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll]
//
// 期望值直接来自原版的 `server/http/csp.js`（同一个 app 目录），因此比的是**同一份代码**算出来的串。
// 断言：
//   ① `/`、`/healthz`、`/data/chess.json`、404 都带 `X-Content-Type-Options: nosniff` 与
//      `Referrer-Policy: same-origin`；
//   ② 默认环境下 `Content-Security-Policy` 与 JS `siteCsp(publicDir)` **逐字符相等**（含 import map 的 sha256）；
//   ③ `SP_CSP=off` ⇒ 没有 CSP 头，nosniff / referrer 仍在；
//   ④ CDN 环境（`SP_CDN_BASE` + `SP_WORKSHOP_CDN`，另有一个非 http(s) 的 `SP_ASSET_CDN` 应被忽略）⇒
//      与 JS `siteCsp(publicDir, base, workshop)` 逐字符相等，且这些源只出现在 img / media / font / connect 里，
//      **不在** `script-src` 里。
import { spawn } from 'node:child_process';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const appDir = path.resolve(argOf('--app') || path.join('..', 'Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64', 'app'));
const dll = path.resolve(argOf('--dll') || path.join('artifacts', 'Stronghold.Server', 'bin', 'Debug', 'net9.0', 'Stronghold.Server.dll'));

const { siteCsp } = await import(pathToFileURL(path.join(appDir, 'server', 'http', 'csp.js')).href);
const publicDir = path.join(appDir, 'public');

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

/** 起一台服务器；`envs` 只作用于这个子进程。 */
async function startServer(port, envs = {}) {
  const child = spawn('dotnet', [dll, '--app', appDir, '--port', String(port)], {
    stdio: ['ignore', 'pipe', 'pipe'],
    env: { ...process.env, ...envs },
  });
  let out = '';
  child.stdout.on('data', (d) => { out += String(d); });
  child.stderr.on('data', (d) => { out += String(d); });
  for (let i = 0; i < 120; i++) {
    await sleep(500);
    try { if ((await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).ok) return child; } catch { /* 还没起来 */ }
  }
  child.kill();
  throw new Error('服务器没起来: ' + out.slice(-400));
}

const headerOf = async (port, p) => {
  const res = await fetch(`http://127.0.0.1:${port}${p}`, { cache: 'no-store', redirect: 'manual' });
  await res.arrayBuffer();
  return { status: res.status, csp: res.headers.get('content-security-policy'),
    nosniff: res.headers.get('x-content-type-options'), referrer: res.headers.get('referrer-policy') };
};

const children = [];
try {
  // ---- ① + ② 默认环境 -------------------------------------------------------------------
  {
    const port = 3195;
    children.push(await startServer(port));
    const expected = siteCsp(publicDir);
    for (const p of ['/', '/healthz', '/data/chess.json', '/no-such-page']) {
      const h = await headerOf(port, p);
      check(`${p} 带 nosniff + referrer same-origin`,
        h.nosniff === 'nosniff' && h.referrer === 'same-origin', h);
    }
    const root = await headerOf(port, '/');
    check('默认 CSP = JS siteCsp(publicDir)（逐字符）', root.csp === expected,
      { cs: root.csp, js: expected });
    check('CSP 含 import map 的 sha256 哈希', (expected.match(/'sha256-/g) || []).length > 0
      && root.csp === expected, { hashes: (expected.match(/'sha256-/g) || []).length });
  }

  // ---- ③ SP_CSP=off ---------------------------------------------------------------------
  {
    const port = 3196;
    children.push(await startServer(port, { SP_CSP: 'off' }));
    const root = await headerOf(port, '/');
    check('SP_CSP=off ⇒ 没有 CSP 头', root.csp === null, root.csp);
    check('SP_CSP=off 时 nosniff / referrer 仍在',
      root.nosniff === 'nosniff' && root.referrer === 'same-origin', root);
  }

  // ---- ④ CDN 环境 ------------------------------------------------------------------------
  {
    const port = 3197;
    const base = 'https://cdn.example.com/asset';
    const workshop = 'https://workshop.example.com/x';
    children.push(await startServer(port, {
      SP_CDN_BASE: base,
      SP_ASSET_CDN: 'ftp://not-http.invalid', // 非 http(s)：必须被忽略
      SP_WORKSHOP_CDN: workshop,
    }));
    // 让 `siteCsp` 的默认参数不受本进程环境影响：显式传参（与服务器那三条环境变量同值）。
    const expected = siteCsp(publicDir, base, workshop);
    const root = await headerOf(port, '/');
    check('CDN 环境 CSP = JS siteCsp(publicDir, base, workshop)（逐字符）', root.csp === expected,
      { cs: root.csp, js: expected });
    const script = (root.csp || '').split('; ').find((d) => d.startsWith('script-src')) || '';
    check('CDN 源不在 script-src 里', script && !/cdn\.example\.com|workshop\.example\.com/.test(script), script);
    check('CDN 源进了 img / media / font / connect',
      ['img-src', 'media-src', 'font-src', 'connect-src'].every((d) => {
        const part = (root.csp || '').split('; ').find((x) => x.startsWith(d)) || '';
        return part.includes('https://cdn.example.com') && part.includes('https://workshop.example.com');
      }), root.csp);
    check('非 http(s) 的 SP_ASSET_CDN 被忽略（不出现 not-http）',
      !(root.csp || '').includes('not-http.invalid'), root.csp);
  }
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
