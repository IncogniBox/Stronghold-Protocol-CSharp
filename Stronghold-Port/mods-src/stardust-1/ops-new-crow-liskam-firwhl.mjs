// mods-src/stardust-1/ops-new-crow-liskam-firwhl.mjs
// 重返星尘（2026-12-25）：
//   黑（char_340_shwaz）移除【崩解】盟约
//   新增 3 名干员：
//     羽毛笔 char_421_crow  3阶 灵巧/崩解：<休整期结束时>自身已激活的盟约层数+6/+12（引擎 SERVER_ADD_BOND_CHESS_ALL）
//     雷蛇   char_107_liskam 2阶 坚守/崩解：<获得时>【坚守】【崩解】层数+4/+8（无需激活盟约，引擎 SERVER_ADD_BOND）
//     火哨   char_493_firwhl 3阶 不屈/助力：<进入休整期时>场上已激活且层数最高的核心盟约及附加盟约层数+2/+4
//                                      （此干员在整备区也生效，行为在 C# StardustBondsMeta.FirwhlPrepStart）
// 素材：头像 / 立绘 / 技能图标取 yuanyan3060 镜像，Spine 取 fexli 镜像（只补缺的）。
// 用法：node mods-src/stardust-1/ops-new-crow-liskam-firwhl.mjs
// 之后运行：node mods-src/stardust-1/align-official-operators.mjs --extra=chess_x_stardust_421crow_a,chess_x_stardust_421crow_b,chess_x_stardust_107liskam_a,chess_x_stardust_107liskam_b,chess_x_stardust_493firwhl_a,chess_x_stardust_493firwhl_b
import { readFileSync, writeFileSync, copyFileSync, mkdirSync, existsSync } from 'node:fs';
import { join, dirname } from 'node:path';
import { pathToFileURL } from 'node:url';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const CONFIG = join(VDIR, 'config.json');
const ASSETS = join(APP, 'data', 'assets.json');
const PUBLIC = join(APP, 'public');
const MIRROR_Y = 'https://gh-proxy.com/https://raw.githubusercontent.com/yuanyan3060/ArknightsGameResource/main/';
const MIRROR_F = 'https://gh-proxy.com/https://raw.githubusercontent.com/fexli/ArknightsResource/main/spine/';

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds'], [GARRISONS, 'garrisons'], [ASSETS, 'assets']]) {
  copyFileSync(src, join(process.env.TEMP, `before-crow-liskam-firwhl-${name}.json`));
}

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const clone = (v) => JSON.parse(JSON.stringify(v));
const chess = read(CHESS);
const bonds = read(BONDS);
const garrisons = read(GARRISONS);
const config = read(CONFIG);
const assets = read(ASSETS);

const priceOf = (tier, golden) =>
  (config.economy.chessPrice[String(tier)] || {})[golden ? 'golden' : 'normal'] ?? 3;
const sellOf = (tier, golden) =>
  (config.economy.chessSell[String(tier)] || {})[golden ? 'golden' : 'normal'] ?? 1;
const statusOf = (tier, golden) => {
  const s = config.economy.chessStatus[String(tier)][golden ? 'golden' : 'normal'];
  return { phase: s.phase, level: s.level, skillLevel: s.skillLevel, equipLevel: s.equipLevel };
};
const up = (s) => `<@ba.vup>${s}</>`;

function mkGarrison(gid, owner, rec) {
  garrisons[gid] = {
    garrisonId: gid, desc: rec.desc, descRaw: rec.descRaw,
    eventType: rec.eventType, eventTypeDesc: rec.eventTypeDesc, eventTypeIcon: rec.eventTypeIcon,
    effectType: rec.effectType, effectKey: rec.effectKey, battleRuneKey: rec.battleRuneKey ?? null,
    charLevel: 0, bb: rec.bb || {},
    bbStr: Object.keys(rec.bbStr || {}).length ? rec.bbStr : { garrison_key: gid },
    owners: [owner],
  };
}

