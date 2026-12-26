// tools/dump-scenario.mjs
//
// shared/studio/scenario.js 的对拍：常量 / 克隆 / 空玩家 / 设备筛选 / 形状校验 / 受限 JSON 解析。
// 用法：node tools/dump-scenario.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'scenario.dump.json');
const S = await import('../reference/app/shared/studio/scenario.js');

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
const jsonSafe = (v) => (v === undefined ? v : JSON.parse(JSON.stringify(v)));
const run = (fn) => {
  try { return { ok: true, value: fn() }; }
  catch (e) { return { ok: false, path: e.path ?? null, reason: e.reason ?? null, message: e.message ?? String(e) }; }
};

const constants = {
  SCENARIO_VERSION: S.SCENARIO_VERSION,
  SCENARIO_BYTES: S.SCENARIO_BYTES,
  LAST_SCENARIO: S.LAST_SCENARIO,
  SPEEDS: S.SPEEDS,
};

const CLONE_CASES = [
  null, 1, 'x', [], {},
  { a: 1, b: [1, 2, { c: 'd' }], e: { f: null } },
];
const clones = CLONE_CASES.map((v) => ({ v, out: run(() => S.cloneScenario(v)) }));

const EMPTY_PLAYER = S.emptyPlayer();
const NEW_SCENARIO = S.newScenario();

const DEVICE_CASES = [
  { name: 'null-stage', stage: null, scenario: { kind: 'normal', players: [{}] }, side: 1 },
  { name: 'no-devices', stage: {}, scenario: { kind: 'normal', players: [{}, {}] }, side: 1 },
  { name: 'normal', stage: { devices: [
    { alias: 'a', pos: [7, 11] }, { alias: 'b', pos: [7, 10] }, { alias: '', pos: [8, 11] },
    { pos: [8, 11] }, { alias: 'c', pos: [6, 11] }, { alias: 'd', pos: [13, 11] }, { alias: 'e', pos: [12, 2] },
  ] }, scenario: { kind: 'normal', players: [{}, {}] }, side: 1 },
  { name: 'normal-side2', stage: { devices: [
    { alias: 'a', pos: [7, 11] }, { alias: 'b', pos: [7, 10] }, { alias: 'c', pos: [8, 3] },
  ] }, scenario: { kind: 'normal', players: [{}, {}] }, side: 2 },
  { name: 'boss-solo', stage: { devices: [
    { alias: 'a', pos: [5, 11] }, { alias: 'b', pos: [5, 3] }, { alias: 'c', pos: [6, 11] },
  ] }, scenario: { kind: 'boss', players: [{}] }, side: 2 },
  { name: 'hidden-two', stage: { devices: [
    { alias: 'a', pos: [5, 11] }, { alias: 'b', pos: [5, 10] }, { alias: 'c', pos: [4, 10] },
  ] }, scenario: { kind: 'hidden', players: [{}, {}] }, side: 2 },
  { name: 'boss-side1-two', stage: { devices: [
    { alias: 'a', pos: [5, 11] }, { alias: 'b', pos: [5, 10] },
  ] }, scenario: { kind: 'boss', players: [{}, {}] }, side: 1 },
];
const devices = DEVICE_CASES.map((c) => ({
  name: c.name, stage: jsonSafe(c.stage), scenario: jsonSafe(c.scenario), side: c.side,
  out: run(() => S.scenarioDevices(jsonSafe(c.stage), jsonSafe(c.scenario), c.side)),
}));

const HELPER_CASES = [
  ['object', null], ['object', 'x'], ['object', []], ['object', {}], ['object', { constructor: 1 }],
  ['keys', [{ a: 1 }, ['a']]], ['keys', [{ a: 1, b: 2 }, ['a']]], ['keys', [null, []]],
  ['number', [1, 0, 2]], ['number', [3, 0, 2]], ['number', [1.5, 0, 2]], ['number', ['1', 0, 2]],
  ['array', [[1, 2], 2]], ['array', [[1, 2, 3], 2]], ['array', ['x', 2]],
  ['oneOf', ['a', ['a', 'b']]], ['oneOf', ['c', ['a']]],
  ['identifier', 'abc_-9'], ['identifier', ''], ['identifier', 'a b'], ['identifier', 'a'.repeat(101)],
  ['bool', true], ['bool', 0],
];
const helpers = HELPER_CASES.map(([fn, args]) => {
  const a = jsonSafe(args);
  const out = run(() => {
    if (fn === 'object') return S.object(a, 'p');
    if (fn === 'keys') return S.keys(a[0], a[1], 'p');
    if (fn === 'number') return S.number(a[0], a[1], a[2], 'p');
    if (fn === 'array') return S.array(a[0], a[1], 'p');
    if (fn === 'oneOf') return S.oneOf(a[0], a[1], 'p');
    if (fn === 'identifier') return S.identifier(a, 'p');
    return S.bool(a, 'p');
  });
  return { fn, args: a, out };
});

