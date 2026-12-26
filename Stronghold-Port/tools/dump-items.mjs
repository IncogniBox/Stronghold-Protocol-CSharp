// content/items/battle.js 的对拍基线：每件装备的战斗效果清单 / 属性贡献 / 安装与借用 / 两个行为场景。
// 用法：node tools/dump-items.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/items.dump.json');
const dir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dir, f), 'utf8'));
const data = {
  chess: read('chess.json'), enemies: read('enemies.json'), tokens: read('tokens.json'),
  stages: read('stages.json'), waves: read('waves.json'), backups: read('backups.json'),
  effects: read('effects.json'), bonds: read('bonds.json'), items: read('items.json'),
  garrisons: read('garrisons.json'), bands: read('bands.json'),
};

const origError = console.error;
console.error = () => {};
const { Battle } = await import('../reference/app/server/sim/Battle.js');
const ITEM = await import('../reference/app/server/sim/content/items/battle.js');
const SUPPORT = await import('../reference/app/server/sim/content/support/index.js');
console.error = origError;
const ds = new S.DataSource(data, null);
const stageId = Object.keys(data.stages).sort()[0];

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
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

const mkBattle = () => {
  const b = new Battle({
    data: ds, stageId, kind: 'normal', seed: 0, timeLimit: 0, autoFinish: false,
    players: [{ playerId: 'p1', dp: 99 }],
  });
  b.start();
  return b;
};
const allyDef = S.normalizeChess(data.chess['chess_char_3_01_a']);
const place = (b, r = 10, c = 4) => {
  const u = b._makeAlly(b.players[0], allyDef, 'op', r, c, { dir: 'RIGHT' });
  b._deploy(u, { initial: false });
  return u;
};
const itemIds = Object.keys(data.items);
const idOf = (key) => itemIds.find((i) => SUPPORT.itemKeyOf(i) === key) ?? null;

// ---- 效果清单 ----
{
  const out = {};
  for (const id of itemIds.slice().sort()) {
    const rec = data.items[id];
    out[id] = {
      effect: ITEM.hasBattleEffect(rec),
      key: SUPPORT.itemKeyOf(id),
    };
  }
  add('items.effects', out, {});
}

// ---- 安装：每件有战斗效果的装备装在一个干员身上 ----
{
  const out = {};
  for (const id of itemIds.slice().sort()) {
    const rec = data.items[id];
    if (!ITEM.hasBattleEffect(rec)) continue;
    const b = mkBattle();
    const u = place(b);
    const g = ITEM.installItem(b, u, id);
    out[id] = {
      grant: g ? { id: g.id, key: g.key, lent: g.lent } : null,
      grants: ITEM.itemGrants(b, u).map((x) => ({ id: x.id, key: x.key, lent: x.lent })),
      buffs: u.buffs.filter((x) => String(x.key).startsWith('item:')).map((x) => x.key).sort(),
    };
  }
  add('items.install', out, {});
}

// ---- 借用 ----
{
  const b = mkBattle();
  const from = place(b, 10, 4);
  const to = place(b, 10, 5);
  from.items = [idOf('chess_item_3_02_e'), idOf('chess_item_4_12_e'), idOf('chess_item_6_05_e')];
  const n = ITEM.lendItemEffects(b, from, to, { maxTier: 3, duration: 10 });
  add('items.lend', {
    n,
    grants: ITEM.itemGrants(b, to).map((x) => ({ id: x.id, key: x.key, lent: x.lent, until: x.until ?? null })),
  }, {});
}

// ---- 4_10 浓缩嗅盐：高血量时取消控制 ----
{
  const b = mkBattle();
  const u = place(b);
  ITEM.installItem(b, u, idOf('chess_item_4_10_e'));
  const out = {};
  for (const status of ['stun', 'freeze', 'cold', 'silence']) {
    const ctx = { target: u, status };
    b.emit('beforeStatus', ctx);
    out[status] = !!ctx.cancel;
  }
  add('items.salt', out, {});
}

// ---- 4_12 M3茧甲：击倒后立刻复活 ----
{
  const b = mkBattle();
  const u = place(b);
  ITEM.installItem(b, u, idOf('chess_item_4_12_e'));
  const seq0 = u.deploySeq;
  b.kill(u, null);
  add('items.revive', { alive: u.alive, bumped: u.deploySeq !== seq0, seq: u.deploySeq }, {});
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);

