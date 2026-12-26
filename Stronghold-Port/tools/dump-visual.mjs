// tools/dump-visual.mjs
//
// shared/plugins/visual.js 的对拍：常量 / 键 / getPath / readAssetOverlay / readPluginLock / attachSpineMeta /
// locateAssetPath / prepareVisualDoc / layVisualOps / applyOps / mergePluginOps / writesHashOf / visualHashOf / checkVisualDoc。
// 用法：node tools/dump-visual.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'visual.dump.json');
const V = await import('../reference/app/shared/plugins/visual.js');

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

const sha = (ch) => ch.repeat(64);

// ---- 常量 ---------------------------------------------------------------------------------------------
const constants = {
  VISUAL_HASH_VERSION: V.VISUAL_HASH_VERSION,
  VS_URL_DIGITS: V.VS_URL_DIGITS,
  FILE_URL_DIGITS: V.FILE_URL_DIGITS,
  PLUGIN_FILES_URL: V.PLUGIN_FILES_URL,
  VISUAL_SETS_URL: V.VISUAL_SETS_URL,
  VISUAL_DOC_FILE: V.VISUAL_DOC_FILE,
  LOCK_FILE: V.LOCK_FILE,
  LOCK_VERSION: V.LOCK_VERSION,
  VISUAL_LIMITS: V.VISUAL_LIMITS,
  LOCK_LIMITS: V.LOCK_LIMITS,
  ASSET_CONTAINERS: V.ASSET_CONTAINERS,
};

// ---- 键 / getPath -------------------------------------------------------------------------------------
const keyValues = [
  'a', 'A0', 'a_b', 'a.b', 'a/b', 'a-b', 'a@b', 'a#b', 'a+b', 'a b', '', 'x'.repeat(128), 'x'.repeat(129),
  '__proto__', 'constructor', 'prototype', 'a/__proto__', 'a//b', '/a', '0', '_',
];
const keys = keyValues.map((v) => ({ fn: 'asset', v, out: V.isAssetKey(v) }))
  .concat(keyValues.map((v) => ({ fn: 'skin', v, out: V.isSkinKey(v) })));
keys.push({ fn: 'asset', v: 5, out: V.isAssetKey(5) }, { fn: 'asset', v: null, out: V.isAssetKey(null) });
keys.push({ fn: 'skin', v: 5, out: V.isSkinKey(5) }, { fn: 'skin', v: null, out: V.isSkinKey(null) });

const tree = { a: { b: { c: 1 }, d: [1, 2] }, e: null };
const getPath = [
  [], ['a'], ['a', 'b'], ['a', 'b', 'c'], ['a', 'd'], ['a', 'd', '0'], ['e'], ['a', 'x'], ['x'], ['a', 'b', 'c', 'd'],
].map((path) => {
  const v = V.getPath(tree, path);
  return { path, found: v !== undefined, out: canon(v) };
});

// ---- readAssetOverlay ---------------------------------------------------------------------------------
const HAS = [
  'art/a.png', 'art/b.png', 'art/x.webp', 'art/s.skel', 'art/s.atlas', 'art/s.png',
  'art/deep/n.skel', 'art/deep/n.atlas', 'art/deep/n.png', 'aud/a.mp3', 'aud/b.ogg', 'aud/c.mp3', 'aud/d.ogg',
];

const vanilla = {
  chars: {
    char_112_siege: {
      avatar: 'old_avatar.png', avatarE2: 'old_avatar_e2.png', portrait: 'old_portrait.png',
      portraitE2: 'old_portrait_e2.png', illust: 'old_illust.png',
      spine: { front: { skel: 'old/f.skel', atlas: 'old/f.atlas' } },
      skins: { 'char_112_siege@1': { name: 'Old', group: 'G', avatar: 's.png' } },
    },
    char_102_texas: { avatar: 'texas.png' },
  },
  enemies: { e1: { icon: 'e1.png', spineLocal: { skel: 'e1.skel' } } },
  tokens: { t1: { avatar: 't1.png' } },
  audio: { bgm: { combat: { loop: 'combat.mp3', intro: 'intro.mp3' }, lobby: { loop: 'lobby.mp3' } } },
  prof: { icon: { k1: 'k1.png' } },
};

const manySkins = {};
for (let i = 0; i < 65; i++) manySkins['s' + i] = { name: 'N' + i };

