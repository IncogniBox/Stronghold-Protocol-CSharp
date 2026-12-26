// tools/smoke-studio-create.mjs — 新建插件：`POST /studio/api/plugins`
// （`index.js` 的建插件分支 + `templates/index.js createPlugin`：四个外观模板 + 十个带 `build` 的向导模板
//   numbers / operator / dsl / meta / mode / ui / script / offers / rules / trait）。
// 还有 build 的 bond / item / theme / notices / fx / skins 尚未移植（明确报错）。
//
//   node tools/smoke-studio-create.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll] [--port 3352]
//
// 两份同样的临时 app（各自钥匙）：原版 createStudio 跑 A、C# 跑 B，比较应答体、文件树与侧记字节。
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
const port = Number(argOf('--port') || 3352);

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
    req.setTimeout(20000, () => req.destroy(new Error('timeout')));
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
      const abs = path.join(d, n);
      const rel = prefix + n;
      const st = fs.lstatSync(abs);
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
  // 发行包的 factions.json 点名了一个不在 enemies.json 里的敌人（enemy_10164_tjgxb）——内容插件的数据校验会因此
  // 在**原版**也失败。这份套件只关心模板生成物，所以给两份临时 app 的数据副本补一条同形状的占位敌人（两边相同）。
  fs.cpSync(path.join(appDir, 'data'), path.join(root, 'data'), { recursive: true });
  const enemiesFile = path.join(root, 'data', 'enemies.json');
  try {
    const enemies = JSON.parse(fs.readFileSync(enemiesFile, 'utf8'));
    const factions = JSON.parse(fs.readFileSync(path.join(root, 'data', 'factions.json'), 'utf8'));
    const stub = enemies.enemy_1000_gopro_2;
    for (const e of Object.values(factions.entries || {})) {
      for (const ref of [e.key, ...(e.N || []).map((x) => x.key), ...(e.E || []).map((x) => x.key)]) {
        if (!enemies[ref] && stub) enemies[ref] = { ...stub, key: ref, name: 'stub enemy' };
      }
    }
    fs.writeFileSync(enemiesFile, JSON.stringify(enemies));
  } catch { /* 数据不是这个形状就不补 */ }
  // plugins/_template 整份（外观样例 + 向导模板 ui/script 的起步文件）；`_` 开头注册表不读。
  const pluginsDir = path.join(root, 'plugins');
  fs.cpSync(path.join(appDir, 'plugins', '_template'), path.join(pluginsDir, '_template'), { recursive: true });
  return pluginsDir;
}

