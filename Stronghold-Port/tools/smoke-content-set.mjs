// tools/smoke-content-set.mjs — 原生内容集的清单与插件目录（`server/http/static.js` 的 `/cs/`、`/plugins/index.json`）。
//
//   node tools/smoke-content-set.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll]
//
// 期望值来自原版：`computeVanillaContent({ simDir, sharedDir, dataDir, shim: DATA_SHIM_JS })` +
// `contentIndexOf(content)` 与注册表的 `pluginIndex({ vanilla: cs })`（目录里含语言包，见第 58 批）。断言：
//   ① `/cs/<cs16>/index.json` 与 JS `contentIndexOf` **逐字段相同**（sim/simFiles/data 的 URL·sha·bytes / v / app /
//      vanilla / plugins / settings）；
//   ② 它的 `Cache-Control` 是 immutable、ETag = `"cs-<cs16>-v1"`，带 If-None-Match ⇒ 304；
//   ③ 别的内容摘要 / `/cs/<cs16>/其它文件` ⇒ 404（本服务器没有带玩法插件的内容集）；
//   ④ `/plugins/index.json` 与原版 `registry.pluginIndex({ vanilla: cs })` 逐字段相同，`cache-control: no-store`。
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
const port = Number(argOf('--port') || 3206);

const { computeVanillaContent, contentIndexOf } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'identity.js')).href);
const { DATA_SHIM_JS } = await import(pathToFileURL(path.join(appDir, 'server', 'http', 'static.js')).href);
const { createPluginRegistry } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'registry.js')).href);

const content = computeVanillaContent({
  simDir: path.join(appDir, 'server', 'sim'),
  sharedDir: path.join(appDir, 'shared'),
  dataDir: path.join(appDir, 'data'),
  shim: DATA_SHIM_JS,
  log: { warn() {} },
});
const cs16 = content.cs.slice(0, 16);
// `/plugins/index.json` 的期望值：原版服务器的注册表（`server/index.js` 建的就是这一个）的目录正文 ——
// 它按 JS 的语义**包含**语言包（`source: 'i18n'`），不是只列 plugins/。
const registry = createPluginRegistry({
  publicDir: path.join(appDir, 'public'),
  dataDir: path.join(appDir, 'data'),
  packsDir: path.join(appDir, 'packs'),
  pluginsDir: path.join(appDir, 'plugins'),
}, { log: { info() {}, warn() {}, error() {} } });
registry.refresh(true);
const expectedPluginIndex = registry.pluginIndex({ vanilla: content.cs });

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const canon = (v) => (v === null || typeof v !== 'object' ? JSON.stringify(v)
  : Array.isArray(v) ? `[${v.map(canon).join(',')}]`
    : `{${Object.keys(v).sort().map((k) => `${JSON.stringify(k)}:${canon(v[k])}`).join(',')}}`);

const child = spawn('dotnet', [dll, '--app', appDir, '--port', String(port)], { stdio: ['ignore', 'pipe', 'pipe'] });
let out = '';
let err = '';
child.stdout.on('data', (d) => { out += String(d); });
child.stderr.on('data', (d) => { err += String(d); });
const exited = new Promise((res) => child.on('exit', (code) => res(code)));
let up = false;
for (let i = 0; i < 160 && !up; i++) {
  await sleep(500);
  try { up = (await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
}
const stop = async () => { try { child.kill(); } catch { /* 已退出 */ } await exited; };

try {
  check('服务器起来', up === true, err.slice(-400));
  if (up) {
    const res = await fetch(`http://127.0.0.1:${port}/cs/${cs16}/index.json`, { cache: 'no-store' });
    const got = await res.json();
    const expected = contentIndexOf(content);
    check('/cs/<cs16>/index.json 与 JS contentIndexOf 逐字段相同', canon(got) === canon(expected), { cs: got, js: expected });
    check('内容：data 的 URL 带 ?v=<sha 前 8 位>、simFiles 含 data.js',
      Object.values(got.data || {}).every((d) => /^\/data\/[^?]+\?v=[0-9a-f]{8}$/.test(d.url) && d.sha256?.length === 64)
        && !!(got.simFiles || {})['data.js'], Object.keys(got.data || {}).length);
    check('Cache-Control = immutable', /max-age=31536000/.test(res.headers.get('cache-control') || ''), res.headers.get('cache-control'));
    check('ETag = "cs-<cs16>-v1"', res.headers.get('etag') === `"cs-${cs16}-v1"`, res.headers.get('etag'));
    const again = await fetch(`http://127.0.0.1:${port}/cs/${cs16}/index.json`, { headers: { 'if-none-match': `"cs-${cs16}-v1"` } });
    await again.arrayBuffer();
    check('If-None-Match ⇒ 304', again.status === 304, again.status);
    const wrong = await fetch(`http://127.0.0.1:${port}/cs/${'0'.repeat(16)}/index.json`);
    await wrong.arrayBuffer();
    check('别的内容摘要 ⇒ 404', wrong.status === 404, wrong.status);
    const extra = await fetch(`http://127.0.0.1:${port}/cs/${cs16}/chess.json`);
    await extra.arrayBuffer();
    check('/cs/<cs16>/其它文件 ⇒ 404（本服务器没有带插件的内容集）', extra.status === 404, extra.status);

    const pRes = await fetch(`http://127.0.0.1:${port}/plugins/index.json`, { cache: 'no-store' });
    const pGot = await pRes.json();
    check('/plugins/index.json 与原版 registry.pluginIndex({ vanilla }) 逐字段相同', canon(pGot) === canon(expectedPluginIndex),
      { cs: pGot, js: expectedPluginIndex });
    check('/plugins/index.json cache-control = no-store', (pRes.headers.get('cache-control') || '') === 'no-store', pRes.headers.get('cache-control'));
  }
} finally {
  await stop();
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