const overlayCases = [
  { name: 'not object', assets: null },
  { name: 'array', assets: [] },
  { name: 'empty', assets: {} },
  { name: 'unknown sections', assets: { fonts: { a: 1 }, assets: {} } },
  { name: 'not object section', assets: { chars: 5 } },
  {
    name: 'chars images',
    assets: { chars: { char_102_texas: { avatar: 'art/a.png', avatarE2: 'art/b.png', portrait: 'art/x.webp' } } },
    has: HAS,
  },
  {
    name: 'chars missing file',
    assets: { chars: { char_102_texas: { avatar: 'art/missing.png' } } },
    has: HAS,
  },
  {
    name: 'bad ext',
    assets: { chars: { char_102_texas: { avatar: 'aud/a.mp3' } } },
    has: HAS,
  },
  {
    name: 'bad entry key',
    assets: { chars: { 'bad key': {} } },
  },
  {
    name: 'record not object',
    assets: { chars: { c1: 'x' } },
  },
  {
    name: 'chars unknown field + skins',
    assets: {
      chars: {
        char_102_texas: {
          avatar: 'art/a.png', nope: 'x', skins: {
            'char_102_texas@skin': { name: 'Skin', group: '', avatar: 'art/a.png' },
            'char_102_texas_epoque_7': { name: 'N', group: 'G' },
          },
        },
      },
    },
    has: HAS,
  },
  {
    name: 'skins max',
    assets: { chars: { char_102_texas: { skins: manySkins } } },
  },
  {
    name: 'skin bad key',
    assets: { chars: { char_102_texas: { skins: { 'bad/key': { name: 'N' }, '1ok': { name: 'N' } } } } },
  },
  {
    name: 'skin text lengths',
    assets: {
      chars: {
        char_102_texas: {
          skins: {
            s1: { name: '' },
            s2: { name: 'x'.repeat(64) },
            s3: { name: 'x'.repeat(65) },
            s4: { group: 'g'.repeat(64) },
            s5: { group: 'g'.repeat(65) },
            s6: { name: 5 },
            s7: { name: 'N', avatar: { ref: 'char_112_siege' } },
          },
        },
      },
    },
    vanilla,
  },
  {
    name: 'skin ref to skin',
    assets: { chars: { char_112_siege: { skins: { 'char_112_siege@1': { name: 'N', avatar: { ref: 'char_112_siege' } } } } } },
    vanilla,
  },
  {
    name: 'enemies icon + spine valid',
    assets: {
      enemies: {
        e2: { icon: 'art/a.png', spine: { skel: 'art/s.skel', atlas: 'art/s.atlas', textures: ['art/s.png'], pma: true } },
      },
    },
    has: HAS,
  },
  {
    name: 'enemies spine anims auto',
    assets: { enemies: { e2: { spine: { skel: 'art/s.skel', anims: 'auto', extra: 1 } } } },
    has: HAS,
  },
  {
    name: 'enemies spine manual anims',
    assets: { enemies: { e2: { spine: { skel: 'art/s.skel', animations: {} } } } },
    has: HAS,
  },
  {
    name: 'enemies spine atlas mismatch',
    assets: { enemies: { e2: { spine: { skel: 'art/s.skel', atlas: 'art/other.atlas' } } } },
    has: HAS,
  },
  {
    name: 'enemies spine textures outside',
    assets: { enemies: { e2: { spine: { skel: 'art/deep/n.skel', textures: ['art/a.png'] } } } },
    has: HAS,
  },
  {
    name: 'enemies spine default atlas and pages',
    assets: { enemies: { e2: { spine: { skel: 'art/deep/n.skel' } } } },
    has: HAS,
  },
  {
    name: 'enemies spine textures 65',
    assets: { enemies: { e2: { spine: { skel: 'art/s.skel', textures: Array.from({ length: 65 }, () => 'art/s.png') } } } },
    has: HAS,
  },
  {
    name: 'enemies spine pma string',
    assets: { enemies: { e2: { spine: { skel: 'art/s.skel', pma: 'yes' } } } },
    has: HAS,
  },
  {
    name: 'enemies spine skel not string',
    assets: { enemies: { e2: { spine: { skel: 5 } } } },
    has: HAS,
  },
  {
    name: 'tokens spine clear',
    assets: { tokens: { t1: { spine: { skel: 'art/s.skel' } } } },
    has: HAS,
  },
  {
    name: 'audio bgm tracks',
    assets: {
      audio: {
        bgm: {
          combat: { loop: 'aud/a.mp3', intro: 'aud/b.ogg' },
          boss: { loop: 'aud/c.mp3', extra: 1 },
          combatAlts: { loop: 'aud/d.ogg' },
        },
        bossBgm: { boss1: { loop: 'aud/a.mp3' } },
      },
    },
    has: HAS,
  },
  {
    name: 'audio bgm invalid track',
    assets: { audio: { bgm: { lobby: { intro: 'aud/a.mp3' }, prep: { loop: 'art/a.png' } } } },
    has: HAS,
  },
  {
    name: 'audio voice lists',
    assets: {
      audio: {
        voice: { hello: 'aud/a.mp3', hire: ['aud/a.mp3', 'aud/b.ogg'], bad: Array.from({ length: 17 }, () => 'aud/c.mp3') },
        voiceJp: { hello: ['aud/d.ogg'] },
        voiceEn: { hello: 'aud/a.mp3' },
        voiceKr: { hello: ['aud/a.mp3'] },
        voiceNative: { hello: 5 },
        sfx: { ui: 'aud/a.mp3', battle: { atk: 'aud/b.ogg' }, units: { u1: { attack: 'aud/c.mp3', skills: { 0: 'aud/d.ogg', 12: 'aud/a.mp3' }, attacks: { 1: 5 }, hits: { 3: 'aud/b.ogg' }, nope: 'aud/a.mp3' } } },
      },
    },
    has: HAS,
  },
  {
    name: 'audio voice bad keys',
    assets: { audio: { voice: { '1bad': 'aud/a.mp3', bad2: ['aud/a.mp3'] } } },
    has: HAS,
  },
  {
    name: 'image fields target',
    assets: { bonds: { b1: 'art/a.png' }, items: { i1: { ref: 'b1' } }, prof: { icon: { k1: 'art/b.png' }, other: { x: 'art/a.png' } }, ui: { u1: 'art/x.webp' } },
    has: HAS,
    vanilla,
  },
  {
    name: 'refs',
    assets: {
      chars: { char_102_texas: { avatar: { ref: 'char_112_siege' }, portrait: { ref: 'char_112_siege' } } },
      enemies: { e2: { icon: { ref: 'e1' } } },
    },
    has: HAS,
    vanilla,
  },
  {
    name: 'ref missing entry',
    assets: { chars: { char_102_texas: { avatar: { ref: 'nope' } } }, enemies: { e2: { spine: { ref: 'e1' } } } },
    has: HAS,
    vanilla,
  },
  {
    name: 'ref whole record',
    assets: { chars: { char_zzz: { ref: 'char_112_siege' } } },
    has: HAS,
    vanilla,
  },
  {
    name: 'ref plus fields',
    assets: { chars: { char_zzz: { ref: 'char_112_siege', portrait: 'art/a.png' } } },
    has: HAS,
    vanilla,
  },
  {
    name: 'ref bad key',
    assets: { chars: { char_102_texas: { avatar: { ref: 'bad key' } } } },
    has: HAS,
    vanilla,
  },
  {
    name: 'ref on string kind with extra',
    assets: { bonds: { b1: { ref: 'b1', x: 1 } } },
    has: HAS,
    vanilla,
  },
  {
    name: 'permissions empty',
    assets: { chars: { char_102_texas: { avatar: 'art/a.png' }, char_new: { ref: 'char_112_siege' } } },
    has: HAS,
    vanilla,
    permissions: [],
  },
  {
    name: 'permissions override only',
    assets: { chars: { char_102_texas: { avatar: 'art/a.png' }, char_new: { ref: 'char_112_siege' } } },
    has: HAS,
    vanilla,
    permissions: ['assets.override'],
  },
  {
    name: 'permissions add only',
    assets: { chars: { char_102_texas: { avatar: 'art/a.png' }, char_new: { ref: 'char_112_siege' } } },
    has: HAS,
    vanilla,
    permissions: ['assets.add'],
  },
  {
    name: 'ops limit shape',
    assets: { ui: { a: 'art/a.png', b: 'art/b.png', c: 'art/x.webp' } },
    has: HAS,
  },
  {
    name: 'depth containers',
    assets: {
      prof: { icon: { k1: 'art/a.png' }, large: { k2: 'art/b.png' } },
      audio: { bgm: { combat: { loop: 'aud/a.mp3' } }, sfx: { ui: 'aud/b.ogg' } },
    },
    has: HAS,
    vanilla,
    permissions: ['assets.override'],
  },
];

