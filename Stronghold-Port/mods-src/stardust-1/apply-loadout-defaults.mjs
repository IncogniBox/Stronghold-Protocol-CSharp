// mods-src/stardust-1/apply-loadout-defaults.mjs
// 把 loadout-defaults.json（干员调配导出 stronghold-loadout-*.json）的默认技能 / 默认模组落到星尘 chess.json。
//   · 常规干员：由 align-official-operators.mjs --loadout 按覆盖重建（已含技能/模组默认与模组属性/特质/天赋）。
//   · 本脚本补齐 align 覆盖不到的记录：
//       1) 官方表里没有的棋子（无畏米格鲁、奥尔佳）：直接切默认技能（skill / skills[].isDefault / assets.skillIcon）；
//       2) 本地官方表缺少的新模组（引星棘刺 003、缪尔赛思 004、蕾缪安 003）：从新版官方记录取模组条目，
//          重算 stats / trait / talents / potDown 与 module / modules[].isDefault。
// 用法：node mods-src/stardust-1/apply-loadout-defaults.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const DEFAULTS = fileURLToPath(new URL('./loadout-defaults.json', import.meta.url));
const SOURCES = [
  join(APP, 'data', 'versions', 'act3autochess-v3_1_1', 'chess.json'),
  join(APP, 'data', 'chess.json'),
];

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const clone = (v) => JSON.parse(JSON.stringify(v));
const chess = read(CHESS);
const defaults = read(DEFAULTS).byChar || {};
const sourceChess = SOURCES.map((p) => { try { return read(p); } catch { return {}; } });

copyFileSync(CHESS, join(process.env.TEMP, 'before-loadout-defaults-chess.json'));

const recordsByChar = {};
for (const [id, r] of Object.entries(chess)) {
  if (!r || !r.charId) continue;
  (recordsByChar[r.charId] = recordsByChar[r.charId] || []).push(id);
}

function mergeTalentChanges(base, changes) {
  const talents = (base || []).map((t) => clone(t));
  for (const ch of changes || []) {
    const { talentIndex, ...rest } = ch;
    const rec = { index: talentIndex, ...rest, fromModule: true };
    const at = talentIndex >= 0 ? talents.findIndex((x) => x.index === talentIndex) : -1;
    if (at >= 0) {
      const old = talents[at];
      talents[at] = {
        ...rec,
        name: rec.name || old.name, desc: rec.desc ?? old.desc, descRaw: rec.descRaw ?? old.descRaw,
        bb: { ...old.bb, ...rec.bb }, bbStr: { ...old.bbStr, ...rec.bbStr },
        rangeGrid: rec.rangeGrid || old.rangeGrid, tokenKey: rec.tokenKey || old.tokenKey,
        hidden: old.hidden && rec.hidden,
      };
    } else {
      talents.push(rec);
    }
  }
  return talents.filter((t) => t.name || t.desc || Object.keys(t.bb).length || t.tokenKey);
}

function findSourceModule(charId, moduleId) {
  for (const src of sourceChess) {
    for (const rec of Object.values(src)) {
      if (!rec || rec.charId !== charId || !rec.isGolden) continue;
      const mods = rec.modules || [];
      const hit = mods.find((m) => m.uniEquipId === moduleId);
      if (hit) return { modules: mods, entry: hit };
    }
  }
  return null;
}

function applySkill(rec, want) {
  const chosen = (rec.skills || []).find((s) => s.index === want);
  if (!chosen) return false;
  for (const s of rec.skills) s.isDefault = s.index === want;
  const { isDefault, ...rest } = chosen;
  rec.skill = clone(rest);
  if (rec.assets && chosen.iconId) rec.assets.skillIcon = chosen.iconId;
  return true;
}

function applyModule(rec, charId, want) {
  const ownMods = rec.modules || [];
  let source = ownMods.find((m) => m.uniEquipId === want) ? { modules: ownMods, entry: ownMods.find((m) => m.uniEquipId === want) } : null;
  if (!source) source = findSourceModule(charId, want);
  if (!source) return false;
  const oldMod = ownMods.find((m) => m.uniEquipId === rec.module?.id) || ownMods.find((m) => m.isDefault);
  const oldAttr = oldMod?.attr || {};
  const newEntry = source.entry;
  const attr = newEntry.attr || {};

  rec.modules = clone(source.modules).map((m) => ({ ...m, isDefault: m.uniEquipId === want }));
  rec.module = {
    id: newEntry.uniEquipId,
    name: newEntry.name || null,
    type: newEntry.typeName || null,
    level: newEntry.level ?? rec.module?.level ?? 0,
    active: true,
  };

  if (rec.statsBase) {
    rec.stats = { ...rec.statsBase };
    for (const [k, v] of Object.entries(attr)) {
      if (k in rec.stats) rec.stats[k] = rec.statsBase[k] + v;
    }
  }
  const delta = {};
  for (const k of new Set([...Object.keys(attr), ...Object.keys(oldAttr)])) {
    const d = (attr[k] || 0) - (oldAttr[k] || 0);
    if (d) delta[k] = d;
  }
  for (const row of Object.values(rec.potDown || {})) {
    for (const path of Object.keys(row)) {
      if (!path.startsWith('stats.')) continue;
      const stat = path.slice(6);
      if (delta[stat]) row[path] = row[path] + delta[stat];
    }
  }
  if (newEntry.traitOverride) rec.trait = clone(newEntry.traitOverride);
  if (rec.talentsBase) rec.talents = mergeTalentChanges(rec.talentsBase, newEntry.talentChanges || []);
  return true;
}

let changedSkill = 0, changedModule = 0, missing = 0;
for (const [cid, cfg] of Object.entries(defaults)) {
  const ids = recordsByChar[cid];
  if (!ids) { console.log(`skip ${cid}: not in stardust-1`); missing++; continue; }
  for (const id of ids) {
    const rec = chess[id];
    if (cfg.skill !== undefined) {
      const cur = (rec.skills || []).find((s) => s.isDefault)?.index ?? rec.skill?.index;
      if (cur !== cfg.skill && applySkill(rec, cfg.skill)) {
        console.log(`~ ${id} default skill ${cur} -> ${cfg.skill}`);
        changedSkill++;
      }
    }
    if (cfg.module !== undefined && rec.isGolden) {
      const curMod = (rec.modules || []).find((m) => m.isDefault)?.uniEquipId
        ?? (rec.module?.active ? rec.module.id : 'none');
      if (curMod !== cfg.module && applyModule(rec, cid, cfg.module)) {
        console.log(`~ ${id} default module ${curMod} -> ${cfg.module}`);
        changedModule++;
      }
    }
  }
}

writeFileSync(CHESS, JSON.stringify(chess));
console.log(`done: skill ${changedSkill}, module ${changedModule}, skipped-char ${missing}`);
