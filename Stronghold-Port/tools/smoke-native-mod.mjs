// tools/smoke-native-mod.mjs — C# 原生 mod（工坊脚本插件在 C# 服务端的承载）冒烟。
//
//   node tools/smoke-native-mod.mjs [--dll artifacts/Stronghold.Server/bin/Debug/net9.0/Stronghold.Server.dll]
//                                   [--app <Forge 发行包>]
//
// 原生 mod 包住在 `<app>/mods/<pluginId>/`（插件目录的文件类型白名单与 JS 一致，`.dll` 不进 `plugins/`）。
//
// 覆盖：
//   ① 样例 mod 能编译（tools/native-mod-demo）；
//   ② 锁覆盖 dll 时 `--native-mod-selftest` 加载成功并登记 kit；
//   ③ dll 被改了一个字节 → 锁校验失败（MOD_LOCK），不加载。
import { execFileSync, spawn, spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const root = path.resolve(import.meta.dirname, '..');
const dll = path.resolve(argOf('--dll')
  || path.join(root, 'artifacts', 'Stronghold.Server', 'bin', 'Debug', 'net9.0', 'Stronghold.Server.dll'));
const appDir = path.resolve(argOf('--app') || path.join('..', 'Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64', 'app'));
const serverDir = path.dirname(dll);

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sha256 = (buf) => createHash('sha256').update(buf).digest('hex');

// ① 编译样例 mod
const demo = path.join(root, 'tools', 'native-mod-demo');
execFileSync('dotnet', ['build', path.join(demo, 'NativeModDemo.csproj'), '-c', 'Debug'], { stdio: 'ignore' });
const demoDll = path.join(root, 'artifacts', 'native-mod-demo', 'bin', 'NativeModDemo.dll');
check('样例 mod 编译产物存在', fs.existsSync(demoDll), { demoDll });

// `<app>/mods/<id>/`：mod.json + dll + mod.lock.json
function makeMod(app, id, { tamper = false, permissions = ['sim.code', 'data.add', 'meta.code'],
  dllPath = demoDll, overrides = null } = {}) {
  const dir = path.join(app, 'mods', id);
  fs.rmSync(dir, { recursive: true, force: true });
  fs.mkdirSync(dir, { recursive: true });
  const entry = path.basename(dllPath);
  const dllBytes = fs.readFileSync(dllPath);
  const written = Buffer.from(dllBytes);
  if (tamper) written[written.length - 1] ^= 0xff;
  fs.writeFileSync(path.join(dir, entry), written);
  const manifest = { entry, permissions, for: id };
  if (overrides) manifest.overrides = overrides;
  fs.writeFileSync(path.join(dir, 'mod.json'), JSON.stringify(manifest, null, 2));
  fs.writeFileSync(path.join(dir, 'mod.lock.json'), JSON.stringify({
    lock: 1, id,
    files: { [entry]: { bytes: dllBytes.length, sha256: sha256(dllBytes) } },
  }, null, 2));
  return dir;
}

function selftest(dir) {
  const r = spawnSync('dotnet', [dll, '--app', appDir, '--native-mod-selftest', dir],
    { cwd: serverDir, encoding: 'utf8' });
  const lines = String(r.stdout || '').split(/\r?\n/).map((s) => s.trim()).filter((s) => s.startsWith('{'));
  const last = lines.length > 0 ? JSON.parse(lines[lines.length - 1]) : null;
  return { code: r.status, out: last, raw: String(r.stdout || '') + String(r.stderr || '') };
}

const base = path.join(root, 'artifacts', 'native-mod-fixture');
const goodDir = makeMod(base, 'native-demo');
const good = selftest(goodDir);
check('锁覆盖 dll：加载成功并登记 kit', good.code === 0 && good.out && good.out.ok === true
  && Array.isArray(good.out.kits) && good.out.kits.includes('chess_x_script_demo_guard_a'), { code: good.code, out: good.out, raw: good.raw.slice(-400) });
check('`sp.meta.register`：备战期处理器登记（global:demo）', good.out && Array.isArray(good.out.metas)
  && good.out.metas.includes('global:demo'), { out: good.out });
check('`sp.log`：装配期日志带插件前缀', /\[plugin:native-demo\] demo mod registered/.test(good.raw),
  { raw: good.raw.slice(-400) });
check('`content.register` 的 registerMeta：global:demo:content', good.out && Array.isArray(good.out.metas)
  && good.out.metas.includes('global:demo:content'), { out: good.out });

// 没有 `meta.code` 权限：`RegisterMeta` 在装配期拒绝（PLUGIN_PERMISSION_MISSING），整个 mod 不加载。
const noMetaDir = makeMod(base, 'native-demo-no-meta', { permissions: ['sim.code', 'data.add'] });
const noMeta = selftest(noMetaDir);
check('未声明 meta.code：注册被权限门拒绝', noMeta.code !== 0 && noMeta.out && noMeta.out.ok === false
  && /PLUGIN_PERMISSION_MISSING/.test(String(noMeta.out.error)), { code: noMeta.code, out: noMeta.out });

const badDir = makeMod(base, 'native-demo-tampered', { tamper: true });
// 篡改版按同一个 id 取名会让 SelfTest 的 app 根推导不同；这里用同层目录即可（app 根相同）。
const bad = selftest(badDir);
check('dll 被改了一个字节：锁校验拒绝', bad.code !== 0 && bad.out && bad.out.ok === false
  && /MOD_LOCK/.test(String(bad.out.error)), { code: bad.code, out: bad.out });

// 覆盖闸门：登记官方 kit（`chess_char_1_02_a`）必须由 `mod.json` 的 `overrides` 点名（原版 PLUGIN_SCRIPT_OVERRIDE）。
const overrideProj = path.join(root, 'tools', 'native-mod-override', 'NativeModOverride.csproj');
execFileSync('dotnet', ['build', overrideProj, '-c', 'Debug'], { stdio: 'ignore' });
const overrideDll = path.join(root, 'artifacts', 'native-mod-override', 'bin', 'NativeModOverride.dll');
check('覆盖样例编译产物存在', fs.existsSync(overrideDll), { overrideDll });
const noOv = selftest(makeMod(base, 'native-override-bad', { dllPath: overrideDll }));
check('官方 kit 未点名 overrides：PLUGIN_SCRIPT_OVERRIDE', noOv.code !== 0 && noOv.out
  && /PLUGIN_SCRIPT_OVERRIDE/.test(String(noOv.out.error)), { code: noOv.code, out: noOv.out });
const withOv = selftest(makeMod(base, 'native-override-ok', {
  dllPath: overrideDll, overrides: ['chess_char_1_02_a'],
}));
check('点名 overrides 后允许替换官方 kit', withOv.code === 0 && withOv.out && withOv.out.ok === true
  && Array.isArray(withOv.out.kits) && withOv.out.kits.includes('chess_char_1_02_a'), { code: withOv.code, out: withOv.out });

// ④ 端到端：作者试玩（`/studio/api/trial`）里，原生 mod 的 kit 真的改写了战斗。
//   样例 mod 在部署时给本单位 `hpFlat +777`；模板守御的 normal 形态 maxHp = 2000 ⇒ 战场快照应为 2777。
const app = path.join(root, 'artifacts', 'native-mod-app');
fs.rmSync(app, { recursive: true, force: true });
fs.mkdirSync(app, { recursive: true });
for (const n of ['public', 'server', 'shared', 'tools']) {
  const t = path.join(appDir, n);
  if (fs.existsSync(t)) fs.symlinkSync(t, path.join(app, n), 'junction');
}
fs.cpSync(path.join(appDir, 'data'), path.join(app, 'data'), { recursive: true });
try { // 发行包 factions 点名了缺失的敌人：补同形状占位敌人（与 smoke-studio-trial 同一做法）。
  const enemiesFile = path.join(app, 'data', 'enemies.json');
  const enemies = JSON.parse(fs.readFileSync(enemiesFile, 'utf8'));
  const factions = JSON.parse(fs.readFileSync(path.join(app, 'data', 'factions.json'), 'utf8'));
  const stub = enemies.enemy_1000_gopro_2;
  for (const e of Object.values(factions.entries || {})) {
    for (const ref of [e.key, ...(e.N || []).map((x) => x.key), ...(e.E || []).map((x) => x.key)]) {
      if (!enemies[ref] && stub) enemies[ref] = { ...stub, key: ref, name: 'stub enemy' };
    }
  }
  fs.writeFileSync(enemiesFile, JSON.stringify(enemies));
} catch { /* 不是这个形状就不补 */ }
fs.mkdirSync(path.join(app, 'plugins'), { recursive: true });
fs.cpSync(path.join(appDir, 'plugins', '_template', 'script'), path.join(app, 'plugins', 'script-demo'), { recursive: true });
// 声明一个房间 / 试玩可覆盖的设置（`demoHp`）：原生 mod 的 `sp.settings` 要看到它。
const pjPath = path.join(app, 'plugins', 'script-demo', 'plugin.json');
const pj = JSON.parse(fs.readFileSync(pjPath, 'utf8'));
pj.settings = { demoHp: { type: 'integer', min: 0, max: 1000, default: 0 } };
fs.writeFileSync(pjPath, JSON.stringify(pj, null, 2));
fs.mkdirSync(path.join(app, 'mods', 'script-demo'), { recursive: true });
fs.copyFileSync(demoDll, path.join(app, 'mods', 'script-demo', 'NativeModDemo.dll'));
fs.writeFileSync(path.join(app, 'mods', 'script-demo', 'mod.json'),
  JSON.stringify({ entry: 'NativeModDemo.dll', permissions: ['sim.code', 'meta.code'] }, null, 2));
fs.writeFileSync(path.join(app, 'mods', 'script-demo', 'mod.lock.json'), JSON.stringify({ lock: 1, id: 'script-demo',
  files: { 'NativeModDemo.dll': { bytes: fs.statSync(demoDll).size, sha256: sha256(fs.readFileSync(demoDll)) } } }, null, 2));
const plug = path.join(app, 'plugins', 'script-demo');
const locked = {};
(function walk(dir, rel = '') {
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    const abs = path.join(dir, e.name);
    const r = rel ? rel + '/' + e.name : e.name;
    if (e.isDirectory()) walk(abs, r);
    else if (r !== 'plugin.lock.json') {
      const b = fs.readFileSync(abs);
      locked[r] = { bytes: b.length, sha256: sha256(b) };
    }
  }
})(plug);
const manifest = JSON.parse(fs.readFileSync(path.join(plug, 'plugin.json'), 'utf8'));
const lockPath = path.join(plug, 'plugin.lock.json');
fs.writeFileSync(lockPath, JSON.stringify({ lock: 1, id: manifest.id, version: manifest.version, files: locked }, null, 2));
fs.writeFileSync(path.join(app, 'plugins', 'config.json'),
  JSON.stringify({ trusted: { 'script-demo': sha256(fs.readFileSync(lockPath)) } }, null, 2));

