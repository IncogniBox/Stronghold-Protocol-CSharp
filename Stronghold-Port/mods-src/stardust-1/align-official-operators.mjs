// mods-src/stardust-1/align-official-operators.mjs
// 把重返星尘里所有新增干员（chess_x_stardust_*）按官方客户端数据表重新对齐：
//   数值(满潜 + 模组属性)、天赋(含潜能链/模组天赋)、技能(含占位符解析、范围、触发策略)、
//   特性(含模组覆写)、模组(metadata / 可选模组列表)、潜能 potDown、tokens、assets、战斗分类。
// 描述里的 {key:fmt} 占位符由官方数据表 + blackboard 解析为客户端文案。
// 保留自定义字段：chessId/baseId/…、tier、bonds、garrisonIds、price/upgrade、status（含自定义 eliteIconId）、
// backup、directToHand、workshop 等。
//
// 默认技能 / 默认模组可由 mods-src/stardust-1/loadout-defaults.json（干员调配导出）覆盖。
// 用法：node mods-src/stardust-1/align-official-operators.mjs [--dry] [--loadout] [--extra=<id,id>]
//   --loadout：只对齐 loadout-defaults.json 里列出的干员（按其中的默认技能 / 模组重建）
import { readFileSync, writeFileSync, existsSync } from 'node:fs';
import { join } from 'node:path';
import { pathToFileURL, fileURLToPath } from 'node:url';
import { isDeepStrictEqual } from 'node:util';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const EXCEL = 'D:/Ark/1/_excel_tmp/zh_CN/gamedata/excel/';
const MORPH_DIR = 'D:/Stronghold-Protocol/工作区/解包/莫菲丝/data/';
const RESEARCH_ASSETS = join(APP, 'docs', 'research', '07-assets.json');
const DRY = process.argv.includes('--dry');
const LOADOUT_MODE = process.argv.includes('--loadout');

// 默认技能 / 模组覆盖（干员调配导出 loadout-defaults.json 的 byChar：{ skill?: 技能 index, module?: 模组 id }）
const LOADOUT_DEFAULTS = (() => {
  const p = fileURLToPath(new URL('./loadout-defaults.json', import.meta.url));
  if (!existsSync(p)) return {};
  const j = JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
  return j.byChar || j;
})();

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const clone = (v) => JSON.parse(JSON.stringify(v));
const isPlainObj = (v) => !!v && typeof v === 'object' && !Array.isArray(v);

const { createOfficialUnitBuilders } = await import(
  pathToFileURL(join(APP, 'server', 'plugins', 'officialUnitBuilder.js')).href
);
const { atRank, stripPotential } = await import(
  pathToFileURL(join(APP, 'shared', 'potential.js')).href
);

const warnings = [];
const B = createOfficialUnitBuilders((m) => warnings.push(m));

// =============================================================================================================
// 1) 官方数据表（本地官方客户端 + 莫菲丝解包表）

const charTable = read(join(EXCEL, 'character_table.json'));
const skillTable = read(join(EXCEL, 'skill_table.json'));
const rangeTable = read(join(EXCEL, 'range_table.json'));
const uniequipMain = read(join(EXCEL, 'uniequip_table.json'));
const battleEquip = { ...read(join(EXCEL, 'battle_equip_table.json')) };
const activity = read(join(EXCEL, 'activity_table.json'));
const ac = activity.autoChessData;
const season = activity.activity?.AUTOCHESS_SEASON?.act2autochess || {};
const shopByChar = new Map();
for (const shop of Object.values(season.charShopChessDatas || {})) {
  if (shop?.charId) shopByChar.set(shop.charId, shop);
}

