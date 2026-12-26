// mods-src/stardust-1/fix-ave-official.mjs
// 按官方客户端数据（character_table / skill_table / battle_equip_table / uniequip_table）
// 批量修正颂乐人偶 5 人的 a/b 两套 chess 数据：
//   a = 精英二 1 级 + 满潜能（无模组，技能 7 级）
//   b = 精英二 60 级 + 满潜能 + 三级模组（技能 M3）
// 不处理语音与时装资源。
// 用法：node mods-src/stardust-1/fix-ave-official.mjs
import { readFileSync, writeFileSync } from 'node:fs';

const EXCEL = 'D:/Ark/1/_excel_tmp/zh_CN/gamedata/excel/';
const CHESS = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1/chess.json';

const ct = JSON.parse(readFileSync(EXCEL + 'character_table.json', 'utf8'));
const st = JSON.parse(readFileSync(EXCEL + 'skill_table.json', 'utf8'));
const be = JSON.parse(readFileSync(EXCEL + 'battle_equip_table.json', 'utf8'));
const ue = JSON.parse(readFileSync(EXCEL + 'uniequip_table.json', 'utf8'));
const chess = JSON.parse(readFileSync(CHESS, 'utf8'));

const IDS = ['char_4182_oblvns', 'char_4183_mortis', 'char_4184_dolris', 'char_4185_amoris', 'char_4186_tmoris'];
const keyOf = (id, form) => `chess_x_stardust_${id.slice(5).replace('_', '')}_${form}`;
const equipOf = id => (ue.charEquip[id] || []).find(e => e.includes('_002_')) || (ue.charEquip[id] || [])[0];
const round = v => Math.round(v);

/** 潜能加成（只取加法项） */
function potSum(c, attr) {
  let n = 0;
  for (const r of c.potentialRanks || [])
    for (const m of r?.buff?.attributes?.attributeModifiers || [])
      if (m.attributeType === attr && m.formulaItem === 'ADDITION') n += m.value;
  return n;
}

/** 模组 3 级属性加成 */
function modAttr(eid, key) {
  let n = 0;
  for (const ph of be[eid]?.phases || []) if (ph.equipLevel === 3)
    for (const a of ph.attributeBlackboard || []) if (a.key === key) n += a.value;
  return n;
}

/** 阶段线性插值面板 */
function phaseStat(c, phase, level) {
  const f = c.phases[phase].attributesKeyFrames;
  const a = f[0].data, z = f[f.length - 1].data, max = f[f.length - 1].level;
  const t = (level - 1) / (max - 1);
  const L = k => a[k] + (z[k] - a[k]) * t;
  return { hp: L('maxHp'), atk: L('atk'), def: L('def'), res: L('magicResistance'), cost: a.cost, block: a.blockCnt, bat: a.baseAttackTime };
}

const bbOf = (s, i) => Object.fromEntries((s.levels[i].blackboard || []).map(x => [x.key, x.value]));

/** 官方文案：<@ba.x> → med 的 <$ba.x>，并把 {key:0%} 模板替换成实际数值 */
function fmtText(text, bb) {
  let t = String(text || '').replace(/<@ba\.([\w.]+)>/g, '<$ba.$1>');
  t = t.replace(/\{([^}:]+)(?::([^}]+))?\}/g, (m, key, f) => {
    const v = bb?.[key];
    if (v === undefined) return m;
    if (f && f.includes('%')) return Math.round(v * 100) + '%';
    return String(v);
  });
  return t;
}
const stripTags = t => String(t || '').replace(/<[^>]*>/g, '');

/** 天赋 0 的官方文案（a=精英二基础，b=模组三级升级文案） */
function officialTalentDesc(cid, isB) {
  if (!isB) return ct[cid].talents[0].candidates.at(-1).description || '';
  const eid = equipOf(cid);
  const ds = [];
  for (const ph of be[eid]?.phases || []) if (ph.equipLevel === 3)
    for (const p of ph.parts || [])
      for (const x of p.addOrOverrideTalentDataBundle?.candidates || [])
        if (x.talentIndex === 0 && x.upgradeDescription) ds.push(x.upgradeDescription);
  return ds[ds.length - 1] || '';
}
const officialTalentBB = (cid, isB) => {
  const base = ct[cid].talents[0].candidates.at(-1).blackboard;
  const eid = equipOf(cid);
  const cands = [];
  for (const ph of be[eid]?.phases || []) if (ph.equipLevel === 3)
    for (const p of ph.parts || [])
      for (const x of p.addOrOverrideTalentDataBundle?.candidates || [])
        if (x.talentIndex === 0 && x.upgradeDescription) cands.push(x.blackboard);
  if (!isB || !cands.length) return Object.fromEntries(base.map(x => [x.key, x.value]));
  return Object.fromEntries(cands[cands.length - 1].map(x => [x.key, x.value]));
};

