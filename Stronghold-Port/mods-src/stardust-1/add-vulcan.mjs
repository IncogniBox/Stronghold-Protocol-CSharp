// mods-src/stardust-1/add-vulcan.mjs
// 第六批：火神（char_163_hpsts）。《新增附加盟约》指定：2 阶、崩解 + 坚守。
// 星尘基座与本机 backups 都没有她的单位记录，这里用官方 character_table / skill_table 现场生成
// 普通/精锐两条 chess 记录（属性帧 + 7 级技能黑板），素材从 Aceship/Arknight-Images 下载。
// 用法：node mods-src/stardust-1/add-vulcan.mjs
import { readFileSync, writeFileSync, mkdirSync, existsSync } from 'node:fs';
import { join, dirname } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const CONFIG = join(VDIR, 'config.json');
const ASSETS = join(APP, 'data', 'assets.json');
const PUBLIC = join(APP, 'public');
const CHAR = 'char_163_hpsts';
const MIRROR = 'https://gh-proxy.com/https://raw.githubusercontent.com/Aceship/Arknight-Images/main';

const chess = JSON.parse(readFileSync(CHESS, 'utf8'));
const config = JSON.parse(readFileSync(CONFIG, 'utf8'));
const assets = JSON.parse(readFileSync(ASSETS, 'utf8'));
const table = JSON.parse(readFileSync(join(process.env.TEMP, 'ak-character-table.json'), 'utf8'));
const skills = JSON.parse(readFileSync(join(process.env.TEMP, 'ak-skill-table.json'), 'utf8'));

const u = table[CHAR];
const TIER = 2;
const BONDS = ['quassusShip', 'steadShip'];
const idA = 'chess_x_stardust_163hpsts_a';
const idB = 'chess_x_stardust_163hpsts_b';
if (chess[idA] || chess[idB]) {
  // 棋子已在、但 assets.json 被官方更新覆盖掉了美术条目时，只补素材与清单。
  if (assets.chars?.[CHAR]) { console.log('already exists'); process.exit(0); }
  console.log('chess exists, restoring art manifest');
}

function statsAt(status) {
  const frames = u.phases[status.phase - 1].attributesKeyFrames;
  const level = status.level;
  let a = frames[0], b = frames[frames.length - 1];
  if (level <= a.level) b = a;
  else if (level >= b.level) a = b;
  else for (let i = 1; i < frames.length; i++) if (frames[i].level >= level) { a = frames[i - 1]; b = frames[i]; break; }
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

function strip(desc, bb) {
  return String(desc || '')
    .replace(/<[^>]+>/g, '')
    .replace(/\{(\w+)(?::([^}]+))?\}/g, (_, k, f) => {
      const v = bb[k];
      if (typeof v !== 'number') return '';
      if (String(f || '').includes('%')) return (v * 100).toFixed(0) + '%';
      return String(v);
    });
}

function skillRecord(sk, levelIndex, status, index) {
  const lv = sk.levels[Math.max(0, Math.min(sk.levels.length - 1, levelIndex))];
  const bb = {};
  for (const x of lv.blackboard || []) bb[x.key] = x.value;
  const sp = lv.spData || {};
  const manual = /INCREASE/.test(sp.spType || '') || (sp.spCost || 0) > 0;
  return {
    skillId: sk.skillId,
    iconId: sk.skillId,
    name: lv.name || sk.skillId,
    level: status.skillLevel,
    desc: strip(lv.description, bb),
    descRaw: lv.description || '',
    skillType: manual ? 'MANUAL' : 'AUTO',
    durationType: lv.durationType || 'NONE',
    duration: typeof lv.duration === 'number' ? lv.duration : -1,
    spType: sp.spType || 'INCREASE_WITH_TIME',
    spCost: sp.spCost ?? 0,
    initSp: sp.initSp ?? 0,
    maxChargeTime: sp.maxChargeTime ?? 1,
    increment: sp.increment ?? 1,
    bb, bbStr: {},
    rangeId: lv.rangeId || '1-1',
    rangeGrid: null,
    prefabId: lv.prefabId || sk.skillId,
    trigger: { rule: 'DEFAULT', rawRule: 'DEFAULT', customRangeGrid: null },
    index,
    overrideTokenKey: null,
  };
}

