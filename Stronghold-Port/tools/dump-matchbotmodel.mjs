// tools/dump-matchbotmodel.mjs
//
// server/match/bot.js 的暴露模型对拍（第 604 批）：
// rangeTiles / rangeRec / airflowAtkMul / effDps（含 dpsOf / dpsVs）。
// 用法：node tools/dump-matchbotmodel.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotmodel.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const B = await import('../reference/app/server/match/bot.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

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
const probes = [];
const put = (name, value) => items.push({ name, want: canon(value) });

// ---- rangeTiles：rangeGrid 按朝向旋转 ---------------------------------------------------------------
{
  const rec = { chessId: 'x', rangeGrid: [[0, 0], [0, 1], [1, 0], [-1, 1]] };
  const out = {};
  for (const dir of ['RIGHT', 'UP', 'DOWN', 'LEFT']) out[dir] = B.rangeTiles(rec, 3, 4, dir);
  out.def = B.rangeTiles({}, 3, 4, 'RIGHT');
  out.defUp = B.rangeTiles({}, 3, 4, 'UP');
  put('rangeTiles', out);
  probes.push({ name: 'rangeTiles' });
}

// ---- airflowAtkMul：顺流 / 逆流 / 垂直 / 不在气流上 ------------------------------------------------
{
  const bb1 = {
    'blower_s_character[equal].atk': 0.3,
    'blower_s_character[opposite].atk': -0.5,
    'blower_s_character[vertical].atk': 0.1,
  };
  const bb2 = { 'blower_s_character[equal].atk': '0.25' };
  const model = {
    airflow: new Map([
      ['3,4', { dir: 'RIGHT', bb: bb1 }],
      ['5,5', { dir: 'DOWN', bb: bb2 }],
      ['6,6', { dir: 'UP', bb: {} }],
    ]),
  };
  put('airflow', {
    right: B.airflowAtkMul(model, '3,4', 'RIGHT'),
    left: B.airflowAtkMul(model, '3,4', 'LEFT'),
    up: B.airflowAtkMul(model, '3,4', 'UP'),
    down: B.airflowAtkMul(model, '3,4', 'DOWN'),
    missing: B.airflowAtkMul(model, '9,9', 'RIGHT'),
    sparse: B.airflowAtkMul(model, '5,5', 'DOWN'),
    empty: B.airflowAtkMul(model, '6,6', 'UP'),
    noModel: B.airflowAtkMul(null, '3,4', 'RIGHT'),
  });
  probes.push({ name: 'airflow' });
}

// ---- effDps：按敌人 DEF / RES 的血量加权（含缓存） -------------------------------------------------
{
  const rec = {
    chessId: 'c1', stats: { atk: 1000, bat: 1, aspd: 100 }, dmgType: 'phys', attackKind: 'attack',
  };
  const model = {
    armor: [{ def: 100, res: 0, w: 0.5 }, { def: 0, res: 50, w: 0.5 }],
    dps: new Map(),
  };
  const first = B.effDps(model, rec);
  const second = B.effDps(model, rec);
  put('effDps', { first, second, cache: model.dps });
  probes.push({ name: 'effDps' });
}

// ---- dps 变体：无模型 / 治疗 / 不攻击 / 群攻 ------------------------------------------------------
{
  const model = { armor: [{ def: 200, res: 30, w: 1 }], dps: new Map() };
  const base = { chessId: 'c1', stats: { atk: 1000, bat: 1, aspd: 100 }, dmgType: 'phys', attackKind: 'attack' };
  const arts = { ...base, chessId: 'c2', dmgType: 'arts' };
  const healer = { ...base, chessId: 'c3', attackKind: 'heal' };
  const idle = { ...base, chessId: 'c4', attackKind: 'none' };
  const crowd = { ...base, chessId: 'c5', subProfessionId: 'phalanx' };
  const slow = { ...base, chessId: 'c6', stats: { atk: 500, bat: 2, aspd: 50 } };
  put('dps', {
    noModel: B.effDps(null, base),
    phys: B.effDps(model, base),
    arts: B.effDps(model, arts),
    healer: B.effDps(model, healer),
    idle: B.effDps(model, idle),
    crowd: B.effDps(model, crowd),
    slow: B.effDps(model, slow),
  });
  probes.push({ name: 'dps' });
}

// ---- rangeRec：loadout / 补位都把范围换成真正生效的那张（缓存） ------------------------------------
{
  const chessId = gd.visibleChess.find((id) => gd.chess(id));
  const rec = gd.chess(chessId);
  const ps = {
    loadoutFor: () => null,
    fieldRecord: (r) => r,
  };
  const out1 = B.rangeRec(ps, rec);
  const out2 = B.rangeRec(ps, rec);
  const noChess = B.rangeRec(ps, { id: 'token' });
  put('rangeRec', {
    grid: out1.rangeGrid,
    cacheSize: ps._botRangeRecs ? ps._botRangeRecs.size : 0,
    noChessSame: noChess === null ? null : noChess,
  });
  probes.push({ name: 'rangeRec', chessId });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbotmodel: ' + items.length + ' items -> ' + OUT);
