// Convert extracted official outfits (scratch) into public/assets/skins + data/assets.json skin records.
import { readFileSync, writeFileSync, existsSync, readdirSync, mkdirSync, copyFileSync, statSync } from 'node:fs';
import { join, dirname, basename } from 'node:path';
import { pathToFileURL } from 'node:url';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const PUBLIC = APP + '/public';
const ASSETS = APP + '/data/assets.json';
const SCRATCH = 'D:/Stronghold-Protocol/工作区/解包/stardust-outfits';
const CRAWL = SCRATCH + '/outfit-fx-crawl.json';
const SKINS_DIR = SCRATCH + '/skins';

const { parseSkel } = await import(pathToFileURL(join(APP, 'tools', 'assets', 'skel.mjs')).href);
const { resolveRoles } = await import(pathToFileURL(join(APP, 'tools', 'assets', 'anim-roles.mjs')).href);
const { atlasInfo } = await import(pathToFileURL(join(APP, 'tools', 'assets', 'atlas.mjs')).href);

const assets = JSON.parse(readFileSync(ASSETS, 'utf8').replace(/^\uFEFF/, ''));
let crawl = { outfits: {} };
if (existsSync(CRAWL)) crawl = JSON.parse(readFileSync(CRAWL, 'utf8'));
const stemBySkin = {};
for (const [stem, o] of Object.entries(crawl.outfits || {})) stemBySkin[o.skinId] = stem;

function parts() {
  const out = [];
  for (const d of readdirSync(SKINS_DIR)) {
    if (!/^local-skins(-\d+)?$/.test(d)) continue;
    const dir = join(SKINS_DIR, d);
    const sj = join(dir, 'skins.json');
    if (!existsSync(sj)) continue;
    out.push({ name: d, dir, overlay: JSON.parse(readFileSync(sj, 'utf8')) });
  }
  return out;
}

function spineMeta(skelPath, atlasPath) {
  const bytes = new Uint8Array(readFileSync(skelPath));
  const atlasText = readFileSync(atlasPath, 'utf8');
  const info = parseSkel(bytes, atlasInfo(atlasText).regions);
  if (!info.animations.length) throw new Error('no animations in ' + skelPath);
  return {
    anims: resolveRoles(info.animations, { skillIndices: [0, 1, 2], durations: info.durations }),
    animations: info.durations, events: info.events, hits: info.hits, bounds: info.bounds, version: info.version,
  };
}

function applyOutfit(cid, skinId, rec, srcDir) {
  const dirRel = dirname(rec.spine && rec.spine.front ? rec.spine.front.skel : rec.avatar || rec.portrait || rec.illust);
  const outfitDir = dirRel.split('/')[1] || dirRel;
  const src = join(srcDir, dirRel);
  const destRel = `${cid}/${outfitDir}`;
  const dest = join(PUBLIC, 'assets', 'skins', destRel);
  mkdirSync(dest, { recursive: true });
  const stem = stemBySkin[skinId] || `${cid}_${outfitDir}`;
  const files = readdirSync(src);
  const outFiles = {};
  for (const f of files) {
    let name = f;
    if (f === 'front.skel') name = `${stem}.skel`;
    else if (f === 'front.atlas') name = `${stem}.atlas`;
    else if (/^front(_\d+)?\.png$/.test(f)) name = `${stem}${f.slice(5)}`;
    copyFileSync(join(src, f), join(dest, name));
    outFiles[f] = name;
  }
  // rewrite front atlas page lines to the renamed pages
  if (outFiles['front.atlas'] && outFiles['front.png']) {
    const ap = join(dest, outFiles['front.atlas']);
    let text = readFileSync(ap, 'utf8');
    text = text.split('\n').map((line) => {
      const t = line.trim();
      if (/^front(_\d+)?\.png$/.test(t)) return t.replace(/^front/, stem);
      return line;
    }).join('\n');
    writeFileSync(ap, text);
  }
  const url = (p) => `/assets/skins/${destRel}/${p}`;
  const spine = {};
  for (const face of ['front', 'back']) {
    const sk = outFiles[`${face}.skel`], at = outFiles[`${face}.atlas`];
    if (!sk || !at) continue;
    const meta = spineMeta(join(dest, sk), join(dest, at));
    const textures = files.filter((f) => new RegExp(`^${face}(_\\d+)?\\.png$`).test(f)).sort().map((f) => url(outFiles[f]));
    spine[face] = {
      skel: url(sk), atlas: url(at), textures, pma: false,
      anims: meta.anims, animations: meta.animations, events: meta.events, hits: meta.hits, bounds: meta.bounds,
    };
  }
  const out = { name: rec.name, group: rec.group };
  for (const k of ['avatar', 'portrait']) {
    const f = rec[k] && basename(rec[k]);
    if (f && outFiles[f]) out[k] = url(outFiles[f]);
  }
  const ill = rec.illust && basename(rec.illust);
  if (ill && outFiles[ill]) out.illust = url(outFiles[ill]);
  if (spine.front) out.spine = spine;
  return { record: out, dirRel: destRel, stem };
}

