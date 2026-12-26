// tools/dump-golden-digest.mjs — golden 战斗摘要的对拍基线（bonds / standins 两族）。
//
//   node tools/dump-golden-digest.mjs [--app <Forge 发行包>] [--family bonds,standins]
//
// 每条 check = `{ name: '<family>/<id>', spec: { family, id }, out }`；out 是 tools/golden.mjs
// `runScenario(sc)` 的摘要去掉 `snaps`（逐秒快照哈希链留给后续批次）后的 plain JSON。
// C# 侧按同名 API 复算并用统一的 canon 比较（数字按 IEEE 位、键排序）。
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, join } from 'node:path';
import { pathToFileURL } from 'node:url';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const appDir = resolve(argOf('--app') || join('..', 'Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64', 'app'));
const families = (argOf('--family') || 'bonds,standins').split(',').map((s) => s.trim()).filter(Boolean);
const { scenariosOf, runScenario } = await import(pathToFileURL(join(appDir, 'tools', 'golden.mjs')).href);
const { Battle } = await import(pathToFileURL(join(appDir, 'server', 'sim', 'Battle.js')).href);

// 额外的「全快照」链：每次 `b.snapshot()` 都按整份对象做 FNV（键序 = 对象的插入序，与 C# 的 SnapshotAll 对齐），
// 逐秒一个 8 位十六进制；用于比默认 canon 子集更宽的字段（coins / layers / charges / ammo / wolves / neg /
// energy / stand / standCut）。
const FNV0 = 0x811c9dc5;
const fnv = (str, h = FNV0) => {
  for (let i = 0; i < str.length; i++) { h ^= str.charCodeAt(i); h = Math.imul(h, 16777619); }
  return h >>> 0;
};
const hex8 = (h) => (h >>> 0).toString(16).padStart(8, '0');
let fullSnaps = [];
const origSnapshot = Battle.prototype.snapshot;
Battle.prototype.snapshot = function () {
  const s = origSnapshot.call(this);
  fullSnaps.push(hex8(fnv(JSON.stringify(s))));
  return s;
};

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/goldendigest.dump.json');

const checks = [];
for (const family of families) {
  for (const sc of scenariosOf(family)) {
    fullSnaps = [];
    const digest = runScenario(sc);
    digest.snapsFull = fullSnaps.join(' ');
    checks.push({ name: family + '/' + sc.id, spec: { family, id: sc.id }, out: JSON.stringify(digest) });
  }
}
mkdirSync(resolve(ROOT, 'reference', 'parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('golden digest: ' + checks.length + ' checks -> ' + OUT);