const port = 3431;
const logFile = path.join(root, 'artifacts', 'native-mod-app.log');
const logFd = fs.openSync(logFile, 'w');
const child = spawn('dotnet', [dll, '--app', app, '--host', '127.0.0.1', '--port', String(port)],
  { env: { ...process.env, SP_PLUGIN_SCRIPTS: 'trusted', SP_STATE_DIR: path.join(app, 'state') },
    stdio: ['ignore', logFd, logFd] });
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
let up = false;
for (let i = 0; i < 100 && !up; i++) {
  await sleep(300);
  try { up = (await fetch(`http://127.0.0.1:${port}/healthz`)).ok; } catch { up = false; }
}
let trialOk = false, pluginHp = null, vanillaHp = null, detail = null;
let settingOk = false, settingHp = null, settingDetail = null;
try {
  const key = fs.readFileSync(path.join(app, 'plugins', '.studio-key'), 'utf8').trim();
  const res = await fetch(`http://127.0.0.1:${port}/studio/api/trial`, {
    method: 'POST', headers: { 'X-SP-Studio': key, 'Content-Type': 'application/json' },
    body: JSON.stringify({ id: 'script-demo', scenario: 'dummy', seconds: 5, operator: 'char_x_script_demo_guard' }),
  });
  const body = JSON.parse(await res.text());
  const maxHp = (b) => {
    const f = (b?.frames || []).find((x) => (x.snap?.units || []).length > 0);
    return f ? (f.snap.units.find((u) => u[0] === 1) || [])[4] : null;
  };
  const enemyMaxHp = (b) => {
    const f = (b?.frames || []).find((x) => (x.snap?.units || []).some((u) => u[0] === 2));
    const row = f ? f.snap.units.find((u) => u[0] === 2) : null;
    return row ? row[4] : null;
  };
  pluginHp = maxHp(body.plugin);
  vanillaHp = maxHp(body.vanilla);
  const enemyHp = enemyMaxHp(body.plugin);
  trialOk = res.status === 200 && body.ok === true && pluginHp === 3110 && enemyHp === 1000444;
  detail = { status: res.status, ok: body.ok, pluginHp, vanillaHp, enemyHp, comparison: body.comparison };
  // 请求级的 `settings`：原生 mod 的 `sp.settings.demoHp = 100` ⇒ 部署天赋 +877（maxHp 3110 + 100）。
  const res2 = await fetch(`http://127.0.0.1:${port}/studio/api/trial`, {
    method: 'POST', headers: { 'X-SP-Studio': key, 'Content-Type': 'application/json' },
    body: JSON.stringify({ id: 'script-demo', scenario: 'dummy', seconds: 5,
      operator: 'char_x_script_demo_guard', settings: { demoHp: 100 } }),
  });
  const body2 = JSON.parse(await res2.text());
  settingHp = maxHp(body2.plugin);
  settingOk = res2.status === 200 && body2.ok === true && settingHp === 3210;
  settingDetail = { status: res2.status, ok: body2.ok, settingHp, errors: body2.plugin?.errors };
} catch (e) { detail = String(e); }
check('试玩请求的 settings 进入原生 mod：demoHp=100 ⇒ maxHp 3210', settingOk, settingDetail);
check('试玩战斗里原生 kit + content + enemy 生效（maxHp 3110 / 敌人 1000444）', trialOk, detail);

