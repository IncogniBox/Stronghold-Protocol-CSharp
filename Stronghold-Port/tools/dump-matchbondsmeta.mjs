// tools/dump-matchbondsmeta.mjs
//
// server/match/bondsMeta.js 的对拍（pieceBonds / computeBonds / offBondCounts / bondList / bondsWithGains / 快照）。
// 用法：node tools/dump-matchbondsmeta.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbondsmeta.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const B = await import('../reference/app/server/match/bondsMeta.js');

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

const got = {};
const put = (name, value) => { got[name] = canon(value); };

// ---- 假数据 -----------------------------------------------------------------------------------------------------------
const BONDS = {
  bBoard: { isCore: true, thresholds: [2, 4] },
  bDeck: { countMode: 'BOARD_AND_DECK', thresholds: [1, 2] },
  bGolden: { countMode: 'BOARD_ALL_CHESS', thresholds: [1] },
  bGoldTpl: { thresholdTemplate: 'count_threshold_upward_golden', thresholds: [1] },
  maniShip: { isCore: true, thresholds: [1] },
  deputShip: { thresholds: [1, 2] },
  soloShip: { thresholdTemplate: 'count_threshold_downward', thresholds: [1], maxCount: 2 },
  traitBond: { thresholds: [1] },
  morphBond: { thresholds: [1] },
  inactiveB: { thresholds: [1] },
};
const BOND_IDS = ['bBoard', 'bDeck', 'bGolden', 'bGoldTpl', 'maniShip', 'deputShip', 'soloShip', 'traitBond', 'morphBond', 'inactiveB'];
const CHESS = {
  c1: { bonds: ['bBoard', 'bDeck', 'soloShip'] },
  c1_b: { isGolden: true, bonds: ['bBoard'] },
  c2: { bonds: ['bDeck', 'bBoard'] },
  c3: { bonds: ['deputShip'], trait: { grantsBonds: ['traitBond'] } },
  c4: { bonds: ['inactiveB'] },
  c5: { bonds: ['maniShip', 'bBoard'] },
  c6: { bonds: [] },
};
const ITEMS = { ic: { canGiveBond: true }, ig: { giveBondId: 'morphBond' } };
const GD = {
  bondIds: BOND_IDS,
  modeInactiveBonds: new Set(['inactiveB']),
  bond: (id) => BONDS[id] ?? null,
  chess: (id) => CHESS[id],
  item: (id) => ITEMS[id],
  baseIdOf: (id) => (typeof id === 'string' ? id.replace(/_[ab]$/, '') : id),
  isGolden: (id) => typeof id === 'string' && id.endsWith('_b'),
  morphPairing: 'official',
};

const piece = (uid, id, items = []) => ({ uid, kind: 'chess', id, items });
const ps = {
  m: { rules: undefined },
  board: new Map(),
  hand: [],
  layers: { bBoard: 3, bDeck: 1, maniShip: 2 },
  bondCountBonus: { deputShip: 1 },
};
ps.board.set('10,1', piece(1, 'c1'));
ps.board.set('10,2', piece(2, 'c1_b'));
ps.board.set('10,3', piece(3, 'c2'));
ps.board.set('10,4', piece(4, 'c3'));
ps.board.set('10,5', piece(5, 'c4'));
ps.board.set('11,1', piece(6, 'c5'));
ps.hand = [piece(7, 'c2'), piece(8, 'c3'), null];

// ---- pieceBonds ------------------------------------------------------------------------------------------------------
{
  const c6 = piece(9, 'c6', [{ id: 'ic' }, { id: 'ig' }]);
  put('piece.plain', B.pieceBonds(GD, piece(1, 'c1')));
  put('piece.trait', B.pieceBonds(GD, piece(4, 'c3')));
  put('piece.morphOfficial', B.pieceBonds(GD, c6));
  put('piece.morphPlus', B.pieceBonds(GD, c6, { morphPairing: 'plus' }));
  put('piece.singleCarrier', B.pieceBonds(GD, piece(10, 'c6', [{ id: 'ic' }])));
  put('piece.extraGrants', B.pieceBonds(GD, { uid: 11, kind: 'chess', id: 'c6', items: [], meta: { data: { bondGrants: ['traitBond', 'zz'] } } }));
}

// ---- computeBonds / 调和 / 助力 / 独行 -------------------------------------------------------------------------------
{
  const bonds = B.computeBonds(GD, ps);
  put('compute.all', bonds);
  put('compute.activatedLayers', B.activatedLayers(bonds));
  put('compute.thresholds', B.thresholdsOf(BONDS.bBoard));
  put('compute.thresholdsFallback', [B.thresholdsOf({ activeCount: 3 }), B.thresholdsOf({})]);
  put('compute.tier', [B.tierFor(BONDS.bBoard, 1), B.tierFor(BONDS.bBoard, 3), B.tierFor(BONDS.soloShip, 3)]);
}

// ---- 关闭的盟约（offBondCounts）--------------------------------------------------------------------------------------
{
  put('off.counts', B.offBondCounts(GD, ps));
  put('off.none', B.offBondCounts({ ...GD, modeInactiveBonds: new Set() }, ps));
}

// ---- bondList --------------------------------------------------------------------------------------------------------
{
  const bonds = B.computeBonds(GD, ps);
  const off = B.offBondCounts(GD, ps);
  put('list.basic', B.bondList(GD, bonds));
  put('list.full', B.bondList(GD, bonds, { full: true, off }));
  put('list.noOff', B.bondList(GD, bonds, { full: false }));
}

// ---- bondsWithGains / bondSnapshot -----------------------------------------------------------------------------------
{
  const bonds = B.computeBonds(GD, ps);
  put('gains.basic', B.bondsWithGains(bonds, { bBoard: 2, bDeck: 1000, zz: 1 }));
  put('gains.same', B.bondsWithGains(bonds, { zz: 1 }) === bonds);
  put('gains.none', B.bondsWithGains(bonds, null) === bonds);
  put('snapshot', B.bondSnapshot(bonds));
}

writeFileSync(OUT, JSON.stringify({ items: Object.keys(got).sort().map((name) => ({ name, want: got[name] })) }, null, 1));
console.log('wrote', OUT, Object.keys(got).length, 'items');
