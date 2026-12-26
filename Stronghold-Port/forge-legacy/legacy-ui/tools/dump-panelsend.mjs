// tools/dump-panelsend.mjs
//
// ui/extensions.js 的 `ctx.session.send` 对拍：闭枚举白名单、换装增量合并、共享 C2S 判据、放行后的重画与发送。
// extensions.js 不能 import，判据按源码逐字抄一份，net / 外观合并 / 校验器全部以闭包注入（与 C# 委托一一对应）。
// 用法：node tools/dump-panelsend.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelsend.dump.json');

// ---- 抄自 extensions.js 的判据 ------------------------------------------------------------------------------------

const PANEL_SEND_TYPES = ['room.appearance', 'room.mods', 'room.chat'];

function send(refused, rec, type, fields, net, mergeOwnAppearance, validateC2S, onAppearanceChanged) {
  if (typeof type !== 'string' || !PANEL_SEND_TYPES.includes(type)) {
    refused.push({ code: 'CLIENT_SEND_NOT_ALLOWED', detail: `panel "${rec.key}" send("${String(type).slice(0, 40)}") — a panel may only send ${PANEL_SEND_TYPES.map((x) => `"${x}"`).join(', ')} (the closed list of engine messages a panel may originate; everything else is not a display action)` });
    return false;
  }
  if (!net || typeof net.send !== 'function') return false;
  let out = fields && typeof fields === 'object' ? fields : {};
  if (type === 'room.appearance' && out.picks && typeof out.picks === 'object') {
    out = { ...out, picks: mergeOwnAppearance(out.picks) };
  }
  const msg = { t: type, ...out };
  const bad = validateC2S(msg);
  if (bad) {
    refused.push({ code: 'CLIENT_SEND_BAD_SHAPE', detail: `panel "${rec.key}" send("${type}") has a bad shape: ${bad}` });
    return false;
  }
  if (type === 'room.appearance') onAppearanceChanged();
  return net.send(type, out);
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const REC = { key: 'p/a', pack: 'p', id: 'a' };
const CASES = [
  ['room.appearance', { picks: { char_a: { skinId: 's' } } }, true, false],
  ['room.appearance', { picks: {} }, true, false],
  ['room.appearance', { picks: null }, true, false],
  ['room.appearance', { picks: 'x' }, true, false],
  ['room.appearance', { chat: 'hi', picks: { char_b: { avatar: '/a.png' } } }, true, false],
  ['room.appearance', { t: 'override' }, true, false],
  ['room.appearance', { picks: { char_a: { skinId: 's' } } }, false, false],
  ['room.mods', { packs: ['a'] }, true, false],
  ['room.chat', { text: 'hi' }, true, true],
  ['room.appearance', { picks: {} }, true, true],
  ['g.leave', {}, true, false],
  ['', {}, true, false],
  [null, {}, true, false],
  [5, {}, true, false],
  ['room.chat', null, true, false],
  ['room.chat', [], true, false],
  ['room.chat', ['a'], true, false],
  ['room.chat', 5, true, false],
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

const results = CASES.map(([type, fields, hasNet, bad]) => {
  const refused = [];
  let mergedCalls = 0;
  let changed = 0;
  let sent = null;
  const net = hasNet ? { send: (t, o) => { sent = [t, o]; return true; } } : null;
  const mergeOwn = (p) => { mergedCalls++; return { ...p, char_z: { skinId: 'z' } }; };
  const ok = send(refused, REC, type, fields, net, mergeOwn, () => (bad ? 'bad shape' : null), () => { changed++; });
  return { ok, refused, mergedCalls, changed, sent };
});

const checks = [{ name: 'panelsend', spec: { cases: CASES }, out: canon(results) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
