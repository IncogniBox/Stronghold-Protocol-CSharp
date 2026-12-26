// Stronghold.Sim / AbilityLines.cs
//
// 逐行移植自原工程 public/js/ui/abilityLines.js（敌人卡片的能力行：SILENCE 格式在沉默时置灰）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class AbilityLines
    {
        static object Get(object o, string k) => KitShared.Get(o, k);

        /// <summary>abilities → [{ text, off }]（沉默时 SILENCE 行关掉）。</summary>
        public static List<object> AbilityRows(object abilities, bool silenced)
        {
            var outp = new List<object>();
            var list = abilities as List<object> ?? new List<object>();
            foreach (var a in list)
            {
                object text;
                if (a is string) text = a;
                else
                {
                    var raw = Get(a, "textRaw");
                    text = Json.Truthy(raw) ? raw : (Json.Truthy(Get(a, "text")) ? Get(a, "text") : "");
                }
                bool off = silenced && a is Dictionary<string, object> d && Equals(Get(d, "format"), "SILENCE");
                outp.Add(KitShared.M("text", text, "off", off));
            }
            return outp;
        }
    }
}
