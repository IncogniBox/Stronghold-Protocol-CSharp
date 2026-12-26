// tools/smoke-content.mjs — content 类插件的第一片：`server/plugins/contentData.js readContentData`。
//
//   node tools/smoke-content.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll]
//
// 期望值来自原版 `createPluginRegistry` 对**同一个 app 目录**的 `refresh(true)`：`pluginIndex({ vanilla: cs })`
// （`/plugins/index.json`）、启动日志行与跳过行。断言：
//   ① 合法的内容插件被读成 loaded（目录条目与 JS 逐字段相同；`[plugins]` 行逐字符相同）；
//   ② 记录 JSON 消耗的 `dsl` 权限会把清单的 `PLUGIN_PERMISSION_UNUSED` 消掉（与 JS 同一条）；
//   ③ 坏数据 / 保留键 / 缺 meta 的 DSL 整条跳过，跳过行的前缀与 JS 逐字符相同；
//   ④ 真实安装（只有 `_template`）的索引与日志不受影响。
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
const port = Number(argOf('--port') || 3217);
const tempApp = path.resolve('artifacts', 'content-app');

const { createPluginRegistry } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'registry.js')).href);
const { computeVanillaContent } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'identity.js')).href);
const { DATA_SHIM_JS } = await import(pathToFileURL(path.join(appDir, 'server', 'http', 'static.js')).href);

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const canon = (v) => (v === null || typeof v !== 'object' ? JSON.stringify(v)
  : Array.isArray(v) ? `[${v.map(canon).join(',')}]`
    : `{${Object.keys(v).sort().map((k) => `${JSON.stringify(k)}:${canon(v[k])}`).join(',')}}`);

