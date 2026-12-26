// tools/smoke-predispatch.mjs — `server.preDispatch` 声明判据（`preDispatchIssues` + 形状层同名码）的装载期对拍。
//
// 合成 app（`tools/make-predispatch-app.mjs`）：模块缺失 / 路径穿越 / 策略缺失 / 策略坏 JSON / 策略非对象 /
// 拦截类型不认识 / good。期望：JS `loadWorkshop` 与服务器装载的是同一组包（只有 good），
// 六条拒绝逐条同名（`PREDISPATCH_BAD_MODULE` / `_BAD_PATH` / `_BAD_POLICY` ×3 / `_UNKNOWN_TYPE`）。
//
//   dotnet run --project src\Stronghold.Server -- --app artifacts\predispatch-app --port 3139
//   node tools/smoke-predispatch.mjs --port 3139 --app artifacts/predispatch-app [--server-log <服务器输出文件>]
import { readFileSync } from 'node:fs';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const port = argOf('--port') || '3139';
const appDir = argOf('--app') || path.join('artifacts', 'predispatch-app');
const serverLog = argOf('--server-log');
const base = `http://127.0.0.1:${port}`;

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const canon = (v) => (v === null || typeof v !== 'object' ? JSON.stringify(v)
  : Array.isArray(v) ? `[${v.map(canon).join(',')}]`
    : `{${Object.keys(v).sort().map((k) => `${JSON.stringify(k)}:${canon(v[k])}`).join(',')}}`);
const deepEqual = (a, b) => canon(a) === canon(b);

// ---- JS 期望 --------------------------------------------------------------------------------
const { loadWorkshop } = await import(pathToFileURL(path.join(appDir, 'server', 'workshop.js')).href);
const quiet = { warn() {}, error() {}, info() {} };
const loaded = loadWorkshop(path.join(appDir, 'workshop'), { log: quiet });
const jsKept = loaded.packs.map((p) => p.id).sort();
const jsErrors = (loaded.errors || []).map((e) => `${e.pack}:${String(e.reason).split(':')[0].trim()}`).sort();
check('JS 期望：只有 good 装载', deepEqual(jsKept, ['good']), jsKept);
const expectedErrors = [
  'badmodule:PREDISPATCH_BAD_MODULE',
  'badpath:PREDISPATCH_BAD_PATH',
  'badpolicy:PREDISPATCH_BAD_POLICY',
  'badpolicyjson:PREDISPATCH_BAD_POLICY',
  'badpolicytype:PREDISPATCH_BAD_POLICY',
  'unknownintercept:PREDISPATCH_UNKNOWN_TYPE',
];
check('JS 期望：六条拒绝逐条点名', deepEqual(jsErrors, expectedErrors), jsErrors);

// ---- 服务器的身份面：与 JS 装载的是同一组包 ------------------------------------------------
const ws = new WebSocket(`ws://127.0.0.1:${port}/ws`);
const buffered = [];
const waiters = new Map();
const waitFor = (type, ms = 20000) => {
  const hit = buffered.findIndex((m) => m.t === type);
  if (hit >= 0) return Promise.resolve(buffered.splice(hit, 1)[0]);
  return new Promise((resolve, reject) => {
    const timer = setTimeout(() => { waiters.delete(type); reject(new Error('等不到 ' + type)); }, ms);
    waiters.set(type, (m) => { clearTimeout(timer); waiters.delete(type); resolve(m); });
  });
};
ws.onmessage = (ev) => {
  const m = JSON.parse(String(ev.data));
  const waiter = waiters.get(m.t);
  if (waiter) waiter(m); else buffered.push(m);
};
await new Promise((resolve, reject) => {
  const timer = setTimeout(() => reject(new Error('连接超时（服务器没起？）')), 8000);
  ws.onopen = () => { clearTimeout(timer); resolve(); };
  ws.onerror = () => reject(new Error('连接失败'));
});
ws.send(JSON.stringify({ t: 'hello', name: '前置拦截对拍' }));
{
  const welcome = await waitFor('welcome');
  const ids = (welcome.mods?.packs || []).map((p) => p.id).sort();
  check('welcome.mods.packs = JS 装载集合', deepEqual(ids, jsKept), ids);
}
ws.close();
{
  const catalog = await (await fetch(`${base}/mods/catalog.json`, { cache: 'no-store' })).json();
  const ids = (catalog.packs || []).map((p) => p.id).sort();
  check('/mods/catalog.json packs = JS 装载集合', deepEqual(ids, jsKept), ids);
}
{
  const health = await (await fetch(`${base}/healthz`, { cache: 'no-store' })).json();
  check('/healthz.modPacks = 1', health.modPacks === 1, health.modPacks);
}

// ---- 启动日志逐条点名（给了 --server-log 才比）---------------------------------------------
if (serverLog) {
  const log = readFileSync(serverLog, 'utf8');
  for (const expected of expectedErrors) {
    const [packName, code] = expected.split(':');
    check(`日志点名 ${packName}: ${code}`,
      new RegExp(`\\[workshop\\] ${packName}: ${code}:`).test(log), null);
  }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
