// tools/dump-aiplan.mjs
//
// 上游 0.4 `server/match/aiPlan.js` 的纯函数对拍：validPlan / validNote / validUsage / planMain。
// 用法：node tools/dump-aiplan.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/aiplan.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const A = await import(`file:///${UP.replace(/\\/g, '/')}/server/match/aiPlan.js`);
const { GameData } = await import(`file:///${UP.replace(/\\/g, '/')}/server/match/gamedata.js`);

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const rawData = {
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'),
};
const gd = new GameData(rawData, 'mode_multi_hard');
const regData = {
  ...rawData,
  config: { ...rawData.config, version: { ...(rawData.config.version || {}), rules: { bondDraw: 'regulation' } } },
};
const gdReg = new GameData(regData, 'mode_multi_hard');

const canon = (v) => (v === null || v === undefined ? 'null' : JSON.stringify(v));
const items = [];
const probes = [];
const put = (name, value) => { items.push({ name, want: canon(value) }); probes.push({ name }); };

put('valid.empty', A.validPlan({}));
put('valid.buy', A.validPlan({ buy: ['a'] }));
put('valid.buyString', A.validPlan({ buy: 'a' }));
put('valid.bonds', A.validPlan({ bonds: [{ id: 'sargonShip', priority: 5 }] }));
put('valid.bondsZero', A.validPlan({ bonds: [{ id: 'sargonShip', priority: 0 }] }));
put('valid.economy', A.validPlan({ economy: { level: 6 } }));
put('valid.economyHigh', A.validPlan({ economy: { level: 7 } }));
put('valid.holdNoWhy', A.validPlan({ economy: { holdLevel: true } }));
put('valid.equip', A.validPlan({ items: { equip: [{ id: 'a', target: 'b' }] } }));
put('valid.placement', A.validPlan({ placements: [{ id: 'a', row: 12, col: 10, dir: 'UP' }] }));
put('valid.placementBad', A.validPlan({ placements: [{ id: 'a', row: 13, col: 0 }] }));
put('valid.choice', A.validPlan({ choice: 'a12' }));
put('valid.choiceBad', A.validPlan({ choice: 'b1' }));

put('note.none', A.validNote(undefined));
put('note.max', A.validNote('x'.repeat(300)));
put('note.over', A.validNote('x'.repeat(301)));
put('usage.none', A.validUsage(undefined));
put('usage.ok', A.validUsage({ inputTokens: 1, outputTokens: 2 }));
put('usage.frac', A.validUsage({ inputTokens: 1.5 }));
put('usage.extra', A.validUsage({ foo: 1 }));

const plan = (bonds) => ({ bonds });
const m = (planObj, playable = true) => ({
  gd, bondPlayable: () => playable, externalAI: { planFor: () => planObj },
});
put('main.top', A.planMain(m(plan([
  { id: 'sargonShip', priority: 3 }, { id: 'kjeragShip', priority: 5 },
])), { gd }));
put('main.reverse', A.planMain(m(plan([
  { id: 'kjeragShip', priority: 1 }, { id: 'sargonShip', priority: 5 },
])), { gd }));
put('main.none', A.planMain(m(plan([])), { gd }));
put('main.regBlocked', A.planMain({ ...m(plan([
  { id: 'sargonShip', priority: 5 }, { id: 'kjeragShip', priority: 4 },
]), false), gd: gdReg }, { gd: gdReg }));
put('main.regOpen', A.planMain({ ...m(plan([
  { id: 'sargonShip', priority: 5 }, { id: 'kjeragShip', priority: 4 },
]), true), gd: gdReg }, { gd: gdReg }));

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('aiplan: ' + items.length + ' items -> ' + OUT);
