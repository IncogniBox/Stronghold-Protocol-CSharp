// tools/smoke-manifest.mjs — **清单形状层**（`shared/workshop.js normalizePackManifest`）的装载期对拍。
//
// 合成 app（`tools/make-manifest-app.mjs`）：每个坏包只违反一条规则，okpack 合法。
// 期望：JS `loadWorkshop` 与被测服务器装载的是**同一组**包（只有 okpack），两侧拒绝码逐条相同；
// `target: "stardust"` 只被认识（foreign，不进装载集合），`plugin.json` 目录静默跳过，
// 没有 pack.json 的目录点名 "pack.json is missing"。
//
//   dotnet run --project src\Stronghold.Server -- --app artifacts\manifest-app --port 3135
//   node tools/smoke-manifest.mjs --port 3135 --app artifacts/manifest-app [--server-log <服务器输出文件>]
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
const port = argOf('--port') || '3135';
const appDir = argOf('--app') || path.join('artifacts', 'manifest-app');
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
const jsForeign = (loaded.foreign || []).map((f) => f.pack).sort();
check('JS 期望：只有 okpack 装载', deepEqual(jsKept, ['okpack']), jsKept);
const expectedErrors = [
  'badcontent:UNKNOWN_CONTENT_FILE',
  'badid:BAD_PACK_ID',
  'badvoices:VOICE_NEEDS_ASSETS',
  'behaviournocombat:BEHAVIOUR_NEEDS_COMBAT',
  'disabled:ENABLED_FALSE',
  'emptypack:EMPTY_PACK',
  'enabledstr:ENABLED_BAD_SHAPE',
  'idmismatch:PACK_ID_MISMATCH',
  'metanocombat:META_NEEDS_COMBAT',
  'nolicense:ASSETS_NEED_LICENSE',
  'nopackjson:pack.json is missing',
  'unknownfield:PACK_UNKNOWN_FIELD',
  'variantnocombat:VARIANTS_NEED_COMBAT',
];
check('JS 期望：十三条拒绝逐条点名', deepEqual(jsErrors, expectedErrors), jsErrors);
check('JS 期望：stardust 是 foreign（进装载集合之外）', deepEqual(jsForeign, ['stardust']), jsForeign);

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
ws.send(JSON.stringify({ t: 'hello', name: '清单形状对拍' }));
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

// ---- 启动日志逐条点名同一批拒绝码（给了 --server-log 才比）---------------------------------
if (serverLog) {
  let log = readFileSync(serverLog, 'utf8');
  // stardust 那一句走 `log.info`（stdout）；给了 `.err.log` 时把同目录的 `.out.log` 一并读进来。
  if (serverLog.endsWith('.err.log')) {
    try { log += '\n' + readFileSync(serverLog.slice(0, -'.err.log'.length) + '.out.log', 'utf8'); } catch { /* 没有 stdout 文件 */ }
  }
  for (const expected of expectedErrors) {
    const [pack, code] = expected.split(':');
    // 没有拒绝码的那一条（`pack.json is missing`）日志行尾没有冒号。
    const tail = code === 'pack.json is missing' ? '' : ':';
    check(`日志点名 ${pack}: ${code}`,
      new RegExp(`\\[workshop\\] ${pack}: ${code.replace(/\./g, '\\.')}${tail}`).test(log), null);
  }
  check('日志点名 stardust 是声明型包',
    /\[workshop\] stardust: target "stardust" — declaration-only/.test(log), null);
  check('plugin.json 目录静默跳过（日志里没有 pluginonly）', !/\[workshop\] pluginonly:/.test(log), null);
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
