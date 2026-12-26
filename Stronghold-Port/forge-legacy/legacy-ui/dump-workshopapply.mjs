// tools/dump-workshopapply.mjs
//
// shared/workshop.js 的 `applyWorkshop`（整趟叠加：内容文件、口径补丁、阶段联动、语音、图标、外观、扁平表、
// 时装、形态、相位、助战、自选池、重构名册、试玩冲突、只读点名、摘除与 lostRecords）。
// 用法：node tools/dump-workshopapply.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'workshopapply.dump.json');
const W = await import('../reference/app/shared/workshop.js');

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
const jsonSafe = (v) => (v === undefined ? undefined : JSON.parse(JSON.stringify(v)));

const makeBase = () => ({
  chess: {
    c_official: {
      chessId: 'c_official', name: 'Official', profession: 'WARRIOR', rarity: 6, bonds: ['bondA'], tier: 1,
      status: { phase: 2, level: 60, skillLevel: 7, equipLevel: 0 },
    },
    slot1: { chessId: 'slot1', name: 'Slot', status: { phase: 2, level: 60, skillLevel: 7, equipLevel: 0 } },
    slot1_golden: { chessId: 'slot1_golden', name: 'Slot+', status: { phase: 2, level: 60, skillLevel: 7, equipLevel: 1 } },
  },
  items: { item_o: { id: 'item_o', iconId: 'icon_o' } },
  enemies: {},
  stages: { stage_o: { stageId: 'stage_o', modes: ['mode_multi'] } },
  waves: {},
  tokens: {},
  bosses: {},
  factions: {},
  garrisons: {},
  bands: {},
  bonds: {
    bondA: { bondId: 'bondA', members: ['c_official'], visibleMembers: ['c_official'] },
  },
  effects: {},
  choices: {},
  config: { modes: { mode_multi: { stages: ['stage_o'] } } },
  assets: {
    chars: {
      spine_official: {
        avatar: '/a/av.png',
        spine: {
          front: { skel: '/a/f.skel', atlas: '/a/f.atlas', textures: ['/a/t1.png'], anims: { idle: 1 }, events: ['OnAttack'], pma: true },
        },
      },
    },
    enemies: {
      enemy_o: { icon: '/e/i.png', spine: { skel: '/e/s.skel', atlas: '/e/s.atlas' } },
      alias_o: { spineAliasOf: 'enemy_o' },
      nomodel: {},
    },
    tokens: {},
    skills: { sk_o: '/s/sk.png' },
    prof: { sub: { fastshot: '/p/f.png' } },
    bonds: { bondA: '/b/a.png' },
    bands: { band_x: '/d/x.png' },
    items: { icon_o: '/i/o.png' },
    audio: {
      voice: { c_official: { intro: 'https://cdn/o.mp3' } },
      voiceLangs: { jp: { c_official: { intro: '/jp/o.mp3' } } },
      sfx: { units: { spine_official: { attack: '/sfx/a.mp3', skills: { 0: '/sfx/s0.mp3' }, mix: { p: 1 } } } },
    },
    skins: { c_official: [{ pack: 'official', id: 'base', name: 'Base' }] },
    modForms: { spine_official: { formA: { pack: 'official', form: { roles: ['a'] } } } },
    silentPhases: ['z', 'a'],
  },
  support: { pool: { 1: ['c_sup_o'], 3: [] }, workshop: true },
  backups: {
    units: {
      c_sup: {
        charId: 'c_sup', name: 'Support', rarity: 6, profession: 'SNIPER', subProfessionId: 'fastshot',
        forms: { '2/60/7/0': { level: 1 }, '2/60/7/1': { level: 1 } },
      },
      c_sup5: {
        charId: 'c_sup5', name: 'Five', rarity: 5, profession: 'SNIPER', subProfessionId: 'fastshot',
        forms: { '2/60/7/0': {}, '2/60/7/1': {} },
      },
      c_nof: {
        charId: 'c_nof', name: 'NoForm', rarity: 6, profession: 'SNIPER', subProfessionId: 'fastshot',
        forms: { '2/60/7/0': {} },
      },
    },
    diy: {
      ownedPool: ['c_official', 'c_sup_o'],
      slots: { slot1: { tier: 6, goldenId: 'slot1_golden' } },
      operators: { c_official: { name: 'Official', rarity: 6 } },
    },
  },
});

const makeAssetsLess = () => {
  const b = makeBase();
  delete b.assets;
  return b;
};

const makeSupportLess = () => {
  const b = makeBase();
  delete b.support;
  return b;
};

const makeDiyLess = () => {
  const b = makeBase();
  delete b.backups.diy;
  return b;
};

const cases = [];

// 1. 空输入
cases.push({ base: {}, packs: [] });
cases.push({ base: null, packs: null });

