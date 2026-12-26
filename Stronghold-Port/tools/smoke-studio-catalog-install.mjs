// tools/smoke-studio-catalog-install.mjs — 目录安装：`POST /studio/api/catalog/install`
// （`index.js catalogInstall` + `server/plugins/install.js` + `zip.js`）。
//
//   node tools/smoke-studio-catalog-install.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3359]
//
// 两份同样的临时 app：原版 createStudio 跑 A、C# 跑 B。安装走**本机 https 服务**（自签 PFX + 下载白名单 +
// NODE_TLS_REJECT_UNAUTHORIZED=0），两边真的下载并写盘；逐条比较状态码 / 应答体 / 安装后的文件树。
import { execFileSync, spawn } from 'node:child_process';
import crypto from 'node:crypto';
import fs from 'node:fs';
import http from 'node:http';
import https from 'node:https';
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
const port = Number(argOf('--port') || 3359);

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const sha256 = (buf) => crypto.createHash('sha256').update(buf).digest('hex');

function request(target, { method = 'GET', headers = {}, body = null } = {}) {
  return new Promise((resolve, reject) => {
    const req = http.request({ host: '127.0.0.1', port: target.port, method, path: target.path,
      headers: { 'Accept-Encoding': 'identity', ...headers } }, (res) => {
      const chunks = [];
      res.on('data', (d) => chunks.push(d));
      res.on('end', () => resolve({ status: res.statusCode, headers: res.headers, body: Buffer.concat(chunks) }));
    });
    req.setTimeout(60000, () => req.destroy(new Error('timeout')));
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

/** 目录树 → ['rel:sha256']（排序），跳过 _incoming。 */
function treeHashes(dir) {
  const out = [];
  const walk = (abs, rel) => {
    let list;
    try { list = fs.readdirSync(abs, { withFileTypes: true }); } catch { return; }
    for (const d of list) {
      if (d.name === '_incoming') continue;
      const a = path.join(abs, d.name);
      const r = rel ? rel + '/' + d.name : d.name;
      if (d.isDirectory()) walk(a, r);
      else if (d.isFile()) out.push(r + ':' + sha256(fs.readFileSync(a)));
    }
  };
  walk(dir, '');
  return out.sort();
}

const children = [];
let httpsServer = null;
try {
  const appJs = path.resolve('artifacts', 'studio-catalog-install-js');
  const appCs = path.resolve('artifacts', 'studio-catalog-install-cs');
  makeApp(appJs);
  makeApp(appCs);

  const { zipFiles } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'zip.js')).href);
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

  // 本机 https 上游：下载白名单点名它，证书自签（两边都不校验）。
  const certDir = path.resolve('artifacts', 'studio-catalog-install-cert');
  fs.mkdirSync(certDir, { recursive: true });
  const pfxPath = path.join(certDir, 'cert.pfx');
  if (!fs.existsSync(pfxPath)) {
    const script = "$c = New-SelfSignedCertificate -DnsName '127.0.0.1','localhost' -CertStoreLocation Cert:\\CurrentUser\\My "
      + "-NotAfter (Get-Date).AddDays(2) -KeyExportPolicy Exportable; "
      + "$b = $c.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Pfx, 'sp-smoke'); "
      + "[System.IO.File]::WriteAllBytes('" + pfxPath.replace(/\\/g, '/') + "', $b); "
      + "Remove-Item -Path ('Cert:\\CurrentUser\\My\\' + $c.Thumbprint) -Force";
    execFileSync('powershell', ['-NoProfile', '-NonInteractive', '-Command', script], { stdio: 'ignore' });
  }
  const served = new Map();
  httpsServer = https.createServer({ pfx: fs.readFileSync(pfxPath), passphrase: 'sp-smoke' }, (req, res) => {
    const body = served.get(req.url);
    if (!body) { res.statusCode = 404; res.end('no'); return; }
    res.writeHead(200, { 'content-type': 'application/zip', 'content-length': String(body.length) });
    res.end(body);
  });
  await new Promise((r) => httpsServer.listen(0, '127.0.0.1', r));
  const upPort = httpsServer.address().port;
  process.env.SP_PLUGIN_DOWNLOAD_ALLOW = '127.0.0.1:' + upPort;
  process.env.NODE_TLS_REJECT_UNAUTHORIZED = '0';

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
    return request({ port: target === 'js' ? jsPort : csPort, path: '/studio/api/catalog/install' },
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

  const postNorm = async (label, bodyRaw, normalize) => {
    const a = await put('js', 'ok', bodyRaw);
    const b = await put('cs', 'ok', bodyRaw);
    const ja = normalize(a.body.toString('utf8'));
    const jb = normalize(b.body.toString('utf8'));
    check(`${label}：${a.status} + 体归一后相同`, a.status === b.status && ja === jb,
      { status: [a.status, b.status], js: ja.slice(0, 500), cs: jb.slice(0, 500) });
  };

  const sameTree = (label, id) => {
    const a = treeHashes(path.join(appJs, 'plugins', id));
    const b = treeHashes(path.join(appCs, 'plugins', id));
    check(`${label}：安装后的文件树相同`, a.length > 0 && a.join('\n') === b.join('\n'), { a, b });
  };

  if (up && jsKey && csKey) {
    let seq = 0;
    const publish = (bytes) => {
      const p = '/z' + (++seq) + '.zip';
      served.set(p, bytes);
      return 'https://127.0.0.1:' + upPort + p;
    };
    const manifest = (id, version) => JSON.stringify({
      manifest: 2, id, name: { zh: '冒烟', en: 'Smoke' }, version, app: '>=0.3.0 <0.4.0',
      api: 1, class: 'content', scope: ['room'], sourceLang: 'zh', license: 'CC0-1.0',
    });
    const zipOf = (entries) => zipFiles(entries.map(([name, data]) => ({ name, data: Buffer.from(data) })));

    const basic = zipOf([['plugin.json', manifest('smoke-basic', '1.0.0')], ['README.md', 'one']]);
    const basic2 = zipOf([['plugin.json', manifest('smoke-basic', '2.0.0')], ['README.md', 'two']]);
    const wrapped = zipOf([['smoke-wrap/plugin.json', manifest('smoke-wrap', '1.0.0')], ['smoke-wrap/README.md', 'w']]);
    const badJson = zipOf([['plugin.json', '{'], ['README.md', 'x']]);
    const badManifest = zipOf([['plugin.json', JSON.stringify({
      manifest: 2, id: 'smoke-bad', name: { zh: 'x', en: 'x' }, version: '1.0.0', app: '>=0.3.0 <0.4.0',
      api: 1, class: 'nope', scope: ['room'], sourceLang: 'zh', license: 'CC0-1.0',
    })]]);
    const noManifest = zipOf([['README.md', 'x']]);
    const traversal = zipOf([['../evil.txt', 'x']]);
    const caseDup = zipOf([['plugin.json', manifest('smoke-case', '1.0.0')], ['A.txt', '1'], ['a.txt', '2']]);
    const dupName = zipOf([['plugin.json', manifest('smoke-dup', '1.0.0')], ['x.txt', '1'], ['x.txt', '2']]);
    const encrypted = Buffer.from(basic);
    const zip64 = Buffer.from(basic);
    const symlink = Buffer.from(basic);
    {
      // central 目录第一项的偏移：改 flags / versionNeeded / 外部属性（只影响解析，不改数据）
      const eocd = encrypted.lastIndexOf(Buffer.from([0x50, 0x4b, 0x05, 0x06]));
      const central = encrypted.readUInt32LE(eocd + 16);
      encrypted.writeUInt16LE(encrypted.readUInt16LE(central + 8) | 0x1, central + 8);
      zip64.writeUInt16LE(45, central + 6);
      symlink.writeUInt32LE((0xa000 << 16) >>> 0, central + 38);
    }
    const notZip = Buffer.from('not a zip archive at all');

    const urlBasic = publish(basic);
    const urlBasic2 = publish(basic2);
    const urlWrapped = publish(wrapped);
    const urlBadJson = publish(badJson);
    const urlBadManifest = publish(badManifest);
    const urlNoManifest = publish(noManifest);
    const urlTraversal = publish(traversal);
    const urlCase = publish(caseDup);
    const urlDup = publish(dupName);
    const urlEnc = publish(encrypted);
    const urlZip64 = publish(zip64);
    const urlSymlink = publish(symlink);
    const urlNotZip = publish(notZip);

    const shaBasic = sha256(basic);
    const shaBasic2 = sha256(basic2);

    // ---- 抓取前 / 抓取中的错误 ------------------------------------------------------------------
    await post('没有 url（先判地址）', { sha256: shaBasic });
    await post('http 地址', { url: 'http://127.0.0.1/x.zip', sha256: shaBasic });
    await post('白名单外的端口', { url: 'https://127.0.0.1:1/x.zip', sha256: shaBasic });
    await post('没有 sha256', { url: urlBasic });
    await post('sha256 不是内容哈希', { url: urlBasic, sha256: 'abc' });
    await post('sha256 不匹配（422）', { url: urlBasic, sha256: sha256(basic2) });
    await post('bytes 不匹配（413）', { url: urlBasic, sha256: shaBasic, bytes: basic.length + 1 });
    await post('不是 zip（422）', { url: urlNotZip, sha256: sha256(notZip) });

    // ---- 安装成功 / 失败 ------------------------------------------------------------------------
    await post('安装普通插件（201）', { url: urlBasic, sha256: shaBasic });
    sameTree('安装普通插件', 'smoke-basic');
    await post('再装一次（409 已存在）', { url: urlBasic, sha256: shaBasic });
    await postNorm('强制升级（201，旧目录挪走）', { url: urlBasic2, sha256: shaBasic2, force: true },
      (s) => s.replace(/smoke-basic-\d{8}-\d{6}-\d{3}/g, 'smoke-basic-<stamp>'));
    sameTree('强制升级', 'smoke-basic');
    {
      const a = fs.readdirSync(path.join(appJs, 'plugins', '_replaced')).filter((x) => x.startsWith('smoke-basic-'));
      const b = fs.readdirSync(path.join(appCs, 'plugins', '_replaced')).filter((x) => x.startsWith('smoke-basic-'));
      check('强制升级：_replaced 各一份且内容相同', a.length === 1 && b.length === 1
        && treeHashes(path.join(appJs, 'plugins', '_replaced', a[0])).join('\n')
          === treeHashes(path.join(appCs, 'plugins', '_replaced', b[0])).join('\n'), { a, b });
    }
    await post('包装文件夹（201）', { url: urlWrapped, sha256: sha256(wrapped) });
    sameTree('包装文件夹', 'smoke-wrap');
    await post('期望 id 不符（422）', { url: urlWrapped, sha256: sha256(wrapped), id: 'other' });
    await post('plugin.json 不是 JSON（422）', { url: urlBadJson, sha256: sha256(badJson) });
    await post('清单校验失败（422）', { url: urlBadManifest, sha256: sha256(badManifest) });
    await post('没有 plugin.json（422）', { url: urlNoManifest, sha256: sha256(noManifest) });
    await post('路径穿越（422）', { url: urlTraversal, sha256: sha256(traversal) });
    await post('大小写重名（422）', { url: urlCase, sha256: sha256(caseDup) });
    await post('完全重名（422）', { url: urlDup, sha256: sha256(dupName) });
    await post('加密条目（422）', { url: urlEnc, sha256: sha256(encrypted) });
    await post('ZIP64（422）', { url: urlZip64, sha256: sha256(zip64) });
    await post('符号链接条目（422）', { url: urlSymlink, sha256: sha256(symlink) });

    // ---- 目录列表此时应看到已安装 ---------------------------------------------------------------
    const catalogDoc = {
      catalog: 1, name: 'After install',
      plugins: [
        { id: 'smoke-basic', name: 'Basic', version: '2.0.0', class: 'content', url: 'https://example.com/b.zip', sha256: shaBasic },
        { id: 'smoke-wrap', name: 'Wrap', version: '1.0.0', class: 'content', url: 'https://example.com/w.zip', sha256: sha256(wrapped) },
      ],
    };
    const listBody = Buffer.from(JSON.stringify({ text: JSON.stringify(catalogDoc) }));
    {
      const a = await request({ port: jsPort, path: '/studio/api/catalog' },
        { method: 'POST', headers: { 'X-SP-Studio': jsKey }, body: listBody });
      const b = await request({ port: csPort, path: '/studio/api/catalog' },
        { method: 'POST', headers: { 'X-SP-Studio': csKey }, body: listBody });
      check('安装后的目录注解：' + a.status + ' + 体逐字节相同', a.status === b.status && a.body.equals(b.body),
        { status: [a.status, b.status], js: a.body.toString('utf8').slice(0, 400), cs: b.body.toString('utf8').slice(0, 400) });
    }

    await post('钥匙不对（403）', { url: urlBasic, sha256: shaBasic }, { key: 'wrong' });
    await post('没有钥匙（404 页）', { url: urlBasic, sha256: shaBasic }, { key: 'none' });
  }

  jsStudio.close();
  await new Promise((r) => jsServer.close(r));
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
  try { httpsServer?.close(); } catch { /* 已关闭 */ }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
