// tools/smoke-forge.mjs — Forge 导入：`POST /studio/api/forge/{preview,import}`
// （`server/plugins/forgeImport.js` + `server/studio/index.js` 的 forge 路由）。
//
//   node tools/smoke-forge.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3396]
//
// 两份同样的临时 app（各自钥匙、各自 data 副本）：原版 createStudio 跑 A、C# 跑 B。
// 对 test/fixtures/forge 的三个包（numbers / skin / mixed）：
//   ① preview：两边 200，report（含 markdown）归一化后逐字节相同；
//   ② import：两边 200，report 相同，且写出的 plugins/<id> 文件表与 sha256 完全一致；
//   ③ 安全码：空包 / 无包 / 同名条目 / 重复导入 → 两边同为 400 且错误体相同。
import fs from 'node:fs';
import http from 'node:http';
import path from 'node:path';
import { spawn } from 'node:child_process';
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
const port = Number(argOf('--port') || 3396);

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
    req.setTimeout(120000, () => req.destroy(new Error('timeout')));
    req.on('error', reject);
    if (body != null) req.write(body);
    req.end();
  });
}

const f64 = new Float64Array(1);
const u64 = new BigUint64Array(f64.buffer);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => (v === null || v === undefined ? 'null'
  : typeof v === 'number' ? bits(v)
    : typeof v === 'boolean' ? (v ? 'true' : 'false')
      : typeof v === 'string' ? JSON.stringify(v)
        : Array.isArray(v) ? `[${v.map(canon).join(',')}]`
          : `{${Object.keys(v).sort().map((k) => `${JSON.stringify(k)}:${canon(v[k])}`).join(',')}}`);
const canonBody = (buf) => {
  try { return canon(JSON.parse(buf.toString('utf8'))); } catch { return buf.toString('utf8'); }
};
// 面板脚本的 `#module` 行依赖 acorn 的静态扫描：原版有 acorn（报告 import:node:fs / no-mount 等具体接口），
// C# 侧按原版「acorn 不可用」落到 surfaces:['parse']。这一处是已知的移植差异；比较前把**这些行**去掉，
// 其余报告仍然逐字节比较（面板的 #mount 行、产品、写盘文件都在比较范围内）。
const normalizeReport = (buf) => {
  let v;
  try { v = JSON.parse(buf.toString('utf8')); } catch { return buf.toString('utf8'); }
  const report = v.report;
  if (report) {
    const isPanelScript = (row) => row && row.code === 'PLUGIN_FORGE_PANEL_SCRIPT'
      && String(row.path || '').startsWith('client.panels:');
    if (Array.isArray(report.skipped)) report.skipped = report.skipped.filter((r) => !isPanelScript(r));
    if (Array.isArray(report.manualReasons)) {
      report.manualReasons = report.manualReasons.filter((r) => !(String(r.path || '').startsWith('client.panels:') && Array.isArray(r.surfaces)));
    }
    if (typeof report.markdown === 'string') {
      report.markdown = report.markdown.split('\n').filter((l) => !l.includes('`client.panels:')).join('\n');
    }
  }
  return canon(v);
};
const panelScriptRows = (buf) => {
  try {
    const v = JSON.parse(buf.toString('utf8'));
    const rows = [...(v.report?.skipped || [])];
    return rows.filter((r) => r.code === 'PLUGIN_FORGE_PANEL_SCRIPT' && String(r.path || '').startsWith('client.panels:'))
      .map((r) => r.path).sort();
  } catch { return null; }
};
const firstDiff = (a, b) => {
  const n = Math.min(a.length, b.length);
  for (let i = 0; i < n; i++) if (a[i] !== b[i]) return i;
  return a.length === b.length ? -1 : n;
};
const around = (s, at, back = 220, fwd = 320) => at < 0 ? '' : s.slice(Math.max(0, at - back), at + fwd);

function makeApp(root) {
  fs.rmSync(root, { recursive: true, force: true });
  fs.mkdirSync(root, { recursive: true });
  for (const name of ['public', 'packs', 'server', 'shared', 'tools']) {
    const target = path.join(appDir, name);
    if (fs.existsSync(target)) fs.symlinkSync(target, path.join(root, name), 'junction');
  }
  fs.cpSync(path.join(appDir, 'data'), path.join(root, 'data'), { recursive: true });
  fs.cpSync(path.join(appDir, 'plugins', '_template'), path.join(root, 'plugins', '_template'), { recursive: true });
  return path.join(root, 'plugins');
}

