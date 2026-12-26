// Stronghold.Sim / OperatorVoice.cs
//
// 逐行移植自 public/js/ui/operatorVoice.js 的 `operatorVoiceOptions`：一格里能选的配音——跟随全局、这台服务器
// 真的有的语言树、native（若也有树），以及「存过但这台没有」的那一项标成 unavailable 留在列表里。
// 语言表 / 语言名 / VOICE_PICKS / VOICE_TREES 都由宿主注入（voicePrefs.js 不在本快照里）；列表本体留在宿主。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class OperatorVoice
    {
        /// <summary>`VOICE_LANG_NAMES`：官方四语的下拉名（0.4 里是模块常量）。</summary>
        public static readonly Dictionary<string, string> VOICE_LANG_NAMES = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["cn"] = "中文", ["jp"] = "日本語", ["en"] = "English", ["kr"] = "한국어",
        };

        /// <summary>官方 `voiceLangType` 码 → 下拉里显示的名字（自备配音那一格）。</summary>
        public static readonly Dictionary<string, string> NATIVE_NAMES = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["ITA"] = "意大利语",
            ["GER"] = "德文",
            ["RUS"] = "俄文",
            ["FRE"] = "法语",
            ["SPA"] = "西班牙语",
            ["CN_TOPOLECT"] = "中文-方言",
        };

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>这台服务器真的有这个干员的这一路配音（看树，不看声明）。</summary>
        public static bool HasTree(object audioManifest, string charId, string lang,
            IDictionary<string, string> voiceTrees)
        {
            string key = lang == "cn" ? "voice"
                : voiceTrees != null && voiceTrees.TryGetValue(lang, out var tree) ? tree : null;
            if (key == null) return false;
            var slots = Get(Get(audioManifest as Dictionary<string, object>, key) as Dictionary<string, object>, charId);
            return slots is Dictionary<string, object> sd && sd.Count > 0;
        }

        static string NativeLabel(object audioManifest, string charId)
        {
            object type = Get(Get(audioManifest as Dictionary<string, object>, "voiceNativeLangType")
                as Dictionary<string, object>, charId);
            return type is string t && NATIVE_NAMES.TryGetValue(t, out var name) ? I18n.T(name) : I18n.T("本土语言");
        }

        /// <summary>一个干员的配音下拉项（`saved` 是存下来的覆盖值，空 = 跟随全局）。</summary>
        public static List<Dictionary<string, object>> Options(object audioManifest, string charId, string saved,
            List<string> voiceLangs, IDictionary<string, string> langNames,
            IList<object> voicePicks, IDictionary<string, string> voiceTrees)
        {
            var options = new List<Dictionary<string, object>>
            {
                Option("", I18n.T("跟随全局"), false),
            };
            foreach (var lang in voiceLangs ?? new List<string>())
                if (HasTree(audioManifest, charId, lang, voiceTrees))
                    options.Add(Option(lang, langNames != null && langNames.TryGetValue(lang, out var nm) ? nm : lang, false));
            if (HasTree(audioManifest, charId, "native", voiceTrees))
                options.Add(Option("native", NativeLabel(audioManifest, charId), false));
            if (Json.Truthy(saved) && (voicePicks ?? new List<object>()).Contains(saved)
                && !options.Exists(o => Equals(o["value"], saved)))
            {
                string name = saved == "native" ? I18n.T("本土语言")
                    : (langNames != null && langNames.TryGetValue(saved, out var ln) ? ln : saved);
                options.Add(Option(saved, name + I18n.T("（此服务器没有）"), true));
            }
            return options;
        }

        static Dictionary<string, object> Option(string value, string label, bool unavailable)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["value"] = value, ["label"] = label, ["unavailable"] = unavailable,
            };
    }
}
