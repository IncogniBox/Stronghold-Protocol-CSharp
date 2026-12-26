// tools/dump-matchbotfa.mjs
//
// 上游 0.4 `server/match/bot.js` 的最终攻势伤害装备（§37.67）与开局策略刷新加成（§37.35）对拍：
//   faItemMods / faSumMods / faAttackRate / faModDps / bandRefreshGain / faHunts / faRehearsalTicks。
// 私有函数用源文件副本追加导出（同一目录，相对导入不变）。数据仍用 reference/app/data。
// 用法：node tools/dump-matchbotfa.mjs
import { readFileSync, writeFileSync, mkdirSync, unlinkSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotfa.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const U = (p) => pathToFileURL(resolve(UP, p)).href;

const BOT = resolve(UP, 'server/match/bot.js');
const PROBE = resolve(UP, 'server/match/__probe_botfa.mjs');
writeFileSync(PROBE, readFileSync(BOT, 'utf8')
  + '\nexport { faSumMods, faAttackRate, faModDps, faHunts };\n');
const B = await import(pathToFileURL(PROBE).href);
process.on('exit', () => { try { unlinkSync(PROBE); } catch { /* ignore */ } });

const { GameData } = await import(U('server/match/gamedata.js'));
const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'),
}, 'mode_multi_hard');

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
  if (v instanceof Map) return canon(Object.fromEntries(v));
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const items = [];
const put = (name, value) => items.push({ name, want: canon(value) });

const itemsData = read('items.json');
const ids = Object.keys(itemsData).sort();
const modIds = ids.filter((id) => B.faItemMods(itemsData[id]));
const firstMods = modIds.slice(0, 8);

// ---- faItemMods：全部装备（含 null） --------------------------------------------------------
for (const id of ids) put('mods.' + id, B.faItemMods(itemsData[id]));

// ---- faSumMods：两件装备相加 ----------------------------------------------------------------
for (let i = 0; i < firstMods.length; i++) {
  const a = B.faItemMods(itemsData[firstMods[i]]);
  const b = B.faItemMods(itemsData[firstMods[(i + 1) % firstMods.length]]);
  put('sum.' + firstMods[i], B.faSumMods([a, b, null]));
}

// ---- faAttackRate / faModDps ----------------------------------------------------------------
const armor = [{ w: 0.6, def: 300, res: 30 }, { w: 0.4, def: 100, res: 60 }];
const model = { armor };
const st = { bat: 1, aspd: 100 };
for (const id of firstMods) {
  const mod = B.faItemMods(itemsData[id]);
  put('rate.' + id, B.faAttackRate(st, mod.aspd, mod.stack, mod.cap, 7200));
  for (const chessId of ['chess_char_1_02_a', 'chess_char_2_03_a', 'chess_char_3_11_a', 'chess_char_4_03_a']) {
    put('dps.' + chessId + '.' + id, B.faModDps(gd.chess(chessId), model, mod, 7200));
  }
}
put('rate.stack', B.faAttackRate({ bat: 1.2, aspd: 80 }, 20, 7, 5, 60));
put('rate.none', B.faAttackRate({ bat: 1, aspd: 100 }, 0, 0, 0, 7200));

// ---- bandRefreshGain ------------------------------------------------------------------------
const bandPs = (band, refreshes, counters, level = 4) => ({ bandId: band, shop: { level }, counters, round: { refreshes } });
const bandCase = (name, band, bond, refreshes, counters, sure = false, level = 4) => {
  const m = { gd, round: 7 };
  put(name, B.bandRefreshGain(m, bandPs(band, refreshes, counters, level), bond, { sure }));
};
bandCase('band.duyaoy0', 'band_duyaoy', 'yanShip', 0, {});
bandCase('band.duyaoy1', 'band_duyaoy', 'yanShip', 1, {});
bandCase('band.duyaoy2', 'band_duyaoy', 'yanShip', 2, {});
bandCase('band.pepeOn', 'band_pepe', 'sargonShip', 0, { 'band:pepe:special': 1 });
bandCase('band.pepeOff', 'band_pepe', 'sargonShip', 0, {});
bandCase('band.chiaveOn', 'band_chiave', 'siracusaShip', 0, { 'band:chiave:r': 7, 'band:chiave': 0 });
bandCase('band.chiaveSome', 'band_chiave', 'siracusaShip', 0, { 'band:chiave:r': 7, 'band:chiave': 1 });
bandCase('band.chiaveMax', 'band_chiave', 'siracusaShip', 0, { 'band:chiave:r': 7, 'band:chiave': 2 });
bandCase('band.chiaveOther', 'band_chiave', 'siracusaShip', 0, { 'band:chiave:r': 6, 'band:chiave': 2 });
bandCase('band.chiaveSure', 'band_chiave', 'siracusaShip', 0, { 'band:chiave:r': 7, 'band:chiave': 0 }, true);
bandCase('band.wrongBond', 'band_duyaoy', 'siracusaShip', 0, {});

// ---- faHunts / faRehearsalTicks -------------------------------------------------------------
const hunt = (name, round, isBot, autoplay) => put(name, B.faHunts({ gd, round }, { isBot, autoplay }));
hunt('hunts.boss', gd.bossRound, true, false);
hunt('hunts.notBoss', gd.bossRound - 1, true, false);
hunt('hunts.human', gd.bossRound, false, false);
hunt('hunts.autoplay', gd.bossRound, true, true);
put('ticks.boss', B.faRehearsalTicks({ gd, round: gd.bossRound }));
put('ticks.round10', B.faRehearsalTicks({ gd, round: 10 }));
put('ticks.noGd', B.faRehearsalTicks({ round: 10 }));

unlinkSync(PROBE);
writeFileSync(OUT, JSON.stringify({ items, probes: [] }, null, 1));
console.log('matchbotfa: ' + items.length + ' items -> ' + OUT);
