// Stronghold.Sim / PortraitChain.cs
//
// 逐行移植自原工程 public/js/ui/portraitChain.js —— 立绘 / 头像的**唯一解析链**：
//   0. 换装（时装）→ 提供者先说话（开关打开、确实注册了提供者、调用方没点名版本时）
//   2. `chess.assets.<kind>` 精确命中 `chars[id]`（精锐看 E2 字段）
//   3. `_1` / `_2` 后缀 → 基干员的普通 / 精英字段
//   4. 唯一的 hook（`opts.lookup('chars', charId, id)`）
//   5. 回落 `chars[chess.charId]`（精锐优先 E2）
// 另含外观提供者的注册面、我的 / 别人的换装选择、`ownPicksVerdict` 与 `appearanceSpineFor`。
// 本模块没有 import（JS 的源码守卫也钉着这条），持久化由宿主注入 `load` / `save`。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>`portraitEntry` 的 opts（JS 的 `{kind, lookup, variant, e2, owner, skins}`）。</summary>
    public sealed class PortraitOpts
    {
        /// <summary>`portrait`（默认）/ `avatar`。</summary>
        public string kind = "portrait";
        /// <summary>调用方点名精锐（JS `opts.variant === 'elite'`）。</summary>
        public string variant;
        /// <summary>`false` = 这一个调用点否决「提供者先说话」；null = 未写。</summary>
        public bool? skins;
        /// <summary>false = JS 的 `owner === undefined`（我自己）；true 时 `owner` 为 null 表示归属未知。</summary>
        public bool ownerGiven;
        public string owner;
        /// <summary>唯一的 hook：`(kind='chars', charId, id) → { portrait?, avatar? }`。</summary>
        public Func<string, string, string, Dictionary<string, object>> lookup;
    }

    public static class PortraitChain
    {
        /// <summary>外观提供者的签名：`(kind: 'portrait'|'avatar'|'chars', charId, id) → 记录`。</summary>
        public delegate Dictionary<string, object> AppearanceLookup(string kind, string charId, string id);

        static AppearanceLookup _lookup;                       // 进程里最多一个（后注册者被拒）
        static Dictionary<string, Dictionary<string, object>> _own;          // 我的选择：charId → pick
        static readonly Dictionary<string, Dictionary<string, Dictionary<string, object>>> _peer
            = new Dictionary<string, Dictionary<string, Dictionary<string, object>>>(StringComparer.Ordinal);
        static string _myPlayerId;
        static Func<object> _storeLoad;
        static Action<object> _storeSave;
        static readonly Dictionary<string, string> _peerAvatar = new Dictionary<string, string>(StringComparer.Ordinal);
        static bool _appearanceFirstOn = true;

        // ---- 解析链 --------------------------------------------------------------------------------

        /// <summary>解析一个干员的立绘 / 头像；`m` = `data/assets.json`，`chess` = 棋子记录。</summary>
        public static string PortraitEntry(object m, Dictionary<string, object> chess, PortraitOpts opts = null)
        {
            opts = opts ?? new PortraitOpts();
            bool avatar = opts.kind == "avatar";
            string plain = avatar ? "avatar" : "portrait";
            string elite = avatar ? "avatarE2" : "portraitE2";
            var chars = CharsOf(m);
            if (chars == null) return null;

            string charId = StrOf(Get(chess, "charId"));
            var assets = Get(chess, "assets") as Dictionary<string, object>;
            string id = StrOf(Get(assets, plain));

            // 步骤 0（皮肤层）：这个干员选过一套时装时先用它的图
            string pick = AppearancePickFor(opts, charId);
            if (pick != null)
            {
                string url = SkinArtUrl(m, charId, pick, plain);
                if (url != null) return url;
            }

            // 步骤 0：提供者先说话（开关 + 确实注册 + 没点名版本）
            string first = AppearanceFirst(charId, id, opts, plain, elite, chess);
            if (first != null) return first;

            if (id != null)
            {
                // 显式点名精锐：先给这个干员的精锐字段（没有就不在这里下结论）
                if (opts.variant == "elite" && charId != null)
                {
                    var rec = Get(chars, charId);
                    string u = StrOf(Get(rec, elite));
                    if (u != null) return u;
                }
                // 精确命中 `chars[id]`：精锐棋子在该条目有 E2 字段时用 E2
                var exact = Get(chars, id);
                if (exact != null)
                {
                    string eu = StrOf(Get(exact, elite));
                    if (eu != null && Truthy(Get(chess, "isGolden"))) return eu;
                    string pu = StrOf(Get(exact, plain));
                    if (pu != null) return pu;
                }
                // `_2` / `_1` 后缀
                if (id.EndsWith("_2", StringComparison.Ordinal))
                {
                    var b = Get(chars, id.Substring(0, id.Length - 2));
                    if (b != null) return StrOf(Get(b, elite)) ?? StrOf(Get(b, plain));
                }
                if (id.EndsWith("_1", StringComparison.Ordinal))
                {
                    var b = Get(chars, id.Substring(0, id.Length - 2));
                    if (b != null) return StrOf(Get(b, plain));
                }
                // 唯一的 hook
                if (opts.lookup != null && charId != null)
                {
                    Dictionary<string, object> hit = null;
                    try { hit = opts.lookup("chars", charId, id); } catch { hit = null; }
                    string url = hit != null ? StrOf(Get(hit, plain)) : null;
                    if (url != null) return url;
                }
            }

            // 步骤 5：回落这个干员自己的记录（精锐优先 E2）
            var byChar = charId != null ? Get(chars, charId) : null;
            if (byChar == null) return null;
            if (Truthy(Get(chess, "isGolden")))
            {
                string eu = StrOf(Get(byChar, elite));
                if (eu != null) return eu;
            }
            return StrOf(Get(byChar, plain));
        }

        public static string PortraitUrlOf(object m, Dictionary<string, object> chess, PortraitOpts opts = null)
        {
            var o = Copy(opts);
            o.kind = "portrait";
            return PortraitEntry(m, chess, o);
        }

        public static string AvatarUrlOf(object m, Dictionary<string, object> chess, PortraitOpts opts = null)
        {
            var o = Copy(opts);
            o.kind = "avatar";
            return PortraitEntry(m, chess, o);
        }

        /// <summary>「提供者先说话」的全部条件（开关 / 已注册 / 有 charId 与 id / 没点名版本）。</summary>
        static string AppearanceFirst(string charId, string id, PortraitOpts opts, string plain, string elite,
            Dictionary<string, object> chess)
        {
            if (!_appearanceFirstOn || opts.skins == false) return null;
            if (_lookup == null || string.IsNullOrEmpty(charId) || string.IsNullOrEmpty(id)) return null;
            if (ExplicitVariant(id, opts, plain, chess)) return null;
            Dictionary<string, object> hit;
            try { hit = _lookup(plain, charId, id); } catch { hit = null; }
            if (hit == null) return null;
            return StrOf(Get(hit, plain)) ?? StrOf(Get(hit, elite));
        }

        /// <summary>调用方有没有点名一个版本：`variant='elite'`、`_1`/`_2` 后缀、立绘 + `isGolden`。</summary>
        static bool ExplicitVariant(string id, PortraitOpts opts, string plain, Dictionary<string, object> chess)
        {
            if (opts.variant == "elite") return true;
            if (id.EndsWith("_1", StringComparison.Ordinal) || id.EndsWith("_2", StringComparison.Ordinal)) return true;
            return plain == "portrait" && Truthy(Get(chess, "isGolden"));
        }

        // ---- 外观提供者（注册面） ------------------------------------------------------------------

        /// <summary>注册外观提供者（只允许一个）；已有提供者或 fn 为空返回 false。</summary>
        public static bool SetAppearanceLookup(AppearanceLookup fn)
        {
            if (fn == null) return false;
            if (_lookup != null) return false;
            _lookup = fn;
            return true;
        }

        public static AppearanceLookup CurrentAppearanceLookup() => _lookup;

        public static void ClearAppearanceLookup() => _lookup = null;

        // ---- 换装（我的 / 别人的选择） --------------------------------------------------------------

        /// <summary>接上「我的选择」的持久化；接上后立刻读回。返回值=是否接上。</summary>
        public static bool SetOwnAppearanceStore(Func<object> load, Action<object> save)
        {
            if (load == null || save == null)
            {
                _storeLoad = null;
                _storeSave = null;
                return false;
            }
            _storeLoad = load;
            _storeSave = save;
            _own = CleanPicks(load());
            return true;
        }

        public static void SetMyPlayerId(string id) => _myPlayerId = string.IsNullOrEmpty(id) ? null : id;

        public static void SetOwnAppearance(object picks)
        {
            _own = CleanPicks(picks);
            SaveOwn();
        }

        public static Dictionary<string, object> GetOwnAppearance()
            => _own != null ? CopyPicks(_own) : null;

        /// <summary>把一份增量并进我的选择（null 值 = 移除）；返回合并后的完整副本（没有时是空表）。</summary>
        public static Dictionary<string, object> MergeOwnAppearance(object partial)
        {
            var next = _own != null ? CopyPicksDict(_own) : new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            if (partial is Dictionary<string, object> pd)
            {
                foreach (var kv in pd)
                {
                    if (string.IsNullOrEmpty(kv.Key)) continue;
                    if (kv.Value == null) { next.Remove(kv.Key); continue; }
                    if (IsPickObj(kv.Value)) next[kv.Key] = (Dictionary<string, object>)kv.Value;
                }
            }
            _own = next.Count > 0 ? next : null;
            SaveOwn();
            return _own != null ? CopyPicks(_own) : new Dictionary<string, object>(StringComparer.Ordinal);
        }

        /// <summary>我的那份与房间那份该对齐成什么样：`{ adopt, push }`（null = 什么都不做）。</summary>
        public static Dictionary<string, object> OwnPicksVerdict(object mine, object seatPicks, double limit = double.PositiveInfinity)
        {
            var me = CleanPicks(mine);
            var room = CleanPicks(seatPicks);
            if (me == null) return KitShared.M("adopt", ToJs(room), "push", null);
            bool same = SamePicks(me, room);
            var push = same || me.Count > limit ? null : ToJs(me);
            return KitShared.M("adopt", null, "push", push);
        }

        public static void SetPeerAppearance(string playerId, object picks)
        {
            if (string.IsNullOrEmpty(playerId)) return;
            var clean = CleanPicks(picks);
            if (clean != null) _peer[playerId] = clean; else _peer.Remove(playerId);
        }

        public static void ClearPeerAppearance() => _peer.Clear();

        public static void SetPeerAvatar(string playerId, string src)
        {
            if (string.IsNullOrEmpty(playerId)) return;
            if (!string.IsNullOrEmpty(src)) _peerAvatar[playerId] = src; else _peerAvatar.Remove(playerId);
        }

        /// <summary>别人那一枚头像（我自己那一席恒 null）。</summary>
        public static string PeerAvatarOf(string playerId)
        {
            if (string.IsNullOrEmpty(playerId)) return null;
            if (_myPlayerId != null && playerId == _myPlayerId) return null;
            return _peerAvatar.TryGetValue(playerId, out var v) ? v : null;
        }

        public static void ClearPeerAvatars() => _peerAvatar.Clear();

        /// <summary>我自己（owner 未给）的换装 id（skinId，没有则 avatar），或 null。</summary>
        public static string AppearancePickFor(string charId) => PickFor(false, null, charId);

        /// <summary>某个座位（owner=null 表示归属未知）的换装 id，或 null。</summary>
        public static string AppearancePickFor(string owner, string charId) => PickFor(true, owner, charId);

        static string PickFor(bool ownerGiven, string owner, string charId)
        {
            if (string.IsNullOrEmpty(charId)) return null;
            if (ownerGiven && owner == null) return null;
            bool mine = !ownerGiven || (_myPlayerId != null && owner == _myPlayerId);
            Dictionary<string, Dictionary<string, object>> map = mine ? _own
                : (_peer.TryGetValue(owner, out var pm) ? pm : null);
            var pick = map != null && map.TryGetValue(charId, out var p) ? p : null;
            if (!IsPickObj(pick)) return null;
            if (pick.TryGetValue("skinId", out var sk) && sk is string s && s.Length > 0) return s;
            if (pick.TryGetValue("avatar", out var av) && av is string a && a.Length > 0) return a;
            return null;
        }

        public static string AppearancePickFor(PortraitOpts opts, string charId) => PickFor(opts.ownerGiven, opts.owner, charId);

        // ---- 时装模型 / 立绘图 --------------------------------------------------------------------

        /// <summary>这位干员选中的时装在这一侧的模型条目（`art.spine`），或 null。</summary>
        public static Dictionary<string, object> AppearanceSpineFor(string owner, bool ownerGiven, string charId, bool back, object m)
        {
            string skinId = PickFor(ownerGiven, owner, charId);
            if (skinId == null) return null;
            var list = Get(Get(m, "skins"), charId) as List<object>;
            if (list == null) return null;
            Dictionary<string, object> skin = null;
            foreach (var raw in list)
                if (raw is Dictionary<string, object> s && StrOf(Get(s, "id")) == skinId) { skin = s; break; }
            var sides = Get(Get(skin, "art"), "spine") as Dictionary<string, object>;
            if (sides == null) return null;
            var pick = back && IsSpineEntry(Get(sides, "back")) ? Get(sides, "back") : Get(sides, "front");
            return IsSpineEntry(pick) ? pick as Dictionary<string, object> : null;
        }

        /// <summary>我自己的时装模型条目（`owner` 未给）。</summary>
        public static Dictionary<string, object> AppearanceSpineFor(string charId, bool back, object m)
            => AppearanceSpineFor(null, false, charId, back, m);

        /// <summary>`assets.skins[charId]` 里那套时装在这一类的图，或 null。</summary>
        static string SkinArtUrl(object m, string charId, string skinId, string field)
        {
            var list = Get(Get(m, "skins"), charId) as List<object>;
            if (list == null) return null;
            foreach (var raw in list)
            {
                if (!(raw is Dictionary<string, object> s) || StrOf(Get(s, "id")) != skinId) continue;
                return StrOf(Get(Get(s, "art") as Dictionary<string, object>, field));
            }
            return null;
        }

        static bool IsSpineEntry(object sp)
        {
            if (!(sp is Dictionary<string, object> d)) return false;
            var skel = StrOf(Get(d, "skel"));
            var atlas = StrOf(Get(d, "atlas"));
            return skel != null && System.Text.RegularExpressions.Regex.IsMatch(skel, @"^/\S*\.skel$")
                && atlas != null && Get(d, "anims") is Dictionary<string, object>;
        }

        // ---- 设置门控 -----------------------------------------------------------------------------

        /// <summary>同步「工坊外观」开关（唯一写入面是设置）；返回同步后生效的值（只有 false 关闭）。</summary>
        public static bool SetAppearanceFirst(object on)
        {
            _appearanceFirstOn = !(on is bool b) || b;
            return _appearanceFirstOn;
        }

        public static bool AppearanceFirstEnabled() => _appearanceFirstOn;

        // ---- 内部 ----------------------------------------------------------------------------------

        static void SaveOwn()
        {
            if (_storeSave != null) _storeSave(ToJs(_own));
        }

        /// <summary>一份 picks 的浅拷贝（JS `{...picks}`：值仍是原来的 pick 对象）。</summary>
        static Dictionary<string, object> CopyPicks(Dictionary<string, Dictionary<string, object>> src)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in src) outp[kv.Key] = kv.Value;
            return outp;
        }

        static Dictionary<string, object> ToJs(Dictionary<string, Dictionary<string, object>> src)
            => src != null ? CopyPicks(src) : null;

        /// <summary>内部那份的浅拷贝（保持强类型，增量合并用）。</summary>
        static Dictionary<string, Dictionary<string, object>> CopyPicksDict(Dictionary<string, Dictionary<string, object>> src)
        {
            var outp = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var kv in src) outp[kv.Key] = kv.Value;
            return outp;
        }

        static PortraitOpts Copy(PortraitOpts o)
        {
            if (o == null) return new PortraitOpts();
            return new PortraitOpts
            {
                kind = o.kind, variant = o.variant, skins = o.skins,
                ownerGiven = o.ownerGiven, owner = o.owner, lookup = o.lookup,
            };
        }

        /// <summary>一项外观：`{skinId}` 或 `{avatar}`（恰有其一，与 protocol 的判据同形）。</summary>
        static bool IsPickObj(object p)
        {
            if (!(p is Dictionary<string, object> d)) return false;
            bool hasSkin = d.TryGetValue("skinId", out var s) && s is string ss && ss.Length > 0;
            bool hasAvatar = d.TryGetValue("avatar", out var a) && a is string aa && aa.Length > 0;
            return hasSkin != hasAvatar;
        }

        /// <summary>一份 picks 的结构净化：坏项丢掉；一项不剩返回 null。</summary>
        static Dictionary<string, Dictionary<string, object>> CleanPicks(object raw)
        {
            if (!(raw is Dictionary<string, object> d)) return null;
            var outp = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var kv in d)
            {
                if (string.IsNullOrEmpty(kv.Key) || !IsPickObj(kv.Value)) continue;
                outp[kv.Key] = (Dictionary<string, object>)kv.Value;
            }
            return outp.Count > 0 ? outp : null;
        }

        static bool SamePicks(Dictionary<string, Dictionary<string, object>> a, Dictionary<string, Dictionary<string, object>> b)
        {
            int n = a?.Count ?? 0;
            if (n != (b?.Count ?? 0)) return false;
            if (a == null) return true;
            foreach (var kv in a)
            {
                var x = kv.Value ?? new Dictionary<string, object>(StringComparer.Ordinal);
                Dictionary<string, object> y = null;
                if (b != null) b.TryGetValue(kv.Key, out y);
                y = y ?? new Dictionary<string, object>(StringComparer.Ordinal);
                string xs = StrOf(Get(x, "skinId")) ?? "";
                string ys = StrOf(Get(y, "skinId")) ?? "";
                string xa = StrOf(Get(x, "avatar")) ?? "";
                string ya = StrOf(Get(y, "avatar")) ?? "";
                if (xs != ys || xa != ya) return false;
            }
            return true;
        }

        static Dictionary<string, object> CharsOf(object m)
            => Get(m, "chars") as Dictionary<string, object>;

        static string StrOf(object v) => v is string s && s.Length > 0 ? s : null;

        static object Get(object o, string k)
            => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v) => Json.Truthy(v);
    }
}
