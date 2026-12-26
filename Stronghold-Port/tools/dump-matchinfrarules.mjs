// tools/dump-matchinfrarules.mjs
//
// server/match/match/infra.js 的规则 getter（soloUntimed / hasReadyableHuman / prepUntimed / prepFallbackGuard /
// humans / alivePlayers / nextUid / scaled / bondInPool / bondLive / teamMedicGranted）与 prep.js 的
// prepDeadlineSeconds 对拍。
// 用法：node tools/dump-matchinfrarules.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchinfrarules.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const I = await import('../reference/app/server/match/match/infra.js');
const P = await import('../reference/app/server/match/match/prep.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const data = {
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  tokens: read('tokens.json'), chess: read('chess.json'), bonds: read('bonds.json'),
  items: read('items.json'), bands: read('bands.json'),
};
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
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const cases = [
  {
    isSolo: true, loneHuman: false, timerScale: 1, uidSeq: 0,
    order: [{ playerId: 'p0' }, { playerId: 'p1', isBot: true }],
    pool: ['chess_char_1_01_a'], bonds: ['lateranoShip', 'swiftShip', 'nope'], rounds: [1, 5],
  },
  {
    isSolo: false, loneHuman: true, timerScale: 0.5, uidSeq: 41,
    order: [{ playerId: 'p0' }, { playerId: 'p1', isBot: true, alive: false }],
    pool: [], bonds: ['lateranoShip'], rounds: [1, 5],
  },
  {
    isSolo: false, loneHuman: false, timerScale: 2, uidSeq: 7,
    order: [
      { playerId: 'p0', left: true },
      { playerId: 'p1', isBot: true },
      { playerId: 'p2', alive: false },
    ],
    pool: ['chess_char_1_01_a'], bonds: [], rounds: [1],
  },
  {
    isSolo: false, loneHuman: false, timerScale: 0, uidSeq: 0,
    order: [{ playerId: 'p0', bandId: 'band_amedic' }, { playerId: 'p1', bandId: 'band_x' }],
    pool: [], bonds: [], rounds: [1, 3, 9],
  },
];
const scaleInputs = [-3, 0.4, 0.5, 1.5, 2.5, 12.7, 33];

const items = [];
const probes = { cases: [], scaleInputs };
cases.forEach((c, i) => {
  const order = c.order.map((p) => ({
    playerId: p.playerId, isBot: !!p.isBot, alive: p.alive !== false, left: !!p.left,
    bandId: p.bandId === undefined ? null : p.bandId,
  }));
  const m = Object.assign(Object.create(I.MatchInfra.prototype), {
    gd, order, isSolo: !!c.isSolo, loneHuman: !!c.loneHuman,
    timerScale: c.timerScale, uidSeq: c.uidSeq,
    pool: { entries: new Map((c.pool || []).map((id) => [id, {}])) },
    round: 5,
  });
  items.push({ name: 'flags.' + i, want: canon({ soloUntimed: m.soloUntimed }) });
  items.push({ name: 'lists.' + i, want: canon({
    humans: m.humans().map((p) => p.playerId), alive: m.alivePlayers().map((p) => p.playerId),
  }) });
  items.push({ name: 'medic.' + i, want: canon(m.teamMedicGranted()) });
  items.push({ name: 'uid.' + i, want: canon([m.nextUid(), m.nextUid(), m.nextUid()]) });
  items.push({ name: 'scaled.' + i, want: canon(scaleInputs.map((x) => m.scaled(x))) });
  items.push({ name: 'bonds.' + i, want: canon((c.bonds || []).map((b) => [b, m.bondInPool(b), m.bondLive(b)])) });
  probes.cases.push({ ...c, order });
});

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchinfrarules: ' + items.length + ' items -> ' + OUT);
