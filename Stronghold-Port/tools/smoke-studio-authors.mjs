// tools/smoke-studio-authors.mjs — `POST /studio/api/authors` + 工坊房间的自动重新应用
//
//   node tools/smoke-studio-authors.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3381]
//
// 两份同样的临时 app：原版 `startServer`（真实会话表 + 大厅 + 工坊）跑 JS，C# 跑同一个形状。断言：
//   ① 形状：无钥匙 / 错钥匙 / GET ⇒ 与 JS 同状态；`{tokens}` 只认字符串且 ≤64、至多 8 条；`{players:n}` 逐字节相同；
//   ② 只有房主一人的房：插件文件一变就当场重新应用（`refreshPlugins`），房主**不**收到「插件变了」提醒；
//   ③ 有两个真人的房：先收到提醒、集合不变；页面点名房主的会话（authors）后当场重新应用；
//   ④ 点名之后（TTL 内）再变：自动重新应用，不再提醒。每步的 `vs` 与 JS 相同（同一份插件字节 + 同一份素材）。
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import http from 'node:http';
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
const port = Number(argOf('--port') || 3381);

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

function request(target, { method = 'GET', headers = {}, body = null } = {}) {
  return new Promise((resolve, reject) => {
    const req = http.request({ host: '127.0.0.1', port: target.port, method, path: target.path,
      headers: { 'Accept-Encoding': 'identity', ...headers } }, (res) => {
      const chunks = [];
      res.on('data', (d) => chunks.push(d));
      res.on('end', () => resolve({ status: res.statusCode, headers: res.headers, body: Buffer.concat(chunks) }));
    });
    req.setTimeout(30000, () => req.destroy(new Error('timeout')));
    req.on('error', reject);
    if (body != null) req.write(body);
    req.end();
  });
}

// ---- 临时 app：与工坊事件那套同一个形状（public / data / packs 指回发行包） -------------------------
function makeApp(root) {
  fs.rmSync(root, { recursive: true, force: true });
  fs.mkdirSync(root, { recursive: true });
  for (const name of ['public', 'data', 'packs']) {
    const target = path.join(appDir, name);
    if (fs.existsSync(target)) fs.symlinkSync(target, path.join(root, name), 'junction');
  }
  fs.mkdirSync(path.join(root, 'plugins'), { recursive: true });
}
const manifestOf = (version) => JSON.stringify({
  manifest: 2, class: 'cosmetic', name: 'Room Art', englishName: 'Room Art', version,
  app: '>=0.3.0', api: 2, permissions: ['assets.override', 'assets.add'],
  assets: { ui: { 'smoke.room-art': 'art/a.png' } },
});
const writePlugin = (root, version, tag) => {
  const dir = path.join(root, 'plugins', 'room-art');
  fs.mkdirSync(path.join(dir, 'art'), { recursive: true });
  fs.writeFileSync(path.join(dir, 'art', 'a.png'), Buffer.from([0x89, 0x50, 0x4e, 0x47, 13, 10, 26, 10, tag]));
  fs.writeFileSync(path.join(dir, 'plugin.json'), manifestOf(version));
};

let ridSeq = 0;
class Client {
  constructor() { this.frames = []; this.waiters = []; }
  static async connect(portNum, name) {
    const c = new Client();
    c.ws = new WebSocket(`ws://127.0.0.1:${portNum}/ws`);
    await new Promise((res, rej) => {
      const t = setTimeout(() => rej(new Error('连接超时（服务器没起？）')), 120000);
      c.ws.onopen = () => { clearTimeout(t); res(); };
      c.ws.onerror = () => rej(new Error('连接失败'));
    });
    c.ws.onmessage = (ev) => {
      const m = JSON.parse(String(ev.data));
      c.frames.push(m);
      for (const w of c.waiters.slice()) if (w.match(m)) { c.waiters.splice(c.waiters.indexOf(w), 1); w.res(m); }
    };
    c.ws.send(JSON.stringify({ t: 'hello', name }));
    c.welcome = await c.waitFor('welcome', () => true, 180000);
    return c;
  }
  waitFor(t, match = () => true, ms = 5000) {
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
    const rid = ++ridSeq;
    this.frames.length = 0;
    this.ws.send(JSON.stringify({ ...msg, rid }));
    const deadline = Date.now() + 15000;
    while (Date.now() < deadline) {
      const m = this.frames.find((x) => (x.t === 'ok' || x.t === 'error') && x.rid === rid);
      if (m) return m;
      await sleep(10);
    }
    throw new Error(`request ${msg.t} 超时`);
  }
  warnToasts() { return this.frames.filter((m) => m.t === 'm.toast' && m.kind === 'warn'); }
  close() { try { this.ws.close(); } catch { /* 已关 */ } }
}

