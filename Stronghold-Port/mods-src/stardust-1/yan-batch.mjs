// mods-src/stardust-1/yan-batch.mjs
// 重返星尘：炎盟约相关干员批量改动（2026-12-21）
//   拜松 → 行箸（1 阶，炎/助力，获得时炎/助力+2/+4）
//   诗怀雅 2 阶，炎/调度员，售出时获得盟约之币（触发3次后升级，至多3枚）
//   风絮 2 阶，萨尔贡/炎/聚合，休整期结束时本回合每获得1名干员使已激活三者+2/+4（每回合至多10/20）
//   余 3 阶，炎/激发，周围八格敌人元素损伤爆发使自身已激活盟约+1/+2（每回合至多6/12）
//   截云 → 斩业星熊（5 阶，东/炎，首次被击倒立刻重新部署；每名东/炎干员首次受到攻击使东/炎+3/+6，每回合至多18/36）
//   仇白 4 阶，炎/灵巧，获得时自身所属盟约+8/+16（无需激活）
//   老鲤 → 琳琅诗怀雅（4 阶，炎/投资人，休整期结束时下个休整期额外获得1/2资金，整备区也生效）
//   黍 → 赤刃明霄陈（5 阶，炎，炎每叠加6/3层，本干员技力自然回复+0.01/秒、造成伤害+0.5%）
//   烛煌 6 阶，炎/维多利亚/迅捷，进入休整期时按炎/维多利亚层数高低随机获得炎干员或装备（1/2个，不高于调度中心等级）
//   夕 6 阶，炎/奥术，休整期结束时本回合每获得1名干员使已激活二者+4/+8（每回合至多24/48）
// 同时新增占位核心盟约「东」（higashiShip，3/6 人，效果待补）。
// 用法：node mods-src/stardust-1/yan-batch.mjs
import { readFileSync, writeFileSync, mkdirSync, existsSync, copyFileSync } from 'node:fs';
import { join, dirname } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const CONFIG = join(VDIR, 'config.json');
const BONDS = join(VDIR, 'bonds.json');
const EFFECTS = join(VDIR, 'effects.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const ASSETS = join(APP, 'data', 'assets.json');
const ROOT_CHESS = join(APP, 'data', 'chess.json');
const PUBLIC = join(APP, 'public');
const EXCEL = 'D:/Ark/1/_excel_tmp/zh_CN/gamedata/excel/';
const MIRROR_Y = 'https://gh-proxy.com/https://raw.githubusercontent.com/yuanyan3060/ArknightsGameResource/main/';
const MIRROR_F = 'https://gh-proxy.com/https://raw.githubusercontent.com/fexli/ArknightsResource/main/spine/';

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const clone = (v) => JSON.parse(JSON.stringify(v));
const strip = (s) => String(s || '').replace(/<[^>]*>/g, '');
const shortId = (charId) => charId.replace(/^char_/, '').replace(/_/g, '');

const chess = read(CHESS);
const config = read(CONFIG);
const bonds = read(BONDS);
const effects = read(EFFECTS);
const garrisons = read(GARRISONS);
const assets = read(ASSETS);
const rootChess = read(ROOT_CHESS);
const table = read(join(EXCEL, 'character_table.json'));
const skillTable = read(join(EXCEL, 'skill_table.json'));
const rangeTable = read(join(EXCEL, 'range_table.json'));

const priceOf = (tier, golden) => (config.economy.chessPrice[String(tier)] || {})[golden ? 'golden' : 'normal'] ?? 3;
const sellOf = (tier, golden) => (config.economy.chessSell[String(tier)] || {})[golden ? 'golden' : 'normal'] ?? 1;
const econ = (tier, golden) => config.economy.chessStatus[String(tier)][golden ? 'golden' : 'normal'];

// =============================================================================================================
// 1) 新增占位核心盟约「东」

if (!bonds.higashiShip) {
  const DESC = '【东】干员（效果待补充）';
  bonds.higashiShip = {
    bondId: 'higashiShip', name: '东', identifier: 39, isCore: true, bondType: 'SEASON', bondOrder: 2,
    powerIdList: ['higashi'], iconId: 'icon_higashiShip', activeCount: 3, thresholds: [3, 6], maxCount: null,
    thresholdTemplate: 'count_threshold_upward', countMode: 'BOARD', countsHand: false, countsGoldenOnly: false,
    activeType: 'BATTLE', isActiveInDeck: false, noStack: false, weight: 10, maxInactiveBondCount: -1,
    layerMilestones: [], phaseType: 'PEOPLE_COUNT', phaseCounts: [3, 6],
    desc: DESC, descRaw: DESC, effectId: 'bondeffect_higashiship', effectName: '东',
    effectDesc: DESC, effectDescRaw: DESC, effectDescParams: [],
    bb: {}, bbStr: { key: 'stardust_bond_eff_higashiship' }, buffs: [], baseParams: [], perStackParams: [],
    members: [], visibleMembers: [],
  };
  effects.bondeffect_higashiship = {
    effectId: 'bondeffect_higashiship', effectType: 'BOND', name: '东', desc: DESC, descRaw: DESC,
    phaseType: 'PEOPLE_COUNT', phaseCounts: [3, 6], counterType: 'NONE', continuedRound: -1,
    decoIconId: null, enemyPrice: 0, buffs: [], params: {},
  };
  const srcIcon = join(PUBLIC, 'assets', 'bond', 'union.png');
  const dstIcon = join(PUBLIC, 'assets', 'bond', 'higashi.png');
  if (!existsSync(dstIcon)) copyFileSync(srcIcon, dstIcon);
  assets.bonds = assets.bonds || {};
  assets.bonds.higashiShip = '/assets/bond/higashi.png';
  console.log('+ 占位核心盟约 东(higashiShip)');
}

// =============================================================================================================
// 2) 删除被替换的旧干员（拜松 / 截云 / 老鲤 / 黍）

const OLD = [
  { base: 'chess_char_1_14', garrisons: ['garrison_34_a', 'garrison_34_b'], bonds: ['yanShip', 'steadShip'] },
  { base: 'chess_char_2_24', garrisons: ['garrison_35_a', 'garrison_35_b'], bonds: ['yanShip', 'preciShip'] },
  { base: 'chess_char_5_19', garrisons: ['garrison_40_a', 'garrison_40_b'], bonds: ['investShip', 'yanShip'] },
  { base: 'chess_char_5_05', garrisons: ['garrison_202_a', 'garrison_202_b', 'garrison_216_a', 'garrison_216_b'], bonds: ['yanShip', 'deputShip'] },
];
const removedBaseIds = new Set();
for (const o of OLD) {
  for (const id of [`${o.base}_a`, `${o.base}_b`]) {
    removedBaseIds.add(id);
    if (chess[id]) { console.log(`- ${id}（${chess[id].name}）`); delete chess[id]; }
  }
  for (const gid of o.garrisons) {
    if (garrisons[gid]) { console.log(`- ${gid}`); delete garrisons[gid]; }
  }
}
for (const [bondId, rec] of Object.entries(bonds)) {
  for (const key of ['members', 'visibleMembers']) {
    if (!Array.isArray(rec?.[key])) continue;
    rec[key] = rec[key].filter((x) => !removedBaseIds.has(x));
  }
}
for (const [id, rec] of Object.entries(chess)) {
  for (const key of ['standInFor', 'diyFor']) {
    if (removedBaseIds.has(rec?.[key])) delete rec[key];
  }
}

// =============================================================================================================
// 3) 生成新干员棋子记录（行箸 / 斩业星熊 / 琳琅诗怀雅 / 赤刃明霄陈）

const SPECS = [
  {
    charId: 'char_4172_xingzh', name: '行箸', appellation: 'Xingzhu', tier: 1,
    bonds: ['yanShip', 'deputShip'],
    template: ['chess_char_2_14_a', 'chess_char_2_14_b'],
    subProfessionName: '护佑者', rarity: 5, dmgType: 'arts', attackKind: 'ranged', projectile: 'bolt', canHitFly: true,
    tokens: [],
  },
  {
    charId: 'char_1044_hsgma2', name: '斩业星熊', appellation: 'Hoshiguma the Breacher', tier: 5,
    bonds: ['higashiShip', 'yanShip'],
    template: ['chess_char_5_17_a', 'chess_char_5_17_b'],
    subProfessionName: '驭法铁卫', rarity: 6, dmgType: 'arts', attackKind: 'melee', projectile: 'none', canHitFly: false,
    tokens: [],
  },
  {
    charId: 'char_1033_swire2', name: '琳琅诗怀雅', appellation: 'Swire the Elegant Wit', tier: 4,
    bonds: ['yanShip', 'investShip'],
    template: [rootChess['chess_char_3_04_a'], rootChess['chess_char_3_04_b']],
    fromRoot: true,
  },
  {
    charId: 'char_1050_chen3', name: '赤刃明霄陈', appellation: "Ch'en the Dawnstreak", tier: 5,
    bonds: ['yanShip'],
    template: ['chess_char_4_23_a', 'chess_char_4_23_b'],
    subProfessionName: '术战者', rarity: 6, dmgType: 'arts', attackKind: 'melee', projectile: 'none', canHitFly: false,
    tokens: [],
  },
];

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

function statsAt(charId, status) {
  const u = table[charId];
  const frames = u.phases[status.phase].attributesKeyFrames;
  const level = status.level;
  let a = frames[0], z = frames[frames.length - 1];
  if (level <= a.level) z = a;
  else if (level >= z.level) a = z;
  else for (let i = 1; i < frames.length; i++) if (frames[i].level >= level) { a = frames[i - 1]; z = frames[i]; break; }
  const t = a === z ? 0 : (level - a.level) / (z.level - a.level);
  const mix = (k) => (Number(a.data[k]) || 0) + ((Number(z.data[k]) || 0) - (Number(a.data[k]) || 0)) * t;
  const raw = a.data;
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

const rangeGridOf = (rangeId) => {
  const list = rangeTable[rangeId]?.grids;
  return Array.isArray(list) ? list.map((g) => [g.row, g.col]) : null;
};

function bbObj(v) {
  if (!v) return {};
  if (Array.isArray(v)) return Object.fromEntries(v.map((x) => [x.key, x.value]));
  if (typeof v === 'object') return { ...v };
  return {};
}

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
      bb: bbObj(L.blackboard),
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
    bb: bbObj(tr.blackboard),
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
      bb: bbObj(c.blackboard),
      bbStr: {}, rangeGrid: null, tokenKey: c.tokenKey || null, hidden: !!c.isHideTalent, fromModule: false,
    });
  }
  return out;
}

