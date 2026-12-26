// Stronghold.Sim / AssetUrls.cs
//
// 逐行移植自原工程 public/js/ui/assetUrls.js（资产清单 → URL 的纯解析；只在清单里有的 URL 才返回）。
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class AssetUrls
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;

        /// <summary>非空字符串，否则 null。</summary>
        static string Str(object v) => v is string s && s.Length > 0 ? s : null;

        static Dictionary<string, object> Dict(object o, string k) => Obj(Get(o, k));

        /// <summary>JS 的 `dict[key]`：key 为 null 时没有键可查。</summary>
        static string StrGet(Dictionary<string, object> d, string k) => k != null ? Str(Get(d, k)) : null;

        static readonly Regex SUB_PREFIX = new Regex("^sub_", RegexOptions.CultureInvariant);
        static readonly Regex SUB_SUFFIX = new Regex("_icon$", RegexOptions.CultureInvariant);
        static readonly Regex ENEMY_SUFFIX = new Regex("_\\d+$", RegexOptions.CultureInvariant);
        static readonly Regex GREEK_CHARS = new Regex("[αβγδΔ]", RegexOptions.CultureInvariant);

        /// <summary>manifest.ui['group/key']。</summary>
        public static string UiUrl(object m, string key)
            => key != null ? StrGet(Dict(m, "ui"), key) : null;

        public static string ChessAvatarUrl(object m, Dictionary<string, object> chess)
        {
            var chars = Dict(m, "chars");
            var id = Str(Get(Dict(chess, "assets"), "avatar")) ?? Str(Get(chess, "charId"));
            if (chars == null || id == null) return null;
            if (id.EndsWith("_2", StringComparison.Ordinal) && !chars.ContainsKey(id))
            {
                var baseEntry = Dict(chars, id.Substring(0, id.Length - 2));
                return Str(Get(baseEntry, "avatarE2")) ?? Str(Get(baseEntry, "avatar"));
            }
            var entry = Dict(chars, id);
            if (entry != null && Json.Truthy(Get(chess, "isGolden")) && Str(Get(entry, "avatarE2")) is string e2) return e2;
            return Str(Get(entry, "avatar"))
                ?? (Str(Get(chess, "charId")) is string cid ? Str(Get(Dict(chars, cid), "avatar")) : null);
        }

        public static string ChessPortraitUrl(object m, Dictionary<string, object> chess)
        {
            var chars = Dict(m, "chars");
            var id = Str(Get(Dict(chess, "assets"), "portrait"));
            if (chars == null) return null;
            if (id != null)
            {
                var entry = Dict(chars, id);
                if (entry != null)
                    return (Json.Truthy(Get(chess, "isGolden")) ? Str(Get(entry, "portraitE2")) : null)
                        ?? Str(Get(entry, "portrait"));
                if (id.EndsWith("_2", StringComparison.Ordinal))
                {
                    var baseEntry = Dict(chars, id.Substring(0, id.Length - 2));
                    if (baseEntry != null) return Str(Get(baseEntry, "portraitE2")) ?? Str(Get(baseEntry, "portrait"));
                }
                if (id.EndsWith("_1", StringComparison.Ordinal))
                {
                    var baseEntry = Dict(chars, id.Substring(0, id.Length - 2));
                    if (baseEntry != null) return Str(Get(baseEntry, "portrait"));
                }
            }
            var byChar = Str(Get(chess, "charId")) is string cid ? Dict(chars, cid) : null;
            if (byChar == null) return null;
            return (Json.Truthy(Get(chess, "isGolden")) ? Str(Get(byChar, "portraitE2")) : null)
                ?? Str(Get(byChar, "portrait"));
        }

        public static string SkillIconUrl(object m, Dictionary<string, object> chess)
        {
            var skills = Dict(m, "skills");
            var skill = Dict(chess, "skill");
            var id = Str(Get(Dict(chess, "assets"), "skillIcon")) ?? Str(Get(skill, "iconId")) ?? Str(Get(skill, "skillId"));
            if (skills != null && id != null && Json.Truthy(Get(skills, id))) return Str(Get(skills, id));
            var byId = Dict(m, "skillsById");
            var alt = byId != null && Str(Get(skill, "skillId")) is string sid ? Str(Get(byId, sid)) : null;
            if (skills != null && alt != null && Json.Truthy(Get(skills, alt))) return Str(Get(skills, alt));
            return UiUrl(m, "skillIcon/empty");
        }

        public static string SkillRecordIconUrl(object m, Dictionary<string, object> skill, bool empty = true)
        {
            var skills = Dict(m, "skills");
            foreach (var raw in new[] { Str(Get(skill, "iconId")), Str(Get(skill, "skillId")) })
            {
                if (skills != null && raw != null && Json.Truthy(Get(skills, raw))) return Str(Get(skills, raw));
            }
            var byId = Dict(m, "skillsById");
            var alt = byId != null && Str(Get(skill, "skillId")) is string sid ? Str(Get(byId, sid)) : null;
            if (skills != null && alt != null && Json.Truthy(Get(skills, alt))) return Str(Get(skills, alt));
            return empty ? UiUrl(m, "skillIcon/empty") : null;
        }

        static readonly Dictionary<string, string> PROF_KEY = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["PIONEER"] = "pioneer", ["WARRIOR"] = "warrior", ["TANK"] = "tank", ["SNIPER"] = "sniper",
            ["CASTER"] = "caster", ["MEDIC"] = "medic", ["SUPPORT"] = "support", ["SPECIAL"] = "special",
        };

        public static string ProfIconUrl(object m, object profession)
        {
            var key = JsUpper(profession is string ps ? ps : "");
            if (!PROF_KEY.TryGetValue(key, out var k)) return null;
            return StrGet(Dict(Dict(m, "prof"), "icon"), k);
        }

        static string JsUpper(string s) => s.ToUpperInvariant();

        public static string SubProfIconUrl(object m, Dictionary<string, object> chess)
        {
            var sub = Dict(Dict(m, "prof"), "sub");
            if (sub == null) return null;
            var raw = Str(Get(Dict(chess, "assets"), "subProfIcon"));
            var id = raw != null
                ? SUB_SUFFIX.Replace(SUB_PREFIX.Replace(raw, ""), "")
                : Str(Get(chess, "subProfessionId"));
            return id != null ? Str(Get(sub, id)) : null;
        }

        public static string BondIconUrl(object m, string bondId)
            => bondId != null && bondId.Length > 0 ? Str(Get(Dict(m, "bonds"), bondId)) : null;

        public static string BandIconUrl(object m, string bandId)
            => bandId != null && bandId.Length > 0 ? Str(Get(Dict(m, "bands"), bandId)) : null;

        public static string ItemIconUrl(object m, object item)
        {
            var items = Dict(m, "items");
            if (items == null) return null;
            if (item is string s) return Str(Get(items, s));
            return StrGet(items, Str(Get(item, "iconId"))) ?? StrGet(items, Str(Get(item, "trapId")));
        }

        public static string EnemyIconUrl(object m, string enemyKey)
        {
            var e = enemyKey != null ? Dict(Dict(m, "enemies"), enemyKey) : null;
            if (Json.Truthy(Get(e, "icon"))) return Str(Get(e, "icon"));
            var baseKey = enemyKey != null ? ENEMY_SUFFIX.Replace(enemyKey, "") : null;
            return baseKey != null && baseKey != enemyKey ? Str(Get(Dict(Dict(m, "enemies"), baseKey), "icon")) : null;
        }

        public static string TokenAvatarUrl(object m, string tokenId)
        {
            if (string.IsNullOrEmpty(tokenId)) return null;
            var tokens = Dict(m, "tokens");
            var t = tokenId != null ? Dict(tokens, tokenId) : null;
            if (Json.Truthy(Get(t, "avatar"))) return Str(Get(t, "avatar"));
            if (Json.Truthy(Get(t, "owner")))
                return Str(Get(Dict(Dict(m, "chars"), (string)Get(t, "owner")), "avatar"));
            // 地图干员 / 敌人当召唤物出场：没有 token 图时用自身头像 / 敌人图标（0.4 assets.js unitPictureUrl 同判）。
            if (tokenId.StartsWith("char_", StringComparison.Ordinal))
                return Str(Get(Dict(Dict(m, "chars"), tokenId), "avatar"));
            if (tokenId.StartsWith("enemy_", StringComparison.Ordinal))
                return Str(Get(Dict(Dict(m, "enemies"), tokenId), "icon"));
            return null;
        }

        public static string FactionIconUrl(object m, string iconId)
            => iconId != null && iconId.Length > 0 ? UiUrl(m, "enemyTypeIcon/" + iconId) : null;

        public static string TitleIconUrl(object m, string picId)
            => picId != null && picId.Length > 0 ? UiUrl(m, "titleIcon/" + picId) : null;

        static readonly Dictionary<char, string> GREEK = new Dictionary<char, string>
        {
            ['α'] = "a", ['β'] = "b", ['γ'] = "g", ['δ'] = "d", ['Δ'] = "d",
        };

        /// <summary>官方模组类型图标（local-assets.json groups.module，大小写不敏感）。</summary>
        public static string ModuleTypeIconUrl(object local, string typeName)
        {
            var g = Dict(Dict(local, "groups"), "module");
            var t = typeName != null ? typeName.Trim() : null;
            if (g == null || string.IsNullOrEmpty(t)) return null;
            var exact = Str(Get(Dict(g, t), "path"));
            if (exact != null) return exact;
            var index = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in g)
            {
                var p = Str(Get(Obj(kv.Value), "path"));
                var lower = kv.Key.ToLowerInvariant();
                if (p != null && !index.ContainsKey(lower)) index[lower] = p;
            }
            var key = GREEK_CHARS.Replace(t, m => GREEK.TryGetValue(m.Value[0], out var r) ? r : m.Value).ToLowerInvariant();
            return index.TryGetValue(key, out var hit) ? hit : null;
        }

        /// <summary>m.private.effects 一项的图标。</summary>
        public static string EffectIconUrl(object m, Dictionary<string, object> eff)
        {
            var kind = Get(eff, "iconKind");
            var id = Str(Get(eff, "iconId"));
            if (Equals(kind, "band"))
                return BandIconUrl(m, id) ?? (id != null && id.StartsWith("icon_", StringComparison.Ordinal)
                    ? BandIconUrl(m, "band_" + id.Substring(5)) : null);
            if (Equals(kind, "item")) return ItemIconUrl(m, id);
            if (Equals(kind, "garrison"))
                return UiUrl(m, "garrisonTypeIcon/" + (id ?? "s_icon_bond")) ?? UiUrl(m, "garrisonTypeIcon/s_icon_bond");
            if (Equals(kind, "team"))
                return UiUrl(m, "buffIcon/" + (id != null && id.StartsWith("icon_", StringComparison.Ordinal) ? id : "icon_team_buff"));
            if (Equals(kind, "choice"))
                return UiUrl(m, "buffIcon/" + (id != null && id.StartsWith("icon_", StringComparison.Ordinal) ? id : "icon_player_buff"));
            return id != null ? UiUrl(m, "buffIcon/" + id) : null;
        }
    }
}

