// tools/dump-records.mjs
//
// shared/plugins/records.js 的对拍：operatorMetadataProblems / expandRecords（干员 chess+diy、一般记录、错误分支）。
// 用一份最小的合成 data（不碰官方数据），每条用例从它深拷贝。
// 用法：node tools/dump-records.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/records.dump.json');
const R = await import('../reference/app/shared/plugins/records.js');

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

const PLUGIN = 'rec-plugin';
const baseData = () => ({
  config: {
    economy: {
      chessStatus: {
        1: {
          normal: { phase: 2, level: 1, skillLevel: 4, equipLevel: 0 },
          golden: { phase: 2, level: 60, skillLevel: 7, equipLevel: 0 },
        },
      },
      chessPrice: { 1: { normal: 1, golden: 2 } },
      chessSell: { 1: { normal: 1, golden: 1 } },
      mergeCount: 3,
      fallbackBondId: 'bond_official',
    },
    modes: { official_mode: { modeId: 'official_mode', name: 'M' } },
  },
  chess: {
    official_chess: { chessId: 'official_chess', charId: 'char_official', isGolden: false,
      status: { phase: 2, level: 1, skillLevel: 4, equipLevel: 0 } },
    chess_other: { chessId: 'chess_other', charId: 'char_x_other', isGolden: true,
      status: { phase: 2, level: 60, skillLevel: 7, equipLevel: 0 } },
    slot_a: { chessId: 'slot_a', isGolden: false,
      status: { phase: 2, level: 1, skillLevel: 4, equipLevel: 0 } },
    official_golden: { chessId: 'official_golden', isGolden: true,
      status: { phase: 2, level: 60, skillLevel: 7, equipLevel: 0 } },
  },
  bonds: { bond_official: { bondId: 'bond_official', members: ['official_chess'], visibleMembers: ['official_chess'] } },
  items: { official_item: { itemId: 'official_item' } },
  bands: { official_band: { bandId: 'official_band' } },
  effects: { effect_official: { effectId: 'effect_official', name: 'E' }, effect_b: { effectId: 'effect_b' } },
  enemies: { enemy_official: { key: 'enemy_official' } },
  waves: {}, stages: {}, garrisons: {}, tokens: {},
  choices: {
    cards: {
      bounty: [{ effectId: 'effect_official', name: 'B' }],
      tactic: [{ effectId: 'effect_b', name: 'T' }],
    },
    schedule: { official_mode: { r: 1 } },
  },
  backups: {
    diy: { slots: { slot_a: { goldenId: 'official_golden' } }, ownedPool: [], operators: {} },
    units: { char_official: { charId: 'char_official', forms: {} } },
  },
});

const skillsOk = () => ([
  {
    skillId: 'skx_rec_plugin_a', default: true, name: 'S',
    descRaw: 'atk {atk} / {atk:0%} / {atk:0.00} / {ATK} / {-atk} / {miss} / {miss2} <@t>x</>',
    bb: { ATK: 12.5, miss2: 7 }, bbStr: { miss: 'M' },
  },
  { skillId: 'skx_rec_plugin_b', default: false, desc: 'plain' },
]);
const formOk = (over = {}) => ({
  stats: { atk: 120 }, rangeGrid: [[0, 0]],
  trait: { descRaw: 'trait {atk:0.0}', bb: { atk: 5 } },
  talents: [{ descRaw: 't {aspd:0.0%}', bb: { aspd: 33 }, name: 'T' }],
  ...over,
});
const opOk = (over = {}) => ({
  op: 1, charId: 'char_x_rec_plugin_hero', as: 'both', name: 'Hero', profession: 'WARRIOR',
  position: 'MELEE', subProfessionId: 'sword', rarity: 4,
  forms: { normal: formOk(), elite: formOk({ stats: { def: 9 }, placeOnRanged: true }) },
  skills: skillsOk(),
  chess: { tier: 1, bonds: ['bond_official'] },
  ...over,
});

