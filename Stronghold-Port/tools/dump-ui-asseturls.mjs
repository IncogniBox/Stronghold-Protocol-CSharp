// tools/dump-ui-asseturls.mjs
//
// public/js/ui/assetUrls.js 的纯逻辑对拍（资产清单 → URL）。
// 用法：node tools/dump-ui-asseturls.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uiasseturls.dump.json');
const A = await import('../reference/app/public/js/ui/assetUrls.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const M = {
  ui: {
    'skillIcon/empty': 'ui/empty.png', 'enemyTypeIcon/boss': 'ui/boss.png', 'titleIcon/t1': 'ui/t1.png',
    'garrisonTypeIcon/s_icon_bond': 'ui/bond.png', 'garrisonTypeIcon/g1': 'ui/g1.png',
    'buffIcon/icon_team_buff': 'ui/team.png', 'buffIcon/icon_player_buff': 'ui/player.png',
    'buffIcon/b1': 'ui/b1.png', 'buffIcon/icon_x': 'ui/ix.png', 'blank': '', num: 5,
  },
  chars: {
    char_a: { avatar: 'a.png', avatarE2: 'a2.png', portrait: 'a_p.png', portraitE2: 'a2_p.png' },
    char_b: { avatar: 'b.png' },
    char_c: { portrait: 'c_p.png' },
    char_d: { portrait: 'd_p.png', portraitE2: '' },
    char_e: { avatar: '' },
  },
  skills: { sk1: 'sk1.png', sk2: 'sk2.png', blank: '' },
  skillsById: { skill_x: 'sk2' },
  prof: { icon: { pioneer: 'p.png', sniper: 's.png' }, sub: { vanguard: 'v.png', blank: '' } },
  bonds: { bond1: 'bond1.png', bond2: '' },
  bands: { band1: 'band1.png' },
  items: { item1: 'i1.png', trap1: 't1.png', blank: '' },
  enemies: { e1: { icon: 'e1.png' }, e2: {}, e3: { icon: '' }, e4: { icon: 'e4.png' } },
  tokens: { tok1: { avatar: 'tok1.png' }, tok2: { owner: 'char_a' }, tok3: {}, tok4: { owner: 'char_zzz' } },
};

const LOCAL = {
  groups: {
    module: {
      'MAR-X': { path: 'm/mar-x.png' }, 'PRI-X': { path: 'm/PRI-X.png' }, 'ISW-α': { path: 'm/isw-a.png' },
      'bad': {}, 'blank': { path: '' },
    },
  },
};

const CHESS_AVATAR = [
  null, {}, { assets: { avatar: 'char_a' } }, { assets: { avatar: 'char_a' }, isGolden: true },
  { charId: 'char_a' }, { charId: 'char_b', isGolden: true }, { assets: { avatar: 'char_a_2' } },
  { charId: 'char_c' }, { assets: { avatar: 'char_d' } }, { charId: 'char_zzz' }, { assets: { avatar: '' }, charId: '' },
  { charId: 'char_e' },
];
const CHESS_PORTRAIT = [
  null, {}, { assets: { portrait: 'char_a' } }, { assets: { portrait: 'char_a' }, isGolden: true },
  { assets: { portrait: 'char_b_2' } }, { assets: { portrait: 'char_a_1' } }, { charId: 'char_a' },
  { charId: 'char_a', isGolden: true }, { charId: 'char_c' }, { assets: { portrait: 'char_zzz' } },
  { charId: 'char_d', isGolden: true }, { assets: { portrait: '' }, charId: 'char_b' },
];
const SKILL_CHESS = [
  null, {}, { assets: { skillIcon: 'sk1' } }, { skill: { iconId: 'sk2' } }, { skill: { skillId: 'skill_x' } },
  { skill: { iconId: 'zzz', skillId: 'skill_x' } }, { skill: { iconId: 'blank' } },
];
const SKILL_REC = [null, { iconId: 'sk1' }, { skillId: 'skill_x' }, { iconId: 'zzz' }, { iconId: 'blank', skillId: 'sk1' }];

