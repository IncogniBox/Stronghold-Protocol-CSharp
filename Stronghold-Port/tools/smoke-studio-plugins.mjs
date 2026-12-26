// tools/smoke-studio-plugins.mjs — 插件列表：`GET /studio/api/plugins`
// （`server/studio/index.js` 的 `listPlugins()`：`files.ids()/links()` + `registry.report()` + `readPluginManifest`）。
//
//   node tools/smoke-studio-plugins.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3337]
//
// 期望值：原版 registry（`createPluginRegistry`）扫同一批文件夹，`listPlugins` 的原句算出来的 JSON；
// 要求 C# 的体逐字节相同。第二个服务器跑一个临时 app（public/data/packs 是 junction，plugins/ 是自己的）。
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
const port = Number(argOf('--port') || 3337);

const { createPluginRegistry } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'registry.js')).href);
const { createPluginFiles } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'files.js')).href);
const { readPluginManifest } = await import(pathToFileURL(path.join(appDir, 'shared', 'plugins', 'manifest.js')).href);

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const children = [];
function launch(dir, targetPort, extraErr) {
  const child = spawn('dotnet', [dll, '--app', dir, '--host', '127.0.0.1', '--port', String(targetPort)],
    { stdio: ['ignore', 'pipe', 'pipe'] });
  children.push(child);
  child.stderr.on('data', (d) => { extraErr.text += String(d); });
  return child;
}
function request(target, { method = 'GET' } = {}) {
  return new Promise((resolve, reject) => {
    const req = http.request({ host: '127.0.0.1', port: target.port, method, path: target.path,
      headers: { 'Accept-Encoding': 'identity' } }, (res) => {
      const chunks = [];
      res.on('data', (d) => chunks.push(d));
      res.on('end', () => resolve({ status: res.statusCode, headers: res.headers, body: Buffer.concat(chunks) }));
    });
    req.setTimeout(20000, () => req.destroy(new Error('timeout')));
    req.on('error', reject);
    req.end();
  });
}
async function waitUp(targetPort) {
  for (let i = 0; i < 160; i++) {
    await sleep(400);
    try { if ((await fetch(`http://127.0.0.1:${targetPort}/healthz`, { cache: 'no-store' })).ok) return true; } catch { /* 还没起 */ }
  }
  return false;
}

/** 原版 `listPlugins()`（原句照抄；只依赖 files / registry / readPluginManifest）。 */
function listPlugins(files, registry) {
  const report = registry.report();
  const linked = files.links().map((id) => {
    const entry = registry.plugin(id);
    const skipped = report.skipped.find((k) => k.where === `plugins/${id}/`);
    return {
      id, name: id, version: null, class: null, linked: true, status: entry && entry.source === 'plugins' ? entry.status : 'skipped',
      problems: skipped ? skipped.problems.length : 0, warnings: 0, codes: skipped ? [...new Set((skipped.issues || []).map((i) => i.code))] : [],
    };
  });
  return [...files.ids().map((id) => {
    let name = id;
    let version = null;
    let cls = null;
    try {
      const m = JSON.parse(fs.readFileSync(files.stat(id, 'plugin.json').abs, 'utf8'));
      const r = readPluginManifest(m, { id });
      const d = r.manifest || r.draft;
      if (d) { name = d.name; version = d.version || null; cls = d.class; }
    } catch { /* no readable manifest: listed by its id */ }
    const entry = registry.plugin(id);
    const skipped = report.skipped.find((k) => k.where === `plugins/${id}/`);
    const loaded = !!(entry && entry.source === 'plugins');
    return {
      id, name, version, class: cls, status: loaded ? entry.status : 'skipped',
      problems: skipped ? skipped.problems.length : 0, warnings: report.warnings.filter((w) => w.where === `plugins/${id}/`).length,
      codes: skipped ? [...new Set((skipped.issues || []).map((i) => i.code))] : [],
    };
  }), ...linked].sort((a, b) => (a.id < b.id ? -1 : a.id > b.id ? 1 : 0));
}

