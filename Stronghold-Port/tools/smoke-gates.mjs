// tools/smoke-gates.mjs — 装载期**声明判据**（`server/workshop.js` 的 panelModuleIssues / metaIssues / battleIssues /
// roomIssues / serverModuleIssues / i18nIssues / noticesIssues / fxManifestIssues / playtestUnknownIds）的对拍。
//
// 合成 app（`tools/make-gates-app.mjs`）：每个坏包只违反一条判据，`okpack` / `goodplaytest` 合法。
// 期望：JS `loadWorkshop` 与被测服务器装载的是**同一组**包（坏包全部缺席），且启动日志里逐条点名同一批拒绝码。
//
//   dotnet run --project src\Stronghold.Server -- --app artifacts\gates-app --port 3131
//   node tools/smoke-gates.mjs --port 3131 --app artifacts\gates-app [--server-log <服务器输出文件>]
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
const port = argOf('--port') || '3131';
const appDir = argOf('--app') || path.join('artifacts', 'gates-app');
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

// ---- JS 期望：loadWorkshop 装载的包 + 每条错误的代码 -----------------------------------------
const { loadWorkshop } = await import(pathToFileURL(path.join(appDir, 'server', 'workshop.js')).href);
const quiet = { warn() {}, error() {}, info() {} };
const loaded = loadWorkshop(path.join(appDir, 'workshop'), { log: quiet });
const jsKept = loaded.packs.map((p) => p.id).sort();
const jsErrors = (loaded.errors || []).map((e) => `${e.pack}:${String(e.reason).split(':')[0].trim()}`).sort();
check('JS 期望：只有 okpack / goodplaytest 装载', deepEqual(jsKept, ['goodplaytest', 'okpack']), jsKept);
const expectedCodes = [
  'badbattle:BATTLE_BAD_MODULE', 'badfx:FX_MANIFEST_BAD', 'badi18n:I18N_BAD_FILE',
  'badmeta:META_BAD_MODULE', 'badmodule:MODULES_BAD_ENTRY', 'badnotices:NOTICES_BAD_FILE',
  'badpanel:CLIENT_BAD_PANEL_MODULE', 'badplaytest:PLAYTEST_UNKNOWN_CHESS', 'badroom:ROOM_BAD_MODULE',
  'badstyle:CLIENT_BAD_SCREEN_STYLE',
];
check('JS 期望：十个坏包各自点名一条拒绝码', deepEqual(jsErrors, expectedCodes), jsErrors);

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
ws.send(JSON.stringify({ t: 'hello', name: '判据对拍' }));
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
  check('/healthz.modPacks = 2', health.modPacks === 2, health.modPacks);
}

// ---- 启动日志逐条点名同一批拒绝码（给了 --server-log 才比）---------------------------------
if (serverLog) {
  const log = readFileSync(serverLog, 'utf8');
  for (const expected of expectedCodes) {
    const [pack, code] = expected.split(':');
    check(`日志点名 ${pack}: ${code}`, new RegExp(`\\[workshop\\] ${pack}: ${code}:`).test(log), null);
  }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
