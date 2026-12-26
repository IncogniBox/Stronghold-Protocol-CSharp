// Stronghold.Sim.Parity / I18nParity.cs
//
// shared/i18n.js 的文本侧对拍：format（占位符 / 复数 / 列表 / `{ dn }`）、parsePluralForms、pluralCategory、
// 列表分隔符、t() / tName()，外加 shared/constants.js 的 ERR_TEXT 整表。脚本顺序与 tools/dump-i18n.mjs 一致。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    /// <summary>Forge 专属错误码（0.4 上游无对应服务器功能）；公共表对拍时排除。</summary>
    static readonly HashSet<string> I18N_FORK_ERR = new HashSet<string>(StringComparer.Ordinal)
    {
        "MOD_UNKNOWN", "MOD_SET_LOCKED", "MOD_CONSENT_REQUIRED",
        "AUTH_REQUIRED", "BAD_CREDENTIALS", "NAME_TAKEN", "WEAK_PASSWORD",
    };

    static object FormsOut(Dictionary<string, string> f)
    {
        if (f == null) return null;
        var outp = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in f) outp[kv.Key] = kv.Value;
        return outp;
    }

    static int CompareI18n(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var format = spec.GetProperty("format").EnumerateArray().Select(f =>
            {
                object tpl = f.GetProperty("tpl").ValueKind == JsonValueKind.Null ? null : f.GetProperty("tpl").GetString();
                object prms = f.GetProperty("params").ValueKind == JsonValueKind.Null ? null : FromJson(f.GetProperty("params"));
                string lang = f.GetProperty("lang").ValueKind == JsonValueKind.Null ? null : f.GetProperty("lang").GetString();
                return (object)I18n.Format(tpl, prms, lang);
            }).ToList();

            var forms = spec.GetProperty("forms").EnumerateArray()
                .Select(x => (object)FormsOut(I18n.ParsePluralForms(x.GetString()))).ToList();

            var plural = spec.GetProperty("plural").EnumerateArray()
                .Select(p => (object)I18n.PluralCategory(p[0].GetString(), p[1].GetDouble())).ToList();

            var listSep = spec.GetProperty("langs").EnumerateArray().Select(l =>
                (object)I18n.Format("{a}", new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["a"] = new List<object> { "x", "y" },
                }, l.GetString())).ToList();

            var t = spec.GetProperty("tCases").EnumerateArray().Select(cs =>
            {
                object id = cs.GetProperty("id").ValueKind == JsonValueKind.Null ? null : cs.GetProperty("id").GetString();
                object prms = cs.GetProperty("params").ValueKind == JsonValueKind.Null ? null : FromJson(cs.GetProperty("params"));
                return (object)I18n.T(id, prms);
            }).ToList();

            I18n.NameResolver = (name, lang) => "<" + lang + ">" + name;
            var tNames = spec.GetProperty("tNames").EnumerateArray().Select(tn =>
            {
                object name = tn.GetProperty("name").ValueKind == JsonValueKind.Null ? null : tn.GetProperty("name").GetString();
                string lang = tn.GetProperty("lang").ValueKind == JsonValueKind.Null ? null : tn.GetProperty("lang").GetString();
                return (object)I18n.TName(name, lang);
            }).ToList();
            I18n.NameResolver = null;

            var errText = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in ErrText.ALL)
                if (!I18N_FORK_ERR.Contains(kv.Key)) errText[kv.Key] = kv.Value;

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["format"] = format, ["forms"] = forms, ["plural"] = plural, ["listSep"] = listSep,
                ["t"] = t, ["tName"] = tNames, ["errText"] = errText,
            };
            CheckStr("i18n", Canon(outs), c.GetProperty("out").GetString());
            n++;

            // 整表逐个错误码（Canon 的对象顺序已排序，这里再加一层逐键断言）
            foreach (var kv in spec.GetProperty("errText").EnumerateObject())
                EqOrFail("errText." + kv.Name, ErrText.Text(kv.Name), kv.Value.GetString());
            EqOrFail("errText.count", errText.Count.ToString(), spec.GetProperty("errText").EnumerateObject().Count().ToString());
        }
        Console.WriteLine("i18n text: " + n + " 项");
        return n;
    }

    static void EqOrFail(string what, string got, string want)
    {
        if (got != want) Fail("i18n " + what + " got=" + got + " want=" + want);
    }
}
