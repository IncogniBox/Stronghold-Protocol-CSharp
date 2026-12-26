// tools/dump-loadoutsync.mjs
//
// public/js/ui/loadoutSync.js（0.4）读入口的对拍：canSendSettings / importedEntries / importedNotOwned。
// 函数体从 0.4 源码里截出，依赖用上游同版本模块（ui/loadoutModel.js、ui/ownershipModel.js、public/js/versions.js、
// shared/versions.js）。0.3.1 的档位面（LOADOUT_CLIENT_PHASES / setPrepLoadout / …）在 0.4 已删，不再对拍。
// 用法：SP_UPSTREAM_040=D:/Stronghold-Protocol/上游/v0.4.2 node tools/dump-loadoutsync.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname, join } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/loadoutsync.dump.json');
const UP = process.env.SP_UPSTREAM_040 || resolve(ROOT, 'reference/app');
const up = (rel) => join(UP, rel);

const SRC = readFileSync(up('public/js/ui/loadoutSync.js'), 'utf8');

const { DEFAULT_VERSION } = await import(pathToFileURL(up('shared/versions.js')).href);
const { needsContent, serverDefaultVersion } = await import(pathToFileURL(up('public/js/versions.js')).href);
const { entriesView, entriesToChar } = await import(pathToFileURL(up('public/js/ui/loadoutModel.js')).href);
const { notOwnedView } = await import(pathToFileURL(up('public/js/ui/ownershipModel.js')).href);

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
const arrowLine = (name) => {
  const line = SRC.split('\n').find((l) => l.startsWith('export const ' + name + ' =') || l.startsWith('const ' + name + ' ='));
  if (!line) throw new Error('missing ' + name);
  return line.replace(/^export /, '');
};

const body = [arrowLine('ownChessOf'), grab('canSendSettings'), grab('importedEntries'), grab('importedNotOwned')].join('\n');
const make = (sc) => new Function('shownCharMap', 'defaultCharMap', 'pageVersion', 'needsContent', 'serverDefaultVersion',
  'entriesView', 'entriesToChar', 'notOwnedView', 'DEFAULT_VERSION',
  body + '\nreturn { canSendSettings, importedEntries, importedNotOwned };')(
  () => sc.shown, () => sc.def, () => sc.version, needsContent, serverDefaultVersion,
  entriesView, entriesToChar, notOwnedView, DEFAULT_VERSION);

const mkMap = (m) => (m ? { toChar: new Map(m.toChar), toChess: new Map(m.toChess) } : null);

const SHOWN = {
  toChar: [['chess_a', 'char_a'], ['chess_b', 'char_b'], ['chess_c', 'char_c'], ['chess_c_hidden', 'char_c']],
  toChess: [['char_a', 'chess_a'], ['char_b', 'chess_b'], ['char_c', 'chess_c']],
};
const DEF = {
  toChar: [['chess_old_a', 'char_a'], ['chess_old_b', 'char_b'], ['chess_old_hidden', 'char_b']],
  toChess: [['char_a', 'chess_old_a'], ['char_b', 'chess_old_b']],
};

const scenarios = [
  { app: {}, content: { status: 'loading' }, contentId: 'c1' },
  { app: { room: { version: 'act3autochess@V3_1', content: { vanilla: false, cs: 'c1' } } },
    content: { status: 'ready', kind: 'version', version: 'act3autochess@V3_1', cs: 'c1' }, contentId: 'c1' },
  { app: { room: { version: 'act3autochess@V3_1', content: { vanilla: false, cs: 'c1' } } },
    content: { status: 'ready', kind: 'version', version: 'act3autochess@V3_1', cs: 'c2' }, contentId: 'c1' },
  { app: { room: { version: 'act3autochess@V3_1', content: { vanilla: false, cs: 'c1' } } },
    content: { status: 'ready', kind: 'version', version: 'act3autochess@V3_1', cs: 'c1' }, contentId: 'c9' },
  { app: { room: { content: { vanilla: false, cs: 'p1' } } },
    content: { status: 'ready', kind: 'plugins', cs: 'p1' }, contentId: 'p1' },
  { app: { room: { version: 'act3autochess@V3_1' } }, content: null, contentId: 'c1' },
  { app: { room: { version: 'act3autochess@V3_1' } }, content: { status: 'loading' }, contentId: 'c1' },
  { app: { versions: [{ id: 'act3autochess@V3_1', cs: 'v1', default: true }] },
    content: { status: 'ready', kind: 'version', version: 'act3autochess@V3_1', cs: 'v1' }, contentId: 'v1' },
  { app: { versions: [{ id: 'act3autochess@V3_1', cs: 'v1', default: true }] },
    content: { status: 'ready', kind: 'plugins', version: 'act3autochess@V3_1', cs: 'v1' }, contentId: 'v1' },
  { app: { versions: [{ id: 'act3autochess@V3_1', cs: 'v1', default: true }] },
    content: { status: 'ready', kind: 'version', version: 'act1autochess@V1_1', cs: 'v1' }, contentId: 'v1' },
  { app: { versions: [{ id: 'act2autochess', cs: 'v0', default: true }] },
    content: { status: 'ready', kind: 'version', version: 'act2autochess', cs: 'v0' }, contentId: null },
  { app: { versions: [{ id: 'act2autochess', cs: 'v0', default: true }] },
    content: { status: 'ready', kind: 'version', version: 'act2autochess', cs: 'v0' }, contentId: 'v0' },
  { app: {}, content: null, contentId: null },
  { app: { versions: [{ id: 'act1autochess', cs: 'a1' }] }, content: null, contentId: null },
  { app: { room: null }, content: { status: 'ready', kind: 'version', version: 'act2autochess', cs: 'v0' }, contentId: null },
  { app: { room: { content: { vanilla: true, cs: 'r1' } } },
    content: { status: 'ready', kind: 'plugins', cs: 'r1' }, contentId: 'r1' },
];

