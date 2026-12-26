// tools/dump-panelsession.mjs
//
// ui/extensions.js 的 `panelContext` 里 session 写口对拍：setName / setAvatar / setPref / getPref / setVoiceLang。
// extensions.js 不能 import（vendor preact / store / net），判据按源码逐字抄一份，store / identity / net / 设置库
// 全部以闭包注入（与 C# 侧的委托一一对应）。
// 用法：node tools/dump-panelsession.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { APPEARANCE_LIMITS, AVATAR_DATA_RE, AVATAR_PATH_RE } from '../reference/app/shared/protocol.js';
import { NAME_MAX_LEN, VOICE_LANGS } from '../reference/app/shared/constants.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelsession.dump.json');

// ---- 抄自 extensions.js / constants 的判据 ------------------------------------------------------------------------

const PREFS_MAX_KEY = 64;
const PREFS_MAX_VALUE = 512;
const VOICE_CHAR_ID_RE = /^char_[A-Za-z0-9_]{1,64}$/;
const CLIENT_SESSION_BAD_NAME = 'CLIENT_SESSION_BAD_NAME';
const CLIENT_SESSION_NAME_UNAVAILABLE = 'CLIENT_SESSION_NAME_UNAVAILABLE';
const CLIENT_SESSION_BAD_AVATAR = 'CLIENT_SESSION_BAD_AVATAR';
const CLIENT_SESSION_AVATAR_UNAVAILABLE = 'CLIENT_SESSION_AVATAR_UNAVAILABLE';

const sanitizeModAvatar = (rawSrc) => {
  if (rawSrc === null || rawSrc === undefined || rawSrc === '') return null;
  if (typeof rawSrc !== 'string') return '';
  const src = rawSrc.trim();
  if (!src) return null;
  if (src.length > APPEARANCE_LIMITS.avatar) return '';
  return AVATAR_DATA_RE.test(src) || AVATAR_PATH_RE.test(src) ? src : '';
};

const sanitizeModName = (rawName) => String(rawName ?? '').replace(/[\u0000-\u001f\u007f-\u009f]/g, '').trim().slice(0, NAME_MAX_LEN);

function setName(refused, rec, rawName, boundaryReady, commit) {
  const name = sanitizeModName(rawName);
  if (!name) {
    refused.push({ code: CLIENT_SESSION_BAD_NAME, detail: `panel "${rec.key}" setName(...) — the name is empty after stripping control codes and surrounding spaces (the same rule the title screen applies)` });
    return false;
  }
  if (!boundaryReady) {
    refused.push({ code: CLIENT_SESSION_NAME_UNAVAILABLE, detail: `panel "${rec.key}" setName(...) — the session boundary is unavailable on this page (no identity store / no net.setName), so the write is refused by name instead of silently doing nothing` });
    return false;
  }
  commit(name);
  return true;
}

function setAvatar(refused, rec, rawSrc, hasStoreSet, store, validate, net) {
  const src = sanitizeModAvatar(rawSrc);
  if (src === '') {
    refused.push({ code: CLIENT_SESSION_BAD_AVATAR, detail: `panel "${rec.key}" setAvatar(...) — the value must be a data:image/…;base64,… URL or a root-relative path of at most ${APPEARANCE_LIMITS.avatar} characters (null or "" clears it)` });
    return false;
  }
  if (!hasStoreSet) {
    refused.push({ code: CLIENT_SESSION_AVATAR_UNAVAILABLE, detail: `panel "${rec.key}" setAvatar(...) — this page's store has no set(), so the write is refused by name instead of silently doing nothing` });
    return false;
  }
  store.set(src);
  store.savePref('meAvatar', src);
  const payload = { avatar: { avatar: src } };
  if (!validate({ t: 'room.appearance', ...payload }) && net && typeof net.send === 'function') net.send('room.appearance', payload);
  return true;
}

function setPref(refused, rec, key, value, write) {
  if (typeof key !== 'string' || !key || key.length > PREFS_MAX_KEY) {
    refused.push({ code: 'CLIENT_PREF_BAD_KEY', detail: `panel "${rec.key}" setPref("${String(key).slice(0, 40)}") — the key must be a non-empty string of at most ${PREFS_MAX_KEY} characters` });
    return false;
  }
  const ok = value === null || ['string', 'number', 'boolean'].includes(typeof value);
  if (!ok) {
    refused.push({ code: 'CLIENT_PREF_BAD_VALUE', detail: `panel "${rec.key}" setPref("${key}", ${typeof value}) — the value must be a string, number, boolean or null (serialise anything larger yourself)` });
    return false;
  }
  if (typeof value === 'string' && value.length > PREFS_MAX_VALUE) {
    refused.push({ code: 'CLIENT_PREF_BAD_VALUE', detail: `panel "${rec.key}" setPref("${key}") — a string value of at most ${PREFS_MAX_VALUE} characters` });
    return false;
  }
  write(`${rec.pack}/${key}`, value);
  return true;
}

function getPref(prefs, rec, key, dflt = null) {
  if (typeof key !== 'string' || !key) return dflt;
  const v = prefs.has(`${rec.pack}/${key}`) ? prefs.get(`${rec.pack}/${key}`) : undefined;
  return v === undefined ? dflt : v;
}

