// tools/smoke-studio-console-build.mjs — 战斗沙盒组装：`POST /studio/api/console/build`
// （`index.js` + `console.js buildConsoleScenario`）。
//
//   node tools/smoke-studio-console-build.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3355]
//
// 两份同样的临时 app（data 是同一个 junction）：原版 createStudio 跑 A、C# 跑 B，逐条比较状态码与应答体（逐字节）。
// 合法落位 / 战术卡 / 悬赏卡先用原版试探出来，再一起比。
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
const port = Number(argOf('--port') || 3355);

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

function makeApp(root) {
  fs.rmSync(root, { recursive: true, force: true });
  fs.mkdirSync(root, { recursive: true });
  for (const name of ['public', 'data', 'packs']) {
    const target = path.join(appDir, name);
    if (fs.existsSync(target)) fs.symlinkSync(target, path.join(root, name), 'junction');
  }
  fs.mkdirSync(path.join(root, 'plugins'), { recursive: true });
}

const readData = (name) => JSON.parse(fs.readFileSync(path.join(appDir, 'data', name + '.json'), 'utf8'));

const children = [];
try {
  const appJs = path.resolve('artifacts', 'studio-console-build-js');
  const appCs = path.resolve('artifacts', 'studio-console-build-cs');
  makeApp(appJs);
  makeApp(appCs);

  const { createPluginRegistry } = await import(pathToFileURL(path.join(appDir, 'server', 'plugins', 'registry.js')).href);
  const { createStudio } = await import(pathToFileURL(path.join(appDir, 'server', 'studio', 'index.js')).href);
  const registryJs = createPluginRegistry({
    publicDir: path.join(appJs, 'public'), dataDir: path.join(appJs, 'data'),
    packsDir: path.join(appJs, 'packs'), pluginsDir: path.join(appJs, 'plugins'),
  }, { log: { info() {}, warn() {} } });
  const jsStudio = createStudio({
    publicDir: path.join(appJs, 'public'), pluginsDir: path.join(appJs, 'plugins'),
    dataDir: path.join(appJs, 'data'), registry: registryJs, mode: 'lan',
    log: { info() {}, warn() {}, error() {} },
  });
  const jsPort = port;
  const jsServer = http.createServer((req, res) => {
    const i = req.url.indexOf('?');
    const raw = i >= 0 ? req.url.slice(0, i) : req.url;
    const q = i >= 0 ? req.url.slice(i + 1) : '';
    jsStudio.handle(req, res, raw, q).catch(() => res.destroy());
  });
  await new Promise((r) => jsServer.listen(jsPort, '127.0.0.1', r));
  const jsKey = jsStudio.key;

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
  check('服务器起来（两把钥匙）', up && !!jsKey && !!csKey, { up, jsKey: !!jsKey, csKey: !!csKey, err: err.slice(-300) });

  const put = async (target, key, bodyRaw) => {
    const payload = Buffer.from(typeof bodyRaw === 'string' ? bodyRaw : JSON.stringify(bodyRaw));
    const headers = key === 'ok' ? { 'X-SP-Studio': target === 'js' ? jsKey : csKey }
      : key === 'wrong' ? { 'X-SP-Studio': 'nope' } : {};
    return request({ port: target === 'js' ? jsPort : csPort, path: '/studio/api/console/build' },
      { method: 'POST', headers, body: payload });
  };
  const jsBuild = (body) => put('js', 'ok', body);

  const post = async (label, bodyRaw, { key = 'ok' } = {}) => {
    const a = await put('js', key, bodyRaw);
    const b = await put('cs', key, bodyRaw);
    let at = -1;
    if (!a.body.equals(b.body)) {
      const n = Math.min(a.body.length, b.body.length);
      for (let i = 0; i < n; i++) if (a.body[i] !== b.body[i]) { at = i; break; }
      if (at < 0 && a.body.length !== b.body.length) at = n;
    }
    check(`${label}：${a.status} + 体逐字节相同`, a.status === b.status && a.body.equals(b.body),
      { status: [a.status, b.status], diff: at,
        js: at < 0 ? '' : a.body.subarray(Math.max(0, at - 300), at + 400).toString('utf8'),
        cs: at < 0 ? '' : b.body.subarray(Math.max(0, at - 300), at + 400).toString('utf8') });
  };

  if (up && jsKey && csKey) {
    const optionsRes = await request({ port: jsPort, path: '/studio/api/console/options' },
      { method: 'POST', headers: { 'X-SP-Studio': jsKey }, body: Buffer.from('{}') });
    const options = JSON.parse(optionsRes.body.toString('utf8'));
    const base = options.scenario;
    const clone = (f) => {
      const s = JSON.parse(JSON.stringify(base));
      if (f) f(s);
      return s;
    };

    const waves = readData('waves');
    const enemiesData = readData('enemies');
    const bandsData = readData('bands');
    const choicesData = readData('choices');
    const chessData = readData('chess');

    const normalWave = Object.keys(waves).find((id) => waves[id]
      && waves[id].kind === 'normal' && !waves[id].bossId) || null;
    const band = Object.keys(bandsData)[0] || null;
    const walkEnemy = Object.keys(enemiesData).find((id) => enemiesData[id]
      && enemiesData[id].stats && enemiesData[id].stats.motion !== 'FLY') || null;

    // 找一块合法落位（原版 200 的那一格），用来真正走 maps / tokens / chess loadout。
    let legal = null;
    const chessIds = Object.keys(chessData).filter((id) => {
      const r = chessData[id];
      return r && !r.isGolden && !r.isDiy && !r.isHidden && r.visible;
    }).slice(0, 2);
    outer:
    for (const chessId of chessIds) {
      for (let row = 12; row >= 9; row--) {
        for (let col = 2; col <= 10; col++) {
          const probe = clone((s) => {
            s.players[0].units = [{ uid: 1, kind: 'chess', chessId, row, col, dir: 'UP', items: [] }];
          });
          const r = await jsBuild(probe);
          if (r.status === 200) { legal = { chessId, row, col }; break outer; }
        }
      }
    }

    let choiceId = null;
    for (const c of (choicesData.cards?.tactic || [])) {
      const r = await jsBuild(clone((s) => { s.players[0].choices = [c.effectId]; }));
      if (r.status === 200) { choiceId = c.effectId; break; }
    }
    let bountyId = null;
    for (const c of (choicesData.cards?.bounty || [])) {
      const id = c.effectId || c.id;
      if (!id) continue;
      const r = await jsBuild(clone((s) => { s.bounties = [id]; }));
      if (r.status === 200) { bountyId = id; break; }
    }

    await post('默认场景', clone());
    await post('回合 / 种子 / 秒数', clone((s) => { s.round = 5; s.seed = 12345; s.seconds = 300; }));
    if (normalWave) await post(`普通波次 ${normalWave}`, clone((s) => { s.waveId = normalWave; }));
    await post('首领场景（默认首领）', clone((s) => { s.kind = 'boss'; }));
    await post('隐藏首领场景（默认首领）', clone((s) => { s.kind = 'hidden'; }));
    await post('联防场景（两位玩家）', clone((s) => {
      s.kind = 'unite';
      s.players.push(JSON.parse(JSON.stringify(s.players[0])));
    }));
    await post('flags 覆盖', clone((s) => {
      s.flags = { layerGainsEnabled: false, dpInit: 6.5, dpPerSec: 2, dpMax: 50, startOpCooldown: 30 };
    }));
    if (band) await post(`策略 ${band}`, clone((s) => { s.players[0].bandId = band; }));
    if (legal) {
      await post(`干员 + 合法落位（${legal.chessId} @ ${legal.row},${legal.col}）`, clone((s) => {
        s.players[0].units = [{ uid: 1, kind: 'chess', chessId: legal.chessId, row: legal.row, col: legal.col, dir: 'UP', items: [] }];
      }));
    }
    if (choiceId) await post(`战术卡 ${choiceId}`, clone((s) => { s.players[0].choices = [choiceId]; }));
    if (bountyId) await post(`悬赏卡 ${bountyId}`, clone((s) => { s.bounties = [bountyId]; }));
    if (walkEnemy) {
      await post(`自定敌人 ${walkEnemy}`, clone((s) => {
        s.enemyMode = 'custom';
        s.enemies = [{ enemyKey: walkEnemy, count: 2, routeIndex: 0, time: 1, interval: 0.5 }];
      }));
    }
    await post('非法：round=0（形状）', clone((s) => { s.round = 0; }));
    await post('非法：未知 stageId', clone((s) => { s.stageId = 'no_such_stage'; }));
    await post('非法：未知 waveId', clone((s) => { s.waveId = 'no_such_wave'; }));
    await post('非法：普通场景带 bossId', clone((s) => { s.bossId = 'boss_1'; }));
    await post('非法：普通场景两位玩家', clone((s) => { s.players.push(JSON.parse(JSON.stringify(s.players[0]))); }));
    await post('非法：dpInit > dpMax', clone((s) => { s.flags = { dpInit: 9, dpMax: 3 }; }));
    await post('非法：custom 的 routeIndex 越界', clone((s) => {
      s.enemyMode = 'custom';
      s.enemies = [{ enemyKey: walkEnemy || 'no_such_enemy', count: 1, routeIndex: 255, time: 0, interval: 0 }];
    }));
    await post('非法：未开 custom 却带 enemies', clone((s) => {
      s.enemies = [{ enemyKey: walkEnemy || 'no_such_enemy', count: 1, routeIndex: 0, time: 0, interval: 0 }];
    }));
    await post('体不是 JSON', 'nope');
    await post('体是数组', '[1]');
    await post('钥匙不对（403）', clone(), { key: 'wrong' });
    await post('没有钥匙（404 页）', clone(), { key: 'none' });
  }

  jsStudio.close();
  await new Promise((r) => jsServer.close(r));
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
