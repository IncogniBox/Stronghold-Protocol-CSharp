// tools/smoke-boot.mjs — 进程级启动面（`server/http/boot.js`）：启动横幅、LAN URL、端口被占用提示、
// 以及 `/healthz` 的 `version` / `app` 两个字段。
//
//   node tools/smoke-boot.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3201]
//
// 期望值来自原版 `server/http/boot.js`（`lanUrls` / `displayHost`）与 `shared/constants.js`（UPSTREAM_VERSION /
// PROTOCOL_VERSION）。断言：
//   ① 默认监听（127.0.0.1）⇒ 标题 / Local / Studio（带钥匙）/ Internet 四行，LAN 一行也没有；
//   ② `/healthz.version === 2`（PROTOCOL_VERSION，数字）、`.app === UPSTREAM_VERSION`（字符串）；
//   ③ 通配监听（0.0.0.0）⇒ Local 读 localhost，LAN 行与 JS `lanUrls(port)` 同集合且 IPv4 在前；
//   ④ 端口已被占用 ⇒ 退出码 1 + `端口已被占用 / port in use: <port>. Try PORT=3001 npm start`，且不打印横幅。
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
const port = Number(argOf('--port') || 3201);
const wildcardPort = port + 1;

const { lanUrls } = await import(pathToFileURL(path.join(appDir, 'server', 'http', 'boot.js')).href);
const { UPSTREAM_VERSION, PROTOCOL_VERSION } = await import(pathToFileURL(path.join(appDir, 'shared', 'constants.js')).href);

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

function start(portNumber, host) {
  const argv = [dll, '--app', appDir, '--port', String(portNumber)];
  if (host) argv.push('--host', host);
  const child = spawn('dotnet', argv, { stdio: ['ignore', 'pipe', 'pipe'] });
  child.data = { out: '', err: '' };
  child.stdout.on('data', (d) => { child.data.out += String(d); });
  child.stderr.on('data', (d) => { child.data.err += String(d); });
  child.exited = new Promise((res) => child.on('exit', (code) => res(code)));
  return child;
}
async function up(child, portNumber) {
  for (let i = 0; i < 120; i++) {
    await sleep(500);
    try { if ((await fetch(`http://127.0.0.1:${portNumber}/healthz`, { cache: 'no-store' })).ok) return true; } catch { /* 还没起来 */ }
  }
  return false;
}
const stop = async (child) => { try { child.kill(); } catch { /* 已退出 */ } await child.exited; };
/** 横幅是在监听之后打的：healthz 可能先答，等最后一行（Internet）出现再读。 */
const waitBanner = async (child) => {
  for (let i = 0; i < 60 && !child.data.out.includes('  Internet:'); i++) await sleep(100);
};

