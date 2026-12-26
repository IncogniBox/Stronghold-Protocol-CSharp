// tools/dump-ui-ownership.mjs
//
// public/js/ui/ownershipModel.js 的纯逻辑对拍。
// 用法：node tools/dump-ui-ownership.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/ownership.dump.json');
const O = await import('../reference/app/public/js/ui/ownershipModel.js');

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

const FORM = '0/1/1/0';
const BACKUPS = {
  units: {
    bk_a: {
      name: '补位甲', appellation: '', profession: 'WARRIOR', subProfessionName: '近卫', rarity: 4,
      forms: { [FORM]: { skills: [{ index: 0, name: '技能一' }], modules: [] } },
    },
    bk_b: { name: '补位乙', rarity: 3, forms: { [FORM]: { skills: [], modules: [] } } },
  },
};
const CHESS = {
  c_a: { chessId: 'c_a', charId: 'char_a', chessType: 'NORMAL', backup: { charId: 'bk_a', skillIndex: 0 }, tier: 1, shopSortId: 2, visible: true },
  c_b: { chessId: 'c_b', charId: 'char_b', chessType: 'NORMAL', backup: { charId: 'bk_b' }, tier: 1, shopSortId: 1 },
  c_c: { chessId: 'c_c', charId: 'char_c', chessType: 'NORMAL', backup: { charId: 'bk_a' }, tier: 2, shopSortId: 0, isHidden: true },
  c_d: { chessId: 'c_d', charId: 'char_d', chessType: 'NORMAL', backup: { charId: 'bk_a' }, tier: 2, shopSortId: 0, visible: false },
  recon_x: { chessId: 'recon_x', charId: 'char_e', chessType: 'NORMAL', backup: { charId: 'bk_a' }, tier: 2 },
  c_e: { chessId: 'c_e', charId: 'char_e', chessType: 'PRESET', backup: { charId: 'bk_a' }, tier: 3 },
  c_f: { chessId: 'c_f', charId: 'char_f', chessType: 'NORMAL', backup: { charId: 'char_f' }, tier: 3 },
};
const LIST = Object.values(CHESS);
const getChess = (id) => CHESS[id] || null;

const CLEAN = [null, [], ['b', 'a', 'a'], ['__proto__', 'bad id', 'x'], Array.from({ length: 200 }, (_, i) => 'id' + i)];
const STORED = [null, ['b', 'a'], { v: 1, notOwned: ['c', 'b'] }, { notOwned: 'x' }, { v: 1 }];
const NOT_OWNED = [null, [], ['c_a'], ['c_e', 'c_a', 'zzz'], ['c_f']];
const ROSTER = O.ownershipRoster(LIST);
const IMPORT = [
  '{"kind":"stronghold.ownership","v":1,"notOwned":["b","a"]}',
  '["b","a"]',
  { v: 1, notOwned: ['b'] },
  { kind: 'stronghold.ownership', v: 2, notOwned: [] },
  { kind: 'other', notOwned: [] },
  { v: 1 },
  '  ',
  'not json',
  'x'.repeat(70000),
  null,
  5,
];

const outs = {
  pref: O.OWNERSHIP_PREF,
  version: O.OWNERSHIP_VERSION,
  kind: O.OWNERSHIP_EXPORT_KIND,
  maxBytes: O.OWNERSHIP_IMPORT_MAX_BYTES,
  clean: CLEAN.map((c) => O.cleanIds(c)),
  parseStored: STORED.map((s) => O.parseStoredOwnership(s)),
  toStored: [O.toStoredOwnership(['b', 'a']), O.toStoredOwnership(null)],
  sanitize: NOT_OWNED.map((n) => O.sanitizeNotOwned(n, getChess)),
  isOwned: [[['c_a'], 'c_a'], [['c_a'], 'c_b'], [null, 'c_a'], [['c_a'], 'c_c']].map(([l, id]) => O.isOwned(l, id)),
  setOwned: [
    O.setOwned(['c_b', 'c_a'], 'c_a'), O.setOwned(['c_b', 'c_a'], 'c_c'),
    O.setOwned(['c_a'], 'c_b', true), O.setOwned(['c_a'], 'c_b', false), O.setOwned(null, 'c_a'),
  ],
  roster: ROSTER.map((c) => c.chessId),
  byTier: O.rosterByTier(ROSTER).map((g) => ({ tier: g.tier, list: g.list.map((c) => c.chessId) })),
  summary: [O.standInSummary(CHESS.c_a, BACKUPS), O.standInSummary(CHESS.c_b, BACKUPS), O.standInSummary(CHESS.c_e, BACKUPS),
    O.standInSummary(CHESS.c_a, null)],
  count: [O.notOwnedCount(['c_a', 'zzz'], ROSTER), O.notOwnedCount(null, ROSTER), O.notOwnedCount(['c_c'], ROSTER)],
  export: [O.exportOwnership(['b', 'a'], { now: 0 }), O.exportOwnership(['b'], { now: 1700000000123 }), O.exportOwnership(null, { now: 0 })],
  serialize: O.serializeOwnership(['b'], { now: 0 }),
  import: IMPORT.map((i) => O.parseOwnershipImport(i)),
};
const checks = [{
  name: 'ownership', out: canon(outs),
  spec: { chess: CHESS, list: LIST, backups: BACKUPS, clean: CLEAN, stored: STORED, notOwned: NOT_OWNED },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