const children = [];
let jsSrv = null;
try {
  const appJs = path.resolve('artifacts', 'studio-authors-js');
  const appCs = path.resolve('artifacts', 'studio-authors-cs');
  makeApp(appJs);
  makeApp(appCs);
  writePlugin(appJs, '1.0.0', 1);
  writePlugin(appCs, '1.0.0', 1);

  // ---- 原版服务器（真实会话表 / 大厅 / 工坊） ------------------------------------------------------
  process.env.SP_STATE_DIR = path.resolve('artifacts', 'studio-authors-state');
  const quietLog = { info() {}, warn() {}, error() {} };
  const emptyWorkshop = path.resolve('artifacts', 'studio-authors-js', 'workshop');
  fs.mkdirSync(emptyWorkshop, { recursive: true });
  const { startServer } = await import(pathToFileURL(path.join(appDir, 'server', 'index.js')).href);
  jsSrv = await startServer({
    port, host: '127.0.0.1', quiet: true, log: quietLog, assetIndex: false,
    publicDir: path.join(appJs, 'public'), dataDir: path.join(appJs, 'data'),
    packsDir: path.join(appJs, 'packs'), pluginsDir: path.join(appJs, 'plugins'),
    workshopDir: emptyWorkshop,
  });
  const jsPort = jsSrv.port;
  const jsKey = jsSrv.studio?.key || '';

  // ---- C# 服务器 -----------------------------------------------------------------------------------
  const csPort = port + 1;
  const child = spawn('dotnet', [dll, '--app', appCs, '--host', '127.0.0.1', '--port', String(csPort)],
    { stdio: ['ignore', 'pipe', 'pipe'] });
  children.push(child);
  let err = '';
  child.stderr.on('data', (d) => { err += String(d); });
  let up = false;
  for (let i = 0; i < 160 && !up; i++) {
    await sleep(400);
    try { up = (await fetch(`http://127.0.0.1:${csPort}/healthz`, { cache: 'no-store' })).ok; } catch { up = false; }
  }
  const csKeyFile = path.join(appCs, 'plugins', '.studio-key');
  for (let i = 0; i < 40 && !fs.existsSync(csKeyFile); i++) await sleep(100);
  const csKey = fs.existsSync(csKeyFile) ? fs.readFileSync(csKeyFile, 'utf8').trim() : '';
  check('服务器起来（两把钥匙）', up && !!jsKey && !!csKey, { up, jsKey: !!jsKey, csKey: !!csKey, err: err.slice(-400) });

  if (up && jsKey && csKey) {
    // 两边激活工坊（带钥匙的 /info）：开始看 plugins/，装上大厅的 autoApplyPlugins。
    const infoA = await request({ port: jsPort, path: '/studio/api/info' }, { headers: { 'X-SP-Studio': jsKey } });
    const infoB = await request({ port: csPort, path: '/studio/api/info' }, { headers: { 'X-SP-Studio': csKey } });
    check('两边工坊激活（/info.watching = true）',
      JSON.parse(infoA.body.toString('utf8')).watching === true && JSON.parse(infoB.body.toString('utf8')).watching === true,
      { a: infoA.body.toString('utf8').slice(0, 120), b: infoB.body.toString('utf8').slice(0, 120) });

    const hostA = await Client.connect(jsPort, 'AuthorA');
    const hostB = await Client.connect(jsPort, 'AuthorB');
    const guest = await Client.connect(jsPort, 'AuthorGuest');
    const hostAc = await Client.connect(csPort, 'AuthorA');
    const hostBc = await Client.connect(csPort, 'AuthorB');
    const guestC = await Client.connect(csPort, 'AuthorGuest');

    const digestOf = (c) => c.welcome.mods?.digest;
    const roomOf = async (host, c) => {
      const created = await host.request({ t: 'room.create', mode: 'coop', difficulty: 'NORMAL', ...(digestOf(c) ? { mods: digestOf(c) } : {}) });
      if (created.t !== 'ok') console.log('  room.create:', JSON.stringify(created));
      return (await host.waitFor('room.state', (s) => s.code)).code;
    };
    const codeA = await roomOf(hostA, hostA);
    const codeB = await roomOf(hostB, hostB);
    const codeAc = await roomOf(hostAc, hostAc);
    const codeBc = await roomOf(hostBc, hostBc);
    const joined = await guest.request({ t: 'room.join', code: codeB, ...(digestOf(guest) ? { mods: digestOf(guest), consent: true } : {}) });
    const joinedC = await guestC.request({ t: 'room.join', code: codeBc, ...(digestOf(guestC) ? { mods: digestOf(guestC), consent: true } : {}) });
    check('建房：单人的两间 + 两人的两间', joined.t === 'ok' && joinedC.t === 'ok', { joined, joinedC });
    await hostB.waitFor('room.state', (s) => s.seats && s.seats.filter((x) => x && !x.isBot).length === 2, 8000);
    await hostBc.waitFor('room.state', (s) => s.seats && s.seats.filter((x) => x && !x.isBot).length === 2, 8000);

    const setA = await hostA.request({ t: 'room.setPlugins', plugins: [{ id: 'room-art' }] });
    const setB = await hostB.request({ t: 'room.setPlugins', plugins: [{ id: 'room-art' }] });
    const setAc = await hostAc.request({ t: 'room.setPlugins', plugins: [{ id: 'room-art' }] });
    const setBc = await hostBc.request({ t: 'room.setPlugins', plugins: [{ id: 'room-art' }] });
    const vsOf = (s) => s && s.content && s.content.vs;
    const stateA1 = await hostA.waitFor('room.state', (s) => vsOf(s));
    const stateB1 = await hostB.waitFor('room.state', (s) => vsOf(s));
    const stateAc1 = await hostAc.waitFor('room.state', (s) => vsOf(s));
    const stateBc1 = await hostBc.waitFor('room.state', (s) => vsOf(s));
    check('四间房都挂上同一个视觉集（vs 与 JS 相同）',
      setA.t === 'ok' && setB.t === 'ok' && setAc.t === 'ok' && setBc.t === 'ok'
      && vsOf(stateA1) === vsOf(stateAc1) && vsOf(stateB1) === vsOf(stateBc1) && vsOf(stateA1) === vsOf(stateB1),
      { a: vsOf(stateA1), ac: vsOf(stateAc1), b: vsOf(stateB1), bc: vsOf(stateBc1),
        set: [setA, setB, setAc, setBc] });

    // ---- ① authors 的形状：与 JS 同状态 / 同正文 ------------------------------------------------
    const authorsNoKeyA = await request({ port: jsPort, path: '/studio/api/authors' }, {
      method: 'POST', body: JSON.stringify({ tokens: [hostA.welcome.token] }) });
    const authorsNoKeyB = await request({ port: csPort, path: '/studio/api/authors' }, {
      method: 'POST', body: JSON.stringify({ tokens: [hostAc.welcome.token] }) });
    check('无钥匙 POST authors ⇒ 两边同一个 404', authorsNoKeyA.status === 404 && authorsNoKeyB.status === 404,
      { a: authorsNoKeyA.status, b: authorsNoKeyB.status });

    const authorsBadKeyA = await request({ port: jsPort, path: '/studio/api/authors' }, {
      method: 'POST', headers: { 'X-SP-Studio': 'nope' }, body: JSON.stringify({ tokens: [] }) });
    const authorsBadKeyB = await request({ port: csPort, path: '/studio/api/authors' }, {
      method: 'POST', headers: { 'X-SP-Studio': 'nope' }, body: JSON.stringify({ tokens: [] }) });
    const errOf = (r) => { try { return JSON.parse(r.body.toString('utf8')).error; } catch { return null; } };
    check('错钥匙 ⇒ 两边同一个 403 PLUGIN_STUDIO_KEY',
      authorsBadKeyA.status === 403 && authorsBadKeyB.status === 403
      && errOf(authorsBadKeyA) === 'PLUGIN_STUDIO_KEY' && errOf(authorsBadKeyB) === 'PLUGIN_STUDIO_KEY',
      { a: [authorsBadKeyA.status, errOf(authorsBadKeyA)], b: [authorsBadKeyB.status, errOf(authorsBadKeyB)] });

    const authorsGetA = await request({ port: jsPort, path: '/studio/api/authors' }, { headers: { 'X-SP-Studio': jsKey } });
    const authorsGetB = await request({ port: csPort, path: '/studio/api/authors' }, { headers: { 'X-SP-Studio': csKey } });
    check('GET authors ⇒ 两边同一个 404', authorsGetA.status === 404 && authorsGetB.status === 404,
      { a: authorsGetA.status, b: authorsGetB.status });

    const postAuthors = (target, key, body) => request(target, {
      method: 'POST', headers: { 'X-SP-Studio': key }, body: JSON.stringify(body) });
    const longToken = 'x'.repeat(65);
    const shapeA = await postAuthors({ port: jsPort, path: '/studio/api/authors' }, jsKey,
      { tokens: [hostA.welcome.token, 'nope', 7, longToken, '', hostA.welcome.token, null, {}, 'y'.repeat(64)] });
    const shapeB = await postAuthors({ port: csPort, path: '/studio/api/authors' }, csKey,
      { tokens: [hostAc.welcome.token, 'nope', 7, longToken, '', hostAc.welcome.token, null, {}, 'y'.repeat(64)] });
    check('作者点名：只认字符串且 ≤64（重复也计数），正文与 JS 逐字节相同',
      shapeA.status === 200 && shapeB.status === 200
      && shapeA.body.toString('utf8') === shapeB.body.toString('utf8')
      && JSON.parse(shapeA.body.toString('utf8')).players === 2,
      { a: shapeA.body.toString('utf8'), b: shapeB.body.toString('utf8') });

    const nineA = await postAuthors({ port: jsPort, path: '/studio/api/authors' }, jsKey,
      { tokens: [1, 2, 3, 4, 5, 6, 7, 8, hostA.welcome.token] });
    const nineB = await postAuthors({ port: csPort, path: '/studio/api/authors' }, csKey,
      { tokens: [1, 2, 3, 4, 5, 6, 7, 8, hostAc.welcome.token] });
    check('至多 8 条：第 9 条的有效 token 不算，正文与 JS 逐字节相同',
      nineA.body.toString('utf8') === nineB.body.toString('utf8')
      && JSON.parse(nineA.body.toString('utf8')).players === 0,
      { a: nineA.body.toString('utf8'), b: nineB.body.toString('utf8') });

    // ---- ② 只有房主一人的房：变文件即重新应用，不提醒 --------------------------------------------
    const vs1 = vsOf(stateA1);
    hostA.frames.length = 0;
    hostB.frames.length = 0;
    hostAc.frames.length = 0;
    hostBc.frames.length = 0;
    writePlugin(appJs, '1.0.1', 2);
    writePlugin(appCs, '1.0.1', 2);
    const viaA2 = await hostA.waitFor('room.state', (s) => vsOf(s) && vsOf(s) !== vs1, 20000).catch(() => null);
    const viaAc2 = await hostAc.waitFor('room.state', (s) => vsOf(s) && vsOf(s) !== vs1, 20000).catch(() => null);
    check('单人房：插件变了 ⇒ 当场重新应用（vs 换新，与 JS 相同）',
      !!viaA2 && !!viaAc2 && vsOf(viaA2) === vsOf(viaAc2) && vsOf(viaA2) !== vs1,
      { a: vsOf(viaA2), b: vsOf(viaAc2), was: vs1 });
    check('单人房：没有「插件变了」的提醒（两边都是 0 条）',
      hostA.warnToasts().length === 0 && hostAc.warnToasts().length === 0,
      { a: hostA.warnToasts().length, b: hostAc.warnToasts().length });
    check('单人房重新应用后的插件版本 = 1.0.1（与 JS 相同）',
      viaA2?.content?.plugins?.find((p) => p.id === 'room-art')?.version === '1.0.1'
      && viaAc2?.content?.plugins?.find((p) => p.id === 'room-art')?.version === '1.0.1',
      { a: viaA2?.content?.plugins, b: viaAc2?.content?.plugins });

    // ---- ③ 两个真人的房：先提醒，点名作者后当场重新应用 ------------------------------------------
    const viaB2 = await hostB.waitFor('m.toast', (m) => m.kind === 'warn', 20000).catch(() => null);
    const viaBc2 = await hostBc.waitFor('m.toast', (m) => m.kind === 'warn', 20000).catch(() => null);
    const bStateNow = [...hostB.frames].reverse().find((m) => m.t === 'room.state' && vsOf(m));
    const bcStateNow = [...hostBc.frames].reverse().find((m) => m.t === 'room.state' && vsOf(m));
    check('双人房（未点名）：房主收到「插件变了」提醒（两边都有）', !!viaB2 && !!viaBc2,
      { a: !!viaB2, b: !!viaBc2 });
    check('双人房（未点名）：集合不变（仍是 vs1）',
      (!bStateNow || vsOf(bStateNow) === vs1) && (!bcStateNow || vsOf(bcStateNow) === vs1),
      { a: vsOf(bStateNow), b: vsOf(bcStateNow), was: vs1 });

    // 先清帧：`refreshRoomsOf` 在 POST 的应答之前就可能广播 `room.state`。
    hostB.frames.length = 0;
    hostBc.frames.length = 0;
    const namedA = await postAuthors({ port: jsPort, path: '/studio/api/authors' }, jsKey, { tokens: [hostB.welcome.token] });
    const namedB = await postAuthors({ port: csPort, path: '/studio/api/authors' }, csKey, { tokens: [hostBc.welcome.token] });
    check('点名双人房房主 ⇒ {players:1}（两边相同）',
      namedA.body.toString('utf8') === namedB.body.toString('utf8')
      && JSON.parse(namedA.body.toString('utf8')).players === 1,
      { a: namedA.body.toString('utf8'), b: namedB.body.toString('utf8') });
    const bAppliedJs = await hostB.waitFor('room.state', (s) => vsOf(s) && vsOf(s) !== vs1, 15000).catch(() => null);
    const bAppliedCs = await hostBc.waitFor('room.state', (s) => vsOf(s) && vsOf(s) !== vs1, 15000).catch(() => null);
    check('点名之后：双人房当场重新应用（vs 换到 v2，与 JS 相同）',
      !!bAppliedJs && !!bAppliedCs && vsOf(bAppliedJs) === vsOf(bAppliedCs)
      && vsOf(bAppliedJs) === vsOf(viaA2),
      { a: vsOf(bAppliedJs), b: vsOf(bAppliedCs), single: vsOf(viaA2) });

    // ---- ④ 点名之后（TTL 内）再变：自动应用，不再提醒 -------------------------------------------
    const vs2 = vsOf(viaA2);
    hostA.frames.length = 0;
    hostB.frames.length = 0;
    hostAc.frames.length = 0;
    hostBc.frames.length = 0;
    writePlugin(appJs, '1.0.2', 3);
    writePlugin(appCs, '1.0.2', 3);
    const viaA3 = await hostA.waitFor('room.state', (s) => vsOf(s) && vsOf(s) !== vs2, 20000).catch(() => null);
    const viaAc3 = await hostAc.waitFor('room.state', (s) => vsOf(s) && vsOf(s) !== vs2, 20000).catch(() => null);
    const viaB3 = await hostB.waitFor('room.state', (s) => vsOf(s) && vsOf(s) !== vs2, 20000).catch(() => null);
    const viaBc3 = await hostBc.waitFor('room.state', (s) => vsOf(s) && vsOf(s) !== vs2, 20000).catch(() => null);
    await sleep(1200);
    check('点名之后：单人房与双人房都自动重新应用（vs v3，两边相同）',
      !!viaA3 && !!viaAc3 && !!viaB3 && !!viaBc3
      && vsOf(viaA3) === vsOf(viaAc3) && vsOf(viaB3) === vsOf(viaBc3) && vsOf(viaA3) === vsOf(viaB3),
      { a: vsOf(viaA3), ac: vsOf(viaAc3), b: vsOf(viaB3), bc: vsOf(viaBc3) });
    check('点名之后：不再有「插件变了」的提醒（两边都是 0 条）',
      hostA.warnToasts().length === 0 && hostB.warnToasts().length === 0
      && hostAc.warnToasts().length === 0 && hostBc.warnToasts().length === 0,
      { a: [hostA.warnToasts().length, hostB.warnToasts().length],
        b: [hostAc.warnToasts().length, hostBc.warnToasts().length] });

    for (const c of [hostA, hostB, guest, hostAc, hostBc, guestC]) c.close();
  }
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
  if (jsSrv) { try { await jsSrv.close(); } catch { /* 已关 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