/** 一个 fixture 目录 → `{ files: [{ name, data }] }`（MIME 前先把反斜杠统一成 /）。 */
function fixtureBody(name) {
  const base = path.join(appDir, 'test', 'fixtures', 'forge', name);
  const files = [];
  const walk = (abs, rel) => {
    for (const entry of fs.readdirSync(abs, { withFileTypes: true })) {
      const next = rel ? `${rel}/${entry.name}` : entry.name;
      if (entry.isDirectory()) walk(path.join(abs, entry.name), next);
      else files.push({ name: next, data: fs.readFileSync(path.join(abs, entry.name)).toString('base64') });
    }
  };
  walk(base, '');
  files.sort((a, b) => (a.name < b.name ? -1 : a.name > b.name ? 1 : 0));
  return files;
}

/** 一个插件目录的文件表（名字 → sha256），跳过钥匙与暂存目录。 */
function treeOf(dir) {
  const out = {};
  if (!fs.existsSync(dir)) return out;
  const walk = (abs, rel) => {
    for (const entry of fs.readdirSync(abs, { withFileTypes: true })) {
      if (!rel && (entry.name === '.studio-key' || entry.name.startsWith('.forge-import-'))) continue;
      const next = rel ? `${rel}/${entry.name}` : entry.name;
      if (entry.isDirectory()) walk(path.join(abs, entry.name), next);
      else out[next] = fs.readFileSync(path.join(abs, entry.name));
    }
  };
  walk(dir, '');
  return out;
}

