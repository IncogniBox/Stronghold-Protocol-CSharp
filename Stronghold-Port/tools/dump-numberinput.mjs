// tools/dump-numberinput.mjs
//
// public/js/ui/numberInput.js 的纯状态机对拍：syncNumberInput（回写时机 / 写什么）与
// inputNumber（undefined / null / 数值）。模块无导入，元素用假对象（value / validity.badInput / 聚焦）。
// 用法：node tools/dump-numberinput.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/numberinput.dump.json');
const N = await import('../reference/app/public/js/ui/numberInput.js');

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

const box = (value, badInput, focused) => {
  const el = { value, validity: { badInput }, ownerDocument: { activeElement: null } };
  if (focused) el.ownerDocument.activeElement = el;
  return el;
};

const BOXES = [
  ['', false, false], ['', false, true], ['3', false, false], ['3', false, true],
  ['3', true, false], ['3.5', true, true], ['0.', true, false], ['abc', false, false],
  ['07', false, false], [' 1 ', false, false], ['1e3', false, false],
];
const VALUES = [3, 3.5, 0, null, '3', true, '', -2];
const FORCES = [false, true];

const sync = [];
for (const [v, bad, focused] of BOXES)
  for (const val of VALUES)
    for (const force of FORCES) {
      const el = box(v, bad, focused);
      N.syncNumberInput(el, val, force);
      sync.push(el.value);
    }

const INPUTS = [['', false], ['0', false], ['3.5', false], ['abc', false], ['', true], ['0.', true], ['-', true], ['1e3', false]];

const outs = {
  sync,
  input: INPUTS.map(([v, bad]) => N.inputNumber(box(v, bad, false))),
};

const checks = [{
  name: 'numberinput',
  out: canon(outs),
  spec: { boxes: BOXES, values: VALUES, forces: FORCES, inputs: INPUTS },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length, 'sync', sync.length);
