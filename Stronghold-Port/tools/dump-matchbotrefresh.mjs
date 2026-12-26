// tools/dump-matchbotrefresh.mjs
//
// server/match/bot.js 的刷新期望值对拍（第 609 批）：refreshValue。
// refreshValue 在 bot.js 里是模块私有的：这里从源文件取出它的原始函数体求值
// （依赖项 poolFor / mergeNeed / MERGE_HIT / PAIR_HIT 以参数注入）。
// 用法：node tools/dump-matchbotrefresh.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotrefresh.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { GameData } = await import('../reference/app/server/match/gamedata.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'), garrisons: read('garrisons.json'),
}, 'mode_multi_hard');

const SRC = readFileSync(resolve(ROOT, 'reference/app/server/match/bot.js'), 'utf8');
// 0.4 的导出一律写成 `export function` / `export const`。
const grabFn = (name) => {
  const m = SRC.match(new RegExp('^(?:export )?function ' + name + '\\([^\\n]*\\n?[\\s\\S]*?\\n}', 'm'));
  if (!m) throw new Error('bot.js: function ' + name + ' not found');
  return m[0].replace(/^export /, '');
};
const grabConst = (name) => {
  const m = SRC.match(new RegExp('^(?:export )?const ' + name + ' = [^\\n]*;', 'm'));
  if (!m) throw new Error('bot.js: const ' + name + ' not found');
  return m[0].replace(/^export /, '');
};
const mergeNeed = (m, base) => m.gd.mergeCount(base) || 3;
const poolFor = (m, ps) => (ps && typeof ps.mainPool === 'function' ? ps.mainPool() : m.pool);
// refreshValue 在 0.4 多出核心盟约缺口的期望值（coreGap / bandMain / bandRefreshGain）与层数引擎加成
// （engineFor，最终攻势前）。杰西卡 pager 与“盟约不可用”在夹具里不参与（ps 没有 bandId / 阵容），
// 用固定 false 的同名桩保持 bandMain 可用。
const factory = new Function('poolFor', 'mergeNeed',
  [grabConst('MERGE_HIT'), grabConst('PAIR_HIT'), grabConst('ENGINE_BONUS'), grabConst('CORE_HIT'),
    'const PAGER_BOND = "kjeragShip";',
    'function pagerSeat() { return false; }',
    'function botBondUnavailable() { return false; }',
    grabFn('bandMain'), grabFn('bandRefreshGain'), grabFn('coreGap'), grabFn('engineFor'), grabFn('refreshValue'),
  ].join('\n') + '\nreturn refreshValue;');
const refreshValue = factory(poolFor, mergeNeed);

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

const p0 = { playerId: 'p0', shop: { level: 4 }, gd };
// context(m, ps) 里 refreshValue 只读这两项（copies / keep 本身已由第 607 批对拍）
const ctx = {
  copies: new Map([
    ['chess_char_1_03_a', 2], // 差一份合成
    ['chess_char_3_03_a', 1], // keeper 的单张
    ['chess_char_2_04_a', 1], // keeper（focus 成员）
    ['chess_char_5_01_a', 1], // 超过商店等级的底
    ['chess_char_1_12_a', 1], // 池里没有
  ]),
  keep: new Set(['chess_char_3_03_a', 'chess_char_2_04_a']),
  // 0.4 的 coreGap 会读 `owned.counts`（真实 context 一定带 owned）；夹具给一份空的所有权。
  owned: { counts: new Map(), bases: new Set() },
};
const entries = new Map([
  ['chess_char_1_03_a', { left: 5, tier: 1 }],
  ['chess_char_3_03_a', { left: 2, tier: 3 }],
  ['chess_char_2_04_a', { left: 0, tier: 2 }],
  ['chess_char_5_01_a', { left: 5, tier: 5 }],
  ['chess_char_9_99_z', { left: 3, tier: 4 }],
]);
const m = { gd, pool: { entries } };

// ---- value：正常的商店（4 级） ------------------------------------------------------------------
{
  put('value', refreshValue(m, p0, ctx));
  probes.push({ name: 'value' });
}

// ---- highLevel：6 级商店（更多棋子位 + 更多可摸阶级） --------------------------------------------
{
  const p6 = { playerId: 'p6', shop: { level: 6 }, gd };
  put('highLevel', refreshValue(m, p6, ctx));
  probes.push({ name: 'highLevel' });
}

// ---- zero：可摸的副本为 0 ----------------------------------------------------------------------
{
  const zeroEntries = new Map([
    ['chess_char_1_03_a', { left: 0, tier: 1 }],
    ['chess_char_3_03_a', { left: 2, tier: 5 }],
  ]);
  put('zero', refreshValue({ gd, pool: { entries: zeroEntries } }, p0, ctx));
  probes.push({ name: 'zero' });
}

// ---- empty：池是空的 --------------------------------------------------------------------------
{
  put('empty', refreshValue({ gd, pool: { entries: new Map() } }, p0, ctx));
  probes.push({ name: 'empty' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbotrefresh: ' + items.length + ' items -> ' + OUT);
