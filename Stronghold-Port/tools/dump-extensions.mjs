// tools/dump-extensions.mjs
//
// content/extensions.js 的基线：注册表（kit 别名 / 冲突 / 官方覆盖声明 / 封存）、插件的动作预算与错误隔离、
// installExtensions 的模块顺序 + 敌人 builder、meta 注册与 reset。每个场景都从 resetExtensions() 开始。
// 用法：node tools/dump-extensions.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/extensions.dump.json');
const dir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dir, f), 'utf8'));
const data = {
  chess: read('chess.json'), enemies: read('enemies.json'), tokens: read('tokens.json'),
  stages: read('stages.json'), waves: read('waves.json'), backups: read('backups.json'),
  effects: read('effects.json'), bonds: read('bonds.json'), items: read('items.json'),
  garrisons: read('garrisons.json'), bands: read('bands.json'),
};
const chessRec = data.chess['chess_char_3_01_a'];
const enemyKey = Object.keys(data.enemies).sort().find((k) => k === 'enemy_1000_gopro_2')
  ?? Object.keys(data.enemies).sort()[0];

const origError = console.error;
console.error = () => {};
const { Battle } = await import('../reference/app/server/sim/Battle.js');
const E = await import('../reference/app/server/sim/content/extensions.js');
const C = await import('../reference/app/server/sim/content/index.js');
const B = await import('../reference/app/server/sim/content/dsl/budget.js');
console.error = origError;

const ds = new S.DataSource(data, null);
const stageId = Object.keys(data.stages).sort()[0];
const mkBattle = () => {
  const b = new Battle({
    data: ds, stageId, kind: 'normal', seed: 0, timeLimit: 0, autoFinish: false, content: 'kits',
    players: [{ playerId: 'p1', dp: 99 }],
  });
  b.start();
  return b;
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
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

// ---- 注册 kit：chess_ 别名 + 扩展优先于 DSL + 动作预算 ----
{
  E.resetExtensions();
  const b = mkBattle();
  const plugin = { id: 'test_pack', budget: 2 };
  const calls = [];
  E.registerKit(plugin, 'chess_x_9_99_a', () => ({
    skill: { kind: 'duration', duration: 1 },
    install: () => { calls.push('i'); },
  }));
  const keys = Object.keys(E.EXTENSIONS).sort();
  const def = S.normalizeChess(structuredClone(chessRec));
  def.baseId = 'chess_x_9_99';
  def.raw = def.raw || {};
  def.raw.dsl = { dsl: 2 }; // 损坏的 DSL：扩展必须先命中
  let built = null, threw = null;
  try {
    const f = C.kitOf(def);
    built = f ? f({}, structuredClone(chessRec), def) : null;
  } catch (e) { threw = e.code ?? 'no-code'; }
  for (let i = 0; i < 3; i++) { try { built?.install?.(b, null); } catch { /* charge 失败不抛 */ } }
  add('ext.register.kit', {
    keys, threw,
    skillKind: built?.skill?.kind ?? null,
    installCalls: calls.length,
    used: B.budgetUsed(b, 'test_pack'), disabled: B.budgetDisabled(b, 'test_pack'),
    errors: b.errorCount,
    errorLabels: b.errors.map((e) => e.label).sort(),
  }, {});
}

// ---- 注册冲突 / 官方覆盖 / 封存 ----
{
  E.resetExtensions();
  const codes = {};
  const cap = (k, fn) => { try { fn(); codes[k] = null; } catch (e) { codes[k] = e.code ?? 'no-code'; } };
  const p = { id: 'p1', budget: 10 };
  const bld = () => ({});
  cap('dup', () => { E.registerKit(p, 'x1', bld); E.registerKit(p, 'x1', bld); });
  cap('badId', () => E.registerKit(p, 'bad id!', bld));
  cap('officialNoOverride', () => E.registerKit(p, 'chess_char_1_01_a', bld));
  cap('officialOverride', () => E.registerKit({ id: 'p2', overrides: ['chess_char_1_01_a'] }, 'chess_char_1_01_a', bld));
  cap('notFn', () => E.registerKit(p, 'x2', null));
  E.sealExtensions();
  cap('afterSeal', () => E.registerKit(p, 'x3', bld));
  add('ext.conflicts', {
    codes, registrations: E.extensionRegistrations().map((r) => r.key).sort(),
  }, {});
}

// ---- 安装：模块顺序 / 抛错隔离 / 敌人 builder ----
{
  E.resetExtensions();
  const b = mkBattle();
  const order = [];
  E.registerContent({ id: 'pA' }, { id: 'modA', install: () => order.push('A') });
  E.registerContent({ id: 'pB' }, { id: 'modB', install: () => { order.push('B'); throw new Error('boom'); } });
  E.registerContent({ id: 'pC' }, { id: 'modC', install: () => order.push('C') });
  E.registerEnemy({ id: 'pE' }, enemyKey, () => ({ install: (battle, e) => order.push('E:' + e.defId) }));
  E.installExtensions(b);
  const afterInstall = order.join(',');
  b.spawnEnemy(enemyKey, { pos: [10, 5] });
  add('ext.install', {
    afterInstall,
    afterSpawn: order.join(','),
    errorLabels: b.errors.map((e) => e.label).sort(),
  }, {});
}

// ---- meta 注册（registerContent 的 registerMeta 钩子 → registerExtensionMeta）----
{
  E.resetExtensions();
  E.registerContent({ id: 'pM' }, {
    id: 'modM',
    registerMeta: (reg) => {
      reg.register('meta.x', { run: () => 1 });
      reg.register('meta.y', function () {});
    },
  });
  const registry = { items: [], register(k, h) { this.items.push([k, typeof h.run]); } };
  E.registerExtensionMeta(registry);
  add('ext.meta', { items: registry.items }, {});
}

// ---- 注册清单 / 封存 / 重置 ----
{
  E.resetExtensions();
  E.registerKit({ id: 'pR' }, 'r1', () => ({}));
  E.registerMeta({ id: 'pR' }, 'm1', { run: () => 1 });
  const before = E.extensionRegistrations().map((r) => r.key + '=' + r.pluginId).sort();
  E.sealExtensions();
  let sealedCode = null;
  try { E.registerKit({ id: 'pR' }, 'r2', () => ({})); } catch (e) { sealedCode = e.code; }
  E.resetExtensions();
  add('ext.reset', {
    before, sealedCode,
    afterKeys: Object.keys(E.EXTENSIONS).length,
    afterRegs: E.extensionRegistrations().length,
  }, {});
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
