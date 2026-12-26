namespace Stronghold.Server
{
    /// <summary>
    /// `public/studio/js/gameplayModel.js` 的数据面：内容模板的默认表单值（作者可以改其中每一个）。
    /// </summary>
    internal static class StudioGameplayModel
    {
        /// <summary>`GAMEPLAY_TEMPLATES`：带表单的内容模板。</summary>
        public static readonly string[] Templates = { "bond", "item", "trait", "offers", "rules" };

        public static bool IsGameplay(string template) => template != null && Array.IndexOf(Templates, template) >= 0;

        /// <summary>`gameplayOptions(draft)`：模板默认值 ← 草稿自己的 options（null / 数组按空处理）。</summary>
        public static Dictionary<string, object> Options(Dictionary<string, object> draft)
        {
            string template = draft != null && draft.TryGetValue("template", out var t) ? t as string : null;
            string id = draft != null && draft.TryGetValue("id", out var i) ? i as string : null;
            var outp = Defaults(template, id);
            if (draft != null && draft.TryGetValue("options", out var own) && own is Dictionary<string, object> options)
                foreach (var kv in options) outp[kv.Key] = kv.Value;
            return outp;
        }

        /// <summary>`gameplayHooks(template)`：这个模板可以在演练里触发的钩子。</summary>
        public static readonly string[] BondHooks =
            { "roundStart", "income", "buy", "sell", "refresh", "merge", "levelUp", "battleResult" };
        public static readonly string[] TraitHooks =
            { "gain", "deploy", "roundStart", "buy", "sell", "merge", "levelUp", "battleResult" };
        public static string[] Hooks(string template)
            => template == "bond" ? BondHooks : template == "trait" ? TraitHooks : Array.Empty<string>();

        /// <summary>`bondId`。</summary>
        public static string BondId(string id) => "bond_x_" + (id ?? "").Replace('-', '_') + "_one";

        static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        static List<object> L(params object[] xs) => new List<object>(xs);

        /// <summary>`gameplayDefaults(template, id)`。</summary>
        public static Dictionary<string, object> Defaults(string template, string id)
        {
            var talents = L(D("when", "deploy", "do", L(D("buff", D("mods", D("atkPct", 0.25))))));
            if (template == "bond")
                return D(
                    "name", id, "desc", id, "thresholds", L(1.0, 2.0), "countMode", "BOARD", "isCore", false,
                    "members", L("char_102_texas"), "talents", talents,
                    "prep", L(D("when", "roundStart", "do", L(D("funds", D("amount", 1.0))))),
                    "effectTier", 1.0, "bond", BondId(id));
            if (template == "item")
                return D(
                    "name", id, "base", "chess_item_1_01_e_a", "paired", true,
                    "normal", D("price", 1.0, "tier", 1.0),
                    "elite", D("price", 2.0, "tier", 1.0),
                    "hideInShop", false, "shopExcluded", false, "shopSortId", 10000.0);
            if (template == "trait")
                return D(
                    "charId", "char_102_texas", "desc", id, "translations", D(), "override", false,
                    "spec", D("dsl", 1.0, "talents", talents, "meta", D("on", L())));
            if (template == "offers")
            {
                var cards = new List<object>();
                foreach (var n in new[] { 1.0, 2.0, 3.0 })
                {
                    string s = n == 1 ? "1" : n == 2 ? "2" : "3";
                    cards.Add(D("id", "card-" + s, "name", "+" + s, "desc", "+" + s, "icon", "funds",
                        "apply", D("funds", n)));
                }
                return D(
                    "window", D(
                        "offer", 1.0, "id", "choice", "when", D("at", L("prep"), "rounds", L(1.0)),
                        "windowSec", 30.0, "quorum", "all", "onTimeout", "auto", "defer", L(),
                        "slots", 1.0, "refresh", D("perSlot", 1.0),
                        "options", D("source", "offers/cards.json")),
                    "cards", cards);
            }
            if (template == "rules")
                return D("rules", D(
                    "shopBias", "official", "prepLoadout", "locked", "morphPairing", "official", "unequip", "official"));
            return D();
        }
    }
}