// ---- 黑：移除【崩解】盟约 ----
for (const [id, rec] of Object.entries(chess)) {
  if (!rec || rec.charId !== 'char_340_shwaz' || !id.startsWith('chess_x_stardust_')) continue;
  if (Array.isArray(rec.bonds) && rec.bonds.includes('quassusShip')) {
    rec.bonds = rec.bonds.filter((b) => b !== 'quassusShip');
    console.log(`- ${id} 移除 quassusShip → bonds=${rec.bonds.join(',')}`);
  }
}

let maxIdent = 0, maxSort = 0;
for (const v of Object.values(chess)) {
  maxIdent = Math.max(maxIdent, Number(v.identifier) || 0);
  maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
}

const SPECS = [
  {
    key: '421crow', charId: 'char_421_crow', name: '羽毛笔', tier: 3,
    bonds: ['skillfulShip', 'quassusShip'],
    template: ['chess_char_3_20_a', 'chess_char_3_20_b'],
    garrison: {
      desc: '<休整期结束时>自身已激活的盟约层数+6',
      descRaw: `<休整期结束时>自身已激活的盟约层数${up('+6')}`,
      eventType: 'SERVER_PREP_FIN', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'SERVER_ADD_BOND_CHESS_ALL', effectKey: 'SERVER_ADD_BOND_CHESS_ALL',
      bb: { count: 6 }, bbStr: { conditionkey: 'character_target_inboard' },
    },
    garrisonElite: {
      desc: '<休整期结束时>自身已激活的盟约层数+12',
      descRaw: `<休整期结束时>自身已激活的盟约层数${up('+12')}`,
      eventType: 'SERVER_PREP_FIN', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'SERVER_ADD_BOND_CHESS_ALL', effectKey: 'SERVER_ADD_BOND_CHESS_ALL',
      bb: { count: 12 }, bbStr: { conditionkey: 'character_target_inboard' },
    },
  },
  {
    key: '107liskam', charId: 'char_107_liskam', name: '雷蛇', tier: 2,
    bonds: ['steadShip', 'quassusShip'],
    template: ['chess_char_2_01_a', 'chess_char_2_01_b'],
    garrison: {
      desc: '<获得时>【坚守】【崩解】层数+4（无需激活盟约）',
      descRaw: `<获得时>【坚守】【崩解】层数${up('+4')}（无需激活盟约）`,
      eventType: 'SERVER_GAIN', eventTypeDesc: '单次叠加', eventTypeIcon: 'icon_bond',
      effectType: 'SERVER_ADD_BOND', effectKey: 'SERVER_ADD_BOND',
      bb: { count: 4 }, bbStr: { bond: 'steadShip,quassusShip' },
    },
    garrisonElite: {
      desc: '<获得时>【坚守】【崩解】层数+8（无需激活盟约）',
      descRaw: `<获得时>【坚守】【崩解】层数${up('+8')}（无需激活盟约）`,
      eventType: 'SERVER_GAIN', eventTypeDesc: '单次叠加', eventTypeIcon: 'icon_bond',
      effectType: 'SERVER_ADD_BOND', effectKey: 'SERVER_ADD_BOND',
      bb: { count: 8 }, bbStr: { bond: 'steadShip,quassusShip' },
    },
  },
  {
    key: '493firwhl', charId: 'char_493_firwhl', name: '火哨', tier: 3,
    bonds: ['indomShip', 'deputShip'],
    template: ['chess_char_3_20_a', 'chess_char_3_20_b'],
    garrison: {
      desc: '<进入休整期时>场上已激活且层数最高的核心盟约及附加盟约层数+2（此干员在整备区也生效）',
      descRaw: `<进入休整期时>场上已激活且层数最高的核心盟约及附加盟约层数${up('+2')}（此干员在整备区也生效）`,
      eventType: 'SERVER_PREP_START', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
      bb: { count: 2 },
    },
    garrisonElite: {
      desc: '<进入休整期时>场上已激活且层数最高的核心盟约及附加盟约层数+4（此干员在整备区也生效）',
      descRaw: `<进入休整期时>场上已激活且层数最高的核心盟约及附加盟约层数${up('+4')}（此干员在整备区也生效）`,
      eventType: 'SERVER_PREP_START', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
      bb: { count: 4 },
    },
  },
];