const children = [];
try {
  const appJs = path.resolve('artifacts', 'forge-smoke-js');
  const appCs = path.resolve('artifacts', 'forge-smoke-cs');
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
  check('服务器起来（两把钥匙）', up && !!jsKey && !!csKey, { up, jsKey: !!jsKey, csKey: !!csKey, err: err.slice(-400) });

  const post = async (p, body, key, portNo) => request({ port: portNo, path: p },
    { method: 'POST', headers: { 'X-SP-Studio': key }, body: Buffer.from(JSON.stringify(body)) });

  if (up && jsKey && csKey) {
    const fixtures = ['numbers-pack', 'skin-pack', 'mixed-pack'];
    for (const name of fixtures) {
      const body = { files: fixtureBody(name), noScripts: true, offline: true };

      const a = await post('/studio/api/forge/preview', body, jsKey, jsPort);
      const b = await post('/studio/api/forge/preview', body, csKey, csPort);
      const ca = normalizeReport(a.body);
      const cb = normalizeReport(b.body);
      const pa = panelScriptRows(a.body);
      const pb = panelScriptRows(b.body);
      check(`${name} preview：${a.status}/${b.status} 报告相同（面板 #module 行除外）`,
        a.status === b.status && ca === cb && JSON.stringify(pa) === JSON.stringify(pb),
        { status: [a.status, b.status], diff: firstDiff(ca, cb), js: around(ca, firstDiff(ca, cb)), cs: around(cb, firstDiff(ca, cb)), panels: [pa, pb] });

      const ia = await post('/studio/api/forge/import', body, jsKey, jsPort);
      const ib = await post('/studio/api/forge/import', body, csKey, csPort);
      const ica = normalizeReport(ia.body);
      const icb = normalizeReport(ib.body);
      check(`${name} import：${ia.status}/${ib.status} 报告相同（面板 #module 行除外）`, ia.status === ib.status && ica === icb,
        { status: [ia.status, ib.status], diff: firstDiff(ica, icb), js: around(ica, firstDiff(ica, icb)), cs: around(icb, firstDiff(ica, icb)) });

      const ra = JSON.parse(ia.body.toString('utf8')).report;
      const rb = JSON.parse(ib.body.toString('utf8')).report;
      const ids = (ra?.products || []).map((p) => p.id);
      let same = ids.length > 0 && (rb?.products || []).length === ids.length;
      const diff = [];
      for (const id of ids) {
        const ta = treeOf(path.join(appJs, 'plugins', id));
        const tb = treeOf(path.join(appCs, 'plugins', id));
        const names = new Set([...Object.keys(ta), ...Object.keys(tb)]);
        for (const rel of names) {
          const fa = ta[rel];
          const fb = tb[rel];
          if (!fa || !fb || !fa.equals(fb)) { same = false; diff.push(`${id}/${rel}`); }
        }
      }
      check(`${name} import：写出的插件文件逐字节相同（${ids.length} 个产品）`, same, { ids, diff: diff.slice(0, 8) });

      // 重复导入同一个包：产品目录已存在 → PLUGIN_FORGE_EXISTS 400。
      const ea = await post('/studio/api/forge/import', body, jsKey, jsPort);
      const eb = await post('/studio/api/forge/import', body, csKey, csPort);
      check(`${name} 重复导入：两边 ${ea.status}/${eb.status} 且错误体相同`,
        ea.status === eb.status && normalizeReport(ea.body) === normalizeReport(eb.body),
        { status: [ea.status, eb.status], js: canonBody(ea.body).slice(0, 600), cs: canonBody(eb.body).slice(0, 600) });
    }

    for (const [label, body] of [
      ['空文件表', { files: [] }],
      ['没有包', {}],
      ['同名条目', { files: [{ name: 'a.txt', data: 'MQ==' }, { name: 'a.txt', data: 'Mg==' }] }],
      ['坏 zip', { zip: 'AAAA' }],
    ]) {
      const a = await post('/studio/api/forge/preview', body, jsKey, jsPort);
      const b = await post('/studio/api/forge/preview', body, csKey, csPort);
      check(`${label}：两边 ${a.status}/${b.status} 且错误体相同`,
        a.status === b.status && canonBody(a.body) === canonBody(b.body),
        { status: [a.status, b.status], js: canonBody(a.body).slice(0, 600), cs: canonBody(b.body).slice(0, 600) });
    }

    // 坏 Spine 骨架：`dropUnreadableModels` 只丢这个模型、其余照常导入。报告里的原因文本可能来自不同的解析器，
    // 这里比「都丢掉了这一条」与「写出的其余文件逐字节相同」（IMPORT-REPORT.md 除外）。
    {
      const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==', 'base64');
      const packJson = {
        id: 'rose-broken-spine', name: '坏骨架', version: '1.0.0',
        art: { chars: { char_102_texas: { avatar: 'chars/ok.png', spine: { front: { skel: 'chars/bad.skel', atlas: 'chars/bad.atlas' } } } } },
      };
      const body = {
        files: [
          { name: 'pack.json', data: Buffer.from(JSON.stringify(packJson)).toString('base64') },
          { name: 'chars/ok.png', data: png.toString('base64') },
          { name: 'chars/bad.png', data: png.toString('base64') },
          { name: 'chars/bad.skel', data: Buffer.from('not a spine skeleton').toString('base64') },
          { name: 'chars/bad.atlas', data: Buffer.from('bad atlas').toString('base64') },
        ],
        noScripts: true, offline: true,
      };
      const a = await post('/studio/api/forge/import', body, jsKey, jsPort);
      const b = await post('/studio/api/forge/import', body, csKey, csPort);
      const ra = JSON.parse(a.body.toString('utf8')).report;
      const rb = JSON.parse(b.body.toString('utf8')).report;
      const droppedA = (ra?.skipped || []).filter((r) => r.path === 'files/chars/bad.skel').length;
      const droppedB = (rb?.skipped || []).filter((r) => r.path === 'files/chars/bad.skel').length;
      const ids = (ra?.products || []).map((p) => p.id);
      let same = droppedA === 1 && droppedB === 1 && ids.length === (rb?.products || []).length;
      const diff = [];
      for (const id of ids) {
        const ta = treeOf(path.join(appJs, 'plugins', id));
        const tb = treeOf(path.join(appCs, 'plugins', id));
        const names = new Set([...Object.keys(ta), ...Object.keys(tb)]);
        for (const rel of names) {
          if (rel === 'IMPORT-REPORT.md') continue;
          const fa = ta[rel];
          const fb = tb[rel];
          if (!fa || !fb || !fa.equals(fb)) { same = false; diff.push(`${id}/${rel}`); }
        }
      }
      check('坏骨架：两边都只丢掉这个模型，写出的其余文件逐字节相同', a.status === b.status && same,
        { status: [a.status, b.status], dropped: [droppedA, droppedB], ids, diff: diff.slice(0, 8),
          jsSkip: (ra?.skipped || []).map((r) => r.path), csSkip: (rb?.skipped || []).map((r) => r.path),
          jsAssets: treeOf(path.join(appJs, 'plugins', ids[0] || ''))['assets.json']?.toString().slice(0, 300),
          csAssets: treeOf(path.join(appCs, 'plugins', ids[0] || ''))['assets.json']?.toString().slice(0, 300),
          js: (ra?.check || '').slice(0, 300), cs: (rb?.check || '').slice(0, 300), csBody: b.body.toString('utf8').slice(0, 600) });
    }

    // visual set 复核（原版 openValidationView）：导入的外观产品依赖一个已装、且 app 范围不兼容的外观插件 ——
    // 集合里的 `app` warning 让两边都以 `visual set 0 problems, 1 warnings` 失败（报告仍逐字节相同）。
    {
      const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==', 'base64');
      for (const root of [appJs, appCs]) {
        const dest = path.join(root, 'plugins', 'tmplcos');
        fs.rmSync(dest, { recursive: true, force: true });
        fs.cpSync(path.join(appDir, 'plugins', '_template', 'cosmetic'), dest, { recursive: true });
        // 只把 app 范围改成本版本之外（外观插件仍会加载，只给集合带一条 `app` warning）。
        const manPath = path.join(dest, 'plugin.json');
        const man = JSON.parse(fs.readFileSync(manPath, 'utf8'));
        man.app = '>=0.2.0 <0.3.0';
        fs.writeFileSync(manPath, JSON.stringify(man, null, 2));
      }
      const packJson = {
        id: 'rose-requires', name: '依赖外观', version: '1.0.0', license: 'CC0-1.0', content: [],
        dependencies: [{ id: 'tmplcos', range: '*' }],
        art: { chars: { char_102_texas: { avatar: 'chars/avatar.png' } } },
      };
      const body = {
        files: [
          { name: 'pack.json', data: Buffer.from(JSON.stringify(packJson)).toString('base64') },
          { name: 'chars/avatar.png', data: png.toString('base64') },
        ],
        noScripts: true, offline: true,
      };
      const a = await post('/studio/api/forge/import', body, jsKey, jsPort);
      const b = await post('/studio/api/forge/import', body, csKey, csPort);
      const ra = JSON.parse(a.body.toString('utf8')).report;
      const rb = JSON.parse(b.body.toString('utf8')).report;
      const hasVisual = (r) => JSON.stringify(r?.issues || []).includes('visual set');
      check(`visual set 复核：两边 ${a.status}/${b.status} 报告相同且都报 visual set`,
        a.status === b.status && normalizeReport(a.body) === normalizeReport(b.body) && hasVisual(ra) && hasVisual(rb),
        { status: [a.status, b.status], js: (ra?.issues || []).slice(0, 4), cs: (rb?.issues || []).slice(0, 4),
          jsCheck: (ra?.check || '').slice(0, 300), csCheck: (rb?.check || '').slice(0, 300) });
    }

    // 官方表不可用（离线）：导入点名名册外官方干员的包 —— 两边都先报 officialTables 两行，
    // 再把失败原因作为「 Download unavailable: …」追加到 skipped 的 en 文案（两条临时 app 的根路径不同，比较前抹掉）。
    {
      const pair = (golden) => ({
        chessId: golden ? 'chess_ash_missing_b' : 'chess_ash_missing_a', baseId: 'chess_ash_missing_a',
        goldenId: 'chess_ash_missing_b', isGolden: golden, tier: 6, charId: 'char_456_ash',
      });
      const packJson = { id: 'rose-official-missing', name: '官方缺表', version: '1.0.0', license: 'CC0-1.0', content: [] };
      const body = {
        files: [
          { name: 'pack.json', data: Buffer.from(JSON.stringify(packJson)).toString('base64') },
          { name: 'chess.json', data: Buffer.from(JSON.stringify({
            chess_ash_missing_a: pair(false), chess_ash_missing_b: pair(true),
          })).toString('base64') },
        ],
        noScripts: true, offline: true,
      };
      const stripRoot = (v, root) => {
        const walk = (x) => typeof x === 'string' ? x.split(root).join('<app>')
          : Array.isArray(x) ? x.map(walk)
            : x && typeof x === 'object' ? Object.fromEntries(Object.entries(x).map(([k, y]) => [k, walk(y)])) : x;
        return walk(v);
      };
      const a = await post('/studio/api/forge/import', body, jsKey, jsPort);
      const b = await post('/studio/api/forge/import', body, csKey, csPort);
      const ra = stripRoot(JSON.parse(a.body.toString('utf8')), appJs);
      const rb = stripRoot(JSON.parse(b.body.toString('utf8')), appCs);
      const tables = (r) => r?.report?.officialTables || [];
      const skipped = (r) => (r?.report?.skipped || []).map((s) => s.en || '').join('\n');
      const ca = canon(ra);
      const cb = canon(rb);
      const at = firstDiff(ca, cb);
      check(`官方表不可用（离线）：两边 ${a.status}/${b.status} 报告相同且都报 officialTables/Download unavailable`,
        a.status === b.status && ca === cb
          && tables(ra).length === 2 && tables(rb).length === 2
          && skipped(ra).includes('Download unavailable:') && skipped(rb).includes('Download unavailable:'),
        { status: [a.status, b.status], diff: at, js: around(ca, at), cs: around(cb, at),
          jsTables: tables(ra).map((x) => String(x).slice(0, 160)),
          csTables: tables(rb).map((x) => String(x).slice(0, 160)) });
    }
  }
} finally {
  for (const c of children) { try { c.kill('SIGKILL'); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok).length;
console.log(`\n${results.length - failed}/${results.length} 通过`);
process.exit(failed ? 1 : 0);