// ⑤ 房间级：原生 `sp.meta.register` 真的进了这一局的注册表 —— 同一台服务器上 A/B 两间单人房，
//    vanilla 房与选了 script-demo 的房，第 1 回合 PREP 的资金差恰好是 `global:demo` 在 onRoundStart 给的 1。
let rid = 0;
class WsClient {
  constructor() { this.frames = []; this.waiters = []; }
  static async connect(name) {
    const c = new WsClient();
    c.ws = new WebSocket(`ws://127.0.0.1:${port}/ws`);
    await new Promise((res, rej) => {
      const t = setTimeout(() => rej(new Error('连接超时')), 30000);
      c.ws.onopen = () => { clearTimeout(t); res(); };
      c.ws.onerror = () => rej(new Error('连接失败'));
    });
    c.ws.onmessage = (ev) => {
      const m = JSON.parse(String(ev.data));
      c.frames.push(m);
      for (const w of c.waiters.slice()) if (w.match(m)) { c.waiters.splice(c.waiters.indexOf(w), 1); w.res(m); }
    };
    c.ws.send(JSON.stringify({ t: 'hello', name }));
    await c.waitFor('welcome', () => true, 30000);
    return c;
  }
  waitFor(t, match = () => true, ms = 15000) {
    const hit = this.frames.find((m) => m.t === t && match(m));
    if (hit) return Promise.resolve(hit);
    return new Promise((res, rej) => {
      const w = { match: (m) => m.t === t && match(m), res };
      this.waiters.push(w);
      setTimeout(() => {
        const i = this.waiters.indexOf(w);
        if (i >= 0) { this.waiters.splice(i, 1); rej(new Error(`waitFor ${t} 超时`)); }
      }, ms);
    });
  }
  async request(msg) {
    const id = ++rid;
    this.frames.length = 0;
    this.ws.send(JSON.stringify({ ...msg, rid: id }));
    const deadline = Date.now() + 20000;
    while (Date.now() < deadline) {
      const m = this.frames.find((x) => (x.t === 'ok' || x.t === 'error') && x.rid === id);
      if (m) return m;
      await sleep(10);
    }
    throw new Error(`request ${msg.t} 超时`);
  }
  close() { try { this.ws.close(); } catch { /* 已关 */ } }
}
const pubValue = (m, key) => (m && m[key] !== undefined ? m[key] : m && m.delta ? m.delta[key] : undefined);
const fundsOf = (m) => {
  if (!m) return null;
  if (typeof m.funds === 'number') return m.funds;
  if (m.delta && typeof m.delta.funds === 'number') return m.delta.funds;
  return null;
};
async function fundsAtFirstPrep(c) {
  const info = await c.waitFor('m.public', (m) => pubValue(m, 'phase') === 'INFO_CHECK', 30000);
  await c.request({ t: 'g.infoReady', setupRevision: pubValue(info, 'setupRevision') ?? 0 });
  const next = await c.waitFor('m.public',
    (m) => ['PREP', 'BAND_DRAFT', 'RECON'].includes(pubValue(m, 'phase')), 30000);
  if (pubValue(next, 'phase') === 'BAND_DRAFT') {
    const bands = JSON.parse(fs.readFileSync(path.join(app, 'data', 'bands.json'), 'utf8'));
    for (const id of Object.keys(bands).sort().slice(0, 24))
      if ((await c.request({ t: 'g.band', bandId: id })).t === 'ok') break;
  }
  await c.waitFor('m.public', (m) => pubValue(m, 'phase') === 'PREP'
    && (pubValue(m, 'round') === undefined || pubValue(m, 'round') === 1), 30000);
  await sleep(600);
  let funds = null;
  for (const f of c.frames) if (f.t === 'm.private') { const v = fundsOf(f); if (v != null) funds = v; }
  if (funds == null) funds = fundsOf(await c.waitFor('m.private', (m) => fundsOf(m) != null, 10000));
  return funds;
}
let roomOk = false, roomDetail = null, fVanilla = null, fNative = null;
try {
  const vanilla = await WsClient.connect('NativePlain');
  await vanilla.request({ t: 'room.create', mode: 'solo', difficulty: 'NORMAL' });
  await vanilla.waitFor('room.state', (s) => s.code, 20000);
  await vanilla.request({ t: 'room.start' });
  fVanilla = await fundsAtFirstPrep(vanilla);
  vanilla.close();

  const host = await WsClient.connect('NativeRoom');
  await host.request({ t: 'room.create', mode: 'solo', difficulty: 'NORMAL' });
  await host.waitFor('room.state', (s) => s.code, 20000);
  const setRes = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'script-demo' }] });
  const st = await host.waitFor('room.state', (s) => s.content && s.content.cs, 30000);
  const ready = await host.request({ t: 'room.contentReady', cs: st.content.cs });
  const started = await host.request({ t: 'room.start' });
  fNative = await fundsAtFirstPrep(host);
  host.close();

  // 房间隔离：原生 meta 只属于选了该插件的房间；之后开的 vanilla 房不受影响。
  const after = await WsClient.connect('NativePlainAfter');
  await after.request({ t: 'room.create', mode: 'solo', difficulty: 'NORMAL' });
  await after.waitFor('room.state', (s) => s.code, 20000);
  await after.request({ t: 'room.start' });
  const fAfter = await fundsAtFirstPrep(after);
  after.close();
  roomOk = setRes.t === 'ok' && ready.t === 'ok' && started.t === 'ok'
    && typeof fVanilla === 'number' && typeof fNative === 'number' && fNative - fVanilla === 1
    && fAfter === fVanilla;
  roomDetail = { setRes, ready, started, vanilla: fVanilla, native: fNative, after: fAfter };
} catch (e) { roomDetail = String(e); }
check('房间里原生 meta 生效且不串房：roundStart 多给 1 资金', roomOk, roomDetail);

