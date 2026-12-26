// tools/dump-ui-result.mjs
//
// public/js/ui/gameLogic/result.js 的纯逻辑对拍（结算归一化）。
// 用法：node tools/dump-ui-result.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uiresult.dump.json');
const R = await import('../reference/app/public/js/ui/gameLogic/result.js');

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

const PUB1 = {
  players: [
    { playerId: 'p2', seat: 1, name: '乙', alive: true, lp: 7, bandId: 'b2' },
    { playerId: 'p1', seat: 0, name: '甲', alive: true, lp: 9, bandId: 'b1', bonds: [{ id: 'x' }] },
  ],
  teamLp: 15, lastRound: 9, difficulty: 'hard', modeId: 'm1', bossId: 'boss', hiddenBossId: 'hb',
};
const RES1 = {
  victory: true, teamLp: 12, roundsPassed: 5, hiddenCleared: true, difficulty: 'normal', modeId: 'm2',
  bossId: 'b2', durationMs: 1234,
  players: [
    { playerId: 'p1', seat: 1, title: 't1', lineup: [{ uid: 1 }, 5], stats: { kills: 3 }, trophies: 2, reward: 5, left: false },
    { playerId: 'p2', seat: 0, alive: false, lp: 4, board: [{ uid: 2 }, null], isBot: 1 },
  ],
};
const RES2 = {
  players: [
    { playerId: 'p1', title: { id: 't', name: 'N' }, lineup: Array.from({ length: 14 }, (_, i) => ({ uid: i })), roundsPassed: 2 },
    { playerId: 'zz', seat: 5 },
  ],
};
const RES3 = { hiddenReached: false, hiddenCleared: true, lastRound: 3, players: [{ playerId: 'p1', roundsPassed: 7 }] };
const RES4 = { hiddenReached: true, players: 'x', durationMs: '9' };

const CASES = [
  [RES1, PUB1], [RES2, PUB1], [{}, PUB1], [null, PUB1], [null, null], [RES3, PUB1], [RES4, PUB1],
  [{ players: [{ playerId: 'p1', name: '', seat: '2' }] }, { players: [{ playerId: 'p1', name: '甲', seat: 4 }] }],
];
const OUTS = CASES.map(([res, pub]) => R.normalizeResult(res, pub));

const checks = [{
  name: 'uiresult', out: canon(OUTS),
  spec: { cases: CASES },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(OUTS).length);
