// Stronghold.Sim.Parity / GoldenSnaps.cs
//
// tools/golden.mjs 的逐秒快照哈希链（`snaps`）：每 30 tick 取一次 `b.snapshot()`，按 canon 子集
// （t/dp/dps/killed/total/boss/units/down/elem，单位 id 按首次出现重编号）做 FNV-1a，每 300 tick 把窗口哈希
// 串进链、输出一个 8 位十六进制；结束时不满一窗也收尾。字符串必须与 JS 的 `JSON.stringify` 逐字节相同 ——
// 所以这里自带一个按 JS 语义写数字 / 转义字符串的序列化器。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

static partial class Program
{
    const uint FnvOffset = 0x811c9dc5;

    static uint Fnv(string s, uint h = FnvOffset)
    {
        foreach (char c in s)
        {
            h ^= c;
            h = unchecked(h * 16777619u);
        }
        return h;
    }

    static string Hex8(uint h) => h.ToString("x8", CultureInfo.InvariantCulture);

    static object SnapGet(Dictionary<string, object> d, string k)
        => d != null && d.TryGetValue(k, out var v) ? v : null;

    /// <summary>`JSON.stringify` 的数字：整数不带小数点；非有限 → null（与 JSON.stringify 一致）。</summary>
    static string JsNum(double d)
    {
        if (double.IsNaN(d) || double.IsInfinity(d)) return "null";
        if (d == 0) return "0";
        if (d == Math.Floor(d) && Math.Abs(d) < 1e15) return ((long)d).ToString(CultureInfo.InvariantCulture);
        return d.ToString("R", CultureInfo.InvariantCulture);
    }

    static string JsStr(string s)
    {
        var sb = new StringBuilder(s.Length + 2);
        sb.Append('"');
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }

    /// <summary>按插入顺序序列化（JS 对象的键序；字典在只增不改时是插入序）。</summary>
    static string JsStringify(object v)
    {
        switch (v)
        {
            case null: return "null";
            case string s: return JsStr(s);
            case bool b: return b ? "true" : "false";
            case double d: return JsNum(d);
            case int i: return i.ToString(CultureInfo.InvariantCulture);
            case long l: return l.ToString(CultureInfo.InvariantCulture);
            case List<object> arr: return "[" + string.Join(",", arr.Select(JsStringify)) + "]";
            case Dictionary<string, object> obj:
                return "{" + string.Join(",", obj.Select(kv => JsStr(kv.Key) + ":" + JsStringify(kv.Value))) + "}";
            default: return JsStr(Convert.ToString(v, CultureInfo.InvariantCulture));
        }
    }

    static string JsStringifyOrdered(List<KeyValuePair<string, object>> obj)
        => "{" + string.Join(",", obj.Select(kv => JsStr(kv.Key) + ":" + JsStringify(kv.Value))) + "}";

    /// <summary>golden.mjs 的快照链：canon 子集 + id 首现重编号 + FNV 窗口。</summary>
    sealed class GoldenSnapChain
    {
        readonly Dictionary<int, int> ids = new Dictionary<int, int>();
        readonly StringBuilder chain = new StringBuilder();
        uint win = FnvOffset;
        uint link = FnvOffset;

        int Cid(object raw)
        {
            int id = (int)Math.Floor(raw is double d ? d : Convert.ToDouble(raw, CultureInfo.InvariantCulture));
            if (!ids.TryGetValue(id, out var v)) { v = ids.Count; ids[id] = v; }
            return v;
        }

        List<object> MapIds(object rows)
        {
            var outp = new List<object>();
            if (rows is List<object> list)
                foreach (var row in list)
                    if (row is List<object> cells)
                    {
                        var copy = new List<object> { (double)Cid(cells[0]) };
                        for (int i = 1; i < cells.Count; i++) copy.Add(cells[i]);
                        outp.Add(copy);
                    }
            return outp;
        }

        public void Observe(Dictionary<string, object> snap)
        {
            var canon = new List<KeyValuePair<string, object>>
            {
                new KeyValuePair<string, object>("t", SnapGet(snap, "t")),
                new KeyValuePair<string, object>("dp", SnapGet(snap, "dp")),
                new KeyValuePair<string, object>("dps", snap != null && snap.ContainsKey("dps") ? snap["dps"] : null),
                new KeyValuePair<string, object>("killed", SnapGet(snap, "killed")),
                new KeyValuePair<string, object>("total", SnapGet(snap, "total")),
                new KeyValuePair<string, object>("boss", snap != null && snap.ContainsKey("boss") ? snap["boss"] : null),
                new KeyValuePair<string, object>("units", MapIds(SnapGet(snap, "units"))),
                new KeyValuePair<string, object>("down", MapIds(SnapGet(snap, "down"))),
                new KeyValuePair<string, object>("elem", MapIds(SnapGet(snap, "elem"))),
            };
            win = Fnv(JsStringifyOrdered(canon), win);
        }

        public void CloseWindow()
        {
            link = Fnv(Hex8(win), link);
            if (chain.Length > 0) chain.Append(' ');
            chain.Append(Hex8(link));
            win = FnvOffset;
        }

        public string Finish()
        {
            if (win != FnvOffset) CloseWindow();
            return chain.ToString();
        }
    }
}

