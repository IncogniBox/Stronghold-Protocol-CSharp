// tools/smoke-offers.mjs — 玩法插件的交互窗口（PLUGIN API v2，`offers` 部分）。
//
//   node tools/smoke-offers.mjs [--app <Forge 发行包>] [--dll artifacts/.../Stronghold.Server.dll]
//
// 期望值来自原版：同一个合成 app 上的 `createPluginRegistry`（`readOffers` + `offerData.js`）与
// `createContentSets`（C1 的合成体引用检查、`set.offers`）。断言：
//   ① `[plugins]` 列表与 JS `scanPlugins` 的已加载条目逐字相同（顺序、版本、类、状态）；
//   ② `/plugins/index.json` 与原版 `registry.pluginIndex({ vanilla })` 逐字段相同；
//   ③ 坏窗口的跳过行与 JS `report().skipped` 的 `problems.join('; ')` 逐字相同：
//      · 引用不存在的官方记录（PLUGIN_OFFER_REFERENCE）；
//      · 窗口本身写法不对（PLUGIN_OFFER_SHAPE）；
//      · 同一个插件的两个窗口重名；
//      · 窗口引用官方 DIY 占位符（isDiy 且没有 diyFor）—— 单独一个 app（那份数据进不了内容集）。
//   ④ 未知字段是告警而不是问题：`[plugins] plugins/<id>/: <rel> <field>: ...（ignored）`；
//   ⑤ 内容集：合法窗口的两个插件组出的 `cs` 与 JS 相同，`/cs/<cs16>/index.json` 逐字节相同
//      （窗口与牌池的字节因此确实进了内容哈希）；自声明记录（data.add）的引用也放行。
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
const port = Number(argOf('--port') || 3221);
const diyPort = port + 1;
const tempApp = path.resolve('artifacts', 'offers-app');
const diyApp = path.resolve('artifacts', 'offers-diy-app');

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const canon = (v) => (v === null || typeof v !== 'object' ? JSON.stringify(v)
  : Array.isArray(v) ? `[${v.map(canon).join(',')}]`
    : `{${Object.keys(v).sort().map((k) => `${JSON.stringify(k)}:${canon(v[k])}`).join(',')}}`);

// ---- 合成 app：gates-app 的代码面 + 一张空但合法的数据面 + 若干 offer 夹具 ----
const emptyData = () => ({
  config: { modes: {}, economy: {}, unite: { templates: {} } },
  chess: {}, bonds: {}, garrisons: {}, items: { item_test: { id: 'item_test', effectId: 'effect_test' } },
  bands: {}, effects: { effect_test: { effectId: 'effect_test' } },
  choices: { cards: { bounty: [] }, pools: {} },
  enemies: {}, factions: { entries: {} }, waves: {}, stages: {}, bosses: {}, tokens: {},
  backups: { units: {}, tokens: {}, diy: { slots: {}, operators: {}, ownedPool: [] } },
  assets: { version: 1, groups: {} },
});

const baseManifest = (id, extra) => ({
  manifest: 2, id, class: 'content', name: id, englishName: id,
  version: '1.0.0', app: '>=0.3.0', api: 2, scope: ['room'], ...extra,
});

const writeCards = (dir, body) => {
  fs.mkdirSync(path.join(dir, 'offers'), { recursive: true });
  fs.writeFileSync(path.join(dir, 'offers', 'cards.json'), JSON.stringify(body));
};

const writeOffer = (dir, name, offer) => {
  fs.mkdirSync(path.join(dir, 'offers'), { recursive: true });
  fs.writeFileSync(path.join(dir, 'offers', name), JSON.stringify(offer));
};

const goodCards = [
  { id: 'c-item', name: 'Test item', desc: 'one item', icon: 'item', apply: { item: 'item_test' } },
  { id: 'c-funds', name: 'Funds', desc: 'five funds', icon: 'funds', apply: { funds: 5 } },
];

