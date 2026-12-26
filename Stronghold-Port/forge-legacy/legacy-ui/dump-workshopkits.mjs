// tools/dump-workshopkits.mjs
//
// server/workshop.js `loadWorkshopKits` 里**动态 import 之前**的判据对拍：
// 哪些文件是 kit、两个键空间的空间判定、撞车 / 歧义 / 无目标 / 未声明覆盖、import 白名单复判、callBudget。
// workshop.js 顶层要建目录，不能 import；判据按源码逐字抄一份（import 白名单用 shared/kitImports.js 的真函数）。
// 用法：node tools/dump-workshopkits.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import path from 'node:path';
import { kitImportDeclarations, kitImportIssues } from '../reference/app/shared/kitImports.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/workshopkits.dump.json');
const WORKSHOP_DIR = '/w';
const byPackId = (a, b) => (a.id < b.id ? -1 : a.id > b.id ? 1 : 0);

// ---- 抄自 loadWorkshopKits（import 之前的部分） --------------------------------------------------------------------

function planKits(loaded, fs, knownIds, knownTokenIds) {
  const accepted = [];
  const errors = [];
  const owners = new Map();
  const tokenOwners = new Map();
  const budgets = new Map();
  const chessIds = knownIds ?? null;
  const tokenIds = knownTokenIds ?? null;
  const isChess = (id) => !!(chessIds && chessIds.has(id));
  const isToken = (id) => !!(tokenIds && tokenIds.has(id));
  const isAmbiguous = (id) => isChess(id) && isToken(id);
  const kitOwner = owners;
  const tokenKitOwner = tokenOwners;
  const chessKits = new Set();
  const tokenKits = new Set();
  for (const pack of ((loaded && loaded.packs) || []).slice().sort(byPackId)) {
    const kitDir = path.posix.join(pack.dir, 'kits');
    if (!fs.existsSync(kitDir)) continue;
    const budget = pack && pack.callBudget && Number.isInteger(pack.callBudget.max) ? pack.callBudget.max : null;
    if (budget !== null && !budgets.has(pack.id)) budgets.set(pack.id, budget);
    const ownChess = new Set(Object.keys((pack.files && pack.files.chess) || {}));
    const ownCharIds = new Set(Object.keys(pack.operators || {}));
    const ownTokens = new Set(Object.keys((pack.files && pack.files.tokens) || {}));
    const declared = new Set(Array.isArray(pack.overrides) ? pack.overrides : []);
    for (const name of fs.readdirSync(kitDir).sort()) {
      if (!name.endsWith('.js') || name.startsWith('_')) continue;
      const file = path.posix.join(kitDir, name);
      let st;
      try { st = fs.statSync(file); } catch { continue; }
      if (!st.isFile()) continue;
      const id = name.slice(0, -'.js'.length);
      const space = ownTokens.has(id) || (tokenIds && isToken(id))
        ? 'token'
        : (ownChess.has(id) || ownCharIds.has(id) || (chessIds && isChess(id)) ? 'chess' : (declared.has(`tokens:${id}`) ? 'token' : 'chess'));
      const ownerMap = space === 'token' ? tokenKitOwner : kitOwner;
      const spaceKits = space === 'token' ? tokenKits : chessKits;
      if (spaceKits.has(id)) {
        errors.push({ pack: pack.id, id, code: 'KIT_ID_COLLISION', definedBy: ownerMap.get(id),
          reason: `kit "${id}" is already defined by pack "${ownerMap.get(id)}" — two packs must not ship the same kit id; rename this file, or drop one of the two packs` });
        continue;
      }
      if (isAmbiguous(id)) {
        errors.push({ pack: pack.id, id, code: 'KIT_TARGET_AMBIGUOUS',
          reason: `"${id}" is both a chess id and a summon's token id, so the loader cannot tell which one this kit is for — it would be installed as the operator kit and the token would silently keep its own behaviour; rename the record, or let the two spaces keep different ids` });
        continue;
      }
      if ((chessIds || tokenIds)
        && !isChess(id) && !isToken(id) && !ownChess.has(id) && !ownCharIds.has(id) && !ownTokens.has(id)) {
        errors.push({ pack: pack.id, id, code: 'KIT_NO_TARGET',
          reason: 'no chess record and no summon carries this id, so the kit would never be used' });
        continue;
      }
      if (!ownChess.has(id) && !ownCharIds.has(id) && !ownTokens.has(id)
        && !declared.has(`chess:${id}`) && !declared.has(`tokens:${id}`)) {
        errors.push({ pack: pack.id, id, code: 'KIT_OFFICIAL_OVERRIDE_UNDECLARED',
          reason: `${isToken(id) ? 'a summon' : 'a chess record'} carries this id but this pack does not own it — replacing another pack's or an official kit requires "${isToken(id) ? 'tokens' : 'chess'}:${id}" in pack.json overrides` });
        continue;
      }
      const source = fs.readFileSync(file, 'utf8');
      const decls = kitImportDeclarations(source);
      const imports = kitImportIssues(source, decls);
      if (imports.length) {
        errors.push({ pack: pack.id, id, code: imports[0].code, reason: imports[0].reason });
        continue;
      }
      spaceKits.add(id);
      ownerMap.set(id, pack.id);
      accepted.push({ id, pack: pack.id, name, space, budget });
    }
  }
  return {
    accepted,
    errors,
    owners: Object.fromEntries(owners),
    tokenOwners: Object.fromEntries(tokenOwners),
    budgets: Object.fromEntries(budgets),
  };
}