// 先移除可能残留的同 charId 记录
for (const spec of SPECS) {
  for (const [id, rec] of Object.entries(chess)) {
    if (rec && rec.charId === spec.charId && id.startsWith('chess_x_stardust_')) {
      delete chess[id];
      console.log(`- 清理旧记录 ${id}`);
    }
  }
}

for (const spec of SPECS) {
  const { charId, tier } = spec;
  const idA = `chess_x_stardust_${spec.key}_a`, idB = `chess_x_stardust_${spec.key}_b`;
  const gidA = `garrison_x_stardust_${spec.key}_a`, gidB = `garrison_x_stardust_${spec.key}_b`;
  const tplA = chess[spec.template[0]], tplB = chess[spec.template[1]];
  if (!tplA || !tplB) throw new Error(`模板缺失 ${spec.template.join(',')}`);
  const mk = (tpl, golden, id, gid) => {
    const v = clone(tpl);
    Object.assign(v, {
      chessId: id, baseId: idA, goldenId: idB, isGolden: golden,
      tier, visible: true, isHidden: false, isDiy: false, chessType: 'NORMAL',
      identifier: ++maxIdent, shopSortId: ++maxSort,
      charId, name: spec.name,
      bonds: spec.bonds.slice(),
      garrisonIds: [gid],
      price: priceOf(tier, golden), sellPrice: sellOf(tier, golden),
      upgradeNum: golden ? 0 : (config.economy.mergeCount ?? 3),
      upgradeChessId: golden ? null : idB,
      status: statusOf(tier, golden),
      backup: { charId, tmplId: null, skillIndex: 0, uniEquipId: null, potRank: 0 },
      skill: null, skills: [], talents: [], tokens: [], module: null,
    });
    delete v.standInFor; delete v.diyFor;
    return v;
  };
  chess[idA] = mk(tplA, false, idA, gidA);
  chess[idB] = mk(tplB, true, idB, gidB);
  mkGarrison(gidA, idA, spec.garrison);
  mkGarrison(gidB, idB, spec.garrisonElite);
  console.log(`+ ${spec.name} (${charId}) tier ${tier} → ${idA} / ${idB}  bonds=${spec.bonds.join(',')}`);
}

// 盟约成员同步（只记基础形态 _a）
const AFFECTED_BONDS = ['skillfulShip', 'quassusShip', 'steadShip', 'indomShip', 'deputShip'];
for (const bondId of AFFECTED_BONDS) {
  const bond = bonds[bondId];
  if (!bond) { console.log(`! 缺盟约 ${bondId}`); continue; }
  const members = [];
  for (const rec of Object.values(chess)) {
    if (!rec || rec.isGolden || rec.visible === false || rec.isHidden) continue;
    if (Array.isArray(rec.bonds) && rec.bonds.includes(bondId)) members.push(rec.chessId);
  }
  bond.members = members;
  bond.visibleMembers = members.slice();
  console.log(`~ ${bondId} members=${members.length}`);
}

write(CHESS, chess);
write(BONDS, bonds);
write(GARRISONS, garrisons);

// ---- 素材（只补缺的） ----
async function download(url, dest) {
  if (existsSync(dest)) return true;
  for (const base of [MIRROR_Y, MIRROR_F]) {
    try {
      const r = await fetch(base + url);
      if (!r.ok) continue;
      mkdirSync(dirname(dest), { recursive: true });
      writeFileSync(dest, Buffer.from(await r.arrayBuffer()));
      return true;
    } catch { /* 下一个镜像 */ }
  }
  return false;
}

const { parseSkel } = await import(pathToFileURL(join(APP, 'tools', 'assets', 'skel.mjs')).href);
const { resolveRoles } = await import(pathToFileURL(join(APP, 'tools', 'assets', 'anim-roles.mjs')).href);

