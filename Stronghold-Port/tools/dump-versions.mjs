// tools/dump-versions.mjs
//
// 上游 0.4 `shared/versions.js` 的纯函数对拍：注册表 / versionById / versionSlug / versionOfData / officialModeId。
// 用法：node tools/dump-versions.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/versions.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const U = (p) => pathToFileURL(resolve(UP, p)).href;
const V = await import(U('shared/versions.js'));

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
const put = (name, value) => items.push({ name, want: canon(value) });

const config = readFileSync(resolve(ROOT, 'reference/app/data/config.json'), 'utf8');
const cfg = JSON.parse(config);

put('constants', { DEFAULT: V.DEFAULT_VERSION, LOBBY_DEFAULT: V.LOBBY_DEFAULT_VERSION });
put('table', V.VERSIONS.map((v) => ({
  id: v.id, season: v.season, family: v.family, label: v.label,
  roomModes: [...v.roomModes], dir: v.dir,
})));
for (const v of V.VERSIONS) {
  put('byId.' + v.id, V.versionById(v.id)?.id ?? null);
  put('slug.' + v.id, V.versionSlug(v));
}
put('byId.unknown', V.versionById('nope'));
put('byId.null', V.versionById(null));
put('byId.number', V.versionById(5));

const dataCases = [
  ['null', null],
  ['empty', {}],
  ['noconfig', { config: {} }],
  ['noversion', { config: { version: {} } }],
  ['act1', { config: { version: { id: 'act1autochess' } } }],
  ['sub', { config: { version: { id: 'act1autochess@V1_1' } } }],
  ['nonstring', { config: { version: { id: 5 } } }],
];
for (const [name, data] of dataCases) put('ofData.' + name, V.versionOfData(data));

const modeCases = [
  ['solo.FUNNY', 'solo', 'FUNNY'],
  ['solo.NORMAL', 'solo', 'NORMAL'],
  ['solo.HARD', 'solo', 'HARD'],
  ['solo.ABYSS', 'solo', 'ABYSS'],
  ['coop.HARD', 'coop', 'HARD'],
  ['solo.modeId', 'solo', 'mode_single_normal'],
  ['coop.modeId', 'coop', 'mode_multi_abyss'],
  ['solo.nonsense', 'solo', 'nonsense'],
  ['solo.number', 'solo', 123],
];
for (const [name, room, d] of modeCases) put('mode.' + name, V.officialModeId(cfg, room, d));

// 规程式天梯：一个难度多个 solo 模式
const ladder = {
  modes: {
    mode_single_funny: { type: 'SINGLE', difficulty: 'FUNNY', sortId: 0 },
    mode_single_n1: { type: 'SINGLE', difficulty: 'NORMAL', sortId: 2 },
    mode_single_n2: { type: 'SINGLE', difficulty: 'NORMAL', sortId: 1 },
    mode_multi_hard: { type: 'MULTI', difficulty: 'HARD', sortId: 0 },
    mode_multi_easy: { type: 'MULTI', difficulty: 'EASY' },
  },
};
for (const [name, room, d] of [
  ['NORMAL', 'solo', 'NORMAL'], ['HARD', 'solo', 'HARD'], ['FUNNY', 'solo', 'FUNNY'],
  ['coopHARD', 'coop', 'HARD'], ['coopEASY', 'coop', 'EASY'], ['coopABYSS', 'coop', 'ABYSS'],
]) put('ladder.' + name, V.officialModeId(ladder, room, d));

writeFileSync(OUT, JSON.stringify({ items, probes: [] }, null, 1));
console.log('versions: ' + items.length + ' items -> ' + OUT);
