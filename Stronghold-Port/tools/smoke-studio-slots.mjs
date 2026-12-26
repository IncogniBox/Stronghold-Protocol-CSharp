// tools/smoke-studio-slots.mjs — 模板给目标填的地方：`GET /studio/api/slots?template=&target=`
// （`server/studio/templates/*.js` 的 `slots` + `index.js` 的 `api('slots')`）。
//
//   node tools/smoke-studio-slots.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3335]
//
// 期望值全部来自原版：进程内 import 模板表与 `createTargetIndex`，按 `api('slots')` 的原句算出
// `JSON.stringify({ template, target, slots })`，以及两种 404 的 `{ error, params, detail }`；要求 C# 体逐字节相同。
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
const port = Number(argOf('--port') || 3335);

const { createTargetIndex, targetOf } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'targets.js')).href);
const { TEMPLATES, templateById } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'templates', 'index.js')).href);
const index = createTargetIndex(path.join(appDir, 'data'));
const { targets, manifest } = index();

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
    req.setTimeout(15000, () => req.destroy(new Error('timeout')));
    req.on('error', reject);
    req.end();
  });
}

/** `index.js text`。 */
const text = (v, max = 200) => (typeof v === 'string' ? v : typeof v === 'number' ? String(v) : '').slice(0, max);

/** 原版 `api('slots')` 那一段（成功与两种 StudioError 的原句）。 */
function expected(templateId, targetSpec) {
  const tpl = templateById(templateId);
  if (!tpl) return { status: 404, body: JSON.stringify({ error: 'PLUGIN_STUDIO_TEMPLATE', params: { template: text(templateId, 40) }, detail: 'PLUGIN_STUDIO_TEMPLATE' }) };
  const t = targetOf(targets, targetSpec || '');
  if (!t) return { status: 404, body: JSON.stringify({ error: 'PLUGIN_STUDIO_TARGET', params: { target: text(targetSpec, 80) }, detail: 'PLUGIN_STUDIO_TARGET' }) };
  return { status: 200, body: JSON.stringify({ template: tpl.id, target: t, slots: tpl.kinds.includes(t.kind) ? tpl.slots(t, manifest) : [] }) };
}

const firstOf = (kind) => targets.find((t) => t.kind === kind);
const specOf = (t) => (t ? `${t.kind}:${t.key}` : '');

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
      for (const kind of tpl.kinds) {
        const t = firstOf(kind);
        if (t) cases.push([`${tpl.id} × ${kind}（${t.key}）`, tpl.id, specOf(t)]);
      }
      // kinds 之外的目标：slots 一定是 []
      if (!tpl.kinds.includes('music') && firstOf('music')) cases.push([`${tpl.id} × music（kinds 之外 ⇒ []）`, tpl.id, specOf(firstOf('music'))]);
    }
    // 具名挑几个槽位多的
    const op = firstOf('operator');
    cases.push(['art × 运算符（无 spec 前缀，裸键）', 'art', op ? op.key : '']);
    cases.push(['不存在的模板', 'no-such-template', specOf(op)]);
    cases.push(['模板名超长（错误里截 40）', 'x'.repeat(60), specOf(op)]);
    cases.push(['不存在的目标', 'art', 'operator:char_999_nope']);
    cases.push(['目标超长（错误里截 80）', 'art', 'operator:' + 'z'.repeat(120)]);
    cases.push(['空 template 与空 target', '', '']);

    for (const [name, templateId, targetSpec] of cases) {
      const query = '?template=' + encodeURIComponent(templateId) + '&target=' + encodeURIComponent(targetSpec);
      const r = await request({ port, path: '/studio/api/slots' + query });
      const want = expected(templateId, targetSpec);
      check(`${name}：${want.status} + 体逐字节相同（${Buffer.byteLength(want.body)} 字节）`,
        r.status === want.status && r.body.toString('utf8') === want.body,
        { status: r.status, want: want.body.slice(0, 400), got: r.body.toString('utf8').slice(0, 400) });
    }

    const q = '?template=voice&target=' + encodeURIComponent(specOf(op));
    const get = await request({ port, path: '/studio/api/slots' + q });
    const head = await request({ port, path: '/studio/api/slots' + q }, { method: 'HEAD' });
    check('HEAD：无体、Content-Length = GET 体长、json + no-store',
      head.status === 200 && head.body.length === 0
        && Number(head.headers['content-length']) === get.body.length
        && head.headers['content-type'] === 'application/json; charset=utf-8'
        && head.headers['cache-control'] === 'no-store',
      { status: head.status, cl: head.headers['content-length'], get: get.body.length, ct: head.headers['content-type'] });

    // POST 不是读：原版落到 404 页
    const post = await request({ port, path: '/studio/api/slots' + q }, { method: 'POST' });
    check('POST：404 页（只有读路由）', post.status === 404 && String(post.headers['content-type'] || '').startsWith('text/html'),
      { status: post.status, ct: post.headers['content-type'] });
  }
} finally {
  try { child.kill(); } catch { /* 已退出 */ }
  await exited;
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