// ---- operatorMetadataProblems -------------------------------------------------------------------------
const metaCases = [
  { name: 'not op', r: { op: 2 } },
  { name: 'op without chess', r: { op: 1 } },
  { name: 'hidden number', r: { op: 1, chess: { hidden: 1 } } },
  { name: 'hidden ok', r: { op: 1, chess: { hidden: true } } },
  { name: 'ids ok', r: { op: 1, chess: { ids: { normal: 'chess_x_rec_plugin_a', elite: 'chess_x_rec_plugin_b' } } } },
  { name: 'ids same', r: { op: 1, chess: { ids: { normal: 'chess_x_rec_plugin_a', elite: 'chess_x_rec_plugin_a' } } } },
  { name: 'ids foreign', r: { op: 1, chess: { ids: { normal: 'chess_x_other_a', elite: 'chess_x_rec_plugin_b' } } } },
  { name: 'ids three keys', r: { op: 1, chess: { ids: { normal: 'chess_x_rec_plugin_a', elite: 'chess_x_rec_plugin_b', x: 1 } } } },
  { name: 'ids and id', r: { op: 1, chess: { id: 'x', ids: { normal: 'chess_x_rec_plugin_a', elite: 'chess_x_rec_plugin_b' } } } },
  { name: 'ids null id', r: { op: 1, chess: { id: null, ids: { normal: 'chess_x_rec_plugin_a', elite: 'chess_x_rec_plugin_b' } } } },
  { name: 'art ref ok', r: { op: 1, art: { ref: 'art_a' } } },
  { name: 'art assets ok', r: { op: 1, art: { assets: { avatar: 'a', avatarGolden: 'a', portrait: 'a', portraitGolden: 'a', spine: 'a' } } } },
  { name: 'art bad ref', r: { op: 1, art: { ref: 'a/b' } } },
  { name: 'art extra field', r: { op: 1, art: { assets: { avatar: 'a', nope: 'x' } } } },
  { name: 'art empty', r: { op: 1, art: {} } },
  { name: 'origin bad shape', r: { op: 1, origin: {} } },
  { name: 'origin chess ok', r: { op: 1, origin: { chessId: 'official_chess' } }, data: true },
  { name: 'origin chess missing', r: { op: 1, origin: { chessId: 'nope' } }, data: true },
  { name: 'origin char ok', r: { op: 1, origin: { charId: 'char_official' } }, data: true },
  { name: 'origin char plugin', r: { op: 1, origin: { charId: 'char_x_hero' } }, data: true },
  { name: 'origin char missing', r: { op: 1, origin: { charId: 'char_nope' } }, data: true },
  { name: 'origin match', r: { op: 1, origin: { charId: 'char_official', chessId: 'official_chess' } }, data: true },
  { name: 'origin differ', r: { op: 1, origin: { charId: 'char_official', chessId: 'chess_other' } }, data: true },
  { name: 'origin no data', r: { op: 1, origin: { chessId: 'nope' } }, data: false },
];
const metadata = metaCases.map((c) => {
  const data = c.data ? baseData() : null;
  return { name: c.name, r: c.r, data: c.data ? data : null,
    out: canon(R.operatorMetadataProblems(c.r, PLUGIN, data)) };
});

// ---- expandRecords ------------------------------------------------------------------------------------
const dslOk = () => ({ ok: true, problems: [] });
const dslBad = () => ({ ok: false, problems: [{ code: 'PLUGIN_DSL_SHAPE', path: 'rules.0', zh: '坏了' }] });

