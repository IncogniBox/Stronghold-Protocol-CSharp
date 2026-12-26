// Stronghold.Sim.Parity / MatchPreviewContextParity.cs
//
// server/match/preview.js 的 previewContext + dataView 对拍（第 626 批）：
// 受限 meta 上下文（读 API 白名单 / 其余 no-op / gd 的克隆代理 / data 读 gd.raw）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareMatchPreviewContext(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var data = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["enemies"] = Load("enemies.json"),
            ["stages"] = Load("stages.json"),
            ["waves"] = Load("waves.json"),
            ["factions"] = Load("factions.json"),
            ["config"] = Load("config.json"),
            ["bosses"] = Load("bosses.json"),
            ["bands"] = Load("bands.json"),
            ["bonds"] = Load("bonds.json"),
            ["chess"] = Load("chess.json"),
            ["items"] = Load("items.json"),
            ["tokens"] = Load("tokens.json"),
            ["garrisons"] = Load("garrisons.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");

        static string JsTypeOf(object v)
        {
            if (v is Delegate) return "function";
            if (v is string) return "string";
            if (v is bool) return "boolean";
            if (v is double) return "number";
            return "object";
        }
        static Dictionary<string, object> Rec(object v) => v as Dictionary<string, object>;
        static Dictionary<string, object> Call(MatchPreview.DataView view, string key, params object[] args)
            => Rec(((Func<object[], object>)view.Get(key))(args));
        static object CallRaw(MatchPreview.DataView view, string key, params object[] args)
            => ((Func<object[], object>)view.Get(key))(args);

        var fundsSrc = KitShared.M("cash", 5.0);
        var tmObj = KitShared.M("from", "teammates", "n", 0.0);
        var plObj = KitShared.M("from", "player");
        Func<object[], object> never = _ => throw new InvalidOperationException("preview leaked a mutation API");
        Func<object[], object> teammates = _ => tmObj;
        Func<object[], object> player = a => a != null && a.Length > 0 && Equals(a[0], "p0") ? (object)plObj : null;

        var ctx = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["hook"] = "onBattleStart",
            ["source"] = KitShared.M("kind", "band", "key", "b1"),
            ["playerId"] = "p0",
            ["seat"] = 0.0,
            ["name"] = "P",
            ["round"] = 7.0,
            ["phase"] = "PREP",
            ["modeId"] = "mode_multi_hard",
            ["difficulty"] = "HARD",
            ["isSolo"] = false,
            ["isCoop"] = true,
            ["data"] = data,
            ["gd"] = gd,
            ["rng"] = KitShared.M("tag", "live-rng"),
            ["funds"] = (Func<object[], object>)(_ => fundsSrc),
            ["bond"] = (Func<object[], object>)(a => gd.Bond((string)a[0])),
            ["stats"] = (Func<object[], object>)(_ => KitShared.M("a", 1.0)),
            ["board"] = (Func<object[], object>)(_ => new List<object> { KitShared.M("r", 1.0, "c", 2.0) }),
            ["setCounter"] = never,
            ["addFunds"] = never,
            ["futureApi"] = never,
            ["plainObj"] = KitShared.M("nested", KitShared.M("x", 1.0)),
            ["plainArr"] = new List<object> { 1.0, 2.0, 3.0 },
            ["teammates"] = never,
            ["player"] = never,
        };
        var state = new MatchPreview.State { rng = Rng.Create(1) };
        var outp = MatchPreview.PreviewContext(ctx, state, teammates, player);
        var view = (MatchPreview.DataView)outp["gd"];

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- 键面 / 类型 ------------------------------------------------------------------------------------------
        got["keys"] = outp.Keys.OrderBy(k => k, StringComparer.Ordinal).Select(k => (object)k).ToList();
        {
            var types = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var k in outp.Keys.OrderBy(k => k, StringComparer.Ordinal)) types[k] = JsTypeOf(outp[k]);
            got["types"] = types;
        }

        // ---- 读 API 的返回值按调用克隆 ----------------------------------------------------------------------------
        {
            var f1 = Rec(((Func<object[], object>)outp["funds"])(Array.Empty<object>()));
            double before = KitShared.Num(f1["cash"]);
            f1["cash"] = 99.0;
            var f2 = Rec(((Func<object[], object>)outp["funds"])(Array.Empty<object>()));
            got["funds"] = KitShared.M("before", before, "srcAfter", fundsSrc["cash"],
                "second", f2["cash"], "sameRef", ReferenceEquals(f1, f2));
        }
        {
            var b1 = Rec(((Func<object[], object>)outp["bond"])(new object[] { "yanShip" }));
            object name = b1["name"];
            b1["name"] = "X";
            var b2 = Rec(((Func<object[], object>)outp["bond"])(new object[] { "yanShip" }));
            got["bond"] = KitShared.M("name", name, "liveName", gd.Bond("yanShip")["name"],
                "second", b2["name"], "sameRef", ReferenceEquals(b1, b2));
        }

        // ---- 非读函数一律 no-op ----------------------------------------------------------------------------------
        got["noop"] = KitShared.M(
            "isFn", outp["setCounter"] is Func<object[], object>,
            "ret", ((Func<object[], object>)outp["setCounter"])(new object[] { "k", 1.0 }) == null,
            "isFn2", outp["addFunds"] is Func<object[], object>,
            "ret2", ((Func<object[], object>)outp["addFunds"])(new object[] { 5.0 }) == null,
            "isFn3", outp["futureApi"] is Func<object[], object>,
            "ret3", ((Func<object[], object>)outp["futureApi"])(new object[] { "x" }) == null);

        // ---- 非函数成员按值克隆 ----------------------------------------------------------------------------------
        {
            var o1 = Rec(outp["plainObj"]);
            var arr = (List<object>)outp["plainArr"];
            var before = KitShared.M("nested", ((Dictionary<string, object>)o1["nested"])["x"],
                "len", (double)arr.Count);
            ((Dictionary<string, object>)o1["nested"])["x"] = 9.0;
            arr.Add(4.0);
            got["plain"] = KitShared.M(
                "before", before,
                "ctxNested", ((Dictionary<string, object>)((Dictionary<string, object>)ctx["plainObj"])["nested"])["x"],
                "ctxLen", (double)((List<object>)ctx["plainArr"]).Count,
                "outNested", ((Dictionary<string, object>)((Dictionary<string, object>)outp["plainObj"])["nested"])["x"],
                "outLen", (double)((List<object>)outp["plainArr"]).Count,
                "sameObj", ReferenceEquals(outp["plainObj"], ctx["plainObj"]));
        }

        // ---- gd 代理：身份与 state.data 缓存 ----------------------------------------------------------------------
        got["view"] = KitShared.M(
            "sameAsState", ReferenceEquals(view, state.data[gd]),
            "notGd", !ReferenceEquals(view, gd),
            "chessFn", JsTypeOf(view.Get("chess")),
            "chessFnStable", ReferenceEquals(view.Get("chess"), view.Get("chess")));

        // ---- gd 代理：数据查询 ------------------------------------------------------------------------------------
        got["lookups"] = KitShared.M(
            "chess", Call(view, "chess", "chess_char_1_01_a")["name"],
            "bond", Call(view, "bond", "yanShip")["name"],
            "item", Call(view, "item", "chess_item_1_01_e_a")["name"],
            "refreshPrice", view.Get("refreshPrice"),
            "maxShopLevel", view.Get("maxShopLevel"),
            "isSolo", view.Get("isSolo"),
            "difficulty", view.Get("difficulty"),
            "missing", CallRaw(view, "chess", "no_such_chess") == null);

        // ---- gd 代理：隐藏原型 / 下划线成员 / 未知键 --------------------------------------------------------------
        got["hidden"] = KitShared.M(
            "constructor", view.Get("constructor") == null,
            "standIns", view.Get("_standIns") == null,
            "bandBonds", view.Get("_bandBonds") == null,
            "unknown", view.Get("notAKey") == null);

        // ---- gd 代理：每次 get 的克隆隔离 -------------------------------------------------------------------------
        {
            var rec = Call(view, "chess", "chess_char_1_01_a");
            object name0 = rec["name"];
            rec["name"] = "MUT";
            got["clone"] = KitShared.M("name0", name0,
                "again", Call(view, "chess", "chess_char_1_01_a")["name"],
                "live", gd.Chess("chess_char_1_01_a")["name"]);
        }

        // ---- gd 代理：写口 trap 的返回值 --------------------------------------------------------------------------
        {
            bool setRet = view.Set("chess", 1.0);
            string setValue = JsTypeOf(view.Get("chess"));
            got["traps"] = KitShared.M(
                "set", setRet, "setValue", setValue,
                "define", view.DefineProperty("newKey", 1.0),
                "del", view.DeleteProperty("chess"),
                "proto", view.SetPrototypeOf(new object()),
                "afterDelete", JsTypeOf(view.Get("chess")),
                "newKey", view.Get("newKey") == null);
        }

        // ---- rng / teammates / player 的接线 ---------------------------------------------------------------------
        got["wiring"] = KitShared.M(
            "rng", ReferenceEquals(outp["rng"], state.rng),
            "teammateFn", ReferenceEquals(outp["teammates"], teammates),
            "playerFn", ReferenceEquals(outp["player"], player),
            "tm", ReferenceEquals(((Func<object[], object>)outp["teammates"])(null), tmObj),
            "pl", ReferenceEquals(((Func<object[], object>)outp["player"])(new object[] { "p0" }), plObj),
            "plNull", ((Func<object[], object>)outp["player"])(new object[] { "p1" }) == null);

        // ---- data 读 gd.raw 的那份克隆 ---------------------------------------------------------------------------
        {
            var d = (Dictionary<string, object>)outp["data"];
            var chessTable = (Dictionary<string, object>)d["chess"];
            var rec = (Dictionary<string, object>)chessTable["chess_char_1_01_a"];
            object nameBefore = rec["name"];
            rec["name"] = "MUT2";
            var liveRec = (Dictionary<string, object>)((Dictionary<string, object>)gd.raw["chess"])["chess_char_1_01_a"];
            var viewRaw = (Dictionary<string, object>)view.Get("raw");
            var viewRec = (Dictionary<string, object>)((Dictionary<string, object>)viewRaw["chess"])["chess_char_1_01_a"];
            got["data"] = KitShared.M(
                "isRaw", ReferenceEquals(d, view.Get("raw")),
                "notLiveRaw", !ReferenceEquals(d, gd.raw),
                "nameBefore", nameBefore,
                "liveName", liveRec["name"],
                "viewName", viewRec["name"],
                "tableKeys", d.Keys.OrderBy(k => k, StringComparer.Ordinal).Select(k => (object)k).ToList());
        }

        // ---- 同一 state 的第二次 preview 复用同一份视图 ------------------------------------------------------------
        {
            var outp2 = MatchPreview.PreviewContext(ctx, state, teammates, player);
            got["second"] = KitShared.M(
                "sameView", ReferenceEquals(outp2["gd"], outp["gd"]),
                "sameData", ReferenceEquals(outp2["data"], outp["data"]),
                "sameKeyCount", outp2.Count == outp.Count);
        }

        // ---- gd 的钱 / 阶级读 ------------------------------------------------------------------------------------
        got["more"] = KitShared.M(
            "income3", CallRaw(view, "income", 3.0),
            "chessPrice", CallRaw(view, "chessPrice", "chess_char_1_01_a"),
            "tierOf", CallRaw(view, "tierOf", "chess_char_1_01_a"),
            "bandCount", (double)((List<object>)CallRaw(view, "bandIds")).Count);

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchpreviewcontext." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchpreviewcontext." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchpreviewcontext 对拍 " + count + " 项");
    }
}