const overlays = overlayCases.map((c) => {
  const ctx = {};
  if (c.vanilla !== undefined) ctx.vanilla = c.vanilla;
  if (c.permissions !== undefined) ctx.permissions = c.permissions;
  if (c.has !== undefined) { const set = new Set(c.has); ctx.has = (rel) => set.has(rel); }
  return { name: c.name, assets: c.assets, vanilla: c.vanilla ?? null, permissions: c.permissions ?? null, has: c.has ?? null, out: canon(V.readAssetOverlay(c.assets, ctx)) };
});

// ---- readPluginLock / attachSpineMeta -----------------------------------------------------------------
const clipIdle = null;
const lockSpine = {
  sha256: sha('a'),
  anims: { idle: 'Idle', attack: { begin: 'B', loop: 'Attack', end: null }, skill: { begin: null, loop: 'S0', end: 'E', index: 0, idle: null }, skills: { 0: { loop: 'S0', index: 0 }, 1: { loop: 'S1', index: 1, idle: 'Idle' } } },
  animations: { Idle: 1.5, Attack: 2, S0: 0.5, S1: 0.25 },
  events: ['hit', 'end'],
  hits: { Attack: [0.5, 1], Idle: [] },
  bounds: { x: -10, y: 0, width: 20, height: 30 },
};
const goodLock = {
  lock: 1, id: 'aaa', version: '1.0.0', generator: 'x',
  files: { 'art/a.png': { sha256: sha('b'), bytes: 10 }, 'art/s.skel': { sha256: sha('a'), bytes: 20 } },
  spine: { 'art/s.skel': lockSpine },
};
const lockCases = [
  { name: 'good', raw: goodLock },
  { name: 'not object', raw: null },
  { name: 'lock version', raw: { ...goodLock, lock: '1' } },
  { name: 'files bad sha', raw: { lock: 1, files: { 'a.png': { sha256: 'zz', bytes: 1 } } } },
  { name: 'files bad bytes', raw: { lock: 1, files: { 'a.png': { sha256: sha('a'), bytes: -1 } } } },
  { name: 'files bad path', raw: { lock: 1, files: { '../a.png': { sha256: sha('a'), bytes: 1 } } } },
  { name: 'files forbidden segment', raw: { lock: 1, files: { 'a/__proto__.png': { sha256: sha('a'), bytes: 1 } } } },
  { name: 'spine bad path', raw: { lock: 1, spine: { 'a.txt': lockSpine } } },
  { name: 'spine missing idle', raw: { lock: 1, spine: { 'art/s.skel': { ...lockSpine, anims: { attack: { loop: 'Attack' } } } } } },
  { name: 'spine unknown role', raw: { lock: 1, spine: { 'art/s.skel': { ...lockSpine, anims: { idle: 'Idle', fly: null } } } } },
  { name: 'spine no animations', raw: { lock: 1, spine: { 'art/s.skel': { ...lockSpine, animations: {} } } } },
  { name: 'spine 257 animations', raw: { lock: 1, spine: { 'art/s.skel': { ...lockSpine, animations: Object.fromEntries(Array.from({ length: 257 }, (_, i) => ['A' + i, 1])) } } } },
  { name: 'spine bad duration', raw: { lock: 1, spine: { 'art/s.skel': { ...lockSpine, animations: { Idle: 601 } } } } },
  { name: 'spine long name', raw: { lock: 1, spine: { 'art/s.skel': { ...lockSpine, animations: { ['x'.repeat(65)]: 1 } } } } },
  { name: 'spine events 65', raw: { lock: 1, spine: { 'art/s.skel': { ...lockSpine, events: Array.from({ length: 65 }, () => 'e') } } } },
  { name: 'spine hit name unknown', raw: { lock: 1, spine: { 'art/s.skel': { ...lockSpine, hits: { Nope: [] } } } } },
  { name: 'spine hit value bad', raw: { lock: 1, spine: { 'art/s.skel': { ...lockSpine, hits: { Attack: [-1] } } } } },
  { name: 'spine bounds missing', raw: { lock: 1, spine: { 'art/s.skel': { ...lockSpine, bounds: undefined } } } },
  { name: 'spine bounds null', raw: { lock: 1, spine: { 'art/s.skel': { ...lockSpine, bounds: null } } } },
  { name: 'spine bounds too big', raw: { lock: 1, spine: { 'art/s.skel': { ...lockSpine, bounds: { x: 0, y: 0, width: 1e6 + 1, height: 1 } } } } },
  { name: 'spine skill index 10', raw: { lock: 1, spine: { 'art/s.skel': { ...lockSpine, anims: { idle: 'Idle', skills: { 0: { loop: 'S0', index: 10 } } } } } } },
  { name: 'spine skill bad key', raw: { lock: 1, spine: { 'art/s.skel': { ...lockSpine, anims: { idle: 'Idle', skills: { 10: { loop: 'S0', index: 0 } } } } } } },
  { name: 'spine clip via bad', raw: { lock: 1, spine: { 'art/s.skel': { ...lockSpine, anims: { idle: 'Idle', attack: { loop: 'Attack', via: 'x' } } } } } },
  { name: 'spine clip begin unknown', raw: { lock: 1, spine: { 'art/s.skel': { ...lockSpine, anims: { idle: 'Idle', attack: { loop: 'Attack', begin: 'Nope' } } } } } },
  { name: 'files not object', raw: { lock: 1, files: 5 } },
  { name: 'empty lock', raw: { lock: 1 } },
];
// JSON 里没有 undefined：把 bounds 缺失的键真正删掉
const lockRaw = (c) => {
  const raw = JSON.parse(JSON.stringify(c.raw ?? null));
  if (c.name === 'spine bounds missing' && raw && raw.spine && raw.spine['art/s.skel']) delete raw.spine['art/s.skel'].bounds;
  return raw;
};
const locks = lockCases.map((c) => ({ name: c.name, raw: lockRaw(c), out: canon(V.readPluginLock(lockRaw(c))) }));

