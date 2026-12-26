// tools/dump-pluginsettings.mjs
//
// public/js/ui/pluginSettings.js 的纯助手对拍：settingsSelection / settingValue / validSetting。
// 模块顶层导入组件与 numberInput，这里按名字截函数；normalizeSettings 取原 shared/plugins/patch.js。
// 用法：node tools/dump-pluginsettings.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/pluginsettings.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/pluginSettings.js'), 'utf8');
const { normalizeSettings } = await import('../reference/app/shared/plugins/patch.js');

const grab = (name) => {
  const key = 'function ' + name + '(';
  const at = SRC.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length - 1, depth = 0;
  for (; i < SRC.length; i++) {
    if (SRC[i] === '(') depth++;
    else if (SRC[i] === ')' && --depth === 0) { i++; break; }
  }
  const open = SRC.indexOf('{', i);
  let d2 = 0;
  for (let j = open; j < SRC.length; j++) {
    if (SRC[j] === '{') d2++;
    else if (SRC[j] === '}' && --d2 === 0) return SRC.slice(at, j + 1);
  }
  throw new Error('unbalanced ' + name);
};
const valLine = SRC.split('\n').find((l) => l.startsWith('export const settingValue =')).replace(/^export /, '');

const PS = new Function('normalizeSettings',
  [grab('settingsSelection'), valLine, grab('validSetting')].join('\n') +
  '\nreturn { settingsSelection, settingValue, validSetting };')(normalizeSettings);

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

const IDS = ['a', 'b', 'c', 7];
const PLUGINS = [{ id: 'a', settings: { x: 1 } }, { id: 'b', settings: {} }, { id: 'c' }, { id: 'c', settings: { y: 2 } }, { id: 7, settings: { z: 3 } }];
const CHANGES = [null, { id: 'a', settings: { x: 2 } }, { id: 'b', settings: { q: 1 } }, { id: 'c' }, { id: 'zz', settings: { w: 1 } }];

const DEFS = [
  { type: 'boolean' },
  { type: 'boolean', default: false },
  { type: 'enum', options: ['x', 'y', 'z'] },
  { type: 'enum', options: [1, 2] },
  { type: 'integer', min: 0, max: 5, step: 1 },
  { type: 'number', min: 0, max: 1 },
  {},
];
const INPUTS = [true, false, 0, 1, 2, 9, '1', '3', 'x', '', null, 1.5, -1];
const VALUES = [true, false, 0, 1, '1', null, 'x', 1.5];

const outs = {
  selection: CHANGES.flatMap((ch) => PS.settingsSelection(IDS, PLUGINS, ch)),
  value: DEFS.flatMap((def) => INPUTS.map((i) => PS.settingValue(def, i))),
  valid: DEFS.flatMap((def) => VALUES.map((v) => PS.validSetting(def, v))),
};

const checks = [{
  name: 'pluginsettings',
  out: canon(outs),
  spec: { ids: IDS, plugins: PLUGINS, changes: CHANGES, defs: DEFS, inputs: INPUTS, values: VALUES },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