function makeApp(dir) {
  fs.rmSync(dir, { recursive: true, force: true });
  fs.cpSync(path.resolve('artifacts', 'gates-app'), dir, { recursive: true });
  fs.rmSync(path.join(dir, 'workshop'), { recursive: true, force: true });
  const dataDir = path.join(dir, 'data');
  fs.rmSync(dataDir, { recursive: true, force: true });
  fs.mkdirSync(dataDir, { recursive: true });
  for (const [name, doc] of Object.entries(emptyData()))
    fs.writeFileSync(path.join(dataDir, name + '.json'), JSON.stringify(doc));
  const plugins = path.join(dir, 'plugins');
  fs.rmSync(plugins, { recursive: true, force: true });
  fs.mkdirSync(plugins, { recursive: true });

  // 合法：一个官方物品 + 一个资金效果；未知字段触发告警。
  let p = path.join(plugins, 'offer-good');
  fs.mkdirSync(p, { recursive: true });
  writeCards(p, goodCards);
  writeOffer(p, 'win.json', {
    offer: 1, id: 'good-win', when: { at: ['prep'], rounds: [1] }, windowSec: 30, quorum: 'none',
    slots: 1, options: { source: 'offers/cards.json' }, note: 'ignored',
  });
  fs.writeFileSync(path.join(p, 'plugin.json'), JSON.stringify(
    baseManifest('offer-good', { permissions: ['offers'], offers: ['offers/win.json'] })));

  // 合法：引用自己用 data.add 声明的物品（发现时放行，合成体里也存在）。
  p = path.join(plugins, 'offer-own');
  fs.mkdirSync(path.join(p, 'data'), { recursive: true });
  fs.mkdirSync(path.join(p, 'offers'), { recursive: true });
  fs.writeFileSync(path.join(p, 'data', 'add.json'), JSON.stringify({
    patch: 1,
    ops: [{
      op: 'add', file: 'items', id: 'item_x_offer_own_thing',
      value: { id: 'item_x_offer_own_thing', effectId: 'effect_test' },
    }],
  }));
  fs.writeFileSync(path.join(p, 'offers', 'cards.json'), JSON.stringify([
    { id: 'o-1', name: 'Own item', desc: 'own', icon: 'item', apply: { item: 'item_x_offer_own_thing' } },
  ]));
  writeOffer(p, 'win.json', {
    offer: 1, id: 'own-win', when: { at: ['battleCheck'] }, windowSec: 10, quorum: 'all',
    slots: 1, options: { source: 'offers/cards.json' },
  });
  fs.writeFileSync(path.join(p, 'plugin.json'), JSON.stringify(baseManifest('offer-own', {
    permissions: ['data.add', 'offers'], data: ['data/add.json'], offers: ['offers/win.json'],
  })));

  // 坏：窗口引用一个不存在的记录。
  p = path.join(plugins, 'offer-bad-ref');
  fs.mkdirSync(p, { recursive: true });
  writeCards(p, [{ id: 'b-1', name: 'Bad', desc: 'bad', icon: 'item', apply: { item: 'item_missing' } }]);
  writeOffer(p, 'win.json', {
    offer: 1, id: 'bad-ref', when: { at: ['prep'] }, windowSec: 10, quorum: 'none',
    slots: 1, options: { source: 'offers/cards.json' },
  });
  fs.writeFileSync(path.join(p, 'plugin.json'), JSON.stringify(
    baseManifest('offer-bad-ref', { permissions: ['offers'], offers: ['offers/win.json'] })));

  // 坏：窗口本身的写法不对（windowSec 超出 0–300）。
  p = path.join(plugins, 'offer-bad-shape');
  fs.mkdirSync(p, { recursive: true });
  writeCards(p, goodCards);
  writeOffer(p, 'win.json', {
    offer: 1, id: 'bad-shape', when: { at: ['prep'] }, windowSec: -1, quorum: 'none',
    slots: 1, options: { source: 'offers/cards.json' },
  });
  fs.writeFileSync(path.join(p, 'plugin.json'), JSON.stringify(
    baseManifest('offer-bad-shape', { permissions: ['offers'], offers: ['offers/win.json'] })));

  // 坏：同一个插件的两个窗口重名（id 是窗口的名字，一个插件里只能出现一次）。
  p = path.join(plugins, 'offer-dup');
  fs.mkdirSync(p, { recursive: true });
  writeCards(p, goodCards);
  for (const name of ['one.json', 'two.json']) {
    writeOffer(p, name, {
      offer: 1, id: 'dup-win', when: { at: ['prep'] }, windowSec: 10, quorum: 'none',
      slots: 1, options: { source: 'offers/cards.json' },
    });
  }
  fs.writeFileSync(path.join(p, 'plugin.json'), JSON.stringify(baseManifest('offer-dup', {
    permissions: ['offers'], offers: ['offers/one.json', 'offers/two.json'],
  })));
}