const base = () => S.newScenario();
const V = [];
const add = (name, mut, opts = {}) => {
  const s = base();
  mut(s);
  V.push({ name, s: jsonSafe(s), ...opts });
};
add('ok', () => {});
add('not-object', () => {});
V[V.length - 1].s = 'x';
add('extra-key', (s) => { s.extra = 1; });
add('bad-version', (s) => { s.v = 2; });
add('name-long', (s) => { s.name = 'x'.repeat(121); });
add('name-not-string', (s) => { s.name = 5; });
add('bad-stageId', (s) => { s.stageId = 'bad id'; });
add('bad-modeId', (s) => { s.modeId = ''; });
add('bad-kind', (s) => { s.kind = 'x'; });
add('bad-enemyMode', (s) => { s.enemyMode = 'x'; });
add('round', (s) => { s.round = 16; });
add('seed', (s) => { s.seed = 0x100000000; });
add('seconds', (s) => { s.seconds = 1201; });
add('waveId', (s) => { s.waveId = 'bad id'; });
add('waveId-null', (s) => { s.waveId = null; });
add('bossId', (s) => { s.bossId = 5; });
add('players-too-many', (s) => { s.players = [S.emptyPlayer(), S.emptyPlayer()]; });
add('players-unite-two', (s) => { s.kind = 'unite'; s.players = [S.emptyPlayer(), S.emptyPlayer()]; });
add('players-empty', (s) => { s.players = []; });
add('player-extra', (s) => { s.players[0].extra = 1; });
add('handUnits', (s) => { s.players[0].handUnits = 16; });
add('facts', (s) => { s.players[0].facts = { shopLevel: 6, funds: 9999, handChess: 0, extraBands: ['a', 'b'], roundStats: { refreshes: 1, buys: 2, sells: 3, spent: 4, gainedChess: 5, arts: 6 } }; });
add('facts-shopLevel', (s) => { s.players[0].facts = { shopLevel: 7 }; });
add('facts-funds', (s) => { s.players[0].facts = { funds: -1 }; });
add('facts-handChess', (s) => { s.players[0].handUnits = 2; s.players[0].facts = { handChess: 3 }; });
add('facts-extraBands', (s) => { s.players[0].facts = { extraBands: new Array(5).fill('a') }; });
add('facts-roundStats', (s) => { s.players[0].facts = { roundStats: { refreshes: -1 } }; });
add('facts-extra', (s) => { s.players[0].facts = { x: 1 }; });
add('bandId', (s) => { s.players[0].bandId = 'bad id'; });
add('bonds', (s) => { s.players[0].bonds = { b1: { tier: 1, layers: 2 } }; });
add('bonds-too-many', (s) => { s.players[0].bonds = Object.fromEntries(new Array(33).fill(0).map((_, i) => ['b' + i, { tier: 0, layers: 0 }])); });
add('bonds-bad-id', (s) => { s.players[0].bonds = { 'bad id': { tier: 0, layers: 0 } }; });
add('bonds-bad-tier', (s) => { s.players[0].bonds = { b: { tier: 11, layers: 0 } }; });
add('bonds-extra', (s) => { s.players[0].bonds = { b: { tier: 0, layers: 0, x: 1 } }; });
add('overrides', (s) => { s.players[0].deviceOverrides = { a: true, b: false }; });
add('overrides-not-bool', (s) => { s.players[0].deviceOverrides = { a: 1 }; });
add('overrides-long', (s) => { s.players[0].deviceOverrides = { ['a'.repeat(151)]: true }; });
add('choices', (s) => { s.players[0].choices = ['c1', 'c2']; });
add('choices-too-many', (s) => { s.players[0].choices = new Array(33).fill('c'); });
add('choices-bad', (s) => { s.players[0].choices = ['bad id']; });
add('unit-chess', (s) => { s.players[0].units = [{ uid: 1, kind: 'chess', chessId: 'c1', row: 9, col: 2, dir: 'UP', items: ['i1'], skillIndex: 0, moduleId: 'm', potential: 1, cultivate: 0, standIn: true, diy: { charId: 'c', skillIndex: 1, uniEquipId: 'e' }, carryState: { hpPct: 0.5, sp: 10, down: false } }]; });
add('unit-token', (s) => { s.players[0].units = [{ uid: 2, kind: 'token', tokenId: 't1', ownerUid: 1, row: 10, col: 3, dir: 'LEFT' }]; });
add('unit-extra', (s) => { s.players[0].units = [{ uid: 1, kind: 'chess', chessId: 'c', row: 9, col: 2, dir: 'UP', items: [], x: 1 }]; });
add('unit-uid', (s) => { s.players[0].units = [{ uid: 0, kind: 'chess', chessId: 'c', row: 9, col: 2, dir: 'UP', items: [] }]; });
add('unit-dup', (s) => { s.players[0].units = [
  { uid: 1, kind: 'chess', chessId: 'c', row: 9, col: 2, dir: 'UP', items: [] },
  { uid: 1, kind: 'chess', chessId: 'd', row: 9, col: 2, dir: 'UP', items: [] }]; });
