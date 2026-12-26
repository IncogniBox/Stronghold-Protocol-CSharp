// tools/smoke-studio-authoring-save.mjs — 向导保存：`POST /studio/api/plugins/<id>/authoring`
// （`authoring.js saveAsync / prepare / generate` + `authorMerge.js` + `mediaDraft.js` + `authorOptions.js`）。
//
//   node tools/smoke-studio-authoring-save.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3391]
//
// 两份同样的临时 app（各自钥匙、各自 data 副本并补占位敌人）：原版 createStudio 跑 A、C# 跑 B。
// 每个模板先在两边用 `POST /studio/api/plugins` 建同一份插件，再用同一个 body 保存：
//   ① 应答体逐字节相同（`authoring.revision` 每个文件夹不同 —— 比较时归位）；
//   ② 保存后两边文件树（逐文件哈希）与 `.studio.json` 逐字节相同；
//   ③ 手工加进文档的字段在保存后仍在（合并而不是替换）；
//   ④ 过期 revision / 不是这个模板 / script / 非法 options 的错误体逐字节相同。
import { spawn } from 'node:child_process';
import crypto from 'node:crypto';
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
const port = Number(argOf('--port') || 3391);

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

const sha = (b) => crypto.createHash('sha256').update(b).digest('hex');
const tree = (dir) => {
  const out = {};
  const walk = (d, prefix) => {
    for (const n of fs.readdirSync(d).sort()) {
      if (n.startsWith('.')) continue;
      const abs = path.join(d, n), rel = prefix + n, st = fs.lstatSync(abs);
      if (st.isDirectory()) walk(abs, rel + '/');
      else if (st.isFile()) out[rel] = sha(fs.readFileSync(abs));
    }
  };
  walk(dir, '');
  return out;
};

function makeApp(root) {
  fs.rmSync(root, { recursive: true, force: true });
  fs.mkdirSync(root, { recursive: true });
  for (const name of ['public', 'packs']) {
    const target = path.join(appDir, name);
    if (fs.existsSync(target)) fs.symlinkSync(target, path.join(root, name), 'junction');
  }
  fs.cpSync(path.join(appDir, 'data'), path.join(root, 'data'), { recursive: true });
  // 发行包 factions 点名了缺失的敌人（原版同样报 PLUGIN_DATA_REFERENCE）：补同形状占位敌人，只为让成功分支跑起来。
  try {
    const enemiesFile = path.join(root, 'data', 'enemies.json');
    const enemies = JSON.parse(fs.readFileSync(enemiesFile, 'utf8'));
    const factions = JSON.parse(fs.readFileSync(path.join(root, 'data', 'factions.json'), 'utf8'));
    const stub = enemies.enemy_1000_gopro_2;
    for (const e of Object.values(factions.entries || {})) {
      for (const ref of [e.key, ...(e.N || []).map((x) => x.key), ...(e.E || []).map((x) => x.key)]) {
        if (!enemies[ref] && stub) enemies[ref] = { ...stub, key: ref, name: 'stub enemy' };
      }
    }
    fs.writeFileSync(enemiesFile, JSON.stringify(enemies));
  } catch { /* 不是这个形状就不补 */ }
  fs.cpSync(path.join(appDir, 'plugins', '_template'), path.join(root, 'plugins', '_template'), { recursive: true });
  return path.join(root, 'plugins');
}

const revOf = (buf) => {
  try { return JSON.parse(buf.toString('utf8')).authoring?.revision ?? null; } catch { return null; }
};
const norm = (buf) => buf.toString('utf8').replace(/"revision":"[0-9a-f]{64}"/g, '"revision":"<rev>"');
const diffAt = (a, b) => {
  const na = Buffer.from(norm(a)), nb = Buffer.from(norm(b));
  if (na.equals(nb)) return -1;
  const n = Math.min(na.length, nb.length);
  for (let i = 0; i < n; i++) if (na[i] !== nb[i]) return i;
  return n;
};