const spineOp = { at: ['enemies', 'e2', 'spine'], spine: { skel: 'art/s.skel', atlas: 'art/s.atlas', textures: ['art/s.png'], pma: true } };
const attachCases = [
  { name: 'match', ops: [spineOp], raw: goodLock, sha: { 'art/s.skel': sha('a') } },
  { name: 'stale', ops: [spineOp], raw: goodLock, sha: { 'art/s.skel': sha('c') } },
  { name: 'missing', ops: [spineOp], raw: null, sha: {} },
  { name: 'non spine', ops: [{ at: ['chars', 'c', 'avatar'], file: 'art/a.png' }], raw: goodLock, sha: {} },
  { name: 'mixed', ops: [spineOp, { at: ['ui', 'u'], file: 'art/a.png' }], raw: goodLock, sha: { 'art/s.skel': sha('a') } },
];
const attach = attachCases.map((c) => {
  const lock = V.readPluginLock(c.raw).lock;
  return { name: c.name, ops: c.ops, raw: c.raw, sha: c.sha, out: canon(V.attachSpineMeta(c.ops, lock, (rel) => c.sha[rel] ?? null)) };
});

// ---- locateAssetPath ----------------------------------------------------------------------------------
const locatePaths = [
  ['chars', 'c1'], ['chars', 'c1', 'avatar'], ['chars', 'c1', 'spine'], ['chars', 'c1', 'spine', 'front'],
  ['chars', 'c1', 'skins'], ['chars', 'c1', 'skins', 's1'], ['chars', 'c1', 'skins', 's1', 'name'],
  ['chars', 'c1', 'skins', 'bad/key'], ['chars', 'c1', 'nope'], ['enemies', 'e1', 'spine'], ['tokens', 't1', 'avatar'],
  ['bonds', 'b1'], ['bonds', 'b1', 'x'], ['prof', 'icon'], ['prof', 'icon', 'k'], ['prof', 'nope'], ['nope'],
  ['chars'], ['chars', 'c1', 'avatar', 'x'], ['audio', 'bgm', 'combat'], ['audio', 'bgm', 'combat', 'loop'],
  ['audio', 'bgm', 'combatAlts'], ['audio', 'bgm', 'x'], ['audio', 'voice', 'hello'], ['audio', 'voice', '1bad'],
  ['audio', 'sfx', 'units', 'u1', 'attack'], ['audio', 'sfx', 'units', 'u1', 'skills', '0'],
  ['audio', 'sfx', 'units', 'u1', 'skills', '10'], ['audio', 'sfx', 'units', 'u1', 'skills', 'x'],
  ['prof', 'large', 'k'], ['audio', 'sfx', 'ui'],
  ['chars', '__proto__'], ['chars', 'c1', '__proto__'], 'chars', null, ['a', 'b', 'c', 'd', 'e', 'f', 'g', 'h', 'i'],
];
const locate = locatePaths.map((at) => ({ at, out: canon(V.locateAssetPath(at)) }));

