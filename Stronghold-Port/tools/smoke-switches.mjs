// tools/smoke-switches.mjs — 三只**运维环境开关**的口径：`SP_WORKSHOP` / `SP_ASSET_INDEX` / `TRUST_PROXY`。
//
//   node tools/smoke-switches.mjs [--dll artifacts/.../Stronghold.Server.dll]
//
// 对拍 `server/index.js`（`envWorkshop` → `workshopDir`）、`http/config.js assetIndexOptionsFrom`、
// `http/config.js parseTrustProxy`：
//   ① `SP_WORKSHOP=<目录>` 换掉工坊根：装载集合（`/mods/catalog.json` / `welcome.mods`）与包声明路由
//      （`pack.json.routes`）都从被覆盖的那一棵读；没设时仍是 `<app>/workshop`（外部包不可见）；
//   ② `SP_ASSET_INDEX` ∈ 0 / off / false / no 关掉内容哈希通道：`/healthz?traffic=1` 的 `assetHashes` 是 null；
//      其余值（含未设置、`1`）保持对象；
//   ③ `TRUST_PROXY`（JS 的名字；本端口旧名 `SP_TRUST_PROXY` 仍认）：`0`/`no` ⇒ 不信转发头（回环连接拿到
//      `devAllowed`），`1` ⇒ 信（`X-Forwarded-For: 8.8.8.8` 让会话变成非本地端 ⇒ 没有 `devAllowed`）。
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const dll = path.resolve(argOf('--dll') || path.join('artifacts', 'Stronghold.Server', 'bin', 'Debug', 'net9.0', 'Stronghold.Server.dll'));
const tempApp = path.resolve('artifacts', 'switches-app');
const extWorkshop = path.resolve('artifacts', 'switches-workshop');

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

// ---- 合成 app + 一个「外部」工坊根 ------------------------------------------------------------
fs.rmSync(tempApp, { recursive: true, force: true });
fs.cpSync(path.resolve('artifacts', 'gates-app'), tempApp, { recursive: true });
fs.rmSync(path.join(tempApp, 'workshop'), { recursive: true, force: true });
fs.rmSync(path.join(tempApp, 'plugins'), { recursive: true, force: true });
const dataDir = path.join(tempApp, 'data');
fs.rmSync(dataDir, { recursive: true, force: true });
fs.mkdirSync(dataDir, { recursive: true });
const emptyData = {
  config: { modes: {}, economy: {}, unite: { templates: {} } },
  chess: {}, bonds: {}, garrisons: {}, items: {}, bands: {}, effects: {},
  choices: { cards: { bounty: [] }, pools: {} },
  enemies: {}, factions: { entries: {} }, waves: {}, stages: {}, bosses: {}, tokens: {},
  backups: { units: {}, tokens: {}, diy: { slots: {}, operators: {}, ownedPool: [] } },
  assets: { version: 1, groups: {} },
};
for (const [name, doc] of Object.entries(emptyData))
  fs.writeFileSync(path.join(dataDir, name + '.json'), JSON.stringify(doc));

fs.rmSync(extWorkshop, { recursive: true, force: true });
const packDir = path.join(extWorkshop, 'sw-pack');
fs.mkdirSync(path.join(packDir, 'files'), { recursive: true });
fs.writeFileSync(path.join(packDir, 'pack.json'), JSON.stringify({
  id: 'sw-pack', name: 'Switch Pack', version: '1.0.0', author: 'switches smoke', gameVersion: '0.3.1',
  description: 'SP_WORKSHOP 覆盖根里的那一个包。',
  content: ['chess'],
  routes: [{ path: '/sw/info.json', file: 'files/info.json' }],
}, null, 2) + '\n');
fs.writeFileSync(path.join(packDir, 'chess.json'), JSON.stringify({ sw_chess: {} }, null, 2) + '\n');
fs.writeFileSync(path.join(packDir, 'files', 'info.json'), '{"from":"sw-pack","marker":"sw-info"}\n');