function makeDiyApp(dir) {
  makeApp(dir);
  // 官方 DIY 占位符：静态授予不能把它绑到玩家的编队上（`isDiy` 且没有 `diyFor`）。
  const dataDir = path.join(dir, 'data');
  fs.writeFileSync(path.join(dataDir, 'chess.json'), JSON.stringify({ chess_diy_slot: { isDiy: true } }));
  fs.rmSync(path.join(dir, 'plugins'), { recursive: true, force: true });
  const p = path.join(dir, 'plugins', 'offer-diy');
  fs.mkdirSync(p, { recursive: true });
  writeCards(p, [{ id: 'd-1', name: 'DIY', desc: 'diy', icon: 'chess', apply: { chess: 'chess_diy_slot' } }]);
  writeOffer(p, 'win.json', {
    offer: 1, id: 'diy-win', when: { at: ['prep'] }, windowSec: 10, quorum: 'none',
    slots: 1, options: { source: 'offers/cards.json' },
  });
  fs.writeFileSync(path.join(p, 'plugin.json'), JSON.stringify(
    baseManifest('offer-diy', { permissions: ['offers'], offers: ['offers/win.json'] })));
}

// ---- 原版期望值 ----
async function jsScan(dir) {
  const { createPluginRegistry } = await import(pathToFileURL(path.join(dir, 'server', 'plugins', 'registry.js')).href);
  const registry = createPluginRegistry({
    publicDir: path.join(dir, 'public'), dataDir: path.join(dir, 'data'),
    packsDir: path.join(dir, 'packs'), pluginsDir: path.join(dir, 'plugins'),
  }, { log: { info() {}, warn() {}, error() {} } });
  registry.refresh(true);
  const loaded = registry.plugins();
  // `[plugins]` 行只列 plugins/ 里的条目（语言包 source = 'i18n'，不在这一行里）。
  const own = loaded.filter((p) => p.source === 'plugins');
  const pluginsLine = own.length
    ? '[plugins] ' + own.map((p) => `${p.id} ${p.manifest.version} (${p.class}, ${p.status})`).join(', ')
    : null;
  return { registry, loaded, pluginsLine, skipped: registry.report().skipped };
}

async function jsContent(dir, registry, ids) {
  const { computeVanillaContent } = await import(pathToFileURL(path.join(dir, 'server', 'plugins', 'identity.js')).href);
  const { createContentSets } = await import(pathToFileURL(path.join(dir, 'server', 'plugins', 'contentSets.js')).href);
  const { createVisualSets } = await import(pathToFileURL(path.join(dir, 'server', 'plugins', 'visualSet.js')).href);
  const { createRoomSets } = await import(pathToFileURL(path.join(dir, 'server', 'plugins', 'roomSets.js')).href);
  const { KITTED_CHARS } = await import(pathToFileURL(path.join(dir, 'server', 'sim', 'content', 'kits', 'index.js')).href);
  const { DATA_SHIM_JS } = await import(pathToFileURL(path.join(dir, 'server', 'http', 'static.js')).href);
  const silent = { info() {}, warn() {}, error() {}, debug() {} };
  const content = computeVanillaContent({
    simDir: path.join(dir, 'server', 'sim'), sharedDir: path.join(dir, 'shared'),
    dataDir: path.join(dir, 'data'), shim: DATA_SHIM_JS, log: { warn() {} },
  });
  const contents = createContentSets({
    registry,
    vanillaData: { config: JSON.parse(fs.readFileSync(path.join(dir, 'data', 'config.json'), 'utf8')) },
    log: silent,
  });
  const resolved = contents.resolve(ids);
  if (!resolved.ok) throw new Error('JS 内容集构建失败: ' + JSON.stringify(resolved));
  const visual = createVisualSets({ registry, log: silent });
  const roomSets = createRoomSets({ registry, visual, contents, policy: null });
  const room = roomSets.resolve(ids, { scope: 'room' });
  if (!room.ok) throw new Error('JS roomSets 失败: ' + JSON.stringify(room));
  return { content, contents, set: resolved.set, room: room.set };
}

