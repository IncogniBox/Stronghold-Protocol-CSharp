// tools/dump-matchpool.mjs
//
// server/match/pool.js（共享棋子池 / 装备库存 / 本局禁用 / 装备偏向）的逐项对拍基线。
// gamedata.js 尚未移植，所以这里用一份固定的假 gd（与 MatchPoolParity.cs 里的同名实现逐项对应）。
// 用法：node tools/dump-matchpool.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchpool.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const P = await import('../reference/app/server/match/pool.js');
const { createRng } = await import('../reference/app/server/sim/rng.js');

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
  if (v instanceof Set) return canon([...v].sort());
  if (v instanceof Map) return canon([...v.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)));
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

// ---- 假 gd ------------------------------------------------------------------------------------------------------------
const BONDS = {
  b1: { weight: 10, isCore: true },
  b2: { weight: 8, isCore: true },
  b3: { weight: 6, isCore: true },
  b4: { weight: 4, isCore: false },
  b5: { weight: 2, isCore: false },
  b6: { weight: 0, isCore: false },
  bStatic: { weight: 10, isCore: true },
};
const CHESS = {
  c1: { bonds: ['b1'] }, c2: { bonds: ['b2', 'b4'] }, c3: { bonds: ['b3'] },
  c4: { bonds: ['b5'] }, c5: { bonds: ['b1', 'bStatic'] }, c6: { bonds: [] },
  c7: { bonds: ['bStatic'] }, c8: { bonds: ['b6'] }, hidden: { bonds: ['b1'] },
};
const COPIES = { c1: 6, c2: 4, c3: 3, c4: 2, c5: 1, c6: 2, c7: 2, c8: 2 };
const TIERS = { c1: 1, c2: 2, c3: 3, c4: 4, c5: 5, c6: 2, c7: 3, c8: 6 };
const ITEMS = {
  i1: { giveBondId: 'b1' }, i2: { giveBondId: 'b2' }, i3: {}, i4: { giveBondId: 'b4' },
};
const ITEM_POOL = { i1: 3, i2: 2, i3: 5, i4: null };
const ITEM_TIERS = { 1: ['i1', 'i2', 'i3'], 2: ['i2', 'i4'], 3: ['i4'], 4: [], 5: [], 6: [] };

const GD = {
  difficulty: 3,
  modeInactiveBonds: new Set(['bStatic']),
  bondIds: ['b1', 'b2', 'b3', 'b4', 'b5', 'b6', 'bStatic'],
  bans: () => ({ core: 1, addon: 1 }),
  bond: (id) => BONDS[id],
  regulationBondDraw: false,
  bondsExclude(rec, off) {
    const bonds = Array.isArray(rec?.bonds) ? rec.bonds : [];
    return bonds.length > 0 && bonds.every((b) => off.has(b));
  },
  visibleChess: ['c1', 'c2', 'c3', 'c4', 'c5', 'c6', 'c7', 'c8'],
  chess: (id) => CHESS[id],
  poolCopies: (id) => COPIES[id] ?? 0,
  tierOf: (id) => TIERS[id] ?? 1,
  shopItemsByTier: ITEM_TIERS,
  item: (id) => ITEMS[id],
  itemPoolCopies: (id) => (ITEM_POOL[GD.baseIdOf(id)] ?? null),
  isGolden: (id) => id.endsWith('_b'),
  baseIdOf: (id) => (typeof id === 'string' ? id.replace(/_[ab]$/, '') : id),
};

const got = {};
const put = (name, value) => { got[name] = canon(value); };

// ---- drawDisabledBonds ------------------------------------------------------------------------------------------------
const draw = (seed) => P.drawDisabledBonds(GD, createRng(seed));
for (const seed of [1, 7, 42]) {
  const d = draw(seed);
  put(`bans.${seed}`, d);
}

// ---- SharedPool ------------------------------------------------------------------------------------------------------
const mk = () => new P.SharedPool(GD, { banned: ['c8'] });
const pool = mk();
put('pool.banned', pool.banned);
put('pool.has', ['c1', 'c5', 'c8', 'zz'].map((id) => pool.has(id)));
put('pool.cap', ['c1', 'c2', 'c5', 'c8'].map((id) => pool.cap(id)));
put('pool.left0', ['c1', 'c2', 'c5'].map((id) => pool.left(id)));
put('pool.take', [pool.take('c1', 2), pool.take('c2', 9), pool.take('c5', 2), pool.take('c8'), pool.take('c1', 0)]);
put('pool.left1', ['c1', 'c2', 'c5'].map((id) => pool.left(id)));
put('pool.takeOverdraw', [pool.take('c1', 9, { overdraw: true }), pool.left('c1')]);
put('pool.give', [pool.give('c1', 99), pool.give('c5', 1), pool.give('zz', 1), pool.left('c1'), pool.left('c5')]);
put('pool.snapshot', pool.snapshot());
put('pool.totalLeft', pool.totalLeft());
put('pool.tierShares', pool.tierShares(6));
put('pool.tierShares3', pool.tierShares(3));

