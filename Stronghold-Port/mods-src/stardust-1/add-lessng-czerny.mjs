// mods-src/stardust-1/add-lessng-czerny.mjs
// 1) 新增止颂（char_4011_lessng，6★ 无畏者）3 阶：盟约莱塔尼亚 / 崩解，
//    特质：获得时获得一件「莱塔尼亚小鼓」（精锐两件）。
// 2) 车尔尼（char_4047_pianst）改为 2 阶：盟约莱塔尼亚 / 坚守，
//    特质：售出时下一名（精锐下两名）莱塔尼亚干员购买价格 -2。
// 用法：node mods-src/stardust-1/add-lessng-czerny.mjs
import { readFileSync, writeFileSync, mkdirSync, existsSync } from 'node:fs';
import { join, dirname } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const CONFIG = join(VDIR, 'config.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const ASSETS = join(APP, 'data', 'assets.json');
const PUBLIC = join(APP, 'public');
const EXCEL = 'D:/Ark/1/_excel_tmp/zh_CN/gamedata/excel/';
const MIRROR_Y = 'https://gh-proxy.com/https://raw.githubusercontent.com/yuanyan3060/ArknightsGameResource/main/';

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const chess = read(CHESS);
const config = read(CONFIG);
const bonds = read(BONDS);
const garrisons = read(GARRISONS);
const assets = read(ASSETS);
const table = read(join(EXCEL, 'character_table.json'));
const skillTable = read(join(EXCEL, 'skill_table.json'));
const rangeTable = read(join(EXCEL, 'range_table.json'));
const clone = (v) => JSON.parse(JSON.stringify(v));
const strip = (s) => String(s || '').replace(/<[^>]*>/g, '');

const LESSNG = 'char_4011_lessng';
const CZERNY = 'char_4047_pianst';
const DRUM = 'chess_item_4_09_e_a';

const econ = (tier, golden) => config.economy.chessStatus[String(tier)][golden ? 'golden' : 'normal'];
const priceOf = (tier, golden) => (config.economy.chessPrice[String(tier)] || {})[golden ? 'golden' : 'normal'] ?? 3;
const sellOf = (tier, golden) => (config.economy.chessSell[String(tier)] || {})[golden ? 'golden' : 'normal'] ?? 1;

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

function mkSkills(charId, status) {
  return (table[charId].skills || []).map((s) => s && s.skillId).filter(Boolean).map((sid, i) => {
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

const rangeGridOf = (rangeId) => {
  const list = rangeTable[rangeId]?.grids;
  return Array.isArray(list) ? list.map((g) => [g.row, g.col]) : null;
};

// ---- 1) 止颂 ----
const TIER_L = 3;
const lidA = 'chess_x_stardust_4011lessng_a', lidB = 'chess_x_stardust_4011lessng_b';
if (!chess[lidA] || !chess[lidB]) {
  let maxIdent = 0, maxSort = 0;
  for (const v of Object.values(chess)) {
    maxIdent = Math.max(maxIdent, Number(v.identifier) || 0);
    maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
  }
  const tpl = chess['chess_char_3_11_a'];
  const tplG = chess[tpl.goldenId] || tpl;
  const u = table[LESSNG];
  const rangeId = u.phases[0].rangeId;
  const grid = rangeGridOf(rangeId) || clone(tpl.rangeGrid);
  const base = {
    ...clone(tpl),
    name: '止颂', appellation: u.appellation || '', charId: LESSNG,
    profession: u.profession, subProfessionId: u.subProfessionId, subProfessionName: tpl.subProfessionName,
    position: u.position, nationId: u.nationId || 'leithanien', rarity: 6,
    dmgType: tpl.dmgType, attackKind: tpl.attackKind, projectile: tpl.projectile, canHitFly: tpl.canHitFly,
    rangeId, rangeGrid: grid, trait: mkTrait(LESSNG), talents: mkTalents(LESSNG),
    tokens: [], potDown: null, module: null,
    assets: {
      avatar: LESSNG, avatarGolden: LESSNG + '_2', portrait: LESSNG + '_1', portraitGolden: LESSNG + '_2',
      spine: LESSNG, skillIcon: '', subProfIcon: tpl.assets?.subProfIcon || null,
    },
  };
  const mk = (golden, id) => {
    const status = econ(TIER_L, golden);
    const st = statsAt(LESSNG, status);
    const skills = mkSkills(LESSNG, status);
    const v = clone(golden ? tplG : tpl);
    Object.assign(v, clone(base));
    v.chessId = id; v.baseId = lidA; v.goldenId = lidB; v.isGolden = golden;
    v.tier = TIER_L; v.identifier = ++maxIdent; v.shopSortId = ++maxSort;
    v.visible = true; v.isHidden = false; v.isDiy = false;
    v.bonds = ['lethaniaShip', 'quassusShip'];
    v.garrisonIds = [`garrison_x_stardust_4011lessng_${golden ? 'b' : 'a'}`];
    v.price = priceOf(TIER_L, golden); v.sellPrice = sellOf(TIER_L, golden);
    v.upgradeChessId = golden ? null : lidB; v.upgradeNum = golden ? 0 : (config.economy.mergeCount ?? 3);
    v.status = { phase: status.phase, level: status.level, skillLevel: status.skillLevel, equipLevel: status.equipLevel };
    v.stats = st.stats; v.immunities = st.immunities; v.module = null;
    v.skills = skills; v.skill = clone(skills[0] || {});
    v.assets.skillIcon = skills[0]?.iconId || '';
    return v;
  };
  chess[lidA] = mk(false, lidA);
  chess[lidB] = mk(true, lidB);
  console.log('+ 止颂', lidA, '/', lidB, 'tier', TIER_L);
}

// 止颂特质：获得时获得一件 / 两件莱塔尼亚小鼓
for (const [gid, owner, n, word] of [
  ['garrison_x_stardust_4011lessng_a', lidA, 1, '一件'],
  ['garrison_x_stardust_4011lessng_b', lidB, 2, '两件'],
]) {
  garrisons[gid] = {
    garrisonId: gid,
    desc: `<获得时>获得${word}“莱塔尼亚小鼓”`,
    descRaw: `<获得时>获得<@ba.vup>${word}</>“莱塔尼亚小鼓”`,
    eventType: 'SERVER_GAIN', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
    effectType: 'SERVER_GAIN_EQUIP', effectKey: 'SERVER_GAIN_EQUIP',
    battleRuneKey: null, charLevel: 0,
    bb: { count: n }, bbStr: { chess: DRUM }, owners: [owner],
  };
}

// ---- 2) 车尔尼：改 2 阶 + 换特质 ----
const TIER_C = 2;
for (const [id, golden] of [['chess_char_3_01_a', false], ['chess_char_3_01_b', true]]) {
  const rec = chess[id];
  if (!rec) continue;
  const status = econ(TIER_C, golden);
  const st = statsAt(CZERNY, status);
  rec.tier = TIER_C;
  rec.price = priceOf(TIER_C, golden); rec.sellPrice = sellOf(TIER_C, golden);
  rec.status = { phase: status.phase, level: status.level, skillLevel: status.skillLevel, equipLevel: status.equipLevel };
  rec.stats = st.stats; rec.immunities = st.immunities;
  rec.garrisonIds = [`garrison_x_stardust_4047pianst_${golden ? 'b' : 'a'}`];
  console.log(`~ 车尔尼 ${id} → tier ${TIER_C}，特质换成售出折扣`);
}

for (const [gid, owner, n, word] of [
  ['garrison_x_stardust_4047pianst_a', 'chess_char_3_01_a', 1, '下一名'],
  ['garrison_x_stardust_4047pianst_b', 'chess_char_3_01_b', 2, '下两名'],
]) {
  garrisons[gid] = {
    garrisonId: gid,
    desc: `<售出时>${word}【莱塔尼亚】干员购买时所需资金-2`,
    descRaw: `<售出时>${word}【莱塔尼亚】干员购买时所需资金<@ba.vup>-2</>`,
    eventType: 'SERVER_CHESS_SOLD', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
    effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    battleRuneKey: null, charLevel: 0,
    bb: { uses: n, amount: 2 }, bbStr: { bond: 'lethaniaShip' }, owners: [owner],
  };
}
for (const gid of ['garrison_210_a', 'garrison_210_b']) {
  if (garrisons[gid]) { delete garrisons[gid]; console.log('- 旧特质', gid); }
}

// ---- 盟约成员表 ----
for (const [bondId, id] of [['lethaniaShip', lidA], ['quassusShip', lidA]]) {
  const bond = bonds[bondId];
  if (!bond) continue;
  for (const key of ['members', 'visibleMembers']) {
    const list = Array.isArray(bond[key]) ? bond[key] : (bond[key] = []);
    if (!list.includes(id)) list.push(id);
  }
}

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(GARRISONS, JSON.stringify(garrisons));
writeFileSync(BONDS, JSON.stringify(bonds));

// ---- 素材（技能图标缺的补） ----
async function download(rel, dest) {
  if (existsSync(dest)) return true;
  try {
    const r = await fetch(MIRROR_Y + rel);
    if (!r.ok) return false;
    mkdirSync(dirname(dest), { recursive: true });
    writeFileSync(dest, Buffer.from(await r.arrayBuffer()));
    return true;
  } catch { return false; }
}
assets.skills = assets.skills || {};
for (const s of ['skchr_lessng_1', 'skchr_lessng_2', 'skchr_lessng_3']) {
  if (assets.skills[s]) continue;
  const ok = await download(`skill/skill_icon_${s}.png`, join(PUBLIC, 'assets/skill', s + '.png'));
  if (ok) { assets.skills[s] = `/assets/skill/${s}.png`; console.log('+ 技能图标', s); }
  else console.log('! 技能图标缺', s);
}
writeFileSync(ASSETS, JSON.stringify(assets));
console.log('done');
