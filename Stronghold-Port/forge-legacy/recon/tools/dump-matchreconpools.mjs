// tools/dump-matchreconpools.mjs
//
// server/match/match/reconPools.js 的对拍：重构对局的配对共享池（按座位两两一组）、
// 自主禁用盟约（全身盟约都在禁用表里才消失）、盟约倾向的抽卡权重、自选库存重建。
// 用法：node tools/dump-matchreconpools.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchreconpools.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const RP = await import('../reference/app/server/match/match/reconPools.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()].sort((a, b) => (a[0] < b[0] ? -1 : 1)));
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const FILES = [
  'config', 'tuning', 'chess', 'bonds', 'bands', 'garrisons', 'items', 'effects', 'choices',
  'enemies', 'factions', 'waves', 'stages', 'bosses', 'tokens', 'backups', 'support',
];
const data = {};
for (const f of FILES) data[f] = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f + '.json'), 'utf8'));
data.config.modes.mode_recon_1 = { ...data.config.modes.mode_multi_hard, modeId: 'mode_recon_1' };
const gdRecon = new GameData(data, 'mode_recon_1');
const gdPlain = new GameData(data, 'mode_multi_hard');

const active = (id) => {
  if (id === 'bond_recon') return null;
  if (gdRecon.modeInactiveBonds.has(id)) return null;
  const b = gdRecon.bond(id);
  return b && Number(b.weight) > 0 ? b : null;
};
const coreIds = gdRecon.bondIds.filter((id) => active(id)?.isCore === true).sort();
const addonIds = gdRecon.bondIds.filter((id) => {
  const b = active(id);
  return b && b.isCore !== true && b.bondType !== 'SIDE_STORY';
}).sort();
const storyIds = gdRecon.bondIds.filter((id) => active(id)?.bondType === 'SIDE_STORY').sort();

function mkMatch(gd, opts) {
  const log = [];
  const players = (opts.order || []).map((o) => {
    const p = { playerId: o.playerId, seat: o.seat };
    if (o.noDiy !== true) p.initDiyStock = (off) => log.push(['diy', p.playerId, [...off].sort()]);
    return p;
  });
  const m = Object.assign(Object.create(RP.MatchReconPools.prototype), {
    gd, order: players,
    bannedChess: opts.bannedChess || [], supportSupply: opts.supportSupply || [],
    disabledBonds: opts.disabledBonds || [], staticInactiveBonds: opts.staticInactiveBonds || [],
    reconChoices: opts.reconChoices || null, reconPools: null,
    _reconSelfBanCache: undefined, _leanWeightCache: undefined,
  });
  return { m, log, players };
}

function runCase(c) {
  const gd = c.mode === 'plain' ? gdPlain : gdRecon;
  const { m, log } = mkMatch(gd, c);
  const byId = (pid) => m.order.find((p) => p.playerId === pid);
  for (const op of c.ops) {
    switch (op.op) {
      case 'init':
        m._initReconPools();
        log.push(['init', m.reconPools ? [...m.reconPools.byKey.keys()].sort() : null]);
        break;
      case 'keys':
        log.push(['keys', m.reconPools
          ? {
            keys: [...m.reconPools.byKey.entries()].map(([k, v]) => [k, v.players]).sort((a, b) => (a[0] < b[0] ? -1 : 1)),
            byPlayer: [...m.reconPools.byPlayer.entries()].map(([k, v]) => [...m.reconPools.byKey.entries()].filter(([, x]) => x.pool === v).map(([kk]) => kk)[0]).sort(),
          }
          : null]);
        break;
      case 'poolFor': {
        const pool = m.reconPoolFor(byId(op.pid));
        log.push(['poolFor', op.pid, pool
          ? { size: pool.entries.size, caps: (op.ids || []).map((id) => [id, pool.cap(id), pool.left(id)]) }
          : null]);
        break;
      }
      case 'selfBan': {
        const set = m.reconSelfBannedChess(byId(op.pid));
        log.push(['selfBan', op.pid, set ? [...set].sort() : null]);
        break;
      }
      case 'lean': {
        const map = m.reconBondLeanWeights(byId(op.pid));
        log.push(['lean', op.pid, map ? [...map.entries()].sort((a, b) => (a[0] < b[0] ? -1 : 1)) : null]);
        break;
      }
      case 'apply':
        m.applyReconSelfBans();
        log.push(['apply']);
        break;
      case 'setChoices':
        m.reconChoices = JSON.parse(JSON.stringify(op.choices));
        break;
      default:
        throw new Error('unknown op ' + op.op);
    }
  }
  return { log };
}

