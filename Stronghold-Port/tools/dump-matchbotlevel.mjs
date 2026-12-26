// tools/dump-matchbotlevel.mjs
//
// server/match/bot.js 的调度中心升级对拍（第 615 批）：diyOpensAt / fundsReserve / levelUp。
// levelUp 是导出的；diyOpensAt / fundsReserve 为私有，从源文件取原始函数体求值。
// 用法：node tools/dump-matchbotlevel.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotlevel.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const U = (p) => pathToFileURL(resolve(UP, p)).href;

const B = await import(U('server/match/bot.js'));
const { GameData } = await import(U('server/match/gamedata.js'));

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'), garrisons: read('garrisons.json'),
}, 'mode_multi_hard');

const SRC = readFileSync(resolve(UP, 'server/match/bot.js'), 'utf8');
const grabFn = (name) => {
  const m = SRC.match(new RegExp('^function ' + name + '\\([^\\n]*\\n?[\\s\\S]*?\\n}', 'm'));
  if (!m) throw new Error('bot.js: function ' + name + ' not found');
  return m[0];
};
const { keepsFunds, commandSkill } = await import(U('server/match/bandCommands.js'));
const { planOf } = await import(U('server/match/aiPlan.js'));
const factory = new Function('keepsFunds', 'commandSkill', 'planOf',
  grabFn('fundsReserve') + '\nreturn { fundsReserve };');
const V = factory(keepsFunds, commandSkill, planOf);
const diyOpensAt = B.diyOpensAt;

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
const p0 = { playerId: 'p0', gd, shop: { level: 1, upgradePrice: 5 }, funds: 0 };

const mkPs = (over = {}) => {
  const ps = {
    playerId: 'p0', alive: true, shop: { level: 1, upgradePrice: 5 }, funds: 0,
    layers: {}, bonds: {}, bandId: null, diyStock: null, deployCap: 8,
    board: new Map(), hand: [], temp: [], gd,
    allChess() { return [...this.board.values(), ...this.hand, ...this.temp].filter((p) => p && p.kind === 'chess'); },
    levelUp() {
      if (ps.shop.level >= gd.maxShopLevel) return { ok: false };
      const price = Math.max(0, ps.shop.upgradePrice);
      if (ps.funds < price) return { ok: false };
      ps.funds -= price;
      ps.shop.level += 1;
      ps.shop.upgradePrice = gd.upgradeBase(ps.shop.level) ?? 0;
      return { ok: true };
    },
    ...over,
  };
  return ps;
};
let uid = 1;
const fill = (ps, n) => {
  for (let i = 0; i < n; i++) ps.hand.push({ kind: 'chess', id: 'chess_char_1_03_a', uid: uid++, items: [] });
  return ps;
};

const state = (ps) => ({
  level: ps.shop.level,
  price: ps.shop.upgradePrice,
  funds: ps.funds,
});

const mFor = (round) => ({ gd, round, alivePlayers: () => [p0] });

// ---- diyOpensAt ---------------------------------------------------------------------------------
{
  const ps = mkPs({
    diyStock: { entries: new Map([
      ['slot_a', { shopLevel: 2, left: 1 }],
      ['slot_b', { shopLevel: 4, left: 0 }],
    ]) },
  });
  put('diyOpen', { at1: diyOpensAt(ps, 1), at2: diyOpensAt(ps, 2), at3: diyOpensAt(ps, 3), at4: diyOpensAt(ps, 4) });
  put('diyNone', { none: diyOpensAt(mkPs(), 2), empty: diyOpensAt(mkPs({ diyStock: { entries: new Map() } }), 2) });
  probes.push({ name: 'diyOpen' });
}

// ---- fundsReserve -------------------------------------------------------------------------------
{
  put('reserve', {
    none: V.fundsReserve({ gd }, mkPs()),
    cannot: V.fundsReserve({ gd }, mkPs({ bandId: 'band_cannot' })),
  });
  probes.push({ name: 'reserve' });
}

// ---- levelUp：各种资金 / 阵容 / 等级 ------------------------------------------------------------
{
  const cases = {
    poor: () => mkPs({ funds: 6 }),
    boardReady: () => fill(mkPs({ funds: 6 }), 8),
    rich: () => fill(mkPs({ funds: 100, shop: { level: 3, upgradePrice: 11 } }), 6),
    priceZero: () => mkPs({ funds: 0, shop: { level: 1, upgradePrice: 0 } }),
    spareYes: () => fill(mkPs({ funds: 18, shop: { level: 4, upgradePrice: 12 } }), 6),
    spareNo: () => fill(mkPs({ funds: 17, shop: { level: 4, upgradePrice: 12 } }), 6),
    diy: () => fill(mkPs({
      funds: 20,
      diyStock: { entries: new Map([['slot_a', { shopLevel: 2, left: 1 }]]) },
    }), 6),
    maxLevel: () => fill(mkPs({ funds: 100, shop: { level: 6, upgradePrice: 0 } }), 8),
  };
  const rounds = { poor: 3, boardReady: 3, rich: 7, priceZero: 3, spareYes: 7, spareNo: 7, diy: 5, maxLevel: 8 };
  const out = {};
  for (const [name, mk] of Object.entries(cases)) {
    const ps = mk();
    uid = 1;
    B.levelUp(mFor(rounds[name]), ps, { spare: name.startsWith('spare') });
    out[name] = state(ps);
  }
  put('levelUp', out);
  probes.push({ name: 'levelUp' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbotlevel: ' + items.length + ' items -> ' + OUT);
