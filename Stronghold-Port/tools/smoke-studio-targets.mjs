// tools/smoke-studio-targets.mjs — 工坊的目标选择器：`GET /studio/api/targets?q=&kinds=&limit=`
// （`server/studio/targets.js` 的 `createTargetIndex` / `searchTargets`）。
//
//   node tools/smoke-studio-targets.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3332]
//
// 期望值是原版算出来的：进程内 `import()` `targets.js` 的 `createTargetIndex(app/data)`，对同一个查询跑
// `searchTargets`，再 `JSON.stringify({ targets })`；要求 C# 的**体逐字节相同**（键序 / 数组 / null 全算）。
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
const port = Number(argOf('--port') || 3332);

const { createTargetIndex, searchTargets, targetOf } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'targets.js')).href);
const { suggestId } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'index.js')).href);
const index = createTargetIndex(path.join(appDir, 'data'));
const { targets } = index();

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const children = [];
const child = spawn('dotnet', [dll, '--app', appDir, '--host', '127.0.0.1', '--port', String(port)],
  { stdio: ['ignore', 'pipe', 'pipe'] });
children.push(child);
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

/** 原版那一条：`api('targets')` 的查询解析 + `searchTargets` + `JSON.stringify`。 */
function expected(query) {
  const q = new URLSearchParams(query);
  const kinds = (q.get('kinds') || '').split(',').filter((k) => ['operator', 'token', 'enemy', 'item', 'bond', 'band', 'ui', 'music', 'sound'].includes(k));
  const limit = Math.min(200, Math.max(1, Number(q.get('limit')) || 40));
  return JSON.stringify({ targets: searchTargets(targets, q.get('q') || '', { kinds: kinds.length ? kinds : null, limit }) });
}

try {
  let up = false;
  for (let i = 0; i < 160 && !up; i++) {
    await sleep(400);
    try { up = (await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
  }
  check('服务器起来', up, err.slice(-600));
  if (up) {
    const firstOperator = targets.find((t) => t.kind === 'operator');
    const cases = [
      ['默认（空查询，前 40）', ''],
      ['q=第一个干员的全名', '?q=' + encodeURIComponent(firstOperator ? firstOperator.name : '')],
      ['q=第一个干员名字的前两个字', '?q=' + encodeURIComponent(firstOperator ? firstOperator.name.slice(0, 2) : '')],
      ['q=不可能存在的词', '?q=zzzzzzzz'],
      ['kinds=music,sound&limit=5', '?kinds=music,sound&limit=5'],
      ['kinds=bogus（全被过滤 ⇒ 不过滤）&limit=3', '?kinds=bogus&limit=3'],
      ['limit=0（⇒ 40）', '?limit=0'],
      ['limit=abc（⇒ 40）', '?limit=abc'],
      ['limit=1', '?limit=1'],
      ['limit=300（⇒ 200）', '?limit=300'],
      ['q=music&kinds=music', '?q=music&kinds=music'],
      ['q=空格 与 + 号', '?q=' + encodeURIComponent('a b')],
    ];
    for (const [name, query] of cases) {
      const a = await request({ port, path: '/studio/api/targets' + query });
      const want = expected(query);
      check(`${name}：200 + 体逐字节相同（${Buffer.byteLength(want)} 字节）`,
        a.status === 200 && a.body.toString('utf8') === want,
        { status: a.status, want: want.slice(0, 300), got: a.body.toString('utf8').slice(0, 300) });
    }
    const get = await request({ port, path: '/studio/api/targets?limit=1' });
    const head = await request({ port, path: '/studio/api/targets?limit=1' }, { method: 'HEAD' });
    check('HEAD：无体、Content-Length = GET 体长、json + no-store',
      head.status === 200 && head.body.length === 0
        && Number(head.headers['content-length']) === get.body.length
        && head.headers['content-type'] === 'application/json; charset=utf-8'
        && head.headers['cache-control'] === 'no-store',
      { status: head.status, cl: head.headers['content-length'], get: get.body.length, ct: head.headers['content-type'] });

    // ---- GET /studio/api/suggest-id（`suggestId`）--------------------------------------
    // 临时 app：public / server / shared / data 都是指向真实安装的 junction，plugins/ 是自己的（放一个占位的
    // `texas` 目录，用来钉「被占用就 -2」）。
    const tmpApp = path.resolve('artifacts', 'studio-suggest-app');
    fs.rmSync(tmpApp, { recursive: true, force: true });
    fs.mkdirSync(tmpApp, { recursive: true });
    for (const name of ['public', 'server', 'shared', 'data'])
      fs.symlinkSync(path.join(appDir, name), path.join(tmpApp, name), 'junction');
    fs.mkdirSync(path.join(tmpApp, 'plugins', 'texas'), { recursive: true });
    const taken = new Set(fs.readdirSync(path.join(tmpApp, 'plugins')).map((n) => n.toLowerCase()));
    const suggestPort = port + 1;
    const suggestChild = spawn('dotnet', [dll, '--app', tmpApp, '--host', '127.0.0.1', '--port', String(suggestPort)],
      { stdio: ['ignore', 'pipe', 'pipe'] });
    children.push(suggestChild);
    let suggestUp = false;
    for (let i = 0; i < 160 && !suggestUp; i++) {
      await sleep(400);
      try { suggestUp = (await fetch(`http://127.0.0.1:${suggestPort}/healthz`, { cache: 'no-store' })).ok; } catch { suggestUp = false; }
    }
    check('临时 app 的服务器起来', suggestUp, '');
    if (suggestUp) {
      const firstKey = firstOperator ? firstOperator.key : '';
      const spec = firstKey ? `operator:${firstKey}` : '';
      const suggestCases = [
        ['名字带拉丁字母、与 plugins/ 里的目录同名 ⇒ -2', { name: 'Texas', template: '' }],
        ['中文名字 + 目标 + 模板 ⇒ 目标的键', { name: '德克萨斯', target: spec, template: 'art' }],
        ['空名字、无目标、无模板 ⇒ plugin', { name: '', template: '' }],
        ['只有标点 ⇒ plugin', { name: '!!!', template: '' }],
        ['一个字母 ⇒ plugin', { name: 'a', template: '' }],
        ['名字里的空格与标点折成 -', { name: 'Hello World!', template: '' }],
        ['一个字母 + 模板 ⇒ plugin-<模板>', { name: 'x', template: 'theme' }],
        ['空白名字 + 模板', { name: '   --   ', template: 'bond' }],
        ['超长名字截断', { name: 'A'.repeat(40), template: '' }],
        ['目标的键带 char_ 前缀（模板拼在后面）', { name: '', target: spec, template: 'voice' }],
      ];
      for (const [label, what] of suggestCases) {
        const t = what.target ? targetOf(targets, what.target) : null;
        const query = '?name=' + encodeURIComponent(what.name) + '&template=' + encodeURIComponent(what.template)
          + (what.target ? '&target=' + encodeURIComponent(what.target) : '');
        const r = await request({ port: suggestPort, path: '/studio/api/suggest-id' + query });
        const want = JSON.stringify({ id: suggestId({ name: what.name, target: t, template: what.template }, taken) });
        check(`suggest-id ${label}：${want}`, r.status === 200 && r.body.toString('utf8') === want,
          { status: r.status, want, got: r.body.toString('utf8') });
      }
    }
  }
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
  await exited;
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