// ---- prepareVisualDoc ---------------------------------------------------------------------------------
const filesTable = {
  'art/a.png': sha('1'), 'art/b.png': sha('2'), 'art/s.skel': sha('3'), 'art/s.atlas': sha('4'), 'art/s.png': sha('5'),
  'aud/a.mp3': sha('6'), 'aud/b.ogg': sha('7'),
};
const spineMeta = {
  anims: { idle: 'Idle' }, animations: { Idle: 1 }, events: [], hits: {}, bounds: null,
};
const docCases = [
  {
    name: 'files and text',
    doc: {
      visual: { overlays: [{ id: 'aaa', version: '1.0.0', files: filesTable }] },
      writes: [{ id: 'aaa', ops: [
        { at: ['chars', 'c1', 'avatar'], file: 'art/a.png' },
        { at: ['chars', 'c1', 'skins'], text: 'x' },
        { at: ['chars', 'c1', 'skins', 's1', 'group'], text: '' },
        { at: ['chars', 'c1', 'skins', 's1', 'name'], text: 'x'.repeat(65) },
        { at: ['audio', 'voice', 'hello'], files: ['aud/a.mp3', 'aud/b.ogg'] },
        { at: ['audio', 'voice', 'bad'], files: [] },
        { at: ['audio', 'bgm', 'combat'], track: { loop: 'aud/a.mp3', intro: 'aud/b.ogg' } },
        { at: ['audio', 'bgm', 'lobby'], track: { loop: 'aud/a.mp3' } },
        { at: ['audio', 'bgm', 'prep'], track: { loop: 'art/a.png' } },
        { at: ['enemies', 'e1', 'icon'], file: 'art/a.png' },
        { at: ['enemies', 'e1', 'icon'], file: 'aud/a.mp3' },
        { at: ['bonds', 'b1'], file: 'art/a.png' },
        { at: ['bonds', 'b1'], file: 'art/missing.png' },
        { at: ['bonds', 'b1'], file: 'aud/a.mp3' },
        { at: ['nope', 'x'], text: 'x' },
        { at: 5, file: 'art/a.png' },
        null,
      ] }],
    },
  },
  {
    name: 'refs and clears',
    doc: {
      visual: { overlays: [{ id: 'bbb', version: '2.0.0', files: filesTable }] },
      writes: [{ id: 'bbb', ops: [
        { at: ['enemies', 'e1', 'spine'], spine: { skel: 'art/s.skel', atlas: 'art/s.atlas', textures: ['art/s.png'], pma: true, meta: spineMeta } },
        { at: ['enemies', 'e1', 'spineLocal'], clear: true },
        { at: ['tokens', 't1', 'spineLocal'], clear: true },
        { at: ['enemies', 'e2', 'spine'], spine: { skel: 'art/s.skel' } },
        { at: ['enemies', 'e2', 'spineLocal'], clear: true },
        { at: ['chars', 'c1', 'avatar'], from: ['chars', 'c2', 'avatar'] },
        { at: ['chars', 'c1', 'avatar'], from: ['enemies', 'c2', 'avatar'] },
        { at: ['chars', 'c1', 'avatar'], from: ['chars', 'c2'] },
        { at: ['chars', 'c1', 'avatar'], file: 'art/a.png', extra: 1 },
        { at: ['chars', 'c1'], spine: { skel: 'art/s.skel', atlas: 'art/s.atlas', textures: ['art/a.png'] } },
        { at: ['chars', 'c1', 'spine'], spine: { skel: 'art/s.skel', atlas: 'art/s.atlas', textures: ['art/a.png'], meta: spineMeta } },
        { at: ['chars', 'c1', 'spine'], spine: { skel: 'art/s.skel', atlas: 'art/s.atlas', textures: ['art/s.png'] } },
      ] }],
    },
  },
  {
    name: 'duplicate writes and bad overlays',
    doc: {
      visual: { overlays: [null, 5, { id: 5, files: {} }, { id: 'ccc' }, { id: 'ccc', files: filesTable, version: '3' }] },
      writes: [{ id: 'ccc', ops: [{ at: ['ui', 'u1'], file: 'art/b.png' }] }, { id: 'ccc', ops: [] }],
    },
  },
  { name: 'not doc', doc: null },
  { name: 'no visual', doc: { writes: [] } },
  {
    name: 'url encoding',
    doc: {
      visual: { overlays: [{ id: 'aaa', version: '1', files: { 'art/a b.png': sha('8') } }] },
      writes: [{ id: 'aaa', ops: [{ at: ['ui', 'u1'], file: 'art/a b.png' }] }],
    },
  },
  {
    name: 'bad spine meta',
    doc: {
      visual: { overlays: [{ id: 'aaa', version: '1', files: filesTable }] },
      writes: [{ id: 'aaa', ops: [
        { at: ['enemies', 'e1', 'spine'], spine: { skel: 'art/s.skel', atlas: 'art/s.atlas', textures: ['art/s.png'], meta: {} } },
      ] }],
    },
  },
];
const projSet = (s) => ({
  ops: s.ops.map((o) => ('from' in o
    ? { at: o.at, from: o.from }
    : { at: o.at, value: o.value === undefined ? null : o.value, valueU: o.value === undefined, urls: o.urls, after: o.after ? o.after.at : null })),
  urls: [...s.urls], dropped: s.dropped, droppedCount: s.droppedCount,
});
const prepare = docCases.map((c) => ({ name: c.name, doc: c.doc, out: canon(projSet(V.prepareVisualDoc(c.doc))) }));

