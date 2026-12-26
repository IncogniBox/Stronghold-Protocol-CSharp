// tools/dump-shared-bandbonds.mjs
//
// shared/bandBonds.js 的纯逻辑对拍。
// 用法：node tools/dump-shared-bandbonds.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/sharedbandbonds.dump.json');
const B = await import('../reference/app/shared/bandBonds.js');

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

const BOND_LIST = [
  { bondId: 'lateranoShip', name: '拉特兰' },
  { bondId: 'kazimierzShip', name: '卡西米尔' },
  { bondId: 'egirShip', name: '阿戈尔' },
  { bondId: 'other', name: '其他' },
  { bondId: 'noName' },
  { name: '无 id' },
];
const BOND_MAP = Object.fromEntries(BOND_LIST.filter((b) => b.bondId).map((b) => [b.bondId, b]));
const POOLS = { pool_a: { bond: 'lateranoShip' }, pool_b: {}, pool_c: { bond: 'nope' }, pool_d: 'x' };
const BANDS = [
  {
    desc: '在<拉特兰>部分干员缺席时体验可能不完整；< 卡西米尔 >亦同；<寻呼模块>无意义',
    buffs: [{ bb: { a: 'lateranoShip, kazimierzShip', b: 'x' } }, { bbStr: { bond: 'egirShip' } }],
  },
  {
    desc: '在<未知>与< 其他 >',
    buffs: [{ bb: { a: 'other, noName, nope' }, bbStr: { pool: 'pool_a' } }],
  },
  { buffs: [{ bb: { p: 'pool_a,pool_d' }, bbStr: { q: 'pool_c' } }] },
  { desc: '<拉特兰>' },
  null,
  { desc: 5, buffs: null },
];

const outs = {
  map: BANDS.map((b) => B.bandBondIds(b, { bonds: BOND_MAP, pools: POOLS })),
  list: BANDS.map((b) => B.bandBondIds(b, { bonds: BOND_LIST, pools: POOLS })),
  noBonds: B.bandBondIds(BANDS[0], {}),
  emptyBonds: B.bandBondIds(BANDS[0], { bonds: [] }),
  nullCtx: B.bandBondIds(BANDS[0]),
};
const checks = [{
  name: 'sharedbandbonds', out: canon(outs),
  spec: { bondList: BOND_LIST, bondMap: BOND_MAP, pools: POOLS, bands: BANDS },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