const children = [];
try {
  // ---- ① + ② 默认监听 ----------------------------------------------------------------
  const a = start(port, null);
  children.push(a);
  const aUp = await up(a, port);
  check('默认监听（127.0.0.1）服务器起来', aUp === true, a.data);
  await waitBanner(a);
  const lines = a.data.out.split(/\r?\n/);
  const has = (prefix) => lines.some((l) => l.trimEnd() === prefix);
  check('标题行 = 原版 UPSTREAM_VERSION', has('  卫戍协议：盟约 · Stronghold Protocol: Alliance v' + UPSTREAM_VERSION),
    lines.filter((l) => l.includes('卫戍协议')));
  check('Local 行 = http://127.0.0.1:<port>', has(`  Local:   http://127.0.0.1:${port}`),
    lines.filter((l) => l.includes('Local:')));
  check('Internet 行 = cloudflared tunnel --url http://localhost:<port>',
    has(`  Internet: cloudflared tunnel --url http://localhost:${port}`), lines.filter((l) => l.includes('Internet:')));
  check('没有 LAN 行（非通配监听）', !lines.some((l) => l.startsWith('  LAN:')), lines.filter((l) => l.startsWith('  LAN:')));
  const titleAt = lines.findIndex((l) => l.includes('Stronghold Protocol: Alliance'));
  const localAt = lines.findIndex((l) => l.startsWith('  Local:'));
  const inetAt = lines.findIndex((l) => l.startsWith('  Internet:'));
  check('横幅顺序：标题 → Local → Studio → Internet，且前面是空行',
    titleAt > 0 && lines[titleAt - 1] === '' && localAt === titleAt + 1 && inetAt === localAt + 2,
    { titleAt, localAt, inetAt });
  // 工坊那一行带钥匙（`server/studio/key.js`）：URL 与 Local 同源，`#key=` 后面是 plugins/.studio-key 的内容。
  const studioLine = lines.find((l) => l.startsWith('  Studio:  ')) || '';
  const studioUrl = (studioLine.match(/^  Studio:  (\S+)/) || [])[1] || '';
  const keyFile = path.join(appDir, 'plugins', '.studio-key');
  const key = fs.existsSync(keyFile) ? fs.readFileSync(keyFile, 'utf8').trim() : '';
  check('Studio 行 = Local 地址 + /studio/#key=<钥匙>',
    studioUrl === `http://127.0.0.1:${port}/studio/#key=${key}` && /^[A-Za-z0-9_-]{22,64}$/.test(key),
    { studioUrl, key });
  check('Studio 行的尾巴逐字是原版那句',
    studioLine.endsWith('(插件工作台 · plugin studio — this machine and the LAN; the link carries its key)'),
    studioLine.slice(-100));
  const health = await (await fetch(`http://127.0.0.1:${port}/healthz`, { cache: 'no-store' })).json();
  check('/healthz.version = PROTOCOL_VERSION（数字）', health.version === PROTOCOL_VERSION && typeof health.version === 'number', health.version);
  check('/healthz.app = UPSTREAM_VERSION', health.app === UPSTREAM_VERSION, health.app);
  check('/healthz.ok / build / content 仍在',
    health.ok === true && typeof health.build === 'string' && health.build.length > 0 && !!health.content
      && typeof health.content.vanilla === 'string' && health.content.vanilla.length === 64,
    { ok: health.ok, build: health.build, content: health.content });
  await stop(a);

  // ---- ③ 通配监听 ---------------------------------------------------------------------
  const b = start(wildcardPort, '0.0.0.0');
  children.push(b);
  const bUp = await up(b, wildcardPort);
  await waitBanner(b);
  const bLines = b.data.out.split(/\r?\n/);
  const bHas = (prefix) => bLines.some((l) => l.trimEnd() === prefix);
  check('通配监听服务器起来', bUp === true, b.data.err.slice(-300));
  check('通配监听 Local 读 localhost', bHas(`  Local:   http://localhost:${wildcardPort}`), bLines.filter((l) => l.includes('Local:')));
  const lan = bLines.filter((l) => l.startsWith('  LAN:')).map((l) => l.slice('  LAN:     '.length).trim());
  const expectedLan = lanUrls(wildcardPort);
  check('LAN 行 = JS lanUrls(port)（同集合、同数量）',
    lan.length === expectedLan.length && JSON.stringify([...lan].sort()) === JSON.stringify([...expectedLan].sort()),
    { cs: lan, js: expectedLan });
  const firstV6 = lan.findIndex((u) => u.includes('['));
  check('LAN 行 IPv4 全部在 IPv6 之前',
    firstV6 < 0 || lan.slice(firstV6).every((u) => u.includes('[')), lan);
  await stop(b);

  // ---- ④ 端口被占用 ---------------------------------------------------------------
  const holder = start(port, null);
  children.push(holder);
  const holderUp = await up(holder, port);
  const clash = start(port, null);
  children.push(clash);
  const code = await Promise.race([clash.exited, sleep(30000).then(() => 'timeout')]);
  check('端口被占用 ⇒ 退出码 1', holderUp === true && code === 1, { holderUp, code });
  check('端口被占用 ⇒ 同一句提示（stderr）',
    clash.data.err.includes(`端口已被占用 / port in use: ${port}. Try PORT=3001 npm start`),
    clash.data.err.split(/\r?\n/).filter(Boolean).slice(-3));
  check('端口被占用 ⇒ 不打印横幅', !clash.data.out.includes('  Local:'), clash.data.out.slice(-200));
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
