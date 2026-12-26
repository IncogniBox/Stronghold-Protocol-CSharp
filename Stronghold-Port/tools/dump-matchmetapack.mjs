// tools/dump-matchmetapack.mjs
//
// server/match/effectsMeta.js 的注册表核心对拍（HOOKS / GARRISON_HOOK / MAX_DEPTH / MetaRegistry）。
// 0.4 已移除 server/match/metaPack.js：声明门 / 受限注册表 / 装配由 server/sim/content/extensions.js 的插件注册取代，
// 因此这里不再产出 keyDeclared / metaSourceIssues / guarded / build* 项。
// 用法：node tools/dump-matchmetapack.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchmetapack.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const E = await import('../reference/app/server/match/effectsMeta.js');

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
  if (v instanceof Map) return canon([...v.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)));
  if (v instanceof Set) return canon([...v].sort());
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const got = {};
const put = (name, value) => { got[name] = canon(value); };
const err = (e) => ({ name: e && e.name || null, code: e && e.code || null, message: e ? e.message : null });
const fn = () => {};

put('constants', { HOOKS: E.HOOKS, GARRISON_HOOK: E.GARRISON_HOOK, MAX_DEPTH: E.MAX_DEPTH });

// ---- MetaRegistry --------------------------------------------------------------------------------------------------
{
  const reg = new E.MetaRegistry();
  const out = {};
  reg.register('bond:b1', { onRoundStart: fn });
  reg.register('item:chess_item_1_03_e_a', { run: fn });
  reg.register('garrison:SERVER_GAIN', { onGain: fn, bogus: fn, garrisonHooks: fn });
  reg.band('band_x', { onBuy: fn });
  reg.bond('b2', { onSold: fn });
  reg.item('chess_item_2_01_e_b', { onEquip: fn });
  reg.choice('choice_x', { onChoicePick: fn });
  reg.effect('eff_x', { onLayers: fn });
  reg.global('glob_x', { onIncome: fn });
  out.keys = reg.keys().sort();
  out.has = [reg.has('bond:b1'), reg.has('bond:none'), reg.get('bond:none')];
  out.warnings = reg.warnings;
  out.globals = reg.globals().map(([k]) => k);
  out.unregister = [reg.unregister('bond:b1'), reg.keys().length];
  const errors = [];
  try { reg.register('bogus:key', { run: fn }); } catch (e) { errors.push(err(e)); }
  try { reg.register('bond:b3', { run: fn }); reg.register('bond:b4', 7); } catch (e) { errors.push(err(e)); }
  try { reg.register(null, { run: fn }); } catch (e) { errors.push(err(e)); }
  out.errors = errors;
  put('registry', out);
}

writeFileSync(OUT, JSON.stringify({ items: Object.entries(got).map(([name, want]) => ({ name, want })) }, null, 1));
console.log('matchmetapack: ' + Object.keys(got).length + ' items -> ' + OUT);
