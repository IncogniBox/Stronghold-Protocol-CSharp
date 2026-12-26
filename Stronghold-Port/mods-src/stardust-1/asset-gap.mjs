import { readFileSync, writeFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';

const TEMP = process.env.TEMP;
const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const PORT = 'D:/Stronghold-Protocol/工作区/Stronghold-Port';
const TABLE = join(TEMP, 'ak-character-table.json');
const OUT = join(PORT, 'mods-src', 'stardust-1', 'ASSET-GAP-REPORT.md');

const RAW = {
  yuanyan: 'https://raw.githubusercontent.com/yuanyan3060/ArknightsGameResource/main/',
  proxy: 'https://gh-proxy.com/',
};

const names = ['刻刀', '火神', '黑', '刻俄柏', '维什戴尔', '予愿安洁莉娜', '珊比', '莱伊', '晓歌', '九色鹿', '白金', '谬因', '卡夫卡'];
const table = JSON.parse(readFileSync(TABLE, 'utf8'));
const assets = JSON.parse(readFileSync(join(APP, 'data/assets.json'), 'utf8'));

const kitFiles = readdirSync(join(PORT, 'src/Stronghold.Sim/Sim/Kits')).filter((f) => f.endsWith('.cs'));
const kitText = kitFiles.map((f) => readFileSync(join(PORT, 'src/Stronghold.Sim/Sim/Kits', f), 'utf8')).join('\n');

const chars = names.map((name) => {
  const hit = Object.entries(table).find(([k, v]) => k.startsWith('char_') && v && v.name === name && v.profession);
  if (!hit) return { name, charId: null };
  const [charId, v] = hit;
  return {
    name, charId,
    profession: v.profession, sub: v.subProfessionId, rarity: v.rarity,
    nation: v.nationId, skills: [...new Set((v.skills || []).map((s) => s && s.skillId).filter(Boolean))],
  };
});

const head = async (url) => {
  try {
    const r = await fetch(RAW.proxy + url, { method: 'HEAD' });
    if (!r.ok) return null;
    return Number(r.headers.get('content-length') || 0);
  } catch { return null; }
};

// fexli spine tree（一次拉全量）
let spineTree = [];
try {
  const r = await fetch(RAW.proxy + 'https://api.github.com/repos/fexli/ArknightsResource/git/trees/main:spine?recursive=0');
  if (r.ok) spineTree = (await r.json()).tree || [];
} catch { /* offline */ }

const rows = [];
for (const c of chars) {
  if (!c.charId) { rows.push({ ...c, local: '—', kit: '—', avatar: '—', portrait: '—', skills: '—', spine: '—', bytes: 0 }); continue; }
  const local = assets.chars?.[c.charId] ? '有' : '缺';
  const kit = kitText.includes(c.charId) ? '有' : '缺';

  const avatarUrl = `${RAW.yuanyan}avatar/${c.charId}.png`;
  const avatarE2Url = `${RAW.yuanyan}avatar/${c.charId}_2.png`;
  const portraitUrl = `${RAW.yuanyan}portrait/${c.charId}_1.png`;
  const portraitE2Url = `${RAW.yuanyan}portrait/${c.charId}_2.png`;
  const [a1, a2, p1, p2] = await Promise.all([head(avatarUrl), head(avatarE2Url), head(portraitUrl), head(portraitE2Url)]);

  let skillBytes = 0, skillOk = 0;
  for (const s of c.skills) {
    const b = await head(`${RAW.yuanyan}skill/skill_icon_${encodeURIComponent(s)}.png`);
    if (b != null) { skillBytes += b; skillOk++; }
  }

  const files = spineTree.filter((t) => t.type === 'blob' && t.path.startsWith(`${c.charId}/`));
  const spineBytes = files.reduce((n, t) => n + (t.size || 0), 0);
  const baseSkel = files.find((t) => t.path.endsWith('.skel'));

  const avatarCell = a1 == null ? '缺' : `有(${Math.round(a1 / 1024)}KB${a2 != null ? ' +E2' : ''})`;
  const portraitCell = p1 == null ? '缺' : `有(${Math.round(p1 / 1024)}KB${p2 != null ? ' +E2' : ''})`;
  const skillCell = c.skills.length ? `${skillOk}/${c.skills.length}` : '—';
  const spineCell = files.length ? `${files.length} 文件 / ${(spineBytes / 1048576).toFixed(1)}MB${baseSkel ? '' : '（无 skel）'}` : '缺';

  rows.push({ ...c, local, kit, avatar: avatarCell, portrait: portraitCell, skills: skillCell, spine: spineCell,
    bytes: (a1 || 0) + (a2 || 0) + (p1 || 0) + (p2 || 0) + skillBytes + spineBytes });
}

const md = [];
md.push('# 缺失干员素材 dry-run');
md.push('');
md.push('生成时间：' + new Date().toISOString().slice(0, 19).replace('T', ' '));
md.push('');
md.push('数据源：Kengxxiao/ArknightsGameData（名称 → charId）、yuanyan3060（头像/立绘/技能图标）、fexli（Spine），均经 gh-proxy。');
md.push('“有/缺”指本机 0.4.1 安装的 `data/assets.json` 是否已有该角色条目；kit 指端口的 C# 注册表是否已有该 charId。');
md.push('');
md.push('| 干员 | charId | 职业 | 本机素材 | C# kit | 头像 | 立绘 | 技能图标 | Spine | 预估体积 |');
md.push('|---|---|---|---|---|---|---|---|---|---|');
for (const r of rows) {
  md.push(`| ${r.name} | ${r.charId || '未识别'} | ${r.profession || '—'} | ${r.local} | ${r.kit} | ${r.avatar} | ${r.portrait} | ${r.skills} | ${r.spine} | ${(r.bytes / 1048576).toFixed(1)}MB |`);
}
const total = rows.reduce((n, r) => n + r.bytes, 0);
md.push('');
md.push(`合计预估：${(total / 1048576).toFixed(1)}MB（只算头像/立绘/技能图标/Spine，不含语音与特效）。`);
md.push('');
md.push('说明：Spine 体积按 fexli 仓库目录列表统计；实际导入时用 `tools/assets/atlas.mjs` 归一化 atlas、`skel.mjs` + `anim-roles.mjs` 解析动作。');
writeFileSync(OUT, md.join('\n'));
console.log(md.join('\n'));