const uniequip = {
  ...uniequipMain,
  equipDict: { ...uniequipMain.equipDict },
  charEquip: { ...uniequipMain.charEquip },
  subProfDict: { ...uniequipMain.subProfDict },
};
if (existsSync(MORPH_DIR)) {
  const mc = read(join(MORPH_DIR, 'character_table.json'));
  const ms = read(join(MORPH_DIR, 'skill_table.json'));
  const mr = read(join(MORPH_DIR, 'range_table.json'));
  const mu = read(join(MORPH_DIR, 'uniequip_table.json'));
  const mb = read(join(MORPH_DIR, 'battle_equip_table.json'));
  Object.assign(charTable, mc);
  Object.assign(skillTable, ms);
  Object.assign(rangeTable, mr);
  Object.assign(battleEquip, mb);
  Object.assign(uniequip.equipDict, mu.equipDict || {});
  Object.assign(uniequip.charEquip, mu.charEquip || {});
  Object.assign(uniequip.subProfDict, mu.subProfDict || {});
}

const research = { assets: existsSync(RESEARCH_ASSETS) ? read(RESEARCH_ASSETS) : null };
const ctxAt = (potRank) => ({
  charTable, skillTable, rangeTable, uniequip, battleEquip, ac, research, potRank,
});

// 官方发布数据里已经用更新版规则构建好的技能触发策略（build-data 的产物，含更新版数据表的
// 角色专属行与重装默认策略）。棋子的触发以官方发布数据的形态为准，缺失时退回当前建表规则。
const officialTriggers = new Map();
for (const ver of ['stardust-1', 'act3autochess-v3_1_1', 'act3autochess-v3_1', 'act2autochess-v2_1']) {
  const p = join(APP, 'data', 'versions', ver, 'backups.json');
  if (!existsSync(p)) continue;
  const units = read(p).units || {};
  for (const [c, u] of Object.entries(units)) {
    for (const form of Object.values(u.forms || {})) {
      for (const s of form.skills || []) {
        if (!s?.skillId || !s.trigger) continue;
        if (!officialTriggers.has(c)) officialTriggers.set(c, new Map());
        const m = officialTriggers.get(c);
        if (!m.has(s.skillId)) m.set(s.skillId, clone(s.trigger));
      }
    }
  }
}

// =============================================================================================================
// 2) 潜能标注（与官方 build-data 的 annotatePotential / chainTalent 一致）

const FULL_RANK = 5; // 潜能 6 = rank 5
const POTENTIAL_TALENT_LISTS = new Set(['talents', 'talentsBase', 'talentChanges']);

function chainTalent(vals, hi) {
  const node = vals[hi];
  let m = hi;
  while (m > 0 && isDeepStrictEqual(vals[m - 1], node)) m--;
  if (m === 0) return node;
  const below = chainTalent(vals, m - 1);
  const part = {};
  for (const [k, v] of Object.entries(below)) {
    if (k === 'potMin' || k === 'potBelow' || !isDeepStrictEqual(v, node[k])) part[k] = v;
  }
  return { ...node, potMin: m, potBelow: part };
}

function annotatePotential(vals, path, potDown, label) {
  const full = vals[FULL_RANK];
  if (vals.every((v) => isDeepStrictEqual(v, full))) return full;
  const key = path[path.length - 1];
  if (POTENTIAL_TALENT_LISTS.has(key) && vals.every((v) => Array.isArray(v) && v.length === full.length)) {
    return full.map((_, i) => chainTalent(vals.map((v) => v[i]), FULL_RANK));
  }
  if (isPlainObj(full) && vals.every((v) => isPlainObj(v) && isDeepStrictEqual(Object.keys(v), Object.keys(full)))) {
    const o = {};
    for (const k of Object.keys(full)) o[k] = annotatePotential(vals.map((v) => v[k]), [...path, k], potDown, label);
    return o;
  }
  if (Array.isArray(full) && vals.every((v) => Array.isArray(v) && v.length === full.length)) {
    return full.map((_, i) => annotatePotential(vals.map((v) => v[i]), [...path, i], potDown, label));
  }
  if (!path.length || path.some((k) => String(k).includes('.'))) {
    warnings.push(`${label}: a potential-dependent value at "${path.join('/')}" cannot be written as a potDown path`);
    return full;
  }
  for (let r = FULL_RANK - 1; r >= 0; r--) {
    if (!isDeepStrictEqual(vals[r], vals[r + 1])) (potDown[r] ||= {})[path.join('.')] = vals[r];
  }
  return full;
}