/** 把官方技能黑板转成 mod kit 使用的键 */
function skillBB(id, key) {
  const s = st[id], L = s.levels[key], b = bbOf(s, key);
  const common = { level: key + 1, spCost: L.spData.spCost, initSp: L.spData.initSp, maxChargeTime: L.spData.maxChargeTime, duration: L.duration >= 0 ? L.duration : 0 };
  switch (id) {
    case 'skchr_oblvns_1':
      return { ...common, bb: { notes: 8, scales: [b.atk_scale, b.atk_scale_2, b.atk_scale_3, b.atk_scale_4, b.atk_scale_5, b.atk_scale_6, b.atk_scale_7, b.atk_scale_8], angle: b.angle, charges: L.spData.maxChargeTime } };
    case 'skchr_oblvns_2':
      return { ...common, bb: { atkMul: 1 + b['attack@atk'], aspd: b['attack@attack_speed'], hits: 2, dmgType: 'arts', passby_delay: b.passby_delay ?? 0.5 } };
    case 'skchr_oblvns_3':
      return { ...common, bb: { hits: 4, atk_scale: b['attack@atk_scale'], rangeExtend: 1 } };
    case 'skchr_mortis_1':
      return { ...common, bb: { def: b.def, block_cnt: b.block_cnt, taunt_level: b.taunt_level } };
    case 'skchr_mortis_2':
      return { ...common, bb: { base_attack_time: b.base_attack_time, 'attack@atk_scale': b['attack@atk_scale'], value: b.value, hits: 3 } };
    case 'skchr_dolris_1':
      return { ...common, bb: { rangeExtend: 1, share: b['attack@atk'], def_share: b['attack@def'], heal: b['attack@heal_value_s1'] } };
    case 'skchr_dolris_2':
      return { ...common, bb: { interval: b.interval, dps_scale: b['attack@atk_scale'], heal_scale: b['attack@heal_scale'], inspire: b['attack@atk'] } };
    case 'skchr_amoris_1':
      return { ...common, bb: { hits: 3, first_scale: b['attack@atk_scale_heavy'], sub_scale: b['attack@atk_scale_light'], splash_radius: 1.1 } };
    case 'skchr_amoris_2':
      return { ...common, bb: { hits: 8, main_scale: b['attack@atk_scale_heavy'], sub_scale: b['attack@atk_scale_light'], rangeExtend: 1 } };
    case 'skchr_tmoris_1':
      return { ...common, bb: { hits: b.times, atk_scale: b.atk_scale, charges: L.spData.maxChargeTime } };
    case 'skchr_tmoris_2':
      return { ...common, bb: { dps_scale: b['attack@atk_scale'], fear_dur: b.fear, talent_scale: b.talent_scale, interval: b['attack@interval'] } };
    default:
      return { ...common, bb: b };
  }
}

/** 天赋值（按官方基础/模组 3 级转换到 mod 键） */
function talentBB(cid, t) {
  if (cid === 'char_4182_oblvns') {
    const ratio = t.def_penetrate_ratio, res = t.magic_resist_penetrate_ratio;
    return { def_pen: ratio, res_pen: res, max_stack: t.max_cnt, def_penetrate_ratio: ratio, magic_resist_penetrate_ratio: res, 'attack@angle': t['attack@angle'], delay: t.delay, max_cnt: t.max_cnt };
  }
  if (cid === 'char_4183_mortis')
    return { damage_resistance: t.damage_resistance, dark_damage_mul_factor: t.dark_damage_mul_factor, def: t.def, prob: t.prob, delta_time: t.delta_time };
  if (cid === 'char_4184_dolris') return { interval: t['attack@heal_cd'], heal_scale: t['attack@heal_scale'] };
  if (cid === 'char_4185_amoris') return { prob: t.prob, fragile: +(t.damage_scale - 1).toFixed(4), fragile_dur: t['weak[limit]'] };
  if (cid === 'char_4186_tmoris') return { prob: t.prob, sluggish_dur: t.sluggish, mark: t.mark };
  return t;
}

function patchStats(rec, s, moduleAttr, aspd) {
  Object.assign(rec.stats, {
    maxHp: round(s.hp), atk: round(s.atk), def: round(s.def), res: round(s.res),
    cost: s.cost, blockCnt: s.block, bat: s.bat, aspd: 100 + aspd,
  });
}

