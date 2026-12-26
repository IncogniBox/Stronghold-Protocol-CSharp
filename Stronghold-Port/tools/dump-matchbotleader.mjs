// tools/dump-matchbotleader.mjs
//
// 上游 0.4 `server/match/bot.js` §37.33 首领链条 / §37.74 闪烁首领停手方案对拍：
//   leaderChainPlan / leaderHoldPlansSteps 的落点与朝向（合成首领波次 + 固定阵容）。
// 数据仍用 reference/app/data。用法：node tools/dump-matchbotleader.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotleader.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const U = (p) => pathToFileURL(resolve(UP, p)).href;

const B = await import(U('server/match/bot.js'));
const { GameData } = await import(U('server/match/gamedata.js'));
const Board = await import(U('server/match/board.js'));

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'), garrisons: read('garrisons.json'),
}, 'mode_multi_hard');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  if (v instanceof Map) return canon(Object.fromEntries(v));
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const items = [];
const put = (name, value) => items.push({ name, want: canon(value) });
const planState = (plan) => (plan ? {
  entries: Object.fromEntries(plan),
  dirs: Object.fromEntries(plan.dirs),
} : null);

const pts = (...xs) => {
  const out = [];
  for (let i = 0; i + 1 < xs.length; i += 2) out.push([xs[i], xs[i + 1]]);
  return out;
};

// 首领场：路线在场地坐标（板面行 = 场地行 + 7），折返路线上有一个死路（10,5）
const route = {
  start: [5, 5], end: [2, 5], checkpoints: [[4, 5], [3, 5]], motion: 'WALK',
  steps: [{ t: 'patrol' }],
};
const stage = {
  groundPaths: { '5,5->2,5': pts(5, 5, 4, 5, 3, 5, 4, 5, 5, 5) },
  devices: [],
};
const boss = (enemyKey) => ({
  side: 'L',
  wave: {
    templateId: 'w_boss',
    routes: [route],
    spawns: [{ enemyKey, count: 1, routeIndex: 0, tag: 'boss', actionIndex: 0, mods: {} }],
  },
});

let seed = 12345;
const rngBots = () => {
  seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
  return seed / 4294967296;
};
const mkHost = (enemyKey) => ({
  gd, round: gd.bossRound, wave: null, stage, stageId: 's_test', rngBots,
  _botPath: null, _botPathBody: null,
  bossGroupOf() { return boss(enemyKey); },
  normalSideOf() { return null; },
  deployFieldOf() { return null; },
});
const p0 = {
  playerId: 'p0', gd, board: new Map(), hand: [], temp: [], shop: { level: 4 },
  loadoutFor: () => null, fieldRecord: (r) => r,
  deployMap: () => Board.buildDeployMap(null),
};
const piece = (kind, id, uid) => ({ kind, id, uid, items: [] });
const chosen = [
  piece('chess', 'chess_char_1_03_a', 7),  // 远程
  piece('chess', 'chess_char_3_03_a', 3),  // 近战阻挡
  piece('token', 'token_10015_dusk_drgn', 5),
  piece('chess', 'chess_char_1_06_a', 1),  // 远程
  piece('chess', 'chess_char_1_02_a', 9),  // 近战阻挡
];

// ---- leaderChainPlan：首领链条（卢西恩） -------------------------------------------------------
{
  seed = 12345;
  const m = mkHost('enemy_2016_csphtm');
  const base = B.planLayout(m, p0, chosen);
  put('chain.base', planState(base));
  put('chain.plan', planState(B.leaderChainPlan(m, p0, chosen, base)));
}

// ---- leaderHoldPlansSteps：密排 / 隔一格两份停手方案 ------------------------------------------
{
  seed = 12345;
  const m = mkHost('enemy_2016_csphtm');
  put('hold.plans', B.runSteps(B.leaderHoldPlansSteps(m, p0, chosen)).map(planState));
}

// ---- 门槛：非首领回合 / 不走动的首领 ⇒ null / 空 -----------------------------------------------
{
  seed = 12345;
  const m = mkHost('enemy_2016_csphtm');
  put('gates.chainOffRound', planState(B.leaderChainPlan({ ...m, round: 1 }, p0, chosen,
    B.planLayout({ ...m, round: 1 }, p0, chosen))));
  put('gates.holdOffRound', B.runSteps(B.leaderHoldPlansSteps({ ...m, round: 1 }, p0, chosen)).length);
  // 没有 blink 的普通首领：链条仍在，停手方案为空
  const plain = mkHost('enemy_1000_gopro_2');
  seed = 12345;
  const plainBase = B.planLayout(plain, p0, chosen);
  put('gates.chainPlain', planState(B.leaderChainPlan(plain, p0, chosen, plainBase)));
  put('gates.holdPlain', B.runSteps(B.leaderHoldPlansSteps(plain, p0, chosen)).length);
}

// ---- bossGroundPath：真实 stage.rows + 障碍（栅栏 / 箱）上的巡逻路径 ------------------------
{
  const stages = read('stages.json');
  const real = stages[Object.keys(stages).sort()[0]];
  const stage2 = {
    rows: real.rows, tiles: real.tiles, legend: real.tiles, groundPaths: {},
    devices: [
      { role: 'crate', active: true, pos: [4, 10] },
      { role: 'crate', active: true, pos: [4, 11] },
    ],
  };
  const route2 = { start: [5, 10], end: [5, 10], checkpoints: [[2, 10]], motion: 'WALK' };
  const boss2 = {
    side: 'L',
    wave: {
      templateId: 'w_boss',
      routes: [route2],
      spawns: [{ enemyKey: 'enemy_2016_csphtm', count: 1, routeIndex: 0, tag: 'boss', actionIndex: 0, mods: {} }],
    },
  };
  const mk = () => ({
    gd, round: gd.bossRound, wave: null, stage: stage2, stageId: 's_real', rngBots,
    _botPath: null, _botPathBody: null,
    bossGroupOf() { return boss2; },
    normalSideOf() { return null; },
    deployFieldOf() { return null; },
  });
  seed = 12345;
  const m = mk();
  const model = B.fieldModel(m, p0);
  put('path.model', {
    routes: model.routes.map((r) => ({ n: r.n, fly: r.fly, tiles: r.tiles, dwell: r.dwell, lead: !!r.lead })),
    lead: model.lead ? [...model.lead.tiles].sort() : null,
  });
  seed = 12345;
  const base = B.planLayout(m, p0, chosen);
  put('path.chain', planState(B.leaderChainPlan(m, p0, chosen, base)));
  put('path.hold', B.runSteps(B.leaderHoldPlansSteps(m, p0, chosen)).map(planState));
}

writeFileSync(OUT, JSON.stringify({ items, probes: [] }, null, 1));
console.log('matchbotleader: ' + items.length + ' items -> ' + OUT);
