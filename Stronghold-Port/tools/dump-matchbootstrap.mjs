// tools/dump-matchbootstrap.mjs
//
// server/match/Match.js 构造器的**装配**对拍（第 634 批；第 635 批起改为构造真实的 Match）：
// 选项归一化 / 派生标量 / 六条随机流 / 抽图与禁用抽签 / 布局与整备区容量 / 共享池。
// 用法：node tools/dump-matchbootstrap.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbootstrap.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { Match } = await import('../reference/app/server/match/Match.js');
const { VirtualScheduler } = await import('../reference/app/server/match/scheduler.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const DATA = {
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'), garrisons: read('garrisons.json'),
  choices: read('choices.json'),
};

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
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const items = [];
const put = (name, value) => items.push({ name, want: canon(value) });

const noop = () => {};
const seatsOf = (n, botsFrom = 0) => Array.from({ length: n }, (_, i) => ({
  seat: i, playerId: `p${i}`, name: `P${i}`, isBot: i >= botsFrom, connected: true,
}));

const run = (name, opts) => {
  const m = new Match({
    seats: seatsOf(4, 0), mode: 'coop', difficulty: 'NORMAL',
    send: noop, broadcast: noop, onEnd: noop,
    data: DATA, seed: 12345, now: () => 1000,
    scheduler: new VirtualScheduler({ start: 1000 }),
    ...opts,
  });
  const bansOf = (xs) => (xs || []).slice().sort();
  put(name, {
    room: m.roomCode, mode: m.mode, difficulty: m.difficulty, modeId: m.modeId,
    dev: m.dev, devStage: m.devStage, seed: m.seed, cs: m.cs ?? null, vs: m.vs ?? null,
    requireCs: m.requireCs, variants: m.variants, behaviour: m.behaviour, morphPairing: m.morphPairing,
    seatCap: m.seatCap ?? null, eliteForm: m.eliteForm, isSolo: m.isSolo, aiPicksLast: m.aiPicksLast,
    bossHitLimit: m.bossHitLimit === undefined ? null : m.bossHitLimit,
    timerScale: m.timerScale, gameSpeed: m.gameSpeed, botRehearsal: m.botRehearsal,
    battlePrefix: m.battlePrefix, loneHuman: m.loneHuman, participants: m.participants, variant: m.variant,
    stageId: m.stageId, factions: m.factions, bossId: m.bossId ?? null, hiddenBossId: m.hiddenBossId ?? null,
    bench: m.benchSize, order: m.order.map((p) => ({ playerId: p.playerId, seat: p.seat, isBot: !!p.isBot })),
    disabled: bansOf(m.disabledBonds), staticOff: bansOf(m.staticInactiveBonds), banned: bansOf(m.bannedChess),
    removed: bansOf(m.removedBonds), support: (m.supportSupply || []).slice(),
    pool: ['chess_char_1_01_a', 'chess_char_1_02_a', 'chess_char_6_01_a', 'chess_char_3_01_a'].map((id) => m.pool.left(id)),
    rngs: ['setup', 'shop', 'waves', 'draft', 'bots', 'meta'].map((k) => {
      const r = m[`rng${k[0].toUpperCase()}${k.slice(1)}`];
      return [k, r ? r() : null];
    }),
  });
};

run('coop', {});
run('solo', { seats: seatsOf(2, 1), mode: 'solo', difficulty: 'HARD', seed: 777 });
run('variant', {
  seats: seatsOf(5, 2), seatCap: 20, seed: 4242, timerScale: 2, combatSpeed: 3, botRehearsal: 5,
  dev: true, aiPicksLast: true, matchNo: 3,
  mods: {
    digest: 'x'.repeat(64),
    packs: [
      { id: 'pk_b', variants: [{ axis: 'form', default: 'elite' }], behaviour: [] },
      { id: 'pk_a', variants: [], behaviour: [{ switch: 'morphPairing', option: 'plus' }] },
    ],
  },
});

writeFileSync(OUT, JSON.stringify({ items }, null, 1));
console.log('matchbootstrap: ' + items.length + ' items -> ' + OUT);
