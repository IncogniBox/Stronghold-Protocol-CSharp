// tools/dump-matchpopups.mjs
//
// public/js/ui/matchPopups.js 的纯判定对拍：ROUND_POPUP_MS / roundDigits / roundsToBoss / phasePopupOf。
// （0.4 删掉了 BATTLE_OVER_MS：战斗结束弹窗没了。）
// 模块顶层导入组件与图缓存，这里按名字截函数 + 两行常量。
// 用法：node tools/dump-matchpopups.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchpopups.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/matchPopups.js'), 'utf8');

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
const rdLine = SRC.split('\n').find((l) => l.startsWith('export const roundDigits =')).replace(/^export /, '');
const MP = new Function([rdLine, grab('roundsToBoss'), grab('phasePopupOf')].join('\n') +
  '\nreturn { roundDigits, roundsToBoss, phasePopupOf };')();
const ROUND_MS = Number(SRC.match(/export const ROUND_POPUP_MS = (\d+)/)[1]);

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

const NS = [0, 1, 9, 10, 99, 100, 101, -1, 2.7, null, '7', true];
const PUBS = [
  null, {},
  { round: 3, bossRound: 5 },
  { round: 3, bossRound: 6 },
  { round: 3, bossRound: 7 },
  { round: 3, bossRound: 3 },
  { round: 0, bossRound: 2 },
  { round: '4', bossRound: '5' },
  { round: 1.9, bossRound: 3.2 },
  { round: 2, bossRound: null },
  { round: 2, bossRound: 5, hidden: true },
];
const BANNERS = [null, {}, { title: '联防开始' }, { title: 'x', sub: '' }, { title: 'x', sub: '队友' }];
const PHASES = ['UNITE', 'COMBAT', 'PREP', null];

const outs = {
  ms: [ROUND_MS],
  digits: NS.map((n) => MP.roundDigits(n)),
  boss: PUBS.map((p) => MP.roundsToBoss(p)),
  popup: PHASES.flatMap((ph) => BANNERS.map((b) => MP.phasePopupOf(ph, b))),
};

const checks = [{
  name: 'matchpopups',
  out: canon(outs),
  spec: { ns: NS, pubs: PUBS, banners: BANNERS, phases: PHASES },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