function applyToken(tid, skinId, rec, srcDir) {
  const dirRel = dirname(rec.spine && rec.spine.front ? rec.spine.front.skel : rec.avatar);
  const outfitDir = dirRel.split('/')[1] || dirRel;
  const src = join(srcDir, dirRel);
  const destRel = `${tid}/${outfitDir}`;
  const dest = join(PUBLIC, 'assets', 'skins', destRel);
  mkdirSync(dest, { recursive: true });
  const files = readdirSync(src);
  for (const f of files) copyFileSync(join(src, f), join(dest, f));
  const url = (p) => `/assets/skins/${destRel}/${p}`;
  const spine = {};
  for (const face of ['front', 'back']) {
    const sk = `${face}.skel`, at = `${face}.atlas`;
    if (!files.includes(sk) || !files.includes(at)) continue;
    const meta = spineMeta(join(dest, sk), join(dest, at));
    const textures = files.filter((f) => new RegExp(`^${face}(_\\d+)?\\.png$`).test(f)).sort().map(url);
    spine[face] = {
      skel: url(sk), atlas: url(at), textures, pma: false,
      anims: meta.anims, animations: meta.animations, events: meta.events, hits: meta.hits, bounds: meta.bounds,
    };
  }
  const out = { name: rec.name, group: rec.group };
  const av = rec.avatar && basename(rec.avatar);
  if (av && files.includes(av)) out.avatar = url(av);
  if (spine.front) out.spine = spine;
  return out;
}

let applied = 0, skipped = 0, appliedTokens = 0;
const touchedChars = new Set();
for (const part of parts()) {
  const chars = (part.overlay && part.overlay.chars) || {};
  for (const cid of Object.keys(chars)) {
    const entry = assets.chars && assets.chars[cid];
    if (!entry) { console.log('skip (no assets.chars entry)', cid); skipped++; continue; }
    entry.skins = entry.skins || {};
    const skins = chars[cid].skins || chars[cid];
    for (const [skinId, rec] of Object.entries(skins)) {
      try {
        const got = applyOutfit(cid, skinId, rec, part.dir);
        entry.skins[skinId] = got.record;
        touchedChars.add(cid);
        applied++;
      } catch (e) {
        console.log('FAIL', cid, skinId, e.message);
        skipped++;
      }
    }
  }
  const tokens = (part.overlay && part.overlay.tokens) || {};
  for (const tid of Object.keys(tokens)) {
    const entry = assets.tokens && assets.tokens[tid];
    if (!entry) { console.log('skip token (no assets.tokens entry)', tid); skipped++; continue; }
    entry.skins = entry.skins || {};
    const skins = tokens[tid].skins || tokens[tid];
    for (const [skinId, rec] of Object.entries(skins)) {
      try {
        const got = applyToken(tid, skinId, rec, part.dir);
        entry.skins[skinId] = got;
        appliedTokens++;
      } catch (e) {
        console.log('FAIL token', tid, skinId, e.message);
        skipped++;
      }
    }
  }
}
writeFileSync(ASSETS, JSON.stringify(assets));
console.log(`applied ${applied} operator outfits across ${touchedChars.size} operators, ${appliedTokens} summon outfits; skipped ${skipped}`);
