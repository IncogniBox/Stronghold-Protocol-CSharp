// tools/stub-match.mjs
//
// 对拍 testReplay.js 的 decodeTestTrace 时只用到纯函数；Match.js 会拉起整个服务端（本仓库缺 viewsDelta.js
// 等运行时文件），这里给一个只占位的 Match 类。
export class Match {
  constructor() { throw new Error('stub Match'); }
}
