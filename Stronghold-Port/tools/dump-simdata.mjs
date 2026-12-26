// server/sim/simdata.js 的对拍基线：真实 data/*.json + 一批归一化/解析用例。
// 用法：node tools/dump-simdata.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/simdata.dump.json');
const dir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dir, f), 'utf8'));
const data = {
  chess: read('chess.json'),
  enemies: read('enemies.json'),
  tokens: read('tokens.json'),
  stages: read('stages.json'),
  waves: read('waves.json'),
  backups: read('backups.json'),
  effects: read('effects.json'),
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
  if (v instanceof Set) return '{"__set":[' + [...v].map(String).sort().map((x) => JSON.stringify(x)).join(',') + ']}';
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const ds = new S.DataSource(data, null);
const chessIds = Object.keys(data.chess).filter((id) => !id.startsWith('recon_')).sort().slice(0, 12);
const enemyIds = Object.keys(data.enemies).sort().slice(0, 10);
const tokenIds = Object.keys(data.tokens).sort().slice(0, 10);
const stageIds = Object.keys(data.stages).sort().slice(0, 5);
const waveIds = Object.keys(data.waves).sort().slice(0, 5);

const dump = {
  norm: {
    flatten: [null, { a: 1 }, [{ key: 'x', value: 3 }, { key: 'y', value: 0, valueStr: '4' }, { key: 'z', valueStr: '' }]].map((b) => canon(S.flattenBlackboard(b))),
    dmg: ['PHYSICAL', 'Arts', 'MAGIC', 'heal', 'TRUE', 'NONE', 'ELEMENT', 'x', null, ['PHYS']].map((v) => S.normDmgType(v)),
    sp: ['TIME', 'ATTACK', 'HURT', 'DAMAGE', '', null, 'x'].map((v) => S.normSpType(v)),
    rule: ['ALWAYS', 'SP_FULL', 'CUSTOM_RANGE_A', 'default', null].map((v) => S.normTriggerRule(v)),
    immune: [null, ['stun', 'fearImmune'], { stun: true, fear: false }, { sleep: 1 }, ['a', 'b']].map((v) => canon(S.immuneSet(v))),
    shopItem: [{ itemType: 'EQUIP', tier: 1 }, { itemType: 'EQUIP', tier: 1, hideInShop: true }, { itemType: 'CHIP', tier: 1 }, { itemType: 'EQUIP' }].map((x) => S.isShopItem(x)),
  },
  chess: chessIds.map((id) => ({ id, def: canon(S.normalizeChess(data.chess[id])) })),
  enemy: enemyIds.map((id) => ({ id, def: canon(S.normalizeEnemy(id, data.enemies[id])) })),
  token: tokenIds.map((id) => ({ id, def: canon(S.normalizeToken(id, data.tokens[id])) })),
  stage: stageIds.map((id) => ({ id, def: canon(S.normalizeStage(id, data.stages[id])) })),
  wave: waveIds.map((id) => ({ id, def: canon(S.spawnsFromTemplate(data.waves[id])) })),
  route: [
    { motion: 'W', start: [1, 2], end: [3, 4], checkpoints: [[1, 2], [3, 4]] },
    { m: 'F', s: [0, 0], e: [5, 5], steps: [{ t: 'move', p: [1, 1] }, { t: 'disappear' }, { t: 'wait', s: 2 }, { t: 'move', p: [4, 4] }] },
    { motion: 'walk', startPosition: { row: 0, col: 0 }, endPosition: { r: 9, c: 9 }, cp: [{ type: 'appear', pos: [8, 8], time: 1 }, ['WAIT', 1, 2, 3]] },
  ].map((r) => canon(S.normalizeRoute(r))),
  getChess: chessIds.map((id) => ({ id, def: canon(ds.getChess(id)) })),
  loadouts: [],
  standIn: [],
  diy: [],
  getEnemy: enemyIds.map((id) => ({ id, def: canon(ds.getEnemy(id)) })),
  getToken: [],
  stages: stageIds.map((id) => ({ id, def: canon(ds.getStage(id)) })),
  ids: { chess: ds.chessIds().length, stages: ds.stageIds().length, waves: ds.waveIds().length },
  cultivate: [0, 1, 2, 3, 9].map((c) => ({ c, out: ds.cultivateMul(c) })),
};

// loadout 用例：有技能/模组的棋子
const withSkills = chessIds.filter((id) => Array.isArray(data.chess[id].skills) && data.chess[id].skills.length);
const withMods = chessIds.filter((id) => Array.isArray(data.chess[id].modules) && data.chess[id].modules.length);
for (const id of withSkills.slice(0, 3)) {
  const rec = data.chess[id];
  for (const sk of rec.skills.slice(0, 2)) dump.loadouts.push({ id, lo: { skillIndex: sk.index }, def: canon(ds.getChess(id, { skillIndex: sk.index })) });
  dump.loadouts.push({ id, lo: { potential: 1 }, def: canon(ds.getChess(id, { potential: 1 })) });
}
for (const id of withMods.slice(0, 2)) {
  const rec = data.chess[id];
  for (const m of rec.modules.slice(0, 2)) dump.loadouts.push({ id, lo: { moduleId: m.uniEquipId }, def: canon(ds.getChess(id, { moduleId: m.uniEquipId })) });
}

// 补位
for (const id of chessIds) {
  const rec = data.chess[id];
  if (!rec.backup || !rec.backup.charId) continue;
  dump.standIn.push({ id, def: canon(ds.getChess(id, { standIn: true })) });
}

// 自选：每个槽位取一个合法原型选择
for (const id of Object.keys(data.backups?.diy?.slots ?? {})) {
  const sl = S;
  const tier = data.backups.diy.slots[id].tier;
  const proto = (data.backups.diy.prototypes?.[tier] ?? [])[0];
  const lk = proto ? (data.backups.diy.locked?.[tier]?.[proto] ?? null) : null;
  if (!lk) continue;
  const pick = { charId: proto, skillIndex: lk.skillIndex, uniEquipId: lk.uniEquipId ?? null };
  dump.diy.push({ id, pick, def: canon(ds.getChess(id, { diy: pick })) });
}

// 召唤物 owner 变体
for (const id of tokenIds) {
  const rec = data.tokens[id];
  const owners = Object.keys(rec.variants ?? {}).slice(0, 2);
  for (const o of owners) dump.getToken.push({ id, owner: o, def: canon(ds.getToken(id, o)) });
  if (!owners.length) dump.getToken.push({ id, owner: null, def: canon(ds.getToken(id)) });
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify(dump), 'utf8');
console.log('wrote', OUT, 'chess', dump.chess.length, 'enemy', dump.enemy.length, 'token', dump.token.length, 'loadouts', dump.loadouts.length, 'standIn', dump.standIn.length, 'diy', dump.diy.length, 'getToken', dump.getToken.length);
