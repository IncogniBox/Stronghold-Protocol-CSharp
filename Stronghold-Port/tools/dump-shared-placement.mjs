// tools/dump-shared-placement.mjs
//
// shared/highGround.js + itemRules.js(equipmentCapacity) + summonPlacement.js 的纯规则对拍。
// 用法：node tools/dump-shared-placement.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/sharedplacement.dump.json');
const HG = await import('../reference/app/shared/highGround.js');
const IR = await import('../reference/app/shared/itemRules.js');
const SP = await import('../reference/app/shared/summonPlacement.js');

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
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const TRAITS = [
  null,
  {},
  { trait: { desc: '可以放置于远程位' } },
  { traitBase: { desc: '可以放置于远程位' }, trait: { desc: 'x' } },
  { traitBase: { desc: 'a' }, trait: { desc: '可以放置于远程位' } },
  { traitBase: null, trait: { desc: '可以放置于远程位' } },
  { trait: { desc: 5 } },
  { trait: '可以放置于远程位' },
  { trait: { desc: '可以放置于远程位置附近' } },
];
const MELEE = [
  null,
  {},
  { position: 'MELEE', placeOnRanged: true },
  { position: 'MELEE', placeOnRanged: 1 },
  { position: 'MELEE', trait: { desc: '可以放置于远程位' } },
  { position: 'RANGED', placeOnRanged: true },
  { position: 'MELEE' },
  { position: 'MELEE', traitBase: { desc: '可以放置于远程位' } },
];

// 0.4：shared/equipSlots.js 已退场，容量只看 itemRules.equipmentCapacity(rec, fallback)
const CAP_CASES = [
  { rec: null, fallback: 2 },
  { rec: {}, fallback: 2 },
  { rec: { equipSlotNum: 3 }, fallback: 2 },
  { rec: { equipSlotNum: 0 }, fallback: 2 },
  { rec: { equipSlotNum: -3 }, fallback: 2 },
  { rec: { equipSlotNum: '3' }, fallback: 2 },
  { rec: { equipSlotNum: 1.5 }, fallback: 2 },
  { rec: { equipSlotNum: 4 }, fallback: null },
  { rec: {}, fallback: null },
  { rec: {}, fallback: 0 },
  { rec: {}, fallback: 1.5 },
];

const GRID_IDS = ['token_10032_jesca2_jckshd', 'token_x', null, 5];
const outs = {
  PLACE_ON_RANGED: HG.PLACE_ON_RANGED,
  baseTraits: TRAITS.map((r) => HG.baseTraitText(r)),
  melee: MELEE.map((r) => HG.meleeOnHighGround(r)),
  capacities: CAP_CASES.map((c) => IR.equipmentCapacity(c.rec, c.fallback)),
  grids: GRID_IDS.map((id) => SP.summonPlacementGrid(id)),
};

const checks = [{
  name: 'sharedplacement', out: canon(outs),
  spec: { traits: TRAITS, melee: MELEE, capCases: CAP_CASES, gridIds: GRID_IDS },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
