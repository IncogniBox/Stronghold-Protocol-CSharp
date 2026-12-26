// tools/smoke-workshop-routes.mjs — 包声明的**只读 HTTP 路由**（`pack.json.routes`，DESIGN §28.13 / §28.35）。
//
//   node tools/smoke-workshop-routes.mjs [--dll artifacts/.../Stronghold.Server.dll]
//
// 覆盖 `server/http/workshop.js workshopRoutesFor` 与 `server/http/routeMount.js coreRouteShadow`：
//   ① 声明路径逐字命中 ⇒ 200 + 磁盘字节 + `Cache-Control`（缺省 `no-cache` / `no-store` / `public, max-age=86400`），HEAD 无体；
//   ② 声明了但文件缺失 ⇒ 404（不回落核心同名文件）；
//   ③ 两个包抢同一条路径 ⇒ 包 id 小的赢（另一个包里那份不发出去）；
//   ④ **核心先吃**：`/healthz`（逐字端点）与 `/data/chess.json`（核心挂载里真的存在）⇒ 声明不生效、包照常装载；
//      只落在 `/data/` 命名空间而没有同名核心文件（`/data/pack-a.json`）⇒ 照常服务；
//   ⑤ 没声明的包内文件不可达（只答逐字命中的声明）；坏路由声明（`.js` / `..`）⇒ 整包不装载；
//   ⑥ 每一条被丢掉/降级的声明都有一行 `[workshop] route …` 点名。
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
const port = Number(argOf('--port') || 3281);
const tempApp = path.resolve('artifacts', 'routes-app');

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

// ---- 合成 app：gates-app 的代码面 + 空数据面 ---------------------------------------------------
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
  enemies: {}, factions: { entries: {} }, forms: {}, waves: {}, stages: {}, bosses: {}, tokens: {},
  backups: { units: {}, tokens: {}, diy: { slots: {}, operators: {}, ownedPool: [] } },
  assets: { version: 1, groups: {} },
};
for (const [name, doc] of Object.entries(emptyData))
  fs.writeFileSync(path.join(dataDir, name + '.json'), JSON.stringify(doc));

const meta = (id) => ({
  id, name: 'Routes ' + id, version: '1.0.0', author: 'routes smoke',
  gameVersion: '0.3.1', description: 'pack.json.routes 的只读路由对拍包。',
});
function pack(id, manifest, files) {
  const dir = path.join(tempApp, 'workshop', id);
  fs.mkdirSync(dir, { recursive: true });
  fs.writeFileSync(path.join(dir, 'pack.json'), JSON.stringify(manifest, null, 2) + '\n');
  for (const [rel, content] of Object.entries(files)) {
    const abs = path.join(dir, ...rel.split('/'));
    fs.mkdirSync(path.dirname(abs), { recursive: true });
    fs.writeFileSync(abs, content);
  }
}

const A_INFO = '{"from":"a-pack","marker":"a-info"}\n';
const B_INFO = '{"from":"b-pack","marker":"b-info"}\n';
const A_DATA = '{"from":"a-pack","marker":"a-data"}\n';
const MARKERS = { aInfo: 'a-info', bInfo: 'b-info', aData: 'a-data' };

// a-pack：正常 / 缺失 / 落在 /data/ 命名空间 / 两条核心先吃。
pack('a-pack', {
  ...meta('a-pack'),
  routes: [
    { path: '/pack-a/info.json', file: 'files/info.json' },
    { path: '/pack-a/private.json', file: 'files/missing.json' },
    { path: '/data/pack-a.json', file: 'files/data.json' },
    { path: '/healthz', file: 'files/info.json' },
    { path: '/data/chess.json', file: 'files/data.json' },
  ],
}, {
  'files/info.json': A_INFO,
  'files/data.json': A_DATA,
});

// b-pack：抢同一条路径（输）+ 三种缓存语义各一条。
pack('b-pack', {
  ...meta('b-pack'),
  routes: [
    { path: '/pack-a/info.json', file: 'files/info.json' },
    { path: '/b/default.json', file: 'files/def.json' },
    { path: '/b/no-store.json', file: 'files/ns.json', cache: 'no-store' },
    { path: '/b/public.json', file: 'files/pub.json', cache: 'public' },
  ],
}, {
  'files/info.json': B_INFO,
  'files/def.json': '{"marker":"b-default"}\n',
  'files/ns.json': '{"marker":"b-no-store"}\n',
  'files/pub.json': '{"marker":"b-public"}\n',
});

// bad-pack：路由声明本身不合法（`.js` + `..`）⇒ 整包不装载，一条服务面都不留。
pack('bad-pack', {
  ...meta('bad-pack'),
  routes: [{ path: '/bad/leak.json', file: '../outside.json' }],
}, { 'files/ok.json': '{"marker":"bad"}\n' });

function startServer(p) {
  const child = spawn('dotnet', [dll, '--app', tempApp, '--host', '127.0.0.1', '--port', String(p)],
    { stdio: ['ignore', 'pipe', 'pipe'] });
  const logs = { out: '', err: '' };
  child.stdout.on('data', (d) => { logs.out += String(d); });
  child.stderr.on('data', (d) => { logs.err += String(d); });
  const exited = new Promise((res) => child.on('exit', (code) => res(code)));
  return { child, logs, stop: async () => { try { child.kill(); } catch { /* 已退出 */ } await exited; } };
}