function mk(isGold, status, ident, sort) {
  const st = statsAt(status);
  const lvIndex = status.skillLevel >= 7 ? 6 : 3;
  const list = (u.skills || []).map((s, i) => skillRecord(skills[s.skillId], lvIndex, status, i));
  const first = list[0] || null;
  return {
    chessId: isGold ? idB : idA, baseId: idA, goldenId: idB, isGolden: isGold,
    tier: TIER, identifier: ident, isHidden: false, isDiy: false, visible: true,
    chessType: 'PRESET',
    backup: { charId: CHAR, tmplId: null, skillIndex: 0, uniEquipId: null, potRank: 0 },
    shopSortId: sort, charId: CHAR, name: u.name, appellation: 'Vulcan',
    rarity: 5, profession: u.profession, subProfessionId: u.subProfessionId,
    subProfessionName: '不屈者', position: u.position, nationId: u.nationId,
    bonds: BONDS.slice(), garrisonIds: [],
    price: (config.economy.chessPrice[String(TIER)] || {})[isGold ? 'golden' : 'normal'] ?? 3,
    sellPrice: 1, upgradeNum: isGold ? 0 : (config.economy.mergeCount ?? 3),
    upgradeChessId: isGold ? null : idB,
    status: { phase: status.phase, level: status.level, skillLevel: status.skillLevel, equipLevel: status.equipLevel },
    stats: st.stats, immunities: st.immunities,
    rangeId: '1-1', rangeGrid: [[0, 0], [0, 1]], dmgType: 'phys', attackKind: 'melee',
    projectile: 'none', canHitFly: false, targetPriority: null,
    trait: { desc: '无法被友方角色治疗', descRaw: '<@ba.kw>无法</>被友方角色治疗', bb: {}, bbStr: {}, rangeGrid: null },
    skill: first, talents: [], tokens: [], module: null,
    assets: { avatar: CHAR, portrait: isGold ? CHAR + '_2' : CHAR + '_1', spine: CHAR,
      skillIcon: first?.iconId || 'skchr_hpsts_1', subProfIcon: 'sub_unyield_icon' },
    skills: list,
  };
}

if (!chess[idA] && !chess[idB]) {
  let maxIdentifier = 0, maxSort = 0;
  for (const v of Object.values(chess)) {
    maxIdentifier = Math.max(maxIdentifier, Number(v.identifier) || 0);
    maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
  }
  const n = mk(false, config.economy.chessStatus[String(TIER)].normal, ++maxIdentifier, ++maxSort);
  const g = mk(true, config.economy.chessStatus[String(TIER)].golden, ++maxIdentifier, maxSort);
  chess[idA] = n;
  chess[idB] = g;
}

// ---- 素材 ----
function mkdirFor(f) { mkdirSync(dirname(f), { recursive: true }); }
async function dl(rel, dest) {
  const p = join(PUBLIC, dest);
  if (existsSync(p)) return true;
  const res = await fetch(`${MIRROR}/${rel}`);
  if (!res.ok) { console.log('! download', rel, res.status); return false; }
  mkdirFor(p);
  writeFileSync(p, Buffer.from(await res.arrayBuffer()));
  return true;
}
await Promise.all([
  dl(`avatars/${CHAR}.png`, `assets/char/avatar/${CHAR}.png`),
  dl(`avatars/${CHAR}_2.png`, `assets/char/avatar/${CHAR}_2.png`),
  dl(`portraits/${CHAR}_1.png`, `assets/char/portrait/${CHAR}_1.png`),
  dl(`portraits/${CHAR}_2.png`, `assets/char/portrait/${CHAR}_2.png`),
  ...['front', 'back'].flatMap((side) => ['skel', 'atlas', 'png'].map((ext) =>
    dl(`spineassets/character/${CHAR}/${side}/${CHAR}.${ext}`, `assets/spine/op/${CHAR}/${side}/${CHAR}.${ext}`))),
  dl('skills/skill_icon_skchr_hpsts_1.png', 'assets/skill/skchr_hpsts_1.png'),
  dl('skills/skill_icon_skchr_hpsts_2.png', 'assets/skill/skchr_hpsts_2.png'),
]);

const STD = {
  idle: 'Idle', deploy: 'Start', attack: { begin: null, loop: 'Attack', end: null }, attackDown: null,
  skill: { begin: null, loop: 'Skill_1', end: null, index: 0, idle: null }, die: 'Die', move: null, stun: null,
  skills: {
    0: { begin: null, loop: 'Skill_1', end: null, index: 0, idle: null },
    1: { begin: null, loop: 'Skill_2', end: null, index: 1, idle: null },
    2: { begin: null, loop: 'Attack', end: null, via: 'attack', index: 2, idle: null },
  },
};
const spine = (side) => ({
  skel: `/assets/spine/op/${CHAR}/${side}/${CHAR}.skel`,
  atlas: `/assets/spine/op/${CHAR}/${side}/${CHAR}.atlas`,
  textures: [`/assets/spine/op/${CHAR}/${side}/${CHAR}.png`],
  pma: false, anims: STD,
});
assets.chars = assets.chars || {};
assets.chars[CHAR] = {
  avatar: `/assets/char/avatar/${CHAR}.png`, avatarE2: `/assets/char/avatar/${CHAR}_2.png`,
  portrait: `/assets/char/portrait/${CHAR}_1.png`, portraitE2: `/assets/char/portrait/${CHAR}_2.png`,
  spine: { front: spine('front'), back: spine('back') },
};
assets.skills = assets.skills || {};
for (const id of ['skchr_hpsts_1', 'skchr_hpsts_2']) assets.skills[id] = `/assets/skill/${id}.png`;

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(ASSETS, JSON.stringify(assets));
console.log(`${idA} 火神 tier=${TIER} bonds=${BONDS.join(',')}`);
console.log('added 1 pair');
