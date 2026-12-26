// tools/smoke-studio-catalog.mjs — 社区插件目录：`POST /studio/api/catalog`
// （`index.js catalogList` + `shared/plugins/catalog.js` + `install.js installedPluginVersion`）。
//
//   node tools/smoke-studio-catalog.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3357]
//
// 两份同样的临时 app（data 是同一个 junction）：原版 createStudio 跑 A、C# 跑 B，逐条比较状态码与应答体（逐字节）。
// 起服后在两边各自的 plugins/ 里放真实目录 / 坏清单 / 链接，用来比 installed / updatable / incompatible 注解。
// 已知缺口：`{url}` 的公共 https 抓取未移植（两边只对「下载失败」与各类拒绝比）。
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import http from 'node:http';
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
const port = Number(argOf('--port') || 3357);

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

function request(target, { method = 'GET', headers = {}, body = null } = {}) {
  return new Promise((resolve, reject) => {
    const req = http.request({ host: '127.0.0.1', port: target.port, method, path: target.path,
      headers: { 'Accept-Encoding': 'identity', ...headers } }, (res) => {
      const chunks = [];
      res.on('data', (d) => chunks.push(d));
      res.on('end', () => resolve({ status: res.statusCode, headers: res.headers, body: Buffer.concat(chunks) }));
    });
    req.setTimeout(40000, () => req.destroy(new Error('timeout')));
    req.on('error', reject);
    if (body != null) req.write(body);
    req.end();
  });
}

function makeApp(root) {
  fs.rmSync(root, { recursive: true, force: true });
  fs.mkdirSync(root, { recursive: true });
  for (const name of ['public', 'data', 'packs']) {
    const target = path.join(appDir, name);
    if (fs.existsSync(target)) fs.symlinkSync(target, path.join(root, name), 'junction');
  }
  fs.mkdirSync(path.join(root, 'plugins'), { recursive: true });
}