// ---- layVisualOps -------------------------------------------------------------------------------------
const baseManifest = {
  chars: { c1: { avatar: 'own.png', nested: { a: 1, b: 2 } }, c2: { avatar: 'c2.png' } },
  enemies: { e1: { icon: 'e1.png', spineLocal: { skel: 'e1.skel' } } },
};
const layCases = [
  {
    name: 'lay',
    docs: [
      { visual: { overlays: [{ id: 'aaa', version: '1', files: filesTable }] }, writes: [{ id: 'aaa', ops: [
        { at: ['chars', 'c1', 'avatar'], file: 'art/a.png' },
        { at: ['chars', 'c1', 'nested', 'a'], from: ['chars', 'c2', 'avatar'] },
        { at: ['chars', 'c1', 'nested', 'b'], from: ['chars', 'c9', 'avatar'] },
      ] }] },
      { visual: { overlays: [{ id: 'bbb', version: '1', files: filesTable }] }, writes: [{ id: 'bbb', ops: [
        { at: ['enemies', 'e1', 'spine'], spine: { skel: 'art/s.skel', atlas: 'art/s.atlas', textures: ['art/s.png'], meta: spineMeta } },
        { at: ['enemies', 'e1', 'spineLocal'], clear: true },
      ] }] },
    ],
    failed: null,
  },
  {
    name: 'lay failed urls',
    docs: [
      { visual: { overlays: [{ id: 'aaa', version: '1', files: filesTable }] }, writes: [{ id: 'aaa', ops: [
        { at: ['chars', 'c1', 'avatar'], file: 'art/a.png' },
      ] }] },
    ],
    failed: ['/p/aaa/' + sha('1').slice(0, 8) + '/art/a.png'],
  },
  {
    name: 'lay failed spine and clear',
    docs: [
      { visual: { overlays: [{ id: 'bbb', version: '1', files: filesTable }] }, writes: [{ id: 'bbb', ops: [
        { at: ['enemies', 'e1', 'spine'], spine: { skel: 'art/s.skel', atlas: 'art/s.atlas', textures: ['art/s.png'], meta: spineMeta } },
        { at: ['enemies', 'e1', 'spineLocal'], clear: true },
      ] }] },
    ],
    failed: [V.pluginFileUrl('bbb', V.modelHashOf(['art/s.skel', 'art/s.atlas', 'art/s.png'].map((r) => filesTable[r])).slice(0, 8), 'art/s.skel')],
  },
  {
    name: 'lay from null',
    base: { chars: { c1: { avatar: 'own.png' }, c2: { avatar: null } } },
    docs: [
      { visual: { overlays: [{ id: 'aaa', version: '1', files: filesTable }] }, writes: [{ id: 'aaa', ops: [
        { at: ['chars', 'c1', 'avatar'], from: ['chars', 'c2', 'avatar'] },
      ] }] },
    ],
    failed: null,
  },
];
const lay = layCases.map((c) => {
  const sets = c.docs.map((d) => V.prepareVisualDoc(d));
  const failed = c.failed ? new Set(c.failed) : null;
  const base = c.base ?? baseManifest;
  const out = V.layVisualOps(base, sets, { failed });
  return { name: c.name, base, docs: c.docs, failed: c.failed, out: canon({ manifest: out.manifest, dropped: out.dropped, baseAfter: base }) };
});