const fresh = () => new P.SharedPool(GD);
for (const seed of [1, 7, 42]) {
  const p = fresh();
  put(`pool.roll.${seed}`, [p.roll(createRng(seed)), p.roll(createRng(seed), { maxTier: 3 })]);
}
{
  const p = fresh();
  const rng = createRng(3);
  put('pool.roll.tier', p.roll(rng, { tier: 3 }));
  put('pool.roll.filter', p.roll(createRng(4), { filter: (id) => id !== 'c1' }));
  put('pool.roll.extra', p.roll(createRng(5), { extra: [['x1', { left: 100, tier: 2 }]] }));
  put('pool.roll.ignore', p.roll(createRng(7), { ignoreCounts: true }));
}
{
  const p = new P.SharedPool(GD);
  p.take('c1', 6); p.take('c2', 4);
  put('pool.roll.empty', p.roll(createRng(1)));
}

// ---- rollItem --------------------------------------------------------------------------------------------------------
const stock = { canGain: (id) => id !== 'i3', pick: (rng, list) => list[Math.floor(rng() * list.length)] };
for (const seed of [1, 7, 42]) {
  const p = fresh();
  put(`item.roll.${seed}`, [p.rollItem(createRng(seed), 6), p.rollItem(createRng(seed), 6, stock)]);
}
{
  const p = fresh();
  const bias = new Set(['b1']);
  put('item.bias', p.rollItem(createRng(2), 6, null, bias));
  put('item.biasEmpty', p.rollItem(createRng(2), 6, null, new Set()));
  put('item.biasStock', p.rollItem(createRng(2), 6, stock, new Set(['b4'])));
}

// ---- SharedItemPool --------------------------------------------------------------------------------------------------
const players = () => [
  {
    hand: [{ kind: 'item', id: 'i1_b' }, { kind: 'chess', id: 'c1' }],
    temp: [{ kind: 'item', id: 'i2' }],
    board: new Map([['10,4', { kind: 'chess', items: [{ id: 'i1' }] }]]),
  },
  {
    hand: [{ kind: 'item', id: 'i4' }],
    temp: [],
    board: new Map([['9,2', { kind: 'item', id: 'i2_b' }]]),
  },
];
const ipool = new P.SharedItemPool(GD, players);
put('stock.held', ['i1', 'i2', 'i3', 'i4'].map((id) => ipool.held(id)));
put('stock.cap', ['i1', 'i2', 'i3', 'i4'].map((id) => ipool.cap(id)));
put('stock.need', ['i1', 'i2_b'].map((id) => ipool.need(id)));
put('stock.rawLeft', ['i1', 'i2', 'i3', 'i4'].map((id) => ipool.rawLeft(id)));
put('stock.left', ['i1', 'i2', 'i3', 'i4'].map((id) => ipool.left(id)));
put('stock.canGain', ['i1', 'i2', 'i3', 'i4'].map((id) => ipool.canGain(id)));
put('stock.owe', [ipool.owe('i1', 2), ipool.owe('i1_b', 1), ipool.owe('i3', 5), ipool.owe('i1', 0)]);
put('stock.debt', ['i1', 'i3'].map((id) => ipool.debtOf(id)));
put('stock.repay', [ipool.repay('i1', 10), ipool.repay('i1', 1), ipool.repay('i3', 1)]);
put('stock.debt2', ['i1', 'i3'].map((id) => ipool.debtOf(id)));
for (const seed of [1, 7]) {
  put(`stock.pick.${seed}`, ipool.pick(createRng(seed), ['i1', 'i2', 'i3', 'i2'], null));
}
put('stock.pickWeight', ipool.pick(createRng(3), ['i1', 'i2'], new Map([['i1', 10], ['i2', 0]])));
put('stock.pickEmpty', ipool.pick(createRng(4), []));

writeFileSync(OUT, JSON.stringify({ items: Object.keys(got).sort().map((name) => ({ name, want: got[name] })) }, null, 1));
console.log('wrote', OUT, Object.keys(got).length, 'items');
