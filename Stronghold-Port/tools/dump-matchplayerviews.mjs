// tools/dump-matchplayerviews.mjs
//
// server/match/player/views.js 的对拍（pieceView / effectsView / privateView）+ choices.js 的悬赏文本小助手。
// 用法：node tools/dump-matchplayerviews.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchplayerviews.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { PlayerViews } = await import('../reference/app/server/match/player/views.js');
const { PlayerRound } = await import('../reference/app/server/match/player/round.js');
const { PlayerBasics } = await import('../reference/app/server/match/player/basics.js');
const { PlayerPieces } = await import('../reference/app/server/match/player/pieces.js');
const { PlayerPlacement } = await import('../reference/app/server/match/player/placement.js');
const { PlayerEconomy } = await import('../reference/app/server/match/player/economy.js');
const { PlayerPrep } = await import('../reference/app/server/match/player/prep.js');
const { PlayerItems } = await import('../reference/app/server/match/player/items.js');
const B = await import('../reference/app/server/match/bondsMeta.js');
const C = await import('../reference/app/server/match/choices.js');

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
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const got = {};
const put = (name, value) => { got[name] = canon(value); };

const BONDS = { b1: { thresholds: [1] }, b2: { thresholds: [2] } };
const CHESS = {
  c1: { baseId: 'c1', charId: 'ch1', bonds: ['b1'], skills: [{ index: 1, isDefault: true }] },
  c2: { baseId: 'c2', charId: 'ch2', bonds: ['b2'] },
};
const ITEMS = {
  e1: { id: 'e1', itemType: 'EQUIP', params: { inherited_key: 'columbia' } },
  e2: { id: 'e2', itemType: 'EQUIP' },
};
const TOKENS = { tk: { name: 'TK' } };
const GD = {
  bondIds: ['b1', 'b2'], modeInactiveBonds: new Set(), modeId: 'official',
  bond: (id) => BONDS[id] ?? null, chess: (id) => CHESS[id], item: (id) => ITEMS[id], token: (id) => TOKENS[id],
  standIn: () => null, baseIdOf: (id) => id, isGolden: () => false,
  band: (id) => (id === 'band1' ? { effectId: 'effB', effectName: 'B', desc: 'D', iconId: 'iB', bandId: 'band1' } : null),
  effect: (id) => (id === 'eff1' ? { descRaw: '后续的<@ba.vdown>每场</>作战' } : null),
  income: () => 0, leftoverKeptBands: [], morphPairing: 'official',
  placeableTokens: () => [], maxShopLevel: 6, refreshPrice: 1, upgradeBase: () => 3,
  shopSlots: () => ({ chess: 3, item: 1 }),
  config: { version: { rules: {} } },
};

function copyProto(target, proto) {
  for (const k of Object.getOwnPropertyNames(proto)) {
    if (k === 'constructor') continue;
    const d = Object.getOwnPropertyDescriptor(proto, k);
    if (d.get || d.set) Object.defineProperty(target, k, d);
    else target[k] = proto[k];
  }
}

