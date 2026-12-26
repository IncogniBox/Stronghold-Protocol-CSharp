// Stronghold.Sim / Skins.cs
//
// 逐行移植自原工程 public/js/ui/skins.js 的**纯**部分（皮肤目录与选择）。原模块从 data.get('assets') 读清单、
// 并把选择写进 store / localStorage；这里把清单作为第一个参数传入（同样的判定，只是把数据来源显式化）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class Skins
    {
        public const string SKINS_PREF = "skins";
        public const string SKINS_KEY = "skins";
        public const string SKINS_SYNC_KEY = "skinsSync";

        /// <summary>shared/protocol.js 的 SKIN_LIMITS。</summary>
        public static readonly Dictionary<string, object> SKIN_LIMITS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["entries"] = 256.0, ["idLen"] = 64.0, ["charIdLen"] = 64.0,
        };

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static string Str(object v) => v is string s && s.Length > 0 ? s : null;
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>一套皮肤能不能穿：它写了 Spine 模型。</summary>
        public static bool SkinHasModel(object skin)
        {
            if (!IsObj(skin)) return false;
            var spine = Get(skin, "spine");
            if (!IsObj(spine)) return false;
            var front = Get(spine, "front");
            return IsObj(front) && Get(front, "skel") is string;
        }

        /// <summary>`skinHasPictures`：写了任一图片（avatar / avatarE2 / portrait / portraitE2 / illust）。</summary>
        public static bool SkinHasPictures(object skin)
        {
            if (!IsObj(skin)) return false;
            foreach (var k in new[] { "avatar", "avatarE2", "portrait", "portraitE2", "illust" })
                if (Str(Get(skin, k)) != null) return true;
            return false;
        }

        /// <summary>存档选择：非空字符串对，最多 SKIN_LIMITS.entries 条。</summary>
        public static Dictionary<string, object> ParseStoredSkins(object raw)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!IsObj(raw)) return outp;
            double kept = 0;
            foreach (var kv in (Dictionary<string, object>)raw)
            {
                if (kept >= (double)SKIN_LIMITS["entries"]) break;
                if (Str(kv.Key) == null || Str(kv.Value) == null) continue;
                outp[kv.Key] = kv.Value;
                kept++;
            }
            return outp;
        }

        /// <summary>某干员的全部外观（默认一行在最前）。</summary>
        public static List<object> AvailableSkins(object manifest, string charId)
        {
            var id = Str(charId);
            var outp = new List<object>();
            if (id == null) return outp;
            var chars = Get(manifest, "chars");
            var rec = IsObj(chars) ? Get(chars, id) : null;
            if (!Truthy(rec)) return outp;
            var ownIllust = Str(Get(rec, "illust"));
            var ownPortrait = Str(Get(rec, "portrait"));
            var ownAvatar = Str(Get(rec, "avatar"));

            var skins = Get(rec, "skins");
            if (IsObj(skins))
            {
                foreach (var kv in (Dictionary<string, object>)skins)
                {
                    if (Str(kv.Key) == null || !IsObj(kv.Value)) continue;
                    var skin = kv.Value;
                    var ownPortraitArt = Str(Get(skin, "portrait"));
                    var ownPortraitE2 = Str(Get(skin, "portraitE2"));
                    var ownIllustArt = Str(Get(skin, "illust"));
                    var ownAvatarArt = Str(Get(skin, "avatar"));
                    var ownAvatarE2 = Str(Get(skin, "avatarE2"));
                    var ownArt = ownPortraitArt ?? ownPortraitE2 ?? ownIllustArt;
                    var portrait = ownArt ?? ownPortrait;
                    var avatar = ownAvatarArt ?? ownAvatarE2 ?? ownIllustArt ?? ownAvatar;
                    var illust = ownIllustArt ?? portrait;
                    bool hasModel = SkinHasModel(skin);
                    bool playable = hasModel || SkinHasPictures(skin);
                    outp.Add(KitShared.M(
                        "id", kv.Key,
                        "name", Str(Get(skin, "name")) ?? kv.Key,
                        "group", Str(Get(skin, "group")) ?? "",
                        "playable", playable,
                        "pictureOnly", playable && !hasModel,
                        "portrait", portrait,
                        "avatar", avatar,
                        "illust", illust,
                        "fallbackArt", ownArt == null && ownAvatarArt == null && ownAvatarE2 == null,
                        "own", false));
                }
            }
            outp.Insert(0, KitShared.M(
                "id", "", "name", "", "group", "", "playable", true,
                "portrait", ownIllust ?? ownPortrait,
                "avatar", ownAvatar,
                "illust", ownIllust ?? ownPortrait,
                "fallbackArt", false, "own", true));
            return outp;
        }

        /// <summary>整份清单里有没有任何一件能穿的外观。</summary>
        public static bool HasAnySkinChoices(object manifest)
        {
            var chars = Get(manifest, "chars");
            if (!IsObj(chars)) return false;
            foreach (var kv in (Dictionary<string, object>)chars)
                if (HasSkinChoices(manifest, kv.Key)) return true;
            return false;
        }

        /// <summary>单个干员：默认之外至少有一件能穿的外观。</summary>
        public static bool HasSkinChoices(object manifest, string charId)
        {
            foreach (var row in AvailableSkins(manifest, charId))
            {
                var d = row as Dictionary<string, object>;
                if (!(bool)Get(d, "own") && (bool)Get(d, "playable")) return true;
            }
            return false;
        }

        /// <summary>某干员实际穿的外观（存档 id 不在可穿列表里 → null = 默认）。</summary>
        public static string ChosenSkin(object manifest, string charId, object entries)
        {
            var id = Str(charId);
            if (id == null) return null;
            var want = Str(Get(entries, id));
            if (want == null) return null;
            foreach (var row in AvailableSkins(manifest, id))
            {
                var d = row as Dictionary<string, object>;
                if (!(bool)Get(d, "own") && (bool)Get(d, "playable") && Equals(Get(d, "id"), want)) return want;
            }
            return null;
        }
    }
}