// ---- 假文件系统 ----------------------------------------------------------------------------------------------------

const TREE = {
  '/w/a/kits': [{ name: 'c1.js', kind: 'f' }, { name: '_h.js', kind: 'f' }, { name: 'sub', kind: 'd' }, { name: 'notes.txt', kind: 'f' }],
  '/w/a/kits/sub': [{ name: 'x.js', kind: 'f' }],
  '/w/b/kits': [{ name: 'c1.js', kind: 'f' }],
  '/w/c/kits': [{ name: 'amb.js', kind: 'f' }],
  '/w/d/kits': [{ name: 'c1.js', kind: 'f' }],
  '/w/e/kits': [{ name: 'c1.js', kind: 'f' }],
  '/w/z': [{ name: 'pack.json', kind: 'f' }],
};

const SOURCES = {};

const makeFs = (tree, sources) => ({
  existsSync(p) { return Object.prototype.hasOwnProperty.call(tree, p); },
  readdirSync(p) { if (!tree[p]) throw new Error('ENOENT'); return tree[p].map((e) => e.name); },
  statSync(p) {
    for (const [dir, entries] of Object.entries(tree)) {
      for (const e of entries) {
        if (path.posix.join(dir, e.name) === p) return { isFile: () => e.kind === 'f', isDirectory: () => e.kind === 'd' };
      }
    }
    throw new Error('ENOENT');
  },
  readFileSync(p) {
    if (sources[p] !== undefined) return sources[p];
    return 'export default () => ({});';
  },
});

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const PACK = (id, over = {}) => ({ id, dir: `/w/${id}`, ...over });

const CASES = [
  { name: 'no-packs', loaded: {} },
  { name: 'no-kits-dir', loaded: { packs: [PACK('z')] } },
  { name: 'own-chess', loaded: { packs: [PACK('a', { files: { chess: { c1: {} } } })] } },
  { name: 'own-token', loaded: { packs: [PACK('a', { files: { tokens: { c1: {} } } })] } },
  { name: 'own-operators', loaded: { packs: [PACK('a', { operators: { c1: {} } })] } },
  { name: 'known-chess', loaded: { packs: [PACK('a')] }, known: ['c1'] },
  { name: 'known-token', loaded: { packs: [PACK('a')] }, knownToken: ['c1'] },
  { name: 'ambiguous', loaded: { packs: [PACK('c')] }, known: ['amb'], knownToken: ['amb'] },
  { name: 'collision', loaded: { packs: [PACK('b', { files: { chess: { c1: {} } } }), PACK('a', { files: { chess: { c1: {} } } })] } },
  { name: 'no-target', loaded: { packs: [PACK('a')] }, known: ['other'] },
  { name: 'official-undeclared', loaded: { packs: [PACK('a')] }, known: ['c1'] },
  { name: 'declared-chess', loaded: { packs: [PACK('a', { overrides: ['chess:c1'] })] }, known: ['c1'] },
  { name: 'declared-tokens', loaded: { packs: [PACK('a', { overrides: ['tokens:c1'] })] }, knownToken: ['c1'] },
  { name: 'budget', loaded: { packs: [PACK('a', { files: { chess: { c1: {} } }, callBudget: { max: 100 } })] } },
  { name: 'budget-not-integer', loaded: { packs: [PACK('a', { files: { chess: { c1: {} } }, callBudget: { max: 2.5 } })] } },
  { name: 'import-issue', loaded: { packs: [PACK('a', { files: { chess: { c1: {} } } })] }, sources: { '/w/a/kits/c1.js': "import x from 'left-pad';\nexport default () => ({});" } },
  { name: 'two-spaces-same-name', loaded: { packs: [PACK('a', { files: { chess: { c1: {} } } }), PACK('d', { files: { tokens: { c1: {} } } })] } },
];

// ---- 输出 ---------------------------------------------------------------------------------------------------------

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') {
    const buf = new ArrayBuffer(8), f = new Float64Array(buf), u = new BigUint64Array(buf);
    f[0] = v;
    return '0x' + u[0].toString(16).padStart(16, '0');
  }
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const out = CASES.map((c) => {
  const fs = makeFs(TREE, c.sources || SOURCES);
  return planKits(c.loaded, fs, c.known ? new Set(c.known) : null, c.knownToken ? new Set(c.knownToken) : null);
});

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [{ name: 'workshopkits', spec: { cases: CASES, tree: TREE }, out: canon(out) }],
}, null, 1));
console.log('wrote', OUT);
