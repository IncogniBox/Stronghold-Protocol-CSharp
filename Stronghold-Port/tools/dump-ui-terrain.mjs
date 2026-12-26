// tools/dump-ui-terrain.mjs
//
// public/js/ui/gameLogic/terrain.js 的纯逻辑对拍。
// 用法：node tools/dump-ui-terrain.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uiterrain.dump.json');
const T = await import('../reference/app/public/js/ui/gameLogic/terrain.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()]);
  if (v instanceof Set) return canon([...v]);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const STAGE = {
  rows: ['#iS.m#g#', 'dEto.x#x'],
  tiles: {
    '#': { tileKey: 'tile_wall' },
    '.': { tileKey: 'tile_floor' },
    S: { tileKey: 'tile_start' },
    E: { tileKey: 'tile_end' },
    i: { tileKey: 'tile_infection', special: 'infection', buildable: 'ALL', height: 'HIGH', groundPassable: false },
    m: { tileKey: 'tile_mire', special: 'mire', buildable: 'MELEE', groundPassable: true },
    g: { tileKey: 'tile_smog', special: 'smog', buildable: 'NONE' },
    d: { tileKey: 'tile_deep', special: 'deepsea', buildable: 'RANGED' },
    t: { tileKey: 'tile_telin' },
    o: { tileKey: 'tile_telout' },
    x: { tileKey: 'tile_mystery' },
  },
  special: {
    infection: { bb: { damage: 25, atk: 0.15, attack_speed: 30, duration: 5 } },
    mire: { aspdPerStack: -0.05, moveMulPerStack: -0.03, maxStacks: 10, heavyWeight: 3, intervalSec: 1 },
    deepsea: { bb: { 'sea_drown[enemy].damage': 20, 'sea_drown[enemy].attack_speed': -0.2, 'sea_drown[enemy].move_speed': 0.8 } },
    blower: { bb: { 'blower_s_character[equal].atk': 0.2, 'blower_s_character[opposite].atk': -0.2, 'blower_s_enemy[equal].move_speed': 0.3, 'blower_s_enemy[opposite].move_speed': -0.3 } },
  },
  devices: [
    { key: 'crate1', role: 'crate', pos: [0, 2], stats: { maxHp: 1500 } },
    { key: 'turret1', role: 'turret', pos: [0, 3], stats: { maxHp: 800, atk: 120, def: 10, bat: 0.8, aspd: 80 }, skill: { bb: { attack_speed_per_stack: 2, max_attack_speed: 20, damage_scale_per_stack: 0.002, max_damage_scale: 1.5 }, desc: '持续6.5秒' } },
    { key: 'turret2', role: 'turret', pos: [0, 5], hidden: true },
    { key: 'plat1', role: 'platform', pos: [1, 4] },
    { key: 'blow1', role: 'blower', pos: [1, 2], dir: 'LEFT', rangeTiles: [[1, 2], [1, 1], [1, 0], [1, -1]] },
    { key: 'blow2', role: 'blower', pos: [1, 3], dir: 'up' },
    { key: 'camp1', role: 'camp', pos: [0, 0] },
  ],
};
const TERRAIN_CASES = [
  [0, 1], [0, 2], [0, 3], [0, 4], [0, 6], [1, 0], [1, 1], [1, 2], [1, 3], [1, 5], [1, 6],
  [0, 0], [9, 1], [0.5, 1], [0, 1.5], [0, -1],
];
const DEVICE_CASES = [[0, 2], [0, 3], [0, 5], [1, 4], [1, 2], [1, 3], [0, 0], [2, 2], [0.5, 2]];
const UNITS = [
  { kind: 'device', id: 7, defId: 'turret1', x: 3, y: 0 },
  { kind: 'device', id: 8, defId: 'crate1', x: 2, y: 0 },
  { kind: 'device', id: 9, defId: 'turret1', x: 5, y: 0 },
  { kind: 'enemy', id: 10, x: 2, y: 1 },
];
const SNAP = new Map([[7, [7, 3, 0, 10, 100, 0]], [8, [8, 2, 0, 0, 100, 0]], [9, [9, 5, 0, 5, 100, 0]]]);
const EVENTS = [
  ['spawn', { kind: 'device', id: 11, defId: 'crate1', x: 2, y: 0 }],
  ['spawn', { kind: 'op', id: 12 }],
  ['hit', { kind: 'device', id: 13 }],
  5,
];

const mapEntries = (m) => [...m.entries()];
const outs = {
  terrain: TERRAIN_CASES.map(([r, c]) => T.terrainInfo(STAGE, r, c)),
  terrainNull: [T.terrainInfo(null, 0, 0), T.terrainInfo({ rows: 'x' }, 0, 0)],
  device: DEVICE_CASES.map(([r, c]) => T.deviceInfo(STAGE, r, c)),
  deviceRoles: [
    T.deviceInfo(STAGE, 1, 4, { roles: ['platform'] }),
    T.deviceInfo(STAGE, 1, 2, { roles: ['crate'] }),
    T.deviceInfo(STAGE, 1, 2, { roles: [] }),
  ],
  tipAt: [
    T.deviceTipAt(STAGE, 0, 3, { units: UNITS, snap: null }),
    T.deviceTipAt(STAGE, 0, 3, { units: UNITS, snap: SNAP }),
    T.deviceTipAt(STAGE, 0, 2, { units: UNITS, snap: SNAP }),
    T.deviceTipAt(STAGE, 0, 3, { units: UNITS, snap: new Map() }),
    T.deviceTipAt(STAGE, 1, 4, { units: UNITS, snap: SNAP }),
    T.deviceTipAt(STAGE, 1, 2, { units: UNITS, snap: SNAP }),
    T.deviceTipAt(STAGE, 0, 0, { units: UNITS, snap: SNAP }),
  ],
  noted: mapEntries(T.noteDeviceUnits(new Map(), { units: UNITS, events: EVENTS })),
  forEntry: [
    mapEntries(T.deviceUnitsForEntry(new Map([[1, 'a']]), new Map(), true)),
    mapEntries(T.deviceUnitsForEntry(new Map([[1, 'a']]), new Map(), false)),
    mapEntries(T.deviceUnitsForEntry(new Map([[1, 'a']]), new Map([[2, 'b']]), true)),
    mapEntries(T.deviceUnitsForEntry(null, null, true)),
  ],
};
const checks = [{
  name: 'uiterrain', out: canon(outs),
  spec: { stage: STAGE, terrainCases: TERRAIN_CASES, deviceCases: DEVICE_CASES, units: UNITS, events: EVENTS },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
