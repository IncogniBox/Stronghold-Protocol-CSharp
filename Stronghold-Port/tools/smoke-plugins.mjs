// tools/smoke-plugins.mjs — 插件层第一片：`plugins/<id>/plugin.json`（manifest 2，lang 类）。
//
//   node tools/smoke-plugins.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll]
//
// 期望值来自原版 `createPluginRegistry` 对**同一个 app 目录**的 `refresh(true)`：`pluginIndex({ vanilla: cs })`
// （`/plugins/index.json`）、`index()`（`/packs/index.json`）与启动日志行。断言：
//   ① 真实安装：`/plugins/index.json` 与 JS 逐字段相同（只有 `plugins/_template`，所以 plugins 为空）；
//      启动日志没有 `[plugins]` 行；`/packs/index.json` 仍与 JS 相同；
//   ② 合成 app：语言插件被列出并服务它点名的文件；语言覆盖层挂到内置语种上（`uiOverlay` / `data`）；
//      坏清单被跳过并点名；依赖缺失 ⇒ `[plugins] … requires …` 警告；ui 插件的 frame 列进目录（slots / entry /
//      frameBytes / frameFiles / vs），`/p/<id>/<hash8>/…` 只服务 frame 文件并带 frame CSP，两个插件抢同一 slot ⇒ 警告；
//      cosmetic 插件的素材覆盖进目录（vs / artBytes），`/vs/<vs16>/overlay.json` 与 JS visualSet.doc 逐字段相同；
//      热重扫：放进去 / 删掉 / 改过的文件夹在下一次请求时跟着变（最多一秒后）；
//   ③ `[plugins]` / `[packs]` 启动日志行与 JS 逐字符相同。
import { spawn } from 'node:child_process';
import fs from 'node:fs';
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
const port = Number(argOf('--port') || 3207);
const tempApp = path.resolve('artifacts', 'plugins-app');

const { createPluginRegistry } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'registry.js')).href);
const { createVisualSets } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'visualSet.js')).href);
const { computeVanillaContent } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'identity.js')).href);
const { DATA_SHIM_JS } = await import(pathToFileURL(path.join(appDir, 'server', 'http', 'static.js')).href);
const { UI_FRAME_CSP } = await import(pathToFileURL(path.join(appDir, 'shared', 'plugins', 'ui.js')).href);
const { createHash } = await import('node:crypto');

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const canon = (v) => (v === null || typeof v !== 'object' ? JSON.stringify(v)
  : Array.isArray(v) ? `[${v.map(canon).join(',')}]`
    : `{${Object.keys(v).sort().map((k) => `${JSON.stringify(k)}:${canon(v[k])}`).join(',')}}`);

/** 原版对同一目录的扫描结果：两份索引与日志行。 */
function jsScan(app) {
  const logs = [];
  const warnings = [];
  const registry = createPluginRegistry({
    publicDir: path.join(app, 'public'),
    dataDir: path.join(app, 'data'),
    packsDir: path.join(app, 'packs'),
    pluginsDir: path.join(app, 'plugins'),
  }, { log: { info: (m) => logs.push(String(m)), warn: (m) => warnings.push(String(m)), error() {} } });
  registry.refresh(true);
  const content = computeVanillaContent({
    simDir: path.join(app, 'server', 'sim'),
    sharedDir: path.join(app, 'shared'),
    dataDir: path.join(app, 'data'),
    shim: DATA_SHIM_JS,
    log: { warn() {} },
  });
  return {
    packs: registry.index(),
    plugins: registry.pluginIndex({ vanilla: content.cs }),
    packsLine: logs.find((l) => l.startsWith('[packs] ')) || null,
    pluginsLine: logs.find((l) => l.startsWith('[plugins] ')) || null,
    warnings,
    registry,
  };
}

