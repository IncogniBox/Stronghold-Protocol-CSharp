// Stronghold.Sim / UiShortcuts.cs
//
// 逐行移植自 public/js/ui/gameLogic/shortcuts.js：对局内快捷键与玩家的键位表。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class UiShortcuts
    {
        /// <summary>设置里可改绑的快捷键（顺序即设置页顺序；Esc 固定）。</summary>
        public static readonly string[] HOTKEY_ACTIONS = { "buy", "refresh", "freeze", "levelUp", "retreat", "sell", "ready" };

        /// <summary>每个动作的默认键（KeyboardEvent.code）。</summary>
        public static Dictionary<string, object> DefaultHotkeys() => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["buy"] = "KeyW", ["refresh"] = "KeyR", ["freeze"] = "KeyF", ["levelUp"] = "KeyD",
            ["retreat"] = "KeyQ", ["sell"] = "KeyX", ["ready"] = "Space",
        };

        /// <summary>默认键表（只读用途；要改请复制）。</summary>
        public static readonly Dictionary<string, object> DEFAULT_HOTKEYS = DefaultHotkeys();

        static readonly Dictionary<string, string> KEY_OF = BuildKeyOf();
        static readonly Dictionary<string, string> CODE_OF = KEY_OF.ToDictionary(kv => kv.Value, kv => kv.Key, StringComparer.Ordinal);

        static Dictionary<string, string> BuildKeyOf()
        {
            var m = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ") m["Key" + c] = c.ToString().ToLowerInvariant();
            foreach (var c in "0123456789") m["Digit" + c] = c.ToString();
            m["Space"] = " "; m["Backquote"] = "`"; m["Minus"] = "-"; m["Equal"] = "=";
            m["BracketLeft"] = "["; m["BracketRight"] = "]"; m["Backslash"] = "\\"; m["Semicolon"] = ";";
            m["Quote"] = "'"; m["Comma"] = ","; m["Period"] = "."; m["Slash"] = "/";
            foreach (var k in new[] { "Delete", "Insert", "Home", "End", "PageUp", "PageDown" }) m[k] = k;
            return m;
        }

        static readonly HashSet<string> MODIFIER_KEYS = new HashSet<string>(StringComparer.Ordinal)
        {
            "Shift", "Control", "Alt", "AltGraph", "Meta", "OS", "Super", "Hyper", "Fn", "FnLock", "CapsLock",
            "NumLock", "ScrollLock", "Symbol", "SymbolLock",
        };

        const string CONTROL =
            "button, a[href], input, select, textarea, summary, [contenteditable=\"\"], [contenteditable=\"true\"], "
            + "[role=\"button\"], [role=\"link\"], [role=\"checkbox\"], [role=\"switch\"], [role=\"tab\"], "
            + "[role=\"menuitem\"], [role=\"option\"]";

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool IsObj(object v) => GameLogicShared.IsObj(v);

        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>这个 code 能否作为快捷键。</summary>
        public static bool IsBindableCode(object code) => code is string s && KEY_OF.ContainsKey(s);

        /// <summary>键的显示名（'KeyQ' → 'Q'，'Space'，'Delete'）。</summary>
        public static string HotkeyLabel(object code)
        {
            if (!IsBindableCode(code)) return "";
            var c = (string)code;
            if (c == "Space") return "Space";
            var k = KEY_OF[c];
            return k.Length == 1 ? k.ToUpperInvariant() : k;
        }

        static string KeyValue(Dictionary<string, object> e)
        {
            var k = Get(e, "key");
            if (!(k is string s)) return "";
            return s.Length == 1 ? s.ToLowerInvariant() : s;
        }

        static bool HasOwn(Dictionary<string, object> d, string k) => d != null && d.ContainsKey(k);

        /// <summary>清洗持久化的键位表。</summary>
        public static Dictionary<string, object> SanitizeHotkeys(object raw)
        {
            var r = IsObj(raw) && !(raw is List<object>) ? raw as Dictionary<string, object> : null;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var a in HOTKEY_ACTIONS)
                outp[a] = HasOwn(r, a) && IsBindableCode(r[a]) ? r[a] : DEFAULT_HOTKEYS[a];
            if (!HasOwn(r, "buy"))
            {
                var used = new HashSet<string>(HOTKEY_ACTIONS.Where(a => a != "buy")
                    .Select(a => (string)outp[a]), StringComparer.Ordinal);
                foreach (var code in DEFAULT_HOTKEYS.Values.Cast<string>())
                {
                    if (used.Contains(code)) continue;
                    outp["buy"] = code;
                    break;
                }
            }
            var distinct = new HashSet<string>(outp.Values.Cast<string>(), StringComparer.Ordinal);
            return distinct.Count == HOTKEY_ACTIONS.Length ? outp : DefaultHotkeys();
        }

        /// <summary>把 action 绑到 code；被别的动作占用的键做交换。</summary>
        public static Dictionary<string, object> RebindHotkey(Dictionary<string, object> keys, string action, object code)
        {
            var cur = SanitizeHotkeys(keys);
            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["keys"] = cur, ["changed"] = false, ["swapped"] = null,
            };
            if (!HOTKEY_ACTIONS.Contains(action) || !IsBindableCode(code) || Equals(cur[action], code)) return outp;
            string swapped = null;
            foreach (var a in HOTKEY_ACTIONS)
                if (Equals(cur[a], code)) { swapped = a; break; }
            var next = new Dictionary<string, object>(cur, StringComparer.Ordinal) { [action] = code };
            if (swapped != null) next[swapped] = cur[action];
            outp["keys"] = next;
            outp["changed"] = true;
            outp["swapped"] = swapped;
            return outp;
        }

        /// <summary>是不是默认键位。</summary>
        public static bool IsDefaultHotkeys(object keys)
        {
            var k = SanitizeHotkeys(keys);
            return HOTKEY_ACTIONS.All(a => Equals(k[a], DEFAULT_HOTKEYS[a]));
        }

        /// <summary>一次按键对应的可绑定键（先看打出的字符，再看物理键）。</summary>
        public static string HotkeyOf(Dictionary<string, object> e)
        {
            if (CODE_OF.TryGetValue(KeyValue(e), out var typed)) return typed;
            return IsBindableCode(Get(e, "code")) ? (string)Get(e, "code") : null;
        }

        /// <summary>键位表下这次按键触发的动作。</summary>
        public static string ActionForKey(Dictionary<string, object> e, Dictionary<string, object> keys = null)
        {
            var map = keys ?? DEFAULT_HOTKEYS;
            string Find(string code)
            {
                if (code == null) return null;
                foreach (var a in HOTKEY_ACTIONS) if (Equals(map[a], code)) return a;
                return null;
            }
            string typed = CODE_OF.TryGetValue(KeyValue(e), out var t) ? t : null;
            return Find(typed) ?? Find(Get(e, "code") is string c ? c : null);
        }

        /// <summary>设置页等待新键时，这次按键做什么。</summary>
        public static Dictionary<string, object> CaptureHotkey(Dictionary<string, object> e)
        {
            var key = Get(e, "key") is string ks ? ks : "";
            if (key == "Escape") return R("kind", "cancel");
            if (key == "Tab") return R("kind", "leave");
            if (e == null || Truthy(Get(e, "repeat")) || MODIFIER_KEYS.Contains(key)) return R("kind", "ignore");
            string name = key == " " ? "Space"
                : key.Length == 1 ? key.ToUpperInvariant()
                : key.Length > 0 ? key
                : Get(e, "code") is string codeName && codeName.Length > 0 ? codeName : "?";
            if (Truthy(Get(e, "ctrlKey")) || Truthy(Get(e, "metaKey")) || Truthy(Get(e, "altKey")))
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["kind"] = "refuse", ["reason"] = "modifier", ["name"] = name,
                };
            var code = HotkeyOf(e);
            return code != null
                ? new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "key", ["code"] = code }
                : new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["kind"] = "refuse", ["reason"] = "reserved", ["name"] = name,
                };
        }

        static Dictionary<string, object> R(string k, object v)
            => new Dictionary<string, object>(StringComparer.Ordinal) { [k] = v };

        /// <summary>把 keydown 映射成游戏快捷键（或 escape）。</summary>
        public static string ShortcutFor(Dictionary<string, object> e, Dictionary<string, object> keys = null)
        {
            if (e == null || Truthy(Get(e, "ctrlKey")) || Truthy(Get(e, "metaKey")) || Truthy(Get(e, "altKey"))) return null;
            var t = Get(e, "target") as Dictionary<string, object>;
            var tag = t != null && Get(t, "tagName") is string tn ? tn.ToUpperInvariant() : "";
            if (tag == "INPUT" || tag == "TEXTAREA" || tag == "SELECT" || Truthy(Get(t, "isContentEditable"))) return null;
            if (Equals(Get(e, "key"), "Escape")) return "escape";
            if (Truthy(Get(e, "repeat"))) return null;
            return ActionForKey(e, keys);
        }

        /// <summary>朝向轮盘是否吞掉这次按键。</summary>
        public static bool FacingSwallows(Dictionary<string, object> e, Dictionary<string, object> keys = null)
            => Equals(Get(e, "key"), " ") || ActionForKey(e, keys) != null;

        /// <summary>朝向轮盘打开时 Enter 做什么。</summary>
        public static string FacingEnter(Dictionary<string, object> e, bool chosen, Func<string, bool> closest = null)
        {
            if (!Equals(Get(e, "key"), "Enter")) return null;
            if (closest != null && closest(".fwheel__cancel")) return "cancel";
            if (closest != null && closest(CONTROL)) return "swallow";
            return chosen ? "commit" : "swallow";
        }

        /// <summary>场上的一次点击是否关闭已打开的详情卡。</summary>
        public static bool ClosesOnFieldPress(Dictionary<string, object> detail)
        {
            var kind = Get(detail, "kind") as string;
            return kind == "piece" || kind == "unit" || kind == "terrain" || kind == "device";
        }

        /// <summary>打开的遮罩是否吞掉快捷键。</summary>
        public static bool ShortcutBlocked(string act, bool modal = false, bool drawer = false)
        {
            if (act == null) return true;
            if (modal) return true;
            return drawer && act != "escape";
        }

        /// <summary>旁观 / 淘汰 / 看别人 / 托管时，准备快捷键失效。</summary>
        public static bool PrepShortcutsSuspended(Dictionary<string, object> s)
        {
            if (s == null) return false;
            return Equals(Get(s, "spectator"), true) || Equals(Get(s, "alive"), false)
                || Equals(Get(s, "watchingOther"), true) || Equals(Get(s, "away"), true)
                || Equals(Get(s, "autoplay"), true);
        }
    }
}
