// content/enemies/<family>.js 的 KITS 对拍基线：每个 key 用真实敌人记录构出能力列表，投影成可逐位比较的结构。
// 用法：node tools/dump-enemies-families.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/enemies-families.dump.json');
const dir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dir, f), 'utf8'));
const data = {
  chess: read('chess.json'), enemies: read('enemies.json'), tokens: read('tokens.json'),
  stages: read('stages.json'), waves: read('waves.json'), backups: read('backups.json'),
  effects: read('effects.json'),
};

const origError = console.error;
console.error = () => {};
const { Battle } = await import('../reference/app/server/sim/Battle.js');
const E = await import('../reference/app/server/sim/content/enemies.js');
const INVISIBLE = await import('../reference/app/server/sim/content/enemies/invisible.js');
const TIMES = await import('../reference/app/server/sim/content/enemies/times.js');
const ELEMENT = await import('../reference/app/server/sim/content/enemies/element.js');
const DOT = await import('../reference/app/server/sim/content/enemies/dot.js');
const REFLECTION = await import('../reference/app/server/sim/content/enemies/reflection.js');
const FLY = await import('../reference/app/server/sim/content/enemies/fly.js');
const SPECIAL = await import('../reference/app/server/sim/content/enemies/special.js');
const LEADERS = await import('../reference/app/server/sim/content/enemies/leaders.js');
const BOSSES = await import('../reference/app/server/sim/content/bosses.js');
console.error = origError;
const ds = new S.DataSource(data, null);
const stageId = Object.keys(data.stages).sort()[0];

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
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

const mkBattle = () => {
  const b = new Battle({
    data: ds, stageId, kind: 'normal', seed: 0, timeLimit: 0, autoFinish: false,
    players: [{ playerId: 'p1', dp: 99 }],
  });
  b.start();
  return b;
};

const HOOKS = ['spawn', 'tick', 'dealt', 'taken', 'hitIn', 'hitOut', 'before', 'attack', 'blocked', 'killed', 'death',
  'status', 'burst', 'otherDeath', 'cond', 'fire'];
const abilitySnap = (a) => ({
  hooks: HOOKS.filter((h) => typeof a[h] === 'function'),
  sil: !!a.sil,
  cd: typeof a.cd === 'number' ? a.cd : null,
  icd: typeof a.icd === 'number' ? a.icd : null,
  iv: typeof a.iv === 'number' ? a.iv : null,
  sk: !!a.sk,
});

const family = (name, kits) => {
  for (const key of Object.keys(kits).sort()) {
    const b = mkBattle();
    const e = b.spawnEnemy(key, { row: 10, col: 4 });
    if (!e) { add(name + '.' + key, { missingEnemy: true }, { key, family: name }); continue; }
    const ab = E.abOf(b, e);
    let list;
    try { list = kits[key](ab, e, b) || []; } catch (err) { list = [{ threw: String(err && err.message) }]; }
    add(name + '.' + key, { list: list.filter((a) => a).map((a) => (a && a.threw ? a : abilitySnap(a))) }, { key, family: name });
  }
};

family('invisible', INVISIBLE.INVISIBLE_KITS);
family('times', TIMES.TIMES_KITS);
family('element', ELEMENT.ELEMENT_KITS);
family('dot', DOT.DOT_KITS);
family('reflection', REFLECTION.REFLECTION_KITS);
family('fly', FLY.FLY_KITS);
family('special', SPECIAL.SPECIAL_KITS);
family('leaders', LEADERS.LEADER_KITS);
family('bosses', BOSSES.BOSS_KITS);

// 注册表本身：KITS 的键集合与 STATS_ONLY 的键集合（顺序 = JS 展开顺序）
add('registry.keys', Object.keys(E.KITS).sort(), {});
add('registry.statsOnly', Object.keys(E.STATS_ONLY).sort(), {});
add('registry.bossKeys', BOSSES.BOSS_KEYS.slice().sort(), {});

// 真实出现：onSpawn 挂上的能力列表（与上面的构建结果一致，钉住注册表接线）
for (const [fam, kits] of [['invisible', INVISIBLE.INVISIBLE_KITS], ['times', TIMES.TIMES_KITS], ['element', ELEMENT.ELEMENT_KITS], ['dot', DOT.DOT_KITS], ['reflection', REFLECTION.REFLECTION_KITS], ['fly', FLY.FLY_KITS], ['special', SPECIAL.SPECIAL_KITS], ['leaders', LEADERS.LEADER_KITS], ['bosses', BOSSES.BOSS_KITS]]) {
  for (const key of Object.keys(kits).sort()) {
    const b = mkBattle();
    const e = b.spawnEnemy(key, { row: 10, col: 4 });
    if (!e) { add('spawn.' + fam + '.' + key, { missingEnemy: true }, { key, family: fam }); continue; }
    const ab = e.mem.ab;
    add('spawn.' + fam + '.' + key, { list: (ab ? ab.list : []).map(abilitySnap) }, { key, family: fam });
  }
}

// boss kit 的行为场景（无模板依赖）：低血护盾 / 自缚 / 余音形态 / 装备静止
const bossBuffSnap = (e) => ({
  form: e.mem.ab ? (e.mem.ab.form ?? null) : null,
  strikes: e.mem.ab && typeof e.mem.ab.strikes === 'number' ? e.mem.ab.strikes : null,
  buffs: e.buffs.filter((x) => String(x.key).startsWith('boss:')).map((x) => ({
    key: x.key, mods: x.mods ?? null, flags: x.flags ?? null, duration: Number.isFinite(x.duration) ? x.duration : null,
  })).sort((a, b2) => String(a.key).localeCompare(String(b2.key))),
});
const bossScenario = (name, key, act) => {
  const b = mkBattle();
  const e = b.spawnEnemy(key, { row: 10, col: 4 });
  if (!e) { add(name, { missingEnemy: true }, { key, kind: 'boss' }); return; }
  act(b, e);
  add(name, bossBuffSnap(e), { key, kind: 'boss', name });
};
bossScenario('scenario.helmLow', 'enemy_9013_acstmk', (b, e) => { e.hp = e.s.maxHp * 0.19; e.markDirty(); b.step(); });
bossScenario('scenario.selfBound', 'enemy_9021_acduml', () => {});
bossScenario('scenario.echoForm', 'enemy_9023_acdums', (b, e) => {
  BOSSES.setEchoForm(b, e, 'gold');
  BOSSES.echoHit(b, e);
  BOSSES.echoHit(b, e);
});
bossScenario('scenario.equipInert', 'enemy_10028_vtswd', () => {});

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
