using System.Globalization;
using System.Text;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/studio/templates/*.js` 带 `build` 的那一半（向导模板）：`numbers` / `operator` / `dsl` / `meta` /
    /// `mode` / `ui` / `script` / `offers` / `rules` / `trait`。`createPlugin` 把 `{ manifest, files }` 并进新建插件。
    /// </summary>
    internal static class StudioWizard
    {
        internal sealed class Made
        {
            public Dictionary<string, object> Manifest = new(StringComparer.Ordinal);
            /// <summary>相对路径 → string（文本）或 byte[]（二进制）。插入顺序即 JS 对象字面量的顺序。</summary>
            public Dictionary<string, object> Files = new(StringComparer.Ordinal);
            public Dictionary<string, object> Authoring;
            public Dictionary<string, object> Options;
        }

        static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        static List<object> L(params object[] xs) => new List<object>(xs);

        static object Get(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : null;

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        static List<object> Arr(object v) => v as List<object>;
        static bool Truthy(object v) => Json.Truthy(v);

        static bool Finite(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);
        static string JsNum(double v) => GameLogicShared.JsNum(v);

        /// <summary>`clone`：纯数据深拷贝（保持键序）。</summary>
        internal static object Clone(object v)
        {
            if (v is Dictionary<string, object> d)
            {
                var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in d) outp[kv.Key] = Clone(kv.Value);
                return outp;
            }
            if (v is List<object> list)
            {
                var outp = new List<object>();
                foreach (var item in list) outp.Add(Clone(item));
                return outp;
            }
            return v;
        }

        /// <summary>`JSON.stringify(v, null, 2) + "\n"`（`gameData.js jsonText`）。</summary>
        internal static string JsonText(object v)
            => System.Text.Json.JsonSerializer.Serialize(v, PrettyJson).Replace("\r\n", "\n") + "\n";

        static readonly System.Text.Json.JsonSerializerOptions PrettyJson = new()
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        internal static string LocalId(string id) => (id ?? "").Replace('-', '_');

        /// <summary>`gameData.js templateFile(folder, rel)`：发行包的 `plugins/_template/`，或 `SP_PLUGIN_RESOURCES`。</summary>
        internal static string TemplateFile(string root, string folder, string rel)
        {
            string baseDir = Environment.GetEnvironmentVariable("SP_PLUGIN_RESOURCES");
            string abs = string.IsNullOrEmpty(baseDir)
                ? Path.Combine(root, "plugins", "_template", folder, rel)
                : Path.Combine(baseDir, "_template", folder, rel);
            return File.ReadAllText(abs, Encoding.UTF8);
        }

        static byte[] TemplateBytes(string root, string folder, string rel)
        {
            string baseDir = Environment.GetEnvironmentVariable("SP_PLUGIN_RESOURCES");
            string abs = string.IsNullOrEmpty(baseDir)
                ? Path.Combine(root, "plugins", "_template", folder, rel)
                : Path.Combine(baseDir, "_template", folder, rel);
            return File.ReadAllBytes(abs);
        }

        /// <summary>`createPlugin` 对 `build` 结果的校验：`operators` 里每条 `<record>.kit.dsl` 的 pluginId 与 DSL 校验、
        /// `dsl` 里每份预置 spec 的校验（与原版同一组错误码 / where / 文案）。</summary>
        public static void ValidateFiles(Made made, string id)
        {
            if (made.Manifest.TryGetValue("operators", out var opsRaw) && opsRaw is List<object> operators)
            {
                foreach (var relRaw in operators)
                {
                    if (!(relRaw is string rel) || !(made.Files.TryGetValue(rel, out var fileRaw))) continue;
                    object doc;
                    try { doc = Json.Parse((string)fileRaw); }
                    catch (Exception) { continue; }
                    var records = doc is List<object> list ? list : new List<object> { doc };
                    foreach (var rec in records)
                    {
                        if (!(rec is Dictionary<string, object> record)
                            || !(Wire.Get(record, "kit") is Dictionary<string, object> kit)
                            || !(kit.TryGetValue("dsl", out var specRaw) && specRaw != null)) continue;
                        if (specRaw is Dictionary<string, object> spec
                            && spec.TryGetValue("pluginId", out var pluginId) && pluginId != null
                            && !Equals(pluginId, id))
                            throw new StudioError("PLUGIN_DSL_PLUGIN_ID", 400,
                                new Dictionary<string, object>(StringComparer.Ordinal));
                        var (ok, problems) = Stronghold.Sim.DslValidate.Validate(specRaw as Dictionary<string, object>, true);
                        if (!ok && problems.Count > 0)
                            throw new StudioError(problems[0].code, 400,
                                new Dictionary<string, object>(StringComparer.Ordinal)
                                { ["where"] = problems[0].path, ["detail"] = problems[0].zh });
                    }
                }
            }
            if (made.Manifest.TryGetValue("dsl", out var dslRaw) && dslRaw is List<object> dslFiles)
            {
                foreach (var relRaw in dslFiles)
                {
                    if (!(relRaw is string rel) || !(made.Files.TryGetValue(rel, out var fileRaw))) continue;
                    Dictionary<string, object> spec;
                    try { spec = Json.Parse((string)fileRaw) as Dictionary<string, object>; }
                    catch (Exception) { continue; }
                    if (spec == null) continue;
                    var (ok, problems) = Stronghold.Sim.DslValidate.ValidatePrepSpec(spec, id);
                    if (!ok && problems.Count > 0)
                        throw new StudioError(problems[0].code, 400,
                            new Dictionary<string, object>(StringComparer.Ordinal)
                            { ["where"] = problems[0].path, ["detail"] = problems[0].zh });
                }
            }
        }

        public static Made Build(string tplId, string id, string name, Dictionary<string, object> target,
            Dictionary<string, object> options, Dictionary<string, object> data, string root, bool previous,
            StudioAuthoring authoring = null)
        {
            options ??= new Dictionary<string, object>(StringComparer.Ordinal);
            switch (tplId)
            {
                case "numbers": return Numbers(id, target, options, data);
                case "operator": return Operator(id, name, target, options, data);
                case "dsl": return Dsl(id, name, target, options, data, root);
                case "meta": return Meta(id, options);
                case "mode": return Mode(id, name, options, data);
                case "ui": return Ui(id, name, options, root);
                case "script": return Script(id, name, root);
                case "offers": return Offers(id, options);
                case "rules": return Rules(id, options);
                case "trait": return Trait(id, target, options, data);
                case "bond": return Bond(id, options, data, root);
                case "item": return Item(id, target, options, data);
                case "theme": return Theme(id, options);
                case "notices": return Notices(id, options);
                case "skins": return Skins(id, target, options);
                case "fx": return Fx(id, name, target, options, data, previous, root, authoring);
            }
            throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                new Dictionary<string, object>(StringComparer.Ordinal)
                { ["detail"] = tplId + " needs the wizard (not ported)" });
        }

        // ---- numbers ----------------------------------------------------------------------
        static Made Numbers(string id, Dictionary<string, object> target, Dictionary<string, object> options,
            Dictionary<string, object> data)
        {
            var t = target ?? D("kind", "operator", "key", "char_102_texas");
            var fields = StudioAuthoring.NumericFields(data, t);
            object editsRaw = Get(options, "edits");
            List<object> edits;
            if (editsRaw != null) edits = Arr(editsRaw);
            else if (fields.Count > 0)
            {
                var f0 = Obj(fields[0]);
                edits = L(D("key", Get(f0, "key"), "value", Get(f0, "original")));
            }
            else edits = new List<object>();
            if (edits == null || edits.Count > 256)
                throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "at most 256 numeric edits" });
            var ops = new List<object>();
            foreach (var editRaw in edits)
            {
                var edit = Obj(editRaw);
                string key = Get(edit, "key") as string;
                Dictionary<string, object> f = null;
                foreach (var fRaw in fields)
                {
                    var cand = Obj(fRaw);
                    if (Equals(Get(cand, "key"), key)) { f = cand; break; }
                }
                object valueRaw = Get(edit, "value");
                if (f == null || !Finite(valueRaw))
                    throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        { ["detail"] = "choose a numeric field and a finite value" });
                double value = (double)valueRaw;
                double min = Get(f, "min") is double mn ? mn : double.NegativeInfinity;
                double max = Get(f, "max") is double mx ? mx : double.PositiveInfinity;
                if (value < min || value > max)
                    throw new StudioError("PLUGIN_DATA_BOUND", 400, new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["where"] = key,
                        ["detail"] = "value " + JsNum(value) + "; range " + JsNum(min) + "…" + JsNum(max),
                    });
                var paths = new List<object> { Get(f, "path") };
                paths.AddRange(Arr(Get(f, "mirrors")) ?? new List<object>());
                foreach (var path in paths)
                    ops.Add(D("op", "set", "file", Get(f, "file"), "id", Get(f, "id"), "path", path, "value", value));
            }
            var patched = Patch.ApplyPatches(data, ops);
            OfficialBounds.AppendOfficialBounds(patched["data"] as Dictionary<string, object>, data,
                (where, detail, code) => throw new StudioError(code, 400,
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["where"] = where, ["detail"] = detail }));
            var made = new Made();
            made.Manifest = D("scope", L("room"), "permissions", L("data.patch"), "data", L("data/patch.json"));
            made.Files["data/patch.json"] = JsonText(D("patch", 1.0, "ops", ops));
            return made;
        }

        // ---- operator ---------------------------------------------------------------------
        static void Spread(Dictionary<string, object> into, object src)
        {
            if (src is Dictionary<string, object> d)
                foreach (var kv in d) into[kv.Key] = kv.Value;
        }

        static List<object> Skills(Dictionary<string, object> rec, string kind, string ns, Dictionary<string, object> options)
        {
            if (kind == "ref")
            {
                var list = Arr(Get(rec, "skills"));
                var source = list != null && list.Count > 0 ? list : L(Get(rec, "skill"));
                var outp = new List<object>();
                string defaultId = Get(Obj(Get(rec, "skill")), "skillId") as string;
                foreach (var sRaw in source)
                {
                    if (!Truthy(sRaw)) continue;
                    var s = Obj(Clone(sRaw));
                    s["default"] = Equals(Get(s, "skillId"), defaultId);
                    outp.Add(s);
                }
                return outp;
            }
            var one = Obj(Clone(Get(rec, "skill"))) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            one["skillId"] = "skx_" + ns + "_one";
            one["default"] = true;
            if (Get(options, "skillName") is string skillName && skillName.Length > 0) one["name"] = skillName;
            return L(one);
        }

        static Dictionary<string, object> Form(Dictionary<string, object> rec, string which, string kind, string ns,
            Dictionary<string, object> options)
        {
            var stats = Obj(Clone(Get(rec, "stats"))) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            Spread(stats, Get(options, "stats"));
            Spread(stats, Get(options, which));
            var form = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["stats"] = stats,
                ["rangeGrid"] = Clone(Get(rec, "rangeGrid") ?? L(L(0.0, 0.0), L(0.0, 1.0))),
                ["skills"] = Skills(rec, kind, ns, options),
                ["trait"] = Clone(Get(rec, "trait") ?? new Dictionary<string, object>(StringComparer.Ordinal)),
                ["talents"] = Clone(Get(rec, "talents") ?? new List<object>()),
            };
            return form;
        }

        internal static Dictionary<string, object> OperatorRecord(string id, string name, Dictionary<string, object> target,
            Dictionary<string, object> options, Dictionary<string, object> data)
        {
            options ??= new Dictionary<string, object>(StringComparer.Ordinal);
            string source = Get(options, "kitRef") is string kr && kr.Length > 0
                ? kr : Get(target, "key") as string ?? "char_102_texas";
            var official = StudioAuthoring.OfficialOperator(data, source);
            var normal = Obj(Get(official, "normal"));
            var elite = Obj(Get(official, "elite")) ?? normal;
            string ns = LocalId(id);
            string kind = Get(options, "kitSource") is string ks && ks.Length > 0 ? ks : "ref";
            if (kind != "ref" && kind != "spec" && kind != "dsl")
                throw new StudioError("PLUGIN_RECORD_TYPE", 400, new Dictionary<string, object>(StringComparer.Ordinal)
                { ["where"] = "kit", ["detail"] = "choose ref, spec or dsl" });
            var record = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["op"] = 1.0,
                ["charId"] = "char_x_" + ns + "_one",
                ["name"] = Get(options, "operatorName") is string on && on.Length > 0 ? on
                    : (name != null && name.Length > 0 ? name : id),
                ["profession"] = (Get(options, "profession") is string prof && prof.Length > 0 ? prof : null)
                    ?? Get(normal, "profession"),
                ["subProfessionId"] = (Get(options, "subProfessionId") is string sub && sub.Length > 0 ? sub : null)
                    ?? Get(normal, "subProfessionId"),
                ["position"] = (Get(options, "position") is string pos && pos.Length > 0 ? pos : null)
                    ?? Get(normal, "position"),
                ["rarity"] = Get(options, "rarity") ?? Get(normal, "rarity") ?? 5.0,
                ["as"] = "chess",
                ["chess"] = null,
                ["forms"] = null,
                ["skills"] = Skills(normal, kind, ns, options),
                ["kit"] = null,
                ["art"] = D("ref", Get(options, "artRef") is string ar && ar.Length > 0 ? ar : source),
            };
            var chess = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tier"] = Get(options, "tier") ?? Get(normal, "tier") ?? 1.0,
                ["bonds"] = Get(options, "bonds") ?? Get(normal, "bonds")
                    ?? L(Get(Obj(Get(Obj(Get(data, "config")), "economy")), "fallbackBondId")),
            };
            record["chess"] = chess;
            record["forms"] = D(
                "normal", Form(normal, "normal", kind, ns, options),
                "elite", Form(elite, "elite", kind, ns, options));
            if (kind == "ref")
            {
                bool hasKit = Stronghold.Sim.Content.OfficialKit(source) != null;
                string reference = Get(normal, "baseId") is string baseId && baseId.Length > 0
                    ? baseId : Get(normal, "chessId") as string;
                record["kit"] = D("ref", hasKit ? source : reference);
            }
            else if (kind == "spec")
            {
                record["kit"] = D("spec", Get(options, "spec") ?? D("kind", "duration", "duration", 10.0,
                    "mods", D("atkPct", 0.5)));
            }
            else
            {
                record["kit"] = D("dsl", Get(options, "dsl") ?? D(
                    "dsl", 1.0,
                    "pluginId", id,
                    "talents", L(D("when", "deploy", "do", L(D("buff", D("mods", D("atkPct", 0.5))))))));
            }
            return record;
        }

        static Made Operator(string id, string name, Dictionary<string, object> target, Dictionary<string, object> options,
            Dictionary<string, object> data)
        {
            var record = OperatorRecord(id, name, target, options, data);
            var made = new Made();
            var permissions = L("data.add");
            if (Get(record, "kit") is Dictionary<string, object> kit && Get(kit, "dsl") != null)
                permissions.Add("dsl");
            made.Manifest = D("scope", L("room"), "permissions", permissions, "operators", L("data/operator.json"));
            made.Files["data/operator.json"] = JsonText(record);
            return made;
        }

        // ---- dsl --------------------------------------------------------------------------
        static Dictionary<string, object> DslDemoOperator(string id)
        {
            string ns = LocalId(id);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["op"] = 1.0,
                ["charId"] = "char_x_" + ns + "_caster",
                ["name"] = "Demo caster",
                ["profession"] = "CASTER",
                ["subProfessionId"] = "corecaster",
                ["position"] = "RANGED",
                ["rarity"] = 3.0,
                ["as"] = "both",
                ["chess"] = D("tier", 1.0, "bonds", L("deputShip")),
                ["forms"] = D(
                    "normal", D("stats", D("maxHp", 2000.0, "atk", 200.0, "def", 50.0, "bat", 1.2, "blockCnt", 1.0),
                        "rangeGrid", L(L(0.0, 0.0), L(0.0, 1.0))),
                    "elite", D("stats", D("maxHp", 3000.0, "atk", 300.0, "def", 80.0, "bat", 1.2, "blockCnt", 1.0),
                        "rangeGrid", L(L(0.0, 0.0), L(0.0, 1.0)))),
                ["skills"] = L(D("skillId", "skx_" + ns + "_caster_1", "name", "Cast", "duration", 10.0,
                    "spCost", 10.0, "initSp", 10.0, "default", true)),
                ["trait"] = D("desc", "Ranged arts"),
                ["kit"] = D("dsl", D("dsl", 1.0, "pluginId", id,
                    "skill", D("kind", "passive", "mods", D("atkPct", 0.5)))),
                ["art"] = D("ref", "char_199_yak"),
            };
        }

        static Dictionary<string, object> DslIncome(string id)
            => D("dsl", 1.0, "pluginId", id, "meta", D(
                "key", "effect:" + id + ":income",
                "on", L(D("when", "income", "if", D("round", 1.0),
                    "do", L(D("funds", D("amount", 15.0, "setIncome", true)))))));

        static Made Dsl(string id, string name, Dictionary<string, object> target, Dictionary<string, object> options,
            Dictionary<string, object> data, string root)
        {
            string example = Get(options, "example") is string ex && ex.Length > 0 ? ex : "demo";
            if (example == "demo")
            {
                var rec = DslDemoOperator(id);
                if (Get(options, "dsl") != null)
                    ((Dictionary<string, object>)Get(rec, "kit"))["dsl"] = Get(options, "dsl");
                var made = new Made();
                made.Manifest = D("scope", L("room"), "permissions", L("data.add", "dsl"),
                    "operators", L("operators/" + LocalId(id) + ".json"), "dsl", L("dsl/income.json"));
                made.Files["operators/" + LocalId(id) + ".json"] = JsonText(rec);
                made.Files["dsl/income.json"] = JsonText(DslIncome(id));
                return made;
            }
            var start = StudioAuthoring.DslExample(example, id);
            if (Get(start, "spec") is Dictionary<string, object> spec && Get(spec, "meta") != null)
                return Meta(id, options);
            var buildOptions = new Dictionary<string, object>(options, StringComparer.Ordinal)
            {
                ["kitSource"] = "dsl",
                ["dsl"] = Get(options, "dsl") ?? Get(start, "spec"),
            };
            var built = Operator(id, name, D("key", Get(start, "charId") as string ?? "char_102_texas"),
                buildOptions, data);
            built.Manifest["dsl"] = L("dsl/income.json");
            built.Files["dsl/income.json"] = JsonText(DslIncome(id));
            return built;
        }

        // ---- meta -------------------------------------------------------------------------
        static Made Meta(string id, Dictionary<string, object> options)
        {
            var made = new Made();
            made.Manifest = D("scope", L("room"), "permissions", L("dsl"), "dsl", L("dsl/meta.json"));
            object dsl = Get(options, "dsl") ?? Get(StudioAuthoring.DslExample("lmlee", id), "spec");
            made.Files["dsl/meta.json"] = JsonText(dsl);
            return made;
        }

        // ---- mode -------------------------------------------------------------------------
        static Made Mode(string id, string name, Dictionary<string, object> options, Dictionary<string, object> data)
        {
            string baseId = Get(options, "base") is string b && b.Length > 0 ? b : "mode_single_normal";
            var economy = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["refreshPrice"] = Get(options, "refreshPrice") ?? 0.0,
            };
            if (Truthy(Get(options, "income"))) economy["income"] = Get(options, "income");
            else if (Get(options, "incomePerRound") != null)
            {
                double perRound = Get(options, "incomePerRound") is double pr ? pr : 0;
                var income = new List<object>();
                for (int n = 0; n < 33; n++) income.Add(n == 0 ? 0.0 : perRound);
                economy["income"] = income;
                economy["incomeCap"] = perRound;
            }
            var set = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["name"] = name != null && name.Length > 0 ? name : id,
                ["economy"] = economy,
                ["timers"] = D("infoCheck", Get(options, "infoCheck") ?? 10.0),
            };
            if (Get(options, "prepTime") != null)
            {
                var modes = Obj(Get(Obj(Get(data, "config")), "modes"));
                var baseMode = Obj(Get(modes, baseId));
                var rounds = new Dictionary<string, object>(StringComparer.Ordinal);
                if (Obj(Get(baseMode, "rounds")) is Dictionary<string, object> srcRounds)
                    foreach (var kv in srcRounds)
                    {
                        var r = new Dictionary<string, object>(Obj(kv.Value) ?? new Dictionary<string, object>(StringComparer.Ordinal),
                            StringComparer.Ordinal)
                        { ["prepTime"] = Get(options, "prepTime") };
                        rounds[kv.Key] = r;
                    }
                set["rounds"] = rounds;
            }
            if (Get(options, "dpInit") != null) set["dp"] = D("init", Get(options, "dpInit"));
            var mode = D("id", "mode_x_" + LocalId(id) + "_one", "base", baseId, "set", set);
            var made = new Made();
            made.Manifest = D("scope", L("room"), "permissions", L("data.add"), "modes", L("data/mode.json"));
            made.Files["data/mode.json"] = JsonText(mode);
            return made;
        }

        // ---- ui ---------------------------------------------------------------------------
        static string EscapeHtml(string text)
            => (text ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
                .Replace("\"", "&quot;").Replace("'", "&#39;");

        static Made Ui(string id, string name, Dictionary<string, object> options, string root)
        {
            string slot = Get(options, "slot") is string s && s.Length > 0 ? s : "hud.right";
            if (!Stronghold.Sim.Ui.UI_SLOTS.Any(x => Equals(x, slot)))
                throw new StudioError("PLUGIN_UI_SLOTS", 400,
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = slot });
            string title = EscapeHtml(Get(options, "title") is string t && t.Length > 0 ? t
                : (name != null && name.Length > 0 ? name : id));
            string source = TemplateFile(root, "ui", "ui/index.html");
            source = new System.Text.RegularExpressions.Regex("<title>.*?</title>")
                .Replace(source, "<title>" + title + "</title>", 1);
            source = new System.Text.RegularExpressions.Regex("<div id=\"label\">.*?</div>")
                .Replace(source, "<div id=\"label\">" + title + "</div>", 1);
            int at = source.IndexOf("slot: 'hud.right'", StringComparison.Ordinal);
            if (at >= 0) source = source.Substring(0, at) + "slot: '" + slot + "'" + source.Substring(at + "slot: 'hud.right'".Length);
            var made = new Made();
            made.Manifest = D("scope", L("personal"), "permissions", L("ui.frame"),
                "slots", L(slot), "entry", D("client", "ui/index.html"));
            made.Files["ui/index.html"] = source;
            return made;
        }

        // ---- script -----------------------------------------------------------------------
        static Made Script(string id, string name, string root)
        {
            string local = LocalId(id);
            string Replace(string text) => text.Replace("script_demo", local).Replace("script-demo", id);
            var guard = Obj(Json.Parse(Replace(TemplateFile(root, "script", "guard.json"))));
            guard["name"] = name != null && name.Length > 0 ? name : id;
            var made = new Made();
            made.Manifest = D("id", id, "scope", L("room"), "permissions", L("sim.code", "data.add"),
                "operators", L("guard.json"), "entry", D("sim", "sim/index.js"));
            made.Files["guard.json"] = JsonText(guard);
            made.Files["sim/index.js"] = Replace(TemplateFile(root, "script", "sim/index.js"));
            made.Files["test/guard.test.js"] = Replace(TemplateFile(root, "script", "test/guard.test.js"));
            return made;
        }

        // ---- offers -----------------------------------------------------------------------
        static Made Offers(string id, Dictionary<string, object> options)
        {
            var o = new Dictionary<string, object>(StudioGameplayModel.Defaults("offers", id), StringComparer.Ordinal);
            Spread(o, options);
            var window = new Dictionary<string, object>(Obj(Get(o, "window")) ?? new Dictionary<string, object>(StringComparer.Ordinal),
                StringComparer.Ordinal)
            { ["options"] = D("source", "offers/cards.json") };
            var made = new Made();
            made.Manifest = D("scope", L("room"), "permissions", L("offers"), "offers", L("offers/window.json"));
            made.Files["offers/window.json"] = JsonText(window);
            made.Files["offers/cards.json"] = JsonText(Get(o, "cards") ?? new List<object>());
            return made;
        }

        // ---- rules ------------------------------------------------------------------------
        static Made Rules(string id, Dictionary<string, object> options)
        {
            object rules = Get(options, "rules")
                ?? Get(StudioGameplayModel.Defaults("rules", id), "rules");
            if (!(rules is Dictionary<string, object> map) || map.Count == 0)
                throw new StudioError("PLUGIN_EMPTY", 400, new Dictionary<string, object>(StringComparer.Ordinal)
                { ["where"] = "rules", ["detail"] = "declare at least one switch" });
            var made = new Made();
            made.Manifest = D("scope", L("room"), "permissions", new List<object>(), "rules", rules);
            return made;
        }

        // ---- trait ------------------------------------------------------------------------
        static Made Trait(string id, Dictionary<string, object> target, Dictionary<string, object> options,
            Dictionary<string, object> data)
        {
            var o = new Dictionary<string, object>(StudioGameplayModel.Defaults("trait", id), StringComparer.Ordinal);
            if (target != null) o["charId"] = Get(target, "key");
            Spread(o, options);
            string charId = Get(o, "charId") as string;
            bool playable = false;
            foreach (var cRaw in (Obj(Get(data, "chess")) ?? new Dictionary<string, object>()).Values)
            {
                var c = Obj(cRaw);
                if (c != null && Equals(Get(c, "charId"), charId) && !Truthy(Get(c, "isGolden")) && !Truthy(Get(c, "isDiy")))
                { playable = true; break; }
            }
            if (!playable)
                throw new StudioError("PLUGIN_DATA_REFERENCE", 400, new Dictionary<string, object>(StringComparer.Ordinal)
                { ["where"] = "charId", ["detail"] = "existing playable operator required" });
            var trait = D("text", D("zh", Get(o, "desc")), "translations", Get(o, "translations"), "dsl", Get(o, "spec"));
            var rec = new Dictionary<string, object>(StringComparer.Ordinal) { ["op"] = 1.0, ["charId"] = charId };
            if (Truthy(Get(o, "override"))) rec["overrides"] = L("trait:" + charId);
            rec["trait"] = trait;
            var made = new Made();
            made.Manifest = D("scope", L("room"), "permissions", L("data.add", "data.patch", "dsl"),
                "operators", L("data/trait.json"));
            made.Files["data/trait.json"] = JsonText(rec);
            return made;
        }

        // ---- bond -------------------------------------------------------------------------
        static List<object> GuardRules(object rules, string bondId, double tier)
        {
            var outp = new List<object>();
            foreach (var rRaw in Arr(rules) ?? new List<object>())
            {
                var r = Obj(Clone(rRaw)) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var cond = Obj(Clone(Get(r, "if"))) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                cond["bondActive"] = D("id", bondId, "tier", tier);
                r["if"] = cond;
                outp.Add(r);
            }
            return outp;
        }

        static Made Bond(string id, Dictionary<string, object> options, Dictionary<string, object> data, string root)
        {
            var o = new Dictionary<string, object>(StudioGameplayModel.Defaults("bond", id), StringComparer.Ordinal);
            Spread(o, options);
            string bid = StudioGameplayModel.BondId(id);
            var members = Arr(Get(o, "members"));
            var distinct = new HashSet<string>(StringComparer.Ordinal);
            bool membersOk = members != null && members.Count > 0 && members.Count <= 64;
            if (membersOk)
                foreach (var m in members)
                {
                    string s = m as string;
                    if (s == null || !distinct.Add(s)) { membersOk = false; break; }
                }
            if (!membersOk)
                throw new StudioError("PLUGIN_RECORD_TYPE", 400, new Dictionary<string, object>(StringComparer.Ordinal)
                { ["where"] = "members", ["detail"] = "1..64 distinct operators required" });
            var thresholds = Arr(Get(o, "thresholds")) ?? new List<object>();
            object tierRaw = Get(o, "effectTier");
            double tier = tierRaw is double t && t == Math.Floor(t) ? t : double.NaN;
            if (double.IsNaN(tier) || tier < 1 || tier > thresholds.Count)
                throw new StudioError("PLUGIN_RECORD_TYPE", 400, new Dictionary<string, object>(StringComparer.Ordinal)
                { ["where"] = "effectTier", ["detail"] = "effect tier must exist in thresholds" });
            var ops = new List<object>();
            foreach (var member in members)
            {
                string charId = (string)member;
                var found = new List<Dictionary<string, object>>();
                foreach (var cRaw in (Obj(Get(data, "chess")) ?? new Dictionary<string, object>()).Values)
                {
                    var c = Obj(cRaw);
                    if (c != null && Equals(Get(c, "charId"), charId) && !Truthy(Get(c, "isDiy"))) found.Add(c);
                }
                if (found.Count == 0)
                    throw new StudioError("PLUGIN_DATA_REFERENCE", 400, new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["where"] = "members", ["detail"] = charId });
                foreach (var c in found)
                    ops.Add(D("op", "append", "file", "chess", "id", Get(c, "chessId"),
                        "path", L("bonds"), "value", L(bid)));
            }
            var talents = GuardRules(Get(o, "talents"), bid, tier);
            var prep = GuardRules(Get(o, "prep"), bid, tier);
            var made = new Made();
            var files = made.Files;
            files["assets/studio-bond.png"] = TemplateBytes(root, "cosmetic", "media/sample.png");
            files["data/bond.json"] = JsonText(D("records", 1.0, "entries", L(D(
                "file", "bonds", "id", bid,
                "value", D("name", Get(o, "name"), "desc", Get(o, "desc"), "thresholds", Get(o, "thresholds"),
                    "countMode", Get(o, "countMode"), "isCore", Get(o, "isCore"))))));
            files["data/members.json"] = JsonText(D("patch", 1.0, "ops", ops));
            var talentRecords = new List<object>();
            foreach (var member in members)
                talentRecords.Add(D("op", 1.0, "charId", member,
                    "trait", D("desc", Get(o, "desc"), "dsl", D("dsl", 1.0, "talents", talents))));
            files["data/talents.json"] = JsonText(talentRecords);
            files["dsl/bond.json"] = JsonText(D("dsl", 1.0, "pluginId", id,
                "meta", D("key", "effect:" + id + ":bond", "on", prep)));
            if (prep.Count == 0) files.Remove("dsl/bond.json");
            if (talents.Count == 0) files.Remove("data/talents.json");
            var permissions = L("data.add", "data.patch");
            if (prep.Count > 0 || talents.Count > 0) permissions.Add("dsl");
            permissions.Add("assets.add");
            made.Manifest = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["scope"] = L("room"),
                ["permissions"] = permissions,
                ["assets"] = D("bonds", D(bid, "assets/studio-bond.png")),
                ["data"] = L("data/bond.json", "data/members.json"),
            };
            if (talents.Count > 0) made.Manifest["operators"] = L("data/talents.json");
            if (prep.Count > 0) made.Manifest["dsl"] = L("dsl/bond.json");
            return made;
        }

        // ---- item -------------------------------------------------------------------------
        /// <summary>`gameData.js itemParams`：每个 buff 的 `bb` 与 `bbStr` 依次并进，先到的键赢。</summary>
        public static Dictionary<string, object> ItemParams(object buffs)
        {
            var parms = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var bRaw in Arr(buffs) ?? new List<object>())
            {
                var b = Obj(bRaw);
                if (b == null) continue;
                foreach (var table in new[] { "bb", "bbStr" })
                {
                    if (!(Get(b, table) is Dictionary<string, object> map)) continue;
                    foreach (var kv in map)
                        if (!parms.ContainsKey(kv.Key)) parms[kv.Key] = kv.Value;
                }
            }
            return parms;
        }

        static Made Item(string id, Dictionary<string, object> target, Dictionary<string, object> options,
            Dictionary<string, object> data)
        {
            var items = Obj(Get(data, "items")) ?? new Dictionary<string, object>();
            Dictionary<string, object> picked = null;
            if (target != null)
                foreach (var rRaw in items.Values)
                {
                    var r = Obj(rRaw);
                    if (r == null || Truthy(Get(r, "isGolden"))) continue;
                    if (Equals(Get(r, "iconId"), Get(target, "key")) || Equals(Get(r, "id"), Get(target, "key")))
                    { picked = r; break; }
                }
            var o = new Dictionary<string, object>(StudioGameplayModel.Defaults("item", id), StringComparer.Ordinal);
            if (picked != null) o["base"] = Get(picked, "id");
            Spread(o, options);
            string baseId = Get(o, "base") as string;
            var baseRec = baseId != null && items.TryGetValue(baseId, out var baseRaw) ? Obj(baseRaw) : null;
            if (baseRec == null || Get(baseRec, "effectRef") != null || Truthy(Get(baseRec, "isGolden")))
                throw new StudioError("PLUGIN_EFFECT_REF", 400, new Dictionary<string, object>(StringComparer.Ordinal)
                { ["where"] = "base", ["detail"] = "official normal item required" });
            string local = LocalId(id);
            string normalId = "item_x_" + local + "_a", eliteId = "item_x_" + local + "_b";
            string goldenId = Get(baseRec, "goldenId") as string;
            bool paired = Truthy(Get(o, "paired")) && goldenId != null
                && items.ContainsKey(goldenId);
            var entries = new List<object>();
            foreach (var which in paired ? new[] { "normal", "elite" } : new[] { "normal" })
            {
                var src = which == "elite"
                    ? (goldenId != null && items.TryGetValue(goldenId, out var eliteRaw) ? Obj(eliteRaw) : null)
                    : baseRec;
                if (src == null)
                    throw new StudioError("PLUGIN_DATA_REFERENCE", 400, new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["where"] = "elite", ["detail"] = "official pair required" });
                var value = (Dictionary<string, object>)Clone(src);
                Spread(value, Get(o, which));
                value["name"] = Get(o, "name");
                object desc = Get(Obj(Get(o, which)), "desc");
                value["desc"] = desc ?? Get(src, "desc");
                value["hideInShop"] = Get(o, "hideInShop");
                value["shopExcluded"] = Get(o, "shopExcluded");
                value["shopSortId"] = Get(o, "shopSortId");
                value["baseId"] = normalId;
                value["goldenId"] = which == "normal" && paired ? eliteId : null;
                value["isGolden"] = which == "elite";
                value["mergeable"] = which == "normal" && paired;
                value["upgradeChessId"] = which == "normal" && paired ? eliteId : null;
                // JS 把 `base.upgradeNum`（可能 undefined）赋进去 —— JSON.stringify 会省略 undefined；其它情况是 0。
                if (which == "normal" && paired)
                {
                    if (Get(baseRec, "upgradeNum") is double upNum) value["upgradeNum"] = upNum;
                    else value.Remove("upgradeNum");
                }
                else value["upgradeNum"] = 0.0;
                value.Remove("effectRef");
                value["params"] = ItemParams(Get(value, "buffs"));
                entries.Add(D("file", "items", "id", which == "normal" ? normalId : eliteId, "value", value));
            }
            bool complete = entries.Any(e =>
                Equals(Get(Obj(Get(Obj(e), "value")), "itemType"), "MAGIC")
                || (Arr(Get(Obj(Get(Obj(e), "value")), "buffs")) ?? new List<object>()).Count == 0);
            var made = new Made();
            if (complete)
            {
                var addOps = new List<object>();
                for (int i = 0; i < entries.Count; i++)
                {
                    var entry = Obj(entries[i]);
                    var value = new Dictionary<string, object>(Obj(Get(entry, "value")), StringComparer.Ordinal)
                    {
                        ["id"] = Get(entry, "id"),
                        ["effectRef"] = i > 0 ? goldenId : Get(baseRec, "id"),
                    };
                    addOps.Add(D("op", "add", "file", "items", "id", Get(entry, "id"), "value", value));
                }
                made.Manifest = D("scope", L("room"), "permissions", L("data.add", "data.patch"),
                    "data", L("data/item.json"));
                made.Files["data/item.json"] = JsonText(D("patch", 1.0, "ops", addOps));
                return made;
            }
            var mergeOps = new List<object>();
            for (int i = 0; i < entries.Count; i++)
                mergeOps.Add(D("op", "merge", "file", "items", "id", Get(Obj(entries[i]), "id"),
                    "path", new List<object>(), "value", D("effectRef", i > 0 ? goldenId : Get(baseRec, "id"))));
            made.Manifest = D("scope", L("room"), "permissions", L("data.add", "data.patch"),
                "data", L("data/item.json", "data/identity.json"));
            made.Files["data/item.json"] = JsonText(D("records", 1.0, "entries", entries));
            made.Files["data/identity.json"] = JsonText(D("patch", 1.0, "ops", mergeOps));
            return made;
        }

        // ---- presentation：theme / notices / skins / fx ------------------------------------
        public static Dictionary<string, object> PresentationOptions(string template, Dictionary<string, object> options)
        {
            var o = new Dictionary<string, object>(StringComparer.Ordinal);
            if (template == "theme") o["vars"] = new Dictionary<string, object>(StringComparer.Ordinal);
            else if (template == "notices")
                o["notices"] = L(D("id", "notice-1", "title", "Announcement",
                    "body", "Replace this text with your announcement."));
            else if (template == "skins") o["outfits"] = L(D("key", "outfit-1", "name", "Outfit 1", "group", ""));
            else if (template == "fx")
            {
                o["source"] = "flipbook";
                o["kitRef"] = "char_102_texas";
                o["unit"] = "";
                o["skills"] = new Dictionary<string, object>(StringComparer.Ordinal);
                o["flipbooks"] = L(EmptyBook("flash"));
                o["bindings"] = L(D("slot", "0", "phase", "attack", "effect", "flash"));
            }
            Spread(o, options);
            return o;
        }

        static Dictionary<string, object> EmptyBook(string id)
            => D("id", id, "image", "fx/" + id + ".png", "frames", 1.0, "cols", 1.0, "fps", 12.0,
                "anchor", L(0.5, 0.5), "scale", 1.0, "blend", "normal", "loop", false);

        static string SkinTarget(string target)
        {
            string t = string.IsNullOrEmpty(target) ? "operator:char_102_texas" : target;
            return t.StartsWith("operator:", StringComparison.Ordinal) ? t.Substring(9) : t;
        }

        static Dictionary<string, object> SkinsOverlay(string target, object outfits)
        {
            var skins = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var outfitRaw in Arr(outfits) ?? new List<object>())
            {
                var outfit = Obj(Clone(outfitRaw)) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                object key = Get(outfit, "key");
                outfit.Remove("key");
                skins[key as string ?? "undefined"] = outfit;
            }
            return D("chars", D(SkinTarget(target), D("skins", skins)));
        }

        static string FxUnit(string id) => "char_x_" + LocalId(id) + "_one";

        static Dictionary<string, object> FxOverlay(string id, Dictionary<string, object> o)
        {
            var books = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var bRaw in Arr(Get(o, "flipbooks")) ?? new List<object>())
            {
                var book = Obj(Clone(bRaw)) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                string key = Get(book, "id") as string ?? "undefined";
                book.Remove("id");
                books[key] = book;
            }
            var bySlot = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var rowRaw in Arr(Get(o, "bindings")) ?? new List<object>())
            {
                var row = Obj(rowRaw);
                if (row == null) continue;
                string slot = Get(row, "slot") as string ?? "undefined";
                if (!(bySlot.TryGetValue(slot, out var phasesRaw) && phasesRaw is Dictionary<string, object> phases))
                {
                    phases = new Dictionary<string, object>(StringComparer.Ordinal);
                    bySlot[slot] = phases;
                }
                phases[Get(row, "phase") as string ?? "undefined"] = Get(row, "effect");
            }
            return D("fx", D("flipbooks", books, "bind", D(FxUnit(id), bySlot)));
        }

        sealed class PresProblem
        {
            public string Code;
            public string Path;
            public string Message;
        }

        static List<PresProblem> PresentationProblems(string template, string id, Dictionary<string, object> target,
            Dictionary<string, object> o)
        {
            var problems = new List<PresProblem>();
            void Add(string code, string path, string message)
                => problems.Add(new PresProblem { Code = code, Path = path, Message = message });
            string At(IEnumerable<object> at)
                => string.Join(".", (at ?? new List<object>()).Select(x => x as string
                    ?? (x == null ? "undefined" : JsNum(x is double d ? d : 0))));

            if (template == "theme")
            {
                var read = Stronghold.Sim.Theme.ReadThemeDeclaration(D("vars", Get(o, "vars")));
                foreach (var pRaw in Arr(Get(read, "problems")) ?? new List<object>())
                {
                    var p = Obj(pRaw);
                    if (p == null) continue;
                    Add(Get(p, "code") as string, At(Arr(Get(p, "at"))), Get(p, "text") as string ?? Get(p, "code") as string);
                }
            }
            else if (template == "notices")
            {
                var read = Stronghold.Sim.Notices.ReadNotices(Get(o, "notices"));
                foreach (var pRaw in Arr(Get(read, "problems")) ?? new List<object>())
                {
                    var p = Obj(pRaw);
                    if (p == null) continue;
                    Add(Get(p, "code") as string, At(Arr(Get(p, "at"))), Get(p, "text") as string ?? Get(p, "code") as string);
                }
            }
            else if (template == "skins")
            {
                var outfits = Arr(Get(o, "outfits"));
                if (outfits == null || outfits.Count > 64)
                    Add("PLUGIN_ASSETS_SHAPE", "outfits", "At most 64 outfits per operator");
                else
                {
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    for (int i = 0; i < outfits.Count; i++)
                    {
                        var outfit = Obj(outfits[i]);
                        object key = Get(outfit, "key");
                        if (outfit == null || !Visual.IsSkinKey(key) || !seen.Add(key as string ?? ""))
                            Add("PLUGIN_ASSETS_SHAPE", "outfits." + i + ".key",
                                "Unique skin key: 1–64 letters, digits, _ @ # + . -");
                    }
                    if (problems.Count == 0)
                    {
                        string targetSpec = target != null ? "operator:" + Get(target, "key") : "";
                        var read = Visual.ReadAssetOverlay(SkinsOverlay(targetSpec, outfits),
                            new Dictionary<string, object>(StringComparer.Ordinal));
                        foreach (var pRaw in Arr(Get(read, "issues")) ?? new List<object>())
                        {
                            var p = Obj(pRaw);
                            if (p == null || !Equals(Get(p, "level"), "problem")) continue;
                            Add(Get(p, "code") as string, At(Arr(Get(p, "at"))),
                                Get(p, "text") as string ?? Get(p, "code") as string);
                        }
                    }
                }
            }
            else if (template == "fx")
            {
                string source = Get(o, "source") as string;
                if (source != "official" && source != "flipbook")
                    Add("PLUGIN_PART_SHAPE", "source", "Choose official or flipbook");
                else if (source == "official")
                {
                    foreach (var message in VfxPluginFormat.OperatorFxProblems(
                        D("unit", Get(o, "unit"), "skills", Get(o, "skills"))))
                        Add("PLUGIN_RECORD_TYPE", "fx", message);
                }
                else
                {
                    var books = Arr(Get(o, "flipbooks"));
                    var bindings = Arr(Get(o, "bindings"));
                    if (books == null || bindings == null || books.Count > 128 || bindings.Count > 60)
                        Add("PLUGIN_PART_SHAPE", "fx", "At most 128 flipbooks and 60 binding rows");
                    else
                    {
                        var ids = new HashSet<string>(StringComparer.Ordinal);
                        foreach (var b in books)
                        {
                            string key = Get(Obj(b), "id") as string;
                            if (b == null || key == null || !ids.Add(key))
                                Add("PLUGIN_PART_SHAPE", "flipbooks", "Duplicate or missing flipbook id");
                        }
                        var addresses = new HashSet<string>(StringComparer.Ordinal);
                        foreach (var rowRaw in bindings)
                        {
                            var row = Obj(rowRaw);
                            if (row == null) { Add("PLUGIN_PART_SHAPE", "bindings", "Missing binding"); continue; }
                            string slot = Get(row, "slot") as string ?? "undefined";
                            string phase = Get(row, "phase") as string ?? "undefined";
                            string address = slot + "." + phase;
                            string effect = Get(row, "effect") as string;
                            if (addresses.Contains(address) || effect == null || !ids.Contains(effect))
                                Add("PLUGIN_PART_SHAPE", "bindings." + address,
                                    "Duplicate binding or missing effect");
                            addresses.Add(address);
                        }
                        if (problems.Count == 0)
                        {
                            var overlay = Obj(Get(FxOverlay(id, o), "fx"));
                            foreach (var message in VfxPluginFormat.PluginFxProblems(overlay,
                                new List<string> { id }))
                                Add("PLUGIN_PART_SHAPE", "fx", message);
                        }
                    }
                }
            }
            return problems;
        }

        static Dictionary<string, object> CheckedPresentation(string template, string id,
            Dictionary<string, object> target, Dictionary<string, object> options)
        {
            var o = PresentationOptions(template, options);
            var problems = PresentationProblems(template, id, target, o);
            if (problems.Count > 0)
                throw new StudioError(problems[0].Code, 400, new Dictionary<string, object>(StringComparer.Ordinal)
                { ["where"] = problems[0].Path, ["detail"] = problems[0].Message });
            return o;
        }

        static Made Theme(string id, Dictionary<string, object> options)
        {
            var o = CheckedPresentation("theme", id, null, options);
            var made = new Made();
            made.Manifest = D("scope", L("personal"), "permissions", L("theme"),
                "theme", D("vars", Get(o, "vars")));
            return made;
        }

        static Made Notices(string id, Dictionary<string, object> options)
        {
            var o = CheckedPresentation("notices", id, null, options);
            var made = new Made();
            made.Manifest = D("scope", L("personal"), "notices", Get(o, "notices"));
            return made;
        }

        static Made Skins(string id, Dictionary<string, object> target, Dictionary<string, object> options)
        {
            var o = CheckedPresentation("skins", id, target, options);
            var made = new Made();
            made.Manifest = D("permissions", L("assets.add", "assets.override"),
                "assets", SkinsOverlay(target != null ? "operator:" + Get(target, "key") : "", Get(o, "outfits")));
            return made;
        }

        static Made Fx(string id, string name, Dictionary<string, object> target, Dictionary<string, object> options,
            Dictionary<string, object> data, bool previous, string root, StudioAuthoring authoring)
        {
            string sourceKey = Get(options, "kitRef") is string kr && kr.Length > 0
                ? kr : Get(target, "key") as string ?? "char_102_texas";
            var source = StudioAuthoring.OfficialOperator(data, sourceKey);
            var normal = Obj(Get(source, "normal"));
            var elite = Obj(Get(source, "elite"));
            if (!previous)
            {
                bool summons = new[] { normal, elite }.Any(r => r != null
                    && ((Arr(Get(r, "tokens"))?.Count ?? 0) > 0
                        || (Arr(Get(r, "displayTokens"))?.Count ?? 0) > 0
                        || (Arr(Get(r, "skills")) ?? new List<object>()).Any(s => Get(Obj(s), "overrideTokenKey") != null)));
                if (summons)
                    throw new StudioError("PLUGIN_RECORD_TYPE", 400, new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["where"] = "kitRef", ["detail"] = "This carrier needs owner-specific summon records. Choose an operator without summons." });
                bool differs = new[] { "projectile", "canHitFly", "targetPriority" }.Any(k =>
                    !Equals(Get(normal, k), Get(elite, k)));
                if (differs)
                    throw new StudioError("PLUGIN_RECORD_TYPE", 400, new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["where"] = "kitRef", ["detail"] = "This carrier changes attack metadata between forms, which the compact format cannot preserve. Choose another operator." });
            }
            var preset = D("kitRef", Get(target, "key") as string ?? "char_102_texas",
                "bindings", L(D("slot", JsNum(Get(Obj(Get(normal, "skill")), "index") is double ix ? ix : 0.0),
                    "phase", "attack", "effect", "flash")));
            Spread(preset, options);
            var o = CheckedPresentation("fx", id, target, preset);
            var record = OperatorRecord(id, name, target,
                D("kitRef", Get(o, "kitRef")), data);
            var forms = Obj(Get(record, "forms"));
            foreach (var which in new[] { "normal", "elite" })
            {
                var src = Obj(Get(source, which));
                var form = Obj(Get(forms, which));
                foreach (var key in new[] { "dmgType", "attackKind", "placeOnRanged" })
                    if (src != null && src.ContainsKey(key)) form[key] = src[key];
            }
            foreach (var key in new[] { "projectile", "canHitFly", "targetPriority" })
                if (Get(normal, key) != null) record[key] = Get(normal, key);
            var manifest = D("scope", L("room"), "permissions", L("data.add"), "operators", L("data/operator.json"));
            var made = new Made { Manifest = manifest };
            if (Equals(Get(o, "source"), "official"))
            {
                string unitKey = Get(o, "unit") as string;
                var effects = authoring?.OfficialEffects() ?? new List<object>();
                var unit = effects.OfType<Dictionary<string, object>>()
                    .FirstOrDefault(u => Equals(Get(u, "key"), unitKey));
                var tools = Arr(Get(unit, "skills")) ?? new List<object>();
                var wanted = Obj(Get(o, "skills")) ?? new Dictionary<string, object>();
                if (unit == null || wanted.Values.Any(s => !tools.Contains(s)))
                    throw new StudioError("PLUGIN_RECORD_TYPE", 400, new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["where"] = "fx", ["detail"] = "Choose a unit and skills present in the local effects index" });
                record["fx"] = D("unit", Get(o, "unit"), "skills", Get(o, "skills"));
            }
            else
            {
                ((List<object>)manifest["permissions"]).Add("assets.add");
                manifest["assets"] = FxOverlay(id, o);
                if (Get(options, "flipbooks") == null)
                    made.Files["fx/flash.png"] = TemplateBytes(root, "cosmetic", "media/sample.png");
            }
            made.Files["data/operator.json"] = JsonText(record);
            made.Options = o;
            return made;
        }
    }
}