// ---- applyOps -----------------------------------------------------------------------------------------
const applyCases = [
  {
    name: 'writes',
    manifest: { a: { b: 1, keep: 2 }, list: [1, 2], x: 5 },
    ops: [
      { at: ['a', 'b'], value: 9 },
      { at: ['a', 'c'], value: { d: 1 } },
      { at: ['list'], value: { k: 1 } },
      { at: ['x'], del: true },
      { at: ['n', 'deep', 'er'], value: 1 },
      { at: ['n', 'deep', 'other'], value: 2 },
      { at: ['__proto__', 'x'], value: 1 },
      { at: ['a', 'b', 'c'], value: 1 },
      { at: [], value: 1 },
      { at: [1], value: 1 },
      null,
    ],
  },
  { name: 'not manifest', manifest: null, ops: [{ at: ['a'], value: 1 }] },
  { name: 'ops not list', manifest: { a: 1 }, ops: null },
  {
    name: 'overwrite object wholesale',
    manifest: { a: { b: { c: 1 } } },
    ops: [{ at: ['a', 'b'], value: 5 }, { at: ['a', 'b', 'c'], value: 2 }],
  },
];
const apply = applyCases.map((c) => {
  const ops = (c.ops ?? []).map((o) => (o == null ? null : (o.del ? { at: o.at } : { at: o.at, value: o.value })));
  return { name: c.name, manifest: c.manifest, ops: c.ops, out: canon(V.applyOps(c.manifest, ops)) };
});

// ---- mergePluginOps -----------------------------------------------------------------------------------
const many = [];
for (let i = 0; i < 40; i++) many.push({ at: ['ui', 'k' + i], file: 'art/a.png' });
const mergeCases = [
  {
    name: 'conflicts',
    plugins: [
      { id: 'a', ops: [{ at: ['chars', 'c1', 'avatar'], file: 'art/a.png' }, { at: ['chars', 'c1'], text: 'x' }] },
      { id: 'b', ops: [{ at: ['chars', 'c1', 'avatar'], file: 'art/b.png' }, { at: ['chars', 'c1', 'avatar'], implied: true, clear: true }] },
      { id: 'a', ops: [{ at: ['chars', 'c1', 'avatar'], file: 'art/a.png' }, { at: ['chars', 'c1', 'avatar'], file: 'art/a.png' }] },
    ],
  },
  {
    name: 'same plugin only',
    plugins: [{ id: 'a', ops: [{ at: ['x'], file: 'art/a.png' }, { at: ['x'], file: 'art/b.png' }] }],
  },
  {
    name: 'limit',
    plugins: [{ id: 'a', ops: many }, { id: 'b', ops: many }],
  },
  { name: 'empty', plugins: [] },
];
const merge = mergeCases.map((c) => ({ name: c.name, plugins: c.plugins, out: canon(V.mergePluginOps(c.plugins)) }));

