// tools/dump-watchbonds.mjs
//
// public/js/ui/watchBonds.js 的纯逻辑对拍。
// 用法：node --experimental-loader ./tools/observe-stub-loader.mjs tools/dump-watchbonds.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/watchbonds.dump.json');
const W = await import('../reference/app/public/js/ui/watchBonds.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()]);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const PUB = {
  phase: 'COMBAT', modeId: 'mode_standard',
  players: [
    { playerId: 'p1', seat: 0, name: '甲', bonds: [{ bondId: 'b1', layers: 1, count: 2 }] },
    { playerId: 'p2', seat: 1, name: '乙', bonds: [{ bondId: 'b1', layers: 2 }, { bondId: 'b2', layers: 0 }] },
    { playerId: 'p3', seat: 2, name: '丙', bonds: [] },
    { playerId: 'p4', seat: 3 },
  ],
  fields: [
    { fieldId: 'n:p1', kind: 'normal', players: ['p1'] },
    { fieldId: 'n:p2', kind: 'normal', players: ['p2'] },
    { fieldId: 'u:1', kind: 'unite', players: ['p1', 'p2'], sides: { p1: 'L', p2: 'R' } },
    { fieldId: 'b:1', kind: 'boss', players: ['p1', 'p2'], sides: { p1: 'L', p2: 'R' } },
    { fieldId: 'b:2', kind: 'boss', players: ['p3'] },
  ],
};
const PRIV = { bonds: [{ bondId: 'b1', layers: 3, count: 1 }] };
const META_U = { fieldId: 'u:1', kind: 'unite', players: ['p1', 'p2'], sides: { p1: 'L', p2: 'R' } };
const META_N = { fieldId: 'n:p5', kind: 'normal', players: ['p1', 'p2'], sides: { p1: 'L', p2: 'R' } };
const DUAL_LAYOUT = { deployRects: { normalLeft: [0, 1, 0, 1], normalRight: [0, 1, 2, 3] } };
const BONDS = [{ bondId: 'b1', layers: 1, count: 2 }, { bondId: 'b2', layers: 0 }];
const UNITS = [
  { ownerId: 'p2', kind: 'op', defId: 'c1' },
  { ownerId: 'p2', kind: 'op', defId: 'c2', area: 'hand', items: ['i1', 5] },
  { ownerId: 'p2', kind: 'op', defId: 'c3', area: 'temp' },
  { ownerId: 'p3', kind: 'op', defId: 'd' },
  { ownerId: 'p2', kind: 'enemy', defId: 'e' },
  { ownerId: 'p2', kind: 'op', defId: 'c4', diy: { charId: 'x' }, standInFor: 's' },
];
const EXTRA = [
  { ownerId: 'p2', kind: 'op', defId: 'b1unit' },
  { ownerId: 'p1', kind: 'op', defId: 'mine' },
];

