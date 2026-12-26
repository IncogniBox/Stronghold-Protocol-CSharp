// tools/dump-portraitchain.mjs
//
// public/js/ui/portraitChain.js 的纯逻辑对拍：解析链（精确 / 后缀 / hook / 回落 / 精锐）、
// 外观提供者的注册面、换装选择（我的 / 别人的）、ownPicksVerdict、时装模型与持久化口。
// 模块没有 import（源码守卫），所以直接导入原文件；状态是模块级的，下面是一段固定顺序的脚本。
// 用法：node tools/dump-portraitchain.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/portraitchain.dump.json');
const P = await import('../reference/app/public/js/ui/portraitChain.js');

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

const M = {
  chars: {
    charA: { portrait: '/p/A.png', portraitE2: '/p/A2.png', avatar: '/a/A.png', avatarE2: '/a/A2.png' },
    charB: { portrait: '/p/B.png', avatar: '/a/B.png' },
    charA_2: { portrait: '/p/A_2.png' },
    charZ: { avatar: '/a/Z.png' },
  },
  skins: {
    charA: [
      { id: 's1', art: {
        portrait: '/s/A1.png', avatar: '/s/a1.png',
        spine: {
          front: { skel: '/m/f1.skel', atlas: '/m/f1.atlas', anims: {} },
          back: { skel: '/m/b1.skel', atlas: '/m/b1.atlas', anims: {} },
        },
      } },
      { id: 's2', art: { avatar: '/s/a2.png', spine: { front: { skel: 'bad', atlas: '/m/x.atlas', anims: {} } } } },
    ],
    charB: [{ id: 's1', art: { portrait: '/s/B1.png' } }],
  },
};

const C = {
  base: { charId: 'charA', assets: { portrait: '/p/A.png', avatar: '/a/A.png' } },
  golden: { charId: 'charA', assets: { portrait: '/p/A.png', avatar: '/a/A.png' }, isGolden: true },
  suffixB2: { charId: 'charB', assets: { portrait: 'charB_2', avatar: 'charB_2' } },
  suffixB1: { charId: 'charB', assets: { portrait: 'charB_1', avatar: 'charB_1' } },
  exact2: { charId: 'charA', assets: { portrait: 'charA_2', avatar: 'charA_2' } },
  unknown: { charId: 'charA', assets: { portrait: 'charX', avatar: 'charX' } },
  boom: { charId: 'charA', assets: { portrait: 'boom', avatar: 'boom' } },
  prov: { charId: 'charA', assets: { portrait: 'charA', avatar: 'charA' } },
  noAssets: { charId: 'charA' },
  noChar: { assets: { portrait: '/p/A.png' } },
  charZ: { charId: 'charZ' },
};

const out = [];
const emit = (v) => out.push(v);
const ent = (chess, opts) => P.portraitEntry(M, chess, opts);

emit(P.portraitEntry(null, C.base));                                   // null（没有 chars 表）
emit(ent(C.base));                                                     // 精确 /p/A.png
emit(ent(C.golden));                                                   // 精确 E2 /p/A2.png
emit(ent(C.base, { variant: 'elite' }));                               // E2 /p/A2.png
emit(ent(C.suffixB2));                                                 // 后缀 _2 → /p/B.png（没有 E2）
emit(ent(C.suffixB1));                                                 // 后缀 _1 → /p/B.png
emit(ent(C.exact2));                                                   // 精确命中 charA_2 → /p/A_2.png
emit(ent(C.unknown));                                                  // 回落 chars[charA] → /p/A.png
emit(ent(C.unknown, { lookup: () => ({ portrait: '/hook/P.png' }) })); // hook → /hook/P.png
emit(ent(C.unknown, { lookup: () => { throw new Error('x'); } }));     // 坏 hook → 回落
emit(ent(C.noAssets));                                                 // 无 assets → 回落 /p/A.png
emit(ent(C.base, { kind: 'avatar' }));                                 // /a/A.png
emit(ent(C.golden, { kind: 'avatar' }));                               // 头像也看 isGolden → /a/A2.png
emit(ent(C.charZ));                                                    // 该记录没有 portrait → null
emit(ent(C.charZ, { kind: 'avatar' }));                                // /a/Z.png
emit(ent(null));                                                       // null
emit(P.portraitUrlOf(M, C.golden));                                    // /p/A2.png
emit(P.avatarUrlOf(M, C.base));                                        // /a/A.png

