// tools/dump-enemydrawer.mjs
//
// ui/enemyDrawer.js 的纯助手对拍：行标记 / 数量、领袖兜底、阵营名、排名样式、回合标题、行内小标签。
// 用法：node tools/dump-enemydrawer.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { t } from '../reference/app/shared/i18n.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/enemydrawer.dump.json');

const TAG = { boss: '领袖', bounty: '悬赏', escort: '护卫' };
const FACTION_PREFIX = '特训敌人·';

const totalCount = (rows) => rows.reduce((s, r) => s + r.count, 0);
const bossOf = (pub, bosses, enemies) => {
  const bossId = pub?.bossId || null;
  return bossId ? bosses[bossId] ?? null : null;
};
const tagLabel = (tag) => t(TAG[tag] || tag);
const factionLabel = (ty, types) => (types[ty]?.name || ty).replace(t(FACTION_PREFIX), '');
const rankClass = (rank) => `erow--${rank.toLowerCase()}`;
const roundLabel = (pub) => pub?.round ?? '-';
const headerLine = (pub, total) => t('第 {r} 回合 · 即将迎击 {n} 名敌人', { r: pub?.round ?? '-', n: total });
const rowChips = (row, types) => {
  const out = [];
  if (row.tag) out.push({ kind: 'tag', text: t(TAG[row.tag] || row.tag) });
  if (row.rank === 'ELITE') out.push({ kind: 'elite', text: t('精英') });
  if (row.fly) out.push({ kind: 'fly', text: t('空中') });
  for (const ty of row.acTypes) out.push({ kind: 'faction', text: (types[ty]?.name || ty).replace(t(FACTION_PREFIX), '') });
  return out;
};

const ROWS = [[{ count: 2 }, { count: 3 }], [{ count: '4' }, { count: null }], [], [{}, { count: 1 }]];
const BOSSES = { b1: { enemyKey: 'b1', name: '官邸领袖' }, b2: { name: '' } };
const ENEMIES = { e1: { name: '重构首领' }, e2: {}, e3: { name: 0 } };
const PUBS = [
  { bossId: 'b1' }, { bossId: 'e1', recon: true }, { bossId: 'e2', recon: true },
  { bossId: 'b1', recon: true }, { bossId: 'x' }, { bossId: '' }, {}, { bossId: 'e3', recon: true },
];
const TAGS = ['boss', 'bounty', 'escort', 'other', '', 0, null];
const TYPES = { f1: { name: '特训敌人·测试阵营' }, f2: { name: '普通' }, f3: {} };
const FACTION_KEYS = ['f1', 'f2', 'f3', 'f4'];
const RANKS = ['ELITE', 'NORMAL', 'elite', ''];
const ROUNDS = [5, 0, null, '7'];
const CHIP_ROWS = [
  { tag: 'boss', rank: 'ELITE', fly: true, acTypes: ['f1', 'f4'] },
  { tag: 'other', rank: 'NORMAL', fly: false, acTypes: [] },
  { rank: 'ELITE', acTypes: ['f3'] },
  { tag: 'escort', acTypes: [] },
];
const HEADERS = [[{ round: 3 }, 5], [{}, 0], [{ round: 'x' }, 2]];

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') {
    const buf = new ArrayBuffer(8), f = new Float64Array(buf), u = new BigUint64Array(buf);
    f[0] = v;
    return '0x' + u[0].toString(16).padStart(16, '0');
  }
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const outs = {
  totals: ROWS.map(totalCount),
  bosses: PUBS.map((p) => bossOf(p, BOSSES, ENEMIES)),
  tags: TAGS.map(tagLabel),
  factions: FACTION_KEYS.map((ty) => factionLabel(ty, TYPES)),
  ranks: RANKS.map(rankClass),
  rounds: ROUNDS.map((r) => roundLabel({ round: r })),
  headers: HEADERS.map(([pub, total]) => headerLine(pub, total)),
  chips: CHIP_ROWS.map((r) => rowChips(r, TYPES)),
};

const checks = [{
  name: 'enemydrawer',
  spec: { rows: ROWS, bosses: BOSSES, enemies: ENEMIES, pubs: PUBS, tags: TAGS, types: TYPES,
    factions: FACTION_KEYS, ranks: RANKS, rounds: ROUNDS, chipRows: CHIP_ROWS, headers: HEADERS },
  out: canon(outs),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
