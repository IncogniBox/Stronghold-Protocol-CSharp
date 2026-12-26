// 修正晓歌 / 九色鹿的技能 id 与图标，并补齐技能图标素材。
import { readFileSync, writeFileSync, mkdirSync, existsSync } from 'node:fs';
import { join, dirname } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const chess = JSON.parse(readFileSync(join(VDIR, 'chess.json'), 'utf8'));
const assets = JSON.parse(readFileSync(join(APP, 'data', 'assets.json'), 'utf8'));
const MIRROR = 'https://gh-proxy.com/https://raw.githubusercontent.com/Aceship/Arknight-Images/main';

async function download(rel, dest) {
  if (existsSync(dest)) return;
  const res = await fetch(`${MIRROR}/${rel}`);
  if (!res.ok) return;
  mkdirSync(dirname(dest), { recursive: true });
  writeFileSync(dest, Buffer.from(await res.arrayBuffer()));
}

for (const id of Object.keys(chess)) {
  if (!/^chess_x_stardust_(497ctable|4019ncdeer)_(a|b)$/.test(id)) continue;
  const rec = chess[id];
  for (const s of rec.skills || []) {
    if (!s.skillId && s.prefabId) s.skillId = s.prefabId;
    if (!s.iconId && s.prefabId) s.iconId = s.prefabId;
  }
  if (rec.skill && !rec.skill.skillId && rec.skill.prefabId) {
    rec.skill.skillId = rec.skill.prefabId;
    rec.skill.iconId = rec.skill.prefabId;
  }
  for (const s of rec.skills || []) {
    if (!s.iconId) continue;
    const dest = join(APP, 'public', 'assets', 'skill', `${s.iconId}.png`);
    await download(`skills/skill_icon_${s.iconId}.png`, dest);
    assets.skills[s.iconId] = `/assets/skill/${s.iconId}.png`;
  }
}
writeFileSync(join(VDIR, 'chess.json'), JSON.stringify(chess));
writeFileSync(join(APP, 'data', 'assets.json'), JSON.stringify(assets));
console.log('patched skills');