const outs = {
  ui: [
    A.uiUrl(M, 'skillIcon/empty'), A.uiUrl(M, 'nope'), A.uiUrl(M, 'blank'), A.uiUrl(M, 'num'),
    A.uiUrl(null, 'skillIcon/empty'), A.uiUrl({}, 'skillIcon/empty'),
  ],
  chessAvatar: CHESS_AVATAR.map((c) => A.chessAvatarUrl(M, c)).concat([A.chessAvatarUrl(null, CHESS_AVATAR[2])]),
  chessPortrait: CHESS_PORTRAIT.map((c) => A.chessPortraitUrl(M, c)).concat([A.chessPortraitUrl(null, CHESS_PORTRAIT[2])]),
  skillIcon: SKILL_CHESS.map((c) => A.skillIconUrl(M, c)).concat([A.skillIconUrl(null, SKILL_CHESS[2])]),
  skillRecordIcon: SKILL_REC.map((s) => A.skillRecordIconUrl(M, s)).concat(SKILL_REC.map((s) => A.skillRecordIconUrl(M, s, { empty: false }))),
  prof: ['PIONEER', 'pioneer', 'SNIPER', 'SPECIAL', 'nope', '', null].map((p) => A.profIconUrl(M, p)),
  subProf: [
    { assets: { subProfIcon: 'sub_vanguard_icon' } }, { assets: { subProfIcon: 'sub_vanguard' } },
    { subProfessionId: 'vanguard' }, { assets: { subProfIcon: 'sub_blank_icon' } }, { subProfessionId: 'zzz' }, {}, null,
  ].map((c) => A.subProfIconUrl(M, c)),
  bond: ['bond1', 'bond2', 'zzz', null, ''].map((b) => A.bondIconUrl(M, b)),
  band: ['band1', 'zzz', null].map((b) => A.bandIconUrl(M, b)),
  item: ['item1', 'trap1', 'zzz', { iconId: 'item1' }, { trapId: 'trap1' }, { iconId: 'zzz', trapId: 'trap1' },
    { iconId: 'blank', trapId: 'trap1' }, {}, null].map((i) => A.itemIconUrl(M, i)),
  enemy: ['e1', 'e2', 'e3', 'e4_2', 'e1_2', 'e9_2', null, ''].map((e) => A.enemyIconUrl(M, e)),
  token: ['tok1', 'tok2', 'tok3', 'tok4', 'char_a', null].map((t) => A.tokenAvatarUrl(M, t)),
  faction: ['boss', 'nope', null].map((f) => A.factionIconUrl(M, f)),
  title: ['t1', 'nope', null].map((f) => A.titleIconUrl(M, f)),
  module: ['MAR-X', 'mar-x', 'PRI-X', 'pri-x', 'ISW-α', 'isw-α', 'bad', 'blank', 'NOPE', '  MAR-X  ', null]
    .map((t) => A.moduleTypeIconUrl(LOCAL, t)).concat([A.moduleTypeIconUrl(null, 'MAR-X')]),
  effect: [
    { iconKind: 'band', iconId: 'band1' }, { iconKind: 'band', iconId: 'icon_1' }, { iconKind: 'item', iconId: 'item1' },
    { iconKind: 'garrison' }, { iconKind: 'garrison', iconId: 'g1' }, { iconKind: 'team' },
    { iconKind: 'team', iconId: 'icon_x' }, { iconKind: 'team', iconId: 'zzz' }, { iconKind: 'choice' },
    { iconKind: 'choice', iconId: 'b1' }, {}, { iconKind: 'x', iconId: 'b1' }, null,
  ].map((e) => A.effectIconUrl(M, e)),
};

const checks = [{
  name: 'asseturls', out: canon(outs),
  spec: { m: M, local: LOCAL, chessAvatar: CHESS_AVATAR, chessPortrait: CHESS_PORTRAIT, skillChess: SKILL_CHESS, skillRec: SKILL_REC },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
