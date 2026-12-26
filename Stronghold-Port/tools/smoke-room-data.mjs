// tools/smoke-room-data.mjs — 按房间物化的数据面（W-B，`server/roomAssets.js` + `/room-data/<摘要>/`）的对拍。
//
// 一个**声明了自己模组集合**的房间跑的是「官方 + 它点名的那几个包」，而 `/data/*.json` 送的是「官方 + 全部已装包」。
// 本脚本用真实发行包：建房时只点名 `dev-ext`，然后断言
//   ① `room.state.mods` 就是这个子集，摘要合法；
//   ② `/room-data/<摘要>/<文件>.json` 与 JS `loadData(dir, { workshopDir, excludePacks: 其余包 })` 逐条相等
//      （= `applyWorkshop(官方, [dev-ext])`），且与进程面不同（别的包的关卡 / 素材都不在）；
//   ③ ETag / If-None-Match / 404 与 JS 的 `/room-data/` 分支一致（未登记摘要、白名单外的文件名、坏摘要）；
//   ④ 对局真的跑在这份数据上（子集房间开得了局，能收到 `m.public`）。
//
//   dotnet run --project src\Stronghold.Server -- --app <Forge 发行包> --port 3000
//   node tools/smoke-room-data.mjs --port 3000 --app <Forge 发行包>
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const port = argOf('--port') || '3000';
const appDir = argOf('--app');
if (!appDir) {
  console.error('需要 --app <Forge 发行包目录>（用原 JS 的 loadData 算期望值）');
  process.exit(2);
}
const base = `http://127.0.0.1:${port}`;

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const canon = (value) => {
  if (value === null || typeof value !== 'object') return JSON.stringify(value);
  if (Array.isArray(value)) return `[${value.map(canon).join(',')}]`;
  return `{${Object.keys(value).sort().map((k) => `${JSON.stringify(k)}:${canon(value[k])}`).join(',')}}`;
};
const deepEqual = (a, b) => canon(a) === canon(b);

const SUBSET = ['dev-ext'];
const { loadData } = await import(pathToFileURL(path.join(appDir, 'server', 'data.js')).href);
const { loadWorkshop } = await import(pathToFileURL(path.join(appDir, 'server', 'workshop.js')).href);
const quiet = { warn() {}, error() {}, info() {} };
const workshopDir = path.join(appDir, 'workshop');
const kept = loadWorkshop(workshopDir, { log: quiet }).packs.map((p) => p.id);
check('发行包里装着 dev-ext（子集非空）', kept.includes('dev-ext'), kept);
const excluded = new Set(kept.filter((id) => !SUBSET.includes(id)));
const expected = loadData(path.join(appDir, 'data'), { workshopDir, excludePacks: excluded, log: quiet });
const processData = loadData(path.join(appDir, 'data'), { workshopDir, log: quiet });

// ---- 建房：只点名 dev-ext ---------------------------------------------------------------
const ws = new WebSocket(`ws://127.0.0.1:${port}/ws`);
const buffered = [];
const waiters = new Map();
const waitFor = (type, ms = 15000) => {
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
ws.send(JSON.stringify({ t: 'hello', name: '房间数据面对拍' }));

const welcome = await waitFor('welcome');
ws.send(JSON.stringify({
  t: 'room.create', mode: 'solo', difficulty: 'NORMAL', dev: true,
  mods: welcome.mods.digest, modIds: SUBSET,
}));
const state = await waitFor('room.state');
const digest = state.mods?.digest;
check('room.state.mods 就是这个子集', deepEqual((state.mods?.packs || []).map((p) => p.id).sort(), SUBSET), state.mods);
check('房间摘要合法（64 位小写 hex）', /^[0-9a-f]{64}$/.test(digest || ''), digest);

// ---- ② 逐文件对拍 -----------------------------------------------------------------------
// `support` 不在 JS 的 `DATA_FILES` 白名单里（房间面只答那 16 个文件），所以它单独按 404 验。
const files = ['stages', 'waves', 'config', 'backups', 'chess', 'assets'];
for (const name of files) {
  const res = await fetch(`${base}/room-data/${digest}/${name}.json`, { cache: 'no-store' });
  check(`GET /room-data/<摘要>/${name}.json 200`, res.status === 200, res.status);
  if (res.status !== 200) continue;
  const actual = await res.json();
  check(`/room-data/${name}.json 与 JS（只并 dev-ext）一致`, deepEqual(actual, expected[name]));
}
{
  const roomAssets = await (await fetch(`${base}/room-data/${digest}/assets.json`)).json();
  const roomChars = Object.keys(roomAssets?.chars ?? {}).length;
  const processChars = Object.keys(processData.assets?.chars ?? {}).length;
  check('房间面与进程面不同（别的包的干员素材不在）', roomChars < processChars,
    { room: roomChars, process: processChars });
  const roomStages = await (await fetch(`${base}/room-data/${digest}/stages.json`)).json();
  check('dev-ext 自己的关卡在房间面里', !!roomStages.dev_full_sim, Object.keys(roomStages).filter((k) => k.startsWith('dev_')));
}
{
  const res = await fetch(`${base}/room-data/${digest}/stages.json`, { cache: 'no-store' });
  const etag = res.headers.get('etag');
  check('房间面带 ETag（"room-…"）', !!etag && /^"room-[0-9a-f]{20}"$/.test(etag), etag);
  const again = await fetch(`${base}/room-data/${digest}/stages.json`, { headers: { 'If-None-Match': etag } });
  check('If-None-Match 命中回 304', again.status === 304, again.status);
}

// ---- ③ 404 分支 -------------------------------------------------------------------------
for (const [label, url] of [
  ['白名单外的文件名（support）', `${base}/room-data/${digest}/support.json`],
  ['白名单外的文件名（workshopConflicts）', `${base}/room-data/${digest}/workshopConflicts.json`],
  ['不存在的文件名', `${base}/room-data/${digest}/nope.json`],
  ['未登记的摘要', `${base}/room-data/${'0'.repeat(64)}/stages.json`],
  ['坏摘要', `${base}/room-data/NOT-A-DIGEST/stages.json`],
  ['缺摘要段', `${base}/room-data/stages.json`],
]) {
  const res = await fetch(url);
  check(`${label} ⇒ 404`, res.status === 404, res.status);
}

// ---- ④ 子集房间开得了局 ----------------------------------------------------------------
ws.send(JSON.stringify({ t: 'room.start' }));
const firstPublic = await waitFor('m.public', 30000);
check('子集房间真的开了局（收到 m.public）', typeof firstPublic.phase === 'string', firstPublic.phase);
ws.close();

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