function setVoiceLang(refused, rec, charId, lang, settingsApi) {
  if (typeof charId !== 'string' || !VOICE_CHAR_ID_RE.test(charId)) {
    refused.push({ code: 'CLIENT_VOICE_BAD_CHAR', detail: `panel "${rec.key}" setVoiceLang(${JSON.stringify(typeof charId === 'string' ? charId.slice(0, 40) : charId)}, …) — an operator id must be "char_" + 1..64 of A-Za-z0-9_ (the same shape a per-operator voice-override key may have)` });
    return false;
  }
  const clear = lang === '' || lang === null;
  if (!clear && !VOICE_LANGS.includes(lang)) {
    refused.push({ code: 'CLIENT_VOICE_BAD_LANG', detail: `panel "${rec.key}" setVoiceLang("${charId}", ${JSON.stringify(lang)}) — the dub must be one of ${VOICE_LANGS.join(', ')}, or "" / null to clear this operator's override. That is the whole list: a panel cannot invent a dub, and an omitted argument is not a clear (write "" instead)` });
    return false;
  }
  if (!settingsApi || typeof settingsApi.setVoiceLang !== 'function') {
    refused.push({ code: 'CLIENT_VOICE_NO_SETTINGS', detail: `panel "${rec.key}" setVoiceLang("${charId}", …) — this page injected no settings store, so the write is refused by name instead of silently doing nothing` });
    return false;
  }
  let ok;
  try { ok = settingsApi.setVoiceLang(charId, clear ? '' : lang) === true; } catch (err) {
    refused.push({ code: 'CLIENT_VOICE_WRITE_FAILED', detail: `panel "${rec.key}" setVoiceLang("${charId}") threw in the settings store: ${err && err.message ? err.message : String(err)}` });
    return false;
  }
  if (!ok) {
    refused.push({ code: 'CLIENT_VOICE_REFUSED', detail: `panel "${rec.key}" setVoiceLang("${charId}", ${JSON.stringify(lang)}) was refused by the settings store (the per-operator override table has a size limit of its own; nothing was written)` });
    return false;
  }
  return true;
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const REC = { key: 'p/a', pack: 'p', id: 'a' };

const NAMES = [[null, true], ['', true], ['   ', true], ['a\u0000b', true], ['\ufeff x \ufeff', true], [5, true],
  ['名字', true], ['x'.repeat(30), true], ['ok', false], [null, false]];
const AVATARS = [[null, true, false], ['', true, false], ['   ', true, false], ['data:image/png;base64,AAAA', true, false],
  ['https://example.com/a.png', true, false], ['/avatars/a.png', true, false], [5, true, false],
  ['x'.repeat(APPEARANCE_LIMITS.avatar + 1), true, false], ['data:image/png;base64,AAAA', false, false],
  ['data:image/png;base64,AAAA', true, true]];
const PREFS = [['k', 'v'], ['k', 5], ['k', true], ['k', null], ['', 'v'], [5, 'v'], [null, 'v'],
  ['x'.repeat(65), 1], ['y'.repeat(64), 1], ['k', {}], ['k', []], ['k', 'z'.repeat(513)]];
const GETS = [['k', 'd'], ['nope', 'd'], ['', 'd'], [5, 'd'], [null, 'd'], ['k', null]];
const VOICES = [
  ['char_a', 'cn', true, true], ['char_a', 'jp', true, true], ['char_a', 'xx', true, true],
  ['char_a', '', true, true], ['char_a', null, true, true], ['char_a', 5, true, true],
  ['char_', 'cn', true, true], ['Char_a', 'cn', true, true], ['char_' + 'x'.repeat(65), 'cn', true, true],
  [5, 'cn', true, true], [null, 'cn', true, true],
  ['char_a', 'cn', false, true], ['char_a', 'cn', true, false],
];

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

const nameOut = NAMES.map(([raw, ready]) => {
  const refused = [];
  let committed = null;
  const ok = setName(refused, REC, raw, ready, (n) => { committed = n; });
  return { ok, refused, committed };
});

const avatarOut = AVATARS.map(([raw, hasSet, bad]) => {
  const refused = [];
  const effects = { avatar: null, saved: null, sent: null };
  const store = { set: (v) => { effects.avatar = v; }, savePref: (k, v) => { effects.saved = [k, v]; } };
  const net = { send: (t, p) => { effects.sent = [t, p]; } };
  const ok = setAvatar(refused, REC, raw, hasSet, store, () => bad, net);
  return { ok, refused, effects };
});

const prefOut = PREFS.map(([key, value]) => {
  const refused = [];
  let written = null;
  const ok = setPref(refused, REC, key, value, (k, v) => { written = [k, v]; });
  return { ok, refused, written };
});

const prefsMap = new Map([['p/k', 'v'], ['p/0', 1]]);
const getOut = GETS.map(([key, dflt]) => getPref(prefsMap, REC, key, dflt));

const voiceOut = VOICES.map(([charId, lang, hasSettings, result]) => {
  const refused = [];
  let called = null;
  const api = hasSettings ? { setVoiceLang: (c, l) => { called = [c, l]; return result; } } : null;
  const ok = setVoiceLang(refused, REC, charId, lang, api);
  return { ok, refused, called };
});

const out = { names: nameOut, avatars: avatarOut, prefs: prefOut, gets: getOut, voices: voiceOut };
const spec = { names: NAMES, avatars: AVATARS, prefs: PREFS, gets: GETS, voices: VOICES };
const checks = [{ name: 'panelsession', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
