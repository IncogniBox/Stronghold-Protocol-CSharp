// tools/stub-preact-h.mjs
//
// dump-modcomponents.mjs 的替身模块：只提供 ui/modComponents.js 用到的 `h(type, props)`。
// 对拍里 vnode 只是标记对象 `{ __impl: true, name, props }`（与端口 ModComponents.ImplVNode 一致）。
export function h(type, props) {
  return { __impl: true, name: (type && type.__name) || 'impl', props: props === undefined ? null : props };
}