function makeViews() {
  const log = [];
  let uid = 0;
  const st = Object.create(PlayerViews.prototype);
  copyProto(st, PlayerRound.prototype);
  copyProto(st, PlayerBasics.prototype);
  copyProto(st, PlayerPieces.prototype);
  copyProto(st, PlayerPlacement.prototype);
  copyProto(st, PlayerEconomy.prototype);
  copyProto(st, PlayerPrep.prototype);
  copyProto(st, PlayerItems.prototype);
  Object.assign(st, {
    m: {
      phase: 'PREP', round: 3, gd: GD, players: new Map(), roomCode: 'R1',
      nextUid: () => ++uid,
      dispatch() {}, dispatchItem() {}, markPrivate() { log.push(['dirty']); }, toast() {},
      deployFieldOf: () => 'normal', deployMapFor: () => new Map(),
      prepMapChars: () => [{ x: 1 }],
      nextEnemiesFor: () => ['e1'],
      bossMateView: () => ({ playerId: 'p2' }),
    },
    gd: GD, playerId: 'p1', seat: 2, alive: true, ready: true, prepsEnded: 2,
    hand: new Array(10).fill(null), temp: new Array(5).fill(null), board: new Map(), _tempDue: new Map(),
    funds: 12, pendingFunds: 0, bandId: 'band1', lp: 30,
    stats: { dmgDealt: 2.5, kills: 3, leaks: 1, gold: 4, refreshes: 5, merges: 6, itemMerges: 7, fundsGained: 0, gainedChess: 0, buys: 0, sells: 0, itemsEquipped: 0 },
    round: { refreshes: 0, buys: 0, sells: 0, spent: 0, gainedChess: 0, arts: 0 },
    offers: [], bounties: [], effects: [], layers: {}, bonds: {}, bondCountBonus: {}, support: [], supportGranted: [],
    personalChoice: null, pendingLayerGains: null, removedBonds: null,
    shop: { level: 2, upgradePrice: 3, slots: [], frozen: false, freeRefreshes: 1 },
    loadout: { c1: { skill: 1, module: 'none' } }, ops: { ch1: { potential: 5, cultivate: 3 } },
    skins: { ch1: 'skinA' }, standIns: ['s1'], _standInSet: new Set(['s1']),
    diy: { slot1: { charId: 'x', skillIndex: 1, uniEquipId: 'm' } }, diyBanned: ['slot2'],
    deviceOverrides: {}, tileOverrides: {}, _deployMap: null, _deployField: undefined, _deployArea: -1, _legalityStale: false,
  });
  Object.defineProperty(st, 'tempEmpty', { get() { return this.temp.every((p) => !p); } });
  Object.defineProperty(st, 'deployCount', { get() { return [...this.board.values()].filter((p) => p.kind === 'chess').length; } });
  Object.defineProperty(st, 'deployCap', { get() { return 8; } });
  st.fieldRecord = (r) => r;
  st.skinFor = PlayerBasics.prototype.skinFor;
  st.diyPickOf = () => null;
  st.poolOf = () => ({ take(b, n) { return n; }, give() { return 0; }, left() { return 99; }, has() { return true; } });
  st.releaseItemStock = () => {};
  return { st, log };
}
const piece = (uid, kind, id, extra = {}) => ({ uid, kind, id, ...extra });

// ---- 悬赏文本小助手 --------------------------------------------------------------------------------------------------
{
  const multi = { multiRound: true, rounds: 99 };
  const plainCard = { rounds: 1 };
  put('bounty.text-rich', C.bountyText('接下来的<@ba.vdown>每场</>作战', multi));
  put('bounty.text-plain', C.bountyText('之后的每场作战', multi));
  put('bounty.text-other', C.bountyText('下场作战', multi));
  put('bounty.text-normal', C.bountyText('之后的每场作战', plainCard));
  put('bounty.text-empty', C.bountyText('', multi));
  put('bounty.battles', [C.bountyBattles(multi), C.bountyBattles({ rounds: 5 }), C.bountyBattles({})]);
  put('bounty.multi', [C.isMultiRoundBounty(multi), C.isMultiRoundBounty({ rounds: 90 }), C.isMultiRoundBounty({ rounds: 3 })]);
  const gdCard = { effect: () => ({ descRaw: '后续的<@ba.vdown>每场</>作战' }) };
  put('bounty.card', C.bountyCard(gdCard, { effectId: 'eff1', name: 'N', desc: '之后的每场作战', rounds: 99, multiRound: true,
    tier: 2, coin: 3, payout: 4, enemyKey: 'en', count: 2 }));
  put('bounty.cardPlain', C.bountyCard(GD, { effectId: 'eff1', name: 'N', desc: '', rounds: 2 }));
}

