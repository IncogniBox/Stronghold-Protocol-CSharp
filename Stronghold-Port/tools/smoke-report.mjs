// tools/smoke-report.mjs — `applyWorkshop` 的 **report.errors** 通道对拍。
//
//   node tools/make-report-app.mjs
//   node tools/smoke-report.mjs [--app artifacts/report-app] [--dll artifacts/.../Stronghold.Server.dll]
//
// 合成 app 的 `data/` 是空的：素材声明全部走 `MANIFEST_MISSING`；两个包在 `playtest.directToHand` 里抢同一个 id
// ⇒ 一条 `PLAYTEST_ID_COLLISION`。本脚本自己起服务器（报告行出现在**开服时**），用原 JS 的
// `loadWorkshop` + `applyWorkshop({}, packs)` 算出期望的 `report.errors` 与 `workshopSummary(report)`，
// 与服务器日志逐行 / 逐字符比对。
import { spawn } from 'node:child_process';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const appDir = path.resolve(argOf('--app') || path.join('artifacts', 'report-app'));
const dll = path.resolve(argOf('--dll') || path.join('artifacts', 'Stronghold.Server', 'bin', 'Debug', 'net9.0', 'Stronghold.Server.dll'));
const port = Number(argOf('--port') || 3142);
const base = `http://127.0.0.1:${port}`;

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

// ---- ① 期望值：原 JS 的 loadWorkshop + applyWorkshop({}, packs) ------------------------------
const { loadWorkshop } = await import(pathToFileURL(path.join(appDir, 'server', 'workshop.js')).href);
const { applyWorkshop, workshopSummary } = await import(pathToFileURL(path.join(appDir, 'shared', 'workshop.js')).href);
const loaded = loadWorkshop(path.join(appDir, 'workshop'), { log: null });
const loadedIds = (loaded.packs || []).map((p) => p.id).sort();
check('JS 装载了三个合成包（media / p-a / p-b）', JSON.stringify(loadedIds) === JSON.stringify(['media', 'p-a', 'p-b']), loadedIds);

const { report } = applyWorkshop({}, loaded.packs);
const errors = report.errors || [];
const codes = errors.map((e) => `${e.pack}:${e.code}:${e.id}`);
const expectedErrorLines = errors.map((e) => `[workshop] ${e.pack}: ${e.reason}`);
const expectedSummary = `[workshop] applied ${loaded.packs.length} pack(s): ${workshopSummary(report)}`;

// Fixture 自检：空 data/ ⇒ 八条 MANIFEST_MISSING（voices / bondIcons / itemIcons / art ×2 / skins / forms / fx），
// 外加一条 PLAYTEST_ID_COLLISION（p-b 输给 p-a）。
const manifestMissing = codes.filter((c) => c.includes(':MANIFEST_MISSING:'));
const playtest = errors.filter((e) => e.code === 'PLAYTEST_ID_COLLISION');
check('JS 报告 8 条 MANIFEST_MISSING', manifestMissing.length === 8, codes);
check('JS 报告 1 条 PLAYTEST_ID_COLLISION（p-b 输给 p-a）',
  playtest.length === 1 && playtest[0].pack === 'p-b' && playtest[0].id === 'shared' && playtest[0].definedBy === 'p-a',
  playtest);
check('JS 报告总条数 = 9', errors.length === 9, codes);

// ---- ② 起被测服务器（stdout / stderr 收进内存）-----------------------------------------------
const child = spawn('dotnet', [dll, '--app', appDir, '--state', path.join(appDir, 'state'), '--port', String(port)], {
  stdio: ['ignore', 'pipe', 'pipe'],
});
let out = '';
let err = '';
child.stdout.on('data', (d) => { out += String(d); });
child.stderr.on('data', (d) => { err += String(d); });
const stop = () => { try { child.kill(); } catch { /* 已经退出 */ } };
process.on('exit', stop);

