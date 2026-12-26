// tools/smoke-update.mjs — 启动前的更新包收尾（`server/update.js` applyPendingUpdate，`http/boot.js runMain` 第一步）。
//
//   node tools/smoke-update.mjs [--dll artifacts/.../Stronghold.Server.dll]
//
// 每个用例都在 `artifacts/update-app` 的一份**新拷贝**（源：`artifacts/gates-app`）上跑；期望的日志行与文件树来自
// 原版 `server/update.js` 对同一份拷贝的执行结果 —— 两边比的是同一份代码。断言：
//   ① 没有 UPDATE.json ⇒ 服务器照常起来，没有任何 `[update]` 行；
//   ② 合法更新包 ⇒ 旧文件删除、空文件夹删除、UPDATE.json → .update-applied.json，日志与 JS 逐行相同；
//   ③ 在这台电脑上改过的旧文件 ⇒ 保留 + 同一行警告；
//   ④ MANIFEST.json 与磁盘不一致（运行时文件）⇒ **服务器不启动**（退出码 1），UPDATE.json 留着，双语消息与 JS 相同；
//   ⑤ UPDATE.json 格式不对 / 路径跑出安装目录 ⇒ 警告 + 照常启动，文件原样（消息与 JS 相同）。
import { spawn } from 'node:child_process';
import { createHash } from 'node:crypto';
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
const dll = path.resolve(argOf('--dll') || path.join('artifacts', 'Stronghold.Server', 'bin', 'Debug', 'net9.0', 'Stronghold.Server.dll'));
const templates = path.resolve('artifacts', 'update-app');
const source = path.resolve('artifacts', 'gates-app');
const port = Number(argOf('--port') || 3199);
const appJs = path.resolve(argOf('--app') || path.join('..', 'Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64', 'app'));

const { applyPendingUpdate } = await import(pathToFileURL(path.join(appJs, 'server', 'update.js')).href);

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const sha256 = (buf) => createHash('sha256').update(buf).digest('hex');
const digest = (root, rel) => { const b = fs.readFileSync(path.join(root, rel)); return { size: b.length, sha256: sha256(b) }; };

/** 新拷贝（删掉上一轮的，带着 gates-app 的内容）。 */
function fresh() {
  fs.rmSync(templates, { recursive: true, force: true });
  fs.cpSync(source, templates, { recursive: true });
  return templates;
}
const write = (root, rel, body) => {
  fs.mkdirSync(path.dirname(path.join(root, rel)), { recursive: true });
  fs.writeFileSync(path.join(root, rel), body);
};
const exists = (root, rel) => fs.existsSync(path.join(root, rel));
const listFiles = (root) => {
  const out = [];
  const walk = (dir, rel) => {
    for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
      const r = rel ? `${rel}/${e.name}` : e.name;
      if (e.isDirectory()) walk(path.join(dir, e.name), r);
      else out.push(r);
    }
  };
  walk(root, '');
  return out.sort();
};