let maxIdent = 0, maxSort = 0;
for (const v of Object.values(chess)) {
  maxIdent = Math.max(maxIdent, Number(v.identifier) || 0);
  maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
}

const created = {};
for (const spec of SPECS) {
  const { charId, tier } = spec;
  const key = shortId(charId);
  const idA = `chess_x_stardust_${key}_a`, idB = `chess_x_stardust_${key}_b`;
  const gidA = `garrison_x_stardust_${key}_a`, gidB = `garrison_x_stardust_${key}_b`;
  const u = table[charId];
  const tplA = spec.fromRoot ? spec.template[0] : chess[spec.template[0]];
  const tplB = spec.fromRoot ? spec.template[1] : chess[spec.template[1]];
  if (!tplA || !tplB) { console.log(`! 模板缺失 ${charId}`); continue; }
  const baseFields = {
    name: spec.name, appellation: spec.appellation, charId,
    rarity: Number(String(u.rarity || '').replace(/^TIER_/, '')) || spec.rarity || 5,
    profession: u.profession,
    subProfessionId: u.subProfessionId,
    subProfessionName: spec.subProfessionName || tplA.subProfessionName || '',
    position: u.position || 'MELEE',
    nationId: u.nationId || tplA.nationId || 'yan',
    dmgType: spec.dmgType || tplA.dmgType || 'phys',
    attackKind: spec.attackKind || tplA.attackKind || 'melee',
    projectile: spec.projectile || tplA.projectile || 'none',
    canHitFly: spec.canHitFly ?? tplA.canHitFly ?? false,
    bonds: spec.bonds.slice(),
    garrisonIds: [gidA],
    tokens: spec.fromRoot ? clone(tplA.tokens || []) : (spec.tokens || []),
    trait: mkTrait(charId),
    talents: mkTalents(charId),
    module: null,
    backup: { charId, tmplId: null, skillIndex: 0, uniEquipId: null, potRank: 0 },
  };
  const mk = (tpl, golden, id) => {
    const status = econ(tier, golden);
    const st = statsAt(charId, status);
    const skills = mkSkills(charId, status);
    const v = clone(tpl);
    Object.assign(v, clone(baseFields));
    v.chessId = id; v.baseId = idA; v.goldenId = idB; v.isGolden = golden;
    v.tier = tier; v.visible = true; v.isHidden = false; v.isDiy = false;
    v.identifier = ++maxIdent; v.shopSortId = ++maxSort;
    v.garrisonIds = [golden ? gidB : gidA];
    v.price = priceOf(tier, golden); v.sellPrice = sellOf(tier, golden);
    v.upgradeChessId = golden ? null : idB;
    v.upgradeNum = golden ? 0 : (config.economy.mergeCount ?? 3);
    v.status = { phase: status.phase, level: status.level, skillLevel: status.skillLevel, equipLevel: status.equipLevel };
    v.stats = st.stats; v.immunities = st.immunities;
    v.rangeId = u.phases[0].rangeId;
    v.rangeGrid = rangeGridOf(v.rangeId) || clone(tpl.rangeGrid || [[0, 0]]);
    v.skills = skills;
    v.skill = skills.length ? clone(skills[0]) : null;
    v.assets = {
      avatar: charId, avatarGolden: charId + '_2',
      portrait: charId + '_1', portraitGolden: charId + '_2',
      spine: charId, skillIcon: skills[0]?.iconId || '',
      subProfIcon: tpl.assets?.subProfIcon || null,
    };
    return v;
  };
  const a = mk(tplA, false, idA);
  const b = mk(tplB, true, idB);
  chess[idA] = a; chess[idB] = b;
  created[charId] = { spec, idA, idB, gidA, gidB };
  console.log(`+ ${spec.name} ${charId} tier ${tier} → ${idA} / ${idB}  bonds ${spec.bonds.join(',')}`);
}