const expandCases = [
  { name: 'op both', records: [opOk()] },
  { name: 'op chess hidden', records: [opOk({ chess: { tier: 1, bonds: ['bond_official'], hidden: true } })] },
  { name: 'op as chess', records: [opOk({ as: 'chess' })] },
  { name: 'op as diy', records: [opOk({ as: 'diy' })] },
  { name: 'op diy no diy', records: [opOk({ as: 'diy' })], mutate: (d) => { delete d.backups; } },
  { name: 'op diy existing unit', records: [opOk({ as: 'diy' })], mutate: (d) => { d.backups.units['char_x_rec_plugin_hero'] = { charId: 'char_x_rec_plugin_hero' }; } },
  { name: 'op existing chess', records: [opOk()], mutate: (d) => { d.chess['chess_x_rec_plugin_hero_a'] = { chessId: 'chess_x_rec_plugin_hero_a' }; } },
  { name: 'op foreign charId', records: [opOk({ charId: 'char_x_other_hero' })] },
  { name: 'op no default', records: [opOk({ skills: [{ skillId: 'skx_rec_plugin_a', default: false }] })] },
  { name: 'op two defaults', records: [opOk({ skills: [{ skillId: 'skx_rec_plugin_a', default: true }, { skillId: 'skx_rec_plugin_b', default: true }] })] },
  { name: 'op skill foreign', records: [opOk({ skills: [{ skillId: 'official_skill', default: true }] })] },
  { name: 'op kit ref official skills', records: [opOk({ kit: { ref: 'kit_official' }, skills: [{ skillId: 'official_skill', default: true }] })] },
  { name: 'op kit ref talentMods', records: [opOk({ kit: { ref: 'kit_official' }, talentMods: { atkFlat: 5 } })] },
  { name: 'op kit spec string', records: [opOk({ kit: { spec: 'x' } })] },
  { name: 'op kit spec empty', records: [opOk({ kit: { spec: {} } })] },
  { name: 'op kit dsl no validator', records: [opOk({ kit: { dsl: { rules: [] } } })] },
  { name: 'op kit dsl ok', records: [opOk({ kit: { dsl: { rules: [], pluginId: PLUGIN } } })], dsl: 'ok' },
  { name: 'op kit dsl bad', records: [opOk({ kit: { dsl: { rules: [] } } })], dsl: 'bad' },
  { name: 'op kit dsl foreign plugin', records: [opOk({ kit: { dsl: { rules: [], pluginId: 'other-plugin' } } })], dsl: 'ok' },
  { name: 'op tier 7', records: [opOk({ chess: { tier: 7, bonds: ['bond_official'] } })] },
  { name: 'op tier 2 unknown econ', records: [opOk({ chess: { tier: 2, bonds: ['bond_official'] } })] },
  { name: 'op unknown bond', records: [opOk({ chess: { tier: 1, bonds: ['bond_nope'] } })] },
  { name: 'op custom ids', records: [opOk({ chess: { tier: 1, bonds: ['bond_official'], ids: { normal: 'chess_x_rec_plugin_n', elite: 'chess_x_rec_plugin_e' } } })] },
  { name: 'op ids same', records: [opOk({ chess: { tier: 1, bonds: ['bond_official'], ids: { normal: 'chess_x_rec_plugin_n', elite: 'chess_x_rec_plugin_n' } } })] },
  { name: 'op ranked defaults', records: [opOk({ position: 'RANGED', profession: 'CASTER' })] },
  { name: 'op medic', records: [opOk({ profession: 'MEDIC' })] },
  { name: 'op ranged fortress', records: [opOk({ position: 'RANGED', subProfessionId: 'fortress', dmgType: 'arts', attackKind: 'ranged' })] },
  { name: 'op explicit attack fields', records: [opOk({ dmgType: 'arts', attackKind: 'melee', projectile: 'bolt', canHitFly: false, targetPriority: 'lowDef' })] },
  { name: 'op art assets', records: [opOk({ art: { ref: 'art_ref', assets: { avatar: 'a', voice: 'v' } } })] },
  { name: 'op origin', records: [opOk({ origin: { charId: 'char_official', chessId: 'official_chess' } })] },
  { name: 'op powers', records: [opOk({ as: 'diy', powers: ['p1', 'p2'] })] },
  {
    name: 'op multiple records',
    records: [
      opOk({ charId: 'char_x_rec_plugin_a1', skills: skillsOk().map((s, i) => ({ ...s, skillId: 'skx_rec_plugin_a' + i })) }),
      opOk({ charId: 'char_x_rec_plugin_a2', skills: skillsOk().map((s, i) => ({ ...s, skillId: 'skx_rec_plugin_b' + i })) }),
    ],
  },
  { name: 'generic choice bounty', records: [{ file: 'choices', id: 'effect_x_rec_plugin_c1', kind: 'bounty', base: 'effect_official', effect: { name: 'C' }, set: { weight: 2 } }] },
  { name: 'generic choice tactic', records: [{ file: 'choices', id: 'effect_x_rec_plugin_c2', kind: 'tactic', base: 'effect_b', set: { name: 'T2' } }] },
  { name: 'generic choice missing base', records: [{ file: 'choices', id: 'effect_x_rec_plugin_c3', kind: 'bounty', base: 'effect_nope' }] },
  { name: 'generic choice exists', records: [{ file: 'choices', id: 'effect_official', kind: 'bounty', base: 'effect_official' }] },
  { name: 'generic choice foreign id', records: [{ file: 'choices', id: 'effect_other_c', kind: 'bounty', base: 'effect_official' }] },
  { name: 'generic mode', records: [{ file: 'modes', id: 'mode_x_rec_plugin_m1', base: 'official_mode', set: { name: 'New' } }] },
  { name: 'generic mode plugin base', records: [{ file: 'modes', id: 'mode_x_rec_plugin_m2', base: 'mode_x_rec_plugin_m1' }] },
  { name: 'generic mode no base', records: [{ file: 'modes', id: 'mode_x_rec_plugin_m3' }] },
  { name: 'generic item', records: [{ file: 'items', id: 'item_x_rec_plugin_i1', base: 'official_item', value: { name: 'I' } }] },
  { name: 'generic item effectRef base', records: [{ file: 'items', id: 'item_x_rec_plugin_i2', base: 'effect_official' }] },
  { name: 'generic band', records: [{ file: 'bands', id: 'band_x_rec_plugin_b1', base: 'official_band' }] },
  { name: 'generic enemy', records: [{ file: 'enemies', id: 'enemy_x_rec_plugin_e1', base: 'enemy_official', special: 'enemy_official', set: { stats: { maxHp: 50 } } }] },
  { name: 'generic enemy unknown special', records: [{ file: 'enemies', id: 'enemy_x_rec_plugin_e2', special: 'nope' }] },
  {
    name: 'generic wave',
    records: [{ file: 'waves', id: 'wave_x_rec_plugin_w1', value: { spawns: [
      { count: 3 }, { count: 4, action: 'x' }, { count: 5, unharmful: true }, { count: 2 },
    ] } }],
  },
  { name: 'generic stage', records: [{ file: 'stages', id: 'stage_x_rec_plugin_s1', value: { rows: ['#'] } }] },
  { name: 'generic garrison', records: [{ file: 'garrisons', id: 'garrison_x_rec_plugin_g1', value: { name: 'G' } }] },
  { name: 'generic token', records: [{ file: 'tokens', id: 'token_x_rec_plugin_t1', value: { tokenId: 't' } }] },
  { name: 'generic effects table', records: [{ file: 'effects', id: 'effect_x_rec_plugin_e9', value: {} }] },
  { name: 'generic existing id', records: [{ file: 'stages', id: 'stage_x_rec_plugin_s1', value: {} }], mutate: (d) => { d.stages['stage_x_rec_plugin_s1'] = {}; } },
  { name: 'generic foreign id', records: [{ file: 'stages', id: 'stage_other_s1', value: {} }] },
  { name: 'generic value not object', records: [{ file: 'stages', id: 'stage_x_rec_plugin_s2', value: 5 }] },
  { name: 'records not array', records: { a: 1 } },
  { name: 'records null', records: null },
  { name: 'plugin id bad', records: [], pluginId: 'Bad_ID' },
  { name: 'record not object', records: [5] },
  { name: 'record array', records: [['x']] },
  { name: 'record null', records: [null] },
  { name: 'json number bound', records: [{ file: 'stages', id: 'stage_x_rec_plugin_s3', value: { weight: 1e10 } }] },
  {
    name: 'json prototype key',
    records: [JSON.parse('{"file":"stages","id":"stage_x_rec_plugin_s4","value":{"__proto__":1}}')],
  },
  {
    name: 'mixed success and failure',
    records: [
      opOk(),
      { file: 'stages', id: 'stage_other_bad', value: {} },
      { file: 'stages', id: 'stage_x_rec_plugin_s5', value: {} },
    ],
  },
];

