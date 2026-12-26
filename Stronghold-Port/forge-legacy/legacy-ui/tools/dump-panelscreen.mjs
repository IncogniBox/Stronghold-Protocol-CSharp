// tools/dump-panelscreen.mjs
//
// ui/extensions.js 的整屏三面对拍：screenActions.request / enter、screenUi.render / clear。
// extensions.js 不能 import，判据按源码逐字抄一份，路由 / 活跃态 / 宿主 / 渲染器 / 请求口全部以闭包注入。
// 用法：node tools/dump-panelscreen.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { C2S } from '../reference/app/shared/protocol.js';
import { NAME_MAX_LEN } from '../reference/app/shared/constants.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelscreen.dump.json');

// ---- 抄自 extensions.js 的判据 ------------------------------------------------------------------------------------

const SCREEN_PRIVATE_KEYS = new Set(['token', 'accesstoken', 'refreshtoken', 'sessiontoken', 'playertoken',
  'auth', 'authorization', 'password', 'secret', 'credential', 'credentials', 'csrf', 'csrftoken']);
const isPlainObj = (v) => !!v && typeof v === 'object' && !Array.isArray(v);
const sanitizeModName = (rawName) => String(rawName ?? '').replace(/[\u0000-\u001f\u007f-\u009f]/g, '').trim().slice(0, NAME_MAX_LEN);

function makeActions(refused, rec, activeScreen, currentRoute, net, validateC2S, boundaryReady, commit) {
  const reject = (code, detail) => {
    refused.push({ code, detail: `screen "${rec.key}" ${detail}` });
    return { reject: code };
  };
  return {
    request(type, fields = {}) {
      if (!activeScreen || activeScreen.rec.key !== rec.key || activeScreen.closed || currentRoute !== rec.screenRoute) {
        return reject('CLIENT_SCREEN_ACTION_INACTIVE', 'tried a request while inactive');
      }
      const allowedPrefix = ['room.', 'g.', 'support.', 'loadout.', 'records.'];
      if (typeof type !== 'string' || !allowedPrefix.some((prefix) => type.startsWith(prefix))
        || !Object.prototype.hasOwnProperty.call(C2S, type)) {
        return reject('CLIENT_SCREEN_ACTION_NOT_ALLOWED', `message type ${JSON.stringify(type)} is not in the screen action allowlist`);
      }
      if (!isPlainObj(fields)) return reject('CLIENT_SCREEN_ACTION_BAD_FIELDS', 'request fields must be a plain object');
      for (const key of Object.keys(fields)) {
        const normalized = key.replace(/[-_]/g, '').toLowerCase();
        if (key === 't' || key === 'rid' || SCREEN_PRIVATE_KEYS.has(normalized)) {
          return reject('CLIENT_SCREEN_ACTION_BAD_FIELDS', `request attempted to supply reserved field "${key}"`);
        }
      }
      const bad = validateC2S({ t: type, ...fields });
      if (bad) return reject('CLIENT_SCREEN_ACTION_BAD_SHAPE', `request "${type}" failed the shared C2S validator: ${bad}`);
      if (!net || typeof net.request !== 'function') return reject('CLIENT_SCREEN_ACTION_NO_NET', 'the host did not provide request()');
      try { return { value: net.request(type, { ...fields }) }; }
      catch (err) { return reject('CLIENT_SCREEN_ACTION_FAILED', `request "${type}" failed: ${err && err.message ? err.message : String(err)}`); }
    },
    enter(rawName) {
      if (rec.screenRoute !== 'title' || !activeScreen || activeScreen.rec.key !== rec.key || activeScreen.closed) {
        refused.push({ code: 'CLIENT_SCREEN_ENTER_NOT_ALLOWED', detail: `screen "${rec.key}" may enter only on the active title route` });
        return false;
      }
      const name = sanitizeModName(rawName);
      if (!name) { refused.push({ code: 'CLIENT_SCREEN_ENTER_BAD_NAME', detail: `screen "${rec.key}" tried to enter with an empty nickname` }); return false; }
      if (!boundaryReady) { refused.push({ code: 'CLIENT_SCREEN_ENTER_UNAVAILABLE', detail: `screen "${rec.key}" cannot enter: the session boundary is unavailable` }); return false; }
      commit(name);
      return true;
    },
  };
}