// =============================================================================================================
// 4) 特质（garrison）数据

function up(s) { return `<@ba.vup>${s}</>`; }

// 4.1 行箸：获得时 炎/助力 +2/+4
function gainBondGarrison(gid, owner, bondsCsv, n, bondsNames) {
  garrisons[gid] = {
    garrisonId: gid, desc: `<获得时>【${bondsNames[0]}】【${bondsNames[1]}】层数+${n}`,
    descRaw: `<获得时>【${bondsNames[0]}】【${bondsNames[1]}】层数${up(`+${n}`)}`,
    eventType: 'SERVER_GAIN', eventTypeDesc: '单次叠加', eventTypeIcon: 'icon_bond',
    effectType: 'SERVER_ADD_BOND', effectKey: 'SERVER_ADD_BOND', battleRuneKey: null, charLevel: 0,
    bb: { count: n }, bbStr: { bond: bondsCsv }, owners: [owner],
  };
}
{
  const c = created['char_4172_xingzh'];
  gainBondGarrison(c.gidA, c.idA, 'yanShip,deputShip', 2, ['炎', '助力']);
  gainBondGarrison(c.gidB, c.idB, 'yanShip,deputShip', 4, ['炎', '助力']);
}

// 4.2 诗怀雅：售出时获得盟约之币（触发3次后升级，至多3枚）
{
  const tx = (n) => `<售出时>获得一枚“盟约之币”（触发3次后升级，至多获得三枚）`;
  for (const [gid, owner] of [['garrison_136_a', 'chess_char_3_27_a'], ['garrison_136_b', 'chess_char_3_27_b']]) {
    garrisons[gid] = {
      garrisonId: gid, desc: tx(), descRaw: tx(),
      eventType: 'SERVER_CHESS_SOLD', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT', battleRuneKey: null, charLevel: 0,
      bb: {}, bbStr: { garrison_key: gid }, owners: [owner],
    };
  }
}

