// Stronghold.Sim / CallBudgetDecl.cs
//
// 逐行移植自原工程 shared/callBudget.js 的 `parseCallBudgetDecl`（`pack.json.callBudget`，每局每包的调用上限）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class CallBudgetDecl
    {
        public static readonly List<string> CALL_BUDGET_FIELDS = new List<string> { "max" };

        static Dictionary<string, object> Fail(string error, string detail)
            => KitShared.M("ok", false, "error", error, "detail", detail);

        static string JsString(object v) => v == null ? "null" : DataUtils.JsString(v);

        /// <summary>读 `callBudget`：只许收紧（`max ≤ 8000`），闭字段只有 `max`。</summary>
        public static Dictionary<string, object> ParseCallBudgetDecl(object raw)
        {
            if (!(raw is Dictionary<string, object> d))
            {
                var shown = raw == null ? "null" : raw is List<object> ? "an array" : JsTypeof(raw);
                return Fail("CALL_BUDGET_BAD_SHAPE",
                    "\"callBudget\" must be an object with at most one key (max) — got " + shown + ". "
                    + "Write `\"callBudget\": {}` to take the default, or `\"callBudget\": { \"max\": <n> }` to tighten it; a bare boolean carries no budget and would be read as one");
            }
            foreach (var key in d.Keys)
            {
                if (CALL_BUDGET_FIELDS.Contains(key)) continue;
                return Fail("CALL_BUDGET_UNKNOWN_FIELD",
                    "\"callBudget." + key + "\" is not a field of this declaration (max). A key this loader does not know is never read: "
                    + "a declaration that is ignored is worse than a refusal");
            }
            object max = d.ContainsKey("max") ? d["max"] : CallBudget.PACK_CALL_BUDGET_DEFAULT;
            if (!(max is double md) || double.IsNaN(md) || double.IsInfinity(md) || Math.Floor(md) != md || md < 1)
            {
                var shown = max is string ms ? RecordDiff.Stringify(ms) : JsString(max);
                return Fail("CALL_BUDGET_BAD_MAX",
                    "\"callBudget.max\" must be an integer of at least 1 (calls this pack may make per match) — got " + shown + ". "
                    + "A fractional or string value would be a silent disagreement between what the author wrote and what the engine counts");
            }
            if (md > CallBudget.PACK_CALL_BUDGET_DEFAULT)
            {
                return Fail("CALL_BUDGET_TOO_HIGH",
                    "\"callBudget.max\" may only TIGHTEN the budget: " + JsString(max) + " is above the engine default of "
                    + JsString(CallBudget.PACK_CALL_BUDGET_DEFAULT) + " calls per match per pack. "
                    + "A budget that can be raised is not a budget — a pack that needs more than the default must not declare \"callBudget\" at all (that keeps it in the module tier, byte for byte as before)");
            }
            return KitShared.M("ok", true, "decl", KitShared.M("max", max));
        }

        static string JsTypeof(object v)
        {
            if (v == null) return "object";
            if (v is bool) return "boolean";
            if (v is double) return "number";
            if (v is string) return "string";
            return "object";
        }
    }
}