try {
  const err1 = { text: '' };
  launch(appDir, port, err1);
  let up = await waitUp(port);
  check('服务器起来', up, err1.text.slice(-600));
  if (up) {
    // 发行包的 plugins/ 里只有 _template：表是空的
    const r0 = await request({ port, path: '/studio/api/plugins' });
    const want0 = JSON.stringify({ plugins: [] });
    check(`发行包：200 + 空表（${Buffer.byteLength(want0)} 字节）`,
      r0.status === 200 && r0.body.toString('utf8') === want0,
      { status: r0.status, got: r0.body.toString('utf8').slice(0, 300) });

    // 临时 app：自己的 plugins/（有效 cosmetic / 没有 plugin.json / 坏 JSON / 未知类 / junction）
    const tmpApp = path.resolve('artifacts', 'studio-plugins-app');
    fs.rmSync(tmpApp, { recursive: true, force: true });
    fs.mkdirSync(tmpApp, { recursive: true });
    for (const name of ['public', 'data', 'packs']) {
      const target = path.join(appDir, name);
      if (fs.existsSync(target)) fs.symlinkSync(target, path.join(tmpApp, name), 'junction');
    }
    const pluginsDir = path.join(tmpApp, 'plugins');
    fs.mkdirSync(pluginsDir, { recursive: true });
    const write = (id, file, text) => {
      fs.mkdirSync(path.join(pluginsDir, id), { recursive: true });
      if (text !== null) fs.writeFileSync(path.join(pluginsDir, id, file), text);
    };
    write('alpha', 'plugin.json', JSON.stringify({
      manifest: 2, name: { zh: '甲' }, version: '1.0.0', app: '>=0.3.0 <0.4.0', api: 2,
      class: 'cosmetic', scope: ['room'], permissions: ['assets.override'], assets: {},
    }));
    write('beta', null, null);
    write('gamma', 'plugin.json', '{ this is not json');
    write('zeta', 'plugin.json', JSON.stringify({
      manifest: 2, name: { zh: 'Z' }, version: '1.0.0', app: '>=0.3.0 <0.4.0', api: 2, class: 'nope',
    }));
    fs.symlinkSync(path.join(pluginsDir, 'alpha'), path.join(pluginsDir, 'delta'), 'junction');

    const registry = createPluginRegistry({
      publicDir: path.join(tmpApp, 'public'), dataDir: path.join(tmpApp, 'data'),
      packsDir: path.join(tmpApp, 'packs'), pluginsDir,
    }, { log: { info() {}, warn() {} } });
    const files = createPluginFiles(pluginsDir);
    const want = JSON.stringify({ plugins: listPlugins(files, registry) });

    const pluginsPort = port + 1;
    const err2 = { text: '' };
    launch(tmpApp, pluginsPort, err2);
    const up2 = await waitUp(pluginsPort);
    check('临时 app 的服务器起来', up2, err2.text.slice(-600));
    if (up2) {
      const r = await request({ port: pluginsPort, path: '/studio/api/plugins' });
      check(`临时 app：200 + 体逐字节相同（${Buffer.byteLength(want)} 字节）`,
        r.status === 200 && r.body.toString('utf8') === want,
        { status: r.status, want: want.slice(0, 600), got: r.body.toString('utf8').slice(0, 600) });

      const head = await request({ port: pluginsPort, path: '/studio/api/plugins' }, { method: 'HEAD' });
      check('HEAD：无体、Content-Length = GET 体长、json + no-store',
        head.status === 200 && head.body.length === 0
          && Number(head.headers['content-length']) === r.body.length
          && head.headers['content-type'] === 'application/json; charset=utf-8'
          && head.headers['cache-control'] === 'no-store',
        { status: head.status, cl: head.headers['content-length'], get: r.body.length, ct: head.headers['content-type'] });
    }
  }
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