const children = [];
try {
  const appJs = path.resolve('artifacts', 'studio-catalog-js');
  const appCs = path.resolve('artifacts', 'studio-catalog-cs');
  makeApp(appJs);
  makeApp(appCs);

  const { createPluginRegistry } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'registry.js')).href);
  const { createStudio } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'index.js')).href);
  const registryJs = createPluginRegistry({
    publicDir: path.join(appJs, 'public'), dataDir: path.join(appJs, 'data'),
    packsDir: path.join(appJs, 'packs'), pluginsDir: path.join(appJs, 'plugins'),
  }, { log: { info() {}, warn() {} } });
  const jsStudio = createStudio({
    publicDir: path.join(appJs, 'public'), pluginsDir: path.join(appJs, 'plugins'),
    dataDir: path.join(appJs, 'data'), registry: registryJs, mode: 'lan',
    log: { info() {}, warn() {}, error() {} },
  });
  const jsPort = port;
  const jsServer = http.createServer((req, res) => {
    const i = req.url.indexOf('?');
    const raw = i >= 0 ? req.url.slice(0, i) : req.url;
    const q = i >= 0 ? req.url.slice(i + 1) : '';
    jsStudio.handle(req, res, raw, q).catch(() => res.destroy());
  });
  await new Promise((r) => jsServer.listen(jsPort, '127.0.0.1', r));
  const jsKey = jsStudio.key;

  const csPort = port + 1;
  const child = spawn('dotnet', [dll, '--app', appCs, '--host', '127.0.0.1', '--port', String(csPort)],
    { stdio: ['ignore', 'pipe', 'pipe'] });
  children.push(child);
  let err = '';
  child.stderr.on('data', (d) => { err += String(d); });
  let up = false;
  for (let i = 0; i < 160 && !up; i++) {
    await sleep(400);
    try { up = (await fetch(`http://127.0.0.1:${csPort}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
  }
  const csKeyFile = path.join(appCs, 'plugins', '.studio-key');
  for (let i = 0; i < 40 && !fs.existsSync(csKeyFile); i++) await sleep(100);
  const csKey = fs.existsSync(csKeyFile) ? fs.readFileSync(csKeyFile, 'utf8').trim() : '';
  check('服务器起来（两把钥匙）', up && !!jsKey && !!csKey, { up, jsKey: !!jsKey, csKey: !!csKey, err: err.slice(-300) });

  const put = async (target, key, bodyRaw) => {
    const payload = Buffer.from(typeof bodyRaw === 'string' ? bodyRaw : JSON.stringify(bodyRaw));
    const headers = key === 'ok' ? { 'X-SP-Studio': target === 'js' ? jsKey : csKey }
      : key === 'wrong' ? { 'X-SP-Studio': 'nope' } : {};
    return request({ port: target === 'js' ? jsPort : csPort, path: '/studio/api/catalog' },
      { method: 'POST', headers, body: payload });
  };

  const post = async (label, bodyRaw, { key = 'ok' } = {}) => {
    const a = await put('js', key, bodyRaw);
    const b = await put('cs', key, bodyRaw);
    let at = -1;
    if (!a.body.equals(b.body)) {
      const n = Math.min(a.body.length, b.body.length);
      for (let i = 0; i < n; i++) if (a.body[i] !== b.body[i]) { at = i; break; }
      if (at < 0 && a.body.length !== b.body.length) at = n;
    }
    check(`${label}：${a.status} + 体逐字节相同`, a.status === b.status && a.body.equals(b.body),
      { status: [a.status, b.status], diff: at,
        js: at < 0 ? '' : a.body.subarray(Math.max(0, at - 300), at + 400).toString('utf8'),
        cs: at < 0 ? '' : b.body.subarray(Math.max(0, at - 300), at + 400).toString('utf8') });
  };

  if (up && jsKey && csKey) {
    // 起服后再放插件文件夹（两边一样），目录注解按此刻的 plugins/<id>/plugin.json 读。
    const install = (root, id, versionJson) => {
      const dir = path.join(root, 'plugins', id);
      fs.mkdirSync(dir, { recursive: true });
      fs.writeFileSync(path.join(dir, 'plugin.json'), versionJson);
    };
    for (const root of [appJs, appCs]) {
      install(root, 'cat-installed', JSON.stringify({ id: 'cat-installed', version: '1.0.0' }));
      install(root, 'cat-upd', JSON.stringify({ id: 'cat-upd', version: '1.0.0' }));
      install(root, 'cat-badapp', JSON.stringify({ id: 'cat-badapp', version: '1.0.0' }));
      install(root, 'cat-broken', 'not json');
      const target = path.join(root, '_link-target');
      fs.mkdirSync(target, { recursive: true });
      fs.writeFileSync(path.join(target, 'plugin.json'), JSON.stringify({ id: 'cat-link', version: '9.9.9' }));
      fs.symlinkSync(target, path.join(root, 'plugins', 'cat-link'), 'junction');
    }

    const hex = (ch) => ch.repeat(64);
    const doc = {
      catalog: 1,
      name: 'Test Catalogue',
      plugins: [
        { id: 'cat-new', name: 'New', version: '1.0.0', class: 'content', url: 'https://example.com/new.zip', sha256: hex('a') },
        { id: 'cat-installed', name: 'Installed', version: '1.0.0', class: 'cosmetic', url: 'https://example.com/i.zip',
          sha256: hex('b'), bytes: 1234, description: 'x', homepage: 'https://example.com/h', license: 'MIT', authors: 'A' },
        { id: 'cat-upd', name: 'Upd', version: '2.0.0', class: 'content', url: 'https://example.com/u.zip',
          sha256: hex('c'), app: '^0.3.0', authors: ['A', 'B'] },
        { id: 'cat-badapp', name: 'Badapp', version: '1.0.0', class: 'content', url: 'https://example.com/b.zip',
          sha256: hex('d'), app: '>=99.0.0' },
        { id: 'cat-broken', name: 'Broken', version: '1.0.0', class: 'content', url: 'https://example.com/x.zip', sha256: hex('e') },
        { id: 'cat-link', name: 'Link', version: '9.9.9', class: 'content', url: 'https://example.com/l.zip', sha256: hex('f') },
        { id: 'cat-custom', name: 'Custom', version: '1.0.0', class: 'content', url: 'https://example.com/c.zip',
          sha256: hex('1'), app: '~0.3' },
      ],
    };
    const variant = (f) => {
      const d = JSON.parse(JSON.stringify(doc));
      f(d);
      return d;
    };

    await post('目录对象（available / installed / updatable / incompatible / 读不出 / 链接）', { catalog: doc });
    await post('目录文本（与对象同一份）', { text: JSON.stringify(doc) });
    await post('目录文本 + $schema', { text: JSON.stringify(variant((d) => { d.$schema = 'https://example.com/catalog.schema.json'; })) });
    await post('目录文本不是 JSON', { text: 'nope' });
    await post('catalog 不是对象', { catalog: [] });
    await post('空对象（没有 url / text / catalog）', {});
    await post('顶层缺字段', { text: '{}' });
    await post('未知顶层字段', { text: JSON.stringify(variant((d) => { d.extra = 1; })) });
    await post('未知条目字段', { text: JSON.stringify(variant((d) => { d.plugins[0].wat = 1; })) });
    await post('重复 id', { text: JSON.stringify(variant((d) => { d.plugins[1].id = 'cat-new'; })) });
    await post('版本不是 semver', { text: JSON.stringify(variant((d) => { d.plugins[0].version = 'one'; })) });
    await post('url 不是 https', { text: JSON.stringify(variant((d) => { d.plugins[0].url = 'http://example.com/x.zip'; })) });
    await post('sha256 不是 64 位小写十六进制', { text: JSON.stringify(variant((d) => { d.plugins[0].sha256 = 'ABC'; })) });
    await post('app 不是版本范围', { text: JSON.stringify(variant((d) => { d.plugins[0].app = 'later'; })) });
    await post('authors 空表', { text: JSON.stringify(variant((d) => { d.plugins[0].authors = []; })) });
    await post('bytes 不是整数', { text: JSON.stringify(variant((d) => { d.plugins[0].bytes = 1.5; })) });
    await post('条目不是对象', { text: JSON.stringify(variant((d) => { d.plugins[0] = 5; })) });
    await post('url 分支：不是 https', { url: 'http://example.com/catalog.json' });
    await post('url 分支：回环地址', { url: 'https://127.0.0.1/catalog.json' });
    await post('url 分支：IPv6 回环字面量', { url: 'https://[::1]/catalog.json' });
    await post('url 分支：私网地址', { url: 'https://192.168.1.1/catalog.json' });
    await post('url 分支：链路本地地址', { url: 'https://169.254.1.1/catalog.json' });
    await post('url 分支：localhost 单标签', { url: 'https://localhost/catalog.json' });
    await post('url 分支：非 443 端口', { url: 'https://example.com:8443/catalog.json' });
    await post('url 分支：公共但抓取失败（502）', { url: 'https://example.invalid/catalog.json' });
    await post('体不是 JSON', 'nope');
    await post('体是数组', '[1]');
    await post('钥匙不对（403）', { catalog: doc }, { key: 'wrong' });
    await post('没有钥匙（404 页）', { catalog: doc }, { key: 'none' });
  }

  jsStudio.close();
  await new Promise((r) => jsServer.close(r));
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);