const children = [];
try {
  const appJs = path.resolve('artifacts', 'studio-create-js');
  const appCs = path.resolve('artifacts', 'studio-create-cs');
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

  const sidecar = (root, id) => {
    const p = path.join(root, 'plugins', id, '.studio.json');
    return fs.existsSync(p) ? fs.readFileSync(p, 'utf8') : null;
  };

  const create = async (label, body, { key = 'ok', tree: wantTree = false, side = false } = {}) => {
    const payload = Buffer.from(JSON.stringify(body));
    const jsHeaders = key === 'ok' ? { 'X-SP-Studio': jsKey } : key === 'wrong' ? { 'X-SP-Studio': 'nope' } : {};
    const csHeaders = key === 'ok' ? { 'X-SP-Studio': csKey } : key === 'wrong' ? { 'X-SP-Studio': 'nope' } : {};
    const a = await request({ port: jsPort, path: '/studio/api/plugins' }, { method: 'POST', headers: jsHeaders, body: payload });
    const b = await request({ port: csPort, path: '/studio/api/plugins' }, { method: 'POST', headers: csHeaders, body: payload });
    // `authoring.revision` 是「这个文件夹」的内容散列（媒体文件用 mtime / inode），两份副本天然不同；比较时归位，
    // 另断言两边都是 64 位十六进制。
    const norm = (buf) => buf.toString('utf8').replace(/"revision":"[0-9a-f]{64}"/g, '"revision":"<rev>"');
    const revOf = (buf) => {
      try { return JSON.parse(buf.toString('utf8')).authoring?.revision ?? null; } catch { return null; }
    };
    const na = Buffer.from(norm(a)), nb = Buffer.from(norm(b));
    let at = -1;
    if (!na.equals(nb)) {
      const n = Math.min(na.length, nb.length);
      for (let i = 0; i < n; i++) if (na[i] !== nb[i]) { at = i; break; }
      if (at < 0 && na.length !== nb.length) at = n;
    }
    check(`${label}：${a.status} + 体逐字节相同（revision 归位）`, a.status === b.status && na.equals(nb),
      { status: [a.status, b.status], diff: at,
        js: at < 0 ? '' : na.subarray(Math.max(0, at - 200), at + 300).toString('utf8'),
        cs: at < 0 ? '' : nb.subarray(Math.max(0, at - 200), at + 300).toString('utf8') });
    const ra = revOf(a), rb = revOf(b);
    if (ra !== null || rb !== null)
      check(`${label} 的 authoring.revision 都是 64 位十六进制`,
        /^[0-9a-f]{64}$/.test(ra) && /^[0-9a-f]{64}$/.test(rb), { js: ra, cs: rb });
    if (wantTree) check(`${label} 后两边文件树相同`,
      JSON.stringify(tree(path.join(appJs, 'plugins'))) === JSON.stringify(tree(path.join(appCs, 'plugins'))), {});
    if (side) check(`${label} 侧记字节相同`, sidecar(appJs, body.id) === sidecar(appCs, body.id),
      { js: sidecar(appJs, body.id), cs: sidecar(appCs, body.id) });
  };

  if (up && jsKey && csKey) {
    await create('art + 干员（样例图 + 侧记）',
      { template: 'art', id: 'art-op', name: '甲', target: 'operator:char_102_texas' }, { tree: true, side: true });
    await create('art + 道具（整条记录是图标）',
      { template: 'art', id: 'art-item', name: '乙', target: 'item:trap_1041_acarm041' }, { tree: true, side: true });
    await create('spine + 召唤物', { template: 'spine', id: 'spine-tok', name: '丙', target: 'token:token_10000_silent_healrb' }, { tree: true, side: true });
    await create('voice + 干员', { template: 'voice', id: 'voice-op', name: '丁', target: 'operator:char_102_texas' }, { tree: true, side: true });
    await create('audio + 音乐（样例音 + track）', { template: 'audio', id: 'audio-music', name: '戊', target: 'music:lobby' }, { tree: true, side: true });
    await create('audio + 音效', { template: 'audio', id: 'audio-sfx', name: '己', target: 'sound:click' }, { tree: true, side: true });
    await create('art 不给目标', { template: 'art', id: 'art-none', name: '庚' }, { tree: true });
    await create('英文名 + 作者 / 许可 / 致谢',
      { template: 'art', id: 'art-en', name: 'My Art', lang: 'en', authors: ['a', ' b ', 3], license: 'CC0', credits: 'me', target: 'operator:char_102_texas' },
      { tree: true, side: true });
    await create('目标类型不对（art + 音乐）', { template: 'art', id: 'bad-kind', target: 'music:lobby' });
    await create('不认识的目标', { template: 'art', id: 'bad-target', target: 'operator:nope' });
    await create('不认识的模板', { template: 'nope', id: 'bad-tpl' });
    await create('id 不合法', { template: 'art', id: 'Bad_ID' });
    await create('id 已存在', { template: 'art', id: 'art-op', target: 'operator:char_102_texas' });
    await create('钥匙不对（403）', { template: 'art', id: 'k1' }, { key: 'wrong' });
    await create('没有钥匙（404 页）', { template: 'art', id: 'k2' }, { key: 'none' });

    // ---- 带 build 的向导模板（`templates/*.js` 的 build 面） -------------------------------------
    await create('numbers + 干员（默认编辑第一格）', { template: 'numbers', id: 'wiz-numbers', name: '数值', target: 'operator:char_102_texas' }, { tree: true, side: true });
    await create('numbers：点名一格', { template: 'numbers', id: 'wiz-numbers2', name: '数值二', target: 'operator:char_102_texas',
      options: { edits: [{ key: '["chess","char_102_texas",["stats","maxHp"]]', value: 2000 }] } }, { tree: true, side: true });
    await create('numbers：不认识的一格（错误相同）', { template: 'numbers', id: 'wiz-numbers-bad', target: 'operator:char_102_texas',
      options: { edits: [{ key: 'nope', value: 1 }] } });
    await create('operator + 干员（ref 套件）', { template: 'operator', id: 'wiz-operator', name: '干员', target: 'operator:char_102_texas' }, { tree: true, side: true });
    await create('operator + spec 套件', { template: 'operator', id: 'wiz-operator2', name: '干员二', target: 'operator:char_102_texas',
      options: { kitSource: 'spec', profession: 'CASTER', skillName: '试作' } }, { tree: true, side: true });
    await create('dsl：demo 模板', { template: 'dsl', id: 'wiz-dsl', name: 'DSL' }, { tree: true, side: true });
    await create('dsl：texas 例子', { template: 'dsl', id: 'wiz-dsl-texas', name: 'DSL 二', options: { example: 'texas' } }, { tree: true, side: true });
    await create('dsl：meta 例子走 meta 模板', { template: 'dsl', id: 'wiz-dsl-meta', name: 'DSL 三', options: { example: 'lmlee' } }, { tree: true, side: true });
    await create('meta：默认 lmlee', { template: 'meta', id: 'wiz-meta', name: 'Meta' }, { tree: true, side: true });
    await create('mode：收入 / 准备时间 / 初始 dp', { template: 'mode', id: 'wiz-mode', name: '模式',
      options: { refreshPrice: 3, incomePerRound: 5, prepTime: 7, dpInit: 12 } }, { tree: true, side: true });
    await create('ui：槽位 + 转义标题', { template: 'ui', id: 'wiz-ui', name: '界面',
      options: { slot: 'stats.tab', title: '<b>Hi</b> & \'x\'' } }, { tree: true, side: true });
    await create('ui：不认识的槽位（错误相同）', { template: 'ui', id: 'wiz-ui-bad', name: '界面二', options: { slot: 'nope' } });
    await create('script：模板起步文件', { template: 'script', id: 'wiz-script', name: '脚本' }, { tree: true, side: true });
    await create('offers：默认窗口 + 卡池', { template: 'offers', id: 'wiz-offers', name: '报价' }, { tree: true, side: true });
    await create('rules：默认开关', { template: 'rules', id: 'wiz-rules', name: '规则' }, { tree: true, side: true });
    await create('rules：空开关（错误相同）', { template: 'rules', id: 'wiz-rules-bad', name: '规则二', options: { rules: {} } });
    await create('trait + 干员（可玩的 chess 记录）', { template: 'trait', id: 'wiz-trait', name: '特性', target: 'operator:char_102_texas' }, { tree: true, side: true });
    await create('trait：不存在的干员（错误相同）', { template: 'trait', id: 'wiz-trait-bad', name: '特性二', options: { charId: 'nope' } });
    await create('theme：默认空变量', { template: 'theme', id: 'wiz-theme', name: '主题' }, { tree: true, side: true });
    await create('theme：不认识的 token（错误相同）', { template: 'theme', id: 'wiz-theme-bad', name: '主题二', options: { vars: { '--nope': 'red' } } });
    await create('notices：默认公告', { template: 'notices', id: 'wiz-notices', name: '公告' }, { tree: true, side: true });
    await create('notices：重复 id（错误相同）', { template: 'notices', id: 'wiz-notices-bad', name: '公告二',
      options: { notices: [{ id: 'x', title: 't', body: 'b' }, { id: 'x', title: 't', body: 'b' }] } });
    await create('skins + 干员：默认时装', { template: 'skins', id: 'wiz-skins', name: '时装', target: 'operator:char_102_texas' }, { tree: true, side: true });
    await create('skins：非法皮肤键（错误相同）', { template: 'skins', id: 'wiz-skins-bad', name: '时装二', target: 'operator:char_102_texas',
      options: { outfits: [{ key: 'bad key', name: 'x' }] } });
    await create('bond：默认成员 / 天赋 / 备战', { template: 'bond', id: 'wiz-bond', name: '盟约' }, { tree: true, side: true });
    await create('bond：空成员（错误相同）', { template: 'bond', id: 'wiz-bond-bad', name: '盟约二', options: { members: [] } });
    await create('item + 道具：默认合并对', { template: 'item', id: 'wiz-item', name: '道具', target: 'item:trap_1041_acarm041' }, { tree: true, side: true });
    await create('item：不给目标用默认底座', { template: 'item', id: 'wiz-item2', name: '道具二' }, { tree: true, side: true });
    await create('fx + 干员：默认翻页书', { template: 'fx', id: 'wiz-fx', name: '特效', target: 'operator:char_102_texas' }, { tree: true, side: true });
    await create('fx：不认识的效果源（错误相同）', { template: 'fx', id: 'wiz-fx-bad', name: '特效二', target: 'operator:char_102_texas',
      options: { source: 'nope' } });
  }

  jsStudio.close();
  await new Promise((r) => jsServer.close(r));
} finally {
  for (const c of children) { try { c.kill(); } catch { /* 已退出 */ } }
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