// ---- pieceView -------------------------------------------------------------------------------------------------------
{
  const { st } = makeViews();
  const p = piece(1, 'chess', 'c1', { items: [{ uid: 2, id: 'e1' }], meta: { data: { columbia: { items: ['a', 'b'] } } } });
  put('piece.chess', st.pieceView(p, [10, 4]));
  put('piece.plain', st.pieceView(piece(3, 'chess', 'c2')));
  put('piece.token', st.pieceView(piece(4, 'token', 'tk', { count: 0, ownerUid: 1 })));
  put('piece.item', st.pieceView(piece(5, 'item', 'e1', { meta: { data: { columbia: { items: ['x'] } } } })));
  put('piece.noInherit', st.pieceView(piece(6, 'chess', 'c1', { items: [{ uid: 7, id: 'e2' }], meta: { data: { other: { items: ['q'] } } } })));
}

// ---- effectsView -----------------------------------------------------------------------------------------------------
{
  const { st } = makeViews();
  st.effects = [
    { id: 'e1', name: '', desc: '', iconKind: '', iconId: '', counter: 0 },
    { id: 'e2', hidden: true },
    { id: 'e3', name: 'E3', desc: 'D3', iconKind: 'choice', iconId: 'i3', counter: 2 },
  ];
  st.bounties = [
    { id: 'b1', roundsLeft: 5, card: { effectId: 'eff1', name: '', desc: '', multiRound: true, rounds: 99 } },
    { id: 'b2', roundsLeft: 99, card: { effectId: 'zz', name: 'B2', desc: '之后每场作战' } },
    { id: 'b3', card: { name: 'B3', desc: '之后的每场作战' } },
  ];
  put('effects.view', st.effectsView());
}

// ---- privateView（悬赏型个人选择）-------------------------------------------------------------------------------------
{
  const { st } = makeViews();
  st.shop.slots = [
    { kind: 'chess', id: 'c1', basePrice: 2, sold: false, frozen: false, support: true },
    { kind: 'item', id: 'e1', basePrice: 1, sold: true, frozen: true },
    null,
  ];
  st.offers = [{ tier: 2, source: 'merge', label: '', slots: [
    { kind: 'chess', id: 'c1', price: 0, sold: false }, { kind: 'item', id: 'e1', price: 1, sold: true },
  ] }];
  st.hand[0] = piece(10, 'chess', 'c1', { items: [] });
  st.temp[0] = piece(11, 'token', 'tk', { count: 2, ownerUid: 10 });
  st.board.set('10,4', piece(10, 'chess', 'c1', { items: [], dir: 'UP' }));
  st.board.set('11,7', piece(12, 'token', 'tk', { count: 1, ownerUid: 10 }));
  st.bonds = { b1: { count: 1, active: true, tier: 1, layers: 2 } };
  st.pendingLayerGains = { b1: 1 };
  st.personalChoice = { id: 'pc1', round: 3, sourceItemId: 'item9', cards: [
    { effectId: 'eff1', name: 'Card', desc: '之后的每场作战', rounds: 99, multiRound: true, tier: 1, coin: 2, payout: 3, enemyKey: 'k', count: 1 },
  ] };
  put('private.bounty', st.privateView());
}

// ---- privateView（重构型个人选择 + 配对队友）-------------------------------------------------------------------------
{
  const { st } = makeViews();
  st.m.normalMateView = () => ({ playerId: 'p3' });
  st.hand[0] = piece(10, 'chess', 'c1');
  st.bonds = { b1: { count: 1, active: true, tier: 1, layers: 0 } };
  st.personalChoice = { id: 'pc2', round: 4, kind: 'recon', cards: [
    { id: 't1', name: '', desc: '' }, { id: 't2', name: 'T2', desc: 'D2' },
  ] };
  put('private.recon', st.privateView());
}

writeFileSync(OUT, JSON.stringify({ items: Object.keys(got).sort().map((name) => ({ name, want: got[name] })) }, null, 1));
console.log('wrote', OUT, Object.keys(got).length, 'items');