function startServer(port, envExtra) {
  const env = { ...process.env };
  for (const k of ['SP_WORKSHOP', 'SP_ASSET_INDEX', 'TRUST_PROXY', 'SP_TRUST_PROXY']) delete env[k];
  Object.assign(env, envExtra || {});
  const child = spawn('dotnet', [dll, '--app', tempApp, '--host', '127.0.0.1', '--port', String(port),
    '--state', path.join('artifacts', `switches-state-${port}`)], { stdio: ['ignore', 'pipe', 'pipe'], env });
  const logs = { out: '', err: '' };
  child.stdout.on('data', (d) => { logs.out += String(d); });
  child.stderr.on('data', (d) => { logs.err += String(d); });
  const exited = new Promise((res) => child.on('exit', (code) => res(code)));
  return {
    logs,
    up: async () => {
      for (let i = 0; i < 160; i++) {
        await sleep(400);
        try { if ((await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).ok) return true; } catch { /* 还没起来 */ }
      }
      return false;
    },
    stop: async () => { try { child.kill(); } catch { /* 已退出 */ } await exited; },
  };
}

async function getJson(port, route) {
  const res = await fetch(`http://127.0.0.1:${port}${route}`, { cache: 'no-store' });
  let body = null;
  try { body = await res.json(); } catch { /* 非 JSON */ }
  return { status: res.status, body };
}

/** 一条连接发 hello，返回 welcome；带上 `X-Forwarded-For`（`TRUST_PROXY` 那组要用）。 */
async function hello(port, name, forwardedFor) {
  const ws = new WebSocket(`ws://127.0.0.1:${port}/ws`, forwardedFor ? { headers: { 'X-Forwarded-For': forwardedFor } } : undefined);
  const frames = [];
  await new Promise((res, rej) => {
    const t = setTimeout(() => rej(new Error('连接超时')), 60000);
    ws.onopen = () => { clearTimeout(t); res(); };
    ws.onerror = () => rej(new Error('连接失败'));
  });
  ws.onmessage = (ev) => frames.push(JSON.parse(String(ev.data)));
  ws.send(JSON.stringify({ t: 'hello', name, rid: 1 }));
  for (let i = 0; i < 300; i++) {
    const w = frames.find((m) => m.t === 'welcome');
    if (w) { ws.close(); return w; }
    await sleep(20);
  }
  ws.close();
  throw new Error('welcome 超时');
}

// ---- ① 默认工坊根：外部那个包完全不可见 --------------------------------------------------------
const srvA = startServer(3297, {});
try {
  check('默认：服务器起来', await srvA.up(), srvA.logs.err.slice(-600));
  const sw = await getJson(3297, '/sw/info.json');
  check('默认：外部工坊根里的包不在（/sw/info.json 404）', sw.status === 404, sw.status);
  const catalog = await getJson(3297, '/mods/catalog.json');
  check('默认：/mods/catalog.json 没有 sw-pack',
    catalog.status === 200 && !(catalog.body?.packs || []).some((p) => p.id === 'sw-pack'), catalog.body && catalog.body.packs);
  const w = await hello(3297, 'SwitchDefault');
  check('默认：welcome 不带 mods（一个包都没装）', !('mods' in w), Object.keys(w));
} finally {
  await srvA.stop();
}

// ---- ② SP_WORKSHOP：装载集合与包声明路由都跟着换 -----------------------------------------------
const srvB = startServer(3298, { SP_WORKSHOP: extWorkshop });
try {
  check('SP_WORKSHOP：服务器起来', await srvB.up(), srvB.logs.err.slice(-600));
  const sw = await getJson(3298, '/sw/info.json');
  check('SP_WORKSHOP：声明路由来自被覆盖的工坊根（/sw/info.json 200）',
    sw.status === 200 && sw.body?.marker === 'sw-info', sw);
  const catalog = await getJson(3298, '/mods/catalog.json');
  check('SP_WORKSHOP：/mods/catalog.json 里有 sw-pack',
    catalog.status === 200 && (catalog.body?.packs || []).some((p) => p.id === 'sw-pack'), catalog.body && catalog.body.packs);
  const w = await hello(3298, 'SwitchOverridden');
  check('SP_WORKSHOP：welcome.mods.packs 里也有 sw-pack（同一份装载集合）',
    Array.isArray(w.mods?.packs) && w.mods.packs.some((p) => p.id === 'sw-pack'), w.mods && w.mods.packs?.map((p) => p.id));
} finally {
  await srvB.stop();
}

