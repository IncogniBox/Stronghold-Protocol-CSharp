// tools/dump-forgeunit.mjs — `deriveOfficialUnit` 的对拍基线（第 672 批）。
//
//   node tools/dump-forgeunit.mjs
//
// 用发行包的 `officialUnits.js`（真实 `.cache/gamedata/excel` 表）派生几个官方干员的 unit：
// 正常 / 精英形态的练度来自 `data/config.json` 的 economy.chessStatus，另加第 7 阶的 TIER7 口径与一个缺表错误。
import { writeFileSync, mkdirSync, readFileSync } from 'node:fs';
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
const { localOfficialUnits } = await import(pathToFileURL(join(appDir, 'server', 'plugins', 'officialUnits.js')).href);

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/forgeunit.dump.json');
const dataDir = join(appDir, 'data');
const cfg = JSON.parse(readFileSync(join(appDir, 'data', 'config.json')));

const f64 = new Float64Array(1);
const u64 = new BigUint64Array(f64.buffer);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => (v === null || v === undefined ? 'null'
  : typeof v === 'number' ? bits(v)
    : typeof v === 'boolean' ? (v ? 'true' : 'false')
      : typeof v === 'string' ? JSON.stringify(v)
        : Array.isArray(v) ? `[${v.map(canon).join(',')}]`
          : `{${Object.keys(v).sort().map((k) => `${JSON.stringify(k)}:${canon(v[k])}`).join(',')}}`);

// 第 7 阶（shared/chessAuthoring.js 的 TIER7）没有官方经济表。
const TIER7 = {
  normal: { phase: 2, level: 70, skillLevel: 7, equipLevel: 1 },
  golden: { phase: 2, level: 90, skillLevel: 10, equipLevel: 3 },
};

const statusesFor = (tier) => (tier === 7
  ? [TIER7.normal, TIER7.golden]
  : [cfg.economy.chessStatus[String(tier)].normal, cfg.economy.chessStatus[String(tier)].golden]);

const CASES = [
  ['svrash-6', 'char_172_svrash', 6],
  ['svrash-1', 'char_172_svrash', 1],
  ['svrash-7', 'char_172_svrash', 7],
  ['kalts-6', 'char_003_kalts', 6],
  ['mgllan-6', 'char_248_mgllan', 6],
  ['phenxi-6', 'char_300_phenxi', 6],
  ['mlynar-6', 'char_4064_mlynar', 6],
  ['chen-6', 'char_010_chen', 6],
  ['yak-4', 'char_199_yak', 4],
  ['amiya-5', 'char_002_amiya', 5],
  ['missing', 'char_999_missing', 6],
];

const get = localOfficialUnits(dataDir);
const cases = [];
for (const [label, charId, tier] of CASES) {
  const statuses = statusesFor(tier);
  let out;
  try {
    const got = get(charId, statuses);
    out = { ok: true, unit: got.unit, version: got.version };
  } catch (e) {
    out = { ok: false, message: String(e?.message ?? e) };
  }
  cases.push({ spec: { kind: 'unit', label, charId, statuses, dataDir }, out: canon(out) });
}

// 表不可用：dataDir 的上一级没有 .cache —— 两边同一条 unavailable 文案。
{
  const missingDir = join(ROOT, 'reference', 'fixtures', 'no-cache', 'data');
  const statuses = statusesFor(4);
  let out;
  try {
    const got = localOfficialUnits(missingDir)('char_199_yak', statuses);
    out = { ok: true, unit: got.unit, version: got.version };
  } catch (e) {
    out = { ok: false, message: String(e?.message ?? e) };
  }
  cases.push({ spec: { kind: 'unit', label: 'missing-tables', charId: 'char_199_yak', statuses, dataDir: missingDir }, out: canon(out) });
}

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: cases }, null, 2) + '\n');
console.log(`forge 官方 unit：${cases.length} 项 → ${OUT}`);
