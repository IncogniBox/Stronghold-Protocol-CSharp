// mods-src/stardust-1/add-texas-trader.mjs
// 2026-12-11：调度员（traderShip）成员由「晓歌」换成「德克萨斯」。
//   星尘版本没有德克萨斯，且 chess_char_1_08_a 这个 id 在星尘里分给了深靛，
//   所以从根数据克隆成 chess_x_stardust_102texas_a/_b，并追加盟约 traderShip。
// 用法：node mods-src/stardust-1/add-texas-trader.mjs && node mods-src/stardust-1/build.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const CONFIG = join(VDIR, 'config.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const ROOT = join(APP, 'data', 'chess.json');
const TRADER = join(import.meta.dirname, 'bonds', 'traderShip.json');
const TABLE = join(process.env.TEMP, 'ak-character-table.json');

const chess = JSON.parse(readFileSync(CHESS, 'utf8'));
const config = JSON.parse(readFileSync(CONFIG, 'utf8'));
const garrisons = JSON.parse(readFileSync(GARRISONS, 'utf8'));
const root = JSON.parse(readFileSync(ROOT, 'utf8'));
const clone = (v) => JSON.parse(JSON.stringify(v));

// 与 update-rimbilliton.mjs 相同：按角色表属性帧取指定状态的面板。
function statsAt(charId, status) {
  let table = null;
  try { table = JSON.parse(readFileSync(TABLE, 'utf8')); } catch { return null; }
  const u = table[charId];
  if (!u) return null;
  const frames = u.phases[status.phase - 1].attributesKeyFrames;
  const level = status.level;
  let a = frames[0], b = frames[frames.length - 1];
  if (level <= a.level) b = a;
  else if (level >= b.level) a = b;
  else {
    for (let i = 1; i < frames.length; i++) {
      if (frames[i].level >= level) { a = frames[i - 1]; b = frames[i]; break; }
    }
  }
  const t = a === b ? 0 : (level - a.level) / (b.level - a.level);
  const mix = (k) => (Number(a.data[k]) || 0) + ((Number(b.data[k]) || 0) - (Number(a.data[k]) || 0)) * t;
  const raw = a.data;
  return {
    stats: {
      maxHp: Math.round(mix('maxHp')), atk: Math.round(mix('atk')), def: Math.round(mix('def')),
      res: mix('magicResistance'), cost: raw.cost, blockCnt: raw.blockCnt, bat: raw.baseAttackTime,
      aspd: raw.attackSpeed, respawnTime: raw.respawnTime, spRecovery: raw.spRecoveryPerSec,
      hpRecoveryPerSec: raw.hpRecoveryPerSec, moveSpeed: raw.moveSpeed, tauntLevel: raw.tauntLevel,
      massLevel: raw.massLevel, deployLimit: raw.maxDeployCount, deckStack: raw.maxDeckStackCnt,
    },
    immunities: {
      stun: !!raw.stunImmune, silence: !!raw.silenceImmune, sleep: !!raw.sleepImmune,
      frozen: !!raw.frozenImmune, levitate: !!raw.levitateImmune,
    },
  };
}

const CHAR = 'char_102_texas';
const idA = 'chess_x_stardust_102texas_a';
const idB = 'chess_x_stardust_102texas_b';

let maxIdentifier = 0, maxSort = 0;
for (const v of Object.values(chess)) {
  maxIdentifier = Math.max(maxIdentifier, Number(v.identifier) || 0);
  maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
}

const report = [];

// 1) 深靛（星尘里占用了 chess_char_1_08_a）恢复原盟约，别把调度员挂给她。
for (const id of ['chess_char_1_08_a', 'chess_char_1_08_b']) {
  const v = chess[id];
  if (!v) continue;
  v.bonds = (v.bonds || []).filter((b) => b !== 'traderShip');
  report.push(`${id} ${v.name} bonds=${v.bonds.join(',')}`);
}

// 2) 晓歌退出调度员。
for (const id of ['chess_x_stardust_497ctable_a', 'chess_x_stardust_497ctable_b']) {
  const v = chess[id];
  if (!v) continue;
  v.bonds = (v.bonds || []).filter((b) => b !== 'traderShip');
  report.push(`${id} ${v.name} bonds=${v.bonds.join(',')}`);
}

