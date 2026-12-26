// mods-src/stardust-1/add-pack-operators.mjs
// 第四批：把工坊包/社区素材里已有完整数据的干员导入星尘版本。
//   * 颂乐人偶 5 人（ave-mujica 包：chess 记录 + 美术 + Spine 全在包内）
//   * 卡夫卡 / 刻刀（columbia 包：chess 记录 + 美术 + Spine 全在包内）
//   * 白金（mode-recon 包的 chess 记录，美术从 Aceship/Arknight-Images 下载）
// 生成新 chess id（chess_x_stardust_<short>_a/_b），按文档/版本经济重设阶级、价格、羁绊，
// 并按 class 配置项对应的 status 用官方 character_table 重算属性。
//
// 用法：node mods-src/stardust-1/add-pack-operators.mjs
import { readFileSync, writeFileSync, mkdirSync, copyFileSync, existsSync } from 'node:fs';
import { join, dirname } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const CONFIG = join(VDIR, 'config.json');
const ASSETS = join(APP, 'data', 'assets.json');
const PUBLIC = join(APP, 'public');
const WS = 'D:/Ark/Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64/app/workshop';
const TABLE = join(process.env.TEMP, 'ak-character-table.json');
const MIRROR = 'https://gh-proxy.com/https://raw.githubusercontent.com/Aceship/Arknight-Images/main';

const chess = JSON.parse(readFileSync(CHESS, 'utf8'));
const config = JSON.parse(readFileSync(CONFIG, 'utf8'));
const assets = JSON.parse(readFileSync(ASSETS, 'utf8'));
const table = JSON.parse(readFileSync(TABLE, 'utf8'));

const clone = (v) => JSON.parse(JSON.stringify(v));
const shortId = (charId) => charId.replace(/^char_/, '').replace(/_/g, '');

// 文档：阶级 / 羁绊
const SPECS = [
  { charId: 'char_4182_oblvns', tier: 6, bonds: ['aveMujica', 'miraShip'], pack: 'ave-mujica' },
  { charId: 'char_4183_mortis', tier: 5, bonds: ['aveMujica', 'rimbillitonShip', 'indomShip'], pack: 'ave-mujica' },
  { charId: 'char_4184_dolris', tier: 4, bonds: ['aveMujica', 'deputShip'], pack: 'ave-mujica' },
  { charId: 'char_4185_amoris', tier: 2, bonds: ['aveMujica', 'skillfulShip'], pack: 'ave-mujica' },
  { charId: 'char_4186_tmoris', tier: 3, bonds: ['aveMujica', 'siracusaShip', 'soloShip'], pack: 'ave-mujica' },
  { charId: 'char_214_kafka', tier: 2, bonds: ['columbiaShip', 'raidShip'], pack: 'columbia' },
  { charId: 'char_301_cutter', tier: 1, bonds: ['columbiaShip', 'swiftShip'], pack: 'columbia' },
  { charId: 'char_204_platnm', tier: 3, bonds: ['columbiaShip', 'preciShip', 'soloShip'], pack: 'mode-recon', remoteAssets: true },
  { charId: 'char_4212_nasti', tier: 5, bonds: ['columbiaShip', 'deputShip'], pack: 'columbia', remoteAssets: true },
];

let maxIdentifier = 0, maxSort = 0;
for (const v of Object.values(chess)) {
  maxIdentifier = Math.max(maxIdentifier, Number(v.identifier) || 0);
  maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
}

