// tools/make-predispatch-app.mjs — 生成 `server.preDispatch` 声明判据（`preDispatchIssues`）对拍用的 app。
//
// 每个坏包只违反一条规则：
//   badmodule        —— 声明的 `.mjs` 不在包里 ⇒ PREDISPATCH_BAD_MODULE（装载期）；
//   badpath          —— module 写成 `..` 穿越 ⇒ PREDISPATCH_BAD_PATH（形状层就拒绝，同一个码）；
//   badpolicy        —— policy 指向包里没有的 `.json` ⇒ PREDISPATCH_BAD_POLICY（装载期）；
//   badpolicyjson    —— policy 不是合法 JSON ⇒ PREDISPATCH_BAD_POLICY（装载期）；
//   badpolicytype    —— policy 是数组（不是对象）⇒ PREDISPATCH_BAD_POLICY（装载期）；
//   unknownintercept —— intercepts 点名协议里没有的消息类型 ⇒ PREDISPATCH_UNKNOWN_TYPE（形状层）；
//   good              —— 模块 / 策略（`{}`）/ `intercepts: ["hello"]` 全对 ⇒ 装载。
import { mkdirSync, rmSync, symlinkSync, writeFileSync } from 'node:fs';
import path from 'node:path';

const appDir = process.argv[2] || 'D:\\Ark\\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\\app';
const root = process.argv[3] || path.join('artifacts');
const dir = path.join(root, 'predispatch-app');

const baseManifest = (id, extra) => ({
  id,
  name: '前置拦截 ' + id,
  version: '1.0.0',
  author: 'preDispatch 对拍',
  gameVersion: '0.3.1',
  description: 'server.preDispatch（模块 / 策略 / 拦截类型）的装载期对拍包。',
  ...extra,
});

rmSync(dir, { recursive: true, force: true });
mkdirSync(dir, { recursive: true });
for (const d of ['public', 'server', 'shared']) symlinkSync(path.join(appDir, d), path.join(dir, d), 'junction');
mkdirSync(path.join(dir, 'workshop'), { recursive: true });
mkdirSync(path.join(dir, 'data'), { recursive: true });

function pack(id, manifest, files = {}) {
  const packDir = path.join(dir, 'workshop', id);
  mkdirSync(packDir, { recursive: true });
  writeFileSync(path.join(packDir, 'pack.json'), JSON.stringify(manifest, null, 2) + '\n');
  for (const [rel, content] of Object.entries(files)) {
    const abs = path.join(packDir, ...rel.split('/'));
    mkdirSync(path.dirname(abs), { recursive: true });
    writeFileSync(abs, content);
  }
}

const pre = (module, policy, intercepts) => ({ module, policy, intercepts });
const MJS = 'export function createPreDispatch() { return () => true; }\n';
const GOOD = { 'server/pre.mjs': MJS, 'server/policy.json': '{}\n' };

pack('badmodule', baseManifest('badmodule', { server: { preDispatch: pre('server/missing.mjs', 'server/policy.json', ['hello']) } }), {
  'server/policy.json': '{}\n',
});
pack('badpath', baseManifest('badpath', { server: { preDispatch: pre('../outside.mjs', 'server/policy.json', ['hello']) } }), {
  'server/policy.json': '{}\n',
});
pack('badpolicy', baseManifest('badpolicy', { server: { preDispatch: pre('server/pre.mjs', 'server/missing.json', ['hello']) } }), {
  'server/pre.mjs': MJS,
});
pack('badpolicyjson', baseManifest('badpolicyjson', { server: { preDispatch: pre('server/pre.mjs', 'server/policy.json', ['hello']) } }), {
  'server/pre.mjs': MJS,
  'server/policy.json': '{ this is not json',
});
pack('badpolicytype', baseManifest('badpolicytype', { server: { preDispatch: pre('server/pre.mjs', 'server/policy.json', ['hello']) } }), {
  'server/pre.mjs': MJS,
  'server/policy.json': '[]\n',
});
pack('unknownintercept', baseManifest('unknownintercept', {
  server: { preDispatch: pre('server/pre.mjs', 'server/policy.json', ['not.a.real.type']) },
}), GOOD);
pack('good', baseManifest('good', { server: { preDispatch: pre('server/pre.mjs', 'server/policy.json', ['hello']) } }), GOOD);

console.log('predispatch-app ready:', dir);
