// tools/smoke-studio-authoring.mjs — 向导材料：`GET /studio/api/authoring?template=&target=` 与
// `GET /studio/api/dsl-example?name=&id=`（`server/studio/authoring.js` 的 `details`、`dslExamples.js` 的 `dslExample`）。
//
//   node tools/smoke-studio-authoring.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3336]
//
// 期望值全部来自原版：进程内 `createAuthoring({ files: {}, dataDir, publicDir })` 调 `details`，`dslExample` 直接调；
// 成功与 StudioError 两种体都按原句 `JSON.stringify` 出来，要求 C# 逐字节相同。
import { spawn } from 'node:child_process';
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
const port = Number(argOf('--port') || 3336);

const dataDir = path.join(appDir, 'data');
const publicDir = path.join(appDir, 'public');
const { createTargetIndex, targetOf } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'targets.js')).href);
const { TEMPLATES } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'templates', 'index.js')).href);
const { createAuthoring } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'authoring.js')).href);
const { dslExample } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'dslExamples.js')).href);

const authoring = createAuthoring({ files: {}, dataDir, publicDir });
const index = createTargetIndex(dataDir);
const { targets } = index();

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const child = spawn('dotnet', [dll, '--app', appDir, '--host', '127.0.0.1', '--port', String(port)],
  { stdio: ['ignore', 'pipe', 'pipe'] });
let err = '';
child.stderr.on('data', (d) => { err += String(d); });
const exited = new Promise((res) => child.on('exit', (code) => res(code)));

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

const errorBody = (e) => JSON.stringify({ error: e.code, params: e.params, detail: e.message });

function expected(template, target) {
  try { return { status: 200, body: JSON.stringify(authoring.details(template, target)) }; }
  catch (e) { return { status: e.status || 500, body: errorBody(e) }; }
}
function expectedExample(name, id) {
  try { return { status: 200, body: JSON.stringify(dslExample(name, id)) }; }
  catch (e) { return { status: e.status || 500, body: errorBody(e) }; }
}

const firstOf = (kind) => targets.find((t) => t.kind === kind);
const specOf = (t) => (t ? `${t.kind}:${t.key}` : '');
const op = firstOf('operator');

try {
  let up = false;
  for (let i = 0; i < 160 && !up; i++) {
    await sleep(400);
    try { up = (await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
  }
  check('服务器起来', up, err.slice(-600));
  if (up) {
    const cases = [];
    for (const tpl of TEMPLATES) {
      cases.push([`${tpl.id}（不带目标）`, tpl.id, null]);
      const first = tpl.kinds.map(firstOf).find(Boolean);
      if (first) cases.push([`${tpl.id} × ${first.kind}（${first.key}）`, tpl.id, specOf(first)]);
      else cases.push([`${tpl.id} × 第一个干员`, tpl.id, specOf(op)]);
    }
    cases.push(['不带 template（⇒ modes）', null, specOf(op)]);
    cases.push(['没有这个模板（⇒ modes）', 'zzz', null]);
    cases.push(['numbers × 目标不存在（⇒ 默认干员）', 'numbers', 'operator:char_999_nope']);
    cases.push(['numbers × music（⇒ 空）', 'numbers', specOf(firstOf('music'))]);
    cases.push(['operator × 目标不存在（⇒ 默认 char_102_texas）', 'operator', 'operator:char_999_nope']);
    cases.push(['dsl × music（⇒ officialOperator 403/404 错误）', 'dsl', specOf(firstOf('music'))]);
    cases.push(['fx × 目标不存在（⇒ 默认）', 'fx', 'operator:char_999_nope']);
    cases.push(['item × item 目标', 'item', specOf(firstOf('item'))]);
    cases.push(['bond × bond 目标', 'bond', specOf(firstOf('bond'))]);
    cases.push(['trait × 干员目标', 'trait', specOf(op)]);
    cases.push(['rules（无目标）', 'rules', null]);
    cases.push(['目标超长', 'numbers', 'operator:' + 'q'.repeat(200)]);

    for (const [name, templateId, targetSpec] of cases) {
      const params = [];
      if (templateId !== null) params.push('template=' + encodeURIComponent(templateId));
      if (targetSpec !== null) params.push('target=' + encodeURIComponent(targetSpec));
      const qs = params.length ? '?' + params.join('&') : '';
      const r = await request({ port, path: '/studio/api/authoring' + qs });
      const want = expected(templateId, targetSpec);
      check(`authoring ${name}：${want.status} + 体逐字节相同（${Buffer.byteLength(want.body)} 字节）`,
        r.status === want.status && r.body.toString('utf8') === want.body,
        { status: r.status, want: want.body.slice(0, 300), got: r.body.toString('utf8').slice(0, 300) });
    }

    // ---- dsl-example ------------------------------------------------------------------
    const exampleCases = [
      ['demo', 'demo', null],
      ['skgoat', 'skgoat', null],
      ['inside', 'inside', null],
      ['texas', 'texas', null],
      ['kazema', 'kazema', null],
      ['lmlee（meta，key 由 id 生成）', 'lmlee', null],
      ['自定义 id', 'texas', 'my-plugin'],
      ['空 id（⇒ draft-plugin）', 'demo', ''],
      ['不存在的例子', 'zzz', null],
      ['没有 name', null, null],
    ];
    for (const [name, exampleName, idGiven] of exampleCases) {
      const params = [];
      if (exampleName !== null) params.push('name=' + encodeURIComponent(exampleName));
      if (idGiven !== null) params.push('id=' + encodeURIComponent(idGiven));
      const qs = params.length ? '?' + params.join('&') : '';
      const r = await request({ port, path: '/studio/api/dsl-example' + qs });
      const want = expectedExample(exampleName, idGiven === '' ? 'draft-plugin' : idGiven === null ? 'draft-plugin' : idGiven);
      check(`dsl-example ${name}：${want.status} + 体逐字节相同（${Buffer.byteLength(want.body)} 字节）`,
        r.status === want.status && r.body.toString('utf8') === want.body,
        { status: r.status, want: want.body.slice(0, 300), got: r.body.toString('utf8').slice(0, 300) });
    }

    const q = '?template=numbers&target=' + encodeURIComponent(specOf(op));
    const get = await request({ port, path: '/studio/api/authoring' + q });
    const head = await request({ port, path: '/studio/api/authoring' + q }, { method: 'HEAD' });
    check('HEAD：无体、Content-Length = GET 体长、json + no-store',
      head.status === 200 && head.body.length === 0
        && Number(head.headers['content-length']) === get.body.length
        && head.headers['content-type'] === 'application/json; charset=utf-8'
        && head.headers['cache-control'] === 'no-store',
      { status: head.status, cl: head.headers['content-length'], get: get.body.length, ct: head.headers['content-type'] });
  }
} finally {
  try { child.kill(); } catch { /* 已退出 */ }
  await exited;
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