// ---- 外观提供者 ----
const provider = (kind, charId, id) => {
  if (id === 'charX') return { [kind === 'avatar' ? 'avatar' : 'portrait']: `mod://${kind}/${charId}` };
  if (id === 'charA') return { portrait: 'mod://p/A', avatar: 'mod://a/A' };
  if (id === 'boom') throw new Error('boom');
  return null;
};
emit(P.setAppearanceLookup(provider));                 // true
emit(P.setAppearanceLookup(provider));                 // false：只允许一个
emit(ent(C.prov));                                     // 提供者先说话 → mod://portrait/charA
emit(ent(C.prov, { kind: 'avatar' }));                 // mod://avatar/charA
emit(ent(C.prov, { skins: false }));                   // 调用点否决 → /p/A.png
emit(ent(C.golden));                                   // 点名精独立绘 → /p/A2.png
emit(ent(C.suffixB2));                                 // 后缀点名版本 → /p/B.png
emit(ent(C.boom));                                     // 提供者抛错 → 回落 /p/A.png
emit(ent(C.unknown));                                  // 提供者给 mod://portrait/charA（id charX）
emit(P.setAppearanceFirst(false));                     // false
emit(ent(C.base));                                     // 关掉 → /p/A.png
emit(P.setAppearanceFirst(true));                      // true
emit(P.appearanceFirstEnabled());                      // true
emit(P.currentAppearanceLookup() === provider);        // true
P.clearAppearanceLookup();
emit(P.currentAppearanceLookup() === undefined);       // true

// ---- 换装（我的 / 别人的选择） ----
P.setMyPlayerId('p1');
P.setOwnAppearance({ charA: { skinId: 's1' }, bad: { nope: 1 }, charB: { avatar: 'av' } });
emit(P.getOwnAppearance());                            // 净化后的两项
emit(ent(C.base));                                     // 我的时装 → /s/A1.png
emit(ent(C.base, { owner: null }));                    // 归属未知 → /p/A.png
emit(ent(C.base, { owner: 'p1' }));                    // 我的 id → /s/A1.png
emit(ent(C.base, { owner: 'p2' }));                    // 别人没有选择 → /p/A.png
P.setPeerAppearance('p2', { charA: { skinId: 's2' } });
emit(ent(C.base, { owner: 'p2' }));                    // s2 没有立绘 → /p/A.png
emit(ent(C.base, { owner: 'p2', kind: 'avatar' }));    // /s/a2.png
emit(P.appearancePickFor(undefined, 'charA'));         // s1
emit(P.appearancePickFor(null, 'charA'));              // null
emit(P.appearancePickFor('p2', 'charA'));              // s2
emit(P.mergeOwnAppearance({ charA: null, charZ: { skinId: 's1' } })); // charB + charZ
emit(P.getOwnAppearance());
emit(P.ownPicksVerdict(null, { charA: { skinId: 's1' } }));            // adopt
emit(P.ownPicksVerdict({ charA: { skinId: 's1' } }, { charA: { skinId: 's1' } })); // 两份一样 → 都不做
emit(P.ownPicksVerdict({ charA: { skinId: 's1' } }, null));            // push
emit(P.ownPicksVerdict({ charA: { skinId: 's1' } }, { charA: { skinId: 's1' }, charB: { avatar: 'x' } })); // push
emit(P.ownPicksVerdict({ charA: { skinId: 's1' } }, null, 0));         // 超上界 → 不 push

// ---- 时装模型 ----
P.setOwnAppearance({ charA: { skinId: 's1' } });
emit(P.appearanceSpineFor(undefined, 'charA', false, M)); // front 条目
emit(P.appearanceSpineFor(undefined, 'charA', true, M));  // back 条目
P.setOwnAppearance({ charA: { skinId: 's2' } });
emit(P.appearanceSpineFor(undefined, 'charA', false, M)); // s2 的 skel 不合法 → null
P.setOwnAppearance({ charB: { avatar: 'av' } });
emit(P.appearanceSpineFor(undefined, 'charB', false, M)); // 没有 s1 时装（pick 是 avatar id）→ null

// ---- 持久化口 ----
let lastSaved;
emit(P.setOwnAppearanceStore({
  load: () => ({ charB: { skinId: 's1' } }),
  save: (v) => { lastSaved = v; },
}));                                                      // true
emit(P.getOwnAppearance());                               // 读回 charB
P.setOwnAppearance({ charA: { skinId: 's1' } });
emit(P.getOwnAppearance());
emit(lastSaved);                                          // 写回同一份
P.setOwnAppearance(null);
emit(P.getOwnAppearance());                               // null
emit(lastSaved);                                          // null
emit(P.setOwnAppearanceStore(null));                      // false（摘掉口）

// ---- 别人的头像 ----
P.setPeerAvatar('p2', 'data:img');
emit(P.peerAvatarOf('p2'));                               // data:img
emit(P.peerAvatarOf('p1'));                               // 我自己那一席 → null
P.clearPeerAvatars();
emit(P.peerAvatarOf('p2'));                               // null

const checks = [{ name: 'portraitchain', out: canon(out), spec: { m: M, chess: C } }];
mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(out).length);
