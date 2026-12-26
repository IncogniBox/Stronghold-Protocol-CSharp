// 给重返星尘版本里新增、但缺语音/攻击音效的干员补齐 audio 清单（并输出待提取的官方音频任务）。
// 数据源：官方客户端导出的 audio_data.json / charword_table.json（D:/Ark/1/_excel_tmp/...）。
// 用法：node mods-src/stardust-1/extract-missing-audio.mjs [--dry]
import { readFileSync, writeFileSync, existsSync, mkdirSync } from 'node:fs';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const EXCEL = 'D:/Ark/1/_excel_tmp/zh_CN/gamedata/excel/';
const ASSETS = join(APP, 'data', 'assets.json');
const PUB = join(APP, 'public');
const CHESS = join(APP, 'data', 'versions', 'stardust-1', 'chess.json');
const DRY = process.argv.includes('--dry');

const { indexAudio, indexVoice, VOICE_BATTLE_SLOTS, pickUnitSfx, assignSkillModeSfx } = await import(pathToFileURL(join(APP, 'tools', 'assets', 'audio.mjs')).href);
const { charModesFromIndex } = await import(pathToFileURL(join(APP, 'tools', 'assets', 'plan.mjs')).href);
const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const assets = read(ASSETS);
const chess = read(CHESS);
const audioData = read(join(EXCEL, 'audio_data.json'));
const charword = read(join(EXCEL, 'charword_table.json'));
const charTable = read(join(EXCEL, 'character_table.json'));
const audio = indexAudio(audioData);
const fxIndex = read(join(PUB, 'assets', 'local', 'fx', 'index.json'));
const charModes = charModesFromIndex(fxIndex);

// 目标：重返星尘可见且有官方素材记录的干员，但 audio.voice / sfx.units 任一缺失
const chars = new Map();
for (const v of Object.values(chess)) {
  if (!v || !v.charId || v.visible === false) continue;
  const c = chars.get(v.charId) || { recs: [] };
  c.recs.push(v);
  chars.set(v.charId, c);
}
const targets = [];
for (const [id, c] of chars) {
  if (!assets.chars?.[id]) continue;
  // 隐藏/预备干员不会出现：只在有棋子记录时补
  if (!assets.audio?.voice?.[id] || !assets.audio?.sfx?.units?.[id]) targets.push(id);
}
// 特殊变体干员（官方客户端没有独立 charpack/语音包）：复用原型干员的官方语音与音效
const ALIAS_SRC = { char_x_stardust_beagle2: 'char_122_beagle' };
console.log('targets', targets.length, targets.join(','));

const dirs = { cn: 'voice_cn', jp: 'voice', en: 'voice_en', kr: 'voice_kr' };
const vid = (a) => String(a).split('/')[1].toLowerCase();
const vpath = (lang, id, a) => `/assets/audio/voice/${lang}/${id}/${vid(a)}.mp3`;
const voiceSlots = indexVoice(charword, 'CN', VOICE_BATTLE_SLOTS);

const soundLeaf = (paths) => (paths && paths.length ? `/assets/audio/sfx/${paths[0]}` : null);
const sfxPools = assets.audio.sfx.pools || (assets.audio.sfx.pools = {});
const poolRef = (paths) => {
  const pool = audio.poolOf?.(paths);
  if (!pool) return null;
  const { id, ...params } = pool;
  sfxPools[id] = params;
  return id;
};
function unitSounds(sfx) {
  const roles = {};
  let mix = null;
  const pools = {};
  for (const r of ['attack', 'hit', 'die', 'born']) {
    if (!sfx[r]) continue;
    roles[r] = soundLeaf(sfx[r]);
    const m = audio.mixOf?.(sfx[r]);
    if (m) (mix || (mix = {}))[r] = m;
    if (r === 'attack' || r === 'hit') { const id = poolRef(sfx[r]); if (id) pools[r] = id; }
  }
  if (Object.keys(pools).length) roles.pools = pools;
  return { roles, mix };
}