async function addCharAssets(cid, skillIds) {
  const report = [];
  if (!assets.chars?.[cid]) {
    const okAvatar = await download(`avatar/${cid}.png`, join(PUBLIC, 'assets/char/avatar', cid + '.png'));
    await download(`avatar/${cid}_2.png`, join(PUBLIC, 'assets/char/avatar', cid + '_2.png'));
    await download(`portrait/${cid}_1.png`, join(PUBLIC, 'assets/char/portrait', cid + '_1.png'));
    await download(`portrait/${cid}_2.png`, join(PUBLIC, 'assets/char/portrait', cid + '_2.png'));
    for (const [side, low] of [['Front', 'front'], ['Back', 'back']]) {
      for (const ext of ['skel', 'atlas', 'png'])
        await download(`${cid}/${cid}/${side}/${cid}.${ext}`, join(PUBLIC, 'assets/spine/op', cid, low, `${cid}.${ext}`));
    }
    assets.chars = assets.chars || {};
    assets.chars[cid] = {
      avatar: `/assets/char/avatar/${cid}.png`,
      avatarE2: `/assets/char/avatar/${cid}_2.png`,
      portrait: `/assets/char/portrait/${cid}_1.png`,
      portraitE2: `/assets/char/portrait/${cid}_2.png`,
      spine: {
        front: {
          skel: `/assets/spine/op/${cid}/front/${cid}.skel`, atlas: `/assets/spine/op/${cid}/front/${cid}.atlas`,
          textures: [`/assets/spine/op/${cid}/front/${cid}.png`], pma: false,
        },
        back: {
          skel: `/assets/spine/op/${cid}/back/${cid}.skel`, atlas: `/assets/spine/op/${cid}/back/${cid}.atlas`,
          textures: [`/assets/spine/op/${cid}/back/${cid}.png`], pma: false,
        },
      },
    };
    report.push(`${cid} 头像 ${okAvatar ? 'ok' : '缺'}`);
  }
  // Spine 元数据：解析 skel 得到动画 / 事件 / 命中 / 边界
  const entry = assets.chars[cid];
  let frontBounds = null;
  for (const face of ['front', 'back']) {
    const sp = entry.spine?.[face];
    if (!sp) continue;
    const skelPath = join(PUBLIC, sp.skel.replace(/^\//, ''));
    const atlasPath = join(PUBLIC, sp.atlas.replace(/^\//, ''));
    if (!existsSync(skelPath)) { report.push(`${cid} ${face} skel 缺`); continue; }
    const atlasText = existsSync(atlasPath) ? readFileSync(atlasPath, 'utf8') : '';
    const info = parseSkel(new Uint8Array(readFileSync(skelPath)));
    if (!info.animations.length) throw new Error(`${cid} ${face} skel 解析不到动画（Spine ${info.version}）`);
    const bounds = info.bounds ?? (face === 'back' ? frontBounds : null);
    if (face === 'front') frontBounds = bounds;
    sp.pma = /(^|\n)\s*pma\s*:\s*true/i.test(atlasText);
    sp.anims = resolveRoles(info.animations, { skillIndices: [0, 1, 2], durations: info.durations });
    sp.animations = info.durations;
    sp.events = info.events;
    sp.hits = info.hits;
    sp.bounds = bounds;
    report.push(`${cid} ${face} v${info.version} bounds=${JSON.stringify(bounds)}`);
  }
  // 技能图标
  assets.skills = assets.skills || {};
  assets.skillsById = assets.skillsById || {};
  for (const sid of skillIds) {
    if (!assets.skills[sid]) {
      const ok = await download(`skill/skill_icon_${encodeURIComponent(sid)}.png`, join(PUBLIC, 'assets/skill', sid + '.png'));
      if (ok) assets.skills[sid] = `/assets/skill/${sid}.png`;
      else report.push(`技能图标缺：${sid}`);
    }
    if (assets.skills[sid]) assets.skillsById[sid] = sid;
  }
  console.log(report.join(' | '));
}

await addCharAssets('char_421_crow', ['skchr_crow_1', 'skchr_crow_2']);
await addCharAssets('char_493_firwhl', ['skchr_firwhl_1', 'skchr_firwhl_2']);
if (!assets.chars?.['char_107_liskam']) console.log('! char_107_liskam 素材缺失');

write(ASSETS, assets);
console.log('done');