function statsAt(charId, status) {
  const u = table[charId];
  if (!u) throw new Error('no character_table ' + charId);
  const frames = u.phases[status.phase - 1].attributesKeyFrames;
  const level = status.level;
  const pick = (lvl) => frames.find((f) => f.level === lvl);
  let a = frames[0], b = frames[frames.length - 1];
  if (level <= a.level) b = a;
  else if (level >= b.level) a = b;
  else {
    for (let i = 1; i < frames.length; i++) {
      if (frames[i].level >= level) { a = frames[i - 1]; b = frames[i]; break; }
    }
  }
  const t = a === b ? 0 : (level - a.level) / (b.level - a.level);
  const mix = (k) => {
    const va = Number(a.data[k]) || 0, vb = Number(b.data[k]) || 0;
    return va + (vb - va) * t;
  };
  const raw = a.data;
  return {
    stats: {
      maxHp: Math.round(mix('maxHp')),
      atk: Math.round(mix('atk')),
      def: Math.round(mix('def')),
      res: mix('magicResistance'),
      cost: raw.cost,
      blockCnt: raw.blockCnt,
      bat: raw.baseAttackTime,
      aspd: raw.attackSpeed,
      respawnTime: raw.respawnTime,
      spRecovery: raw.spRecoveryPerSec,
      hpRecoveryPerSec: raw.hpRecoveryPerSec,
      moveSpeed: raw.moveSpeed,
      tauntLevel: raw.tauntLevel,
      massLevel: raw.massLevel,
      deployLimit: raw.maxDeployCount,
      deckStack: raw.maxDeckStackCnt,
    },
    immunities: {
      stun: !!raw.stunImmune, silence: !!raw.silenceImmune, sleep: !!raw.sleepImmune,
      frozen: !!raw.frozenImmune, levitate: !!raw.levitateImmune,
    },
  };
}

function loadPack(name) {
  return {
    chess: JSON.parse(readFileSync(join(WS, name, 'chess.json'), 'utf8')),
    pack: JSON.parse(readFileSync(join(WS, name, 'pack.json'), 'utf8')),
  };
}

function findRec(packChess, charId, golden) {
  return Object.values(packChess).find((v) => v && v.charId === charId && !!v.isGolden === golden);
}

function mkdirFor(file) { mkdirSync(dirname(file), { recursive: true }); }
function copyInto(src, dest) { mkdirFor(dest); copyFileSync(src, dest); }

async function download(rel, dest) {
  if (existsSync(dest)) return;
  mkdirFor(dest);
  const res = await fetch(`${MIRROR}/${rel}`);
  if (!res.ok) { console.log('  ! download', rel, res.status); return false; }
  writeFileSync(dest, Buffer.from(await res.arrayBuffer()));
  return true;
}

const STD_ANIMS = {
  idle: 'Idle', deploy: 'Start',
  attack: { begin: null, loop: 'Attack', end: null },
  attackDown: null,
  skill: { begin: null, loop: 'Skill_1', end: null, index: 0, idle: null },
  die: 'Die', move: null, stun: null,
  skills: {
    0: { begin: null, loop: 'Skill_1', end: null, index: 0, idle: null },
    1: { begin: null, loop: 'Skill_2', end: null, index: 1, idle: null },
    2: { begin: null, loop: 'Attack', end: null, via: 'attack', index: 2, idle: null },
  },
};