// 4.3 风絮：萨尔贡/炎/聚合 +2/+4，每回合至多10/20
for (const [gid, n, cap, golden] of [['garrison_36_a', 2, 10, false], ['garrison_36_b', 4, 20, true]]) {
  const desc = `<休整期结束时>本回合每获得过一名干员，使已激活的【萨尔贡】【炎】【聚合】层数+${n}（每回合至多叠加${cap}层）`;
  const descRaw = `<休整期结束时>本回合每获得过一名干员，使已激活的【萨尔贡】【炎】【聚合】层数${up(`+${n}`)}（每回合至多叠加${cap}层）`;
  garrisons[gid] = {
    garrisonId: gid, desc, descRaw,
    eventType: 'SERVER_PREP_FIN', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
    effectType: 'SERVER_ADD_BOND_METHOD', effectKey: 'SERVER_ADD_BOND_METHOD', battleRuneKey: null, charLevel: 0,
    bb: { multi: n, max: cap },
    bbStr: { add_method: 'round_gain_char', bond: 'sargonShip,yanShip,docShip', conditionkey: 'character_target_inboard' },
    owners: [`chess_char_3_06_${golden ? 'b' : 'a'}`],
  };
}

// 4.4 余：周围八格敌人元素损伤爆发，自身已激活盟约 +1/+2，每回合至多6/12
for (const [gid, n, cap, golden] of [['garrison_38_a', 1, 6, false], ['garrison_38_b', 2, 12, true]]) {
  const desc = `<战斗中>周围八格每有一名敌人触发元素损伤爆发使自身已激活的盟约层数+${n}（每回合至多叠加${cap}层）`;
  const descRaw = `<战斗中>周围八格每有一名敌人触发元素损伤爆发使自身已激活的盟约层数${up(`+${n}`)}（每回合至多叠加${cap}层）`;
  garrisons[gid] = {
    garrisonId: gid, desc, descRaw,
    eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
    effectType: 'ADD_BOND', effectKey: 'act3autochess_gar_event_enemy_epbreak_inrange',
    battleRuneKey: 'char_dynamic_ability_new', charLevel: 0,
    bb: { at_root: 1, garrison_prob_key: 1, bond_add_count: n, max_add_count_per_battle: cap },
    bbStr: {
      key: 'act3autochess_gar_event_enemy_epbreak_inrange', garrison_event_key: 'gar_event_enemy_epbreak_inrange',
      garrison_type: 'garrison_add_bond', bond_type: 'bond_self', bond_add_type: 'by_count',
      garrison_key: gid, range_id: 'x-4',
    },
    owners: [`chess_char_4_07_${golden ? 'b' : 'a'}`],
  };
}

