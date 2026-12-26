// mods-src/stardust-1/tara-operators.mjs
// 第八批：塔拉盟约的四名干员
//   苇草     char_261_sddrag  1 阶  塔拉 / 维多利亚
//   和弦     char_297_hamoni  2 阶  塔拉 / 维多利亚 / 奥术
//   焰影苇草 char_1020_reed2  5 阶  塔拉 / 维多利亚 / 精准
//   死芒     char_450_necras  6 阶  塔拉 / 激发
// 苇草 / 和弦 在本机任何版本的数据里都没有棋子记录，按官方 character_table 现场生成；
// 焰影苇草 / 死芒 分别从根数据的 chess_char_6_08_* 与 act1 的 chess_char_6_10_* 复制（技能与天赋沿用官方）。
// 特质写进 garrisons.json：苇草 / 和弦 走引擎的 SERVER_ADD_BOND（休整期结束加层），
// 焰影苇草 / 死芒 只做展示（战斗行为在 C# StardustTraits）。
// 素材：头像 / 立绘 / 技能图标取 yuanyan3060 镜像，Spine 取 fexli 镜像（只补缺的）。
// 用法：node mods-src/stardust-1/tara-operators.mjs
import { readFileSync, writeFileSync, mkdirSync, existsSync } from 'node:fs';
import { join, dirname } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const CONFIG = join(VDIR, 'config.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const ASSETS = join(APP, 'data', 'assets.json');
const ROOT_CHESS = join(APP, 'data', 'chess.json');
const ACT1_CHESS = join(APP, 'data', 'versions', 'act1autochess', 'chess.json');
const PUBLIC = join(APP, 'public');
const EXCEL = 'D:/Ark/1/_excel_tmp/zh_CN/gamedata/excel/';
const MIRROR_Y = 'https://gh-proxy.com/https://raw.githubusercontent.com/yuanyan3060/ArknightsGameResource/main/';
const MIRROR_F = 'https://gh-proxy.com/https://raw.githubusercontent.com/fexli/ArknightsResource/main/spine/';

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const chess = read(CHESS);
const config = read(CONFIG);
const bonds = read(BONDS);
const garrisons = read(GARRISONS);
const assets = read(ASSETS);
const rootChess = read(ROOT_CHESS);
const act1 = read(ACT1_CHESS);
const table = read(join(EXCEL, 'character_table.json'));
const skillTable = read(join(EXCEL, 'skill_table.json'));
const rangeTable = read(join(EXCEL, 'range_table.json'));
const clone = (v) => JSON.parse(JSON.stringify(v));
const strip = (s) => String(s || '').replace(/<[^>]*>/g, '');
const FORCE = process.argv.includes('--force');

const SPECS = [
  {
    charId: 'char_261_sddrag', name: '苇草', appellation: 'Reed', tier: 1, template: 'chess_char_3_20_a',
    bonds: ['taraShip', 'victoriaShip'], profession: 'PIONEER', subProfessionName: '冲锋手',
    position: 'MELEE', dmgType: 'phys', attackKind: 'melee', projectile: 'none', canHitFly: false, rarity: 5,
    garrison: {
      kind: 'prep', bondList: 'taraShip,victoriaShip',
      desc: (n) => `<休整期结束时>使已激活的【塔拉】【维多利亚】层数+${n}`,
      descRaw: (n) => `<休整期结束时>使已激活的【塔拉】【维多利亚】层数<@ba.vup>+${n}</>`,
      a: 3, b: 6,
    },
  },
  {
    charId: 'char_297_hamoni', name: '和弦', appellation: 'Harmonie', tier: 2, template: 'chess_char_4_01_a',
    bonds: ['taraShip', 'victoriaShip', 'arcaneShip'], profession: 'CASTER', subProfessionName: '秘术师',
    position: 'RANGED', dmgType: 'arts', attackKind: 'ranged', projectile: 'bolt', canHitFly: true, rarity: 5,
    garrison: {
      kind: 'prep', bondList: 'taraShip,victoriaShip,arcaneShip',
      desc: (n) => `<休整期结束时>使已激活的【塔拉】【维多利亚】【奥术】层数+${n}`,
      descRaw: (n) => `<休整期结束时>使已激活的【塔拉】【维多利亚】【奥术】层数<@ba.vup>+${n}</>`,
      a: 3, b: 3,
    },
  },
  {
    charId: 'char_1020_reed2', name: '焰影苇草', appellation: 'Reed The Flame Shadow', tier: 5,
    from: () => rootChess['chess_char_6_08_a'], fromGold: () => rootChess['chess_char_6_08_b'],
    bonds: ['taraShip', 'victoriaShip', 'preciShip'], profession: 'MEDIC', subProfessionName: '咒愈师',
    garrison: {
      kind: 'kill',
      desc: (n, m) => `<战斗中>【塔拉】干员每击倒一名敌人使其已激活的盟约层数+${n}（每名【塔拉】干员每回合至多叠加${m}层）`,
      descRaw: (n, m) => `<战斗中>【塔拉】干员每击倒一名敌人使其已激活的盟约层数<@ba.vup>+${n}</>（每名【塔拉】干员每回合至多叠加<@ba.vup>${m}</>层）`,
      a: 3, b: 6, capA: 12, capB: 24,
    },
  },
  {
    charId: 'char_450_necras', name: '死芒', appellation: 'Necrass', tier: 6,
    from: () => act1['chess_char_6_10_a'], fromGold: () => act1['chess_char_6_10_b'],
    bonds: ['taraShip', 'provokeShip'], profession: 'CASTER', subProfessionName: '塑灵术师',
    garrison: {
      kind: 'layerstat', stepA: 4, stepB: 2, atk: 0.01, dmg: 0.005,
      desc: (n) => `<战斗中>【塔拉】每叠加${n}层，本干员攻击力+1%；若焰影苇草在场，【维多利亚】每叠加${n}层，本干员造成的伤害+0.5%`,
      descRaw: (n) => `<战斗中>【塔拉】每叠加${n}层，本干员攻击力<@ba.vup>+1%</>；若焰影苇草在场，【维多利亚】每叠加${n}层，本干员造成的伤害<@ba.vup>+0.5%</>`,
      a: 4, b: 2,
    },
  },
];

let maxIdent = 0, maxSort = 0;
for (const v of Object.values(chess)) {
  maxIdent = Math.max(maxIdent, Number(v.identifier) || 0);
  maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
}

const shortId = (charId) => charId.replace(/^char_/, '').replace(/_/g, '');
const econ = (tier, golden) => config.economy.chessStatus[String(tier)][golden ? 'golden' : 'normal'];
const price = (tier, golden) => (config.economy.chessPrice[String(tier)] || {})[golden ? 'golden' : 'normal'] ?? 3;
const sell = (tier, golden) => (config.economy.chessSell[String(tier)] || {})[golden ? 'golden' : 'normal'] ?? 1;

function statsAt(charId, status) {
  const u = table[charId];
  // 数据里的 phase 是 0 基的精英阶段：1 = 精英一，2 = 精英二（phases[0] 是未精英）
  const frames = u.phases[status.phase].attributesKeyFrames;
  const level = status.level;
  let a = frames[0], z = frames[frames.length - 1];
  if (level <= a.level) z = a;
  else if (level >= z.level) a = z;
  else for (let i = 1; i < frames.length; i++) if (frames[i].level >= level) { a = frames[i - 1]; z = frames[i]; break; }
  const t = a === z ? 0 : (level - a.level) / (z.level - a.level);
  const mix = (k) => (Number(a.data[k]) || 0) + ((Number(z.data[k]) || 0) - (Number(a.data[k]) || 0)) * t;
  const raw = a.data;
  // 满潜能（只取加法项），与官方棋子记录的口径一致
  const pot = (attr) => {
    let n = 0;
    for (const rk of u.potentialRanks || [])
      for (const m of rk?.buff?.attributes?.attributeModifiers || [])
        if (m.attributeType === attr && m.formulaItem === 'ADDITION') n += m.value;
    return n;
  };
  return {
    stats: {
      maxHp: Math.round(mix('maxHp') + pot('MAX_HP')), atk: Math.round(mix('atk') + pot('ATK')),
      def: Math.round(mix('def') + pot('DEF')), res: mix('magicResistance') + pot('MAGIC_RESISTANCE'),
      cost: raw.cost + pot('COST'), blockCnt: raw.blockCnt, bat: raw.baseAttackTime,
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

const STD_ANIMS = {
  idle: 'Idle', deploy: 'Start',
  attack: { begin: null, loop: 'Attack', end: null },
  attackDown: null,
  skill: { begin: null, loop: 'Skill_1', end: null, index: 0, idle: null },
  die: 'Die', move: null, stun: null,
  skills: {
    0: { begin: null, loop: 'Skill_1', end: null, index: 0, idle: null },
    1: { begin: null, loop: 'Skill_2', end: null, index: 1, idle: null },
    2: { begin: null, loop: 'Attack', end: null, via: 'attack', index: 2, idle: null },
  },
};

const rangeGridOf = (rangeId) => {
  const list = rangeTable[rangeId]?.grids;
  return Array.isArray(list) ? list.map((g) => [g.row, g.col]) : null;
};

function mkSkills(charId, status) {
  const u = table[charId];
  const ids = (u.skills || []).map((s) => s && s.skillId).filter(Boolean);
  return ids.map((sid, i) => {
    const t = skillTable[sid];
    const level = Math.max(0, Math.min(status.skillLevel - 1, t.levels.length - 1));
    const L = t.levels[level];
    const sp = L.spData || {};
    return {
      skillId: sid, iconId: sid, name: L.name || '', level: status.skillLevel,
      desc: strip(L.description), descRaw: L.description || '',
      skillType: L.skillType || 'AUTO', durationType: L.durationType || 'NONE',
      duration: Math.max(0, Number(L.duration) || 0),
      spType: typeof sp.spType === 'number' ? (sp.spType === 8 ? 'ON_DEPLOY' : String(sp.spType)) : sp.spType,
      spCost: sp.spCost ?? 0, initSp: sp.initSp ?? 0, maxChargeTime: sp.maxChargeTime ?? 0,
      increment: sp.increment ?? 0,
      bb: Object.fromEntries((L.blackboard || []).map((x) => [x.key, x.value])),
      bbStr: {}, rangeId: null, rangeGrid: null, prefabId: L.prefabId || null,
      trigger: { rule: 'DEFAULT', rawRule: 'DEFAULT', customRangeGrid: null },
      index: i, overrideTokenKey: null,
    };
  });
}

function mkTrait(charId) {
  const tr = table[charId].trait?.candidates?.[0] || {};
  const text = tr.overrideDescripton || tr.description || '';
  return {
    desc: strip(text), descRaw: text,
    bb: Object.fromEntries((tr.blackboard || []).map((x) => [x.key, x.value])),
    bbStr: {}, rangeGrid: null,
  };
}

function mkTalents(charId) {
  const out = [];
  for (const t of table[charId].talents || []) {
    const cands = (t.candidates || []).filter(Boolean);
    if (!cands.length) continue;
    const c = cands[cands.length - 1];
    out.push({
      index: t.talentIndex, name: c.name || '', desc: strip(c.description), descRaw: c.description || '',
      bb: Object.fromEntries((c.blackboard || []).map((x) => [x.key, x.value])),
      bbStr: {}, rangeGrid: null, tokenKey: null, hidden: !!c.isHideTalent, fromModule: false,
    });
  }
  return out;
}

function normaliseModule(mod, equipLevel) {
  if (!mod || typeof mod !== 'object') return null;
  const v = clone(mod);
  v.level = equipLevel > 0 ? equipLevel : 0;
  v.active = equipLevel > 0;
  return v;
}

// ---- 棋子 + 特质 ----
const built = [];
for (const spec of SPECS) {
  const { charId, tier } = spec;
  const key = shortId(charId);
  const idA = `chess_x_stardust_${key}_a`, idB = `chess_x_stardust_${key}_b`;
  const gidA = `garrison_x_stardust_${key}_a`, gidB = `garrison_x_stardust_${key}_b`;
  if (!FORCE && chess[idA] && chess[idB]) { built.push({ spec, idA, idB, skipped: true }); continue; }

  const mk = (src, golden, id) => {
    const status = econ(tier, golden);
    const st = statsAt(charId, status);
    const v = clone(src);
    v.chessId = id; v.baseId = idA; v.goldenId = idB; v.isGolden = golden;
    v.name = spec.name; v.appellation = spec.appellation; v.charId = charId;
    v.tier = tier; v.identifier = ++maxIdent; v.shopSortId = ++maxSort;
    v.visible = true; v.isHidden = false; v.isDiy = false;
    v.bonds = spec.bonds.slice();
    v.garrisonIds = [golden ? gidB : gidA];
    v.price = price(tier, golden); v.sellPrice = sell(tier, golden);
    v.upgradeChessId = golden ? null : idB;
    v.upgradeNum = golden ? 0 : (config.economy.mergeCount ?? 3);
    v.status = { phase: status.phase, level: status.level, skillLevel: status.skillLevel, equipLevel: status.equipLevel };
    v.stats = st.stats; v.immunities = st.immunities;
    v.module = normaliseModule(src.module, status.equipLevel);
    return v;
  };

  let a, b;
  if (spec.from) {
    a = mk(spec.from(), false, idA);
    b = mk(spec.fromGold(), true, idB);
    for (const rec of [a, b])
      for (const s of rec.skills || []) s.level = rec.status.skillLevel;
  } else {
    const tpl = chess[spec.template];
    const tplG = chess[tpl.goldenId] || tpl;
    const skillsA = mkSkills(charId, econ(tier, false));
    const skillsB = mkSkills(charId, econ(tier, true));
    const u = table[charId];
    const rangeId = u.phases[0].rangeId;
    const grid = rangeGridOf(rangeId) || clone(tpl.rangeGrid);
    const base = {
      ...clone(tpl),
      name: spec.name, appellation: spec.appellation, charId,
      profession: spec.profession, subProfessionId: u.subProfessionId, subProfessionName: spec.subProfessionName,
      position: spec.position, nationId: 'victoria', rarity: spec.rarity,
      dmgType: spec.dmgType, attackKind: spec.attackKind, projectile: spec.projectile, canHitFly: spec.canHitFly,
      rangeId, rangeGrid: grid, trait: mkTrait(charId), talents: mkTalents(charId),
      tokens: [], potDown: null, module: null,
      assets: {
        avatar: charId, avatarGolden: charId + '_2', portrait: charId + '_1', portraitGolden: charId + '_2',
        spine: charId, skillIcon: skillsA[0]?.iconId || '', subProfIcon: tpl.assets?.subProfIcon || null,
      },
    };
    a = mk(base, false, idA); a.skills = clone(skillsA); a.skill = clone(skillsA[0]);
    b = mk({ ...clone(tplG), ...clone(base) }, true, idB); b.skills = clone(skillsB); b.skill = clone(skillsB[0]);
  }
  chess[idA] = a; chess[idB] = b;

  // ---- 特质 garrison（a / b） ----
  const g = spec.garrison;
  const mkGarrison = (golden, id, owner) => {
    const n = golden ? g.b : g.a;
    const cap = g.kind === 'kill' ? (golden ? g.capB : g.capA) : undefined;
    const rec = {
      garrisonId: id,
      desc: g.desc(n, cap),
      descRaw: g.descRaw(n, cap),
      eventType: g.kind === 'prep' ? 'SERVER_PREP_FIN' : 'IN_BATTLE',
      eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: g.kind === 'prep' ? 'SERVER_ADD_BOND' : 'STARDUST_TARA_TRAIT',
      effectKey: g.kind === 'prep' ? 'SERVER_ADD_BOND' : 'STARDUST_TARA_TRAIT',
      battleRuneKey: null, charLevel: 0,
      bb: g.kind === 'prep' ? { count: n }
        : g.kind === 'kill' ? { layers: n, max_layers: golden ? g.capB : g.capA }
          : { step: n, atk_per_step: g.atk, dmg_per_step: g.dmg },
      bbStr: g.kind === 'prep' ? { bond: g.bondList, conditionkey: 'character_target_inboard' } : {},
      owners: [owner],
    };
    garrisons[id] = rec;
  };
  mkGarrison(false, gidA, idA);
  mkGarrison(true, gidB, idB);

  built.push({ spec, idA, idB });
}

// ---- 塔拉盟约：成员 + 进入联合抽签 ----
const tara = bonds.taraShip;
if (tara) {
  const members = built.filter((x) => !x.skipped).map((x) => x.idA);
  if (members.length) { tara.members = members.slice(); tara.visibleMembers = members.slice(); }
  tara.weight = 10;
}

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(GARRISONS, JSON.stringify(garrisons));
writeFileSync(BONDS, JSON.stringify(bonds));

// ---- 素材（只补缺的） ----
async function download(url, dest) {
  if (existsSync(dest)) return true;
  for (const base of [MIRROR_Y, MIRROR_F]) {
    try {
      const r = await fetch(base + url);
      if (!r.ok) continue;
      mkdirSync(dirname(dest), { recursive: true });
      writeFileSync(dest, Buffer.from(await r.arrayBuffer()));
      return true;
    } catch { /* 下一个镜像 */ }
  }
  return false;
}

const report = [];
for (const item of built) {
  if (item.skipped) continue;
  const cid = item.spec.charId;
  const skills = new Set();
  for (const id of [item.idA, item.idB]) for (const s of chess[id].skills || []) skills.add(s.skillId);

  if (!assets.chars?.[cid]) {
    const okAvatar = await download(`avatar/${cid}.png`, join(PUBLIC, 'assets/char/avatar', cid + '.png'));
    await download(`avatar/${cid}_2.png`, join(PUBLIC, 'assets/char/avatar', cid + '_2.png'));
    await download(`portrait/${cid}_1.png`, join(PUBLIC, 'assets/char/portrait', cid + '_1.png'));
    await download(`portrait/${cid}_2.png`, join(PUBLIC, 'assets/char/portrait', cid + '_2.png'));
    for (const [side, low] of [['Front', 'front'], ['Back', 'back']]) {
      for (const ext of ['skel', 'atlas', 'png'])
        await download(`${cid}/${cid}/${side}/${cid}.${ext}`, join(PUBLIC, 'assets/spine/op', cid, low, `${cid}.${ext}`));
    }
    assets.chars = assets.chars || {};
    assets.chars[cid] = {
      avatar: `/assets/char/avatar/${cid}.png`,
      avatarE2: `/assets/char/avatar/${cid}_2.png`,
      portrait: `/assets/char/portrait/${cid}_1.png`,
      portraitE2: `/assets/char/portrait/${cid}_2.png`,
      spine: {
        front: {
          skel: `/assets/spine/op/${cid}/front/${cid}.skel`, atlas: `/assets/spine/op/${cid}/front/${cid}.atlas`,
          textures: [`/assets/spine/op/${cid}/front/${cid}.png`], pma: false, anims: clone(STD_ANIMS),
        },
        back: {
          skel: `/assets/spine/op/${cid}/back/${cid}.skel`, atlas: `/assets/spine/op/${cid}/back/${cid}.atlas`,
          textures: [`/assets/spine/op/${cid}/back/${cid}.png`], pma: false, anims: clone(STD_ANIMS),
        },
      },
    };
    report.push(`${item.spec.name} 素材：头像 ${okAvatar ? 'ok' : '缺'}`);
  }

  assets.skills = assets.skills || {};
  for (const sid of skills) {
    if (assets.skills[sid]) continue;
    const file = String(sid).replace(/[[\]]/g, '_');
    const ok = await download(`skill/skill_icon_${encodeURIComponent(sid)}.png`, join(PUBLIC, 'assets/skill', file + '.png'));
    if (ok) assets.skills[sid] = `/assets/skill/${file}.png`;
    else report.push(`技能图标缺：${sid}`);
  }
}
writeFileSync(ASSETS, JSON.stringify(assets));

for (const item of built) {
  if (item.skipped) { console.log('skip (exists)', item.spec.charId); continue; }
  console.log(`+ ${item.spec.name} ${item.spec.charId} tier ${item.spec.tier} → ${item.idA} / ${item.idB}  bonds ${item.spec.bonds.join(',')}`);
}
console.log(`塔拉成员 ${tara?.members?.length ?? 0}；weight ${tara?.weight}`);
if (report.length) console.log(report.join('\n'));
