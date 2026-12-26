// tools/smoke-pack-source-scan.mjs — 装载期的**源码静态扫描**：`server.modules` / `server.battle` /
// `server.room` / `server.meta` 的模块源码在 import 之前就会被判（代码带 `process` / `globalThis` / 时钟 / 随机 …）。
//
//   node tools/smoke-pack-source-scan.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll]
//
// 期望值**直接取自原版**：本脚本 `import()` 原工程的四个判定函数
// （`modModules.serverModuleSourceIssues` / `battlePack.battleSourceIssues` /
// `roomPack.roomSourceIssues` / `match/metaPack.metaSourceIssues`），把同一份源码喂进去拿到 `{code, reason}`，
// 再要求 C# 的装载日志与 `mods` 目录逐条相同（reason 一字不差）。
//
// 钉住的不对称（容易移植错的那几处）：
//   * `server.modules` **只**取 `SERVER_CODE_FORBIDDEN_GLOBALS` —— 同一份 `Date.now()` 在 `server.modules` 里合法、
//     在 `server.battle` 里是 `BATTLE_BAD_SOURCE`；
//   * `server.battle` 里 `import './lib/x.js'` 不成立（服务端按 `data:` 装载）⇒ `BATTLE_BAD_IMPORT`；
//     `server.meta` 里 `./x.js` 与「`../` 不超过声明路径深度」的相对 import 是合法的；
//   * 被扫描判死的包**整包不在**装载集合里（`/mods/catalog.json` 与 `welcome.mods` 都没有它），不是「加载了但没生效」。
import { spawn } from 'node:child_process';
import fs from 'node:fs';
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
const port = Number(argOf('--port') || 3321);
const tempApp = path.resolve('artifacts', 'source-scan-app');

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

// ---- 合成 app -----------------------------------------------------------------------------------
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

const meta = (id, extra) => ({
  id, name: '扫描 ' + id, version: '1.0.0', author: 'source scan smoke', gameVersion: '0.3.1',
  description: '装载期源码静态扫描的对拍包。',
  ...extra,
});

function writePack(id, manifest, files) {
  const dir = path.join(tempApp, 'workshop', id);
  fs.mkdirSync(dir, { recursive: true });
  fs.writeFileSync(path.join(dir, 'pack.json'), JSON.stringify(manifest, null, 2) + '\n');
  for (const [rel, text] of Object.entries(files || {})) {
    const abs = path.join(dir, ...rel.split('/'));
    fs.mkdirSync(path.dirname(abs), { recursive: true });
    fs.writeFileSync(abs, text);
  }
}

// ---- 各种源码 -----------------------------------------------------------------------------------
const CLEAN_MODULE = 'export function registerServer(host) {\n  host.log && host.log("ok");\n}\n';
const MODULES_PROCESS = 'export function registerServer() {\n  if (process.env.SP_TEST) return;\n}\n';
const MODULES_CLOCK = 'export function registerServer(host) {\n  host.boot(() => Date.now());\n}\n';
const BATTLE_RANDOM = 'export function install(battle) {\n  battle.rng.seed(Math.random());\n}\n';
const BATTLE_REL_IMPORT = 'import { helper } from "./lib/helper.js";\nexport function install() { return helper; }\n';
const ROOM_FETCH = 'export function install(room) {\n  fetch("http://example.invalid/");\n}\n';
const META_CLOCK = 'export function registerMeta() {\n  Date.now();\n}\n';
const META_CLIMB = 'import { x } from "../../engine.js";\nexport function registerMeta() { return x; }\n';
const META_REL_OK = 'import { helper } from "./helper.js";\nexport function registerMeta(reg) { reg.helper = helper; }\n';
const META_HELPER = 'export const helper = 1;\n';

// 合法：`server.modules` 里 `Date.now()` 是正当的（boot / shutdown / healthz 在对局之外跑）。
writePack('ok-modules', meta('ok-modules', { server: { modules: [{ id: 'clock', entry: 'mods/clock.mjs', uses: ['boot'] }] } }),
  { 'mods/clock.mjs': MODULES_CLOCK });
// 非法：`process` 在 `server.modules` 里（只有服务端表拦它）。
writePack('bad-modules', meta('bad-modules', { server: { modules: [{ id: 'env', entry: 'mods/env.mjs', uses: ['boot'] }] } }),
  { 'mods/env.mjs': MODULES_PROCESS });
