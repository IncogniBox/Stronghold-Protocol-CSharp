// tools/smoke-packs.mjs — 语言包索引与文件（`server/plugins/registry.js` 的包那一半）。
//
//   node tools/smoke-packs.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll]
//
// 期望值来自原版 `createPluginRegistry` 对**同一个 app 目录**的扫描（`refresh(true)` + `index()`）。
// 断言：
//   ① 真实安装：`/packs/index.json` 与 JS 索引逐字段相同（4 个语言包：en / ja / ko / zh-TW，strings 1199）；
//   ② 启动日志 `[packs] lang en (English), …` 与 JS `refresh` 打的那一行逐字符相同；
//   ③ `/i18n/<code>.json` 照常 200（单文件语言包由静态挂载服务），索引里的 files 指向它；
//   ④ 合成 app：一个 `packs/<id>/pack.json` 文件夹包 ⇒ 索引与 JS 相同，`/packs/<id>/<ui 文件>` 200、
//      清单没点名的文件 404；坏掉的单文件语言包被跳过（索引里没有它，日志点名）。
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
const port = Number(argOf('--port') || 3204);
const tempApp = path.resolve('artifacts', 'packs-app');

const { createPluginRegistry } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'registry.js')).href);

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const canon = (v) => (v === null || typeof v !== 'object' ? JSON.stringify(v)
  : Array.isArray(v) ? `[${v.map(canon).join(',')}]`
    : `{${Object.keys(v).sort().map((k) => `${JSON.stringify(k)}:${canon(v[k])}`).join(',')}}`);

/** 原版对同一目录的扫描结果：索引对象与 `[packs]` 日志行。 */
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
  return { index: registry.index(), packsLine: logs.find((l) => l.startsWith('[packs] ')) || null, logs, warnings };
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
  // ---- ① ② ③ 真实安装 ----------------------------------------------------------------
  const expected = jsScan(appDir);
  const real = await startServer(appDir, port);
  children.push(real);
  check('真实安装：服务器起来', real.up === true, real.err.slice(-400));
  const res = await fetch(`http://127.0.0.1:${port}/packs/index.json`, { cache: 'no-store' });
  const got = await res.json();
  check('/packs/index.json 与 JS 索引逐字段相同', canon(got) === canon(expected.index), { cs: got, js: expected.index });
  check('索引里有 4 个语言包（en / ja / ko / zh-TW）',
    Array.isArray(got.packs) && got.packs.length === 4
      && JSON.stringify(got.packs.map((p) => p.id)) === JSON.stringify(['en', 'ja', 'ko', 'zh-TW']), got.packs?.map((p) => p.id));
  check('索引正文 cache-control = no-store', (res.headers.get('cache-control') || '') === 'no-store', res.headers.get('cache-control'));
  check('启动日志的 [packs] 行与 JS 逐字符相同',
    real.out.split(/\r?\n/).includes(expected.packsLine), { log: expected.packsLine });
  const en = await fetch(`http://127.0.0.1:${port}/i18n/en.json`);
  const enJson = await en.json();
  // `/i18n/<lang>.json` 是包合并体（`buildWorkshopI18nFiles`，见第 16 批）：这里只确认可读、名字仍是 English。
  check('/i18n/en.json 200 且是 English 的 UI 文件', en.ok && enJson?._meta?.name === 'English', { ok: en.ok });
  await real.stop();

  // ---- ④ 合成 app：文件夹包 + 坏的单文件语言包 ---------------------------------------
  fs.rmSync(tempApp, { recursive: true, force: true });
  fs.cpSync(path.resolve('artifacts', 'gates-app'), tempApp, { recursive: true });
  fs.mkdirSync(path.join(tempApp, 'packs', 'testpack'), { recursive: true });
  fs.writeFileSync(path.join(tempApp, 'packs', 'testpack', 'ui.json'), JSON.stringify({ _meta: { name: 'Test Lang' }, hello: '你好', bye: '再见' }));
  fs.writeFileSync(path.join(tempApp, 'packs', 'testpack', 'secret.json'), '{"hidden":true}');
  fs.writeFileSync(path.join(tempApp, 'packs', 'testpack', 'pack.json'), JSON.stringify({
    type: 'lang', lang: 'xx', name: 'Test Lang', englishName: 'Test Language', version: '1.0.0', app: '>=0.2.0',
    files: { ui: 'ui.json' },
  }));
  fs.mkdirSync(path.join(tempApp, 'public', 'i18n'), { recursive: true });
  fs.writeFileSync(path.join(tempApp, 'public', 'i18n', 'bad.json'), '[1,2,3]');

  const expectedTemp = jsScan(tempApp);
  const temp = await startServer(tempApp, port + 1);
  children.push(temp);
  check('合成 app：服务器起来', temp.up === true, temp.err.slice(-400));
  const tRes = await fetch(`http://127.0.0.1:${port + 1}/packs/index.json`, { cache: 'no-store' });
  const tGot = await tRes.json();
  check('合成 app：索引与 JS 相同（文件夹包 + 跳过坏文件）', canon(tGot) === canon(expectedTemp.index), { cs: tGot, js: expectedTemp.index });
  const tPack = tGot.packs?.find((p) => p.id === 'testpack');
  check('文件夹包条目：strings = 2、files.ui = /packs/testpack/ui.json',
    !!tPack && tPack.strings === 2 && tPack.files?.ui === '/packs/testpack/ui.json', tPack);
  const ui = await fetch(`http://127.0.0.1:${port + 1}/packs/testpack/ui.json`);
  const uiText = await ui.text();
  check('清单点名的文件 200 且内容 = 磁盘', ui.ok && uiText === fs.readFileSync(path.join(tempApp, 'packs', 'testpack', 'ui.json'), 'utf8'),
    { ok: ui.ok, text: uiText.slice(0, 60) });
  const secret = await fetch(`http://127.0.0.1:${port + 1}/packs/testpack/secret.json`);
  check('清单没点名的文件 404', secret.status === 404, secret.status);
  const skippedLine = temp.err.split(/\r?\n/).find((l) => l.startsWith('[packs] public/i18n/bad.json skipped:'));
  check('坏掉的单文件语言包被点名跳过', !!skippedLine && !tGot.packs.some((p) => p.id === 'bad'), skippedLine);
  await temp.stop();
} finally {
  for (const c of children) { try { await c.stop(); } catch { /* 已退出 */ } }
  fs.rmSync(tempApp, { recursive: true, force: true });
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