const cases = [];
const add = (name, c) => cases.push({ name, ...c });

const order5 = [
  { playerId: 'p0', seat: 0 }, { playerId: 'p1', seat: 1 }, { playerId: 'p2', seat: 2 },
  { playerId: 'p3', seat: 3 }, { playerId: 'p4', seat: 4 },
];
const someIds = gdRecon.visibleChess.slice(0, 6);
const picksCore = { p1: { major: [coreIds[0]], minor: [], story: [] } };
const picksMulti = { p1: { major: [coreIds[0], coreIds[1]], minor: [addonIds[0]], story: [storyIds[0]] } };

add('plain-pools', {
  mode: 'plain', order: order5,
  ops: [{ op: 'init' }, { op: 'keys' }, { op: 'poolFor', pid: 'p0', ids: someIds }],
});

add('non-recon-queries', {
  mode: 'plain', order: order5,
  reconChoices: { p0: { ban: coreIds[0], major: [coreIds[0]], story: [] } },
  ops: [
    { op: 'selfBan', pid: 'p0' },
    { op: 'lean', pid: 'p0' },
    { op: 'apply' },
    { op: 'poolFor', pid: 'p0' },
  ],
});

add('pairs', {
  mode: 'recon',
  order: [
    { playerId: 'p3', seat: 3 }, { playerId: 'p0', seat: 0 }, { playerId: 'p1', seat: 1 },
    { playerId: 'p4', seat: 4 }, { playerId: 'p2', seat: 2 },
  ],
  bannedChess: [someIds[0]],
  supportSupply: [someIds[1]],
  ops: [
    { op: 'init' },
    { op: 'keys' },
    { op: 'poolFor', pid: 'p0', ids: someIds },
    { op: 'poolFor', pid: 'p1', ids: someIds },
    { op: 'poolFor', pid: 'p4', ids: someIds },
    { op: 'poolFor', pid: 'nobody' },
  ],
});

add('self-ban', {
  mode: 'recon', order: order5,
  disabledBonds: [coreIds[6]],
  staticInactiveBonds: [],
  reconChoices: { p0: { ban: coreIds[0] } },
  ops: [
    { op: 'selfBan', pid: 'p0' },
    { op: 'selfBan', pid: 'p1' },
    { op: 'selfBan', pid: 'nobody' },
    { op: 'setChoices', choices: { p0: { ban: 'bond_nope' } } },
    { op: 'selfBan', pid: 'p0' },
  ],
});

add('self-ban-static', {
  mode: 'recon', order: order5,
  staticInactiveBonds: [coreIds[0]],
  reconChoices: { p0: { ban: coreIds[0] } },
  ops: [{ op: 'selfBan', pid: 'p0' }],
});

add('lean-core', {
  mode: 'recon', order: order5,
  reconChoices: picksCore,
  ops: [
    { op: 'lean', pid: 'p0' },
    { op: 'lean', pid: 'p1' },
    { op: 'keys' },
  ],
});

add('lean-multi', {
  mode: 'recon', order: order5,
  reconChoices: picksMulti,
  ops: [{ op: 'lean', pid: 'p1' }, { op: 'lean', pid: 'p1' }],
});

add('lean-none', {
  mode: 'recon', order: order5,
  reconChoices: { p0: {}, p1: { major: [], minor: [], story: '' } },
  ops: [{ op: 'lean', pid: 'p0' }, { op: 'lean', pid: 'p1' }],
});

add('apply-bans', {
  mode: 'recon',
  order: [
    { playerId: 'p0', seat: 0 },
    { playerId: 'p1', seat: 1 },
    { playerId: 'p2', seat: 2, noDiy: true },
    { playerId: 'p3', seat: 3 },
  ],
  disabledBonds: [coreIds[6]],
  reconChoices: {
    p0: { ban: coreIds[0] },
    p1: {},
    p3: { ban: coreIds[1] },
  },
  ops: [{ op: 'apply' }],
});

const items = [];
const probes = { cases: [] };
for (const c of cases) {
  items.push({ name: 'case.' + c.name, want: canon(runCase(c)) });
  probes.cases.push({
    name: c.name, mode: c.mode, order: c.order || [], bannedChess: c.bannedChess || [],
    supportSupply: c.supportSupply || [], disabledBonds: c.disabledBonds || [],
    staticInactiveBonds: c.staticInactiveBonds || [], reconChoices: c.reconChoices || null, ops: c.ops,
  });
}
probes.picks = { core: coreIds, addon: addonIds, story: storyIds, ids: someIds };

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchreconpools: ' + items.length + ' items -> ' + OUT);
