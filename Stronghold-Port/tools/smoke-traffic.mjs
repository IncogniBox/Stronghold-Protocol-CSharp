// tools/smoke-traffic.mjs — `GET /healthz?traffic=1` 的流量计数（`server/http/traffic.js`）。
//
//   node tools/smoke-traffic.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll]
//
// 断言：
//   ① 不带 `?traffic` / `?traffic=0` ⇒ `/healthz` 没有 `traffic` 键；`?traffic=1`（本地端）⇒ 有；
//   ② HTTP 分类：`/js/main.js` 记进 `code`、`/data/chess.json` 记进 `data`；带 `If-None-Match` 复访 ⇒
//      `code.notModified ≥ 1`；`total` 是各类之和；
//   ③ WebSocket：一条连接 + hello/welcome 之后 `ws.connections=1`、`messagesIn/Out ≥ 1`、`payloadIn/Out > 0`，
//      断开后 `open=0`；
//   ④ 转发头把客户端说成公网地址（`cf-connecting-ip: 203.0.113.9`，本机是受信任反代）⇒ `traffic` 不出现；
//   ⑤ `assetHashes`（`server/http/assetIndex.js` + `assetViews.js`）：形状、`last` 的自洽数值、
//      `views['assets.json']` 的字节与 hashed/plain 计数，以及服务出去的清单里真的有 `/~<16hex>/` 段。
import { spawn } from 'node:child_process';
import path from 'node:path';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const appDir = path.resolve(argOf('--app') || path.join('..', 'Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64', 'app'));
const dll = path.resolve(argOf('--dll') || path.join('artifacts', 'Stronghold.Server', 'bin', 'Debug', 'net9.0', 'Stronghold.Server.dll'));
const port = Number(argOf('--port') || 3171);
const base = `http://127.0.0.1:${port}`;

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const child = spawn('dotnet', [dll, '--app', appDir, '--port', String(port)], { stdio: ['ignore', 'pipe', 'pipe'] });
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
check('服务器起来了（/healthz 200）', up, { out: out.slice(-300), err: err.slice(-300) });
if (!up) { stop(); process.exit(1); }

const healthz = async (query = '', headers = {}) => (await fetch(`${base}/healthz${query}`, { cache: 'no-store', headers })).json();

// ---- ① 开关 ------------------------------------------------------------------------------
{
  const plain = await healthz();
  check('不带 ?traffic ⇒ 没有 traffic 键', !('traffic' in plain), Object.keys(plain));
  const off = await healthz('?traffic=0');
  check('?traffic=0 ⇒ 没有 traffic 键', !('traffic' in off), Object.keys(off));
  const on = await healthz('?traffic=1');
  check('?traffic=1（本地端）⇒ 有 traffic', !!on.traffic && typeof on.traffic === 'object', Object.keys(on));
}

// ---- ② HTTP 分类与 304 -------------------------------------------------------------------
{
  const main = await fetch(`${base}/js/main.js`);
  const etag = main.headers.get('etag');
  await main.arrayBuffer();
  const chess = await fetch(`${base}/data/chess.json`);
  await chess.arrayBuffer();
  const again = await fetch(`${base}/js/main.js`, { headers: etag ? { 'if-none-match': etag } : {} });
  await again.arrayBuffer();

  const h = (await healthz('?traffic=1')).traffic;
  check('traffic.http 形状：五类 + total', !!h && ['assets', 'audio', 'code', 'data', 'other', 'total'].every((k) => h.http && h.http[k]),
    h && Object.keys(h.http));
  check('/js/main.js 记进 code（requests ≥ 2、bytes > 0）',
    h?.http?.code?.requests >= 2 && h.http.code.bytes > 0, h?.http?.code);
  check('复访（If-None-Match）⇒ code.notModified ≥ 1', h?.http?.code?.notModified >= 1, h?.http?.code);
  check('/data/chess.json 记进 data（requests ≥ 1、bytes > 0）',
    h?.http?.data?.requests >= 1 && h.http.data.bytes > 0, h?.http?.data);
  const sum = ['assets', 'audio', 'code', 'data', 'other'].reduce((n, k) => n + h.http[k].requests, 0);
  check('http.total.requests = 各类之和', h?.http?.total?.requests === sum, { total: h?.http?.total, sum });
  check('since 是 ISO 时间、seconds 是非负数',
    typeof h?.since === 'string' && !Number.isNaN(Date.parse(h.since)) && typeof h?.seconds === 'number' && h.seconds >= 0,
    { since: h?.since, seconds: h?.seconds });
}

