// tools/dump-matchbotdevour.mjs
//
// 上游 0.4 `server/match/bot.js` §37.70 阿戈尔开战吞噬的纯结构对拍：devourMarks / devourValue（devourModel 的算术
// 已由其它 bot 对拍间接覆盖）。私有函数用源文件副本追加导出。
// 用法：node tools/dump-matchbotdevour.mjs
import { readFileSync, writeFileSync, mkdirSync, unlinkSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotdevour.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const U = (p) => pathToFileURL(resolve(UP, p)).href;

const BOT = resolve(UP, 'server/match/bot.js');
const PROBE = resolve(UP, 'server/match/__probe_botdevour.mjs');
writeFileSync(PROBE, readFileSync(BOT, 'utf8') + '\nexport { devourMarks, devourValue, planView };\n');
const B = await import(pathToFileURL(PROBE).href);
process.on('exit', () => { try { unlinkSync(PROBE); } catch { /* ignore */ } });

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

const uids = [1000, 1001, 1002, 1003, 1004, 1005];
const keys = ['10,5', '10,6', '11,5', '11,6', '12,5', '12,6'];
const dirs = ['RIGHT', 'LEFT', 'RIGHT', 'UP', 'RIGHT', 'DOWN'];
const pieces = uids.map((uid, i) => ({ kind: 'chess', id: 'chess_char_1_02_a', uid, items: [] }));

const mkPlan = () => {
  const plan = new B.LayoutPlan();
  uids.forEach((uid, i) => { plan.set(uid, keys[i]); plan.dirs.set(uid, dirs[i]); });
  return plan;
};

const mkDm = (over = {}) => ({
  units: new Map(uids.map((uid, i) => [uid, {
    member: i < 3, tier: i + 1, hp: [500, 800, 1200, 300, 200, 900][i],
    loss: [200, 300, 400, 250, 100, 350][i], trench: false, atk: 100 + i * 10, atkMul: 1,
  }])),
  revives: 1, rowFirst: false, ...over,
});

const report = (name, dm) => {
  const view = B.planView(mkPlan(), pieces);
  const { marks, down, markedBy } = B.devourMarks(view, dm);
  put('marks.' + name, [...marks.entries()].sort((a, b) => a[0] - b[0]));
  put('down.' + name, [...down].sort((a, b) => a - b));
  put('by.' + name, [...markedBy.entries()].map(([u, s]) => [u, [...s].sort((a, b) => a - b)]).sort((a, b) => a[0] - b[0]));
  put('value.' + name, B.devourValue(view, dm, 0.5));
};
report('base', mkDm());

const trenchDm = mkDm({ rowFirst: true, revives: 0 });
trenchDm.units.get(1000).trench = true;
report('trench', trenchDm);

unlinkSync(PROBE);
writeFileSync(OUT, JSON.stringify({ items, probes: [] }, null, 1));
console.log('matchbotdevour: ' + items.length + ' items -> ' + OUT);
