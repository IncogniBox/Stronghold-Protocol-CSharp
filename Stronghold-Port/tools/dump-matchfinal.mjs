// tools/dump-matchfinal.mjs
//
// server/match/finalAssault.js 的对拍（首领场地落位 / 配对 / 共享血池 / 隐秘核心资格 / 接管池）。
// 真实 config.json + bosses.json；官方布局与一张左右两半的 45×60 夹具。
// 用法：node tools/dump-matchfinal.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchfinal.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const F = await import('../reference/app/server/match/finalAssault.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
const { createRng } = await import('../reference/app/server/sim/rng.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (typeof v === 'function') return '"fn"';
  if (v instanceof Map) return canon([...v.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)));
  if (v instanceof Set) return canon([...v].sort());
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])) + '}';
};
const got = {};
const put = (name, value) => { got[name] = canon(value); };

const config = read('config.json');
const bosses = read('bosses.json');
const gd = new GameData({ config, bosses }, 'mode_multi_hard');
const gdSolo = new GameData({ config, bosses }, 'mode_single_funny');
const gdSoloHard = new GameData({ config, bosses }, 'mode_single_hard');

const DUAL_STAGE = {
  id: 'stage_dual', size: [45, 60],
  layout: {
    deployRects: {
      bossLeft: [1, 5, 2, 10], bossRight: [1, 5, 10, 18],
      normalLeft: [35, 38, 2, 10], normalRight: [35, 38, 10, 18],
    },
  },
};

put('consts', F.BOSS_HIT_STEPS);
put('bossFieldPlacement', [
  ...[7, 9, 10, 12].flatMap((row) => [2, 6, 17].flatMap((col) =>
    ['L', 'R'].flatMap((side) => ['RIGHT', 'UP', 'LEFT'].map((dir) => [side, row, col, dir]))))
    .map(([side, row, col, dir]) => F.bossFieldPlacement(side, row, col, dir)),
]);

const mk = (seat, alive = true) => ({ playerId: 'p' + seat, seat, alive });
{
  const alive6 = [0, 1, 2, 3, 4, 5].map((s) => mk(s));
  put('pairPlayers', [
    F.pairPlayers(alive6, createRng(11)).map((g) => g.map((p) => p.playerId)),
    F.pairPlayers(alive6, createRng(12)).map((g) => g.map((p) => p.playerId)),
    F.pairPlayers([alive6[0]], createRng(13)).map((g) => g.map((p) => p.playerId)),
    F.pairPlayers([alive6[0], alive6[1], alive6[2]], createRng(14)).map((g) => g.map((p) => p.playerId)),
    F.pairPlayers([alive6[0], alive6[2], alive6[3], alive6[5]], createRng(15),
      [['p0', 'p1'], ['p2', 'p3'], ['p4', 'p5']]).map((g) => g.map((p) => p.playerId)),
    F.pairPlayers([alive6[4], alive6[5], alive6[0]], createRng(16),
      [['p1', 'p2'], ['p4', 'p5']]).map((g) => g.map((p) => p.playerId)),
  ]);
}
put('bossPoolHp', [
  ...['boss_1', 'boss_5', 'boss_8', 'nope'].flatMap((id) =>
    [1, 2, 4, 8].map((n) => [id, gd.difficulty, n, F.bossPoolHp(gd, id, n)])),
  ['FUNNY', 'NORMAL', 'HARD', 'ABYSS'].map((d) => {
    const g = new GameData({ config, bosses }, 'mode_multi_' + d.toLowerCase());
    return [d, F.bossPoolHp(g, 'boss_1', 4)];
  }),
  F.bossPoolHp(gdSolo, 'boss_1', 4),
]);
put('bossPoolShare', [
  [1, 2, 4, 8].map((n) => gd.bossPoolShare(n)),
  gdSolo.bossPoolShare(4),
]);
{
  const log = [];
  const pool = new F.SharedBossPool(1000, { onHit: (pid, d) => log.push([pid, d]) });
  const out = [];
  out.push(pool.hp, pool.maxHp);
  out.push(pool.damage('p1', 100));
  out.push(pool.damage('p2', 200));
  out.push(pool.damage('p1', 800));
  out.push(pool.damage('p3', 5));
  out.push(pool.hp);
  out.push([...pool.byPlayer.entries()].sort());
  out.push(log);
  put('sharedPool', out);
}
put('hiddenEligible', [
  [350, 2], [351, 2], [1200, 2], [1201, 2], [5000, 1], [5000, 2], [120, 2],
].map(([layers, lp]) => F.hiddenEligible(gd, { layerSum: layers, teamLp: lp })));
put('hiddenEligible.solo', [
  [350, 2], [351, 2], [349, 2],
].map(([layers, lp]) => F.hiddenEligible(gdSoloHard, { layerSum: layers, teamLp: lp })));
put('hiddenEligible.funny', F.hiddenEligible(new GameData({ config, bosses }, 'mode_multi_funny'),
  { layerSum: 5000, teamLp: 5 }));
{
  const pool = new F.SharedBossPool(1000);
  const credits = [];
  const cp = new F.CreditPool(pool, { acked: 300, ackedBy: { p1: 300 }, onCredit: (pid, d) => credits.push([pid, d]) });
  const out = [cp.hp, cp.maxHp];
  out.push(cp.damage('p1', 100));
  out.push(cp.damage('p1', 300));
  out.push(cp.damage('p1', 400));
  out.push(cp.damage('p1', 900));
  out.push(pool.hp, [...pool.byPlayer.entries()].sort(), credits);
  put('creditPool', out);
}

writeFileSync(OUT, JSON.stringify({ items: Object.entries(got).map(([name, want]) => ({ name, want })) }, null, 1));
console.log('matchfinal: ' + Object.keys(got).length + ' items -> ' + OUT);
