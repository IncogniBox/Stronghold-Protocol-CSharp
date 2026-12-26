// tools/dump-matchplayerdiy.mjs
//
// server/match/player/diy.js 的对拍（setDiy / 数据视图 / 自选库存 / 抽签条目 / diyPickOf）。
// 用真实 chess.json + backups.json。
// 用法：node tools/dump-matchplayerdiy.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchplayerdiy.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { PlayerDiy, DiyStock, diyGameData } = await import('../reference/app/server/match/player/diy.js');
const { PlayerBasics } = await import('../reference/app/server/match/player/basics.js');
const D = await import('../reference/app/shared/diy.js');

const chess = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data/chess.json'), 'utf8'));
const backups = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data/backups.json'), 'utf8'));
const data = { chess, backups };

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (typeof v === 'function') return '"fn"';
  if (v instanceof Map) return canon([...v.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)));
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const got = {};
const put = (name, value) => { got[name] = canon(value); };

const slotIds = D.diySlotIds(data);
const slotA = slotIds[0];
const slotB = slotIds[1] ?? slotIds[0];
const protoOf = (slotId) => {
  const sl = D.diySlot(slotId, data);
  const proto = (backups.diy.prototypes?.[sl.tier] ?? [])[0];
  const lk = proto ? D.lockedSelection(data, sl.tier, proto) : null;
  return lk ? { charId: proto, skillIndex: lk.skillIndex, uniEquipId: lk.uniEquipId } : null;
};
const pickA = protoOf(slotA);
const pickB = protoOf(slotB);
const slotInfo = (id) => D.diySlot(id, data);

const GD = {
  raw: data,
  chess: (id) => chess[id],
  token: () => null,
  item: () => null,
  placeableTokens: () => [],
  poolCopies: (id) => (slotInfo(id)?.tier >= 6 ? 5 : 8),
  tierOf: (id) => slotInfo(id)?.tier ?? 1,
  baseIdOf: (id) => id,
  isGolden: () => false,
  bond: () => null,
  regulationBondDraw: false,
  bondsExclude(rec, off) {
    const bonds = Array.isArray(rec?.bonds) ? rec.bonds : [];
    if (!this.regulationBondDraw) return bonds.length > 0 && bonds.every((b) => off.has(b));
    const core = bonds.filter((b) => this.bond(b)?.isCore);
    const relevant = core.length ? core : bonds;
    return relevant.length > 0 && relevant.every((b) => off.has(b));
  },
};

function makeDiy({ isBot = false } = {}) {
  const log = [];
  const st = Object.create(PlayerDiy.prototype);
  for (const P of [PlayerBasics]) {
    for (const k of Object.getOwnPropertyNames(P.prototype)) {
      const d = Object.getOwnPropertyDescriptor(P.prototype, k);
      if (k === 'constructor') continue;
      if (d.get || d.set) Object.defineProperty(st, k, d);
      else st[k] = P.prototype[k];
    }
  }
  Object.assign(st, {
    isBot, playerId: 'p1', seat: 0, gd: GD, diy: {}, _diyRecords: new Map(), diyBanned: [],
    diyStock: new DiyStock(),
    shop: { level: 6, upgradePrice: 3, slots: [], frozen: false, freeRefreshes: 0 },
    m: {
      gd: GD, roomCode: 'R1',
      log: { warn(msg) { log.push(['warn', msg]); } },
    },
  });
  st.rebuildPlayerView = function () {
    this.gd = this._diyRecords.size ? diyGameData(this.m.gd, this._diyRecords) : this.m.gd;
  };
  return { st, log };
}

const briefRec = (rec) => (rec ? {
  id: rec.chessId ?? rec.id ?? null, charId: rec.charId ?? null, diyFor: rec.diyFor ?? null,
  isDiy: !!rec.isDiy, tier: rec.tier ?? null, position: rec.position ?? null, name: rec.name ?? null,
} : null);

