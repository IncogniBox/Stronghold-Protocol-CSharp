// tools/dump-cultivation.mjs
//
// screens/cultivation.js 的纯逻辑对拍：cultivateName / cultivateDesc / potentialEditable / cultivationView。
// 用 cultivation-loader.mjs 兜住 components / data（data 表由 dump 注入）。
// 用法：node --experimental-loader ./tools/cultivation-loader.mjs tools/dump-cultivation.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { setTables } from './stub-cultivation.mjs';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/cultivation.dump.json');
const C = await import('../reference/app/public/js/screens/cultivation.js');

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

const EFFECTS = {
  effects: {
    aceffect_char_1: { name: '未精英化（官方）', desc: '攻击力、防御力和最大生命值+0%' },
    aceffect_char_2: { name: '精英阶段1（官方）', desc: '攻击力、防御力和最大生命值+10%' },
    aceffect_char_3: { name: '精英阶段2（官方）' },
    aceffect_char_4: { name: '', desc: '满级' },
  },
};
const NO_EFFECTS = { effects: {} };

const NS = [0, 1, 2, 3, 4, -1, 1.5, '1', '01', 'x', null];

const CHESS = {
  chess: {
    c1: { charId: 'char_1', skills: [], potential: [{ rank: 1 }] },
    px: { charId: 'char_x_p', skills: [], potential: [{ rank: 1 }] },
    pn: { charId: 'char_x_n', skills: [], potential: [] },
  },
  backups: { units: { char_x_u: { potential: [{ rank: 1 }] } } },
};

const EDITS = [
  ['char_1', null],
  ['char_x_p', { chess: CHESS.chess }],
  ['char_x_n', { chess: CHESS.chess }],
  ['char_x_u', { chess: {}, backups: CHESS.backups }],
  ['char_x_u', { chess: {}, backups: { units: {} } }],
  ['char_x_z', { chess: {}, backups: {} }],
  ['', CHESS],
  [null, CHESS],
];

const OPS = [
  null,
  {},
  { char_1: { potential: 3, cultivate: 1 } },
  { char_1: { potential: 6, cultivate: 3 } },
  { char_1: { potential: 6, cultivate: 0 } },
  { char_1: 'x' },
  { char_1: { potential: 9, cultivate: -1 } },
  { char_x_p: { potential: 2, cultivate: 0 } },
];
const VIEW_CASES = [
  ['char_1', null, null],
  ['char_1', OPS[2], CHESS],
  ['char_1', OPS[3], CHESS],
  ['char_1', OPS[4], CHESS],
  ['char_1', OPS[5], CHESS],
  ['char_1', OPS[6], CHESS],
  ['char_x_p', OPS[7], { chess: CHESS.chess }],
  ['char_x_n', OPS[7], { chess: CHESS.chess }],
  ['', OPS[2], CHESS],
];

setTables(EFFECTS);
const namesWith = NS.map((n) => C.cultivateName(n));
const descsWith = NS.map((n) => C.cultivateDesc(n));
setTables(NO_EFFECTS);
const namesWithout = NS.map((n) => C.cultivateName(n));
const descsWithout = NS.map((n) => C.cultivateDesc(n));

setTables(CHESS);
const edits = EDITS.map(([id, tables]) => C.potentialEditable(id, tables === undefined ? undefined : tables));
const views = VIEW_CASES.map(([id, ops, tables]) => C.cultivationView(id, ops, tables));

const OUTS = { namesWith, descsWith, namesWithout, descsWithout, edits, views };

const checks = [{
  name: 'cultivation',
  spec: { ns: NS, effects: EFFECTS, noEffects: NO_EFFECTS, chess: CHESS, edits: EDITS, ops: OPS, views: VIEW_CASES },
  out: canon(OUTS),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(OUTS).length);