/** 起服务器并等 /healthz；返回 {up, code, out, err}。`wait` = 是否等它退出（mismatch 用例）。 */
async function runServer(root, { waitExit = false } = {}) {
  const child = spawn('dotnet', [dll, '--app', root, '--port', String(port)], { stdio: ['ignore', 'pipe', 'pipe'] });
  let out = '';
  let err = '';
  child.stdout.on('data', (d) => { out += String(d); });
  child.stderr.on('data', (d) => { err += String(d); });
  const exited = new Promise((res) => child.on('exit', (code) => res(code)));
  if (waitExit) {
    const code = await Promise.race([exited, sleep(30000).then(() => 'timeout')]);
    if (code === 'timeout') { child.kill(); return { code: 'timeout', out, err }; }
    return { code, out, err };
  }
  let up = false;
  for (let i = 0; i < 120 && !up; i++) {
    await sleep(500);
    try { up = (await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
  }
  child.kill();
  await exited;
  return { up, out, err };
}

/** 原版 JS 对另一份**同内容**拷贝的结果：日志行（按级别顺序）与最终文件树。 */
function jsApply(prepare) {
  const root = path.join('artifacts', 'update-app-js');
  fs.rmSync(root, { recursive: true, force: true });
  fs.cpSync(source, root, { recursive: true });
  prepare(root);
  const lines = [];
  const log = {
    log: (s) => lines.push(['log', String(s)]),
    warn: (s) => lines.push(['warn', String(s)]),
    error: (s) => lines.push(['error', String(s)]),
  };
  const result = applyPendingUpdate(root, { log });
  return { result, lines, files: listFiles(root) };
}

const updateLines = (text) => text.split(/\r?\n/).filter((l) => l.startsWith('[update]'));

// ---- ① 没有 UPDATE.json ------------------------------------------------------------------
{
  const root = fresh();
  const run = await runServer(root);
  check('没有 UPDATE.json ⇒ 服务器起来', run.up === true, run);
  check('没有 UPDATE.json ⇒ 没有任何 [update] 行', updateLines(run.out + run.err).length === 0, updateLines(run.out + run.err));
}

// ---- ② 合法更新包 ------------------------------------------------------------------------
const prepareApplied = (root) => {
  write(root, 'server/new-module.js', 'export const x = 1;\n');
  write(root, 'server/old-module.js', 'export const old = 1;\n');
  write(root, 'server/legacy/deep.js', 'export const deep = 1;\n');
  const manifest = { format: 1, app: '1.0.1', files: { 'server/new-module.js': digest(root, 'server/new-module.js') } };
  write(root, 'MANIFEST.json', JSON.stringify(manifest));
  const update = {
    format: 1, app: '1.0.1', from: ['1.0.0'], count: 1,
    bytes: fs.statSync(path.join(root, 'server/new-module.js')).size,
    files: { 'server/new-module.js': digest(root, 'server/new-module.js') },
    removed: [
      { path: 'server/old-module.js', sha256: [digest(root, 'server/old-module.js').sha256] },
      { path: 'server/legacy/deep.js', sha256: [digest(root, 'server/legacy/deep.js').sha256] },
    ],
  };
  write(root, 'UPDATE.json', JSON.stringify(update));
};
{
  const root = fresh();
  prepareApplied(root);
  const before = listFiles(root);
  const run = await runServer(root);
  const js = jsApply(prepareApplied);
  check('合法更新包 ⇒ 服务器照常起来', run.up === true, run);
  check('旧文件与空文件夹删除、UPDATE.json 改名',
    !exists(root, 'server/old-module.js') && !exists(root, 'server/legacy') && exists(root, '.update-applied.json') && !exists(root, 'UPDATE.json'),
    { old: exists(root, 'server/old-module.js'), legacy: exists(root, 'server/legacy'),
      applied: exists(root, '.update-applied.json'), update: exists(root, 'UPDATE.json') });
  check('stdout 的 [update] 行与 JS 逐行相同',
    JSON.stringify(updateLines(run.out)) === JSON.stringify(js.lines.filter(([lvl]) => lvl === 'log').map(([, s]) => s)), 
    { cs: updateLines(run.out), js: js.lines });
  check('stderr 的 [update] 行与 JS 逐行相同（warn+error）',
    JSON.stringify(updateLines(run.err)) === JSON.stringify(js.lines.filter(([lvl]) => lvl !== 'log').map(([, s]) => s)),
    { cs: updateLines(run.err), js: js.lines });
  check('更新后的文件树与 JS 相同', JSON.stringify(listFiles(root)) === JSON.stringify(js.files),
    { cs: listFiles(root).filter((f) => !before.includes(f) || true), js: js.files });
}

// ---- ③ 在这台电脑上改过的旧文件 ⇒ 保留 ------------------------------------------------
const prepareKept = (root) => {
  write(root, 'server/new-module.js', 'export const x = 1;\n');
  write(root, 'server/changed.js', 'locally edited\n');
  const manifest = { format: 1, app: '1.0.1', files: { 'server/new-module.js': digest(root, 'server/new-module.js') } };
  write(root, 'MANIFEST.json', JSON.stringify(manifest));
  const update = {
    format: 1, app: '1.0.1', from: ['1.0.0'], count: 1,
    bytes: fs.statSync(path.join(root, 'server/new-module.js')).size,
    files: { 'server/new-module.js': digest(root, 'server/new-module.js') },
    removed: [{ path: 'server/changed.js', sha256: ['0'.repeat(64)] }],
  };
  write(root, 'UPDATE.json', JSON.stringify(update));
};
{
  const root = fresh();
  prepareKept(root);
  const run = await runServer(root);
  const js = jsApply(prepareKept);
  check('本地改过的旧文件被保留', exists(root, 'server/changed.js') && run.up === true, { exists: exists(root, 'server/changed.js') });
  check('「保留了」警告与 JS 逐行相同',
    JSON.stringify(updateLines(run.err)) === JSON.stringify(js.lines.filter(([lvl]) => lvl !== 'log').map(([, s]) => s)),
    { cs: updateLines(run.err), js: js.lines });
}

// ---- ④ MANIFEST 与磁盘不一致 ⇒ 不启动 ---------------------------------------------------
const prepareMismatch = (root) => {
  write(root, 'server/new-module.js', 'export const x = 1;\n');
  write(root, 'server/old-module.js', 'export const old = 1;\n');
  const manifest = { format: 1, app: '1.0.1', files: { 'server/new-module.js': { size: 999, sha256: '0'.repeat(64) } } };
  write(root, 'MANIFEST.json', JSON.stringify(manifest));
  const update = {
    format: 1, app: '1.0.1', from: ['1.0.0'], count: 1, bytes: 1,
    files: { 'server/new-module.js': digest(root, 'server/new-module.js') },
    removed: [{ path: 'server/old-module.js', sha256: [digest(root, 'server/old-module.js').sha256] }],
  };
  write(root, 'UPDATE.json', JSON.stringify(update));
};
{
  const root = fresh();
  prepareMismatch(root);
  const run = await runServer(root, { waitExit: true });
  const js = jsApply(prepareMismatch);
  check('运行时文件对不上 ⇒ 退出码 1', run.code === 1, run.code);
  check('失败时什么都不删、UPDATE.json 留着',
    exists(root, 'server/old-module.js') && exists(root, 'UPDATE.json') && !exists(root, '.update-applied.json'),
    { old: exists(root, 'server/old-module.js'), update: exists(root, 'UPDATE.json') });
  check('双语「只能覆盖」两条消息与 JS 逐行相同（stderr）',
    JSON.stringify(updateLines(run.err)) === JSON.stringify(js.lines.filter(([lvl]) => lvl !== 'log').map(([, s]) => s)),
    { cs: updateLines(run.err), js: js.lines });
}

// ---- ⑤ 格式不对 / 路径跑出安装目录 ⇒ 警告后照常启动 ---------------------------------------
const prepareMalformed = (marker) => (root) => {
  const files = { 'server/new-module.js': { size: 1, sha256: '0'.repeat(64) } };
  write(root, 'UPDATE.json', JSON.stringify({ format: 2, app: '1.0.1', from: ['1.0.0'], count: 1, bytes: 1, files, removed: [] }));
  void marker;
};
{
  const root = fresh();
  prepareMalformed('format')(root);
  const before = listFiles(root);
  const run = await runServer(root);
  const js = jsApply(prepareMalformed('format'));
  check('format 2 ⇒ 警告后照常启动、文件原样', run.up === true && exists(root, 'UPDATE.json')
    && JSON.stringify(listFiles(root)) === JSON.stringify(before), { up: run.up, update: exists(root, 'UPDATE.json') });
  check('格式警告与 JS 逐行相同',
    JSON.stringify(updateLines(run.err)) === JSON.stringify(js.lines.filter(([lvl]) => lvl !== 'log').map(([, s]) => s)),
    { cs: updateLines(run.err), js: js.lines });
}
const prepareTraversal = (root) => {
  write(root, 'UPDATE.json', JSON.stringify({
    format: 1, app: '1.0.1', from: ['1.0.0'], count: 1, bytes: 1,
    files: { 'server/new-module.js': { size: 1, sha256: '0'.repeat(64) } },
    removed: [{ path: '../outside.js', sha256: ['0'.repeat(64)] }],
  }));
};
{
  const root = fresh();
  prepareTraversal(root);
  const run = await runServer(root);
  const js = jsApply(prepareTraversal);
  check('../ 路径 ⇒ 警告后照常启动、文件原样', run.up === true && exists(root, 'UPDATE.json'), { up: run.up });
  check('路径警告与 JS 逐行相同',
    JSON.stringify(updateLines(run.err)) === JSON.stringify(js.lines.filter(([lvl]) => lvl !== 'log').map(([, s]) => s)),
    { cs: updateLines(run.err), js: js.lines });
}

fs.rmSync(templates, { recursive: true, force: true });
fs.rmSync(path.join('artifacts', 'update-app-js'), { recursive: true, force: true });
const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
