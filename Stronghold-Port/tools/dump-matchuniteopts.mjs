// tools/dump-matchuniteopts.mjs
//
// server/match/match/unitePhase.js 的 `_uniteOpts`（联防战场 Battle 选项）对拍（第 576 批）。
// 场地矩形 / 种子 / 旗标 / 数值覆盖 / 限伤上限，出怪与帮手输入复用 uniteBattleOpts。
// 用法：node tools/dump-matchuniteopts.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchuniteopts.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const U = await import('../reference/app/server/match/match/unitePhase.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const data = {
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
};
const gd = new GameData(data, 'mode_multi_hard');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Set) return canon([...v].sort());
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const items = [];
const probes = [];
const put = (name, value) => items.push({ name, want: canon(value) });

const mkPs = (pid, board, unitsEnd) => {
  const ps = {
    playerId: pid, seat: 0, alive: true, name: pid,
    board: new Map(board.map((p, i) => ['k' + i, p])),
    layers: {}, bonds: {},
  };
  ps.battleInput = ({ side, colOffset, carry, reached }) => ({ side, colOffset, carry, reached });
  return { ps, r: unitsEnd ? { unitsEnd } : null };
};

const DUAL_STAGE = {
  id: 'stage_dual', size: [45, 60],
  layout: {
    deployRects: {
      bossLeft: [1, 5, 2, 10], bossRight: [1, 5, 10, 18],
      normalLeft: [35, 38, 2, 10], normalRight: [35, 38, 10, 18],
    },
  },
};

const h1 = mkPs('h1',
  [{ kind: 'chess', uid: 1 }, { kind: 'chess', uid: 2 }, { kind: 'token', uid: 3 }],
  [{ uid: 1, alive: true, hpPct: 0.4, sp: 3 }, { uid: 3, alive: true, sp: 2 }, { uid: 2, alive: false }]);
const h2 = mkPs('h2', [{ kind: 'chess', uid: 7 }], null);
const leak1 = { enemyKey: 'enemy_1422_lrsldr', mods: { hpMul: 1.5 }, sourcePlayerId: 'p0' };
const leak2 = { enemyKey: 'enemy_1005_yokai', mods: null, sourcePlayerId: 'p0' };

const plan2 = { helpers: [h1.ps, h2.ps], leakers: [], leaked: [leak1, leak2], notReentered: new Map() };
const plan1 = { helpers: [h1.ps], leakers: [], leaked: [leak1, leak2], notReentered: new Map() };
const planEmpty = { helpers: [], leakers: [], leaked: [], notReentered: new Map() };

const norm = (o) => ({
  seed: o.seed, kind: o.kind, modeId: o.modeId, round: o.round, stageId: o.stageId,
  rect: o.rect, timeLimit: o.timeLimit,
  players: o.players.map((p) => ({
    side: p.side, colOffset: p.colOffset,
    carry: [...p.carry.entries()].sort((a, b) => a[0] - b[0]),
    reached: p.reached,
  })),
  spawns: o.spawns, routes: o.routes, sharedBoss: o.sharedBoss, flags: o.flags,
  fieldId: o.fieldId, enemyOverrides: o.enemyOverrides, waveId: o.waveId,
});

const CASES = [
  { plan: plan2, stageId: null, seed: 12345.25, round: 5,
    results: { h1: h1.r }, wave: { overrides: { enemy_1422_lrsldr: { hpMul: 2 } } } },
  { plan: plan2, stageId: 'stage_dual', seed: 987654321.5, round: 3,
    results: { h1: h1.r }, wave: { overrides: { enemy_1005_yokai: { atk: 1.3 } } } },
  { plan: plan1, stageId: 'stage_dual', seed: 42, round: 6,
    results: {}, wave: { overrides: null } },
  { plan: planEmpty, stageId: null, seed: 7.125, round: 3,
    results: {}, wave: null },
  { plan: plan1, stageId: null, seed: 2026.5, round: 7,
    results: { h1: h1.r }, wave: { overrides: {} } },
];

CASES.forEach((c, i) => {
  const log = [];
  const m = Object.assign(Object.create(U.MatchUnite.prototype), {
    gd, seed: c.seed, round: c.round, modeId: 'mode_multi_hard', stageId: c.stageId,
    lastResults: new Map(Object.entries(c.results || {})),
    wave: c.wave,
    dispatch: (ps, hook, ev) => log.push([ps.playerId, hook, ev.kind, ev.round, ev.spawns.length]),
    // Match.prototype._sanitizeSpawns（combat.js；本仓库的 C# 侧由 MatchCombat.SanitizeSpawns 对拍）
    _sanitizeSpawns(list, ownerPlayerId = null) {
      const out = [];
      for (const s of Array.isArray(list) ? list : []) {
        if (!s || typeof s !== 'object' || typeof s.enemyKey !== 'string' || !this.gd.enemy(s.enemyKey)) continue;
        const spec = { ...s, mods: s.mods && typeof s.mods === 'object' ? { ...s.mods } : {} };
        if (ownerPlayerId && spec.ownerPlayerId == null) spec.ownerPlayerId = ownerPlayerId;
        const coins = spec.bounty && typeof spec.bounty === 'object' ? Math.trunc(Number(spec.bounty.coins) || 0) : 0;
        if (coins > 0 && spec.mods.bountyId == null && spec.mods.bountyCoins == null) spec.mods.bountyCoins = coins;
        out.push(spec);
      }
      return out;
    },
  });
  const opts = m._uniteOpts(c.plan, 120);
  put('opts.' + i, Object.assign(norm(opts), { log }));
  probes.push({
    stageId: c.stageId, seed: c.seed, round: c.round,
    wave: c.wave, helpers: c.plan.helpers.map((p) => p.playerId),
    leaked: c.plan.leaked.map((l) => l.enemyKey),
    results: Object.keys(c.results || {}),
  });
});

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchuniteopts: ' + items.length + ' items -> ' + OUT);