// 2. 内容文件：新增 / 官方 id 未声明覆盖 / 已声明字段级覆盖 / 未知字段 / units 嵌套落盘
cases.push({
  base: makeBase(),
  packs: [
    {
      id: 'a',
      name: '',
      files: {
        chess: {
          c_new: { chessId: 'c_new', name: 'New', tier: 2, bonds: ['bondA'], charId: 'c_new' },
          c_official: { tier: 3 },
        },
        items: { item_new: { id: 'item_new' }, item_o: { iconId: 'icon_x' } },
        units: { u_new: { charId: 'u_new', name: 'U', rarity: 6, profession: 'SNIPER', subProfessionId: 'fastshot', forms: { '2/60/7/0': {} } } },
      },
    },
    {
      id: 'b',
      overrides: ['chess:c_official', 'units:u_new'],
      files: {
        chess: { c_official: { tier: 4 } },
        units: { u_new: { name: 'U2' } },
      },
    },
    {
      id: 'c',
      overrides: ['chess:c_official'],
      files: { chess: { c_official: { nope: 1 } } },
    },
  ],
});

// 3. 包与包撞 id（新 id 与覆盖官方 id 各一份被丢掉的记录）+ 冲突索引
cases.push({
  base: makeBase(),
  packs: [
    {
      id: 'm',
      overrides: ['chess:c_official'],
      files: {
        chess: {
          c_dup: { chessId: 'c_dup', name: 'Win', tier: 2 },
          c_official: { tier: 5 },
        },
      },
    },
    {
      id: 'n',
      overrides: ['chess:c_official'],
      files: {
        chess: {
          c_dup: { chessId: 'c_dup', name: 'Lose', tier: 6 },
          c_official: { tier: 2 },
        },
      },
    },
  ],
});

// 4. 新增地图联动（普通模式追加 + 重构模式按声明重算）
cases.push({
  base: makeBase(),
  packs: [
    {
      id: 's',
      files: {
        stages: {
          s_new: { stageId: 's_new', modes: ['mode_multi'] },
          s_new2: { stageId: 's_new2', modes: ['mode_none'] },
          s_plain: { stageId: 's_plain', modes: [] },
        },
      },
    },
  ],
});

// 6. 语音：默认配音追加、单行字符串归一化、非默认配音 + 计数
cases.push({
  base: makeBase(),
  packs: [
    {
      id: 'vo',
      voices: { c_official: { intro: ['p1.mp3'], outro: ['p2.mp3'] }, c_new: { intro: ['p3.mp3'] } },
      voiceLangs: { jp: { c_official: { intro: ['jp1.mp3'] } }, en: { c_new: { intro: ['en1.mp3'] } } },
    },
    {
      id: 'vp',
      voices: { c_official: { intro: ['p4.mp3'] } },
    },
  ],
});

// 7. 语音但没有清单
cases.push({
  base: makeAssetsLess(),
  packs: [{ id: 'vo', voices: { c_official: { intro: ['p1.mp3'] } } }],
});

// 8. 盟约 / 装备图标：新增、替换官方、两个包撞车、缺清单
cases.push({
  base: makeBase(),
  packs: [
    { id: 'i1', bondIcons: { bondA: 'icons/a.png', bondB: 'icons/b #.png' }, itemIcons: { icon_o: 'items/o.png', icon_n: 'items/n.png' } },
    { id: 'i2', bondIcons: { bondB: 'dup/b.png' }, itemIcons: { icon_n: 'dup/n.png' } },
  ],
});
cases.push({
  base: makeAssetsLess(),
  packs: [{ id: 'i1', bondIcons: { bondA: 'a.png' }, itemIcons: { icon_o: 'o.png' } }],
});

// 9. 外观三张表：字段级合并（spine 一侧、maps 逐 index）、新增、撞车
cases.push({
  base: makeBase(),
  packs: [
    {
      id: 'ar1',
      art: {
        chars: {
          spine_official: { avatar: 'a/new.png', spine: { front: { skel: 'a/f2.skel' } } },
          spine_new: { avatar: 'a/n.png', spine: { back: { skel: 'a/b.skel', atlas: 'a/b.atlas', textures: ['a/b.png'] } } },
        },
        enemies: { enemy_o: { icon: 'e/new.png', spine: { skel: 'e/s2.skel' } }, enemy_n: { icon: 'e/n.png', spineAliasOf: 'enemy_o' } },
        tokens: { token_n: { avatar: 't/a.png', owner: 'o', spineVariant: 'v', spine: { skel: 't/s.skel', atlas: 't/s.atlas' } } },
        sfxUnits: {
          spine_official: { skill: 'sfx/new.mp3', skills: { 1: 'sfx/s1.mp3' }, attackMix: { p: 0.5 } },
        },
        unknownTable: { x: { a: 'b' } },
      },
    },
    {
      id: 'ar2',
      art: { chars: { spine_new: { avatar: 'dup.png' } }, enemies: { enemy_n: { icon: 'dup.png' } } },
    },
  ],
});

