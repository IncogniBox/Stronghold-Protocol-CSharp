// tools/dump-choiceoverlay.mjs
//
// public/js/ui/choiceOverlay.js 的纯逻辑对拍：cardText / resolveSpCard / pickBusy / cardPickable / spTap /
// armedCard / spMarks。原模块顶层导入 gameLogic.js 等大图，这里按名字截出这几个函数 + `bare`，
// 再把 richTextPlain / itemIconUrl / enemyIconUrl / uiUrl / t / tName / data 作为参数注入。
// 用法：node --experimental-loader ./tools/detailpanel-stub-loader.mjs tools/dump-choiceoverlay.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/choiceoverlay.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/choiceOverlay.js'), 'utf8');
const { richTextPlain } = await import('../reference/app/public/js/ui/richText.js');
const A = await import('../reference/app/public/js/ui/assetUrls.js');
const { t, tName } = await import('../reference/app/shared/i18n.js');
const { data, stubData } = await import('./stub-ui-detailpanel.mjs');

const grab = (name, key = 'function ' + name + '(') => {
  const at = SRC.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  // 跳过参数表（可能含解构的 `{}`），再找函数体的花括号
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
const bareLine = SRC.split('\n').find((l) => l.startsWith('const bare ='));
const M = new Function('data', 'richTextPlain', 'itemIconUrl', 'enemyIconUrl', 'uiUrl', 't', 'tName',
  [bareLine, grab('cardText'), grab('resolveSpCard'), grab('pickBusy'), grab('cardPickable'), grab('spTap'),
    grab('armedCard'), grab('spMarks')].join('\n') +
  '\nreturn { cardText, resolveSpCard, pickBusy, cardPickable, spTap, armedCard, spMarks };')(
  data, richTextPlain, A.itemIconUrl, A.enemyIconUrl, A.uiUrl, t, tName);

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return '[' + [...v.entries()].map(canon).join(',') + ']';
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const TABLES = {
  effects: {
    e1: { name: '效果一', descRaw: '富文本一', desc: '效果一说明', tier: 2, decoIconId: 'icon_team_buff' },
    e2: { name: '效果二', desc: '效果二说明', params: { enemy_id: 'enemy_x' }, enemyPrice: 30 },
    e3: { name: '地形', descRaw: '地形说明' },
  },
  items: {
    i1: { name: '道具一', descRaw: '道具富文本', desc: '道具说明', tier: 3 },
  },
  choices: {
    cards: {
      bounty: [{ effectId: 'e2', name: '悬赏名', desc: '悬赏说明', tier: 4, coin: 12, enemyKey: 'enemy_b' }],
      tactic: [{ effectId: 'e3', name: '战术名', kind: 'terrain', team: true }],
    },
    families: { bounty: { name: '悬赏决策', desc: '挑一张' } },
  },
};
const RAW = {
  effects: { e1: { descRaw: '富文本一' }, e3: { descRaw: '地形说明' } },
  items: { i1: { descRaw: '道具富文本' } },
};
stubData.tables = TABLES;
stubData.rawTables = RAW;
stubData.tables.assets = {
  items: { i1: { icon: '/i/i1.png' } }, enemies: { enemy_b: { icon: '/e/b.png' } },
  buffIcon: { icon_team_buff: '/b/team.png', icon_player_buff: '/b/player.png', icon_stage_buff: '/b/stage.png' },
};

const SPS = [
  {
    family: 'bounty', untimed: false,
    cards: [{ idx: 0, id: 'c1' }, { idx: 1, id: 'c2' }, { idx: 2, id: 'c3', soldOut: true }, { idx: 3, id: 'c4', takenBy: 'p2' }],
    order: ['p1', 'p2', 'p3'], turnPid: 'p2', pickOf: [['p1', 1]],
  },
  { family: 'tactic', cards: [{ idx: 0, id: 'c1' }], order: ['p1'], turnPid: 'p1', pickOf: [] },
  { family: null, cards: [], order: [], turnPid: null, pickOf: [] },
  { family: 'supply', cards: [{ idx: 0, id: 'c1' }], order: ['p9'], turnPid: 'p3', pickOf: [['p9', 0]] },
];
const jsSps = SPS.map((s) => ({ ...s, pickOf: new Map(s.pickOf) }));

const TEXTS = [
  [{ descRaw: '富文本一', desc: 'x' }, '富文本一', '富文本一'],
  [{ descRaw: '富文本一', desc: 'x' }, '本地一', '别的'],
  [{ desc: '明文' }, '富文本', '富文本'],
  [{ desc: '明文' }, '富文本', '另一个'],
  [{ desc: '明文' }, '', '富文本'],
  [{}, '', ''],
  [{}, null, null],
];
const RESOLVES = [
  [{ id: 'i1' }, 'bounty'],
  [{ id: 'e1', kind: 'item' }, 'tactic'],
  [{ id: 'e2' }, 'shop'],
  [{ id: 'e3' }, 'bounty'],
  [{ id: 'nope' }, 'bounty'],
  [{ effectId: 'e2' }, null],
  [{ id: 'i1', coin: 7, team: false, tier: 9 }, 'tactic'],
  [{}, 'supply'],
];
const BUSY = [[0, 0, 0, null], [0, 0, 1, null], [2, 0, 2, null], [3, 0, 3, null], [0, 3, 0, 'p1'], [1, 1, 0, 'p1'], [null, 0, 0, null]];
const PICKABLE = [
  [0, 0, 'p2', false, null], [0, 0, 'p1', false, null], [1, 0, 'p1', false, null],
  [1, 0, 'p9', false, null], [2, 0, 'p1', false, null], [0, 2, 'p2', false, null],
  [0, 3, 'p2', false, null], [0, 0, 'p2', false, 0], [0, 0, 'p1', true, null],
];
const TAPS = [[null, 1, true], [1, 1, true], [2, 1, true], [null, 1, false], [null, 1.5, true], [null, '1', true]];
const ARMED = [[0, 0, 'p2', false, null], [1, 0, 'p2', false, null], [2, 0, 'p2', false, null], [null, 0, 'p2', false, null], [0, 1, 'p1', false, null]];
const MARKS = [[0, false], [0, true], [1, false], [2, false], [3, false]];

const spAt = (i) => jsSps[i];
const cardAt = (spIdx, cardIdx) => spAt(spIdx).cards.find((c) => c.idx === cardIdx);

const outs = {
  text: TEXTS.map(([c, r, rr]) => M.cardText(c, r, rr)),
  resolve: RESOLVES.map(([c, f]) => M.resolveSpCard(c, f)),
  busy: BUSY.map(([b, sp, c, mine]) => M.pickBusy(b, cardAt(sp, c), mine)),
  pickable: PICKABLE.map(([sp, c, my, solo, b]) => M.cardPickable(spAt(sp), cardAt(sp, c), { myId: my, solo, busyIdx: b })),
  tap: TAPS.map(([a, i, p]) => M.spTap(a, i, p)),
  armed: ARMED.map(([a, sp, my, solo, b]) => M.armedCard(a, spAt(sp), { myId: my, solo, busyIdx: b })),
  marks: MARKS.map(([sp, solo]) => M.spMarks(spAt(sp), { solo })),
};

const checks = [{
  name: 'choiceoverlay',
  out: canon(outs),
  spec: { tables: TABLES, raw: RAW, sps: SPS, texts: TEXTS, resolves: RESOLVES, busy: BUSY, pickable: PICKABLE, taps: TAPS, armed: ARMED, marks: MARKS },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