function withPotentialData(vals, label) {
  const potDown = {};
  const out = annotatePotential(vals, [], potDown, label);
  const res = Object.keys(potDown).length && isPlainObj(out) ? { ...out, potDown } : out;
  for (let r = 0; r <= FULL_RANK; r++) {
    if (!isDeepStrictEqual(stripPotential(atRank(res, r)), stripPotential(vals[r]))) {
      warnings.push(`potential ${label}: shared/potential.js atRank does not rebuild rank ${r}`);
    }
  }
  return res;
}

// =============================================================================================================
// 3) 每个新增干员的默认模组 / 默认技能

const moduleIdByChar = new Map();
const skillIndexByChar = new Map();

function pickModuleId(charId) {
  if (moduleIdByChar.has(charId)) return moduleIdByChar.get(charId);
  const shop = shopByChar.get(charId);
  const eqs = uniequip.charEquip?.[charId] || [];
  const override = LOADOUT_DEFAULTS[charId]?.module;
  let id = null;
  if (override && eqs.includes(override)
      && uniequip.equipDict?.[override]?.type !== 'INITIAL' && battleEquip[override]) {
    id = override;
  } else if (shop?.defaultUniEquipId && eqs.includes(shop.defaultUniEquipId)
      && uniequip.equipDict?.[shop.defaultUniEquipId]?.type !== 'INITIAL') {
    id = shop.defaultUniEquipId;
  } else {
    id = eqs.find((x) => {
      const meta = uniequip.equipDict?.[x];
      return meta && meta.type !== 'INITIAL' && battleEquip[x];
    }) || null;
  }
  moduleIdByChar.set(charId, id);
  return id;
}

function pickSkillIndex(charId, char, existing) {
  if (skillIndexByChar.has(charId)) return skillIndexByChar.get(charId);
  const shop = shopByChar.get(charId);
  const override = LOADOUT_DEFAULTS[charId]?.skill;
  const ids0 = (char.skills || []).map((s) => s?.skillId);
  if (Number.isInteger(override) && override >= 0 && override < ids0.length && ids0[override]) {
    skillIndexByChar.set(charId, override);
    return override;
  }
  let idx = -1;
  if (shop && Number.isInteger(shop.defaultSkillIndex)) idx = shop.defaultSkillIndex;
  if (idx < 0) {
    const ids = (char.skills || []).map((s) => s?.skillId);
    const cur = existing?.skill?.skillId;
    idx = ids.indexOf(cur);
  }
  if (idx < 0) idx = 0;
  skillIndexByChar.set(charId, idx);
  return idx;
}

// =============================================================================================================
// 4) 生成某个潜能档位的记录

function classifyTypeOf(meta) {
  return meta ? `${meta.typeName1 || ''}${meta.typeName2 ? '-' + meta.typeName2 : ''}` : null;
}

