// tools/dump-showtags.mjs
//
// 上游 0.4 `server/match/showTags.js` 对拍：itemShowTags / garrisonShowTags（规程 act3 的 {showtag_value_N}）。
// 用法：node tools/dump-showtags.mjs
import { readFileSync, writeFileSync, mkdirSync, existsSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/showtags.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const DATA = resolve(UP, 'data', 'versions', 'act3autochess-v3_1');
if (!existsSync(DATA)) { console.log('showtags: no act3 data, skipped'); process.exit(0); }
const S = await import(`file:///${UP.replace(/\\/g, '/')}/server/match/showTags.js`);
const { GameData } = await import(`file:///${UP.replace(/\\/g, '/')}/server/match/gamedata.js`);

const read = (f) => JSON.parse(readFileSync(resolve(DATA, f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'), garrisons: read('garrisons.json'),
  backups: read('backups.json'),
}, 'mode_multi_hard');

const bits = (x) => { const b = new ArrayBuffer(8); new Float64Array(b)[0] = x; return '0x' + new BigUint64Array(b)[0].toString(16).padStart(16, '0'); };
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const ps = (counters = {}, round = {}) => ({ gd, counters, round });
const items = [];
const probes = [];
const put = (name, value) => { items.push({ name, want: canon(value) }); probes.push({ name }); };

put('item.grown', S.itemShowTags(ps({ 'passbook:7': 2 }), { id: 'chess_item_3_15_e_a', uid: 7 }));
put('item.zero', S.itemShowTags(ps(), { id: 'chess_item_3_15_e_a', uid: 8 }));
put('item.plain', S.itemShowTags(ps(), { id: 'chess_item_1_01_e_a', uid: 9 }));

put('tag.gain', S.garrisonShowTags(ps({}, { gainedChess: 4 }), { id: 'chess_char_3_06_a' }));
put('tag.upgrade1', S.garrisonShowTags(ps({ 'garrison:upgrade:chess_char_3_07:SERVER_ADD_BOND_UPGRADE_LAYER': 2 }), { id: 'chess_char_3_07_a' }));
put('tag.upgrade2', S.garrisonShowTags(ps({ 'garrison:upgrade:chess_char_3_13:SERVER_GAIN_FREE_REFRESH_UPGRADE_COUNT': 3 }), { id: 'chess_char_3_13_a' }));
put('tag.refresh', S.garrisonShowTags(ps({}, { refreshes: 2 }), { id: 'chess_char_4_25_a' }));
put('tag.spent', S.garrisonShowTags(ps({}, { spent: 9 }), { id: 'chess_char_5_18_a' }));
put('tag.none', S.garrisonShowTags(ps(), { id: 'chess_char_1_01_a' }));

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('showtags: ' + items.length + ' items -> ' + OUT);