// 4.5 斩业星熊：首次被击倒立刻重新部署；每名东/炎干员首次受到攻击，使东/炎 +3/+6（每回合18/36）
{
  const c = created['char_1044_hsgma2'];
  const mkOne = (gid, owner, n, cap, golden) => {
    const desc = golden
      ? `<战斗中>首次被击倒时立刻重新部署；<战斗中>【东】【炎】干员首次受到攻击时，使已激活的【东】【炎】层数+${n}（每回合至多叠加${cap}层）`
      : `<战斗中>首次被击倒时立刻重新部署；<战斗中>每名【东】【炎】干员首次受到攻击时，使【东】【炎】层数+${n}（每回合至多叠加${cap}层）`;
    const descRaw = desc.replace(`+${n}`, up(`+${n}`));
    garrisons[gid] = {
      garrisonId: gid, desc, descRaw,
      eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT', battleRuneKey: null, charLevel: 0,
      bb: {}, bbStr: { garrison_key: gid }, owners: [owner],
    };
  };
  mkOne(c.gidA, c.idA, 3, 18, false);
  mkOne(c.gidB, c.idB, 6, 36, true);
}

// 4.6 仇白：获得时自身所属盟约 +8/+16（无需激活盟约）
for (const [gid, n, golden] of [['garrison_37_a', 8, false], ['garrison_37_b', 16, true]]) {
  const desc = `<获得时>自身所属盟约层数+${n}（无需激活盟约）`;
  const descRaw = `<获得时>自身所属盟约层数${up(`+${n}`)}（无需激活盟约）`;
  garrisons[gid] = {
    garrisonId: gid, desc, descRaw,
    eventType: 'SERVER_GAIN', eventTypeDesc: '单次叠加', eventTypeIcon: 'icon_bond',
    effectType: 'SERVER_ADD_BOND_CHESS_ALL', effectKey: 'SERVER_ADD_BOND_CHESS_ALL', battleRuneKey: null, charLevel: 0,
    bb: { count: n }, bbStr: {}, owners: [`chess_char_4_23_${golden ? 'b' : 'a'}`],
  };
}

