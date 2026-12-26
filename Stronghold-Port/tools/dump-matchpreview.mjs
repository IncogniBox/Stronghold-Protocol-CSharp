// tools/dump-matchpreview.mjs
//
// server/match/preview.js 的 previewContext + dataView 对拍（第 626 批）：
// 受限 meta 上下文（只放行读 API，其余函数一律 no-op；gd 换成克隆代理，data 读 gd.raw）。
// 用法：node tools/dump-matchpreview.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchpreviewcontext.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { previewContext } = await import('../reference/app/server/match/preview.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const data = {
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'), garrisons: read('garrisons.json'),
};
const gd = new GameData(data, 'mode_multi_hard');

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
  if (v instanceof Map) return canon(Object.fromEntries(v));
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const items = [];
const probes = [];
const put = (name, value) => { items.push({ name, want: canon(value) }); probes.push({ name }); };

const fundsSrc = { cash: 5 };
const tmObj = { from: 'teammates', n: 0 };
const plObj = { from: 'player' };
const never = () => { throw new Error('preview leaked a mutation API'); };
const teammates = () => tmObj;
const player = (id) => (id === 'p0' ? plObj : null);

const ctx = {
  hook: 'onBattleStart', source: { kind: 'band', key: 'b1' }, playerId: 'p0', seat: 0, name: 'P',
  round: 7, phase: 'PREP', modeId: 'mode_multi_hard', difficulty: 'HARD', isSolo: false, isCoop: true,
  data: data, gd, rng: { tag: 'live-rng' },
  funds: () => fundsSrc,
  bond: (id) => gd.bond(id),
  stats: () => ({ a: 1 }),
  board: () => [{ r: 1, c: 2 }],
  setCounter: never,
  addFunds: never,
  futureApi: never,
  plainObj: { nested: { x: 1 } },
  plainArr: [1, 2, 3],
  teammates: never,
  player: never,
};
const state = { data: new Map(), rng: { tag: 'preview-rng' } };
const out = previewContext(ctx, state, { teammates, player });
const view = out.gd;

// ---- 键面 / 类型 ------------------------------------------------------------------------------
put('keys', Object.keys(out).slice().sort());
{
  const types = {};
  for (const k of Object.keys(out).sort()) types[k] = typeof out[k];
  put('types', types);
}

// ---- 读 API 的返回值按调用克隆 -----------------------------------------------------------------
{
  const f1 = out.funds();
  const before = f1.cash;
  f1.cash = 99;
  const f2 = out.funds();
  put('funds', { before, srcAfter: fundsSrc.cash, second: f2.cash, sameRef: f1 === f2 });
}
{
  const b1 = out.bond('yanShip');
  const name = b1.name;
  b1.name = 'X';
  const b2 = out.bond('yanShip');
  put('bond', { name, liveName: gd.bond('yanShip').name, second: b2.name, sameRef: b1 === b2 });
}

// ---- 非读函数一律 no-op（连未知 / 未来的写口） -------------------------------------------------
put('noop', {
  isFn: typeof out.setCounter === 'function',
  ret: out.setCounter('k', 1) === undefined,
  isFn2: typeof out.addFunds === 'function',
  ret2: out.addFunds(5) === undefined,
  isFn3: typeof out.futureApi === 'function',
  ret3: out.futureApi('x') === undefined,
});

// ---- 非函数成员按值克隆（改副本不碰原 ctx） ---------------------------------------------------
{
  const o1 = out.plainObj;
  const arr = out.plainArr;
  const before = { nested: o1.nested.x, len: arr.length };
  o1.nested.x = 9;
  arr.push(4);
  put('plain', {
    before, ctxNested: ctx.plainObj.nested.x, ctxLen: ctx.plainArr.length,
    outNested: out.plainObj.nested.x, outLen: out.plainArr.length, sameObj: out.plainObj === ctx.plainObj,
  });
}

// ---- gd 代理：身份与 state.data 缓存 ------------------------------------------------------------
put('view', {
  sameAsState: view === state.data.get(gd),
  notGd: view !== gd,
  chessFn: typeof view.chess,
  chessFnStable: view.chess === view.chess,
});

// ---- gd 代理：数据查询 --------------------------------------------------------------------------
put('lookups', {
  chess: view.chess('chess_char_1_01_a').name,
  bond: view.bond('yanShip').name,
  item: view.item('chess_item_1_01_e_a').name,
  refreshPrice: view.refreshPrice,
  maxShopLevel: view.maxShopLevel,
  isSolo: view.isSolo,
  difficulty: view.difficulty,
  missing: view.chess('no_such_chess') === null,
});

// ---- gd 代理：隐藏原型 / 下划线成员 / 未知键 ---------------------------------------------------
put('hidden', {
  constructor: view.constructor === undefined,
  standIns: view._standIns === undefined,
  bandBonds: view._bandBonds === undefined,
  unknown: view.notAKey === undefined,
});

// ---- gd 代理：每次 get 的克隆隔离 ---------------------------------------------------------------
{
  const rec = view.chess('chess_char_1_01_a');
  const name0 = rec.name;
  rec.name = 'MUT';
  put('clone', { name0, again: view.chess('chess_char_1_01_a').name, live: gd.chess('chess_char_1_01_a').name });
}

// ---- gd 代理：set / defineProperty / deleteProperty / setPrototypeOf 的 trap 返回值 -------------
{
  const setRet = Reflect.set(view, 'chess', 1);
  const setValue = typeof view.chess;
  put('traps', {
    set: setRet, setValue,
    define: Reflect.defineProperty(view, 'newKey', { value: 1 }),
    del: Reflect.deleteProperty(view, 'chess'),
    proto: Reflect.setPrototypeOf(view, {}),
    afterDelete: typeof view.chess,
    newKey: view.newKey === undefined,
  });
}

// ---- rng / teammates / player 的接线 ------------------------------------------------------------
put('wiring', {
  rng: out.rng === state.rng,
  teammateFn: out.teammates === teammates,
  playerFn: out.player === player,
  tm: out.teammates() === tmObj,
  pl: out.player('p0') === plObj,
  plNull: out.player('p1') === null,
});

// ---- data 读 gd.raw 的那份克隆 ------------------------------------------------------------------
{
  const d = out.data;
  const nameBefore = d.chess['chess_char_1_01_a'].name;
  d.chess['chess_char_1_01_a'].name = 'MUT2';
  put('data', {
    isRaw: d === out.gd.raw,
    notLiveRaw: d !== gd.raw,
    nameBefore,
    liveName: gd.raw.chess['chess_char_1_01_a'].name,
    viewName: out.gd.raw.chess['chess_char_1_01_a'].name,
    tableKeys: Object.keys(d).sort(),
  });
}

// ---- 同一 state 的第二次 preview 复用同一份视图 -------------------------------------------------
{
  const out2 = previewContext(ctx, state, { teammates, player });
  put('second', {
    sameView: out2.gd === out.gd,
    sameData: out2.data === out.data,
    sameKeyCount: Object.keys(out2).length === Object.keys(out).length,
  });
}

// ---- gd 的钱 / 阶级读（顺带确认数据层的转发） ---------------------------------------------------
put('more', {
  income3: view.income(3),
  chessPrice: view.chessPrice('chess_char_1_01_a'),
  tierOf: view.tierOf('chess_char_1_01_a'),
  bandCount: view.bandIds().length,
});

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchpreviewcontext: ' + items.length + ' items -> ' + OUT);
