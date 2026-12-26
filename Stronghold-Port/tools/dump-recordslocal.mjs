// tools/dump-recordslocal.mjs
//
// screens/records.js 的纯逻辑对拍：本机最近已结算 / 本机记录 → 展示对象 / 数字分组 / 统计文案 /
// 玩家块（盟约 · 购入 · 有无统计）/ 总览行。
// 用法：node tools/dump-recordslocal.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/recordslocal.dump.json');

const lastLocalRecord = (records) => {
  try {
    if (!Array.isArray(records)) return null;
    let best = null;
    for (const record of records) {
      if (!record || record.end !== 'settled') continue;
      if (!best || Number(record.t) > Number(best.t)) best = record;
    }
    return best;
  } catch { return null; }
};

const fromLocal = (record) => {
  if (!record || !Array.isArray(record.players) || !record.players.length) return null;
  const totalDamage = record.players.reduce((sum, player) => sum + Math.max(0, Number(player.stats?.dmgDealt) || 0), 0);
  const selfRow = record.players.find((player) => player.playerId === record.selfId) || null;
  return {
    source: 'local',
    code: null,
    finishedAt: Number(record.t) || null,
    victory: !!record.victory,
    roundsPassed: Number(record.roundsPassed) || 0,
    ownSeat: selfRow ? Number(selfRow.seat) || 0 : null,
    players: record.players.map((player) => ({
      seat: Number(player.seat) || 0,
      name: player.name || '博士',
      isBot: !!player.isBot,
      victory: !!record.victory,
      roundsPassed: Number(player.roundsPassed) || Number(record.roundsPassed) || 0,
      damageSharePct: totalDamage
        ? Math.round(Math.max(0, Number(player.stats?.dmgDealt) || 0) / totalDamage * 1000) / 10
        : 0,
      stats: player.stats && typeof player.stats === 'object' ? player.stats : {},
      bonds: Array.isArray(player.bonds) ? player.bonds : [],
      purchases: null,
    })),
  };
};

const fmt = (value) => Math.round(Number(value) || 0).toLocaleString();

const STAT_KEYS = ['dmgDealt', 'damageSharePct', 'bossDamage', 'activatedLayers', 'buys', 'refreshes', 'merges', 'itemsEquipped', 'gold'];
const STAT_LABELS = ['造成伤害', '输出占比', '领袖伤害', '盟约层数', '买卡次数', '刷新次数', '晋升次数', '配发装备', '消耗资金'];

const statValue = (player, key) => {
  if (key === 'damageSharePct') return `${Math.round(Number(player.damageSharePct ?? player.stats?.damageSharePct) || 0)}%`;
  const raw = key === 'buys'
    ? player.stats?.buys ?? (Array.isArray(player.purchases) ? player.purchases.reduce((sum, p) => sum + (Number(p.count) || 0), 0) : 0)
    : player.stats?.[key];
  return fmt(raw);
};

const hasStats = (player) => STAT_KEYS.some((key) => player.stats?.[key] != null || (key === 'damageSharePct' && player.damageSharePct != null));

const playerBlock = (player, own) => {
  const bonds = (Array.isArray(player.bonds) ? player.bonds : []).filter((bond) => bond.layers > 0 || bond.active);
  const purchases = Array.isArray(player.purchases) ? player.purchases : null;
  return {
    name: player.name,
    isBot: !!player.isBot,
    own,
    hasStats: hasStats(player),
    bonds: bonds.map((bond) => ({ bondId: bond.bondId, name: bond.name || bond.bondId, layers: bond.layers })),
    purchases: purchases ? purchases.map((purchase) => ({
      key: `${purchase.kind}:${purchase.id}`,
      name: purchase.name || purchase.id,
      kindLabel: purchase.kind === 'item' ? '装备' : '干员',
      count: purchase.count,
      spent: purchase.spent || 0,
    })) : null,
  };
};

const metaParts = (record) => {
  const parts = [
    record.victory ? '模拟完成' : '模拟失败',
    `通过回合 ${record.roundsPassed || 0}`,
  ];
  if (record.code) parts.push(record.code);
  parts.push(Number.isFinite(record.finishedAt) && !!record.finishedAt);
  return parts;
};

// ---- 用例 ----
const RECORD_LISTS = [
  [], [null], [{}], [{ end: 'settled', t: 5 }, { end: 'settled', t: 9 }],
  [{ end: 'settled', t: 3 }, { end: 'quit', t: 9 }], [{ t: 7 }], [4, 'x'], 'x', null,
];
const LOCALS = [
  null, {}, { players: [] }, { players: null },
  { players: [{ playerId: 'a', seat: 0, name: 'A', stats: { dmgDealt: 100 } }, { playerId: 'b', seat: 1, isBot: true, stats: { dmgDealt: 50 } }], selfId: 'a', t: 123, victory: true, roundsPassed: 5 },
  { players: [{ playerId: 'a', seat: '2', name: '', stats: { dmgDealt: '30' } }, { playerId: 'b', seat: 1, stats: {} }], t: 0, victory: false },
  { players: [{ playerId: 5, seat: 0, roundsPassed: 2 }, { playerId: 'x', seat: 3, roundsPassed: 0 }], selfId: 5, t: '7', roundsPassed: '4' },
  { players: [{ seat: 0, stats: { dmgDealt: 0 } }, { seat: 1, stats: { dmgDealt: -5 } }], t: 1 },
];
const STAT_PLAYERS = [
  { damageSharePct: 12.34 }, { damageSharePct: null, stats: { damageSharePct: '7' } },
  { stats: { buys: 3 } }, { purchases: [{ count: '2' }, { count: 1 }] },
  { stats: { buys: null }, purchases: [{ count: '2' }] }, { stats: {} }, {},
  { stats: { dmgDealt: 1234.5, gold: '999' } },
];
const BLOCKS = [
  { name: 'N', bonds: [{ bondId: 'b', name: '', layers: 2 }, { bondId: 'c', layers: 0, active: true }, { bondId: 'd', layers: '3' }, { bondId: 'e', layers: 0 }] },
  { name: 'M', purchases: null },
  { name: 'M', purchases: [] },
  { name: 'M', purchases: [{ kind: 'item', id: 'i1', name: '', count: 2, spent: 0 }, { kind: 'chess', id: 'c1', name: 'C1', count: 1, spent: '9' }] },
  { name: 'M', isBot: true, stats: { dmgDealt: 0, buys: 1 } },
];
const OWN = [true, false];
const METAS = [
  { victory: true, roundsPassed: 5, code: 'ABC', finishedAt: 1700000000000 },
  { victory: false, roundsPassed: 0 },
  { roundsPassed: '2', code: '', finishedAt: 0 },
  { finishedAt: '123' },
];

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

const out = {
  last: RECORD_LISTS.map(lastLocalRecord),
  locals: LOCALS.map(fromLocal),
  fmt: [0, 5, 1234.5, -1234.6, '9', '', null, 'abc', 999999].map(fmt),
  stats: STAT_PLAYERS.map((p) => STAT_KEYS.map((k) => statValue(p, k))),
  labels: STAT_LABELS,
  blocks: BLOCKS.map((b) => OWN.map((own) => playerBlock(b, own))),
  metas: METAS.map(metaParts),
};

const spec = { recordLists: RECORD_LISTS, locals: LOCALS, fmtValues: [0, 5, 1234.5, -1234.6, '9', '', null, 'abc', 999999],
  statPlayers: STAT_PLAYERS, blocks: BLOCKS, own: OWN, metas: METAS };
const checks = [{ name: 'recordslocal', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