// ---- setDiy：拒绝分支 ------------------------------------------------------------------------------------------------
{
  const bot = makeDiy({ isBot: true });
  put('set.bot', bot.st.setDiy({ [slotA]: pickA }, { kitted: () => true }));
  const bad = makeDiy();
  put('set.bad', bad.st.setDiy('nope', { kitted: () => true }));
  put('set.badLog', bad.log.splice(0));
  put('set.empty', bad.st.setDiy({}, { kitted: () => true }));
  put('set.emptyDiy', bad.st.diy);
}

// ---- setDiy：有效选择 + 数据视图 -------------------------------------------------------------------------------------
{
  const { st } = makeDiy();
  put('set.ok', st.setDiy({ [slotA]: pickA, [slotB]: pickB }, { kitted: () => true }));
  put('set.diy', st.diy);
  put('set.records', [...st._diyRecords.keys()]);
  const sl = slotInfo(slotA);
  put('view.base', briefRec(st.gd.chess(sl.baseId)));
  put('view.golden', briefRec(st.gd.chess(sl.goldenId)));
  put('view.other', briefRec(st.gd.chess('char_002_amiya')));
  const firstToken = Object.keys(backups.tokens ?? {})[0] ?? 'nope';
  const tokRec = st.gd.token(firstToken);
  put('view.token', tokRec ? { name: tokRec.name ?? null, deployLimit: tokRec.deployLimit ?? null } : null);
  put('pick.base', st.diyPickOf(sl.baseId));
  put('pick.golden', st.diyPickOf(sl.goldenId));
  put('pick.other', st.diyPickOf('nope'));
  put('placeable', st.gd.placeableTokens(sl.baseId, { potential: 6 }));
}

// ---- 自选库存 --------------------------------------------------------------------------------------------------------
{
  const { st } = makeDiy();
  st.setDiy({ [slotA]: pickA, [slotB]: pickB }, { kitted: () => true });
  const recA = st._diyRecords.get(slotInfo(slotA).baseId);
  const allOff = new Set(recA.bonds ?? []);
  st.initDiyStock(allOff);
  put('stock.banned', { banned: st.diyBanned, snap: st.diyStock.snapshot() });

  const { st: s2 } = makeDiy();
  s2.setDiy({ [slotA]: pickA, [slotB]: pickB }, { kitted: () => true });
  s2.initDiyStock(new Set());
  put('stock.all', { banned: s2.diyBanned, snap: s2.diyStock.snapshot() });
  put('stock.caps', [s2.diyStock.cap(slotInfo(slotA).baseId), s2.diyStock.left(slotInfo(slotA).baseId)]);
  put('stock.has', [s2.diyStock.has(slotInfo(slotA).baseId), s2.diyStock.has('nope')]);
  put('stock.take', [s2.diyStock.take(slotInfo(slotA).baseId, 2), s2.diyStock.left(slotInfo(slotA).baseId),
    s2.diyStock.give(slotInfo(slotA).baseId, 99), s2.diyStock.left(slotInfo(slotA).baseId)]);
  put('stock.poolOf', s2.poolOf(slotInfo(slotA).baseId) === s2.diyStock);
}

// ---- 抽签条目 --------------------------------------------------------------------------------------------------------
{
  const { st } = makeDiy();
  st.setDiy({ [slotA]: pickA, [slotB]: pickB }, { kitted: () => true });
  st.initDiyStock(new Set());
  st.shop.level = 4;
  put('entries.low', st.diyRollEntries()?.map(([id]) => id) ?? null);
  st.shop.level = 6;
  put('entries.high', st.diyRollEntries()?.map(([id]) => id) ?? null);
  put('entries.stock', st.diyStockEntries()?.map(([id]) => id) ?? null);
  st.diyStock.take(slotInfo(slotA).baseId, 999, { overdraw: true });
  put('entries.drained', st.diyRollEntries()?.map(([id]) => id) ?? null);
}

writeFileSync(OUT, JSON.stringify({ items: Object.keys(got).sort().map((name) => ({ name, want: got[name] })) }, null, 1));
console.log('wrote', OUT, Object.keys(got).length, 'items');
