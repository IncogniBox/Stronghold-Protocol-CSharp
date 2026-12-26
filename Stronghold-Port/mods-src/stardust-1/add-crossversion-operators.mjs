// mods-src/stardust-1/add-crossversion-operators.mjs
// 第三批：把其它官方版本里已有、但星尘版本没有的 4 名干员复制进来，
// 按文档重设阶级/羁绊，并用官方 character_table 的属性帧重算 stats。
// 用法：node mods-src/stardust-1/add-crossversion-operators.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const CONFIG = join(VDIR, 'config.json');
const TABLE = join(process.env.TEMP, 'ak-character-table.json');

const chess = JSON.parse(readFileSync(CHESS, 'utf8'));
const config = JSON.parse(readFileSync(CONFIG, 'utf8'));
const table = JSON.parse(readFileSync(TABLE, 'utf8'));

const NORMAL = join(APP, 'data', 'chess.json');
const ACT1 = join(APP, 'data', 'versions', 'act1autochess', 'chess.json');
const sources = {
  'char_311_mudrok': NORMAL,
  'char_230_savage': ACT1,
  'char_449_glider': ACT1,
  'char_348_ceylon': ACT1,
};

const specs = [
  { charId: 'char_311_mudrok', tier: 4, bonds: ['quassusShip', 'soloShip'] },
  { charId: 'char_230_savage', tier: 2, bonds: ['rimbillitonShip'] },
  { charId: 'char_449_glider', tier: 2, bonds: ['rimbillitonShip', 'docShip'] },
  { charId: 'char_348_ceylon', tier: 3, bonds: ['columbiaShip', 'maniShip'] },
];

const clone = (v) => JSON.parse(JSON.stringify(v));
let maxIdentifier = 0, maxSort = 0;
for (const v of Object.values(chess)) {
  maxIdentifier = Math.max(maxIdentifier, Number(v.identifier) || 0);
  maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
}

function statsAt(charId, status) {
  const u = table[charId];
  if (!u) throw new Error('no character_table ' + charId);
  const frames = u.phases[status.phase - 1].attributesKeyFrames;
  const level = status.level;
  const pick = (lvl) => frames.find((f) => f.level === lvl);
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

const added = [];
for (const s of specs) {
  const src = JSON.parse(readFileSync(sources[s.charId], 'utf8'));
  const normal = Object.values(src).find((v) => v && v.charId === s.charId && !v.isGolden);
  if (!normal) { console.log('source missing', s.charId); continue; }
  const golden = src[normal.goldenId];
  if (!golden) { console.log('golden missing', s.charId); continue; }

  const tier = s.tier;
  const short = s.charId.replace(/^char_/, '').replace(/_/g, '');
  const idA = `chess_x_stardust_${short}_a`;
  const idB = `chess_x_stardust_${short}_b`;
  if (chess[idA] || chess[idB]) { console.log('already exists', s.charId); continue; }
  const statusN = config.economy.chessStatus[String(tier)].normal;
  const statusG = config.economy.chessStatus[String(tier)].golden;
  const rec = (baseSrc, isGold, status) => {
    const v = clone(baseSrc);
    const st = statsAt(s.charId, status);
    v.chessId = isGold ? idB : idA;
    v.tier = tier;
    v.isGolden = isGold;
    v.baseId = idA;
    v.goldenId = idB;
    v.upgradeChessId = isGold ? null : idB;
    v.upgradeNum = isGold ? 0 : (config.economy.mergeCount ?? 3);
    v.price = (config.economy.chessPrice[String(tier)] || {})[isGold ? 'golden' : 'normal'] ?? v.price;
    v.sellPrice = (config.economy.chessSell[String(tier)] || {})[isGold ? 'golden' : 'normal'] ?? v.sellPrice;
    v.status = { phase: status.phase, level: status.level, skillLevel: status.skillLevel, equipLevel: status.equipLevel };
    v.stats = st.stats;
    v.immunities = st.immunities;
    v.bonds = s.bonds.slice();
    v.identifier = ++maxIdentifier;
    v.shopSortId = ++maxSort;
    v.visible = true;
    v.isHidden = false;
    return v;
  };

  const n = rec(normal, false, statusN);
  const g = rec(golden, true, statusG);
  chess[idA] = n;
  chess[idB] = g;
  added.push(`${idA} ${normal.name} tier=${tier} bonds=${s.bonds.join(',')}`);
}

writeFileSync(CHESS, JSON.stringify(chess));
console.log(added.join('\n'));
console.log('added ' + added.length + ' pairs');