// 非法：`server.battle` 里的 `Math.random`（kit 表在这一层生效）。
writePack('bad-battle-src', meta('bad-battle-src', { combat: true, server: { battle: { module: 'battle/b.mjs' } } }),
  { 'battle/b.mjs': BATTLE_RANDOM });
// 非法：`server.battle` 里的包相对 import（服务端当 data: URL 装载）。
writePack('bad-battle-import', meta('bad-battle-import', { combat: true, server: { battle: { module: 'battle/b.mjs' } } }),
  { 'battle/b.mjs': BATTLE_REL_IMPORT });
// 非法：`server.room` 里的 `fetch`。
writePack('bad-room-src', meta('bad-room-src', { server: { room: { module: 'room/r.mjs' } } }),
  { 'room/r.mjs': ROOM_FETCH });
// 非法：`server.meta` 里的 `Date.now`。
writePack('bad-meta-src', meta('bad-meta-src', { combat: true, content: ['bonds'], server: { meta: { module: 'meta/m.mjs', registers: ['bond:scan_bond'] } } }),
  { 'meta/m.mjs': META_CLOCK, 'bonds.json': JSON.stringify({ scan_bond: {} }, null, 2) + '\n' });
// 非法：`server.meta` 从 `meta/` 往上爬两层（深度只有 1）。
writePack('bad-meta-import', meta('bad-meta-import', { combat: true, content: ['bonds'], server: { meta: { module: 'meta/m.mjs', registers: ['bond:scan_bond'] } } }),
  { 'meta/m.mjs': META_CLIMB, 'bonds.json': JSON.stringify({ scan_bond: {} }, null, 2) + '\n' });
// 合法但**本端口不执行**：`server.battle` 的源码干净（扫描放行），装载成功，只是模块不跑 —— 必须点名。
writePack('ok-battle', meta('ok-battle', { combat: true, server: { battle: { module: 'battle/b.mjs' } } }),
  { 'battle/b.mjs': 'export function install(battle) { return battle; }\n' });
// 合法：`server.meta` 的 `./helper.js` 与同深度 `../`。
writePack('ok-meta', meta('ok-meta', { combat: true, content: ['bonds'], server: { meta: { module: 'meta/m.mjs', registers: ['bond:ok_bond'] } } }),
  { 'meta/m.mjs': META_REL_OK, 'meta/helper.js': META_HELPER, 'bonds.json': JSON.stringify({ ok_bond: {} }, null, 2) + '\n' });

// ---- 原版期望值（直接 import 四个判定函数）-----------------------------------------------------
const { serverModuleSourceIssues } = await import(pathToFileURL(path.join(appDir, 'server', 'modModules.js')).href);
const { battleSourceIssues } = await import(pathToFileURL(path.join(appDir, 'server', 'battlePack.js')).href);
const { roomSourceIssues } = await import(pathToFileURL(path.join(appDir, 'server', 'roomPack.js')).href);
const { metaSourceIssues } = await import(pathToFileURL(path.join(appDir, 'server', 'match', 'metaPack.js')).href);

const expectModules = (src, packId, moduleId) => serverModuleSourceIssues(src, packId, moduleId)[0] || null;
const expectBattle = (src, packId) => battleSourceIssues(src, packId)[0] || null;
const expectRoom = (src, packId) => roomSourceIssues(src, packId)[0] || null;
const expectMeta = (src, packId, modulePath) => metaSourceIssues(src, packId, modulePath)[0] || null;

const expectations = {
  'bad-modules': expectModules(MODULES_PROCESS, 'bad-modules', 'env'),
  'bad-battle-src': expectBattle(BATTLE_RANDOM, 'bad-battle-src'),
  'bad-battle-import': expectBattle(BATTLE_REL_IMPORT, 'bad-battle-import'),
  'bad-room-src': expectRoom(ROOM_FETCH, 'bad-room-src'),
  'bad-meta-src': expectMeta(META_CLOCK, 'bad-meta-src', 'meta/m.mjs'),
  'bad-meta-import': expectMeta(META_CLIMB, 'bad-meta-import', 'meta/m.mjs'),
};
// 合法那几份在原版判定里必须是「没有问题」——否则下面「它被装载了」那条断言就没有意义。
const cleanChecks = {
  'ok-modules': expectModules(MODULES_CLOCK, 'ok-modules', 'clock') === null,
  'ok-meta': expectMeta(META_REL_OK, 'ok-meta', 'meta/m.mjs') === null,
};