const cases = [
  { parsed: { byChar: { char_a: { module: 'mod_a' }, char_zz: { module: 'mod_z' } } }, shown: SHOWN, def: DEF, version: 'act3autochess@V3_1' },
  { parsed: { byChar: { char_a: { module: 'mod_a' } } }, shown: null, def: DEF, version: 'act3autochess@V3_1' },
  { parsed: { byChar: {} }, shown: SHOWN, def: DEF, version: 'act3autochess@V3_1' },
  { parsed: { entries: { chess_old_a: { module: 'mod_a' } } }, shown: SHOWN, def: DEF, version: 'act3autochess@V3_1' },
  { parsed: { entries: { chess_old_a: { module: 'mod_a' } } }, shown: SHOWN, def: DEF, version: DEFAULT_VERSION },
  { parsed: { entries: { chess_old_a: { module: 'mod_a' } } }, shown: SHOWN, def: null, version: 'act3autochess@V3_1' },
  { parsed: { entries: { chess_old_hidden: { module: 'mod_h' }, chess_old_b: { module: 'mod_b' } } }, shown: SHOWN, def: DEF, version: 'act3autochess@V3_1' },
  { parsed: { entries: { chess_old_b: { module: 'mod_b' }, chess_old_hidden: { module: 'mod_h' } } }, shown: SHOWN, def: DEF, version: 'act3autochess@V3_1' },
  { parsed: { entries: { chess_old_hidden: {} } }, shown: SHOWN, def: DEF, version: 'act3autochess@V3_1' },
  { parsed: { notOwnedChars: ['char_b', 'char_c', 'char_zz'] }, shown: SHOWN, def: DEF, version: 'act3autochess@V3_1' },
  { parsed: { notOwnedChars: [] }, shown: SHOWN, def: DEF, version: 'act3autochess@V3_1' },
  { parsed: { notOwned: ['chess_old_a', 'chess_old_hidden', 'chess_unknown'] }, shown: SHOWN, def: DEF, version: 'act3autochess@V3_1' },
  { parsed: { notOwned: ['chess_old_a', 'chess_old_hidden', 'chess_unknown'] }, shown: SHOWN, def: DEF, version: DEFAULT_VERSION },
  { parsed: { notOwned: ['chess_old_a', 'chess_unknown'] }, shown: SHOWN, def: null, version: 'act3autochess@V3_1' },
  { parsed: { notOwnedChars: ['char_a'] }, shown: null, def: DEF, version: 'act3autochess@V3_1' },
  { parsed: {}, shown: SHOWN, def: DEF, version: 'act3autochess@V3_1' },
];

// canSendSettings 的 `content` / `store` 在 0.4 是 store（内置 get()），这里包一层。
const cansend = scenarios.map((sc) => make({ shown: mkMap(sc.shown), def: mkMap(sc.def), version: sc.version })
  .canSendSettings({ store: { get: () => sc.app }, content: { get: () => sc.content }, contentId: () => sc.contentId }));

const imports = cases.map((c) => {
  const f = make({ shown: mkMap(c.shown), def: mkMap(c.def), version: c.version });
  return { entries: f.importedEntries(c.parsed, c.version), notOwned: f.importedNotOwned(c.parsed) };
});

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return JSON.stringify(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const checks = [
  { name: 'loadoutsync.cansend', spec: { scenarios }, out: canon(cansend) },
  { name: 'loadoutsync.imports', spec: { cases }, out: canon(imports) },
];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'cansend', canon(cansend).length, 'imports', canon(imports).length);