// ---- ③ SP_ASSET_INDEX：关掉内容哈希通道 --------------------------------------------------------
const srvC = startServer(3299, { SP_ASSET_INDEX: '0' });
try {
  check('SP_ASSET_INDEX=0：服务器起来', await srvC.up(), srvC.logs.err.slice(-600));
  const health = await getJson(3299, '/healthz?traffic=1');
  check('SP_ASSET_INDEX=0 ⇒ /healthz?traffic=1 的 assetHashes 是 null',
    health.status === 200 && health.body?.assetHashes === null, health.body && health.body.assetHashes);
} finally {
  await srvC.stop();
}
const srvD = startServer(3300, { SP_ASSET_INDEX: 'off' });
try {
  check('SP_ASSET_INDEX=off：服务器起来', await srvD.up(), srvD.logs.err.slice(-600));
  const health = await getJson(3300, '/healthz?traffic=1');
  check('SP_ASSET_INDEX=off ⇒ assetHashes 也是 null', health.body?.assetHashes === null, health.body && health.body.assetHashes);
} finally {
  await srvD.stop();
}
const srvE = startServer(3301, { SP_ASSET_INDEX: '1' });
try {
  check('SP_ASSET_INDEX=1：服务器起来', await srvE.up(), srvE.logs.err.slice(-600));
  const health = await getJson(3301, '/healthz?traffic=1');
  check('SP_ASSET_INDEX=1 ⇒ assetHashes 是对象（含 views 对象）',
    health.body?.assetHashes && typeof health.body.assetHashes === 'object'
      && health.body.assetHashes.views && typeof health.body.assetHashes.views === 'object',
    health.body && health.body.assetHashes);
} finally {
  await srvE.stop();
}

// ---- ④ TRUST_PROXY：转发头信不信 ---------------------------------------------------------------
const srvF = startServer(3302, { TRUST_PROXY: '0' });
try {
  check('TRUST_PROXY=0：服务器起来', await srvF.up(), srvF.logs.err.slice(-600));
  const w = await hello(3302, 'ProxyNever', '8.8.8.8');
  check('TRUST_PROXY=0 ⇒ 忽略 X-Forwarded-For（回环会话仍带 devAllowed）', w.devAllowed === true, Object.keys(w));
} finally {
  await srvF.stop();
}
const srvG = startServer(3303, { TRUST_PROXY: 'no' });
try {
  check('TRUST_PROXY=no：服务器起来', await srvG.up(), srvG.logs.err.slice(-600));
  const w = await hello(3303, 'ProxyNo', '8.8.8.8');
  check('TRUST_PROXY=no ⇒ 同样忽略（JS 的 no/off/never 都在 false 那一侧）', w.devAllowed === true, Object.keys(w));
} finally {
  await srvG.stop();
}
const srvH = startServer(3304, { TRUST_PROXY: '1' });
try {
  check('TRUST_PROXY=1：服务器起来', await srvH.up(), srvH.logs.err.slice(-600));
  const w = await hello(3304, 'ProxyAlways', '8.8.8.8');
  check('TRUST_PROXY=1 ⇒ 信 X-Forwarded-For（8.8.8.8 ⇒ 非本地端 ⇒ 没有 devAllowed）',
    !('devAllowed' in w), Object.keys(w));
} finally {
  await srvH.stop();
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