add('unit-kind', (s) => { s.players[0].units = [{ uid: 1, kind: 'x', chessId: 'c', row: 9, col: 2, dir: 'UP', items: [] }]; });
add('unit-row', (s) => { s.players[0].units = [{ uid: 1, kind: 'chess', chessId: 'c', row: 13, col: 2, dir: 'UP', items: [] }]; });
add('unit-dir', (s) => { s.players[0].units = [{ uid: 1, kind: 'chess', chessId: 'c', row: 9, col: 2, dir: 'X', items: [] }]; });
add('unit-token-missing', (s) => { s.players[0].units = [{ uid: 1, kind: 'token', row: 9, col: 2, dir: 'UP' }]; });
add('unit-token-chess', (s) => { s.players[0].units = [{ uid: 1, kind: 'token', tokenId: 't', ownerUid: 1, row: 9, col: 2, dir: 'UP', chessId: 'c' }]; });
add('unit-chess-token', (s) => { s.players[0].units = [{ uid: 1, kind: 'chess', chessId: 'c', tokenId: 't', row: 9, col: 2, dir: 'UP', items: [] }]; });
add('unit-items', (s) => { s.players[0].units = [{ uid: 1, kind: 'chess', chessId: 'c', row: 9, col: 2, dir: 'UP', items: ['a', 'b', 'c'] }]; });
add('unit-skillIndex', (s) => { s.players[0].units = [{ uid: 1, kind: 'chess', chessId: 'c', row: 9, col: 2, dir: 'UP', items: [], skillIndex: 10 }]; });
add('unit-standIn', (s) => { s.players[0].units = [{ uid: 1, kind: 'chess', chessId: 'c', row: 9, col: 2, dir: 'UP', items: [], standIn: false }]; });
add('unit-diy', (s) => { s.players[0].units = [{ uid: 1, kind: 'chess', chessId: 'c', row: 9, col: 2, dir: 'UP', items: [], diy: { charId: 'c', extra: 1 } }]; });
add('unit-diy-skill', (s) => { s.players[0].units = [{ uid: 1, kind: 'chess', chessId: 'c', row: 9, col: 2, dir: 'UP', items: [], diy: { charId: 'c', skillIndex: 10 } }]; });
add('unit-carry', (s) => { s.players[0].units = [{ uid: 1, kind: 'chess', chessId: 'c', row: 9, col: 2, dir: 'UP', items: [], carryState: { hpPct: 2 } }]; });
add('unit-carry-extra', (s) => { s.players[0].units = [{ uid: 1, kind: 'chess', chessId: 'c', row: 9, col: 2, dir: 'UP', items: [], carryState: { x: 1 } }]; });
add('enemies', (s) => { s.enemies = [{ enemyKey: 'e', count: 2, routeIndex: 0, time: 0, interval: 0 }]; });
add('enemies-extra', (s) => { s.enemies = [{ enemyKey: 'e', count: 1, routeIndex: 0, time: 0, interval: 0, x: 1 }]; });
add('enemies-count', (s) => { s.enemies = [{ enemyKey: 'e', count: 101, routeIndex: 0, time: 0, interval: 0 }]; });
add('enemies-total', (s) => { s.enemies = new Array(6).fill(0).map(() => ({ enemyKey: 'e', count: 100, routeIndex: 0, time: 0, interval: 0 })); });
add('bounties', (s) => { s.bounties = ['b1']; });
add('bounties-bad', (s) => { s.bounties = ['bad id']; });
add('flags', (s) => { s.flags = { dpInit: 1, dpPerSec: 2, dpMax: 3, layerGainsEnabled: true, startOpCooldown: 120 }; });
add('flags-bad', (s) => { s.flags = { dpInit: 100 }; });
add('flags-bool', (s) => { s.flags = { layerGainsEnabled: 1 }; });
add('flags-extra', (s) => { s.flags = { x: 1 }; });
add('enemyMode-custom', (s) => { s.enemyMode = 'custom'; s.enemies = []; });
add('boss-kind', (s) => { s.kind = 'boss'; s.players = [S.emptyPlayer(), S.emptyPlayer()]; });

const shapes = V.map((c) => ({ name: c.name, s: c.s, out: run(() => S.validateShape(jsonSafe(c.s))) }));

const PARSE_CASES = [
  '', 'null', '{}', '{"v":1}', '[]', 'x',
  JSON.stringify(S.newScenario()),
  JSON.stringify(S.newScenario()).slice(0, 50),
  '{"v":1,"name":"' + 'x'.repeat(600) + '"}',
];
const parse = PARSE_CASES.map((text) => ({ text, out: run(() => S.parseScenario(text)) }));

const spec = { constants, EMPTY_PLAYER, NEW_SCENARIO, clones, devices, helpers, shapes, parse };
const outs = {
  constants: canon(constants), EMPTY_PLAYER: canon(EMPTY_PLAYER), NEW_SCENARIO: canon(NEW_SCENARIO),
  clones: canon(clones), devices: canon(devices), helpers: canon(helpers), shapes: canon(shapes), parse: canon(parse),
};
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'scenario', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'shapes', shapes.length, 'outlen', canon(spec).length);
