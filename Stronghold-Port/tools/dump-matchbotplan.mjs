// tools/dump-matchbotplan.mjs
//
// server/match/bot.js 的布阵规划对拍（第 610 批）：planLayout（Layout 暴露模型 + supportedContact）。
// 用法：node tools/dump-matchbotplan.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotplan.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const B = await import('../reference/app/server/match/bot.js');
const Board = await import('../reference/app/server/match/board.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'), garrisons: read('garrisons.json'),
}, 'mode_multi_hard');

const GROUND = 'enemy_1000_gopro_2';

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
const probes = [];
const put = (name, value) => items.push({ name, want: canon(value) });

// planDir 是模块私有的：取源码里那一行求值
const SRC = readFileSync(resolve(ROOT, 'reference/app/server/match/bot.js'), 'utf8');
const planDirSrc = SRC.match(/^const planDir = [^\n]*;$/m);
if (!planDirSrc) throw new Error('bot.js: const planDir not found');
const planDir = new Function(planDirSrc[0] + '\nreturn planDir;')();

const wave = {
  templateId: 'w_test',
  routes: [{ start: [12, 5], end: [9, 5], checkpoints: [], motion: 'WALK' }],
  spawns: [{ enemyKey: GROUND, count: 2, routeIndex: 0, tag: null, actionIndex: 0, mods: {} }],
};
const stage = { groundPaths: { '12,5->9,5': [[12, 5], [11, 5], [10, 5], [9, 5]] }, devices: [] };

// 确定性抽签（与 C# 侧同一个 LCG）；每格一次
let seed = 12345;
const resetRng = () => { seed = 12345; };
const rngBots = () => {
  seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
  return seed / 4294967296;
};

const m = {
  gd, round: 7, wave, stage, stageId: 's_test', _botPath: null, rngBots,
  bossGroupOf() { return null; },
  normalSideOf() { return null; },
  deployFieldOf() { return null; },
};

const p0 = {
  playerId: 'p0', gd, board: new Map(), hand: [], temp: [], shop: { level: 4 },
  loadoutFor: () => null, fieldRecord: (r) => r,
  deployMap: () => Board.buildDeployMap(null),
};

const pieces = [
  { kind: 'chess', id: 'chess_char_1_03_a', uid: 7, items: [] },   // 远程 arts chain
  { kind: 'chess', id: 'chess_char_3_03_a', uid: 3, items: [] },   // 近战阻挡（3 格范围）
  { kind: 'token', id: 'token_10015_dusk_drgn', uid: 5, items: [] }, // 召唤物
  { kind: 'chess', id: 'chess_char_1_06_a', uid: 1, items: [] },   // 远程 arts
  { kind: 'chess', id: 'chess_char_1_02_a', uid: 9, items: [] },   // 单格阻挡者（修守卫分支）
];

const state = (plan) => ({
  entries: Object.fromEntries(plan),
  dirs: Object.fromEntries(plan.dirs),
});

// ---- default：空棋盘（测试的开阔布阵图） -------------------------------------------------------
{
  resetRng();
  put('default', state(B.planLayout(m, p0, pieces)));
  probes.push({ name: 'default' });
}

// ---- occupied：先占掉一格（12,5） --------------------------------------------------------------
{
  resetRng();
  put('occupied', state(B.planLayout(m, p0, pieces, B.LAYOUT_PARAMS, { occupied: new Set(['12,5']) })));
  probes.push({ name: 'occupied' });
}

// ---- variant：排练的第二个模型（spread 3 / secondHold 0.2） -------------------------------------
{
  resetRng();
  // botPrep 里排练用的是 `{ ...LAYOUT_PARAMS, ...variant }`
  const params = { ...B.LAYOUT_PARAMS, ...B.REHEARSAL_VARIANTS[1] };
  put('variant', state(B.planLayout(m, p0, pieces, params)));
  probes.push({ name: 'variant' });
}

// ---- planDir：规划里的朝向（没有的 uid ⇒ RIGHT） ------------------------------------------------
{
  resetRng();
  const plan = B.planLayout(m, p0, pieces);
  put('planDir', {
    planned: [...plan.dirs.entries()].map(([uid, dir]) => [uid, planDir(plan, uid)]),
    missing: planDir(plan, 999),
    noPlan: planDir(null, 7),
  });
  probes.push({ name: 'planDir' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbotplan: ' + items.length + ' items -> ' + OUT);
