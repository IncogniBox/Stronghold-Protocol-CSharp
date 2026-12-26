// tools/dump-bandprogress.mjs
//
// 0.4 server/match/bandProgress.js 的对拍：策略进度（progress / roundProgress），只认数字计数（数字字符串不算），
// 回合计数严格等值才显示。
// 用法：node tools/dump-bandprogress.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/bandprogress.dump.json');

const BP = await import('../reference/app/server/match/bandProgress.js');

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
  const keys = Object.keys(v).filter((k) => v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const BUFF = (bb, bbStr) => ({ key: 'refresh_shop_count_gain_coin_bond_char_chess', bb, bbStr });
const mk = (name, band, counters, round) => ({
  name,
  ps: {
    bandId: band == null ? null : 'b1',
    gd: { band: () => band },
    counters: counters ?? {},
    m: { round },
  },
});

const CASES = [
  mk('noBand', null, {}, 7),
  mk('bandNoBuff', { buffs: [] }, {}, 7),
  mk('basic', { buffs: [BUFF({ refresh_count: 3, max_count: 5 })] },
    { 'band:chiave:refreshes': 4, 'band:chiave': 2, 'band:chiave:r': 7 }, 7),
  mk('zeroTotal', { buffs: [BUFF({ refresh_count: 0 })] }, { 'band:chiave:refreshes': 4 }, 7),
  mk('stringTotal', { buffs: [BUFF({ refresh_count: '3' })] }, {}, 7),
  mk('bbStrOverride', { buffs: [BUFF({ refresh_count: 3 }, { refresh_count: '5' })] }, {}, 7),
  mk('negativeLimit', { buffs: [BUFF({ refresh_count: 3, max_count: -2 })] },
    { 'band:chiave:refreshes': 1 }, 7),
  mk('fractional', { buffs: [BUFF({ refresh_count: 2.9, max_count: 4.6 })] },
    { 'band:chiave:refreshes': 5.7, 'band:chiave': 3.9, 'band:chiave:r': 7 }, 7),
  mk('stringCounters', { buffs: [BUFF({ refresh_count: 3, max_count: 5 })] },
    { 'band:chiave:refreshes': '5', 'band:chiave': '2', 'band:chiave:r': '7' }, 7),
  mk('roundOther', { buffs: [BUFF({ refresh_count: 3, max_count: 5 })] },
    { 'band:chiave:refreshes': 1, 'band:chiave': 2, 'band:chiave:r': 6 }, 7),
  mk('negCounters', { buffs: [BUFF({ refresh_count: 3, max_count: 5 })] },
    { 'band:chiave:refreshes': -3, 'band:chiave': -2, 'band:chiave:r': 7 }, 7),
  mk('noCounters', { buffs: [BUFF({ refresh_count: 3, max_count: 5 })] }, {}, 7),
];

const results = CASES.map((c) => ({ name: c.name, out: BP.bandProgressView(c.ps) }));
const spec = { cases: CASES.map((c) => ({ name: c.name, band: c.ps.gd.band(), counters: c.ps.counters, round: c.ps.m.round })) };

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'bandprogress', spec, out: canon({ rows: results }) }] }, null, 1));
console.log('wrote', OUT, 'cases', CASES.length);