// 3) 德克萨斯：2 阶、仅【调度员】，特质改为售出时调度员 +4（触发 1 次后升级，至多 +8）。
const TIER = 2;
const BASE = 'garrison_x_stardust_102texas';
const gidA = BASE + '_a';
const gidB = BASE + '_b';
const DESC = {
  a: '<售出时>【调度员】层数+4（触发1次后升级，至多【调度员】层数+8）',
  b: '<售出时>【调度员】层数+4（触发1次后升级，至多【调度员】层数+8）',
};
for (const [gid, key, owner] of [[gidA, 'a', idA], [gidB, 'b', idB]]) {
  garrisons[gid] = {
    garrisonId: gid,
    desc: DESC[key],
    descRaw: DESC[key],
    eventType: 'SERVER_CHESS_SOLD',
    eventTypeDesc: '持续叠加',
    eventTypeIcon: 'icon_bond',
    effectType: 'STARDUST_DOC_TRAIT',
    effectKey: 'STARDUST_DOC_TRAIT',
    battleRuneKey: null,
    charLevel: 0,
    bb: {},
    bbStr: { garrison_key: gid },
    owners: [owner],
  };
}

for (const isGold of [false, true]) {
  const id = isGold ? idB : idA;
  let v = chess[id];
  if (!v) {
    const src = Object.values(root).find((x) => x && x.charId === CHAR && !!x.isGolden === isGold);
    if (!src) { report.push(`source missing ${CHAR} golden=${isGold}`); continue; }
    v = clone(src);
    v.chessId = id;
    v.baseId = idA;
    v.goldenId = idB;
    v.isGolden = isGold;
    v.upgradeChessId = isGold ? null : idB;
    v.identifier = ++maxIdentifier;
    v.shopSortId = ++maxSort;
    v.visible = true;
    v.isHidden = false;
    chess[id] = v;
  }
  v.tier = TIER;
  v.upgradeNum = isGold ? 0 : (config.economy.mergeCount ?? 3);
  const price = config.economy?.chessPrice?.[String(TIER)];
  const sell = config.economy?.chessSell?.[String(TIER)];
  if (price) v.price = price[isGold ? 'golden' : 'normal'];
  if (sell) v.sellPrice = sell[isGold ? 'golden' : 'normal'];
  const st = config.economy?.chessStatus?.[String(TIER)]?.[isGold ? 'golden' : 'normal'];
  if (st) {
    const status = { phase: st.phase, level: st.level, skillLevel: st.skillLevel, equipLevel: st.equipLevel };
    const calc = statsAt(CHAR, status);
    // 根数据的面板带信赖/潜能加成；用「根数据 / 角色表同一状态」的比例缩放新面板，保持同一口径。
    const srcRoot = Object.values(root).find((x) => x && x.charId === CHAR && !!x.isGolden === isGold);
    const base = srcRoot ? statsAt(CHAR, srcRoot.status) : null;
    v.status = status;
    if (calc) {
      if (base && srcRoot) {
        for (const k of ['maxHp', 'atk', 'def', 'res']) {
          const before = base.stats[k], after = calc.stats[k], old = srcRoot.stats[k];
          if (before > 0 && after > 0 && old > 0) {
            const scaled = after * (old / before);
            calc.stats[k] = k === 'res' ? scaled : Math.round(scaled);
          }
        }
      }
      v.stats = calc.stats;
      v.immunities = calc.immunities;
    }
  }
  v.bonds = ['traderShip'];
  v.garrisonIds = [isGold ? gidB : gidA];
  report.push(`${id} ${v.name} tier=${v.tier} price=${v.price} bonds=${v.bonds.join(',')} status=${JSON.stringify(v.status)} hp=${v.stats.maxHp} atk=${v.stats.atk}`);
}

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(GARRISONS, JSON.stringify(garrisons));

// 4) 盟约成员表：调度员用德克萨斯。
const mod = JSON.parse(readFileSync(TRADER, 'utf8'));
mod.members = mod.members || {};
mod.members.ids = (mod.members.ids || [])
  .filter((x) => x !== 'chess_x_stardust_497ctable_a' && x !== 'chess_char_1_08_a');
if (!mod.members.ids.includes(idA)) mod.members.ids.unshift(idA);
writeFileSync(TRADER, JSON.stringify(mod, null, 2) + '\n');

console.log(report.join('\n'));
console.log('traderShip ids: ' + mod.members.ids.join(','));