const summary = [];
for (const cid of IDS) {
  const c = ct[cid], eid = equipOf(cid);
  const pot = { hp: potSum(c, 'MAX_HP'), atk: potSum(c, 'ATK'), def: potSum(c, 'DEF'), res: potSum(c, 'MAGIC_RESISTANCE'), cost: potSum(c, 'COST') };
  const lv1 = phaseStat(c, 2, 1), lv60 = phaseStat(c, 2, 60);
  const mod = { hp: modAttr(eid, 'max_hp'), atk: modAttr(eid, 'atk'), def: modAttr(eid, 'def'), aspd: modAttr(eid, 'attack_speed') };

  for (const form of ['a', 'b']) {
    const isB = form === 'b';
    const rec = chess[keyOf(cid, form)];
    if (!rec) { console.log('MISS', cid, form); continue; }

    const base = isB ? lv60 : lv1;
    const s = isB
      ? { ...base, hp: base.hp + pot.hp + mod.hp, atk: base.atk + pot.atk + mod.atk, def: base.def + pot.def + mod.def, res: base.res + pot.res, cost: base.cost + pot.cost }
      : { ...base, hp: base.hp + pot.hp, atk: base.atk + pot.atk, def: base.def + pot.def, res: base.res + pot.res, cost: base.cost + pot.cost };
    patchStats(rec, s, mod, isB ? mod.aspd : 0);
    if (isB) {
      const sb = { ...base, hp: base.hp + pot.hp, atk: base.atk + pot.atk, def: base.def + pot.def, res: base.res + pot.res, cost: base.cost + pot.cost };
      rec.statsBase = { ...rec.statsBase, ...{ maxHp: round(sb.hp), atk: round(sb.atk), def: round(sb.def), res: round(sb.res), cost: sb.cost, blockCnt: sb.block, bat: sb.bat, aspd: 100 } };
    }
    rec.status = { phase: 2, level: isB ? 60 : 1, skillLevel: isB ? 10 : 4, equipLevel: isB ? 3 : 0 };

    // 模组
    if (isB) {
      rec.module = { ...(rec.module || {}), id: eid, level: 3, active: true };
      if (Array.isArray(rec.modules) && rec.modules[0]) {
        rec.modules[0].uniEquipId = eid;
        rec.modules[0].icon = eid;
        rec.modules[0].level = 3;
        rec.modules[0].attr = { maxHp: mod.hp, atk: mod.atk, aspd: mod.aspd, ...(mod.def ? { def: mod.def } : {}) };
      }
    } else {
      rec.module = { ...(rec.module || {}), id: eid, level: 0, active: false };
      rec.modules = [];
    }

    // 技能：a 用官方 7 级，b 用 M3（levels[9]）
    for (const sk of rec.skills || []) {
      if (!st[sk.skillId]) continue;
      const p = skillBB(sk.skillId, isB ? 9 : 3);
      sk.level = p.level;
      sk.spCost = p.spCost;
      sk.initSp = p.initSp;
      sk.maxChargeTime = p.maxChargeTime;
      sk.duration = p.duration;
      sk.bb = p.bb;
      const lvObj = st[sk.skillId].levels[isB ? 9 : 3];
      sk.descRaw = fmtText(lvObj.description, bbOf(st[sk.skillId], isB ? 9 : 3));
      sk.desc = stripTags(sk.descRaw);
    }

    // 天赋 0：a 官方基础值，b 模组 3 级值
    const rawT0 = officialTalentBB(cid, isB);
    const t0 = talentBB(cid, rawT0);
    const tDesc = officialTalentDesc(cid, isB);
    if (rec.talents?.[0]) {
      rec.talents[0].bb = { ...rec.talents[0].bb, ...t0 };
      if (tDesc) {
        rec.talents[0].descRaw = fmtText(tDesc, rawT0);
        rec.talents[0].desc = stripTags(rec.talents[0].descRaw);
      }
    }
    const mc = isB && rec.modules?.[0]?.talentChanges?.find(x => x.talentIndex === 0);
    if (mc && tDesc) {
      mc.bb = { ...mc.bb, ...rawT0 };
      mc.descRaw = fmtText(tDesc, rawT0);
      mc.desc = stripTags(mc.descRaw);
    }

    // 模组特性里 kit 会读的键（只有 b 形态带三级模组才生效）
    if (rec.trait?.bb) {
      if (cid === 'char_4185_amoris') {
        if (isB) rec.trait.bb.atk_scale = 1.15;
        else delete rec.trait.bb.atk_scale;
      }
      if (cid === 'char_4184_dolris' && isB) rec.trait.bb.atk = 0.08;
    }
    // Fever 天赋补充官方数值
    const t1 = rec.talents?.[1];
    if (t1?.bb) {
      if (cid === 'char_4185_amoris') t1.bb.atk = 0.09;
      if (cid === 'char_4186_tmoris') t1.bb.dmg_up = 0.15;
    }
    summary.push(`${cid} ${form}: ${rec.stats.maxHp}/${rec.stats.atk}/${rec.stats.def}/${rec.stats.res} 技${rec.status.skillLevel} 模${rec.status.equipLevel}`);
  }
}

writeFileSync(CHESS, JSON.stringify(chess));
console.log(summary.join('\n'));
console.log('written:', CHESS);





