// tools/dump-panelscreenmount.mjs
//
// ui/extensions.js 的整屏宿主创建与失败出口对拍：CreateHost / 六种阶段拒绝码。
// extensions.js 不能 import，判据按源码逐字抄一份；DOM 用记录属性的假元素。
// 用法：node tools/dump-panelscreenmount.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelscreenmount.dump.json');

// ---- 抄自 extensions.js 的判据 ------------------------------------------------------------------------------------

const HOST_STYLE = {
  position: 'fixed', inset: '0', zIndex: '2147483000', overflow: 'auto',
  background: 'var(--screen-background, #080d12)', visibility: 'hidden',
};

function createHost(rec, parent, createElement) {
  const host = createElement('div');
  if (!host) return null;
  host.className = 'mod-screen-host';
  host.setAttribute?.('data-mod-screen-host', rec.screenRoute);
  host.setAttribute?.('data-mod-screen-pack', rec.pack);
  host.setAttribute?.('data-mod-screen-id', rec.id);
  if (!host.style) host.style = {};
  Object.assign(host.style, HOST_STYLE);
  parent.appendChild(host);
  return host;
}

function fail(rec, stage, url, message) {
  const prefix = `screen "${rec.key}" `;
  switch (stage) {
    case 'noHost': return { code: 'CLIENT_SCREEN_NO_HOST', detail: prefix + 'cannot replace a route because no screen host/root is available' };
    case 'create': return { code: 'CLIENT_SCREEN_NO_HOST', detail: prefix + 'could not create the full-screen host; native screen remains visible' };
    case 'style': return { code: 'CLIENT_SCREEN_STYLE_FAILED', detail: prefix + 'could not inject its declared stylesheets; native screen remains visible' };
    case 'styleHost': return { code: 'CLIENT_SCREEN_STYLE_HOST', detail: prefix + 'cannot install the native-screen fallback style' };
    case 'import': return { code: 'CLIENT_SCREEN_IMPORT_FAILED', detail: prefix + `could not import ${url}: ${message}; native screen remains visible` };
    case 'noMount': return { code: 'CLIENT_SCREEN_NO_MOUNT', detail: prefix + 'module must export mountScreen(ctx) or a default function; native screen remains visible' };
    case 'mount': return { code: 'CLIENT_SCREEN_MOUNT_FAILED', detail: prefix + `mountScreen(ctx) threw: ${message}; native screen remains visible` };
    default: return null;
  }
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const REC = { key: 'p/a', screenRoute: 'game', pack: 'p', id: 'a' };
const HOST_CASES = [{ createNull: false }, { createNull: true }];
const FAIL_CASES = ['noHost', 'create', 'style', 'styleHost', 'import', 'noMount', 'mount', 'unknown'];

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

const fakeEl = (tag) => ({
  tag, className: null, attrs: {}, style: null,
  setAttribute(n, v) { this.attrs[n] = v; },
});

const hostOut = HOST_CASES.map((c) => {
  const appended = [];
  const parent = { appendChild: (el) => appended.push(el.tag) };
  const createElement = (tag) => (c.createNull ? null : fakeEl(tag));
  const host = createHost(REC, parent, createElement);
  return {
    created: !!host, appended,
    shape: host ? { className: host.className, attrs: host.attrs, style: host.style } : null,
  };
});

const failOut = FAIL_CASES.map((stage) => fail(REC, stage, '/w/a.js', 'boom'));

const out = { host: hostOut, fail: failOut };
const spec = { hostCases: HOST_CASES, failCases: FAIL_CASES, rec: REC };
const checks = [{ name: 'panelscreenmount', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
