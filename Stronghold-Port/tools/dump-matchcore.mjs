// tools/dump-matchcore.mjs
//
// server/match/Match.js 的纯前置（parseVerify / benchSizesOf）+ effectsMeta.js 的 offerLabel 对拍。
// 用法：node tools/dump-matchcore.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchcore.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { offerLabel } = await import('../reference/app/server/match/effectsMeta.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

const FILES = [
  'config', 'tuning', 'chess', 'bonds', 'bands', 'garrisons', 'items', 'effects', 'choices',
  'enemies', 'factions', 'waves', 'stages', 'bosses', 'tokens', 'backups', 'support',
];
const data = {};
for (const f of FILES) data[f] = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f + '.json'), 'utf8'));
const gd = new GameData(data, 'mode_multi_hard');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (typeof v === 'function') return '"fn"';
  if (v instanceof Map) return canon([...v.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)));
  if (v instanceof Set) return canon([...v].sort());
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const got = {};
const put = (name, value) => { got[name] = canon(value); };

// 整备区容量：0.4 固定 GEO.HAND_SIZE / TEMP_SIZE（没有 benchOf / 按图容量），不再对拍。
const bandId = gd.bandIds()[0];
const bandRec = gd.band(bandId);
const itemId = (gd.shopItemsByTier[1] || [])[0];
const itemRec = gd.item(itemId);
const chessId = gd.visibleChess[0];
const sources = [
  null,
  {},
  { kind: 'band', bandId },
  { kind: 'band', band: { name: '覆盖策略' } },
  { kind: 'band', band: { name: '' , effectName: '效果名' } },
  { kind: 'item', piece: { id: itemId } },
  { kind: 'item', item: { name: '覆盖装备' } },
  { kind: 'garrison', piece: { id: chessId } },
  { kind: 'garrison' },
  { kind: 'choice', card: { name: '卡' } },
  'nope',
];
put('offerLabel', sources.map((s) => offerLabel(gd, s)));
put('offerLabel.meta', { bandId, bandName: bandRec && (bandRec.effectName || bandRec.name) || null, itemId, itemName: itemRec && itemRec.name || null, chessId, chessName: gd.chess(chessId) && gd.chess(chessId).name || null });

writeFileSync(OUT, JSON.stringify({
  items: Object.entries(got).map(([name, want]) => ({ name, want })),
  probes: { sources, bandId, itemId, chessId },
}, null, 1));console.log('matchcore: ' + Object.keys(got).length + ' items -> ' + OUT);