// ---- 起服务器 -----------------------------------------------------------------------------------
const child = spawn('dotnet', [dll, '--app', tempApp, '--host', '127.0.0.1', '--port', String(port),
  '--state', path.join('artifacts', 'source-scan-state')], { stdio: ['ignore', 'pipe', 'pipe'] });
let out = '';
let err = '';
child.stdout.on('data', (d) => { out += String(d); });
child.stderr.on('data', (d) => { err += String(d); });
const exited = new Promise((res) => child.on('exit', (code) => res(code)));

try {
  let up = false;
  for (let i = 0; i < 160 && !up; i++) {
    await sleep(400);
    try { up = (await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
  }
  check('服务器起来', up, err.slice(-800));

  if (up) {
    for (const [id, clean] of Object.entries(cleanChecks))
      check(`原版判定：${id} 的源码是干净的`, clean === true, clean);

    const catalog = await (await fetch(`http://127.0.0.1:${port}/mods/catalog.json`, { cache: 'no-store' })).json();
    const loadedIds = new Set((catalog.packs || []).map((p) => p.id));

    const logs = out + err;
    for (const [id, expected] of Object.entries(expectations)) {
      check(`原版给出 ${id} 的判决（${expected ? expected.code : '（无）'}）`, !!expected, expected);
      if (!expected) continue;
      const line = `[workshop] ${id}: ${expected.code}: ${expected.reason}`;
      check(`${id} 被装载器按原版同一条 code + 同一段 reason 拒绝`, logs.includes(line),
        logs.split(/\r?\n/).filter((l) => l.includes(id)).slice(0, 3));
      check(`${id} 整包不在装载集合里（/mods/catalog.json）`, !loadedIds.has(id), [...loadedIds]);
    }

    check('ok-modules（`server.modules` 里的 Date.now）照常装载', loadedIds.has('ok-modules'), [...loadedIds]);
    check('ok-meta（`./` 与同深度的相对 import）照常装载', loadedIds.has('ok-meta'), [...loadedIds]);
    check('ok-battle（源码干净的 server.battle）照常装载', loadedIds.has('ok-battle'), [...loadedIds]);
    // 装载了但**不执行**：必须点名，不能静默（否则作者会以为模块生效了）。
    check('server.battle 被点名「本端口不执行包代码」',
      logs.includes('[port] ok-battle: server.battle declared but this port does not execute pack code — the module is not applied (the engine\'s own lanes stay served)'),
      logs.split(/\r?\n/).filter((l) => l.includes('ok-battle')));
    check('server.meta 也被点名',
      logs.includes('[port] ok-meta: server.meta declared but this port does not execute pack code — the module is not applied (the engine\'s own lanes stay served)'),
      logs.split(/\r?\n/).filter((l) => l.includes('ok-meta')));
    check('`server.modules` 同样被点名',
      logs.includes('[port] ok-modules: server.modules declared but this port does not execute pack code — the module is not applied (the engine\'s own lanes stay served)'),
      logs.split(/\r?\n/).filter((l) => l.includes('ok-modules')));

    const ws = new WebSocket(`ws://127.0.0.1:${port}/ws`);
    await new Promise((res, rej) => {
      const t = setTimeout(() => rej(new Error('连接超时')), 60000);
      ws.onopen = () => { clearTimeout(t); res(); };
      ws.onerror = () => rej(new Error('连接失败'));
    });
    const frames = [];
    ws.onmessage = (ev) => frames.push(JSON.parse(String(ev.data)));
    ws.send(JSON.stringify({ t: 'hello', name: 'SourceScan', rid: 1 }));
    for (let i = 0; i < 300 && !frames.find((f) => f.t === 'welcome'); i++) await sleep(20);
    const welcome = frames.find((f) => f.t === 'welcome');
    const modIds = new Set(((welcome && welcome.mods && welcome.mods.packs) || []).map((p) => p.id));
    check('welcome.mods 里只有三个合法的包（被拒的六个都不在）',
      [...modIds].sort().join(',') === 'ok-battle,ok-meta,ok-modules', [...modIds]);
    ws.close();
  }
} finally {
  try { child.kill(); } catch { /* 已退出 */ }
  await exited;
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