// 4.7 琳琅诗怀雅：休整期结束时下个休整期额外获得1/2资金（整备区也生效）
{
  const c = created['char_1033_swire2'];
  for (const [gid, owner, n] of [[c.gidA, c.idA, 1], [c.gidB, c.idB, 2]]) {
    const desc = `<休整期结束时>使下个休整期额外获得${n}资金（此特质在整备区也生效）`;
    const descRaw = `<休整期结束时>使下个休整期额外获得${up(n)}资金（此特质在整备区也生效）`;
    garrisons[gid] = {
      garrisonId: gid, desc, descRaw,
      eventType: 'SERVER_PREP_FIN', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
      effectType: 'SERVER_ONCE_GOLD', effectKey: 'SERVER_ONCE_GOLD', battleRuneKey: null, charLevel: 0,
      bb: { count: n }, bbStr: {}, owners: [owner],
    };
  }
}

// 4.8 赤刃明霄陈：炎每叠加6/3层，本干员技力自然回复+0.01/秒、造成伤害+0.5%
{
  const c = created['char_1050_chen3'];
  for (const [gid, owner, step] of [[c.gidA, c.idA, 6], [c.gidB, c.idB, 3]]) {
    const desc = `<战斗中>【炎】每叠加${step}层，本干员技力自然回复速度+0.01/秒，造成的伤害+0.5%`;
    const descRaw = `<战斗中>【炎】每叠加${step}层，本干员技力自然回复速度${up('+0.01')}/秒，造成的伤害${up('+0.5%')}`;
    garrisons[gid] = {
      garrisonId: gid, desc, descRaw,
      eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT', battleRuneKey: null, charLevel: 0,
      bb: {}, bbStr: { garrison_key: gid }, owners: [owner],
    };
  }
}

// 4.9 烛煌：进入休整期时按炎/维多利亚层数高低随机获得炎干员或装备（1/2个）
for (const [gid, golden] of [['garrison_41_a', false], ['garrison_41_b', true]]) {
  const nName = golden ? '两' : '一';
  const nUnit = golden ? '两' : '一';
  const desc = `<进入休整期时>若已激活的【炎】层数＞【维多利亚】层数，随机获得${nName}名【炎】干员（不高于当前调度中心等级）；若已激活的【维多利亚】层数＞【炎】层数，随机获得${nUnit}件装备（不高于当前调度中心等级）`;
  garrisons[gid] = {
    garrisonId: gid, desc, descRaw: desc,
    eventType: 'SERVER_PREP_START', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
    effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT', battleRuneKey: null, charLevel: 0,
    bb: {}, bbStr: { garrison_key: gid }, owners: [`chess_char_6_02_${golden ? 'b' : 'a'}`],
  };
}

// 4.10 夕：炎/奥术 +4/+8，每回合至多24/48
for (const [gid, n, cap, golden] of [['garrison_128_a', 4, 24, false], ['garrison_128_b', 8, 48, true]]) {
  const desc = `<休整期结束时>本回合每获得过一名干员，使已激活的【炎】【奥术】层数+${n}（每回合至多叠加${cap}层）`;
  const descRaw = `<休整期结束时>本回合每获得过一名干员，使已激活的【炎】【奥术】层数${up(`+${n}`)}（每回合至多叠加${cap}层）`;
  garrisons[gid] = {
    garrisonId: gid, desc, descRaw,
    eventType: 'SERVER_PREP_FIN', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
    effectType: 'SERVER_ADD_BOND_METHOD', effectKey: 'SERVER_ADD_BOND_METHOD', battleRuneKey: null, charLevel: 0,
    bb: { multi: n, max: cap },
    bbStr: { add_method: 'round_gain_char', bond: 'yanShip,arcaneShip', conditionkey: 'character_target_inboard' },
    owners: [`chess_char_6_17_${golden ? 'b' : 'a'}`],
  };
}