/** 原版对同一目录的扫描结果：索引、日志、警告与跳过行。 */
function jsScan(app) {
  const info = [];
  const warn = [];
  const registry = createPluginRegistry({
    publicDir: path.join(app, 'public'),
    dataDir: path.join(app, 'data'),
    packsDir: path.join(app, 'packs'),
    pluginsDir: path.join(app, 'plugins'),
  }, { log: { info: (m) => info.push(String(m)), warn: (m) => warn.push(String(m)), error() {} } });
  registry.refresh(true);
  const content = computeVanillaContent({
    simDir: path.join(app, 'server', 'sim'),
    sharedDir: path.join(app, 'shared'),
    dataDir: path.join(app, 'data'),
    shim: DATA_SHIM_JS,
    log: { warn() {} },
  });
  return {
    plugins: registry.pluginIndex({ vanilla: content.cs }),
    pluginsLine: info.find((l) => l.startsWith('[plugins] ')) || null,
    skipped: warn.filter((l) => l.includes(' skipped: ')),
    warnings: warn.filter((l) => !l.includes(' skipped: ')),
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

const lines = (text) => text.split(/\r?\n/).filter(Boolean);
/** 跳过行的前缀（JS 行尾还有一段「— 通俗解释」，本端口尚未移植）。 */
const skipPrefix = (line) => {
  const i = line.indexOf(' skipped: ');
  return i < 0 ? line : line.slice(0, i + ' skipped: '.length);
};

const writePlugin = (id, manifest, files) => {
  for (const [rel, body] of Object.entries(files)) {
    const abs = path.join(tempApp, 'plugins', id, ...rel.split('/'));
    fs.mkdirSync(path.dirname(abs), { recursive: true });
    fs.writeFileSync(abs, typeof body === 'string' ? body : JSON.stringify(body));
  }
  fs.writeFileSync(path.join(tempApp, 'plugins', id, 'plugin.json'), JSON.stringify(manifest));
};

const children = [];
try {
  // ---- ① 真实安装：只有 _template，索引与日志不变 ------------------------------------
  const realExpected = jsScan(appDir);
  const real = await startServer(appDir, port);
  children.push(real);
  check('真实安装：服务器起来', real.up === true, real.err.slice(-400));
  const realIndex = await (await fetch(`http://127.0.0.1:${port}/plugins/index.json`, { cache: 'no-store' })).json();
  check('真实安装：/plugins/index.json 与 JS 相同', canon(realIndex) === canon(realExpected.plugins));
  check('真实安装：没有 [plugins] 行',
    !lines(real.out).some((l) => l.startsWith('[plugins] ')), lines(real.out).filter((l) => l.startsWith('[')));
  await real.stop();

  // ---- ② ③ 合成 app：内容插件 --------------------------------------------------------
  fs.rmSync(tempApp, { recursive: true, force: true });
  fs.cpSync(path.resolve('artifacts', 'gates-app'), tempApp, { recursive: true });

  writePlugin('content-good', {
    manifest: 2, id: 'content-good', class: 'content', name: 'Content Good', englishName: 'Content Good',
    version: '1.0.0', app: '>=0.3.0', api: 2, scope: ['room'],
    permissions: ['data.add', 'data.patch', 'dsl'],
    data: ['data/patch.json'], operators: ['operators/op.json'], dsl: ['dsl/prep.json'],
    i18n: { xx: 'i18n/xx.json' },
  }, {
    'data/patch.json': { patch: 1, ops: [] },
    'operators/op.json': [],
    'dsl/prep.json': { dsl: 1, meta: { key: 'effect:content-good:one', on: [{ when: 'roundStart', do: [] }] } },
    'i18n/xx.json': { version: 1, lang: 'xx', names: {}, files: {} },
  });

  // 记录里的 kit.dsl 消耗 dsl 权限 ⇒ 清单的 PLUGIN_PERMISSION_UNUSED 应被消掉。
  writePlugin('content-unused', {
    manifest: 2, id: 'content-unused', class: 'content', name: 'Content Unused', englishName: 'Content Unused',
    version: '1.0.0', app: '>=0.3.0', api: 2, scope: ['room'],
    permissions: ['data.add', 'dsl'], data: ['data/records.json'],
  }, {
    'data/records.json': {
      records: 1,
      entries: [{ file: 'items', id: 'item_x_content_unused_1', value: {}, kit: { dsl: { note: 1 } } }],
    },
  });

  // 坏数据：patch 版本不对。
  writePlugin('content-bad-format', {
    manifest: 2, id: 'content-bad-format', class: 'content', name: 'Bad Format', englishName: 'Bad Format',
    version: '1.0.0', app: '>=0.3.0', api: 2, scope: ['room'], permissions: ['data.patch'],
    data: ['data/bad.json'],
  }, { 'data/bad.json': { patch: 2 } });

  // 保留键：数据补丁不能写 operatorTrait。
  writePlugin('content-bad-trait', {
    manifest: 2, id: 'content-bad-trait', class: 'content', name: 'Bad Trait', englishName: 'Bad Trait',
    version: '1.0.0', app: '>=0.3.0', api: 2, scope: ['room'], permissions: ['data.add'],
    data: ['data/bad-trait.json'],
  }, {
    'data/bad-trait.json': { records: 1, entries: [{ file: 'items', id: 'item_x_bad_trait_1', value: { operatorTrait: {} } }] },
  });

  // 缺 meta 的备战 DSL。
  writePlugin('content-bad-dsl', {
    manifest: 2, id: 'content-bad-dsl', class: 'content', name: 'Bad Dsl', englishName: 'Bad Dsl',
    version: '1.0.0', app: '>=0.3.0', api: 2, scope: ['room'], permissions: ['dsl'],
    dsl: ['dsl/bad.json'],
  }, { 'dsl/bad.json': { dsl: 1 } });

  const expected = jsScan(tempApp);
  const srv = await startServer(tempApp, port);
  children.push(srv);
  check('合成 app：服务器起来', srv.up === true, srv.err.slice(-600));

  const index = await (await fetch(`http://127.0.0.1:${port}/plugins/index.json`, { cache: 'no-store' })).json();
  check('内容插件目录与 JS 逐字段相同', canon(index) === canon(expected.plugins), { cs: index, js: expected.plugins });
  const ids = Array.isArray(index.plugins) ? index.plugins.map((p) => p.id) : [];
  check('content-good / content-unused 是 loaded',
    ['content-good', 'content-unused'].every((id) => index.plugins.some((p) => p.id === id && p.status === 'loaded')),
    ids);
  check('坏的三个内容插件都不在目录里',
    ['content-bad-format', 'content-bad-trait', 'content-bad-dsl'].every((id) => !ids.includes(id)), ids);

  const outLines = lines(srv.out);
  const csPluginsLine = outLines.find((l) => l.startsWith('[plugins] ')) || null;
  check('[plugins] 启动行与 JS 逐字符相同', csPluginsLine === expected.pluginsLine, { cs: csPluginsLine, js: expected.pluginsLine });

  // ② 记录消耗的 dsl 权限：警告被消掉。
  check('content-unused 不再报 PLUGIN_PERMISSION_UNUSED',
    ![...lines(srv.err), ...outLines].some((l) => l.includes('plugins/content-unused/:') && l.includes('declared but nothing')),
    [...lines(srv.err), ...outLines].filter((l) => l.includes('content-unused')));
  check('JS 也没有 content-unused 的 unused 警告',
    !expected.warnings.some((l) => l.includes('content-unused')), expected.warnings);

  // ③ 跳过行前缀与 JS 逐字符相同。
  const csSkipped = lines(srv.err).filter((l) => l.includes(' skipped: '));
  for (const id of ['content-bad-format', 'content-bad-trait', 'content-bad-dsl']) {
    const js = expected.skipped.find((l) => l.startsWith(`[plugins] plugins/${id}/ skipped: `));
    const cs = csSkipped.find((l) => l.startsWith(`[plugins] plugins/${id}/ skipped: `));
    check(`跳过行：${id}`, !!js && !!cs && skipPrefix(cs) === skipPrefix(js), { cs, js });
  }

  await srv.stop();
} finally {
  for (const c of children) { try { await c.stop(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
if (failed.length) process.exitCode = 1;
