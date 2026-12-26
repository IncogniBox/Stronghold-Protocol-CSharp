// mods-src/stardust-1/build.mjs
// 把 mods-src/stardust-1/bonds/*.json 合并进星尘版本的 bonds.json / effects.json /
// config.json（activeBondIds）与根 assets.json（盟约图标），必要时给 chess.json 补成员羁绊。
//
// 用法：node mods-src/stardust-1/build.mjs
import { readFileSync, writeFileSync, readdirSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..');
const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const BONDS = join(VDIR, 'bonds.json');
const EFFECTS = join(VDIR, 'effects.json');
const CONFIG = join(VDIR, 'config.json');
const CHESS = join(VDIR, 'chess.json');
const ASSETS = join(APP, 'data', 'assets.json');

const readJson = (p) => JSON.parse(readFileSync(p, 'utf8'));
const writeJson = (p, v) => writeFileSync(p, JSON.stringify(v));
const clone = (v) => JSON.parse(JSON.stringify(v));

const bonds = readJson(BONDS);
const effects = readJson(EFFECTS);
const config = readJson(CONFIG);
const chess = readJson(CHESS);
const assets = readJson(ASSETS);

const files = readdirSync(join(ROOT, 'mods-src', 'stardust-1', 'bonds'))
  .filter((f) => f.endsWith('.json')).sort();

const summary = [];
const touchedChess = new Set();

for (const file of files) {
  const mod = readJson(join(ROOT, 'mods-src', 'stardust-1', 'bonds', file));
  const id = mod.id;
  if (!id || !mod.bond || !mod.effect) throw new Error(`${file}: id / bond / effect required`);
  if (mod.bond.bondId !== id || mod.effect.effectId !== mod.bond.effectId)
    throw new Error(`${file}: id mismatch`);

  let memberIds = [];
  if (mod.members?.mode === 'nation') {
    for (const [cid, c] of Object.entries(chess)) {
      if (!c || c.isGolden || c.nationId !== mod.members.nationId) continue;
      memberIds.push(cid);
      for (const which of ['normal', 'elite']) {
        const rec = which === 'normal' ? c : chess[c.goldenId || cid];
        if (!rec) continue;
        rec.bonds = Array.isArray(rec.bonds) ? rec.bonds : [];
        if (!rec.bonds.includes(id)) { rec.bonds.push(id); touchedChess.add(rec.id || cid); }
      }
    }
  } else {
    memberIds = Array.isArray(mod.members?.ids) ? mod.members.ids.slice() : [];
  }

  const bond = clone(mod.bond);
  bond.members = memberIds.slice();
  bond.visibleMembers = memberIds.slice();
  bonds[id] = bond;

  const effect = clone(mod.effect);
  effect.effectId = bond.effectId;
  effects[effect.effectId] = effect;

  for (const m of Object.values(config.modes || {})) {
    if (!m || !Array.isArray(m.activeBondIds)) continue;
    if (!m.activeBondIds.includes(id)) m.activeBondIds.push(id);
  }

  assets.bonds = assets.bonds || {};
  if (mod.iconFile) {
    assets.bonds[id] = '/assets/bond/' + mod.iconFile;
  } else if (!assets.bonds[id]) {
    const src = assets.bonds[mod.iconFrom];
    if (!src) throw new Error(`${file}: iconFrom ${mod.iconFrom} has no asset`);
    assets.bonds[id] = src;
  }

  summary.push(`${id}: members=${memberIds.length} icon=${assets.bonds[id]}`);
}

writeJson(BONDS, bonds);
writeJson(EFFECTS, effects);
writeJson(CONFIG, config);
writeJson(CHESS, chess);
writeJson(ASSETS, assets);

console.log(summary.join('\n'));
if (touchedChess.size) console.log(`chess bonds patched: ${touchedChess.size}`);
console.log(`done: ${files.length} bond mods merged`);