async function startServer(app, portNumber) {
  const child = spawn('dotnet', [dll, '--app', app, '--port', String(portNumber)], { stdio: ['ignore', 'pipe', 'pipe'] });
  let out = '';
  let err = '';
  child.stdout.on('data', (d) => { out += String(d); });
  child.stderr.on('data', (d) => { err += String(d); });
  const exited = new Promise((res) => child.on('exit', (code) => res(code)));
  let up = false;
  for (let i = 0; i < 160 && !up; i++) {
    await sleep(500);
    try { up = (await fetch(`http://127.0.0.1:${portNumber}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
  }
  const stop = async () => { try { child.kill(); } catch { /* 已退出 */ } await exited; };
  return { up, out, err, stop };
}

const children = [];
try {
  // ---- ① 真实安装 ----------------------------------------------------------------
  const expected = jsScan(appDir);
  const real = await startServer(appDir, port);
  children.push(real);
  check('真实安装：服务器起来', real.up === true, real.err.slice(-400));
  const res = await fetch(`http://127.0.0.1:${port}/plugins/index.json`, { cache: 'no-store' });
  const got = await res.json();
  check('/plugins/index.json 与 JS pluginIndex 逐字段相同', canon(got) === canon(expected.plugins), { cs: got, js: expected.plugins });
  check('真实安装：没有 source = plugins 的条目（只有 _template）',
    Array.isArray(got.plugins) && !got.plugins.some((p) => p.source === 'plugins'), got.plugins?.map((p) => p.id));
  check('/plugins/index.json cache-control = no-store', (res.headers.get('cache-control') || '') === 'no-store', res.headers.get('cache-control'));
  check('真实安装：启动日志没有 [plugins] 行',
    !real.out.split(/\r?\n/).some((l) => l.startsWith('[plugins] ')), real.out.split(/\r?\n/).filter((l) => l.startsWith('[')));
  const rPacks = await (await fetch(`http://127.0.0.1:${port}/packs/index.json`, { cache: 'no-store' })).json();
  check('真实安装：/packs/index.json 仍与 JS 相同', canon(rPacks) === canon(expected.packs), { cs: rPacks, js: expected.packs });
  check('真实安装：[packs] 行不变', real.out.split(/\r?\n/).includes(expected.packsLine), expected.packsLine);
  await real.stop();

  // ---- ② ③ 合成 app：语言插件 / 覆盖层 / 坏清单 / 缺依赖 ------------------------------
  fs.rmSync(tempApp, { recursive: true, force: true });
  fs.cpSync(path.resolve('artifacts', 'gates-app'), tempApp, { recursive: true });
  const plugDir = path.join(tempApp, 'plugins');

  fs.mkdirSync(path.join(plugDir, 'test-lang'), { recursive: true });
  fs.writeFileSync(path.join(plugDir, 'test-lang', 'ui.json'), JSON.stringify({ hello: '你好', bye: '再见' }));
  fs.writeFileSync(path.join(plugDir, 'test-lang', 'secret.json'), '{"hidden":true}');
  fs.writeFileSync(path.join(plugDir, 'test-lang', 'plugin.json'), JSON.stringify({
    manifest: 2, class: 'lang', lang: 'xx', name: 'Test Lang', englishName: 'Test Language',
    version: '1.0.0', sourceLang: 'zh', authors: ['tester'], files: { ui: 'ui.json' },
  }));

  fs.mkdirSync(path.join(plugDir, 'en-overlay'), { recursive: true });
  fs.writeFileSync(path.join(plugDir, 'en-overlay', 'ui.json'), JSON.stringify({ hello: 'Hi (overlay)' }));
  fs.writeFileSync(path.join(plugDir, 'en-overlay', 'data.json'), JSON.stringify({ hello: 'Hi (overlay data)' }));
  fs.writeFileSync(path.join(plugDir, 'en-overlay', 'plugin.json'), JSON.stringify({
    manifest: 2, class: 'lang', lang: 'en', name: 'English Overlay', englishName: 'English Overlay',
    version: '2.0.0', sourceLang: 'en', files: { ui: 'ui.json', data: 'data.json' },
  }));

  fs.mkdirSync(path.join(plugDir, 'needy'), { recursive: true });
  fs.writeFileSync(path.join(plugDir, 'needy', 'ui.json'), JSON.stringify({ a: 'b' }));
  fs.writeFileSync(path.join(plugDir, 'needy', 'plugin.json'), JSON.stringify({
    manifest: 2, class: 'lang', lang: 'yy', name: 'Needy Lang', version: '1.0.0',
    requires: { nothere: '>=1.0.0' }, files: { ui: 'ui.json' },
  }));

  fs.mkdirSync(path.join(plugDir, 'broken'), { recursive: true });
  fs.writeFileSync(path.join(plugDir, 'broken', 'plugin.json'), '{');

  // ui 插件：frame 文件（html / js / css / png）、slot；第二个 ui 插件抢同一个 slot ⇒ 警告。
  fs.mkdirSync(path.join(plugDir, 'ui-board', 'ui'), { recursive: true });
  fs.writeFileSync(path.join(plugDir, 'ui-board', 'ui', 'index.html'),
    '<!doctype html><link rel="stylesheet" href="style.css"><script src="app.js"></script>');
  fs.writeFileSync(path.join(plugDir, 'ui-board', 'ui', 'app.js'), 'console.log(1);\n');
  fs.writeFileSync(path.join(plugDir, 'ui-board', 'ui', 'style.css'), 'body{color:#fff}');
  fs.writeFileSync(path.join(plugDir, 'ui-board', 'ui', 'pic.png'), Buffer.from([0x89, 0x50, 0x4e, 0x47, 1, 2, 3]));
  fs.writeFileSync(path.join(plugDir, 'ui-board', 'secret.json'), '{"hidden":true}');
  fs.writeFileSync(path.join(plugDir, 'ui-board', 'plugin.json'), JSON.stringify({
    manifest: 2, class: 'ui', name: 'Board', englishName: 'Board', version: '1.0.0', app: '>=0.3.0', api: 2,
    permissions: ['ui.frame'], entry: { client: 'ui/index.html' }, slots: ['hud.right'],
  }));
  fs.mkdirSync(path.join(plugDir, 'ui-tabs', 'ui'), { recursive: true });
  fs.writeFileSync(path.join(plugDir, 'ui-tabs', 'ui', 'index.html'), '<!doctype html><p>tabs');
  fs.writeFileSync(path.join(plugDir, 'ui-tabs', 'plugin.json'), JSON.stringify({
    manifest: 2, class: 'ui', name: 'Tabs', englishName: 'Tabs', version: '1.0.0', app: '>=0.3.0', api: 2,
    permissions: ['ui.frame'], entry: { client: 'ui/index.html' }, slots: ['hud.right'],
  }));

  // cosmetic 插件：inline 素材覆盖（新增一条 ui 记录，需要 assets.add），art/board.png 由 /p/ 与 /vs/ 服务。
  fs.mkdirSync(path.join(plugDir, 'skin-board', 'art'), { recursive: true });
  fs.writeFileSync(path.join(plugDir, 'skin-board', 'art', 'board.png'),
    Buffer.from([0x89, 0x50, 0x4e, 0x47, 13, 10, 26, 10, 1, 2, 3, 4]));
  fs.writeFileSync(path.join(plugDir, 'skin-board', 'plugin.json'), JSON.stringify({
    manifest: 2, class: 'cosmetic', name: 'Skin Board', englishName: 'Skin Board', version: '1.0.0',
    app: '>=0.3.0', api: 2, permissions: ['assets.add'],
    assets: { ui: { 'plugin.board': 'art/board.png' } },
  }));

  // cosmetic + theme：`theme.json` 的变量进目录的 `theme.vars`（组合里 plugin.json 去掉 theme，vs 不受它影响）。
  fs.mkdirSync(path.join(plugDir, 'skin-theme', 'art'), { recursive: true });
  fs.writeFileSync(path.join(plugDir, 'skin-theme', 'art', 'c.png'), Buffer.from([0x89, 0x50, 0x4e, 0x47, 13, 10, 26, 10, 5, 6]));
  fs.writeFileSync(path.join(plugDir, 'skin-theme', 'theme.json'), JSON.stringify({ vars: { '--line': '#112233' } }));
  fs.writeFileSync(path.join(plugDir, 'skin-theme', 'plugin.json'), JSON.stringify({
    manifest: 2, class: 'cosmetic', name: 'Skin Theme', englishName: 'Skin Theme', version: '1.0.0',
    app: '>=0.3.0', api: 2, permissions: ['assets.add', 'theme'],
    theme: 'theme.json',
    assets: { ui: { 'plugin.theme': 'art/c.png' } },
  }));

  // cosmetic + fx：一张翻页图（2x2 RGBA PNG，frames 4 / cols 2）——效果文件进服务与 vs 的 writes。
  fs.mkdirSync(path.join(plugDir, 'skin-fx', 'fx'), { recursive: true });
  const png = Buffer.alloc(33);
  Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]).copy(png, 0);
  png.writeUInt32BE(13, 8);
  png.write('IHDR', 12, 'ascii');
  png.writeUInt32BE(2, 16);
  png.writeUInt32BE(2, 20);
  png[24] = 8;
  png[25] = 6;
  fs.writeFileSync(path.join(plugDir, 'skin-fx', 'fx', 'boom.png'), png);
  fs.writeFileSync(path.join(plugDir, 'skin-fx', 'plugin.json'), JSON.stringify({
    manifest: 2, class: 'cosmetic', name: 'Skin FX', englishName: 'Skin FX', version: '1.0.0',
    app: '>=0.3.0', api: 2, permissions: ['assets.add'],
    assets: { fx: { flipbooks: { boom: { image: 'fx/boom.png', frames: 4, cols: 2, fps: 8 } } } },
  }));

  // 坏的编译效果表：prefab 不是 fx-prefab ⇒ 整条跳过，跳过行与 JS 逐字符相同。
  fs.mkdirSync(path.join(plugDir, 'skin-fx-bad', 'fx'), { recursive: true });
  fs.writeFileSync(path.join(plugDir, 'skin-fx-bad', 'fx', 'index.json'), JSON.stringify({
    format: 'fx-index', version: 3, units: {}, skills: {}, textures: {}, prefabs: { p1: { file: 'fx/p1.json' } },
  }));
  fs.writeFileSync(path.join(plugDir, 'skin-fx-bad', 'fx', 'p1.json'), '{}');
  fs.writeFileSync(path.join(plugDir, 'skin-fx-bad', 'plugin.json'), JSON.stringify({
    manifest: 2, class: 'cosmetic', name: 'Skin FX Bad', englishName: 'Skin FX Bad', version: '1.0.0',
    app: '>=0.3.0', api: 2, permissions: ['assets.add'],
    assets: { fx: { index: 'fx/index.json' } },
  }));

  // 合法的编译效果表：一个只含内置 Quad 的表（prefab 的全部必填项都在），验证 prefabs/textures/units 的正向路径。
  fs.mkdirSync(path.join(plugDir, 'skin-fx-ok', 'fx'), { recursive: true });
  fs.writeFileSync(path.join(plugDir, 'skin-fx-ok', 'fx', 'index.json'), JSON.stringify({
    format: 'fx-index', version: 3, units: {}, skills: {}, textures: {},
    prefabs: { p1: { file: 'fx/p1.json' } },
  }));
  fs.writeFileSync(path.join(plugDir, 'skin-fx-ok', 'fx', 'p1.json'), JSON.stringify({
    format: 'fx-prefab', version: 1, key: 'p1', root: 0,
    nodes: [{
      id: 0, active: true,
      meshFilter: { builtin: 'Quad' },
      meshRenderer: { m_Enabled: true, materials: [0] },
    }],
    materials: [{ shader: 'Torappu/Particles/Additive', textures: {} }],
    textures: [],
  }));
  fs.writeFileSync(path.join(plugDir, 'skin-fx-ok', 'plugin.json'), JSON.stringify({
    manifest: 2, class: 'cosmetic', name: 'Skin FX OK', englishName: 'Skin FX OK', version: '1.0.0',
    app: '>=0.3.0', api: 2, permissions: ['assets.add'],
    assets: { fx: { index: 'fx/index.json' } },
  }));

  // `vs` 需要安装的 `data/assets.json`（gates-app 的 data 是空的）：给一份最小素材清单，两侧才算得出 vs。
  fs.mkdirSync(path.join(tempApp, 'data'), { recursive: true });
  fs.writeFileSync(path.join(tempApp, 'data', 'assets.json'), JSON.stringify({ version: 1, groups: {} }));

  const expectedTemp = jsScan(tempApp);
  const temp = await startServer(tempApp, port + 1);
  children.push(temp);
  check('合成 app：服务器起来', temp.up === true, temp.err.slice(-400));

  const tGot = await (await fetch(`http://127.0.0.1:${port + 1}/plugins/index.json`, { cache: 'no-store' })).json();
  check('合成 app：/plugins/index.json 与 JS 逐字段相同', canon(tGot) === canon(expectedTemp.plugins),
    { cs: tGot, js: expectedTemp.plugins });
  const entry = tGot.plugins?.find((p) => p.id === 'test-lang');
  check('语言插件条目：class lang / status loaded / source plugins / manifest 2 / files = 2',
    !!entry && entry.class === 'lang' && entry.status === 'loaded' && entry.source === 'plugins'
      && entry.manifest === 2 && entry.files === 2 && typeof entry.bytes === 'number' && entry.strings === undefined,
    entry);

  const tPacks = await (await fetch(`http://127.0.0.1:${port + 1}/packs/index.json`, { cache: 'no-store' })).json();
  check('合成 app：/packs/index.json 与 JS 相同（插件语种 + 覆盖层）', canon(tPacks) === canon(expectedTemp.packs),
    { cs: tPacks, js: expectedTemp.packs });
  const enEntry = tPacks.packs?.find((p) => p.id === 'en');
  check('覆盖层：en 条目的 files.uiOverlay 指向插件、data 指向覆盖层的数据文件',
    !!enEntry && enEntry.files?.uiOverlay === '/packs/en-overlay/ui.json'
      && enEntry.files?.data === '/packs/en-overlay/data.json', enEntry?.files);

  check('合成 app：[packs] 行与 JS 逐字符相同', temp.out.split(/\r?\n/).includes(expectedTemp.packsLine),
    { log: expectedTemp.packsLine, got: temp.out.split(/\r?\n/).filter((l) => l.startsWith('[packs] ')) });
  check('合成 app：[plugins] 行与 JS 逐字符相同',
    !!expectedTemp.pluginsLine && temp.out.split(/\r?\n/).includes(expectedTemp.pluginsLine),
    { log: expectedTemp.pluginsLine, got: temp.out.split(/\r?\n/).filter((l) => l.startsWith('[plugins] ')) });
  const requiresLine = expectedTemp.warnings.find((l) => l.startsWith('[plugins] plugins/needy/: requires'));
  check('依赖缺失的警告与 JS 相同',
    !!requiresLine && temp.err.split(/\r?\n/).includes(requiresLine), { log: requiresLine });
  const skippedLine = temp.err.split(/\r?\n/).find((l) => l.startsWith('[plugins] plugins/broken/ skipped:'));
  check('坏清单被跳过并点名', !!skippedLine && !tGot.plugins.some((p) => p.id === 'broken'), skippedLine);

  const ui = await fetch(`http://127.0.0.1:${port + 1}/packs/test-lang/ui.json`);
  const uiText = await ui.text();
  check('插件点名的文件 200 且内容 = 磁盘',
    ui.ok && uiText === fs.readFileSync(path.join(plugDir, 'test-lang', 'ui.json'), 'utf8'), { ok: ui.ok, text: uiText.slice(0, 60) });
  const secret = await fetch(`http://127.0.0.1:${port + 1}/packs/test-lang/secret.json`);
  await secret.arrayBuffer();
  check('插件没点名的文件 404', secret.status === 404, secret.status);
  const overlayUi = await fetch(`http://127.0.0.1:${port + 1}/packs/en-overlay/ui.json`);
  await overlayUi.arrayBuffer();
  check('覆盖层插件点名的文件 200', overlayUi.status === 200, overlayUi.status);

  // ---- ui 插件：目录字段与 /p/ 服务 ----
  const uiEntry = tGot.plugins?.find((p) => p.id === 'ui-board');
  const frameHash = uiEntry?.frameFiles?.['ui/index.html'];
  check('ui 插件条目：class ui / slots / entry / frameBytes / frameFiles / vs',
    !!uiEntry && uiEntry.class === 'ui' && uiEntry.status === 'loaded'
      && JSON.stringify(uiEntry.slots) === '["hud.right"]' && uiEntry.entry === 'ui/index.html'
      && typeof uiEntry.frameBytes === 'number' && Object.keys(uiEntry.frameFiles || {}).length === 4
      && /^[0-9a-f]{64}$/.test(uiEntry.vs || ''), uiEntry);
  const slotLines = expectedTemp.warnings.filter((l) => l.includes('slot hud.right is also requested by'));
  check('两个 ui 插件抢同一 slot：两条警告与 JS 逐字符相同',
    slotLines.length === 2 && slotLines.every((l) => temp.err.split(/\r?\n/).includes(l)), { slotLines });

  const base = `http://127.0.0.1:${port + 1}`;
  const frameUrl = `${base}/p/ui-board/${frameHash.slice(0, 8)}/ui/index.html`;
  const frameRes = await fetch(frameUrl);
  const frameText = await frameRes.text();
  check('/p/ frame：200、内容 = 磁盘、immutable、ETag = 哈希前 16 位、frame CSP',
    frameRes.ok && frameText === fs.readFileSync(path.join(plugDir, 'ui-board', 'ui', 'index.html'), 'utf8')
      && (frameRes.headers.get('cache-control') || '') === 'public, max-age=31536000, immutable'
      && frameRes.headers.get('etag') === `"${frameHash.slice(0, 16)}"`
      && frameRes.headers.get('content-security-policy') === UI_FRAME_CSP,
    { ok: frameRes.ok, cc: frameRes.headers.get('cache-control'), etag: frameRes.headers.get('etag'),
      csp: frameRes.headers.get('content-security-policy') });
  const again = await fetch(frameUrl, { headers: { 'if-none-match': `"${frameHash.slice(0, 16)}"` } });
  await again.arrayBuffer();
  check('/p/ If-None-Match ⇒ 304 且仍带 frame CSP',
    again.status === 304 && again.headers.get('content-security-policy') === UI_FRAME_CSP,
    { status: again.status, csp: again.headers.get('content-security-policy') });
  const wrongHash = await fetch(`${base}/p/ui-board/${'0'.repeat(8)}/ui/index.html`);
  await wrongHash.arrayBuffer();
  check('/p/ 哈希段不对 ⇒ 200 + no-cache', wrongHash.status === 200
    && (wrongHash.headers.get('cache-control') || '') === 'no-cache',
    { status: wrongHash.status, cc: wrongHash.headers.get('cache-control') });
  const secretFrame = await fetch(`${base}/p/ui-board/${frameHash.slice(0, 8)}/secret.json`);
  await secretFrame.arrayBuffer();
  check('/p/ 不是 frame 的文件 ⇒ 404', secretFrame.status === 404, secretFrame.status);
  const dotFrame = await fetch(`${base}/p/ui-board/${frameHash.slice(0, 8)}/ui/%2E%2E/secret.json`);
  await dotFrame.arrayBuffer();
  check('/p/ 点段 ⇒ 404', dotFrame.status === 404, dotFrame.status);

  // ---- cosmetic 插件：素材覆盖、/p/ 文件、/vs/ 文档 ----
  const cosmeticEntry = tGot.plugins?.find((p) => p.id === 'skin-board');
  check('cosmetic 插件条目：class cosmetic / vs / artBytes / files',
    !!cosmeticEntry && cosmeticEntry.class === 'cosmetic' && cosmeticEntry.status === 'loaded'
      && /^[0-9a-f]{64}$/.test(cosmeticEntry.vs || '')
      && cosmeticEntry.artBytes === fs.statSync(path.join(plugDir, 'skin-board', 'art', 'board.png')).size
      && cosmeticEntry.files === 1, cosmeticEntry);

  const artPath = path.join(plugDir, 'skin-board', 'art', 'board.png');
  const artSha = createHash('sha256').update(fs.readFileSync(artPath)).digest('hex');
  const artRes = await fetch(`${base}/p/skin-board/${artSha.slice(0, 8)}/art/board.png`);
  const artBytes = Buffer.from(await artRes.arrayBuffer());
  const siteCsp = (await fetch(`${base}/healthz`)).headers.get('content-security-policy');
  check('/p/ cosmetic 文件：200、字节 = 磁盘、immutable、只有站点 CSP（没有 frame CSP）',
    artRes.ok && artBytes.equals(fs.readFileSync(artPath))
      && (artRes.headers.get('cache-control') || '') === 'public, max-age=31536000, immutable'
      && artRes.headers.get('etag') === `"${artSha.slice(0, 16)}"`
      && !!siteCsp && artRes.headers.get('content-security-policy') === siteCsp
      && siteCsp !== UI_FRAME_CSP,
    { ok: artRes.ok, cc: artRes.headers.get('cache-control'), etag: artRes.headers.get('etag'),
      csp: artRes.headers.get('content-security-policy') });

  const vs16 = cosmeticEntry.vs.slice(0, 16);
  const sets = createVisualSets({ registry: expectedTemp.registry, log: { info() {}, warn() {}, error() {}, debug() {} } });
  const jsDoc = await sets.doc(vs16);
  const vsRes = await fetch(`${base}/vs/${vs16}/overlay.json`);
  const vsGot = await vsRes.json();
  const jsDocJson = jsDoc ? JSON.parse(jsDoc.body.toString('utf8')) : null;
  check('/vs/<vs16>/overlay.json 与 JS visualSet.doc 逐字段相同', !!jsDoc && canon(vsGot) === canon(jsDocJson),
    { cs: vsGot, js: jsDocJson });
  // `serveBuffer` 在选中编码时给 ETag 加 `-br` / `-gz` 后缀（原版同一条），比较的是后缀前的正文哈希。
  const vsTag = `"${createHash('sha256').update(jsDoc ? jsDoc.body : '').digest('hex').slice(0, 16)}"`;
  check('/vs/ 头部：no-cache、ETag = 正文哈希前 16 位',
    (vsRes.headers.get('cache-control') || '') === 'no-cache' && !!jsDoc
      && (vsRes.headers.get('etag') || '').replace(/-(?:br|gz)"$/, '"') === vsTag,
    { cc: vsRes.headers.get('cache-control'), etag: vsRes.headers.get('etag'), want: vsTag });
  const vsMissing = await fetch(`${base}/vs/${'0'.repeat(16)}/overlay.json`);
  await vsMissing.arrayBuffer();
  check('未知的 vs16 ⇒ 404', vsMissing.status === 404, vsMissing.status);

  const themeEntry = tGot.plugins?.find((p) => p.id === 'skin-theme');
  check('cosmetic + theme：目录带 theme.vars，vs / artBytes 照旧',
    !!themeEntry && themeEntry.theme?.vars?.['--line'] === '#112233'
      && /^[0-9a-f]{64}$/.test(themeEntry.vs || '') && typeof themeEntry.artBytes === 'number', themeEntry);

  const fxEntry = tGot.plugins?.find((p) => p.id === 'skin-fx');
  check('cosmetic + fx：目录条目与 vs 在场（效果进 writes）',
    !!fxEntry && /^[0-9a-f]{64}$/.test(fxEntry.vs || '') && typeof fxEntry.artBytes === 'number', fxEntry);
  const fxSha = createHash('sha256').update(fs.readFileSync(path.join(plugDir, 'skin-fx', 'fx', 'boom.png'))).digest('hex');
  const fxRes = await fetch(`${base}/p/skin-fx/${fxSha.slice(0, 8)}/fx/boom.png`);
  await fxRes.arrayBuffer();
  check('/p/ 效果贴图：200 + immutable', fxRes.status === 200
    && (fxRes.headers.get('cache-control') || '') === 'public, max-age=31536000, immutable',
    { status: fxRes.status, cc: fxRes.headers.get('cache-control') });
  const fxVs16 = fxEntry.vs.slice(0, 16);
  const fxJsDoc = await sets.doc(fxVs16);
  const fxDocRes = await fetch(`${base}/vs/${fxVs16}/overlay.json`);
  const fxDocGot = await fxDocRes.json();
  check('/vs/ 的效果写与 JS visualSet.doc 逐字段相同',
    !!fxJsDoc && canon(fxDocGot) === canon(JSON.parse(fxJsDoc.body.toString('utf8'))),
    { cs: fxDocGot, js: fxJsDoc ? JSON.parse(fxJsDoc.body.toString('utf8')) : null });

  const badSkip = expectedTemp.warnings.find((l) => l.includes('plugins/skin-fx-bad/ skipped:'));
  // JS 行尾还有「— 通俗解释」那一段（本端口未移植，见第 56 批）：这里比到它之前的前缀。
  const badPrefix = badSkip ? badSkip.split(' — ')[0] : null;
  const ours = temp.err.split(/\r?\n/).filter((l) => l.includes('skin-fx-bad'));
  check('坏 fx 表：跳过行与 JS 相同（fx: fx-prefab version 1 required）',
    !!badPrefix && badPrefix.endsWith('skipped: fx: fx-prefab version 1 required')
      && ours.includes(badPrefix) && !tGot.plugins.some((p) => p.id === 'skin-fx-bad'),
    { log: badSkip, ours });

  const okFx = tGot.plugins?.find((p) => p.id === 'skin-fx-ok');
  check('合法 fx 表：目录条目与 vs 在场（prefabs 进 writes）',
    !!okFx && /^[0-9a-f]{64}$/.test(okFx.vs || '') && typeof okFx.artBytes === 'number', okFx);
  const okVs16 = okFx.vs.slice(0, 16);
  const okJsDoc = await sets.doc(okVs16);
  const okDocRes = await fetch(`${base}/vs/${okVs16}/overlay.json`);
  const okDocGot = await okDocRes.json();
  check('/vs/ 的合法 fx 表与 JS visualSet.doc 逐字段相同（index/prefabs 原样）',
    !!okJsDoc && canon(okDocGot) === canon(JSON.parse(okJsDoc.body.toString('utf8'))),
    { cs: okDocGot, js: okJsDoc ? JSON.parse(okJsDoc.body.toString('utf8')) : null });
  const okHash = createHash('sha256').update(fs.readFileSync(path.join(plugDir, 'skin-fx-ok', 'fx', 'p1.json'))).digest('hex');
  const okFile = await fetch(`${base}/p/skin-fx-ok/${okHash.slice(0, 8)}/fx/p1.json`);
  await okFile.arrayBuffer();
  check('/p/ 的表点名文件 200 + immutable', okFile.status === 200
    && (okFile.headers.get('cache-control') || '') === 'public, max-age=31536000, immutable',
    { status: okFile.status, cc: okFile.headers.get('cache-control') });

  // ---- 热重扫：文件夹一变，下一次请求的索引 / 文件跟着变（最多一秒后） ----
  fs.mkdirSync(path.join(plugDir, 'late-lang'), { recursive: true });
  fs.writeFileSync(path.join(plugDir, 'late-lang', 'ui.json'), JSON.stringify({ hi: '嗨' }));
  fs.writeFileSync(path.join(plugDir, 'late-lang', 'plugin.json'), JSON.stringify({
    manifest: 2, class: 'lang', lang: 'zz', name: 'Late Lang', englishName: 'Late Lang', version: '1.0.0',
    sourceLang: 'zh', files: { ui: 'ui.json' },
  }));
  await new Promise((r) => setTimeout(r, 1200));
  const hot = await (await fetch(`${base}/plugins/index.json`, { cache: 'no-store' })).json();
  const jsHot = jsScan(tempApp);
  check('热重扫：新放进去的语言插件出现在目录里（与 JS 逐字段相同）',
    canon(hot) === canon(jsHot.plugins) && hot.plugins.some((p) => p.id === 'late-lang'),
    { ids: hot.plugins.map((p) => p.id), js: jsHot.plugins.plugins.map((p) => p.id) });
  const hotPacks = await (await fetch(`${base}/packs/index.json`, { cache: 'no-store' })).json();
  check('热重扫：/packs/index.json 也有它', canon(hotPacks) === canon(jsHot.packs),
    { ids: hotPacks.packs.map((p) => p.id) });

  fs.rmSync(path.join(plugDir, 'ui-tabs'), { recursive: true, force: true });
  await new Promise((r) => setTimeout(r, 1200));
  const gone = await (await fetch(`${base}/plugins/index.json`, { cache: 'no-store' })).json();
  const jsGone = jsScan(tempApp);
  check('热重扫：删掉的插件从目录消失（与 JS 逐字段相同）',
    canon(gone) === canon(jsGone.plugins) && !gone.plugins.some((p) => p.id === 'ui-tabs'),
    { ids: gone.plugins.map((p) => p.id) });

  fs.writeFileSync(path.join(plugDir, 'test-lang', 'ui.json'),
    JSON.stringify({ hello: '你好', bye: '再见', more: '更多' }));
  await new Promise((r) => setTimeout(r, 1200));
  const packs3 = await (await fetch(`${base}/packs/index.json`, { cache: 'no-store' })).json();
  const jsPacks3 = jsScan(tempApp);
  const tl = packs3.packs?.find((p) => p.id === 'test-lang');
  check('热重扫：改过的语言文件让 strings 跟着变（与 JS 逐字段相同）',
    !!tl && tl.strings === 3 && canon(packs3) === canon(jsPacks3.packs), { strings: tl?.strings });
  await temp.stop();
} finally {
  for (const c of children) { try { await c.stop(); } catch { /* 已退出 */ } }
  fs.rmSync(tempApp, { recursive: true, force: true });
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
