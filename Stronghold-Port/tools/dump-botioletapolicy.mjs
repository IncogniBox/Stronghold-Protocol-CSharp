// tools/dump-botioletapolicy.mjs
//
// 上游 0.4 `server/match/botIoletaPolicy.js` 的策略对拍：计划 / 目标 / 核心 / 可搜目标 / 买分加成 / 升级资格。
// 用法：node tools/dump-botioletapolicy.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/botioletapolicy.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const U = (p) => pathToFileURL(resolve(UP, p)).href;

const P = await import(U('server/match/botIoletaPolicy.js'));
const { GameData } = await import(U('server/match/gamedata.js'));
const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'),
}, 'mode_multi_hard');

const buf = new ArrayBuffer(8), f64 = new Float64Array(buf), u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()]);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

let uid = 0;
const piece = (id) => ({ kind: 'chess', id, uid: ++uid, items: [] });
const mkPs = (over = {}) => {
  const ps = {
    bandId: 'band_ioleta', gd, m: { rules: null }, board: new Map(), hand: [],
    shop: { level: 1, upgradePrice: 3, slots: [] }, offers: [], layers: {}, bondCountBonus: {},
    removedBonds: null, botStrategyState: null, deployCap: 8, funds: 50,
    allChess() {
      return [...this.board.values(), ...this.hand].filter((p) => p && p.kind === 'chess');
    },
    poolOf() { return { left: (base) => (over.stock && over.stock[base] != null ? over.stock[base] : 3) }; },
    ...over,
  };
  ps.gd = gd;
  return ps;
};

const firstWith = (bond) => gd.visibleChess.find((id) => (gd.chess(id)?.bonds || []).includes(bond)) || null;

const FIX = [];
// 1) 空手起步
FIX.push({ name: 'fresh', ps: mkPs() });
// 2) 已有的核心成员 + 可见目标
{
  const ps = mkPs({ shop: { level: 2, upgradePrice: 3, slots: [] } });
  for (const id of ['chess_char_1_06_a', 'chess_char_1_13_a', 'chess_char_1_09_a']) {
    if (gd.chess(id)) ps.board.set('10,4', piece(id));
  }
  const vis = firstWith('steadShip');
  if (vis) ps.shop.slots = [{ kind: 'chess', id: vis, basePrice: 2, sold: false }];
  FIX.push({ name: 'partial', ps });
}
// 3) 备选盟约（奥术 / 迅捷）
{
  const ps = mkPs({ shop: { level: 3, upgradePrice: 4, slots: [] } });
  const alt = firstWith('arcaneShip') || firstWith('swiftShip');
  if (alt) ps.board.set('10,4', piece(alt));
  ps.layers = { arcaneShip: 12 };
  FIX.push({ name: 'fallback', ps });
}
// 4) 高层 / 有精英
{
  const ps = mkPs({ shop: { level: 4, upgradePrice: 5, slots: [] } });
  const elite = gd.visibleChess.find((id) => id.endsWith('_b') && gd.chess(id));
  if (elite) ps.board.set('10,4', piece(elite));
  ps.layers = { deputShip: 20, steadShip: 8 };
  FIX.push({ name: 'elite', ps });
}

const planView = (p) => (p ? {
  framework: p.framework, fallback: p.fallback, goals: p.goals,
  targets: p.targets, round: p.round,
} : null);

const checks = [];
for (const f of FIX) {
  const plan = P.refreshIoletaPlan({ round: f.ps.shop.level + 3, gd, disabledBonds: [] }, f.ps);
  const probeIds = ['chess_char_1_06_a', 'chess_char_1_13_a', 'chess_char_1_09_a',
    'chess_char_1_02_a', 'chess_char_3_16_a', 'chess_char_3_05_a'].filter((id) => gd.chess(id));
  const m = { round: plan ? plan.round : 5, gd, disabledBonds: [] };
  checks.push({
    name: f.name,
    out: canon({
      plan: planView(P.ioletaPlan(m, f.ps)),
      enabled: !!P.ioletaEnabled(m, f.ps),
      targets: probeIds.map((id) => P.ioletaTarget(m, f.ps, id)),
      core: probeIds.map((id) => P.ioletaCore(m, f.ps, id)),
      search: P.ioletaSearchTargets(m, f.ps).map((t) => t.base),
      bonus: probeIds.map((id) => P.ioletaBuyBonus(m, f.ps, id,
        { copies: new Map(), owned: { counts: new Map() } })),
      canLevel: P.ioletaCanLevel(m, f.ps),
    }),
    spec: { name: f.name },
  });
}

writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'checks', checks.length);
