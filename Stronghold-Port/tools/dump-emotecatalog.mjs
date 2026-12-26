// tools/dump-emotecatalog.mjs
//
// shared/constants.js 的表情目录（6 套组 × 6）与 ui/emotes.js 的取美术助手对拍：
// emoteInfo / EMOTE_THEME / EMOTE_LABEL / emoteArtGroup / emoteArtPath / emoteArtUrls / emoteArtUrl /
// emoteUiSprite / artManifestsPending / rememberTheme（依赖项全部注入）。
// 用法：node tools/dump-emotecatalog.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import {
  EMOTE_THEMES, EMOTE_CATALOG, EMOTES, EMOTE_THEME, EMOTE_LABEL,
  emoteInfo, emoteArtGroup, emoteArtPath,
} from '../reference/app/shared/constants.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/emotecatalog.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/emotes.js'), 'utf8');

const grab = (src, name) => {
  const key = 'function ' + name + '(';
  const at = src.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length - 1, depth = 0;
  for (; i < src.length; i++) {
    if (src[i] === '(') depth++;
    else if (src[i] === ')' && --depth === 0) { i++; break; }
  }
  const open = src.indexOf('{', i);
  let d2 = 0;
  for (let j = open; j < src.length; j++) {
    if (src[j] === '{') d2++;
    else if (src[j] === '}' && --d2 === 0) return src.slice(at, j + 1);
  }
  throw new Error('unbalanced ' + name);
};
const grabConst = (src, name) => {
  const at = src.indexOf('const ' + name + ' =');
  if (at < 0) throw new Error('missing ' + name);
  let i = at + ('const ' + name + ' =').length, depth = 0;
  for (; i < src.length; i++) {
    const ch = src[i];
    if (ch === '(' || ch === '{' || ch === '[') depth++;
    else if (ch === ')' || ch === '}' || ch === ']') depth--;
    else if (ch === ';' && depth === 0) break;
  }
  return src.slice(at, i + 1);
};

const artUrlsImpl = (group, pic) => pic === 'pic_sorry_battle'
  ? []
  : [pic === 'pic_distrust_battle' ? null : `local/${group}/${pic}`, `mirror/${group}/${pic}`];

const emoteArtUrls = new Function('emoteInfo', 'emoteArtGroup', 'artUrls',
  grab(SRC, 'emoteArtUrls') + '\nreturn emoteArtUrls;')(emoteInfo, emoteArtGroup, artUrlsImpl);
const emoteArtUrl = new Function('emoteArtUrls',
  grab(SRC, 'emoteArtUrl') + '\nreturn emoteArtUrl;')(emoteArtUrls);
const artManifestsPending = new Function('data',
  grabConst(SRC, 'artManifestsPending') + '\nreturn artManifestsPending;')({
  status: (n) => STATUS[n],
});
const emoteUiSprite = new Function('localAsset',
  grabConst(SRC, 'emoteUiSprite') + '\nreturn emoteUiSprite;')((g, n) => (n === 'nope' ? null : `/ui/battle/${n}.png`));

const prefs = {};
const savePref = (k, v) => { prefs[k] = v; };
const rememberTheme = new Function('EMOTE_THEMES', 'savePref', [
  grabConst(SRC, 'PREF_THEME'),
  grab(SRC, 'rememberTheme'),
  'return rememberTheme;',
].join('\n'))(EMOTE_THEMES, savePref);

let STATUS = { local: 'ready', assets: 'ready' };

const IDS = [
  null, '', 5, true, [], {},
  'nope', '__proto__', 'toString',
  'autochess_battle_happy', 'autochess_battle_sorry', 'slug_autochess_battle_distrust',
  'autochess_battle_fooldoctor_03', 'autochess_battle_foolwisdel_06',
];
const STATUSES = [
  ['ready', 'ready'], ['loading', 'ready'], ['idle', 'ready'], ['ready', 'loading'],
  ['ready', 'idle'], ['missing', 'error'], ['ready', 'missing'], ['loading', 'idle'],
];
const SAVES = ['emoticon_originium_slug', 'nope', null, 5, 'emoticon_autochess_basic_2', ''];
const SPRITES = ['emoji_btn', 'emoji_bkg', 'nope'];

const pendingOut = STATUSES.map(([local, assets]) => {
  STATUS = { local, assets };
  return artManifestsPending();
});
const saveOut = SAVES.map((id) => {
  for (const k of Object.keys(prefs)) delete prefs[k];
  rememberTheme(id);
  return prefs.emoteTheme === undefined ? null : prefs.emoteTheme;
});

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

const OUTS = {
  themes: EMOTE_THEMES,
  catalog: EMOTE_CATALOG,
  ids: EMOTES,
  info: IDS.map((id) => emoteInfo(id)),
  themeOf: IDS.map((id) => (typeof id === 'string' ? EMOTE_THEME[id] ?? null : null)),
  labelOf: IDS.map((id) => (typeof id === 'string' ? EMOTE_LABEL[id] ?? null : null)),
  groups: IDS.map((id) => emoteArtGroup(id)),
  paths: IDS.map((id) => emoteArtPath(id)),
  urls: IDS.map((id) => emoteArtUrls(id)),
  urlFirst: IDS.map((id) => emoteArtUrl(id)),
  pending: pendingOut,
  saves: saveOut,
  sprites: SPRITES.map((n) => emoteUiSprite(n)),
};

const checks = [{
  name: 'emotecatalog',
  spec: { ids: IDS, statuses: STATUSES, saves: SAVES, sprites: SPRITES },
  out: canon(OUTS),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(OUTS).length);