let up = false;
for (let i = 0; i < 120 && !up; i++) {
  await sleep(500);
  try { up = (await fetch(`${base}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
}
check('服务器起来了（/healthz 200）', up, { out: out.slice(-400), err: err.slice(-400) });
if (!up) { stop(); process.exit(1); }

try {
  // ---- ③ 报告行：与 JS `report.errors` 的次序 / 文本逐行相等 --------------------------------
  const actualErrorLines = err.split('\n').map((l) => l.trimEnd()).filter((l) => l.startsWith('[workshop] '));
  check('报告行（[workshop] <pack>: <reason>）与 JS report.errors 逐行相等',
    JSON.stringify(actualErrorLines) === JSON.stringify(expectedErrorLines),
    { actual: actualErrorLines, expected: expectedErrorLines });

  // ---- ④ 启动摘要：与 JS `workshopSummary(report)` 逐字符相等 --------------------------------
  const summaryLines = out.split('\n').map((l) => l.trimEnd()).filter((l) => l.startsWith('[workshop] applied '));
  check('启动摘要 = JS workshopSummary(report)',
    summaryLines.length === 1 && summaryLines[0] === expectedSummary,
    { actual: summaryLines, expected: expectedSummary });

  // ---- ⑤ 只读 HTTP 路由：公开房间数 / 账号面 / 房间号正则 / 限流 ------------------------------
  {
    const rooms = await fetch(`${base}/api/rooms`, { cache: 'no-store' });
    const roomsBody = await rooms.json();
    check('GET /api/rooms ⇒ 200 { publicRooms: 0 }（新服务器没有房间）+ no-store',
      rooms.status === 200 && roomsBody.publicRooms === 0
      && (rooms.headers.get('cache-control') || '').includes('no-store'),
      { status: rooms.status, body: roomsBody, cache: rooms.headers.get('cache-control') });

    const account = await fetch(`${base}/api/records/account/someone`, { cache: 'no-store' });
    const accountBody = await account.json();
    check('GET /api/records/account/<NAME> ⇒ 404 NOT_ENABLED（没有引擎账号库）',
      account.status === 404 && accountBody.error === 'NOT_ENABLED', { status: account.status, body: accountBody });

    const badCode = await fetch(`${base}/api/records/abc`, { cache: 'no-store' });
    check('房间号不合法 ⇒ 落到静态 404（不是 JSON，也不占限流额度）',
      badCode.status === 404 && !/json/.test(badCode.headers.get('content-type') || ''),
      { status: badCode.status, type: badCode.headers.get('content-type') });

    const burst = [];
    for (let i = 0; i < 12; i++) {
      const res = await fetch(`${base}/api/records/ABCD`, { cache: 'no-store' });
      burst.push({ status: res.status, retry: res.headers.get('retry-after'), body: await res.text() });
    }
    const last = burst[burst.length - 1];
    check('只读战绩路由限流：12 连发 ⇒ 最后一次 429 + Retry-After: 1 + {"error":"RATE"}',
      last.status === 429 && last.retry === '1' && last.body === '{"error":"RATE"}', last);
    check('限流前的请求是 404 RECORD_NOT_FOUND（JSON）',
      burst.filter((r) => r.status !== 429)
        .every((r) => r.status === 404 && r.body === '{"error":"RECORD_NOT_FOUND"}')
      && burst.some((r) => r.status === 404),
      burst.map((r) => `${r.status}:${r.body}`));

    const afterLimit = await fetch(`${base}/api/records/abc`, { cache: 'no-store' });
    check('限流状态不影响不合法路径（仍是静态 404）',
      afterLimit.status === 404 && !/json/.test(afterLimit.headers.get('content-type') || ''),
      { status: afterLimit.status, type: afterLimit.headers.get('content-type') });
  }

  // ---- ⑥ 三个包都装载（一条 MANIFEST_MISSING 不拒包）----------------------------------------
  const catalog = await (await fetch(`${base}/mods/catalog.json`, { cache: 'no-store' })).json();
  const catalogIds = (catalog.packs || []).map((p) => p.id).sort();
  check('/mods/catalog.json 仍是三个包（报告只点名，不拒包）',
    JSON.stringify(catalogIds) === JSON.stringify(['media', 'p-a', 'p-b']), catalogIds);
} finally {
  stop();
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