// =============================================================================================================
// 5) 已有干员的阶级 / 盟约调整

function setBonds(rec, list) { rec.bonds = list.slice(); }
function setTier(rec, tier, golden) {
  rec.tier = tier; rec.price = priceOf(tier, golden); rec.sellPrice = sellOf(tier, golden);
}
const MODS = [
  { base: 'chess_char_3_27', tier: 2, bonds: ['yanShip', 'traderShip'] },          // 诗怀雅
  { base: 'chess_char_3_06', tier: 2, bonds: ['sargonShip', 'yanShip', 'docShip'] }, // 风絮
  { base: 'chess_char_4_07', tier: 3, bonds: ['yanShip', 'provokeShip'] },         // 余
  { base: 'chess_char_4_23', bonds: ['yanShip', 'skillfulShip'] },                 // 仇白
  { base: 'chess_char_6_02', bonds: ['yanShip', 'victoriaShip', 'swiftShip'] },    // 烛煌
  { base: 'chess_char_6_17', bonds: ['yanShip', 'arcaneShip'] },                   // 夕
];
for (const m of MODS) {
  for (const golden of [false, true]) {
    const rec = chess[`${m.base}_${golden ? 'b' : 'a'}`];
    if (!rec) continue;
    if (m.tier != null) setTier(rec, m.tier, golden);
    setBonds(rec, m.bonds);
  }
}

// =============================================================================================================
// 6) 盟约成员名单同步（只记录基础形态 _a）

const bondNamesUsed = ['yanShip', 'deputShip', 'traderShip', 'visiShip', 'steadShip', 'preciShip',
  'investShip', 'sargonShip', 'docShip', 'higashiShip'];
for (const bondId of bondNamesUsed) {
  const bond = bonds[bondId];
  if (!bond) continue;
  const members = [];
  for (const rec of Object.values(chess)) {
    if (!rec || rec.isGolden || rec.visible === false || rec.isHidden) continue;
    if (Array.isArray(rec.bonds) && rec.bonds.includes(bondId)) members.push(rec.chessId);
  }
  bond.members = members;
  bond.visibleMembers = members.slice();
  console.log(`~ ${bondId} members=${members.length}`);
}

// =============================================================================================================
// 7) 资源：行箸缺头像/立绘/Spine，补下载并登记 assets.chars；补充新技能图标

async function download(url, dest) {
  if (existsSync(dest)) return true;
  for (const base of [MIRROR_Y, MIRROR_F]) {
    try {
      const r = await fetch(base + url);
      if (!r.ok) continue;
      mkdirSync(dirname(dest), { recursive: true });
      writeFileSync(dest, Buffer.from(await r.arrayBuffer()));
      return true;
    } catch { /* next */ }
  }
  return false;
}

for (const spec of SPECS) {
  const cid = spec.charId;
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
    console.log(`${spec.name} 资源：头像 ${okAvatar ? 'ok' : '缺'}`);
  }
  assets.skills = assets.skills || {};
  const u = table[cid];
  for (const s of u.skills || []) {
    const sid = s.skillId;
    if (!sid || assets.skills[sid]) continue;
    const file = String(sid).replace(/[[\]]/g, '_');
    const ok = await download(`skill/skill_icon_${encodeURIComponent(sid)}.png`, join(PUBLIC, 'assets/skill', file + '.png'));
    if (ok) assets.skills[sid] = `/assets/skill/${file}.png`;
    else console.log(`技能图标缺：${sid}`);
  }
}

write(CHESS, chess);
write(BONDS, bonds);
write(EFFECTS, effects);
write(GARRISONS, garrisons);
write(ASSETS, assets);
console.log('done');