// ---- 服务器 ----
function startServer(dir, p) {
  const child = spawn('dotnet', [dll, '--app', dir, '--port', String(p)], { stdio: ['ignore', 'pipe', 'pipe'] });
  const logs = { out: '', err: '' };
  child.stdout.on('data', (d) => { logs.out += String(d); });
  child.stderr.on('data', (d) => { logs.err += String(d); });
  const exited = new Promise((res) => child.on('exit', (code) => res(code)));
  return { child, logs, exited, stop: async () => { try { child.kill(); } catch { /* 已退出 */ } await exited; } };
}

async function waitUp(p) {
  for (let i = 0; i < 160; i++) {
    await sleep(500);
    try { if ((await fetch(`http://127.0.0.1:${p}/healthz`, { cache: 'no-store' })).ok) return true; } catch { /* 还没起来 */ }
  }
  return false;
}

let ridSeq = 0;
class Client {
  constructor() { this.frames = []; this.waiters = []; }
  static async connect(p, name) {
    const c = new Client();
    c.ws = new WebSocket(`ws://127.0.0.1:${p}/ws`);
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
    const deadline = Date.now() + 20000;
    while (Date.now() < deadline) {
      const m = this.frames.find((x) => (x.t === 'ok' || x.t === 'error') && x.rid === rid);
      if (m) return m;
      await sleep(10);
    }
    throw new Error(`request ${msg.t} 超时`);
  }
  close() { try { this.ws.close(); } catch { /* 已关 */ } }
}

makeApp(tempApp);
makeDiyApp(diyApp);
const js = await jsScan(tempApp);
const jsDiy = await jsScan(diyApp);
if (!js.loaded.some((p) => p.id === 'offer-good' && p.offers?.length === 1))
  throw new Error('JS 没读进 offer-good 的窗口: ' + JSON.stringify(js.skipped));