// 房间级 settings：`room.setPlugins … settings` 进原生 mod 的 `sp.settings`（demoHp=5 ⇒ roundStart 多给 6）。
let settingsRoomOk = false, settingsRoomDetail = null, fSettings = null;
try {
  const h = await WsClient.connect('NativeRoomSettings');
  await h.request({ t: 'room.create', mode: 'solo', difficulty: 'NORMAL' });
  await h.waitFor('room.state', (s) => s.code, 20000);
  const setRes2 = await h.request({ t: 'room.setPlugins',
    plugins: [{ id: 'script-demo', settings: { demoHp: 5 } }] });
  const st2 = await h.waitFor('room.state', (s) => s.content && s.content.cs, 30000);
  const ready2 = await h.request({ t: 'room.contentReady', cs: st2.content.cs });
  const started2 = await h.request({ t: 'room.start' });
  fSettings = await fundsAtFirstPrep(h);
  h.close();
  settingsRoomOk = setRes2.t === 'ok' && ready2.t === 'ok' && started2.t === 'ok'
    && typeof fVanilla === 'number' && typeof fSettings === 'number' && fSettings - fVanilla === 6;
  settingsRoomDetail = { setRes2, ready2, started2, vanilla: fVanilla, settings: fSettings };
} catch (e) { settingsRoomDetail = String(e); }
check('房间级 settings 进入原生 mod：demoHp=5 ⇒ roundStart 多给 6 资金', settingsRoomOk, settingsRoomDetail);