function buildAtRank(existing, charId, r) {
  const ctx = ctxAt(r);
  const char = charTable[charId];
  if (!char) return null;
  const label = existing.chessId;
  const st = existing.status || {};
  const phase = Number.isFinite(st.phase) ? st.phase : 0;
  const level = Number.isFinite(st.level) ? st.level : 1;
  const skillLevel = Number.isFinite(st.skillLevel) ? st.skillLevel : 1;
  const equipLevel = Number.isFinite(st.equipLevel) ? st.equipLevel : 0;

  const modId = pickModuleId(charId);
  const meta = modId ? uniequip.equipDict?.[modId] : null;
  let modulePhase = null;
  if (modId && equipLevel > 0) {
    modulePhase = battleEquip[modId]?.phases?.find((p) => p.equipLevel === equipLevel) || null;
    if (!modulePhase) warnings.push(`${label}: module ${modId} has no level ${equipLevel}`);
  }
  let module = null;
  if (modId) {
    module = {
      id: modId, name: meta?.uniEquipName || null, type: classifyTypeOf(meta),
      level: equipLevel, active: equipLevel > 0 && !!modulePhase,
    };
  } else if (equipLevel > 0) {
    module = { id: null, name: null, type: null, level: equipLevel, active: false };
  }

  const moduleParts = B.splitModuleParts(modulePhase);
  const attrs = B.withPotential(char, B.interpolateAttrs(char, phase, level), r, label);
  const bonus = {};
  for (const b of modulePhase?.attributeBlackboard || []) bonus[b.key] = (bonus[b.key] || 0) + b.value;
  const stats = B.statsFrom(attrs, bonus);
  const immunities = B.immunitiesOf(attrs);

  const rangeId = char.phases?.[phase]?.rangeId || null;
  const rangeGrid = B.rangeGrid(ctx, rangeId);
  const traitDefault = B.traitRecord(ctx, char, phase, level, moduleParts.op, existing.chessId, r);

  const defaultSkillIndex = pickSkillIndex(charId, char, existing);
  const skillRecs = [];
  (char.skills || []).forEach((se, i) => {
    if (!se?.skillId) return;
    if (i !== defaultSkillIndex && !B.unlocked(se.unlockCond, phase, level)) return;
    const s = B.buildSkill(ctx, se.skillId, skillLevel, null, label);
    if (!s) return;
    s.trigger = B.resolveTrigger(ctx, char, charId, i, s, {
      operator: true, chessId: existing.baseId, baseGrid: rangeGrid,
    });
    const offTrig = officialTriggers.get(charId)?.get(se.skillId);
    if (offTrig) {
      s.trigger = clone(offTrig);
    } else if (char.profession === 'TANK' && s.skillType === 'MANUAL' && s.trigger.rawRule === 'TAKE_DAMAGE') {
      // 更新版官方构建：重装干员的 MANUAL 技能不再等受击（DEFAULT）；若技能自身扩大了攻击范围则升为 ACTIVE_RANGE
      const active = B.activeAttackGrid(s, rangeGrid);
      s.trigger = active && rangeGrid && B.strictlyContains(active, rangeGrid)
        ? { rule: 'ACTIVE_RANGE', rawRule: 'TAKE_DAMAGE', customRangeGrid: active }
        : { rule: 'DEFAULT', rawRule: 'TAKE_DAMAGE', customRangeGrid: null };
    }
    s.index = i;
    s.overrideTokenKey = se.overrideTokenKey || null;
    skillRecs.push(s);
  });
  const defaultSkill = skillRecs.find((s) => s.index === defaultSkillIndex);
  if (!defaultSkill) warnings.push(`${label}: default skill index ${defaultSkillIndex} not found`);
  const skills = skillRecs.map((s) => ({ ...s, isDefault: s.index === defaultSkillIndex }));

  const talentList = B.baseTalentList(ctx, char, phase, level, label, r);
  const talents = B.mergeTalentChanges(
    talentList,
    B.moduleTalentChanges(ctx, moduleParts.op, phase, level, label, r),
  );

  // 保留自定义字段，清掉旧的/模板残留的对齐字段
  const rec = clone(existing);
  for (const k of [
    'skill', 'skills', 'talents', 'trait', 'tokens', 'module', 'assets',
    'statsBase', 'traitBase', 'talentsBase', 'modules', 'potDown', 'placeOnRanged',
    'stats', 'immunities', 'rangeId', 'rangeGrid',
    'dmgType', 'attackKind', 'projectile', 'canHitFly', 'targetPriority',
  ]) delete rec[k];

  rec.name = char.name;
  rec.appellation = char.appellation;
  rec.rarity = B.rarityOf(char) ?? existing.rarity ?? null;
  rec.profession = char.profession;
  rec.subProfessionId = char.subProfessionId;
  rec.subProfessionName = uniequip.subProfDict?.[char.subProfessionId]?.subProfessionName || existing.subProfessionName || null;
  rec.position = char.position;
  rec.nationId = char.nationId || null;

  rec.stats = stats;
  rec.immunities = immunities;
  rec.rangeId = rangeId;
  rec.rangeGrid = rangeGrid;
  Object.assign(rec, traitDefault.classify);
  rec.trait = traitDefault.trait;
  rec.skill = defaultSkill ? clone(defaultSkill) : null;
  rec.skills = skills;
  rec.talents = talents;
  rec.module = module;

  if (existing.isGolden && equipLevel > 0) {
    rec.statsBase = B.statsFrom(attrs, {});
    rec.traitBase = B.traitRecord(ctx, char, phase, level, [], existing.chessId, r).trait;
    rec.talentsBase = B.mergeTalentChanges(talentList, []);
    const modules = [];
    for (const id of uniequip.charEquip?.[charId] || []) {
      const m = uniequip.equipDict?.[id];
      if (!m || m.type === 'INITIAL') continue;
      const ph = battleEquip[id]?.phases?.find((p) => p.equipLevel === equipLevel) || null;
      if (!ph) { warnings.push(`${label}: module ${id} has no level ${equipLevel} (not selectable)`); continue; }
      const parts = B.splitModuleParts(ph);
      const hasTraitPart = parts.op.some((pt) => B.bestCandidate(pt.overrideTraitDataBundle?.candidates, phase, level, r));
      const tr = hasTraitPart ? B.traitRecord(ctx, char, phase, level, parts.op, existing.chessId, r) : null;
      modules.push({
        uniEquipId: id,
        name: m.uniEquipName || null,
        typeName: classifyTypeOf(m),
        typeIcon: m.typeIcon || null,
        icon: m.uniEquipIcon || id,
        isDefault: id === modId,
        level: equipLevel,
        attr: B.moduleAttr(ph),
        traitOverride: tr ? tr.trait : null,
        talentChanges: B.moduleTalentChanges(ctx, parts.op, phase, level, label, r),
      });
    }
    rec.modules = modules;
  }

  if (B.placeOnRangedOf(rec.position, rec.traitBase || rec.trait)) rec.placeOnRanged = true;

  // Tokens / summons：displayTokenDict + 默认技能 overrideTokenKey + 天赋 tokenKey（与官方 build-data 一致）
  const skillToken = defaultSkill?.overrideTokenKey || null;
  for (const t of [...(rec.talents || []), ...(rec.talentsBase || [])]) {
    if (t.tokenKey && !charTable[t.tokenKey] && skillToken && charTable[skillToken]) {
      t.containerTokenKey = t.tokenKey;
      t.tokenKey = skillToken;
    }
  }
  const tokenUse = (skillRec) => {
    const skTok = skillRec?.overrideTokenKey || null;
    const use = new Map();
    const add = (id, src) => {
      if (!use.has(id)) use.set(id, new Set());
      use.get(id).add(src);
    };
    for (const id of Object.keys(char.displayTokenDict || {})) add(id, 'display');
    if (skTok) add(skTok, 'skill');
    for (const t of rec.talents || []) {
      const key = t.containerTokenKey ? (skTok && charTable[skTok] ? skTok : t.tokenKey) : t.tokenKey;
      if (key) add(key, 'talent');
    }
    const count = (id) => {
      const tal = (rec.talents || []).find((t) =>
        (t.containerTokenKey ? (skTok && charTable[skTok] ? skTok : t.tokenKey) : t.tokenKey) === id
        && typeof t.bb?.cnt === 'number');
      const skillCnt = skTok === id ? skillRec?.bb?.cnt : undefined;
      return tal ? tal.bb.cnt : typeof skillCnt === 'number' ? skillCnt : null;
    };
    return { use, count };
  };
  const defUse = tokenUse(defaultSkill);
  const tokens = [...defUse.use.keys()]
    .filter((id) => !!charTable[id])
    .sort(B.naturalCmp);
  rec.tokens = tokens;

  // 资源
  const e2Avatar = B.hasE2Art(ctx, charId, 'avatar');
  const e2Portrait = B.hasE2Art(ctx, charId, 'portrait');
  rec.assets = {
    avatar: existing.isGolden && e2Avatar ? `${charId}_2` : charId,
    avatarGolden: e2Avatar ? `${charId}_2` : charId,
    portrait: `${charId}_${existing.isGolden && e2Portrait ? 2 : 1}`,
    portraitGolden: `${charId}_${e2Portrait ? 2 : 1}`,
    spine: charId,
    skillIcon: rec.skill?.iconId || null,
    subProfIcon: `sub_${char.subProfessionId}_icon`,
  };

  return rec;
}