function rewriteSpine(spine) {
  const out = {};
  for (const side of ['front', 'back']) {
    const s = spine?.[side];
    if (!s) continue;
    out[side] = {
      ...clone(s),
      skel: '/assets/' + s.skel.replace(/^assets\//, ''),
      atlas: '/assets/' + s.atlas.replace(/^assets\//, ''),
      textures: (s.textures || []).map((t) => '/assets/' + t.replace(/^assets\//, '')),
    };
  }
  return out;
}

function copyPackArt(packDir, charId) {
  const root = join(WS, packDir, 'assets');
  const files = [];
  // ave-mujica: assets/char/... + assets/spine/op/...
  // columbia:   assets/art/<char>/{avatar,portrait_1,...} + assets/art/<char>/{front,back}
  if (existsSync(join(root, 'char', 'avatar', charId + '.png'))) {
    const pairs = [
      ['char/avatar/' + charId + '.png', 'char/avatar/' + charId + '.png'],
      ['char/avatar/' + charId + '_2.png', 'char/avatar/' + charId + '_2.png'],
      ['char/portrait/' + charId + '.png', 'char/portrait/' + charId + '_1.png'],
      ['char/portrait/' + charId + '_1.png', 'char/portrait/' + charId + '_1.png'],
      ['char/portrait/' + charId + '_2.png', 'char/portrait/' + charId + '_2.png'],
    ];
    for (const [a, b] of pairs) {
      const s = join(root, a);
      if (existsSync(s)) { copyInto(s, join(PUBLIC, 'assets', b)); files.push(b); }
    }
    for (const side of ['front', 'back']) {
      for (const ext of ['skel', 'atlas', 'png']) {
        const rel = `spine/op/${charId}/${side}/${charId}.${ext}`;
        const s = join(root, rel);
        if (existsSync(s)) { copyInto(s, join(PUBLIC, 'assets', rel)); files.push(rel); }
      }
    }
    return files;
  }
  const art = join(root, 'art', charId);
  const pairs = [
    ['avatar.png', 'char/avatar/' + charId + '.png'],
    ['avatar_2.png', 'char/avatar/' + charId + '_2.png'],
    ['portrait_1.png', 'char/portrait/' + charId + '_1.png'],
    ['portrait_2.png', 'char/portrait/' + charId + '_2.png'],
  ];
  for (const [a, b] of pairs) {
    const s = join(art, a);
    if (existsSync(s)) { copyInto(s, join(PUBLIC, 'assets', b)); files.push(b); }
  }
  for (const side of ['front', 'back']) {
    for (const ext of ['skel', 'atlas', 'png']) {
      const rel = `spine/op/${charId}/${side}/${charId}.${ext}`;
      const s = join(art, side, charId + '.' + ext);
      if (existsSync(s)) { copyInto(s, join(PUBLIC, 'assets', rel)); files.push(rel); }
    }
  }
  return files;
}

async function remoteArt(charId, skillIcons) {
  const dl = [
    ['avatars/' + charId + '.png', 'assets/char/avatar/' + charId + '.png'],
    ['avatars/' + charId + '_2.png', 'assets/char/avatar/' + charId + '_2.png'],
    ['portraits/' + charId + '_1.png', 'assets/char/portrait/' + charId + '_1.png'],
    ['portraits/' + charId + '_2.png', 'assets/char/portrait/' + charId + '_2.png'],
  ];
  for (const side of ['front', 'back']) {
    for (const ext of ['skel', 'atlas', 'png']) {
      dl.push([
        `spineassets/character/${charId}/${side}/${charId}.${ext}`,
        `assets/spine/op/${charId}/${side}/${charId}.${ext}`,
      ]);
    }
  }
  await Promise.all(dl.map(([rel, dest]) => download(rel, join(PUBLIC, dest))));
  for (const icon of skillIcons) {
    let rel = `skills/skill_icon_${icon}.png`;
    let dest = `assets/skill/${icon}.png`;
    if (!(await download(rel, join(PUBLIC, dest)))) {
      // 少数技能图标在镜像里只有一个编号（白金 _1 缺档）：退用同干员另一张
      const alt = icon.replace(/_1$/, '_2');
      if (alt !== icon) await download(`skills/skill_icon_${alt}.png`, join(PUBLIC, dest));
    }
  }
}

const added = [];
const repaired = [];
for (const spec of SPECS) {
  const { charId, tier } = spec;
  const idA = `chess_x_stardust_${shortId(charId)}_a`;
  const idB = `chess_x_stardust_${shortId(charId)}_b`;
  const haveChess = !!(chess[idA] || chess[idB]);
  // 棋子与美术条目都齐 → 跳过；棋子已在、只缺美术清单（assets.json 被官方更新覆盖过）→ 只补美术。
  if (haveChess && assets.chars?.[charId]) { console.log('skip (exists)', charId); continue; }

  const { chess: packChess, pack } = loadPack(spec.pack);
  const normal = findRec(packChess, charId, false);
  const golden = findRec(packChess, charId, true);
  if (!haveChess && (!normal || !golden)) { console.log('source missing', charId); continue; }

  if (!haveChess) {
    const statusN = config.economy.chessStatus[String(tier)].normal;
    const statusG = config.economy.chessStatus[String(tier)].golden;
    const mk = (src, isGold, status) => {
      const v = clone(src);
      const st = statsAt(charId, status);
      v.chessId = isGold ? idB : idA;
      v.baseId = idA;
      v.goldenId = idB;
      v.isGolden = isGold;
      v.tier = tier;
      v.visible = true;
      v.isHidden = false;
      v.bonds = spec.bonds.slice();
      v.garrisonIds = [];
      v.price = (config.economy.chessPrice[String(tier)] || {})[isGold ? 'golden' : 'normal'] ?? v.price;
      v.sellPrice = 1;
      v.status = { phase: status.phase, level: status.level, skillLevel: status.skillLevel, equipLevel: status.equipLevel };
      v.stats = st.stats;
      v.immunities = st.immunities;
      v.upgradeChessId = isGold ? null : idB;
      v.upgradeNum = isGold ? 0 : (config.economy.mergeCount ?? 3);
      v.identifier = ++maxIdentifier;
      v.shopSortId = ++maxSort;
      return v;
    };
    chess[idA] = mk(normal, false, statusN);
    chess[idB] = mk(golden, true, statusG);
  }

  // ---- 美术 ----
  let spine;
  if (spec.remoteAssets) {
    const icons = [normal.skill?.iconId, golden.skill?.iconId, ...(normal.skills || []).map((s) => s.iconId)].filter(Boolean);
    await remoteArt(charId, [...new Set(icons)]);
    spine = {
      front: {
        skel: `/assets/spine/op/${charId}/front/${charId}.skel`,
        atlas: `/assets/spine/op/${charId}/front/${charId}.atlas`,
        textures: [`/assets/spine/op/${charId}/front/${charId}.png`],
        pma: false,
        anims: clone(STD_ANIMS),
      },
      back: {
        skel: `/assets/spine/op/${charId}/back/${charId}.skel`,
        atlas: `/assets/spine/op/${charId}/back/${charId}.atlas`,
        textures: [`/assets/spine/op/${charId}/back/${charId}.png`],
        pma: false,
        anims: clone(STD_ANIMS),
      },
    };
  } else {
    copyPackArt(spec.pack, charId);
    spine = rewriteSpine(pack.art?.chars?.[charId]?.spine);
    // columbia 包的 art 路径是 art/<char>/front|back，统一改写成标准 spine/op 位置；
    // 包里没有独立背面素材的（如 ave-mujica 的初华，back 复用 front）保留包内路径，避免清单指向不存在的文件。
    for (const side of ['front', 'back']) {
      if (!spine[side]) continue;
      const skel = `/assets/spine/op/${charId}/${side}/${charId}.skel`;
      if (!existsSync(join(PUBLIC, skel.replace(/^\/assets\//, '')))) continue;
      spine[side].skel = skel;
      spine[side].atlas = `/assets/spine/op/${charId}/${side}/${charId}.atlas`;
      spine[side].textures = [`/assets/spine/op/${charId}/${side}/${charId}.png`];
    }
  }

  assets.chars = assets.chars || {};
  assets.chars[charId] = {
    avatar: `/assets/char/avatar/${charId}.png`,
    avatarE2: `/assets/char/avatar/${charId}_2.png`,
    portrait: `/assets/char/portrait/${charId}_1.png`,
    portraitE2: `/assets/char/portrait/${charId}_2.png`,
    spine,
  };
  if (pack.art?.chars?.[charId]?.skills) { /* no-op, icons handled below */ }
  assets.skills = assets.skills || {};
  for (const icon of new Set([normal.skill?.iconId, golden.skill?.iconId,
    ...(normal.skills || []).map((s) => s.iconId), ...(golden.skills || []).map((s) => s.iconId)].filter(Boolean))) {
    assets.skills[icon] = `/assets/skill/${icon}.png`;
    if (!spec.remoteAssets && !existsSync(join(PUBLIC, 'assets', 'skill', icon + '.png'))) {
      const s = join(WS, spec.pack, 'assets', 'skill', icon + '.png');
      if (existsSync(s)) copyInto(s, join(PUBLIC, 'assets', 'skill', icon + '.png'));
      else {
        const s2 = join(WS, spec.pack, 'assets', 'art', 'skill', icon + '.png');
        if (existsSync(s2)) copyInto(s2, join(PUBLIC, 'assets', 'skill', icon + '.png'));
      }
    }
  }
  if (haveChess) repaired.push(charId);
  else added.push(`${idA} ${normal.name} tier=${tier} bonds=${spec.bonds.join(',')}`);
}

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(ASSETS, JSON.stringify(assets));
console.log(added.join('\n'));
console.log(`added ${added.length} pairs`);
if (repaired.length) console.log(`art restored: ${repaired.join(', ')}`);