const children = [];
try {
  const appJs = path.resolve('artifacts', 'studio-asave-js');
  const appCs = path.resolve('artifacts', 'studio-asave-cs');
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

  const post = (portNum, key, p, body) => request({ port: portNum, path: p }, {
    method: 'POST', headers: { 'X-SP-Studio': key }, body: Buffer.from(JSON.stringify(body)) });

  const create = async (id, template, targetSpec, options = {}) => {
    const body = { template, id, name: '保存测试 ' + id, ...(targetSpec ? { target: targetSpec } : {}), options };
    const a = await post(jsPort, jsKey, '/studio/api/plugins', body);
    const b = await post(csPort, csKey, '/studio/api/plugins', body);
    check(`创建 ${id}（${template}）：两边 201 + 体逐字节相同`, a.status === 201 && b.status === 201
      && diffAt(a.body, b.body) < 0, { status: [a.status, b.status], at: diffAt(a.body, b.body),
        js: a.body.toString('utf8').slice(0, 200), cs: b.body.toString('utf8').slice(0, 200) });
    return { js: revOf(a.body), cs: revOf(b.body) };
  };

  const save = async (label, id, template, targetSpec, options, revisions, { tree: wantTree = true, side = true, revisionOverride = undefined } = {}) => {
    const jsBody = { template, ...(targetSpec ? { target: targetSpec } : {}), options,
      revision: revisionOverride !== undefined ? revisionOverride : revisions.js };
    const csBody = { template, ...(targetSpec ? { target: targetSpec } : {}), options,
      revision: revisionOverride !== undefined ? revisionOverride : revisions.cs };
    const a = await post(jsPort, jsKey, `/studio/api/plugins/${id}/authoring`, jsBody);
    const b = await post(csPort, csKey, `/studio/api/plugins/${id}/authoring`, csBody);
    const at = diffAt(a.body, b.body);
    check(`${label}：${a.status} + 体逐字节相同`, a.status === b.status && at < 0,
      { status: [a.status, b.status], at,
        js: at < 0 ? '' : a.body.toString('utf8').slice(Math.max(0, at - 200), at + 300),
        cs: at < 0 ? '' : b.body.toString('utf8').slice(Math.max(0, at - 200), at + 300) });
    if (wantTree) check(`${label} 后两边文件树相同`,
      JSON.stringify(tree(path.join(appJs, 'plugins', id))) === JSON.stringify(tree(path.join(appCs, 'plugins', id))), {});
    const sideOf = (root) => {
      const p = path.join(root, 'plugins', id, '.studio.json');
      return fs.existsSync(p) ? fs.readFileSync(p, 'utf8') : null;
    };
    if (side) check(`${label} 侧记字节相同`, sideOf(appJs) === sideOf(appCs),
      { js: sideOf(appJs), cs: sideOf(appCs) });
    return { a, b };
  };

  if (up && jsKey && csKey) {
    const cases = [
      ['numbers 改一格数值', 'numbers', 'operator:char_102_texas', {},
        { edits: [{ key: '["chess","char_102_texas",["stats","maxHp"]]', value: 2222 }] }],
      ['operator 换 spec 套件', 'operator', 'operator:char_102_texas', {},
        { kitSource: 'spec', profession: 'CASTER', skillName: '改过的技能' }],
      ['dsl 改示例 spec', 'dsl', null, {}, null],
      ['mode 改收入', 'mode', null, {}, { refreshPrice: 5, incomePerRound: 7, prepTime: 11, dpInit: 20 }],
      ['offers 换卡池', 'offers', null, {}, { cards: [{ id: 'card-9', name: '+9', desc: '+9', icon: 'funds', apply: { funds: 9 } }] }],
      ['rules 换一个开关', 'rules', null, {}, { rules: { shopBias: 'prefer', prepLoadout: 'locked' } }],
      ['trait 改描述', 'trait', 'operator:char_102_texas', {}, { desc: '改过' }],
      ['bond 改描述', 'bond', null, {}, { desc: '改过的盟约' }],
      ['item 改普通价格', 'item', 'item:trap_1041_acarm041', {}, { normal: { price: 3, tier: 1 } }],
      ['ui 换标题', 'ui', null, {}, { slot: 'stats.tab', title: '新标题' }],
      ['theme 原样保存', 'theme', null, {}, {}],
      ['notices 换公告', 'notices', null, {}, { notices: [{ id: 'notice-2', title: 'T2', body: 'B2' }] }],
      ['skins 换时装', 'skins', 'operator:char_102_texas', {}, { outfits: [{ key: 'outfit-2', name: 'O2', group: '' }] }],
      ['fx 改翻页书', 'fx', 'operator:char_102_texas', {},
        { flipbooks: [{ id: 'flash', image: 'fx/flash.png', frames: 2, cols: 1, fps: 12, anchor: [0.5, 0.5], scale: 1, blend: 'normal', loop: false }] }],
    ];
    let seq = 0;
    for (const [label, template, targetSpec, createOptions, saveOptions] of cases) {
      const id = `asave-${++seq}`;
      const revisions = await create(id, template, targetSpec, createOptions);
      check(`${id} 创建后有 revision（两边）`, /^[0-9a-f]{64}$/.test(revisions.js) && /^[0-9a-f]{64}$/.test(revisions.cs), revisions);
      const opts = saveOptions === null
        ? { example: 'demo', dsl: { dsl: 1, pluginId: id, skill: { kind: 'passive', mods: { atkPct: 0.9 } } } }
        : saveOptions;
      await save(label, id, template, targetSpec, opts, revisions);
    }

    // 手写标记：保存只替换表单拥有的三处（标题 / 标签 / slot），周围的自定义标记留着
    {
      const id = 'asave-manual';
      await create(id, 'ui', null, {});
      for (const root of [appJs, appCs]) {
        const file = path.join(root, 'plugins', id, 'ui', 'index.html');
        const text = fs.readFileSync(file, 'utf8').replace('</body>', '<p id="hand">手写</p></body>');
        fs.writeFileSync(file, text);
      }
      const jsRead = await request({ port: jsPort, path: `/studio/api/plugins/${id}` }, { headers: { 'X-SP-Studio': jsKey } });
      const csRead = await request({ port: csPort, path: `/studio/api/plugins/${id}` }, { headers: { 'X-SP-Studio': csKey } });
      await save('手写标记保留', id, 'ui', null, { slot: 'room.panel', title: '改过的标题' },
        { js: revOf(jsRead.body), cs: revOf(csRead.body) });
      for (const [root, tag] of [[appJs, 'js'], [appCs, 'cs']]) {
        const text = fs.readFileSync(path.join(root, 'plugins', id, 'ui', 'index.html'), 'utf8');
        check(`手写标记保存后仍在（${tag}）`, text.includes('<p id="hand">手写</p>')
          && text.includes('<div id="label">改过的标题</div>') && text.includes("slot: 'room.panel'"),
          { hand: text.includes('id="hand"'), label: /id="label">([^<]*)</.exec(text)?.[1], slot: /slot: '([^']*)'/.exec(text)?.[1] });
      }
    }

    // ---- 错误分支 -------------------------------------------------------------------------
    {
      const id = 'asave-bad';
      const revisions = await create(id, 'numbers', 'operator:char_102_texas', {});
      await save('过期 revision ⇒ 409', id, 'numbers', 'operator:char_102_texas', {}, revisions, { tree: false, side: false, revisionOverride: 'x' });
      await save('没有 revision ⇒ 409', id, 'numbers', 'operator:char_102_texas', {}, revisions, { tree: false, side: false, revisionOverride: null });
      await save('不是这个模板 ⇒ 409', id, 'operator', 'operator:char_102_texas', {}, revisions, { tree: false, side: false });
      await save('非法 options（不认识的数值格）⇒ 400', id, 'numbers', 'operator:char_102_texas',
        { edits: [{ key: 'nope', value: 1 }] }, revisions, { tree: false, side: false });
    }
  }

  jsStudio.close();
  await new Promise((r) => jsServer.close(r));
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