// =============================================================================================================
// 5) 主流程

const chess = read(CHESS);
const extraArg = process.argv.find((a) => a.startsWith('--extra='));
const extraIds = extraArg ? extraArg.slice('--extra='.length).split(',').filter(Boolean) : [];
const ids = Object.keys(chess).filter((k) => (LOADOUT_MODE
  ? (!!LOADOUT_DEFAULTS[chess[k]?.charId] || extraIds.includes(k))
  : (k.includes('x_stardust') || extraIds.includes(k))));
// 先处理非精锐形态，让默认技能可从基础记录继承
ids.sort((a, b) => Number(chess[a].isGolden) - Number(chess[b].isGolden) || a.localeCompare(b));

const skipped = [];
const done = [];
for (const id of ids) {
  const existing = chess[id];
  const charId = existing?.charId;
  if (!charId || !charTable[charId]) { skipped.push(`${id} (${charId || 'no charId'}): not in official tables`); continue; }
  const passes = [];
  let ok = true;
  for (let r = 0; r <= FULL_RANK; r++) {
    const rec = buildAtRank(existing, charId, r);
    if (!rec) { ok = false; break; }
    passes.push(rec);
  }
  if (!ok) { skipped.push(`${id}: build failed`); continue; }
  const aligned = withPotentialData(passes, id);
  chess[id] = aligned;
  done.push(`${id} ${aligned.name} tier=${aligned.tier} equip=${aligned.status?.equipLevel}`
    + ` module=${aligned.module?.id || 'none'} modules=${(aligned.modules || []).length}`
    + ` skills=${aligned.skills?.length || 0} tokens=${(aligned.tokens || []).join(',') || '-'}`);
}