const voiceJobs = [];
const sfxFiles = new Set();
const voiceStat = {};
for (const id of targets) {
  const srcId = ALIAS_SRC[id] || id;
  // voices: same slot table for every dub, filenames cn_xxx.mp3
  const slots = voiceSlots.get(srcId);
  if (slots) {
    for (const [tree, dir] of [['voice', 'cn'], ['voiceJp', 'jp']]) {
      const bundle = join('D:/Hypergryph/Hypergryph Launcher/games/Arknights/Arknights_Data/PersistentData/Bundles/audio/sound_beta_2', dirs[dir], `${srcId}.ab`);
      if (!existsSync(bundle)) continue;
      const entry = {};
      const clips = [];
      for (const [slot, arr] of Object.entries(slots)) {
        if (!arr?.length) continue;
        entry[slot] = arr.length === 1 ? vpath(dir, srcId, arr[0]) : arr.map((a) => vpath(dir, srcId, a));
        for (const a of arr) {
          const v = vid(a);
          const clip = v.toUpperCase();
          clips.push({ clip, out: join(PUB, 'assets', 'audio', 'voice', dir, srcId, `${v}.mp3`), url: vpath(dir, srcId, a) });
        }
      }
      if (Object.keys(entry).length) {
        (assets.audio[tree] ||= {})[id] = entry;
        voiceJobs.push({ lang: dir, id: srcId, bundle, clips });
        voiceStat[`${tree}:${id}`] = clips.length;
      }
    }
  }
  // sfx
  const recs = chars.get(srcId)?.recs || [];
  const skillsByIndex = new Map();
  for (const r of recs) for (const s of r.skills || []) {
    if (typeof s?.index === 'number') skillsByIndex.set(s.index, s);
  }
  if (!skillsByIndex.size) {
    const ch = charTable?.[srcId];
    (ch?.skills || []).forEach((x, i) => {
      const sid = typeof x === 'string' ? x : x?.skillId;
      if (sid) skillsByIndex.set(i, { index: i, skillId: sid, prefabId: sid });
    });
  }
  const idx = [...skillsByIndex.keys()].sort((a, b) => a - b);
  const short = srcId.replace(/^char_\d+_/, '');
  const sfx = pickUnitSfx(audio.unitBanks.get(srcId), { operator: true, projectile: {
    born: audio.bank(`battle.ON_PROJECTILE_BORN.projectile_chr_${short}`),
    hit: audio.bank(`battle.ON_PROJECTILE_HIT.projectile_chr_${short}`),
  } });
  const { roles: u, mix } = unitSounds(sfx);
  const cm = charModes?.get(id) ?? null;
  const skillRows = [];
  for (const i of idx) {
    const s = skillsByIndex.get(i);
    const start = s.skillId ? audio.skillBanks.get(s.skillId)?.get('ON_SKILL_START') : null;
    const linked = cm && s.skillId ? cm.skillMode.get(s.skillId) : undefined;
    skillRows.push({ index: i, skillId: s.skillId ?? null, mode: Number.isInteger(linked) ? linked : null, start: start?.[0] ?? null });
  }
  const assigned = assignSkillModeSfx(audio.unitBanks.get(id), skillRows, cm?.modes ?? null, cm?.skillMode ?? null);
  const skillSfx = {}, attacks = {}, hits = {}, attackMix = {}, hitMix = {}, attackPools = {}, hitPools = {};
  for (const i of idx) {
    const s = skillsByIndex.get(i);
    const ss = audio.skillBanks.get(s.skillId)?.get('ON_SKILL_START');
    if (ss?.length) skillSfx[String(i)] = soundLeaf(ss);
    const ak = assigned.attacks[String(i)];
    if (ak) {
      attacks[String(i)] = soundLeaf(ak);
      const m = audio.mixOf?.(ak); if (m) attackMix[String(i)] = m;
      const p = poolRef(ak); if (p) attackPools[String(i)] = p;
    }
    const hk = assigned.hits[String(i)];
    if (hk) {
      hits[String(i)] = soundLeaf(hk);
      const m = audio.mixOf?.(hk); if (m) hitMix[String(i)] = m;
      const p = poolRef(hk); if (p) hitPools[String(i)] = p;
    }
  }
  const primarySkill = skillSfx[String(idx[0])];
  if (primarySkill) u.skill = primarySkill;
  if (Object.keys(skillSfx).length > 1) u.skills = skillSfx;
  if (Object.keys(attacks).length) u.attacks = attacks;
  if (Object.keys(hits).length) u.hits = hits;
  if (Object.keys(attackMix).length) u.attackMix = attackMix;
  if (Object.keys(hitMix).length) u.hitMix = hitMix;
  if (Object.keys(attackPools).length) u.attackPools = attackPools;
  if (Object.keys(hitPools).length) u.hitPools = hitPools;
  if (mix) u.mix = mix;
  if (Object.keys(u).length) {
    assets.audio.sfx.units[id] = u;
    const collect = (v) => {
      if (typeof v === 'string') { if (v.startsWith('/assets/audio/sfx/')) sfxFiles.add(v); }
      else if (v && typeof v === 'object') for (const x of Object.values(v)) collect(x);
    };
    collect({ attack: u.attack, hit: u.hit, die: u.die, born: u.born, skill: u.skill, skills: u.skills, attacks: u.attacks, hits: u.hits });
  }
}
const missingSfx = [...sfxFiles].filter((u) => !existsSync(join(PUB, u))).sort();
const missingVoice = voiceJobs.flatMap((j) => j.clips).filter((c) => !existsSync(c.out));
console.log('voice dubs:', Object.keys(voiceStat).length, 'clips', voiceJobs.reduce((s, j) => s + j.clips.length, 0), 'missing files', missingVoice.length);
console.log('sfx manifest urls', sfxFiles.size, 'missing files', missingSfx.length);
console.log('missing sfx sample', missingSfx.slice(0, 20));
const outDir = join(process.env.TEMP || '.', 'sp-missing-audio');
mkdirSync(outDir, { recursive: true });
writeFileSync(join(outDir, 'jobs.json'), JSON.stringify({ targets, voiceJobs, missingSfx }, null, 1));
if (!DRY) {
  writeFileSync(ASSETS, JSON.stringify(assets));
  console.log('wrote assets.json');
}
console.log('jobs', join(outDir, 'jobs.json'));
