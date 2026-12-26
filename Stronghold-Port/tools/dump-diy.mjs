// shared/diy.js 的对拍基线：真实 backups.json + chess.json。
// 用法：node tools/dump-diy.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as D from '../reference/app/shared/diy.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/diy.dump.json');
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
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const slotIds = D.diySlotIds(data);
const slots = slotIds.map((id) => ({ id, out: canon(D.diySlot(id, data)), golden: canon(D.diySlot(D.diySlot(id, data).goldenId, data)) }));

const locked = [];
for (const tier of [5, 6]) {
  for (const cid of (backups.diy.prototypes?.[tier] ?? []).slice(0, 6)) {
    locked.push({ tier, cid, out: D.lockedSelection(data, tier, cid) });
  }
}

const pools = [5, 6].map((t) => ({ t, all: D.diyPool(t, { data }), kitted: D.diyPool(t, { data, kitted: (id) => id !== 'char_017_huang' }) }));

const checks = [];
// audit-040 按 `name` 配对基线；早期这里没写名字，导致整段被当成同一条「undefined」比较。
const addCheck = (slot, pick, out) => checks.push({ name: 'check-' + checks.length + ':' + slot, slot, pick, out });
for (const id of slotIds) {
  const sl = D.diySlot(id, data);
  const proto = (backups.diy.prototypes?.[sl.tier] ?? [])[0];
  if (proto) {
    const lk = D.lockedSelection(data, sl.tier, proto);
    if (lk) {
      addCheck(id, { charId: proto, skillIndex: lk.skillIndex, uniEquipId: lk.uniEquipId },
        canon(D.checkDiyPick(id, { charId: proto, skillIndex: lk.skillIndex, uniEquipId: lk.uniEquipId }, data)));
      addCheck(id, { charId: proto, skillIndex: lk.skillIndex + 1 },
        canon(D.checkDiyPick(id, { charId: proto, skillIndex: lk.skillIndex + 1 }, data)));
    }
  }
  // 自持：找第一个在该槽两形态都有 form 的 ownedPool 成员
  for (const cid of backups.diy.ownedPool.slice(0, 20)) {
    const f = sl.normal ? (backups.units?.[cid]?.forms?.[statusKeyOf(sl.normal.status)] ?? null) : null;
    if (!f) continue;
    const sk = f.skills?.[0]?.index ?? 0;
    addCheck(id, { charId: cid, skillIndex: sk }, canon(D.checkDiyPick(id, { charId: cid, skillIndex: sk }, data)));
    addCheck(id, { charId: cid, uniEquipId: 'none' }, canon(D.checkDiyPick(id, { charId: cid, uniEquipId: 'none' }, data)));
    break;
  }
}
addCheck('nope', null, canon(D.checkDiyPick('nope', null, data)));

function statusKeyOf(st) { return `${st?.phase ?? 0}/${st?.level ?? 1}/${st?.skillLevel ?? 1}/${st?.equipLevel ?? 0}`; }

const records = [];
for (const id of slotIds) {
  const sl = D.diySlot(id, data);
  const proto = (backups.diy.prototypes?.[sl.tier] ?? [])[0];
  const lk = proto ? D.lockedSelection(data, sl.tier, proto) : null;
  if (lk) {
    const pick = { charId: proto, skillIndex: lk.skillIndex, uniEquipId: lk.uniEquipId };
    records.push({ id, pick, elite: false, pot: null, out: canon(D.diyRecord(id, pick, { data })) });
    records.push({ id, pick, elite: true, pot: 6, out: canon(D.diyRecord(id, pick, { data, elite: true, potential: 6 })) });
  }
  // 自持选择的组成记录（走 atPotential 降档）
  for (const cid of backups.diy.ownedPool.slice(0, 20)) {
    const f = sl.normal ? (backups.units?.[cid]?.forms?.[statusKeyOf(sl.normal.status)] ?? null) : null;
    if (!f || !f.skills?.length) continue;
    const pick = { charId: cid, skillIndex: f.skills[0].index };
    for (const pot of [null, 1, 6]) {
      const rec = D.diyRecord(id, pick, { data, potential: pot });
      if (!rec) continue;
      records.push({ id, pick, elite: false, pot, out: canon(rec) });
    }
    break;
  }
}

const rosters = [];
const mk = (picks) => JSON.parse(JSON.stringify(picks));
const a = slotIds[0], b = slotIds[1], c = slotIds[2] ?? slotIds[0];
const pickFor = (slotId) => {
  const sl = D.diySlot(slotId, data);
  const proto = (backups.diy.prototypes?.[sl.tier] ?? [])[0];
  const lk = proto ? D.lockedSelection(data, sl.tier, proto) : null;
  return lk ? { charId: proto, skillIndex: lk.skillIndex, uniEquipId: lk.uniEquipId } : null;
};
const p1 = pickFor(a), p2 = pickFor(b), p3 = pickFor(c);
for (const picks of [
  { [a]: p1 },
  { [a]: p1, [b]: p2 },
  { [a]: p1, [b]: p1 },
  { [c]: p3 },
  { nope: p1 },
  { [a]: null },
  { [a]: { charId: p1?.charId, skillIndex: 99 } },
]) {
  rosters.push({ picks: mk(picks), out: canon(D.validateDiyPicks(picks, { data })) });
}

const dump = {
  slotIds,
  slots,
  locked,
  pools,
  checks,
  records,
  rosters,
  modFlag: ['ISW-A', 'SO-A', 'RA-B', 'SPC-X', '', null].map((t) => t),
};
// 模组类型过滤：用真实模组记录
const mods = [];
for (const cid of backups.diy.ownedPool.slice(0, 10)) {
  const forms = backups.units?.[cid]?.forms ?? {};
  for (const k of Object.keys(forms)) for (const m of forms[k].modules ?? []) {
    if (mods.length < 12) mods.push({ m, out: D.isDiyModule(m) });
  }
}
dump.mods = mods;

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify(dump), 'utf8');
console.log('wrote', OUT, 'slots', slots.length, 'checks', checks.length, 'records', records.length, 'rosters', rosters.length);