// 占位符 / 引用自检
const PH = /\{[A-Za-z_][A-Za-z0-9_.\[\]@]*:[^{}]*\}/;
const bad = [];
for (const id of ids) {
  const r = chess[id];
  if (!r) continue;
  const txt = JSON.stringify({ skills: r.skills, skill: r.skill, talents: r.talents, talentsBase: r.talentsBase, trait: r.trait, traitBase: r.traitBase, modules: r.modules });
  const hit = txt.match(new RegExp(PH.source, 'g'));
  if (hit) bad.push(`${id}: ${[...new Set(hit)].join(' ')}`);
  if (r.module?.id && r.charId) {
    const eqs = uniequip.charEquip?.[r.charId] || [];
    if (!eqs.includes(r.module.id)) bad.push(`${id}: module ${r.module.id} not in charEquip`);
  }
}

const uniqWarn = [...new Set(warnings)];
console.log(done.join('\n'));
if (skipped.length) console.log('\nSKIPPED:\n' + skipped.join('\n'));
if (bad.length) console.log('\nPROBLEMS:\n' + bad.join('\n'));
if (uniqWarn.length) console.log('\nWARNINGS:\n' + uniqWarn.slice(0, 40).join('\n'));
console.log(`\ndone ${done.length}/${ids.length}, problems ${bad.length}, warnings ${uniqWarn.length}${DRY ? ' (dry run)' : ''}`);

if (!DRY) {
  writeFileSync(CHESS, JSON.stringify(chess));
  console.log('written ' + CHESS);
}
