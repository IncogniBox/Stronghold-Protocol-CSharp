// tools/smoke-studio-state.mjs — 一个插件的状态：`GET /studio/api/plugins/<id>`
// （`server/studio/index.js` 的 `stateOf` + `pack.js checkPluginFolder` + `files.js` + `fxAssets.js readFxManifest`）。
//
//   node tools/smoke-studio-state.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3339]
//
// 同一临时 app（public/data/packs 是 junction，plugins/ 是自己的）上，进程内起原版 `createStudio`（真 registry），
// 与 C# 服务器比较同一个 id 的状态体：要求**逐字节相同**。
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
const port = Number(argOf('--port') || 3339);

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

function request(target, { method = 'GET', headers = {} } = {}) {
  return new Promise((resolve, reject) => {
    const req = http.request({ host: '127.0.0.1', port: target.port, method, path: target.path,
      headers: { 'Accept-Encoding': 'identity', ...headers } }, (res) => {
      const chunks = [];
      res.on('data', (d) => chunks.push(d));
      res.on('end', () => resolve({ status: res.statusCode, headers: res.headers, body: Buffer.concat(chunks) }));
    });
    req.setTimeout(20000, () => req.destroy(new Error('timeout')));
    req.on('error', reject);
    req.end();
  });
}

const children = [];
try {
  const tmpApp = path.resolve('artifacts', 'studio-state-app');
  fs.rmSync(tmpApp, { recursive: true, force: true });
  fs.mkdirSync(tmpApp, { recursive: true });
  for (const name of ['public', 'data', 'packs']) {
    const target = path.join(appDir, name);
    if (fs.existsSync(target)) fs.symlinkSync(target, path.join(tmpApp, name), 'junction');
  }
  const pluginsDir = path.join(tmpApp, 'plugins');
  const mk = (id, rel, data) => {
    const abs = path.join(pluginsDir, id, ...rel.split('/'));
    fs.mkdirSync(path.dirname(abs), { recursive: true });
    fs.writeFileSync(abs, data);
  };
  const png = Buffer.alloc(64);
  for (let i = 0; i < png.length; i++) png[i] = (i * 11) % 256;
  const base = { manifest: 2, name: { zh: '甲' }, version: '1.0.0', app: '>=0.3.0 <0.4.0', api: 2 };

  mk('alpha', 'plugin.json', JSON.stringify({ ...base, class: 'cosmetic', scope: ['room'], permissions: ['assets.override'], assets: {} }));
  fs.mkdirSync(path.join(pluginsDir, 'beta'), { recursive: true });
  mk('gamma', 'plugin.json', '{ this is not json');
  mk('delta', 'plugin.json', JSON.stringify({ ...base, class: 'cosmetic', scope: ['room'], permissions: ['assets.override'], assets: {} }));
  fs.symlinkSync(path.join(appDir, 'public'), path.join(pluginsDir, 'delta', 'linkdir'), 'junction');
  mk('eps', 'plugin.json', JSON.stringify({ manifest: 2, name: { zh: '坏' }, app: '>=0.3.0 <0.4.0', api: 2, class: 'cosmetic' }));
  mk('eta', 'plugin.json', JSON.stringify({
    ...base, class: 'cosmetic', scope: ['room'], permissions: ['assets.override'],
    assets: { chars: { char_102_texas: { avatar: 'art/char_102_texas/avatar.png' } } },
  }));
  mk('eta', 'art/char_102_texas/avatar.png', png);
  mk('theta', 'plugin.json', JSON.stringify({
    ...base, class: 'ui', scope: ['personal'], permissions: ['ui.frame'], slots: ['hud.right'], entry: { client: 'ui/index.html' },
  }));
  mk('theta', 'ui/index.html', '<!doctype html><title>x</title><div id="label">x</div>');
  mk('kappa', 'plugin.json', JSON.stringify({
    ...base, class: 'lang', lang: 'en', scope: ['personal'], files: { ui: 'en.json' },
  }));
  mk('kappa', 'en.json', JSON.stringify({ hello: 'Hello' }));

  // 内容类 + 干员特性 DSL（`pack.js` 的 `operators.some(hasOperatorTrait)` 分枝）：引用缺失物品 →
  // 内容集报 PLUGIN_DATA_REFERENCE（原版只在特性分枝里跑这次 buildContentSet）。
  const contentBase = { manifest: 2, version: '1.0.0', app: '>=0.3.0 <0.4.0', api: 1, class: 'content', scope: ['room'] };
  mk('trait-dep', 'plugin.json', JSON.stringify({
    ...contentBase, id: 'trait-dep', name: { zh: '依赖' }, permissions: ['data.add'], data: ['records.json'],
  }));
  mk('trait-dep', 'records.json', JSON.stringify({ records: 1, entries: [
    { file: 'items', id: 'item_x_trait_dep_gift', base: 'chess_item_3_07_e_a', set: {} },
  ] }));
  mk('demo', 'plugin.json', JSON.stringify({
    ...contentBase, id: 'demo', name: { zh: '演示' }, permissions: ['data.add', 'data.patch', 'dsl'], operators: ['op.json'],
  }));
  mk('demo', 'op.json', JSON.stringify({
    op: 1, charId: 'char_4145_ulpia',
    trait: { desc: 'Synthetic', dsl: { dsl: 1, meta: { on: [{ when: 'gain', do: [{ gainItem: { item: 'missing_item' } }] }] } } },
  }));

  const { createPluginRegistry } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'registry.js')).href);
  const { createStudio } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'index.js')).href);
  const registry = createPluginRegistry({
    publicDir: path.join(tmpApp, 'public'), dataDir: path.join(tmpApp, 'data'),
    packsDir: path.join(tmpApp, 'packs'), pluginsDir,
  }, { log: { info() {}, warn() {} } });
  const jsStudio = createStudio({
    publicDir: path.join(tmpApp, 'public'), pluginsDir, dataDir: path.join(tmpApp, 'data'),
    registry, mode: 'lan', log: { info() {}, warn() {}, error() {} },
  });
  const jsPort = port;
  const jsServer = http.createServer((req, res) => {
    const i = req.url.indexOf('?');
    const raw = i >= 0 ? req.url.slice(0, i) : req.url;
    const q = i >= 0 ? req.url.slice(i + 1) : '';
    jsStudio.handle(req, res, raw, q).catch(() => res.destroy());
  });
  await new Promise((r) => jsServer.listen(jsPort, '127.0.0.1', r));

  const csPort = port + 1;
  const child = spawn('dotnet', [dll, '--app', tmpApp, '--host', '127.0.0.1', '--port', String(csPort)],
    { stdio: ['ignore', 'pipe', 'pipe'] });
  children.push(child);
  let err = '';
  child.stderr.on('data', (d) => { err += String(d); });
  let up = false;
  for (let i = 0; i < 160 && !up; i++) {
    await sleep(400);
    try { up = (await fetch(`http://127.0.0.1:${csPort}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
  }
  check('服务器起来', up, err.slice(-600));

  if (up) {
    for (const id of ['alpha', 'beta', 'gamma', 'delta', 'eps', 'eta', 'theta', 'kappa', 'demo', 'trait-dep']) {
      const p = '/studio/api/plugins/' + id;
      const a = await request({ port: jsPort, path: p });
      const b = await request({ port: csPort, path: p });
      if (id === 'gamma') {
        // 坏 JSON 的解析器文案由 V8 / C# 各自给出（不进协议）：比结构，文案换成占位符。
        const norm = (r) => r.body.toString('utf8')
          .replace(/not valid JSON \([^"]*\)/g, 'not valid JSON (X)')
          .replace(/JSON 期望[^"]*/g, 'X')
          .replace(/Expected [^"]*/g, 'X');
        check(`state gamma：200 + 结构相同（解析器文案是已知差异，${a.body.length} 字节）`,
          a.status === b.status && norm(a) === norm(b), { js: norm(a).slice(0, 600), cs: norm(b).slice(0, 600) });
        continue;
      }
      check(`state ${id}：${a.status} + 体逐字节相同（${a.body.length} 字节）`,
        a.status === b.status && a.body.equals(b.body),
        { status: [a.status, b.status], js: a.body.toString('utf8').slice(0, 800), cs: b.body.toString('utf8').slice(0, 800) });
    }
    const none = '/studio/api/plugins/zzz';
    const a = await request({ port: jsPort, path: none });
    const b = await request({ port: csPort, path: none });
    check(`state zzz：${a.status}（PLUGIN_UNKNOWN）`, a.status === b.status && a.body.equals(b.body),
      { status: [a.status, b.status], js: a.body.toString('utf8'), cs: b.body.toString('utf8') });
    const upper = '/studio/api/plugins/AAA';
    const c = await request({ port: jsPort, path: upper });
    const d = await request({ port: csPort, path: upper });
    check(`state AAA：${c.status}（PLUGIN_ID）`, c.status === d.status && c.body.equals(d.body),
      { status: [c.status, d.status], js: c.body.toString('utf8'), cs: d.body.toString('utf8') });
    const headJs = await request({ port: jsPort, path: '/studio/api/plugins/alpha' }, { method: 'HEAD' });
    const headCs = await request({ port: csPort, path: '/studio/api/plugins/alpha' }, { method: 'HEAD' });
    check('HEAD：无体、Content-Length = GET 体长',
      headCs.status === 200 && headCs.body.length === 0
        && headCs.headers['content-length'] === headJs.headers['content-length'],
      { js: headJs.headers['content-length'], cs: headCs.headers['content-length'] });
  }

  jsStudio.close();
  await new Promise((r) => jsServer.close(r));
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