// ⑥ 热重载：服务不重启，`<app>/mods/<id>/` 的字节一变，下一次房间解析就重新加载；
//    把 dll 换成坏字节（锁同步改成覆盖它）后，脚本插件必须变成「native mod failed」而不是继续用旧 kit。
let reloadOk = false, reloadDetail = null;
try {
  const modDir = path.join(app, 'mods', 'script-demo');
  const badBytes = Buffer.alloc(1024, 7);
  fs.writeFileSync(path.join(modDir, 'NativeModDemo.dll'), badBytes);
  fs.writeFileSync(path.join(modDir, 'mod.lock.json'), JSON.stringify({
    lock: 1, id: 'script-demo',
    files: { 'NativeModDemo.dll': { bytes: badBytes.length, sha256: sha256(badBytes) } },
  }, null, 2));
  await sleep(1500);   // 注册表对同一秒内的重扫有节流（`RefreshLocked` 的 1000 ms）
  const c = await WsClient.connect('NativeReload');
  await c.request({ t: 'room.create', mode: 'solo', difficulty: 'NORMAL' });
  await c.waitFor('room.state', (s) => s.code, 20000);
  const r = await c.request({ t: 'room.setPlugins', plugins: [{ id: 'script-demo' }] });
  c.close();
  reloadOk = r.t === 'error' && r.code === 'PLUGIN_BLOCKED' && /native mod failed/.test(String(r.detail || ''));
  reloadDetail = r;
} catch (e) { reloadDetail = String(e); }
check('热重载：mods/ 变化被重扫，坏 dll 使插件被拒（旧 kit 不残留）', reloadOk, reloadDetail);

try { child.kill('SIGKILL'); } catch { /* 已退出 */ }

const pass = results.filter((r) => r.ok).length;
console.log(`\n${pass}/${results.length} 通过`);
process.exit(pass === results.length ? 0 : 1);
