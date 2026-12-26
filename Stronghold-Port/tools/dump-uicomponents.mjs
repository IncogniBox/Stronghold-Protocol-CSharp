// tools/dump-uicomponents.mjs
//
// ui/components.js 的 `tierChipUrl` 与 ui/gameComponents.js 的 `GAME_FILES` / `diyToken` / `makeLookups` 对拍。
// 两个模块顶层依赖 Preact / vendor / data，所以用 `--experimental-loader ./tools/detailpanel-stub-loader.mjs`：
// 替身只提供导入名，函数本体仍取自原文件；数据面通过 stubData.tables 注入。
// 用法：node --experimental-loader ./tools/detailpanel-stub-loader.mjs tools/dump-uicomponents.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { tierChipUrl } from '../reference/app/public/js/ui/components.js';
import { GAME_FILES, diyToken, makeLookups } from '../reference/app/public/js/ui/gameComponents.js';
import { stubData } from './stub-ui-detailpanel.mjs';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'uicomponents.dump.json');

const ASSETS = {
  ui: {
    'shopCard/img_chess_level_1': '/ui/tier1.png',
    'shopCard/img_chess_level_3': '/ui/tier3.png',
  },
};

const TABLES = {
  assets: ASSETS,
  config: { modes: { mode_multi_hard: { id: 'mode_multi_hard' } } },
  chess: { c1: { chessId: 'c1' }, bad: 0 },
  tokens: { t1: { tokenId: 't1' } },
  factions: { f1: { id: 'f1' } },
  choices: { k1: true },
  backups: { tokens: { bt1: { tokenId: 'bt1' } } },
};

stubData.tables = TABLES;
stubData.localAsset = (group, name) => `/local/${group}/${name}.png`;

const TIERS = [
  { which: 'num', v: 1 }, { which: 'num', v: 2 }, { which: 'num', v: 3 }, { which: 'num', v: 6 },
  { which: 'num', v: 7 }, { which: 'num', v: 0 }, { which: 'num', v: -1 }, { which: 'num', v: 3.5 },
  { which: 'str', v: '3' }, { which: 'str', v: 'x' }, { which: 'null' }, { which: 'bool', v: true },
];
const inputOf = (t) => (t.which === 'num' ? t.v : t.which === 'str' ? t.v : t.which === 'bool' ? t.v : null);
const tierCases = TIERS.map((t) => ({ tag: t, got: tierChipUrl(inputOf(t)) }));

const DIYS = [
  { name: 'present', id: 'bt1' },
  { name: 'missing', id: 'nope' },
  { name: 'number', id: 5 },
  { name: 'null', id: null },
];

const L = makeLookups(false);

const lookups = {
  ready: L.ready,
  m: L.m,
  config: L.config,
  chess: L.chess('c1'),
  chessFalsy: L.chess('bad'),
  chessMissing: L.chess('nope'),
  bond: L.bond('b1'),
  item: L.item('i1'),
  band: L.band('band1'),
  enemy: L.enemy('e1'),
  boss: L.boss('boss1'),
  stage: L.stage('s1'),
  tokenDirect: L.token('t1'),
  tokenBackup: L.token('bt1'),
  tokenMissing: L.token('nope'),
  effect: L.effect('fx1'),
  garrison: L.garrison('g1'),
  factions: L.factions,
  choices: L.choices,
  backups: L.backups,
  list: L.list('chess'),
};

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') {
    const buf = new ArrayBuffer(8), f = new Float64Array(buf), u = new BigUint64Array(buf);
    f[0] = v;
    return '0x' + u[0].toString(16).padStart(16, '0');
  }
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

// 找一份不会被 canon 丢掉的备份表（canon 会跳过 "raw" 键）
const out = {
  tiers: tierCases,
  gameFiles: GAME_FILES,
  diys: DIYS.map((c) => ({ name: c.name, got: diyToken(c.id) })),
  lookups,
};

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [{ name: 'uicomponents', spec: { assets: ASSETS, tables: TABLES, tiers: TIERS, diys: DIYS }, out: canon(out) }],
}, null, 1));
console.log('wrote', OUT);
