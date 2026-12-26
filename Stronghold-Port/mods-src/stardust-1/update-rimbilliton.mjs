// mods-src/stardust-1/update-rimbilliton.mjs
// 2026-12-11：雷姆必拓名单/阶级调整
//   蜜莓：调和 → 聚合
//   暴行：3 → 2 阶，移除助力
//   莱伊：5 → 4 阶
//   珊比：4 → 5 阶
//   寒芒克洛丝：3 阶，雷姆必拓 + 迅捷
// 用法：node mods-src/stardust-1/update-rimbilliton.mjs && node mods-src/stardust-1/build.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const CONFIG = join(VDIR, 'config.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const BOND = 'D:/Stronghold-Protocol/工作区/Stronghold-Port/mods-src/stardust-1/bonds/rimbillitonShip.json';
const TABLE = join(process.env.TEMP, 'ak-character-table.json');
const ROOT = join(APP, 'data', 'chess.json');

const chess = JSON.parse(readFileSync(CHESS, 'utf8'));
const config = JSON.parse(readFileSync(CONFIG, 'utf8'));
const root = JSON.parse(readFileSync(ROOT, 'utf8'));
const garrisons = JSON.parse(readFileSync(GARRISONS, 'utf8'));
let table = null;
try { table = JSON.parse(readFileSync(TABLE, 'utf8')); } catch { console.warn('warn: 缺少 ak-character-table.json，跳过属性重算'); }

// 与 add-crossversion-operators.mjs 相同：按 character_table 属性帧取指定状态的面板。
function statsAt(charId, status) {
  const u = table && table[charId];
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
  const mix = (k) => {
    const va = Number(a.data[k]) || 0, vb = Number(b.data[k]) || 0;
    return va + (vb - va) * t;
  };
  const raw = a.data;
  return {
    stats: {
      maxHp: Math.round(mix('maxHp')),
      atk: Math.round(mix('atk')),
      def: Math.round(mix('def')),
      res: mix('magicResistance'),
      cost: raw.cost,
      blockCnt: raw.blockCnt,
      bat: raw.baseAttackTime,
      aspd: raw.attackSpeed,
      respawnTime: raw.respawnTime,
      spRecovery: raw.spRecoveryPerSec,
      hpRecoveryPerSec: raw.hpRecoveryPerSec,
      moveSpeed: raw.moveSpeed,
      tauntLevel: raw.tauntLevel,
      massLevel: raw.massLevel,
      deployLimit: raw.maxDeployCount,
      deckStack: raw.maxDeckStackCnt,
    },
    immunities: {
      stun: !!raw.stunImmune, silence: !!raw.silenceImmune, sleep: !!raw.sleepImmune,
      frozen: !!raw.frozenImmune, levitate: !!raw.levitateImmune,
    },
  };
}

const changes = {
  char_449_glider: { replaceBond: ['maniShip', 'docShip'] },
  char_230_savage: { tier: 2, removeBond: 'deputShip' },
  char_4117_ray: { tier: 4 },
  char_4235_thumpy: { tier: 5 },
  char_1021_kroos2: {
    tier: 3,
    bonds: ['rimbillitonShip', 'swiftShip'],
    // 面板与特性沿用根数据记录（含信赖加成），不用角色表裸值重算。
    fromRoot: true,
    // 特质走 garrison（garrisonIds → garrisons.json），不是 chess.trait（那是“特性”）。
    garrison: {
      desc: '<战斗中>造成的伤害变为弱点伤害（根据敌人的防御力与法术抗性变换伤害类型）',
      descRaw: '<战斗中>造成的伤害变为弱点伤害（根据敌人的防御力与法术抗性变换伤害类型）',
    },
  },
};

const report = [];
for (const rec of Object.values(chess)) {
  if (!rec || !rec.charId || !changes[rec.charId]) continue;
  const c = changes[rec.charId];
  const which = rec.isGolden ? 'golden' : 'normal';
  if (c.tier) {
    rec.tier = c.tier;
    const price = config.economy?.chessPrice?.[String(c.tier)];
    const sell = config.economy?.chessSell?.[String(c.tier)];
    if (price) rec.price = price[which];
    if (sell) rec.sellPrice = sell[which];
    // 阶级对应状态（精一60 / 精二1 …）：状态与面板一起按新阶级重算。
    const st = config.economy?.chessStatus?.[String(c.tier)]?.[which];
    if (c.fromRoot) {
      const src = Object.values(root).find((v) => v && v.charId === rec.charId && !!v.isGolden === !!rec.isGolden);
      if (src) {
        rec.status = JSON.parse(JSON.stringify(src.status));
        rec.stats = JSON.parse(JSON.stringify(src.stats));
        rec.immunities = JSON.parse(JSON.stringify(src.immunities));
        rec.trait = JSON.parse(JSON.stringify(src.trait));
      }
    } else if (st && table) {
      const status = { phase: st.phase, level: st.level, skillLevel: st.skillLevel, equipLevel: st.equipLevel };
      const cur = rec.status || {};
      if (cur.phase !== status.phase || cur.level !== status.level
        || cur.skillLevel !== status.skillLevel || cur.equipLevel !== status.equipLevel) {
        const calc = statsAt(rec.charId, status);
        if (calc) {
          rec.status = status;
          rec.stats = calc.stats;
          rec.immunities = calc.immunities;
        }
      }
    }
  }
  if (c.bonds) rec.bonds = c.bonds.slice();
  if (c.removeBond) rec.bonds = (rec.bonds || []).filter((b) => b !== c.removeBond);
  if (c.replaceBond) {
    const [from, to] = c.replaceBond;
    rec.bonds = (rec.bonds || []).map((b) => (b === from ? to : b));
    if (!rec.bonds.includes(to)) rec.bonds.push(to);
  }
  if (c.garrison) {
    const gid = 'garrison_x_stardust_' + rec.charId.replace(/^char_/, '').replace(/_/g, '') + '_a';
    rec.garrisonIds = [gid];
    if (!garrisons[gid]) {
      garrisons[gid] = {
        garrisonId: gid,
        desc: c.garrison.desc,
        descRaw: c.garrison.descRaw,
        eventType: 'IN_BATTLE',
        eventTypeDesc: '持续叠加',
        eventTypeIcon: 'icon_bond',
        effectType: 'STARDUST_KROOS2_TRAIT',
        effectKey: 'STARDUST_KROOS2_TRAIT',
        battleRuneKey: null,
        charLevel: 0,
        bb: {},
        bbStr: {},
        owners: [],
      };
    } else {
      garrisons[gid].desc = c.garrison.desc;
      garrisons[gid].descRaw = c.garrison.descRaw;
    }
    const g = garrisons[gid];
    if (!g.owners.includes(rec.chessId)) g.owners.push(rec.chessId);
  }
  report.push(`${rec.chessId} ${rec.name} tier=${rec.tier} price=${rec.price} bonds=${rec.bonds.join(',')}`);
}

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(GARRISONS, JSON.stringify(garrisons));

// 盟约显式成员表：加入寒芒克洛丝，保留原有 9 人。
const mod = JSON.parse(readFileSync(BOND, 'utf8'));
const ids = Array.isArray(mod.members?.ids) ? mod.members.ids.slice() : [];
if (!ids.includes('chess_x_stardust_1021kroos2_a')) ids.push('chess_x_stardust_1021kroos2_a');
mod.members = { mode: 'explicit', ids };
writeFileSync(BOND, JSON.stringify(mod, null, 2) + '\n');

console.log(report.join('\n'));
console.log(`rimbilliton members: ${ids.length}`);