// ---- ③ WebSocket 计数 --------------------------------------------------------------------
{
  const ws = new WebSocket(`ws://127.0.0.1:${port}/ws`);
  const frames = [];
  ws.onmessage = (ev) => frames.push(JSON.parse(String(ev.data)));
  await new Promise((res, rej) => {
    const t = setTimeout(() => rej(new Error('连接超时')), 30000);
    ws.onopen = () => { clearTimeout(t); res(); };
    ws.onerror = () => rej(new Error('连接失败'));
  });
  ws.send(JSON.stringify({ t: 'hello', name: 'TrafficProbe' }));
  for (let i = 0; i < 200 && !frames.some((m) => m.t === 'welcome'); i++) await sleep(20);
  const w = (await healthz('?traffic=1')).traffic.ws;
  check('ws.connections=1、open=1、messagesIn/Out ≥ 1、payloadIn/Out > 0',
    w?.connections === 1 && w.open === 1 && w.messagesIn >= 1 && w.messagesOut >= 1 && w.payloadIn > 0 && w.payloadOut > 0, w);
  ws.close();
  let closed = null;
  for (let i = 0; i < 100 && closed?.open !== 0; i++) {
    await sleep(50);
    closed = (await healthz('?traffic=1')).traffic.ws;
  }
  check('断开后 ws.open=0（connections 仍是 1）', closed?.open === 0 && closed.connections === 1, closed);
}

// ---- ④ 非本地端拿不到 ----------------------------------------------------------------
{
  const remote = await healthz('?traffic=1', { 'cf-connecting-ip': '203.0.113.9' });
  check('转发头说成公网地址 ⇒ traffic 不出现', !('traffic' in remote), Object.keys(remote));
  check('同一个响应里 assetHashes 也不出现', !('assetHashes' in remote), Object.keys(remote));
}

// ---- ⑤ assetHashes（索引 + 清单视图） -------------------------------------------------
{
  // 索引开服 1s 后建、三张视图在就绪后建（`whenReady().then(rebuildAll)`）：给足重试。
  let h = null;
  for (let i = 0; i < 200; i++) {
    const body = await healthz('?traffic=1');
    h = body.assetHashes;
    if (h?.ready && h.last?.files > 0 && h.views?.['assets.json']) break;
    await sleep(250);
  }
  check('assetHashes 与 traffic 同现（?traffic=1 本地端）', !!h && typeof h === 'object', h);
  check('assetHashes 顶层形状：ready/building/generation/files/models/last',
    h && typeof h.ready === 'boolean' && typeof h.building === 'boolean' && typeof h.generation === 'number'
      && typeof h.files === 'number' && typeof h.models === 'number' && !!h.last && typeof h.last === 'object',
    h && Object.keys(h));
  check('索引已就绪：ready=true、files ≥ 1、generation ≥ 1',
    h?.ready === true && h.files >= 1 && h.generation >= 1, { ready: h?.ready, files: h?.files, generation: h?.generation });
  const last = h?.last || {};
  check('last 自洽：files=索引文件数、bytes>0、hashed+reused=files、error=null',
    last.files === h?.files && last.bytes > 0 && last.hashed + last.reused === h?.files && last.error === null,
    last);
  check('last.at 是 ISO 时间、ms 是非负数',
    typeof last.at === 'string' && !Number.isNaN(Date.parse(last.at)) && typeof last.ms === 'number' && last.ms >= 0,
    { at: last.at, ms: last.ms });
  const views = h?.views || {};
  const av = views['assets.json'];
  check('views["assets.json"] = { bytes>0, hashed+plain>0 }',
    !!av && av.bytes > 0 && av.hashed + av.plain > 0, av);
  // 计数不是摆设：清单里真的出现 `/assets/~<16hex>/` 这样的第一段。
  const manifest = await (await fetch(`${base}/data/assets.json`)).text();
  check('服务出去的 assets.json 含 /~<16hex>/ 段', /\/~[0-9a-f]{16}\//.test(manifest), manifest.slice(0, 120));
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
stop();
process.exit(failed.length ? 1 : 0);