const outs = {
  screenField: [
    W.screenFieldId({}), W.screenFieldId({ combat: true, battleFieldId: 'b:1' }),
    W.screenFieldId({ combat: true, home: 'n:p1' }), W.screenFieldId({ settle: true }),
    W.screenFieldId({ watchingOther: true, watching: 'n:p2', combat: true, battleFieldId: 'b:1' }),
    W.screenFieldId({ combat: true, battleFieldId: '', home: '' }),
  ],
  owner: [
    W.bondOwnerId({ pub: PUB, myId: 'p1' }),
    W.bondOwnerId({ pub: PUB, myId: 'p1', fieldId: 'n:p2' }),
    W.bondOwnerId({ pub: PUB, myId: 'p1', fieldId: 'n:p9' }),
    W.bondOwnerId({ pub: PUB, myId: 'p1', fieldId: 'u:1', field: META_U, layer: 'L', halves: true }),
    W.bondOwnerId({ pub: PUB, myId: 'p1', fieldId: 'u:1', field: META_U, layer: 'R', halves: true }),
    W.bondOwnerId({ pub: PUB, myId: 'p1', fieldId: 'u:1', field: META_U }),
    W.bondOwnerId({ pub: PUB, myId: 'p3', fieldId: 'u:1', watched: 'p2' }),
    W.bondOwnerId({ pub: PUB, myId: 'p3', fieldId: 'u:1' }),
    W.bondOwnerId({ pub: PUB, myId: 'p1', fieldId: 'b:2', watched: 'p3' }),
    W.bondOwnerId({ pub: PUB, myId: 'p1', fieldId: 'zz' }),
  ],
  watched: [W.watchedPlayer({ fieldId: 'n:p2', playerId: 'p2' }, 'n:p2'), W.watchedPlayer({ fieldId: 'n:p2', playerId: 'p2' }, 'u:1'),
    W.watchedPlayer(null, 'n:p2'), W.watchedPlayer({ fieldId: 'n:p2', playerId: '' }, 'n:p2')],
  layer: [
    W.playerLayer(META_U, PUB, 'p1', 'p2', null), W.playerLayer(META_U, PUB, 'p1', 'p1', null),
    W.playerLayer(META_N, PUB, 'p1', 'p2', DUAL_LAYOUT), W.playerLayer(META_N, PUB, 'p1', 'p2', null),
    W.playerLayer(META_U, PUB, 'p1', 'p9', null), W.playerLayer(null, PUB, 'p1', 'p1', null),
  ],
  bonds: [
    W.ownerBonds({ pub: PUB, priv: PRIV, myId: 'p1', ownerId: 'p1' }),
    W.ownerBonds({ pub: PUB, priv: null, myId: 'p1', ownerId: 'p1' }),
    W.ownerBonds({ pub: PUB, priv: PRIV, myId: 'p1', ownerId: 'p2' }),
    W.ownerBonds({ pub: PUB, priv: PRIV, myId: 'p1', ownerId: 'p9' }),
  ],
  live: [
    W.withLiveLayers(BONDS, null), W.withLiveLayers(BONDS, { b1: 4 }),
    W.withLiveLayers(BONDS, { b1: 0 }), W.withLiveLayers(BONDS, { b1: 9, b9: 2 }),
    W.withLiveLayers(BONDS, { b1: '4' }), W.withLiveLayers(null, { b1: 2 }),
    W.withLiveLayers(BONDS, { b9: 2 }, 'mode_recon_x'), W.withLiveLayers(BONDS, { b9: 3 }, 'mode_standard'),
    W.withLiveLayers(BONDS, { b1: 2.5 }),
  ],
  board: [
    W.ownerBoard({ units: UNITS }, 'p2'), W.ownerBoard({ units: UNITS }, 'p2', EXTRA),
    W.ownerBoard(null, 'p2', EXTRA), W.ownerBoard(null, 'p2'), W.ownerBoard({}, 'p9'),
  ],
  strip: [
    W.stripView({ pub: PUB, priv: PRIV, myId: 'p1' }),
    W.stripView({ pub: PUB, priv: PRIV, myId: 'p1', fieldId: 'n:p2' }),
    W.stripView({ pub: PUB, priv: PRIV, myId: 'p1', fieldId: 'u:1', field: META_U, layer: 'R', halves: true,
      live: { p2: { b1: 5 } } }),
  ],
  screen: [
    W.screenStrip({ pub: PUB, priv: PRIV, myId: 'p1', combat: true, battleFieldId: 'u:1', field: META_U,
      layers: [{ key: 'L' }], layer: 'L', bondLayers: { p1: { b1: 4 }, p2: { b1: 5 } } }),
    W.screenStrip({ pub: PUB, priv: PRIV, myId: 'p1', watchingOther: true, watching: 'n:p2',
      who: { fieldId: 'n:p2', playerId: 'p2' }, bondLayers: { p2: { b2: 3 } } }),
    W.screenStrip({ pub: PUB, priv: PRIV, myId: 'p1', settle: true, field: META_N, layers: [] }),
  ],
  playerBonds: [
    W.playerBonds({ pub: PUB, priv: PRIV, myId: 'p1', ownerId: 'p2', live: { p2: { b1: 4 } } }),
    W.playerBonds({ pub: PUB, priv: PRIV, myId: 'p1', ownerId: 'p1' }),
  ],
  detail: [
    W.detailBondOwner({ kind: 'unit', unit: { ownerId: 'p2' } }, { pub: PUB, myId: 'p1', stripOwnerId: 'p3' }),
    W.detailBondOwner({ kind: 'piece' }, { pub: PUB, myId: 'p1', stripOwnerId: 'p3' }),
    W.detailBondOwner({ kind: 'chess', owner: 'p2' }, { pub: PUB, myId: 'p1', stripOwnerId: 'p3' }),
    W.detailBondOwner({ kind: 'shop' }, { pub: PUB, myId: 'p1', stripOwnerId: 'p3' }),
    W.detailBondOwner({ kind: 'unit', unit: { ownerId: 'p9' } }, { pub: PUB, myId: 'p1' }),
  ],
  toggle: [
    W.toggleBond({ id: 'b1', ownerId: 'p1' }, 'b1', 'p1', 'strip'),
    W.toggleBond({ id: 'b1', ownerId: 'p1' }, 'b1', 'p2', 'detail'),
    W.toggleBond(null, 'b2', 'p1', 'detail'),
  ],
  popup: [
    W.popupView({ open: { id: 'b1', ownerId: 'p2' }, pub: PUB, priv: PRIV, myId: 'p1', field: { units: UNITS }, live: { p2: { b1: 4 } } }),
    W.popupView({ open: { id: 'b1', ownerId: 'p1' }, pub: PUB, priv: PRIV, myId: 'p1', field: { units: UNITS }, live: null }),
    W.popupView({ open: null, pub: PUB, priv: PRIV, myId: 'p1' }),
    W.popupView({ open: { id: 'b9', ownerId: 'p2' }, pub: PUB, priv: PRIV, myId: 'p1', field: null, units: null }),
  ],
};
const checks = [{
  name: 'watchbonds', out: canon(outs),
  spec: { pub: PUB, priv: PRIV, metaU: META_U, metaN: META_N, bonds: BONDS, units: UNITS, extra: EXTRA },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
