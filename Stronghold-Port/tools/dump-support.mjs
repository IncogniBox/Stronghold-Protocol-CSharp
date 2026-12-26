// content/support/index.js（战斗侧）与 shared/morph.js 成员资格的对拍基线。
// 用法：node tools/dump-support.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/support.dump.json');
const dir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dir, f), 'utf8'));
const data = {
  chess: read('chess.json'), enemies: read('enemies.json'), tokens: read('tokens.json'),
  stages: read('stages.json'), waves: read('waves.json'), backups: read('backups.json'),
  effects: read('effects.json'), bonds: read('bonds.json'), items: read('items.json'),
  garrisons: read('garrisons.json'), bands: read('bands.json'),
};

const origError = console.error;
console.error = () => {};
const { Battle } = await import('../reference/app/server/sim/Battle.js');
const SUPPORT = await import('../reference/app/server/sim/content/support/index.js');
console.error = origError;
const ds = new S.DataSource(data, null);
const stageId = Object.keys(data.stages).sort()[0];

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
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

const mkBattle = (pid = 'p1') => {
  const b = new Battle({
    data: ds, stageId, kind: 'normal', seed: 0, timeLimit: 0, autoFinish: false,
    players: [{ playerId: pid, dp: 99 }],
  });
  b.start();
  return b;
};
const allyDef = S.normalizeChess(data.chess['chess_char_3_01_a']);
const place = (b, r, c, dir = 'RIGHT') => {
  const u = b._makeAlly(b.players[0], allyDef, 'op', r, c, { dir });
  b._deploy(u, { initial: false });
  return u;
};

// ---- buffsOf / buffParams / 核心盟约 ----
{
  const out = {};
  for (const id of Object.keys(data.bonds).sort()) out[id] = SUPPORT.buffsOf(data.bonds[id]);
  add('buffs.bonds', out, {});
  add('buffs.params', {
    yan: SUPPORT.buffParams(data.bonds.yanShip, /./),
    missing: SUPPORT.buffParams(data.bonds.yanShip, 'no-such-key'),
  }, {});
  const b = mkBattle();
  add('bond.core', [...SUPPORT.coreBondIds()].sort(), {});
  add('bond.active', {
    state: SUPPORT.bondState(b, 'p1', 'yanShip'),
    tier: SUPPORT.bondTier(b, 'p1', 'yanShip'),
    layers: SUPPORT.bondLayers(b, 'p1', 'yanShip'),
    active: SUPPORT.bondActive(b, 'p1', 'yanShip', 2),
  }, {});
  b.getPlayer('p1').bonds = {
    yanShip: { count: 3, active: true, tier: 2, layers: 4 },
    maniShip: { count: 1, active: true, tier: 1, layers: 2 },
    preciShip: { count: 2, active: false, tier: 0, layers: 5 },
  };
  add('bond.players', {
    ids: SUPPORT.activeBondIds(b, 'p1'),
    top: SUPPORT.topActiveBond(b, 'p1'),
    tier2: SUPPORT.bondTier(b, 'p1', 'yanShip'),
    layersInactive: SUPPORT.bondLayers(b, 'p1', 'preciShip'),
  }, {});
}

// ---- 成员资格：装备授予 + 特质授予 + 引擎级 grant ----
{
  const b = mkBattle();
  const u = place(b, 10, 4);
  u.items = ['chess_item_6_09_e_a', 'chess_item_1_01_e_a'];
  u.def.raw = { ...(u.def.raw || {}), trait: { grantsBonds: ['yanShip', 'notABond'] } };
  u.def.bonds = ['siracusaShip'];
  u.pieceData = { bondGrants: ['kazimierzShip'] };
  add('unit.bonds', SUPPORT.unitBonds(u), {});
  add('unit.member', {
    own: SUPPORT.isMember(b, u, 'siracusaShip'),
    item: SUPPORT.isMember(b, u, 'victoriaShip'),
    trait: SUPPORT.isMember(b, u, 'yanShip'),
    grant: SUPPORT.isMember(b, u, 'kazimierzShip'),
    none: SUPPORT.isMember(b, u, 'egirShip'),
    members: SUPPORT.bondMembers(b, 'p1', 'siracusaShip').map((x) => x.id),
    ops: SUPPORT.playerOps(b, 'p1').map((x) => x.id),
  }, {});
  // plus 档：不占格，只取最左一件
  u.player.morphPairing = 'plus';
  add('unit.bondsPlus', SUPPORT.unitBonds(u), {});
}

// ---- 几何 ----
{
  const b = mkBattle();
  const u = place(b, 10, 4, 'RIGHT');
  const a = place(b, 10, 5, 'LEFT');
  const l = place(b, 9, 4, 'RIGHT');
  const s = SUPPORT.sideTiles(u);
  add('geo.basic', {
    front: SUPPORT.frontTile(u, 1), back: SUPPORT.frontTile(u, -1), side: s,
    at: SUPPORT.allyAt(b, 10, 5)?.id ?? null,
    around: SUPPORT.alliesAround(b, u).map((x) => x.id),
    row: SUPPORT.rowMates(b, u).map((x) => x.id),
    key: SUPPORT.tileKey(u),
  }, {});
  u.rangeKeySet = new Set([SUPPORT.tileKey(a)]);
  add('geo.range', { on: SUPPORT.inRange(u, a), off: SUPPORT.inRange(u, l) }, {});
  add('mods.direct', SUPPORT.directMods({ atk: 0.3, def: 0, hp: -0.1 }, { extra: 2 }), {});
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);