// 10. 外观但没有清单
cases.push({
  base: makeAssetsLess(),
  packs: [{ id: 'ar1', art: { chars: { c1: { avatar: 'a.png' } } } }],
});

// 11. 扁平表：skills / profSub / bonds / bands（含已有落点、缺落点、撞车）
cases.push({
  base: makeBase(),
  packs: [
    {
      id: 'fa1',
      art: {
        skills: { sk_o: 'k/o2.png', sk_n: 'k/n.png' },
        profSub: { fastshot: 'p/f2.png', slowshot: 'p/s.png' },
        bonds: { bondA: 'b/a2.png', bondB: 'b/b.png' },
        bands: { band_x: 'd/x2.png' },
      },
    },
    {
      id: 'fa2',
      art: { skills: { sk_n: 'dup/n.png' }, bonds: { bondB: 'dup/b.png' } },
    },
  ],
});
// 缺 `bands` 落点 → 点名报告且不并
cases.push({
  base: (() => { const b = makeBase(); delete b.assets.bands; return b; })(),
  packs: [{ id: 'fa1', art: { bands: { band_x: 'd/x2.png' }, skills: { sk_n: 'k/n.png' } } }],
});

// 12. 时装：art/voices/sfx 转换、与官方并列、撞车
cases.push({
  base: makeBase(),
  packs: [
    {
      id: 'sk1',
      skins: [
        {
          id: 'summer', charId: 'c_official', name: 'Summer', series: 'S', desc: 'D',
          art: { avatar: 's/a.png', spine: { front: { skel: 's/f.skel' } } },
          voices: { intro: ['s/v1.mp3', 's/v2.mp3'] },
          sfx: { attack: 's/at.mp3', skills: { 0: 's/sk0.mp3' } },
        },
        { id: 'winter', charId: 'c_official', name: 'Winter' },
      ],
    },
    { id: 'sk2', skins: [{ id: 'summer', charId: 'c_official', name: 'Dup' }, { id: 'a', charId: 'c_other', name: 'Other' }] },
  ],
});

// 13. 形态与静态相位：撞名、并列、已有 modForms / silentPhases
cases.push({
  base: makeBase(),
  packs: [
    {
      id: 'fo1',
      forms: {
        chars: { spine_official: { formB: { roles: ['b'] } }, spine_new: { formA: { roles: ['a'] } } },
        enemies: { enemy_o: { formX: { roles: ['x'] } } },
      },
      fx: { silentPhases: ['b', 'z'] },
    },
    {
      id: 'fo2',
      forms: { chars: { spine_official: { formB: { roles: ['dup'] } } } },
      fx: { silentPhases: ['a', 'b'] },
    },
  ],
});

// 14. 形态缺清单
cases.push({
  base: makeAssetsLess(),
  packs: [{ id: 'fo1', forms: { chars: { spine_official: { formB: { roles: ['b'] } } } }, fx: { silentPhases: ['b'] } }],
});

// 15. 助战池：档位入池、外来干员拒绝、缺清单、workshop:false
cases.push({
  base: makeBase(),
  packs: [
    {
      id: 'sp1',
      files: { chess: { c_sup_piece: { chessId: 'c_sup_piece', tier: 3 } } },
      support: ['c_sup_piece'],
    },
    {
      id: 'sp2',
      files: { chess: { c_sp2: { chessId: 'c_sp2', tier: 5 } } },
      support: ['c_sp2', 'c_foreign'],
    },
  ],
});
cases.push({
  base: makeSupportLess(),
  packs: [{ id: 'sp1', files: { chess: { c_sup_piece: { chessId: 'c_sup_piece', tier: 3 } } }, support: ['c_sup_piece'] }],
});
cases.push({
  base: (() => { const b = makeBase(); b.support.workshop = false; return b; })(),
  packs: [{ id: 'sp1', files: { chess: { c_sup_piece: { chessId: 'c_sup_piece', tier: 3 } } }, support: ['c_sup_piece'] }],
});