// ---- 哈希与文档校验 ------------------------------------------------------------------------------------
const opsA = [{ at: ['chars', 'c1', 'avatar'], file: 'art/a.png' }];
const opsB = [{ at: ['ui', 'u1'], file: 'art/b.png' }];
const filesA = { 'art/a.png': sha('1') };
const filesB = { 'art/b.png': sha('2') };
const ovA = { id: 'aaa', version: '1.0.0', files: filesA, writes: V.writesHashOf(opsA) };
const ovB = { id: 'bbb', version: '2.0.0', files: filesB, writes: V.writesHashOf(opsB) };
const assetsHash = sha('d');
const parts = { assets: assetsHash, overlays: [ovA, ovB] };
const vs = V.visualHashOf(parts);
const goodDoc = {
  visual: { v: 2, vs, assets: assetsHash, overlays: [ovA, ovB] },
  writes: [{ id: 'aaa', ops: opsA }, { id: 'bbb', ops: opsB }],
};
const writeCases = [
  { name: 'ops', ops: opsA },
  { name: 'empty', ops: [] },
  { name: 'not list', ops: null },
  { name: 'text', ops: [{ at: ['chars', 'c1', 'skins'], text: 'x' }] },
  { name: 'numbers', ops: [{ at: ['a'], value: [1, 2.5, -0, true, null] }] },
];
const writes = writeCases.map((c) => ({ name: c.name, ops: c.ops, out: V.writesHashOf(c.ops) }));

const visualCases = [
  { name: 'good', parts },
  { name: 'no overlays', parts: { assets: assetsHash } },
  { name: 'weird overlays', parts: { assets: assetsHash, overlays: [{ id: 5, files: null }, {}] } },
];
const visual = visualCases.map((c) => ({ name: c.name, parts: c.parts, out: V.visualHashOf(c.parts) }));

const checkCases = [
  { name: 'good', doc: goodDoc, vs },
  { name: 'bad vs', doc: goodDoc, vs: 'zz' },
  { name: 'vs not hex', doc: goodDoc, vs: 'x'.repeat(64) },
  { name: 'doc null', doc: null, vs },
  { name: 'doc not object', doc: 5, vs },
  { name: 'no visual', doc: { writes: [] }, vs },
  { name: 'v wrong', doc: { ...goodDoc, visual: { ...goodDoc.visual, v: 1 } }, vs },
  { name: 'assets not string', doc: { ...goodDoc, visual: { ...goodDoc.visual, assets: 5 } }, vs },
  { name: 'overlays not list', doc: { ...goodDoc, visual: { ...goodDoc.visual, overlays: {} } }, vs },
  { name: 'names another', doc: { ...goodDoc, visual: { ...goodDoc.visual, vs: sha('e') } }, vs },
  { name: 'composition changed', doc: { ...goodDoc, visual: { ...goodDoc.visual, assets: sha('f') } }, vs },
  { name: 'overlay null', doc: { ...goodDoc, visual: { ...goodDoc.visual, overlays: [ovA, null] } }, vs },
  { name: 'duplicate writes', doc: { ...goodDoc, writes: [{ id: 'aaa', ops: opsA }, { id: 'aaa', ops: [] }] }, vs },
  { name: 'bad write entry', doc: { ...goodDoc, writes: [5] }, vs },
  { name: 'ops changed', doc: { ...goodDoc, writes: [{ id: 'aaa', ops: opsB }, { id: 'bbb', ops: opsB }] }, vs },
  { name: 'extra write', doc: { ...goodDoc, writes: [...goodDoc.writes, { id: 'ccc', ops: [] }] }, vs },
  { name: 'missing write', doc: { ...goodDoc, writes: [{ id: 'aaa', ops: opsA }] }, vs },
];
const check = checkCases.map((c) => ({ name: c.name, doc: c.doc, vs: c.vs, out: V.checkVisualDoc(c.doc, c.vs) }));

const spec = { constants, tree, keys, getPath, overlays, locks, attach, locate, prepare, lay, apply, merge, writes, visual, check };
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'visual', spec }] }, null, 1));
console.log('wrote', OUT,
  'overlays', overlays.length, 'locks', locks.length, 'attach', attach.length,
  'locate', locate.length, 'prepare', prepare.length, 'lay', lay.length,
  'apply', apply.length, 'merge', merge.length, 'check', check.length);