const expand = expandCases.map((c) => {
  const data = baseData();
  if (c.mutate) c.mutate(data);
  const opts = { pluginId: c.pluginId !== undefined ? c.pluginId : PLUGIN };
  if (c.dsl === 'ok') opts.validateDsl = dslOk;
  if (c.dsl === 'bad') opts.validateDsl = dslBad;
  const out = R.expandRecords(data, c.records, opts);
  return {
    name: c.name, records: c.records, pluginId: opts.pluginId,
    mutate: null, dsl: c.dsl ?? null,
    out: canon({ data: out.data, problems: out.problems }),
  };
});
// 变异无法序列化：把变异指令改写成数据补丁
const muts = expandCases.map((c) => c.name === 'op diy no diy' ? { drop: ['backups'] }
  : c.name === 'op diy existing unit' ? { set: [['backups', 'units', 'char_x_rec_plugin_hero'], { charId: 'char_x_rec_plugin_hero' }] }
  : c.name === 'op existing chess' ? { set: [['chess', 'chess_x_rec_plugin_hero_a'], { chessId: 'chess_x_rec_plugin_hero_a' }] }
  : c.name === 'generic existing id' ? { set: [['stages', 'stage_x_rec_plugin_s1'], {}] }
  : null);
muts.forEach((m, i) => { if (m) expand[i].mutate = m; });

const spec = { pluginId: PLUGIN, base: baseData(), metadata, expand };
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'records', spec }] }, null, 1));
console.log('wrote', OUT, 'metadata', metadata.length, 'expand', expand.length);
