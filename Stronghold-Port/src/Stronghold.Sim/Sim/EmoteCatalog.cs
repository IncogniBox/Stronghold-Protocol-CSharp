// Stronghold.Sim / EmoteCatalog.cs
//
// 逐行移植自 shared/constants.js 的交流表情目录（36 条：6 套组 × 6）与 public/js/ui/emotes.js 的取美术助手：
// emoteInfo / EMOTE_THEME / EMOTE_LABEL / emoteArtGroup / emoteArtPath / emoteArtUrls / emoteArtUrl /
// emoteUiSprite / artManifestsPending / rememberTheme。`artUrls`、`localAsset`、`savePref`、`data.status`
// 都由宿主注入（data.js 不在参考树里）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed class Emote
    {
        public readonly string id;
        public readonly double sortId;
        public readonly string picId;
        public readonly string label;
        public readonly string themeId;
        public readonly string dir;

        public Emote(string id, double sortId, string picId, string label, string themeId, string dir)
        {
            this.id = id; this.sortId = sortId; this.picId = picId;
            this.label = label; this.themeId = themeId; this.dir = dir;
        }
    }

    public sealed class EmoteTheme
    {
        public readonly string themeId;
        public readonly string dir;
        public readonly double sortId;
        public readonly bool isBasic;
        public readonly string name;
        public readonly List<Emote> emotes;

        public EmoteTheme(string themeId, string dir, double sortId, bool isBasic, string name, List<Emote> emotes)
        {
            this.themeId = themeId; this.dir = dir; this.sortId = sortId;
            this.isBasic = isBasic; this.name = name; this.emotes = emotes;
        }
    }

    public static class EmoteCatalog
    {
        static EmoteTheme Theme(string themeId, string dir, double sortId, bool isBasic, string name,
            params Emote[] emotes)
            => new EmoteTheme(themeId, dir, sortId, isBasic, name, emotes.ToList());

        static Emote E(string id, double sortId, string picId, string label, string themeId, string dir)
            => new Emote(id, sortId, picId, label, themeId, dir);

        static List<EmoteTheme> BuildThemes()
        {
            Emote Emo(string id, double sortId, string picId, string label)
                => new Emote(id, sortId, picId, label, null, null);

            var raw = new List<EmoteTheme>
            {
                Theme("emoticon_autochess_basic", "basic", 100000, true, "表情套组：卫戍协议",
                    Emo("autochess_battle_happy", 1001, "pic_happy_battle", "开心"),
                    Emo("autochess_battle_scared", 1002, "pic_scared_battle", "害怕"),
                    Emo("autochess_battle_sorry", 1003, "pic_sorry_battle", "对不起"),
                    Emo("autochess_battle_thanks", 1004, "pic_thanks_battle", "谢谢"),
                    Emo("autochess_battle_thinking", 1005, "pic_thinking_battle", "思考"),
                    Emo("autochess_battle_nice_cooperate", 1006, "pic_cooperate_battle", "合作愉快")),
                Theme("emoticon_originium_slug", "slug", 1001, false, "表情套组：虫动",
                    Emo("slug_autochess_battle_nice_work", 2001, "pic_nice_work_battle", "合作愉快！"),
                    Emo("slug_autochess_battle_thanks", 2002, "pic_thanks_battle", "谢谢！"),
                    Emo("slug_autochess_battle_sorry", 2003, "pic_sorry_battle", "对不起！"),
                    Emo("slug_autochess_battle_bye", 2004, "pic_bye_battle", "再见！"),
                    Emo("slug_autochess_battle_distrust", 2005, "pic_distrust_battle", "？？？"),
                    Emo("slug_autochess_battle_very_soon", 2006, "pic_very_soon_battle", "很快就好！")),
                Theme("emoticon_autochess_basic_2", "basic_2", 100001, true, "表情套组：卫戍协议",
                    Emo("autochess_battle_noproblem", 1007, "pic_noproblem_battle", "没问题！"),
                    Emo("autochess_battle_respect", 1008, "pic_respect_battle", "敬礼！"),
                    Emo("autochess_battle_call", 1009, "pic_call_battle", "欢呼！"),
                    Emo("autochess_battle_playingcool", 1010, "pic_playingcool_battle", "酷！"),
                    Emo("autochess_battle_sad", 1011, "pic_sad_battle", "伤心"),
                    Emo("autochess_battle_dying", 1012, "pic_dying_battle", "快死了")),
                Theme("emoticon_foolsday_doctor", "fooldoctor", 1002, false, "表情套组：博士士",
                    Emo("autochess_battle_fooldoctor_01", 1020, "pic_fooldoctor_01_battle", "博士士 1"),
                    Emo("autochess_battle_fooldoctor_02", 1021, "pic_fooldoctor_02_battle", "博士士 2"),
                    Emo("autochess_battle_fooldoctor_03", 1022, "pic_fooldoctor_04_battle", "博士士 3"),
                    Emo("autochess_battle_fooldoctor_04", 1023, "pic_fooldoctor_05_battle", "博士士 4"),
                    Emo("autochess_battle_fooldoctor_05", 1024, "pic_fooldoctor_06_battle", "博士士 5"),
                    Emo("autochess_battle_fooldoctor_06", 1025, "pic_fooldoctor_08_battle", "博士士 6")),
                Theme("emoticon_foolsday_amiya", "foolamiya", 1003, false, "表情套组：米米子",
                    Emo("autochess_battle_foolamiya_01", 1040, "pic_foolamiya_01_battle", "米米子 1"),
                    Emo("autochess_battle_foolamiya_02", 1041, "pic_foolamiya_02_battle", "米米子 2"),
                    Emo("autochess_battle_foolamiya_03", 1042, "pic_foolamiya_03_battle", "米米子 3"),
                    Emo("autochess_battle_foolamiya_04", 1043, "pic_foolamiya_04_battle", "米米子 4"),
                    Emo("autochess_battle_foolamiya_05", 1044, "pic_foolamiya_05_battle", "米米子 5"),
                    Emo("autochess_battle_foolamiya_06", 1045, "pic_foolamiya_06_battle", "米米子 6")),
                Theme("emoticon_foolsday_wisdel", "foolwisdel", 1004, false, "表情套组：维维美",
                    Emo("autochess_battle_foolwisdel_01", 1060, "pic_foolwisdel_01_battle", "维维美 1"),
                    Emo("autochess_battle_foolwisdel_02", 1061, "pic_foolwisdel_02_battle", "维维美 2"),
                    Emo("autochess_battle_foolwisdel_03", 1062, "pic_foolwisdel_03_battle", "维维美 3"),
                    Emo("autochess_battle_foolwisdel_04", 1063, "pic_foolwisdel_04_battle", "维维美 4"),
                    Emo("autochess_battle_foolwisdel_05", 1064, "pic_foolwisdel_05_battle", "维维美 5"),
                    Emo("autochess_battle_foolwisdel_06", 1065, "pic_foolwisdel_06_battle", "维维美 6")),
            };
            return raw;
        }

        /// <summary>六套组（轮盘一页一套，顺序即参考表顺序）。</summary>
        public static readonly List<EmoteTheme> THEMES = BuildThemes();

        /// <summary>36 条表情，带 themeId / dir（轮盘顺序）。</summary>
        public static readonly List<Emote> CATALOG = THEMES
            .SelectMany(t => t.emotes.Select(e => E(e.id, e.sortId, e.picId, e.label, t.themeId, t.dir)))
            .ToList();

        /// <summary>协议白名单用的 36 个官方 id。</summary>
        public static readonly List<string> EMOTES = CATALOG.Select(e => e.id).ToList();

        static readonly Dictionary<string, Emote> INDEX = CATALOG
            .GroupBy(e => e.id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        /// <summary>表情的目录记录；未知 id（含非字符串）返回 null。</summary>
        public static Emote EmoteInfo(object id)
            => id is string s && INDEX.TryGetValue(s, out var e) ? e : null;

        /// <summary>表情 id → 套组 id。</summary>
        public static string EmoteThemeOf(object id) => EmoteInfo(id)?.themeId;

        /// <summary>表情 id → 我们的 aria-label（从不显示）。</summary>
        public static string EmoteLabel(object id) => EmoteInfo(id)?.label;

        /// <summary>表情美术在 local-assets.json 里的组（`emoticon/<dir>`），未知 id 返回 null。</summary>
        public static string EmoteArtGroup(object id)
            => EmoteInfo(id) is Emote e ? "emoticon/" + e.dir : null;

        /// <summary>解包美术的规范 URL（`/assets/local/emoticon/<dir>/<picId>.png`），未知 id 返回 null。</summary>
        public static string EmoteArtPath(object id)
            => EmoteInfo(id) is Emote e ? "/assets/local/emoticon/" + e.dir + "/" + e.picId + ".png" : null;

        /// <summary>
        /// 表情官方美术的 URL（本地在前、镜像在后）：`artUrls(emoteArtGroup(id), picId)`。
        /// 未知 id 返回空表（`artUrls` 由宿主注入，data.js 不在参考树里）。
        /// </summary>
        public static List<string> EmoteArtUrls(object id, Func<string, string, List<string>> artUrls)
        {
            var e = EmoteInfo(id);
            if (e == null) return new List<string>();
            return artUrls != null ? artUrls(EmoteArtGroup(id), e.picId) : new List<string>();
        }

        /// <summary>第一张官方美术的 URL，没有就是 null。</summary>
        public static string EmoteArtUrl(object id, Func<string, string, List<string>> artUrls)
        {
            var urls = EmoteArtUrls(id, artUrls);
            return urls.Count > 0 && !string.IsNullOrEmpty(urls[0]) ? urls[0] : null;
        }

        /// <summary>本地 / 镜像两份清单还在路上（loading / idle）；超时或失败算 missing（画字形）。</summary>
        public static bool ArtManifestsPending(Func<string, string> status)
            => new[] { "local", "assets" }.Any(n =>
            {
                string st = status?.Invoke(n);
                return st == "loading" || st == "idle";
            });

        /// <summary>官方表情 UI 贴图（ui/battle：emoji_bubble_bkg / emoji_bkg / emoji_cell_bkg / emoji_btn …）。</summary>
        public static string EmoteUiSprite(string name, Func<string, string, string> localAsset)
            => localAsset != null ? localAsset("ui/battle", name) : null;

        /// <summary>记下发出表情的套组（只认目录里的套组）。返回是否写入。</summary>
        public static bool RememberTheme(object themeId, Action<string, string> savePref)
        {
            if (!THEMES.Any(t => t.themeId is string tid && themeId is string id
                                 && string.Equals(tid, id, StringComparison.Ordinal))) return false;
            savePref?.Invoke("emoteTheme", (string)themeId);
            return true;
        }
    }
}
