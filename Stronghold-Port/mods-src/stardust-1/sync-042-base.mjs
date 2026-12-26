// mods-src/stardust-1/sync-042-base.mjs
// 把星尘版本的官方基座同步到 0.4.2（第三期下半）的干员池与修正：
//   1) 官方 chess 槽位整体轮替：移除 矩/乌有，加入 镜匠/截云/诗怀雅；按 charId 对齐，
//      保留星尘的 status.equipLevel / module.level，并把 0.4.2 的盟约增删增量合并进现有 bonds；
//   2) 基座 config：defaultBandId / defaultStartLp 跟随 v3_1_1；
//   3) waves：把 v3_1 在 0.4.2 的修正（blockCnt）补进星尘；
//   4) 六个自定义盟约的成员 id 按 charId 重映射到新槽位。
// 用法（升级后按顺序跑一次）：
//   node mods-src/stardust-1/sync-042-base.mjs
//   node mods-src/stardust-1/adjust-modules.mjs
//   node mods-src/stardust-1/build.mjs
import { readFileSync, writeFileSync, readdirSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..');
const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const OLD = join(APP, 'data', 'versions', 'act3autochess-v3_1');
const NEW = join(APP, 'data', 'versions', 'act3autochess-v3_1_1');

const readJson = (p) => JSON.parse(readFileSync(p, 'utf8'));
const writeJson = (p, v) => writeFileSync(p, JSON.stringify(v));
const clone = (v) => JSON.parse(JSON.stringify(v));

const oldChess = readJson(join(VDIR, 'chess.json'));
const v31 = readJson(join(OLD, 'chess.json'));
const v311 = readJson(join(NEW, 'chess.json'));

const keyOf = (c) => `${c.charId}|${c.isGolden ? 'b' : 'a'}`;
const byKey = (obj) => {
  const m = new Map();
  for (const v of Object.values(obj)) if (v && v.charId) m.set(keyOf(v), v);
  return m;
};
const oldByKey = byKey(oldChess);
const v31ByKey = byKey(v31);

// 槽位重映射：旧 chessId → 同一 charId 在 0.4.2 的普通槽位
const newByChar = new Map();
for (const v of Object.values(v311)) if (!v.isGolden) newByChar.set(v.charId, v);
const remapId = (id) => {
  const rec = oldChess[id];
  if (!rec) return null;
  if (id.startsWith('chess_x_stardust_')) return id;
  const next = newByChar.get(rec.charId);
  return next ? next.chessId : null;
};

const out = {};
const changedBond = [];
const preserved = [];

for (const [id, rec] of Object.entries(v311)) {
  const next = clone(rec);
  const old = oldByKey.get(keyOf(rec));
  if (!old) { out[id] = next; continue; }

  // 0.4.2 相对 0.4.1 的官方盟约增删（按 charId 对齐，不看槽位）
  const prev = v31ByKey.get(keyOf(rec));
  let bonds = Array.isArray(old.bonds) ? old.bonds.slice() : [];
  if (prev) {
    const prevBonds = Array.isArray(prev.bonds) ? prev.bonds : [];
    const nextBonds = Array.isArray(rec.bonds) ? rec.bonds : [];
    const add = nextBonds.filter((b) => !prevBonds.includes(b));
    const remove = prevBonds.filter((b) => !nextBonds.includes(b));
    const before = bonds.join(',');
    bonds = bonds.filter((b) => !remove.includes(b));
    for (const b of add) if (!bonds.includes(b)) bonds.push(b);
    if (before !== bonds.join(',')) changedBond.push(`${rec.name}: ${before} -> ${bonds.join(',')}`);
  }
  next.bonds = bonds;

  // 保留星尘的模组养成（equipLevel / module.level）
  if (old.status && old.status.equipLevel != null)
    next.status = { ...(next.status || {}), equipLevel: old.status.equipLevel };
  if (old.module && typeof old.module === 'object') {
    next.module = {
      ...(next.module || {}),
      level: old.module.level,
      active: old.module.active,
    };
  }
  preserved.push(rec.name);
  out[id] = next;
}

// 星尘自建干员原样保留
for (const [id, rec] of Object.entries(oldChess))
  if (id.startsWith('chess_x_stardust_')) out[id] = rec;

writeJson(join(VDIR, 'chess.json'), out);

// 基座 config
const config = readJson(join(VDIR, 'config.json'));
const newConfig = readJson(join(NEW, 'config.json'));
config.economy = config.economy || {};
config.economy.defaultBandId = newConfig.economy.defaultBandId;
config.economy.defaultStartLp = newConfig.economy.defaultStartLp;
// 星极的 2 合 1 等按槽位写的覆盖也要跟着轮替
if (config.economy.mergeCountOverrides) {
  const next = {};
  for (const [id, v] of Object.entries(config.economy.mergeCountOverrides)) {
    const mapped = remapId(id);
    next[mapped || id] = v;
  }
  config.economy.mergeCountOverrides = next;
}
writeJson(join(VDIR, 'config.json'), config);

// waves：只把 v3_1 在 0.4.2 的 blockCnt 修正补进来
const waves = readJson(join(VDIR, 'waves.json'));
const v31Waves = readJson(join(OLD, 'waves.json'));
let waveFix = 0;
const walk = (dst, src, path) => {
  if (src === null || typeof src !== 'object') return;
  for (const [k, v] of Object.entries(src)) {
    if (v !== null && typeof v === 'object') walk(dst?.[k], v, `${path}.${k}`);
    else if (dst && dst[k] !== v) { dst[k] = v; waveFix++; }
  }
};
for (const key of ['act3autochess_h07_11', 'act3autochess_h07_11_s']) {
  const src = v31Waves[key]?.overrides?.enemy_2124_dyjsfg?.stats?.blockCnt;
  const dst = waves[key]?.overrides?.enemy_2124_dyjsfg?.stats;
  if (src != null && dst && dst.blockCnt !== src) { dst.blockCnt = src; waveFix++; }
}
writeJson(join(VDIR, 'waves.json'), waves);

// 六个盟约的成员 id 按 charId 重映射到新槽位
const BOND_DIR = join(ROOT, 'mods-src', 'stardust-1', 'bonds');
let remapped = 0;
for (const file of readdirSync(BOND_DIR).filter((f) => f.endsWith('.json'))) {
  const p = join(BOND_DIR, file);
  const mod = readJson(p);
  if (mod.members?.mode !== 'explicit' || !Array.isArray(mod.members.ids)) continue;
  const ids = [];
  for (const id of mod.members.ids) {
    const mapped = remapId(id);
    if (!mapped) throw new Error(`${file}: cannot remap ${id}`);
    if (!ids.includes(mapped)) ids.push(mapped);
    if (mapped !== id) remapped++;
  }
  mod.members.ids = ids;
  writeFileSync(p, JSON.stringify(mod, null, 2) + '\n');
}

console.log(`chess: ${Object.keys(out).length} records (was ${Object.keys(oldChess).length})`);
console.log(`bond deltas: ${changedBond.length}`);
console.log(changedBond.slice(0, 25).join('\n'));
console.log(`config: band=${config.economy.defaultBandId} lp=${config.economy.defaultStartLp}`);
console.log(`waves fixes: ${waveFix}`);
console.log(`bond roster ids remapped: ${remapped}`);
