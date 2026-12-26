import { readFileSync, readdirSync, writeFileSync, renameSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { join } from 'node:path';
import assert from 'node:assert/strict';

const here = fileURLToPath(new URL('.', import.meta.url));
const data = join(here, '../../../../上游/v0.4.2/data/versions/stardust-1');
const read = path => JSON.parse(readFileSync(path, 'utf8').replace(/^\uFEFF/, ''));
const fields = new Set(['name','desc','descRaw','duration','spCost','initSp','spType',
  'maxChargeTime','rangeWidths','replaceBb','skillType','durationType','rangeId','rangeGrid','bb','iconId']);

function equipDefaultModule(rec, spec, key) {
  const { level, attr, talent } = spec[key];
  assert.equal(rec.module.id, spec.id);
  rec.statsBase ??= { ...rec.stats };
  rec.traitBase ??= structuredClone(rec.trait);
  rec.talentsBase ??= structuredClone(rec.talents);
  rec.stats = { ...rec.statsBase };
  for (const [stat, delta] of Object.entries(attr)) rec.stats[stat] += delta;
  for (const row of Object.values(rec.potDown ?? {})) {
    for (const path of Object.keys(row).filter(k => k.startsWith('stats.'))) {
      const stat = path.slice(6);
      const base = row['statsBase.' + stat] ??= row[path];
      row[path] = base + (attr[stat] ?? 0);
    }
  }
  rec.status.equipLevel = level;
  Object.assign(rec.module, { level, active: true, name: spec.name });
  rec.trait = { ...rec.traitBase, ...spec.trait, descRaw: spec.trait.desc };
  rec.talents = structuredClone(rec.talentsBase);
  const talentChanges = [];
  if (talent) {
    const base = rec.talents[talent.index];
    assert.equal(base.name, talent.name);
    const { index, ...change } = talent;
    talentChanges.push({ talentIndex: index, ...change, descRaw: change.desc });
    rec.talents[index] = { ...base, ...change, descRaw: change.desc,
      bb: { ...base.bb, ...change.bb }, fromModule: true };
  }
  rec.modules ??= [];
  let mod = rec.modules.find(m => m.uniEquipId === spec.id);
  if (!mod) {
    mod = { uniEquipId: spec.id, typeName: rec.module.type,
      typeIcon: rec.module.type.toLowerCase(), icon: spec.id };
    rec.modules.push(mod);
  }
  Object.assign(mod, { name: spec.name, isDefault: true, level, attr,
    traitOverride: rec.trait, talentChanges });
}

export function applyOperator(chess, patch) {
  const records = Object.values(chess).filter(c => c.charId === patch.charId && !c.isDiy);
  assert.equal(records.length, 2, patch.charId);
  for (const [key, gold] of [['normal',false], ['golden',true]]) {
    const rec = records.find(c => c.isGolden === gold);
    assert.ok(rec, key);
    if (patch.subProfession) {
      rec.subProfessionId = patch.subProfession.id;
      rec.subProfessionName = patch.subProfession.name;
    }
    // Preserve existing module bonuses and potential offsets, including on reapplication.
    for (const [stat, value] of Object.entries(patch.baseStats?.[key] ?? {})) {
      const base = rec.statsBase ?? rec.stats;
      assert.ok(Object.hasOwn(base,stat) && Number.isFinite(base[stat]) && Number.isFinite(value), stat);
      const delta = value - base[stat];
      const bonus = rec.stats[stat] - base[stat];
      base[stat] = value;
      rec.stats[stat] = value + bonus;
      for (const row of Object.values(rec.potDown ?? {})) {
        for (const path of ['stats.' + stat, 'statsBase.' + stat])
          if (Object.hasOwn(row,path)) row[path] += delta;
      }
    }
    if (patch.trait) {
      for (const trait of [rec.trait, rec.traitBase, ...(rec.modules ?? []).map(m => m.traitOverride)])
        if (trait) Object.assign(trait, patch.trait);
    }
    if (patch.talents) {
      // Replace obsolete potential and module variants of the reworked talents too.
      for (const list of [rec.talents, rec.talentsBase]) {
        if (!list) continue;
        for (const talent of patch.talents) {
          assert.equal(list[talent.index]?.name, talent.name);
          list[talent.index] = { ...talent, descRaw: talent.descRaw ?? talent.desc,
            bbStr: {}, rangeGrid: null, hidden: false, fromModule: false };
        }
      }
      for (const mod of rec.modules ?? [])
        mod.talentChanges = (mod.talentChanges ?? []).filter(t =>
          !patch.talents.some(talent => talent.index === t.talentIndex));
    }
    if (patch.defaultModule) equipDefaultModule(rec, patch.defaultModule, key);
    for (const [id, edits] of Object.entries(patch[key])) {
      const skill = rec.skills.find(s => s.skillId === id);
      assert.ok(skill, id);
      for (const field of Object.keys(edits)) assert.ok(fields.has(field), field);
      for (const target of rec.skill.skillId === id ? [skill,rec.skill] : [skill]) {
        const { bb, replaceBb, rangeWidths, ...rest } = edits;
        if (rangeWidths) {
          target.rangeGrid = rangeWidths.flatMap((width,i) =>
            Array.from({length:width}, (_,x) => [(rangeWidths.length-1)/2-i,x]));
          target.rangeId = null;
          target.trigger = { ...target.trigger, customRangeGrid: target.rangeGrid };
        }
        Object.assign(target, rest);
        if (bb) target.bb = replaceBb ? { ...bb } : { ...target.bb, ...bb };
      }
    }
  }
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  assert.equal(read(join(data,'config.json')).version.id, 'act3autochess@V3_1_stardust');
  const path = join(data,'chess.json');
  const chess = read(path);
  const tokenPath = join(data,'tokens.json');
  const tokens = read(tokenPath);
  const files = [path,tokenPath].map((name,i) => {
    const value = [chess,tokens][i];
    return {name,value,before:JSON.stringify(value)};
  });
  const dir = join(here,'operators');
  const seen = new Set();
  for (const name of readdirSync(dir).filter(n => n.endsWith('.json')).sort()) {
    const patch = read(join(dir,name));
    assert.ok(!seen.has(patch.charId), name);
    seen.add(patch.charId);
    applyOperator(chess,patch);
    for (const [id,stats] of Object.entries(patch.tokenStats ?? {})) {
      const token = tokens[id];
      assert.ok(token.owners.every(key => chess[key]?.charId === patch.charId),id);
      for (const record of [token,...Object.values(token.variants)]) {
        for (const [field,value] of Object.entries(stats)) {
          assert.ok(Object.hasOwn(record.stats,field) && Number.isFinite(value),field);
          record.stats[field] = value;
        }
      }
    }
  }
  console.log(seen.size, 'operators checked');
  for (const {name,value,before} of files) {
    const after = JSON.stringify(value);
    if (after === before) continue;
    if (!process.argv.includes('--write')) { console.log('Changes pending:',name); continue; }
    const tmp = name + '.operators.tmp';
    writeFileSync(tmp, after, { flag:'wx' });
    renameSync(tmp,name);
    console.log('Updated',name);
  }
}
