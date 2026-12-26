// tools/dump-uinames.mjs
//
// ui/ownerName.js（兼容垫片）、ui/namecards.js（namecardUrl / namecardOf）与 ui/matchmaking.js
// （MatchmakingCount 的显示判据）的纯逻辑对拍。
// 用法：node --experimental-loader ./tools/uinames-loader.mjs tools/dump-uinames.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uinames.dump.json');
const O = await import('../reference/app/public/js/ui/ownerName.js');
const N = await import('../reference/app/public/js/ui/namecards.js');
const M = await import('../reference/app/public/js/ui/matchmaking.js');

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

const IDS = [null, '', 'nc00', 'nc33', 'nc99', 5, { id: 'nc01' }];
const NAMES = [null, '', '甲', 5, true];
const DECORATE = [
  [null, false], ['', true], ['', false], ['甲', true], ['甲', false],
  [5, true], [true, true], [null, true],
];
const SUFFIX = { true: ' [服主]', false: undefined };
const COUNT_SPECS = ['0', '3', '-1', '1.5', 'NaN', 'Infinity', 'str:3', 'null', 'safe', 'unsafe', '-0'];
const toCount = (s) => {
  if (s === 'NaN') return NaN;
  if (s === 'Infinity') return Infinity;
  if (s === 'null') return null;
  if (s === 'safe') return 9007199254740991;
  if (s === 'unsafe') return 9007199254740992;
  if (s === '-0') return -0;
  if (s.startsWith('str:')) return s.slice(4);
  return Number(s);
};

const textOf = (name, hasSuffix) => {
  const el = { textContent: null };
  if (hasSuffix) O.decorateOwnerName(el, name, ' [服主]');
  else O.decorateOwnerName(el, name);
  return el.textContent;
};

const OUTS = {
  namecardUrl: IDS.map((i) => N.namecardUrl(i)),
  namecardOf: IDS.map((i) => N.namecardOf(i)),
  isOwner: NAMES.map((n) => O.isOwnerName(n)),
  decorate: DECORATE.map(([n, s]) => textOf(n, s)),
  decorateNullElement: O.decorateOwnerName(null, '甲'),
  matchmaking: COUNT_SPECS.map((s) => M.MatchmakingCount({ count: toCount(s) }) !== null),
};

const checks = [{
  name: 'uinames',
  spec: { ids: IDS, names: NAMES, decorate: DECORATE, counts: COUNT_SPECS },
  out: canon(OUTS),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(OUTS).length);