// 16. 自选池：入池与 operators 表、五条拒绝、两个包撞 id、缺 diy
cases.push({
  base: makeBase(),
  packs: [
    {
      id: 'op1',
      files: {
        units: {
          c_op_ok: { charId: 'c_op_ok', name: 'Ok', rarity: 6, profession: 'SNIPER', subProfessionId: 'fastshot', forms: { '2/60/7/0': {}, '2/60/7/1': {} } },
          c_op_five: { charId: 'c_op_five', name: 'Five', rarity: 5, profession: 'SNIPER', subProfessionId: 'fastshot', forms: { '2/60/7/0': {}, '2/60/7/1': {} } },
          c_op_nof: { charId: 'c_op_nof', name: 'NoForm', rarity: 6, profession: 'SNIPER', subProfessionId: 'fastshot', forms: { '2/60/7/0': {} } },
          c_op_bond: { charId: 'c_op_bond', name: 'Bond', rarity: 6, profession: 'SNIPER', subProfessionId: 'fastshot', forms: { '2/60/7/0': {}, '2/60/7/1': {} } },
        },
      },
      operators: {
        c_op_ok: { powers: ['p1'], bonds: ['bondA'] },
        c_op_five: {},
        c_op_nof: {},
        c_op_bond: { bonds: ['nope'] },
        c_nounit: {},
      },
    },
    {
      id: 'op2',
      files: {
        units: { c_op_ok: { charId: 'c_op_ok', name: 'Dup', rarity: 6, profession: 'SNIPER', subProfessionId: 'fastshot', forms: { '2/60/7/0': {}, '2/60/7/1': {} } } },
      },
      operators: { c_op_ok: {} },
    },
  ],
});
cases.push({
  base: makeDiyLess(),
  packs: [{
    id: 'op1',
    files: { units: { c_op_ok: { charId: 'c_op_ok', name: 'Ok', rarity: 6, profession: 'SNIPER', subProfessionId: 'fastshot', forms: { '2/60/7/0': {}, '2/60/7/1': {} } } } },
    operators: { c_op_ok: {} },
  }],
});

// 17.（重构盟约名册：0.4 已随侦察模式整块删除）

// 18. 试玩名单撞车
cases.push({
  base: makeBase(),
  packs: [
    { id: 'pt1', playtest: { directToHand: ['c_a', 'c_b'] } },
    { id: 'pt2', playtest: { directToHand: ['c_b', 'c_c'] } },
  ],
});

// 19. 只读点名：特质授予盟约、干员与怪物模型
cases.push({
  base: makeBase(),
  packs: [
    {
      id: 'lk1',
      files: {
        chess: {
          c_trait: { chessId: 'c_trait', name: 'T', trait: { grantsBonds: ['bondA', 'nope'] } },
          c_bad: { chessId: 'c_bad', name: 'B', trait: { grantsBonds: 'nope' } },
          c_empty: { chessId: 'c_empty', name: 'E', trait: { grantsBonds: [] } },
          c_look_ok: { chessId: 'c_look_ok', name: 'L', assets: { spine: 'spine_official' } },
          c_look_missing: { chessId: 'c_look_missing', name: 'M', assets: { spine: 'spine_nope' } },
          c_look_none: { chessId: 'c_look_none', name: 'N' },
        },
        enemies: {
          e_ok: { key: 'e_ok', spine: 'enemy_o' },
          e_alias: { key: 'e_alias', spine: 'alias_o' },
          e_nomodel: { key: 'e_nomodel', spine: 'nomodel' },
          e_unknown: { key: 'e_unknown', spine: 'nope' },
        },
      },
    },
  ],
});

// 20. 自选池重叠摘除：stripDiyOverlaps 声明，报告里的 operators 照实删
cases.push({
  base: makeBase(),
  packs: [
    {
      id: 'st1',
      stripDiyOverlaps: true,
      files: {
        chess: { c_sup_o_piece: { chessId: 'c_sup_o_piece', charId: 'c_sup_o', name: 'P' } },
        units: { c_sup_o: { charId: 'c_sup_o', name: 'SupO', rarity: 6, profession: 'SNIPER', subProfessionId: 'fastshot', forms: { '2/60/7/0': {}, '2/60/7/1': {} } } },
      },
      operators: { c_sup_o: { bonds: ['bondA'] } },
    },
    {
      id: 'st2',
      files: { chess: { c_official_piece: { chessId: 'c_official_piece', charId: 'c_official', name: 'Q' } } },
    },
  ],
});

const spec = {
  cases: cases.map((c) => {
    const base = jsonSafe(c.base);
    const packs = jsonSafe(c.packs);
    const out = jsonSafe(W.applyWorkshop(base, packs));
    // 0.4：口径数据通道（files.variants）与特质授予（trait.grantsBonds）都已退场
    if (out && out.report) { delete out.report.variantPatches; delete out.report.traitGrants; }
    return { base, packs, out };
  }),
};
const expected = spec.cases.map((c) => jsonSafe(c.out));
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'workshopapply', spec, expected }] }, null, 1));
console.log('wrote', OUT, 'cases', spec.cases.length, 'outlen', JSON.stringify(expected).length);
