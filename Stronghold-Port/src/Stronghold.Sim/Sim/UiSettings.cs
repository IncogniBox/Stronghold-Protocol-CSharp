// Stronghold.Sim / UiSettings.cs
//
// 逐行移植自 public/js/ui/gameLogic/settings.js：设置默认值与清洗。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class UiSettings
    {
        /// <summary>设置 →「文字大小」。</summary>
        public static readonly string[] TEXT_SIZES = { "sm", "md", "lg", "xl" };
        /// <summary>设置「官方特效」的取值。</summary>
        public static readonly string[] OFFICIAL_FX_MODES = { "auto", "off", "lite", "full" };
        /// <summary>shared/constants.js 的配音语言。</summary>
        public static readonly string[] VOICE_LANGS = { "cn", "jp", "en", "kr" };
        /// <summary>`VOICE_PICKS`：逐干员覆盖可存的值（含 `native`）。</summary>
        public static readonly string[] VOICE_PICKS = { "cn", "jp", "en", "kr", "native" };
        public const string DEFAULT_VOICE_LANG = "cn";

        /// <summary>设置 →「画质」：键 + 文案（N_ 的 msgid）。</summary>
        public static readonly List<object> QUALITY_OPTIONS = Rows(
            ("low", "低"), ("medium", "中"), ("high", "高"));

        /// <summary>设置 →「官方特效」：关 / 精简 / 完整（'auto' 只是存储值，显示时解析成档位）。</summary>
        public static readonly List<object> OFFICIAL_FX_OPTIONS = Rows(
            ("off", "关"), ("lite", "精简"), ("full", "完整"));

        /// <summary>设置 →「文字大小」：一步 TEXT_SIZES 与它的文案（小 = 设计稿自己的尺寸）。</summary>
        public static readonly List<object> TEXT_SCALE_OPTIONS = Rows(
            ("sm", "小"), ("md", "中"), ("lg", "大"), ("xl", "特大"));

        /// <summary>每种配音按钮的 `lang` 属性（名字用什么文字写）。</summary>
        public static readonly Dictionary<string, object> VOICE_LANG_TAGS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["cn"] = "zh", ["jp"] = "ja", ["en"] = "en", ["kr"] = "ko",
        };

        /// <summary>可改绑快捷键的名字（msgid），按动作。</summary>
        public static readonly Dictionary<string, object> HOTKEY_NAMES = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["buy"] = "购买鼠标指向的商品", ["refresh"] = "刷新商店", ["freeze"] = "冻结 / 解冻商店",
            ["levelUp"] = "升级调度中心", ["retreat"] = "撤退干员（选中优先）",
            ["sell"] = "出售干员（选中优先）", ["ready"] = "准备就绪 / 暂停（独立模拟）",
        };

        /// <summary>问题反馈的去处（以上游 issue 追踪器的纯文本显示）。</summary>
        public const string ISSUES_URL = "https://github.com/sganggs/Stronghold-Protocol/issues";

        /// <summary>「复制诊断信息」的结果行（msgid，显示时才翻译）。</summary>
        public static readonly Dictionary<string, object> DIAG_NOTES = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["copied"] = "已复制诊断信息，可以粘贴到 GitHub issue 中",
            ["refused"] = "无法写入剪贴板，请手动复制下面的内容",
        };

        static List<object> Rows(params (string key, string label)[] rows)
            => rows.Select(r => (object)new List<object> { r.key, r.label }).ToList();

        static List<object> Pair(double key, string label) => new List<object> { key, label };

        static readonly string[] QUALITIES = { "high", "medium", "low" };
        static readonly Regex CHAR_ID = new Regex("^char_[0-9]+_[a-z0-9]+$", RegexOptions.CultureInvariant);
        const int VOICE_OVERRIDE_MAX = 512;

        /// <summary>设置默认值（0.4 `DEFAULT_SETTINGS`）。</summary>
        public static Dictionary<string, object> DefaultSettings() => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["bgm"] = 0.6, ["sfx"] = 0.8, ["voice"] = 0.8,
            ["voiceLang"] = DEFAULT_VOICE_LANG, ["voiceNative"] = false,
            ["voiceOverrides"] = new Dictionary<string, object>(StringComparer.Ordinal),
            ["muted"] = false, ["damageNumbers"] = true, ["officialDamageNumbers"] = false,
            ["ammoEnergyCount"] = false, ["fullscreenWakeLock"] = false, ["bondTimers"] = false,
            ["combatMetrics"] = false, ["watchDuringBattle"] = false, ["prepDeployFold"] = true,
            ["quality"] = "high", ["officialFx"] = "auto", ["otherSkins"] = true,
            ["textSize"] = "sm", ["arknightsCursor"] = false, ["uiTheme"] = "", ["themeMotion"] = true,
            ["themeOwnUi"] = true,
            ["shopSkillIcon"] = false, ["shopMarkStandIn"] = true, ["shopMarkProgress"] = true,
            ["shopFoldRewardHint"] = false, ["classicUi"] = false,
            ["keys"] = UiShortcuts.DefaultHotkeys(),
        };

        public static readonly Dictionary<string, object> DEFAULT_SETTINGS = DefaultSettings();

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static object Get(object o, string k)
            => o is Dictionary<string, object> d ? Get(d, k) : null;

        static bool IsObj(object v) => GameLogicShared.IsObj(v);

        static bool BoolOr(Dictionary<string, object> r, string k, object dflt)
            => Get(r, k) is bool b ? b : (bool)dflt;

        static bool AmmoEnergyCountOf(Dictionary<string, object> r)
        {
            if (Get(r, "ammoEnergyCount") is bool b) return b;
            return Equals(Get(r, "ammoCount"), true) || Equals(Get(r, "mysticEnergy"), true);
        }

        /// <summary>`sanitizeVoiceOverrides`：charId → 一种 VOICE_PICKS（取前 512 条）。</summary>
        public static Dictionary<string, object> SanitizeVoiceOverrides(object raw)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!(raw is Dictionary<string, object> r)) return outp;
            int n = 0;
            foreach (var kv in r)
            {
                if (n >= VOICE_OVERRIDE_MAX) break;
                n++;
                if (!CHAR_ID.IsMatch(kv.Key) || kv.Key.Length > 80) continue;
                if (!(kv.Value is string v) || !VOICE_PICKS.Contains(v)) continue;
                outp[kv.Key] = v;
            }
            return outp;
        }

        /// <summary>`voiceLangFor(charId, globalLang, overrides, opts)`：这个干员说哪种配音。</summary>
        public static string VoiceLangFor(object charId, object globalLang, object overrides, object opts = null)
        {
            object own = null;
            if (overrides is Dictionary<string, object> ov && TryKey(charId, out var key) && ov.TryGetValue(key, out var v)) own = v;
            object audio = Get(opts, "audio");
            if (audio == null)
                return own is string ownStr && (ownStr == "cn" || ownStr == "jp")
                    ? ownStr : (globalLang as string) == "jp" ? "jp" : "cn";
            if (own is string os && VOICE_PICKS.Contains(os) && HasVoiceTree(audio, charId, os)) return os;
            if (Equals(Get(opts, "native"), true) && HasVoiceTree(audio, charId, "native")) return "native";
            string global = globalLang is string g && VOICE_LANGS.Contains(g) ? g : "cn";
            if (global == "cn" || HasVoiceTree(audio, charId, global)) return global;
            return "cn";
        }

        static bool TryKey(object charId, out string key)
        {
            key = charId is string s ? s : charId == null ? null : DataUtils.JsString(charId);
            return key != null;
        }

        static bool HasVoiceTree(object audio, object charId, string lang)
        {
            string tree = lang == "cn" ? "voice" : lang == "jp" ? "voiceJp"
                : lang == "en" ? "voiceEn" : lang == "kr" ? "voiceKr" : "voiceNative";
            if (!TryKey(charId, out var key)) return false;
            var slots = Get(Get(audio, tree), key);
            return slots is Dictionary<string, object> d && d.Count > 0;
        }

        /// <summary>清洗持久化的设置。</summary>
        public static Dictionary<string, object> SanitizeSettings(object raw)
        {
            var r = IsObj(raw) && !(raw is List<object>) ? raw as Dictionary<string, object> : null;
            double Vol(object v, double d)
            {
                double n = v is double dd ? dd : v is int ii ? ii : double.NaN;
                if (double.IsNaN(n) || double.IsInfinity(n)) return d;
                return GameLogicShared.Clamp(Math.Floor(n * 100 + 0.5) / 100, 0, 1);
            }
            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["bgm"] = Vol(Get(r, "bgm"), (double)DEFAULT_SETTINGS["bgm"]),
                ["sfx"] = Vol(Get(r, "sfx"), (double)DEFAULT_SETTINGS["sfx"]),
                ["voice"] = Vol(Get(r, "voice"), (double)DEFAULT_SETTINGS["voice"]),
                ["voiceLang"] = Get(r, "voiceLang") is string vl && VOICE_LANGS.Contains(vl) ? vl : DEFAULT_SETTINGS["voiceLang"],
                ["voiceNative"] = Equals(Get(r, "voiceNative"), true),
                ["voiceOverrides"] = SanitizeVoiceOverrides(Get(r, "voiceOverrides")),
                ["muted"] = BoolOr(r, "muted", DEFAULT_SETTINGS["muted"]),
                ["damageNumbers"] = BoolOr(r, "damageNumbers", DEFAULT_SETTINGS["damageNumbers"]),
                ["officialDamageNumbers"] = BoolOr(r, "officialDamageNumbers", false),
                ["ammoEnergyCount"] = AmmoEnergyCountOf(r),
                ["bondTimers"] = Equals(Get(r, "bondTimers"), true),
                ["combatMetrics"] = BoolOr(r, "combatMetrics", DEFAULT_SETTINGS["combatMetrics"]),
                ["watchDuringBattle"] = Equals(Get(r, "watchDuringBattle"), true),
                ["prepDeployFold"] = Get(r, "prepDeployFold") is string pv && pv == "partial"
                    ? "partial" : Get(r, "prepDeployFold") is bool pb ? pb : true,
                ["fullscreenWakeLock"] = BoolOr(r, "fullscreenWakeLock", DEFAULT_SETTINGS["fullscreenWakeLock"]),
                ["quality"] = Get(r, "quality") is string q && QUALITIES.Contains(q) ? q : DEFAULT_SETTINGS["quality"],
                ["officialFx"] = Get(r, "officialFx") is string fx && OFFICIAL_FX_MODES.Contains(fx) ? fx : DEFAULT_SETTINGS["officialFx"],
                ["otherSkins"] = !Equals(Get(r, "otherSkins"), false),
                ["textSize"] = Get(r, "textSize") is string ts && TEXT_SIZES.Contains(ts) ? ts : DEFAULT_SETTINGS["textSize"],
                ["arknightsCursor"] = Equals(Get(r, "arknightsCursor"), true),
                ["uiTheme"] = UiThemeOf(Get(r, "uiTheme")),
                ["themeMotion"] = !Equals(Get(r, "themeMotion"), false),
                ["themeOwnUi"] = !Equals(Get(r, "themeOwnUi"), false),
                ["shopSkillIcon"] = Equals(Get(r, "shopSkillIcon"), true),
                ["shopMarkStandIn"] = !Equals(Get(r, "shopMarkStandIn"), false),
                ["shopMarkProgress"] = !Equals(Get(r, "shopMarkProgress"), false),
                ["shopFoldRewardHint"] = Equals(Get(r, "shopFoldRewardHint"), true),
                ["classicUi"] = Equals(Get(r, "classicUi"), true),
                ["keys"] = UiShortcuts.SanitizeHotkeys(Get(r, "keys")),
            };
            return outp;
        }

        static readonly Regex THEME_ID = new Regex("^[a-z0-9][a-z0-9_-]{0,39}$", RegexOptions.CultureInvariant);

        /// <summary>`uiThemeOf`：空 / 内置主题 / 合法插件主题 id，其余回内置。</summary>
        static object UiThemeOf(object raw)
        {
            if (raw == null || Equals(raw, "") || Equals(raw, BuiltinThemeId)) return "";
            return raw is string s && THEME_ID.IsMatch(s) ? s : "";
        }

        /// <summary>内置界面主题的 id（0.4 `BUILTIN_ID`）。</summary>
        public const string BuiltinThemeId = "terminal";

        /// <summary>`applyTextSize(v)` 的值部分：不在四档里就退回 `sm`。</summary>
        public static string ApplyTextSizeValue(object v)
            => v is string s && TEXT_SIZES.Contains(s) ? s : "sm";

        /// <summary>`updateSettings(patch)`：浅合并后重新清洗（与 store 订阅同一条判据）。</summary>
        public static Dictionary<string, object> UpdateSettings(Dictionary<string, object> current,
            Dictionary<string, object> patch)
        {
            var merged = new Dictionary<string, object>(StringComparer.Ordinal);
            if (current != null) foreach (var kv in current) merged[kv.Key] = kv.Value;
            if (patch != null) foreach (var kv in patch) merged[kv.Key] = kv.Value;
            return SanitizeSettings(merged);
        }

        /// <summary>
        /// 面板唯一的写入口：改一个干员的配音覆盖（`''` / null = 清掉这一格）。
        /// 写入前过同一份清洗，两个方向都要成立（写进去的是它 / 清掉的真的不在），否则一个字都不改。
        /// 返回 `{ ok, settings }`。
        /// </summary>
        public static Dictionary<string, object> SetVoiceLangByChar(Dictionary<string, object> current,
            object charId, object lang)
        {
            object tableObj = Get(current, "voiceOverrides");
            var table = tableObj is Dictionary<string, object> td ? td : new Dictionary<string, object>(StringComparer.Ordinal);
            var next = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in table) next[kv.Key] = kv.Value;
            bool clear = Equals(lang, "") || lang == null;
            string key = charId is string cs ? cs : DataUtils.JsString(charId);
            if (clear) next.Remove(key); else next[key] = lang;
            var judged = SanitizeVoiceOverrides(next);
            bool survived = clear
                ? !judged.ContainsKey(key)
                : judged.TryGetValue(key, out var got) && StrictEq(got, lang);
            if (!survived) return KitShared.M("ok", false, "settings", current);
            var patch = KitShared.M("voiceOverrides", judged);
            return KitShared.M("ok", true, "settings", UpdateSettings(current, patch));
        }

        static bool StrictEq(object a, object b)
        {
            if (ReferenceEquals(a, JsJson.Undefined) || ReferenceEquals(b, JsJson.Undefined)) return ReferenceEquals(a, b);
            if (a == null || b == null) return a == null && b == null;
            if (a is string sa) return b is string sb && string.Equals(sa, sb, StringComparison.Ordinal);
            if (a is double da) return b is double db && da == db;
            if (a is bool ba) return b is bool bb && ba == bb;
            return ReferenceEquals(a, b);
        }

        /// <summary>某个可重绑快捷键当前的键名（`hotkeyLabelOf`）。</summary>
        public static string HotkeyLabelOf(Dictionary<string, object> settings, string action)
            => UiShortcuts.HotkeyLabel(KitShared.Get(KitShared.Get(settings, "keys"), action));
    }
}