async function fetchText(p, route, method = 'GET') {
  const res = await fetch(`http://127.0.0.1:${p}${route}`, { method, cache: 'no-store' });
  return { status: res.status, headers: res.headers, text: method === 'HEAD' ? '' : await res.text() };
}

const srv = startServer(port);
try {
  let up = false;
  for (let i = 0; i < 160 && !up; i++) {
    await sleep(500);
    try { up = (await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
  }
  check('服务器起来', up, srv.logs.err.slice(-800));
  const log = srv.logs.out + srv.logs.err;
  if (up) {
    const info = await fetchText(port, '/pack-a/info.json');
    check('声明路径 ⇒ 200、体 = 磁盘字节、application/json、Cache-Control: no-cache',
      info.status === 200 && info.text === A_INFO
        && info.headers.get('content-type') === 'application/json; charset=utf-8'
        && info.headers.get('cache-control') === 'no-cache', info);
    const head = await fetchText(port, '/pack-a/info.json', 'HEAD');
    // Node 的 fetch 在 HEAD 上不暴露 Content-Length（undici 的行为）；服务器确实发了它（Invoke-WebRequest 可见），
    // 这里只钉「同样的状态与类型、没有体」这一半。
    check('HEAD ⇒ 同样状态与类型、无体',
      head.status === 200 && head.text === ''
        && head.headers.get('content-type') === 'application/json; charset=utf-8', head);

    const missing = await fetchText(port, '/pack-a/private.json');
    check('声明了但文件缺失 ⇒ 404（不回落核心同名文件）',
      missing.status === 404 && missing.text.includes('页面不存在'), missing);

    const reserved = await fetchText(port, '/data/pack-a.json');
    check('只落在 /data/ 命名空间、核心没有同名文件 ⇒ 照常服务', reserved.status === 200 && reserved.text === A_DATA, reserved);

    const coreHealth = await fetchText(port, '/healthz');
    let health = null;
    try { health = JSON.parse(coreHealth.text); } catch { health = null; }
    check('核心先吃：/healthz 仍是引擎的（不是包里那份 JSON）',
      coreHealth.status === 200 && health && health.ok === true && !coreHealth.text.includes(MARKERS.aInfo), coreHealth.text.slice(0, 120));

    const coreData = await fetchText(port, '/data/chess.json');
    check('核心先吃：/data/chess.json 送核心文件（声明被丢掉）',
      coreData.status === 200 && !coreData.text.includes(MARKERS.aData), coreData.text.slice(0, 120));

    check('两个包抢同一条路径：包 id 小的（a-pack）赢',
      info.text.includes(MARKERS.aInfo) && !info.text.includes(MARKERS.bInfo), info.text);

    const def = await fetchText(port, '/b/default.json');
    check('缺省 cache ⇒ no-cache', def.status === 200 && def.headers.get('cache-control') === 'no-cache', def.headers.get('cache-control'));
    const ns = await fetchText(port, '/b/no-store.json');
    check('cache: no-store ⇒ no-store', ns.status === 200 && ns.headers.get('cache-control') === 'no-store', ns.headers.get('cache-control'));
    const pub = await fetchText(port, '/b/public.json');
    check('cache: public ⇒ public, max-age=86400', pub.status === 200 && pub.headers.get('cache-control') === 'public, max-age=86400', pub.headers.get('cache-control'));

    const unregistered = await fetchText(port, '/pack-a/files/info.json');
    check('没声明的包内路径不可达（只答逐字命中的声明）', unregistered.status === 404, unregistered.status);

    const index = await fetchText(port, '/packs/index.json');
    let indexBody = null;
    try { indexBody = JSON.parse(index.text); } catch { indexBody = null; }
    check('坏路由声明的包整体不装载（/packs/index.json 里没有 bad-pack）',
      index.status === 200 && indexBody && !(indexBody.packs || []).some((p) => p.id === 'bad-pack'), index.text.slice(0, 200));
    const leak = await fetchText(port, '/bad/leak.json');
    check('坏包的那条声明也不存在', leak.status === 404, leak.status);

    check('日志点名：抢路径（already declared by pack "a-pack"）',
      log.includes('[workshop] route b-pack /pack-a/info.json: already declared by pack "a-pack"'), null);
    check('日志点名：逐字端点被核心先吃（/healthz）',
      log.includes('[workshop] route a-pack /healthz: the engine answers this path first') && log.includes('DESIGN §28.35'), null);
    check('日志点名：核心挂载里真的有那个文件（/data/chess.json）',
      log.includes('[workshop] route a-pack /data/chess.json: the engine answers this path first')
        && log.includes('the core mount "data" already serves'), null);
    check('日志点名：声明了但文件缺失（路径仍服务，404）',
      log.includes('[workshop] route a-pack /pack-a/private.json: "files/missing.json" is declared in pack.json but missing'), null);
    check('日志点名：坏声明（ROUTE_BAD_FILE）拒整包',
      /\[workshop\] bad-pack: ROUTE_BAD_FILE:/.test(log), log.split(/\r?\n/).filter((l) => l.includes('bad-pack')));
  }
} finally {
  await srv.stop();
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