let good = null;
try {
  good = await jsContent(tempApp, js.registry, ['offer-good', 'offer-own']);
  if (!good.set.offers?.length) throw new Error('JS set.offers 为空（夹具没被读进内容集）');
  const { KITTED_CHARS } = await import(pathToFileURL(path.join(tempApp, 'server', 'sim', 'content', 'kits', 'index.js')).href);
  const KITTED = new Set(KITTED_CHARS);
  const extraKitted = Array.isArray(good.room.kitted)
    ? good.room.kitted.filter((id) => typeof id === 'string' && !KITTED.has(id)).slice(0, 200) : [];
  const expected = {
    cs: good.set.cs,
    vanilla: false,
    plugins: good.room.plugins,
    warnings: good.room.warnings,
    bytes: good.room.bytes,
    dataBytes: good.room.dataBytes,
    modes: good.room.modes,
    ...(extraKitted.length ? { kittedExtra: extraKitted } : {}),
    ...(good.room.rules ? { rules: good.room.rules } : {}),
  };
  const srv = startServer(tempApp, port);
  const diySrv = startServer(diyApp, diyPort);
  try {
    check('服务器起来', await waitUp(port), srv.logs.err.slice(-800));
    check('DIY 服务器起来', await waitUp(diyPort), diySrv.logs.err.slice(-800));

    // ① `[plugins]` 行与 JS 相同
    const allLog = srv.logs.out + srv.logs.err;
    check('[plugins] 已加载列表与 JS scanPlugins 逐字相同',
      !!js.pluginsLine && allLog.split(/\r?\n/).includes(js.pluginsLine),
      { got: allLog.split(/\r?\n/).filter((l) => l.startsWith('[plugins]')), js: js.pluginsLine });

    // ② 目录
    const pRes = await fetch(`http://127.0.0.1:${port}/plugins/index.json`, { cache: 'no-store' });
    const expectedIndex = js.registry.pluginIndex({ vanilla: good.content.cs });
    check('/plugins/index.json 与 JS pluginIndex 逐字段相同', canon(await pRes.json()) === canon(expectedIndex));

    // ③ 跳过行与 JS report().skipped 逐字相同
    for (const skip of js.skipped) {
      const line = `[plugins] ${skip.where} skipped: ${skip.problems.join('; ')}`;
      check(`跳过行与 JS 相同：${skip.where}`, allLog.includes(line), { expect: line, problems: skip.problems });
    }
    // ④ 未知字段是告警
    const warnLine = '[plugins] plugins/offer-good/: offers/win.json note: "note" is not a field of an offer (ignored)';
    check('未知字段 ⇒ 告警行（不是问题）', allLog.includes(warnLine), allLog.split(/\r?\n/).filter((l) => l.includes('note')));

    // ⑤ 内容集：合法窗口 + 自声明记录
    const host = await Client.connect(port, 'OffersHost');
    const created = await host.request({ t: 'room.create', mode: 'solo', difficulty: 'NORMAL' });
    const state0 = await host.waitFor('room.state', (s) => s.code);
    check('建房 ok', created.t === 'ok', created);
    const setRes = await host.request({ t: 'room.setPlugins', plugins: [{ id: 'offer-good' }, { id: 'offer-own' }] });
    check('room.setPlugins 两个合法 offer 插件 ⇒ ok', setRes.t === 'ok', setRes);
    if (setRes.t === 'ok') {
      const state1 = await host.waitFor('room.state', (s) => s?.content?.vanilla === false);
      check('room.state.content 与 JS roomSets + lobby 形状逐字段相同',
        canon(state1.content) === canon(expected), { cs: state1.content, js: expected });
      const cs16 = good.set.cs.slice(0, 16);
      const idx = await fetch(`http://127.0.0.1:${port}/cs/${cs16}/index.json`);
      const jsIdx = good.contents.file(cs16, 'index.json');
      check('/cs/<cs16>/index.json 与 JS contentSetFiles 逐字节相同',
        (await idx.text()) === (jsIdx ? jsIdx.body.toString('utf8') : null));
      const cards = await fetch(`http://127.0.0.1:${port}/cs/${cs16}/data/items.json`);
      check('/cs 里带插件改过的 items.json（自声明记录进了内容集）', cards.status === 200, cards.status);
      const cleared = await host.request({ t: 'room.setPlugins', plugins: [] });
      check('空集合 ⇒ 回到 vanilla', cleared.t === 'ok', cleared);
    }
    host.close();
    void state0;

    // DIY 占位符：跳过行与 JS 相同
    const diyLog = diySrv.logs.out + diySrv.logs.err;
    for (const skip of jsDiy.skipped) {
      const line = `[plugins] ${skip.where} skipped: ${skip.problems.join('; ')}`;
      check(`DIY 跳过行与 JS 相同：${skip.where}`, diyLog.includes(line), { expect: line, problems: skip.problems });
    }
    const diyIndex = await (await fetch(`http://127.0.0.1:${diyPort}/plugins/index.json`, { cache: 'no-store' })).json();
    check('DIY 插件没有进目录', !(diyIndex.plugins || []).some((p) => p.id === 'offer-diy'),
      (diyIndex.plugins || []).map((p) => p.id));
  } finally {
    await srv.stop();
    await diySrv.stop();
  }
} finally {
  fs.rmSync(tempApp, { recursive: true, force: true });
  fs.rmSync(diyApp, { recursive: true, force: true });
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