function makeUi(refused, rec, host, activeScreen, renderView) {
  return {
    render(vnode) {
      if (!host || !activeScreen || activeScreen.rec.key !== rec.key || activeScreen.closed) return false;
      try { renderView(vnode, host); return true; }
      catch (err) { refused.push({ code: 'CLIENT_SCREEN_RENDER_FAILED', detail: `screen "${rec.key}" render failed: ${err && err.message ? err.message : String(err)}` }); return false; }
    },
    clear() {
      if (!host) return false;
      try { renderView(null, host); return true; }
      catch (err) { refused.push({ code: 'CLIENT_SCREEN_RENDER_FAILED', detail: `screen "${rec.key}" clear failed: ${err && err.message ? err.message : String(err)}` }); return false; }
    },
  };
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const REC = { key: 'p/a', screenRoute: 'title' };
const REQ_CASES = [
  [false, false, 'title', 'title', 'room.chat', { text: 'hi' }, true, false, false],
  [true, true, 'title', 'title', 'room.chat', { text: 'hi' }, true, false, false],
  [true, false, 'lobby', 'title', 'room.chat', { text: 'hi' }, true, false, false],
  [true, false, 'title', 'room', 'room.chat', { text: 'hi' }, true, false, false],
  [true, false, 'title', 'title', 'test.x', {}, true, false, false],
  [true, false, 'title', 'title', 'g.unknown', {}, true, false, false],
  [true, false, 'title', 'title', 5, {}, true, false, false],
  [true, false, 'title', 'title', 'g.ready', null, true, false, false],
  [true, false, 'title', 'title', 'g.ready', ['x'], true, false, false],
  [true, false, 'title', 'title', 'g.ready', { t: 'g.ready' }, true, false, false],
  [true, false, 'title', 'title', 'g.ready', { rid: '1' }, true, false, false],
  [true, false, 'title', 'title', 'g.ready', { csrf_Token: 'x' }, true, false, false],
  [true, false, 'title', 'title', 'g.ready', { ok: 1 }, true, true, false],
  [true, false, 'title', 'title', 'g.ready', { ok: 1 }, false, false, false],
  [true, false, 'title', 'title', 'g.ready', { ok: 1 }, true, false, true],
  [true, false, 'title', 'title', 'g.ready', { ok: 1 }, true, false, false],
];

const ENTER_CASES = [
  ['room', true, false, '博士', true],
  ['title', false, false, '博士', true],
  ['title', true, true, '博士', true],
  ['title', true, false, '  ', true],
  ['title', true, false, '博士', false],
  ['title', true, false, '  博士  ', true],
];

const UI_CASES = [
  [false, true, false, false],
  [true, false, false, false],
  [true, true, true, false],
  [true, true, false, true],
  [true, true, false, false],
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

const reqOut = REQ_CASES.map(([active, closed, currentRoute, route, type, fields, hasNet, bad, throwReq]) => {
  const refused = [];
  const rec = { ...REC, screenRoute: route };
  const activeScreen = active ? { rec, closed } : null;
  const net = hasNet ? { request: (t, f) => { if (throwReq) throw new Error('boom'); return { t, f }; } } : null;
  const actions = makeActions(refused, rec, activeScreen, currentRoute, net, () => (bad ? 'bad shape' : null), true, () => {});
  return { result: actions.request(type, fields), refused };
});

const enterOut = ENTER_CASES.map(([route, active, closed, rawName, ready]) => {
  const refused = [];
  let committed = null;
  const rec = { ...REC, screenRoute: route };
  const activeScreen = active ? { rec, closed } : null;
  const actions = makeActions(refused, rec, activeScreen, 'title', null, () => null, ready, (n) => { committed = n; });
  return { ok: actions.enter(rawName), refused, committed };
});

const uiOut = UI_CASES.map(([hasHost, active, closed, throwRender]) => {
  const refused = [];
  const host = hasHost ? { el: true } : null;
  const activeScreen = active ? { rec: REC, closed } : null;
  const ui = makeUi(refused, REC, host, activeScreen, () => { if (throwRender) throw new Error('boom'); });
  const render = ui.render({ v: 1 });
  const clear = ui.clear();
  return { render, clear, refused };
});

const out = { requests: reqOut, enters: enterOut, ui: uiOut };
const spec = { reqCases: REQ_CASES, enterCases: ENTER_CASES, uiCases: UI_CASES };
const checks = [{ name: 'panelscreen', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
