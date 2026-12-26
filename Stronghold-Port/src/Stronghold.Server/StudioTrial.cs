using System.Text;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/studio/trial.js` + `trialChild.js` + `trialRunner.js` + `trialScenario.js` + `trialDraft.js`：
    /// 作者的隔离战斗 —— 校验插件文件夹、合成内容集、按场景录两遍真实 Battle 的快照 / 事件并比较。
    /// 原版每次比较开两个一次性子进程；这里在同一进程里同步跑（结果相同），外面只保留并发 / 超时 / 结果上限。
    /// **未移植**：golden 场景的 fields / diy 两族（roster / bonds / standins 已接 `GoldenScenarios`）。
    /// </summary>
    internal sealed class StudioTrial
    {
        const int Concurrent = 2;
        const int TimeoutMs = 20000;
        const long ResultBytes = 16L * 1024 * 1024;
        const long FrameBytes = 6L * 1024 * 1024;

        static readonly string[] DraftTemplates =
            { "numbers", "operator", "dsl", "meta", "mode", "fx", "bond", "item", "trait", "offers", "rules" };

        readonly StudioFiles _files;
        readonly StudioCheck _check;
        readonly PackIndex _registry;
        readonly ContentSetBuilder _sets;
        readonly StudioTargets.Index _index;
        readonly StudioAuthoring _authoring;
        readonly StudioPreview _preview;
        readonly string _root;
        readonly string _pluginsDir;
        int _running;

        public StudioTrial(StudioFiles files, StudioCheck check, PackIndex registry, ContentSetBuilder sets,
            StudioTargets.Index index, StudioAuthoring authoring, StudioPreview preview, string root)
        {
            _files = files;
            _check = check;
            _registry = registry;
            _sets = sets;
            _index = index;
            _authoring = authoring;
            _preview = preview;
            _root = root;
            _pluginsDir = Path.Combine(root, "plugins");
        }

        static Dictionary<string, object> D(params object[] kv) => KitShared.M(kv);
        static List<object> L(params object[] xs) => new List<object>(xs);
        static object Get(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : null;
        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        static List<object> Arr(object v) => v as List<object>;
        static bool Truthy(object v) => Json.Truthy(v);
        static string Str(object v) => Wire.Str(v);
        static double Num(object v, double d = 0) => v is double n && !double.IsNaN(n) && !double.IsInfinity(n) ? n : d;

        static readonly object GoldenGate = new object();
        static string _goldenRoot;
        static Dictionary<string, object> _goldenData;

        /// <summary>golden 模块级 `getData()` 的等价缓存（同一个 app 根只读一次）。</summary>
        static Dictionary<string, object> GoldenData(string root)
        {
            string key = Path.GetFullPath(root);
            lock (GoldenGate)
            {
                if (_goldenData != null && _goldenRoot == key) return _goldenData;
                _goldenData = Lobby.LoadData(key);
                _goldenRoot = key;
                return _goldenData;
            }
        }

        /// <summary>`trial.js TRIAL_LIMITS`：并发 2、20 秒、16 MB 结果。</summary>
        public async Task<Dictionary<string, object>> RunAsync(Dictionary<string, object> request, CancellationToken token)
        {
            string id = Get(request, "id") as string;
            if (!Manifests.IsPluginId(id))
                throw new StudioError("PLUGIN_ID", 400, D("id", id));
            if (Interlocked.Increment(ref _running) > Concurrent)
            {
                Interlocked.Decrement(ref _running);
                throw new StudioError("PLUGIN_STUDIO_TRIAL_BUSY", 429);
            }
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
            cts.CancelAfter(TimeoutMs);
            Task<Dictionary<string, object>> task = Task.Run(() => Execute(request, id, cts.Token), CancellationToken.None);
            try
            {
                var result = await task.WaitAsync(TimeSpan.FromMilliseconds(TimeoutMs + 250), token);
                if (Encoding.UTF8.GetByteCount(Wire.Stringify(result)) > ResultBytes)
                    throw new StudioError("PLUGIN_STUDIO_TRIAL_LIMIT", 413);
                return result;
            }
            catch (TimeoutException)
            {
                cts.Cancel();
                _ = task.ContinueWith(t => { _ = t.Exception; }, TaskScheduler.Default);
                throw new StudioError("PLUGIN_STUDIO_TRIAL_TIMEOUT", 504);
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                throw new StudioError("PLUGIN_STUDIO_TRIAL_TIMEOUT", 504);
            }
            finally
            {
                Interlocked.Decrement(ref _running);
            }
        }

        /// <summary>`trialChild.js` 的 `process.once('message')` 主体。</summary>
        Dictionary<string, object> Execute(Dictionary<string, object> request, string id, CancellationToken ct)
        {
            string temporary = null;
            try
            {
                _files.Root(id); // 与所有工坊读取同一条链接 / 路径门
                var draft = Get(request, "draft") as Dictionary<string, object>;
                string draftDir = null;
                PackIndex.PluginInfo plugin;
                Dictionary<string, object> disabled;
                if (draft != null)
                {
                    var originalManifest = Json.Parse(File.ReadAllText(Path.Combine(_files.Root(id), "plugin.json")))
                        as Dictionary<string, object>;
                    string template = Get(draft, "template") as string;
                    if (!Equals(Get(originalManifest, "class"), "content")
                        || Array.IndexOf(DraftTemplates, template) < 0)
                        throw new StudioError("PLUGIN_STUDIO_REQUEST", 400);
                    var (manifest, made) = StudioAuthoringSave.TrialPrepare(
                        _files, id, draft, _index, _authoring, _root);
                    temporary = Path.Combine(Path.GetTempPath(), "sp-studio-trial-" + Guid.NewGuid().ToString("N"));
                    draftDir = Path.Combine(temporary, id);
                    Directory.CreateDirectory(draftDir);
                    foreach (var f in StudioCandidates.Inventory(_files.Root(id)))
                        CopyInto(draftDir, f.Rel, f.Abs);
                    foreach (var kv in made)
                        if (kv.Key != "plugin.lock.json")
                            WriteTrialDraftFile(draftDir, kv.Key, kv.Value);
                    StageAuthorDependencies(temporary, id, manifest);
                    var draftCheck = _check.Check(draftDir, "plugins/" + id + "/");
                    if ((Arr(Get(draftCheck, "problems")) ?? new List<object>()).Count > 0)
                        return D("ok", false, "issues", Get(draftCheck, "issues") ?? new List<object>());
                    var draftLoaded = Get(draftCheck, "plugin") as PackIndex.Loaded;
                    plugin = ToInfo(draftLoaded);
                    disabled = draftLoaded?.Disabled;
                }
                else
                {
                    // 先拒绝整个文件夹里的链接，再调用任何读声明 JSON 的检查器。
                    foreach (var fRaw in _files.List(id))
                    {
                        var f = Obj(fRaw);
                        if (Equals(Get(f, "link"), true))
                            throw new StudioError("PLUGIN_STUDIO_PATH", 403, D("detail", Get(f, "rel")));
                    }
                    var check = _check.Check(_files.Root(id), "plugins/" + id + "/");
                    if ((Arr(Get(check, "problems")) ?? new List<object>()).Count > 0)
                        return D("ok", false, "issues", Get(check, "issues") ?? new List<object>());
                    var loaded = Get(check, "plugin") as PackIndex.Loaded;
                    plugin = ToInfo(loaded);
                    disabled = loaded?.Disabled;
                }

                // 脚本 / trusted 类在临时检查里一律是 `disabled`（信任闸门只在开服扫描时跑）：试玩是作者本地自检，
                // 与原版一致 —— 只要原生 mod 能加载就允许跑。
                if (plugin == null || (plugin.Status != "loaded" && !Trusted.IsScriptClass(plugin.Class)))
                {
                    var issues = new List<object>();
                    if (disabled != null) issues.Add(IssueOfDisabled(disabled));
                    else
                    {
                        foreach (var sRaw in (Arr(Get(_registry?.Report(), "skipped")) ?? new List<object>()))
                        {
                            var s = Obj(sRaw);
                            if (Equals(Get(s, "where"), "plugins/" + id + "/"))
                            {
                                issues.AddRange(Arr(Get(s, "issues")) ?? new List<object>());
                                break;
                            }
                        }
                    }
                    if (issues.Count == 0) issues.Add(IssueOfProblem(D("code", "PLUGIN_UNKNOWN")));
                    return D("ok", false, "issues", issues);
                }
                if (plugin.Class == "ui") throw new StudioError("PLUGIN_STUDIO_TRIAL_SCENARIO", 400);
                // 脚本类插件：C# 服务端没有 JS 运行时，试玩改用作者提供的 C# 原生 mod（`<app>/mods/<id>`）。
                // 与原版一致的纪律：试玩是作者本地自检，不经过服主信任闸门；但 dll 必须被 plugin.lock.json 覆盖。
                Dictionary<string, object> nativeKits = plugin.NativeKits;
                List<object> nativeInstallers = plugin.NativeInstallers;
                List<NativeMeta> nativeMetas = plugin.NativeMetas;
                // 试玩请求的 `settings` 与内容集那条规范化：原生 mod 的 `sp.settings` 必须看到同一份值。
                var reqSettings = Get(request, "settings") as Dictionary<string, object>;
                var mergedSettings = Patch.NormalizeSettings(
                    Get(plugin.Manifest, "settings") as Dictionary<string, object>, reqSettings);
                bool customSettings = reqSettings != null && reqSettings.Count > 0;
                if ((nativeKits == null || nativeInstallers == null || nativeMetas == null || customSettings)
                    && (plugin.Class == "script" || plugin.Class == "trusted"))
                {
                    var mod = NativeMods.Load(_root, id, mergedSettings,
                        (Get(plugin.Manifest, "overrides") as List<object>)?.OfType<string>().ToList());
                    if (mod.Error != null)
                        throw new StudioError("PLUGIN_STUDIO_TRIAL_FAILED", 400, D("detail", mod.Error));
                    nativeKits = mod.Kits.Count > 0 ? mod.Kits : null;
                    nativeInstallers = mod.Installers.Count > 0 ? mod.Installers : null;
                    nativeMetas = mod.Metas.Count > 0 ? mod.Metas : null;
                }
                if ((plugin.Class == "script" || plugin.Class == "trusted")
                    && nativeKits == null && nativeInstallers == null && nativeMetas == null)
                    throw new StudioError("PLUGIN_STUDIO_TRIAL_FAILED", 400,
                        D("detail", "a script plugin needs a C# native mod (<app>/mods/" + id + ") in this port"));

                var overrides = new Dictionary<string, PackIndex.PluginInfo>(StringComparer.Ordinal) { [id] = plugin };
                var baseBuild = _sets.Build(new List<object>());
                var setBuild = _sets.Build(new List<object> { D("id", id, "settings", Get(request, "settings")) },
                    false, overrides);
                if (baseBuild.Set == null) throw new StudioError("PLUGIN_STUDIO_TRIAL_FAILED", 500);
                if (setBuild.Set == null)
                    return D("ok", false, "issues",
                        setBuild.Problems.Select(p => (object)IssueOfProblem(p as Dictionary<string, object>)).ToList());
                var baseSet = baseBuild.Set;
                var set = setBuild.Set;

                var newOp = FirstNewOperator(baseSet, set);
                var wizard = draft ?? StudioAuthoringSave.Read(_files, id, _authoring);
                // 原版把向导对象送进 runner 前会补上 `id`（`{ ...wizard, id: request.id }`）。
                if (wizard != null)
                {
                    var withId = new Dictionary<string, object>(wizard, StringComparer.Ordinal);
                    withId["id"] = id;
                    wizard = withId;
                }
                string member = WizardMember(wizard);
                var op = Get(request, "operator") is string reqOp ? ChooseOperator(set.Data, reqOp)
                    : member != null ? ChooseOperator(set.Data, member)
                    : newOp ?? ChooseOperator(set.Data, null);
                var opponent = ChooseOperator(set.Data, Get(request, "opponent") as string);
                var original = BaselineOperator(baseSet.Data, op);
                var originalOpponent = BaselineOperator(baseSet.Data, opponent);

                // 两份场景都在安装插件数据之前造好（golden 会缓存官方数据）。
                var baseScene = TrialScenario(request, baseSet.Data, original, originalOpponent);
                var modScene = TrialScenario(request, set.Data, op, opponent);

                var reference = Equals(Get(wizard, "template"), "rules")
                    ? StudioGameplayTrial.Run(baseSet, baseScene, wizard, request) : null;
                var vanilla = RecordBattle(baseSet, baseScene, ct);
                OfficialBounds.InstallFromObject(set.Bounds);
                var exercise = StudioGameplayTrial.Run(set, modScene, wizard, request, nativeMetas);
                if (exercise != null && reference != null)
                    exercise["reference"] = Get(reference, "ruleChecks");
                if (Equals(Get(set.Rules, "morphPairing"), "plus")) modScene.Spec["morphPairing"] = "plus";
                var pluginBattle = RecordBattle(set, modScene, ct, nativeKits, nativeInstallers);

                var comparison = D(
                    "damage", Num(Get(pluginBattle, "damage")) - Num(Get(vanilla, "damage")),
                    "duration", Num(Get(Get(pluginBattle, "result") as Dictionary<string, object>, "time"))
                                - Num(Get(Get(vanilla, "result") as Dictionary<string, object>, "time")),
                    "baseline", Get(original, "name"),
                    "operator", Get(op, "name"),
                    "duel", modScene.Duel);
                var result = D("ok", true, "vanilla", vanilla, "plugin", pluginBattle);
                if (exercise != null) result["exercise"] = exercise;
                result["comparison"] = comparison;
                var staged = new List<string>();
                foreach (var uRaw in Arr(Get(draft, "uploads")) ?? new List<object>())
                    if (Get(Obj(uRaw), "path") is string up) staged.Add(up);
                ApplyFxReplay(result, id, plugin, set, draftDir, staged);
                return result;
            }
            catch (StudioError e)
            {
                return D("ok", false, "issues", L(IssueOfError(e)));
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception e)
            {
                Console.Error.WriteLine("[trial] " + e);
                return D("ok", false, "issues", L(IssueOfError(
                    new StudioError("PLUGIN_STUDIO_TRIAL_FAILED", 500, D()))));
            }
            finally
            {
                if (temporary != null)
                {
                    try { Directory.Delete(temporary, true); } catch (Exception) { /* 已经没了 */ }
                }
            }
        }

        // ---- 插件 / 文件夹 --------------------------------------------------------------------

        static PackIndex.PluginInfo ToInfo(PackIndex.Loaded l)
            => l == null ? null : new PackIndex.PluginInfo
            {
                Id = l.Id, Class = l.Class, Status = l.Status, Source = l.Source,
                Manifest = l.Manifest, Content = l.Content, Visual = l.Visual, Offers = l.Offers,
                Ui = l.Ui, Bytes = l.Bytes, Count = l.Count, Script = l.Script,
                NativeKits = l.NativeKits, NativeInstallers = l.NativeInstallers,
                NativeMetas = l.NativeMetas, NativeError = l.NativeError,
            };

        static void CopyInto(string dir, string rel, string abs)
        {
            string target = Path.Combine(new[] { dir }.Concat(rel.Split('/')).ToArray());
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Copy(abs, target, true);
        }

        /// <summary>`trialDraft.js writeTrialDraftFile`：只写包路径内的相对路径。</summary>
        static void WriteTrialDraftFile(string dir, string rel, byte[] bytes)
        {
            if (!Manifests.IsPackPath(rel) || Path.IsPathRooted(rel))
                throw new StudioError("PLUGIN_STUDIO_PATH", 403, D("detail", rel));
            string target = Path.Combine(new[] { dir }.Concat(rel.Split('/')).ToArray());
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            string tmp = Path.Combine(Path.GetDirectoryName(target),
                ".studio-" + Guid.NewGuid().ToString("N").Substring(0, 12) + ".tmp");
            File.WriteAllBytes(tmp, bytes);
            try { File.Move(tmp, target, true); }
            catch (Exception) { try { File.Delete(tmp); } catch (Exception) { /* 没了 */ } throw; }
        }

        /// <summary>`stageAuthorDependencies`：把依赖插件的普通文件也铺进临时目录（只读，不执行作者脚本）。</summary>
        void StageAuthorDependencies(string tmp, string id, Dictionary<string, object> manifest)
        {
            var queue = new Queue<Dictionary<string, object>>();
            queue.Enqueue(manifest);
            var seen = new HashSet<string>(StringComparer.Ordinal) { id };
            for (int i = 0; i < 256 && queue.Count > 0; i++)
            {
                var current = queue.Dequeue();
                var requires = Get(current, "requires") as Dictionary<string, object>;
                if (requires == null) continue;
                foreach (var dep in requires.Keys)
                {
                    if (seen.Contains(dep)) continue;
                    if (seen.Count >= 256) throw new StudioError("PLUGIN_STUDIO_SIZE", 413);
                    seen.Add(dep);
                    string source = Path.Combine(_pluginsDir, dep);
                    if (!Manifests.IsPluginId(dep) || !Directory.Exists(source)) continue;
                    string target = Path.Combine(tmp, dep);
                    if (!Directory.Exists(target))
                    {
                        Directory.CreateDirectory(target);
                        foreach (var f in StudioCandidates.Inventory(source)) CopyInto(target, f.Rel, f.Abs);
                    }
                    Dictionary<string, object> next = null;
                    try { next = Json.Parse(File.ReadAllText(Path.Combine(target, "plugin.json"))) as Dictionary<string, object>; }
                    catch (Exception) { /* 坏清单由检查器报告 */ }
                    if (next != null) queue.Enqueue(next);
                }
            }
        }

        // ---- 场景（trialScenario.js） ------------------------------------------------------------

        internal sealed class Scene
        {
            public Dictionary<string, object> Spec;
            public Dictionary<string, object> Stage;
            public double Cap;
            public bool Duel;
        }

        static Dictionary<string, object> ChessOf(Dictionary<string, object> data)
            => Get(data, "chess") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);

        static Dictionary<string, object> ChooseOperator(Dictionary<string, object> data, string id)
        {
            var chess = ChessOf(data);
            if (!string.IsNullOrEmpty(id) && chess.TryGetValue(id, out var exact) && exact is Dictionary<string, object> rec) return rec;
            if (!string.IsNullOrEmpty(id))
            {
                foreach (var v in chess.Values)
                    if (v is Dictionary<string, object> r && Equals(Get(r, "charId"), id)
                        && !Truthy(Get(r, "isGolden")) && !Truthy(Get(r, "isDiy")))
                        return r;
                throw new StudioError("PLUGIN_STUDIO_TARGET", 400, D("target", id));
            }
            foreach (var v in chess.Values)
                if (v is Dictionary<string, object> r && Equals(Get(r, "charId"), "char_102_texas")
                    && !Truthy(Get(r, "isGolden")))
                    return r;
            return null;
        }

        static Dictionary<string, object> BaselineOperator(Dictionary<string, object> data, Dictionary<string, object> record)
        {
            var chess = ChessOf(data);
            string chessId = Get(record, "chessId") as string;
            if (chessId != null && chess.TryGetValue(chessId, out var exact) && exact is Dictionary<string, object> rec) return rec;
            var keys = new List<object>
            {
                Get(record, "kitRef"),
                Get(Get(record, "assets") as Dictionary<string, object>, "spine"),
                Get(Get(record, "assets") as Dictionary<string, object>, "avatar"),
            };
            foreach (var v in chess.Values)
                if (v is Dictionary<string, object> r && !Truthy(Get(r, "isGolden")))
                {
                    var charId = Get(r, "charId");
                    if (keys.Any(k => k != null && Equals(k, charId))) return r;
                }
            return ChooseOperator(data, null);
        }

        static Dictionary<string, object> FirstNewOperator(ContentSet baseSet, ContentSet set)
        {
            var baseChess = ChessOf(baseSet.Data);
            foreach (var v in ChessOf(set.Data).Values)
                if (v is Dictionary<string, object> r && !Truthy(Get(r, "isGolden")))
                {
                    string chessId = Get(r, "chessId") as string;
                    if (chessId != null && !baseChess.ContainsKey(chessId)) return r;
                }
            return null;
        }

        static Dictionary<string, object> WithoutNulls(Dictionary<string, object> d)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in d) if (kv.Value != null) outp[kv.Key] = kv.Value;
            return outp;
        }

        static string WizardMember(Dictionary<string, object> wizard)
        {
            if (wizard == null) return null;
            string template = Get(wizard, "template") as string;
            var options = Get(wizard, "options") as Dictionary<string, object>;
            if (template == "bond")
            {
                var members = Arr(Get(options, "members"));
                return members != null && members.Count > 0 ? members[0] as string : null;
            }
            if (template == "trait")
            {
                string charId = Get(options, "charId") as string;
                if (!string.IsNullOrEmpty(charId)) return charId;
                string target = Get(wizard, "target") as string;
                return target != null && target.StartsWith("operator:", StringComparison.Ordinal)
                    ? target.Substring("operator:".Length) : null;
            }
            return null;
        }

        Scene TrialScenario(Dictionary<string, object> request, Dictionary<string, object> data,
            Dictionary<string, object> op, Dictionary<string, object> opponent)
        {
            string scenario = Get(request, "scenario") as string ?? "dummy";
            if (scenario.StartsWith("golden:", StringComparison.Ordinal))
            {
                var parts = scenario.Split(':');
                if (parts.Length != 3
                    || Array.IndexOf(new[] { "roster", "bonds", "fields", "standins", "diy" }, parts[1]) < 0)
                    throw new StudioError("PLUGIN_STUDIO_TRIAL_SCENARIO", 400);
                // 原版 import 的是 tools/golden.mjs 的 scenariosOf：数据按**该模块自己的 ROOT**（tools 的真实路径的上一级）
                // 读官方 data/*.json，不是这一个内容集；tools 是链接时（冒烟测试的临时 app）Node 解析到真实发行包。
                string toolsFile = Path.Combine(_root, "tools", "golden.mjs");
                if (!File.Exists(toolsFile)) throw new StudioError("PLUGIN_STUDIO_TRIAL_SCENARIO", 400);
                string goldenRoot = _root;
                try
                {
                    // tools 目录本身可能是链接（冒烟测试的临时 app 把 tools junction 到发行包）：解析最外层真实目录，
                    // 与 Node 的 ESM 解析一致（ROOT = tools 真实路径的上一级）。
                    var toolsDir = new DirectoryInfo(Path.Combine(_root, "tools"));
                    string realTools = toolsDir.ResolveLinkTarget(true)?.FullName ?? toolsDir.FullName;
                    goldenRoot = Path.GetDirectoryName(Path.GetFullPath(realTools));
                }
                catch (Exception) { /* 解析不了就按本 app 根 */ }
                var official = GoldenData(goldenRoot);
                var sc = GoldenScenarios.ScenariosOf(parts[1], official)
                    .FirstOrDefault(x => Equals(Get(x, "id"), parts[2]));
                if (sc == null) throw new StudioError("PLUGIN_STUDIO_TRIAL_SCENARIO", 400);
                var input = new Dictionary<string, object>(sc, StringComparer.Ordinal)
                {
                    ["battleId"] = sc["id"], ["fieldId"] = "studio-trial", ["content"] = "full",
                };
                object capRaw = Json.Truthy(Get(sc, "cap")) ? Get(sc, "cap")
                    : Json.Truthy(Get(sc, "timeLimit")) ? Get(sc, "timeLimit") : 200.0;
                return new Scene
                {
                    Spec = Spec.BuildBattleSpec(input),
                    Cap = Math.Min(Num(capRaw, 200), 240),
                    Duel = false,
                };
            }
            if (scenario != "dummy" && scenario != "wave" && scenario != "duel")
                throw new StudioError("PLUGIN_STUDIO_TRIAL_SCENARIO", 400);
            double seconds = request.ContainsKey("seconds") ? Num(Get(request, "seconds"), double.NaN) : 30;
            bool secondsOk = !double.IsNaN(seconds) && seconds == Math.Floor(seconds) && seconds >= 1 && seconds <= 120;
            double seed = request.ContainsKey("seed") ? Num(Get(request, "seed"), double.NaN) : 1;
            bool seedOk = !request.ContainsKey("seed") ? true
                : !double.IsNaN(seed) && seed == Math.Floor(seed) && seed >= 1 && seed <= 0xffffffffL;
            if (!secondsOk || !seedOk) throw new StudioError("PLUGIN_STUDIO_TRIAL_SCENARIO", 400);

            var rows = new List<object>();
            for (int r = 0; r < 19; r++) rows.Add(new string('#', 21));
            for (int r = 9; r <= 12; r++) rows[r] = "##ErrrrrrrS##########";
            const string stageId = "studio-trial-lane";
            var stage = D("id", stageId, "name", stageId, "rows", rows, "devices", new List<object>());
            var routes = new List<object>
            {
                D("motion", "WALK", "start", L(10.0, 10.0), "end", L(10.0, 2.0), "checkpoints", new List<object>()),
            };
            var spawns = new List<object>();
            var overrides = new Dictionary<string, object>(StringComparer.Ordinal);
            var units = new List<object>
            {
                D("uid", 1.0, "chessId", Get(op, "chessId"), "row", 10.0, "col", 5.0, "dir", "RIGHT"),
            };
            bool duel = false;
            if (scenario == "duel")
            {
                units.Add(D("uid", 2.0, "chessId", Get(opponent, "chessId"), "row", 10.0, "col", 6.0, "dir", "LEFT"));
                duel = true;
            }
            else if (scenario == "wave")
            {
                string key = Get(request, "wave") as string ?? "act1autochess_01";
                var wave = Get(Get(data, "waves") as Dictionary<string, object>, key) as Dictionary<string, object>;
                if (wave == null || Equals(Get(wave, "kind"), "boss"))
                    throw new StudioError("PLUGIN_STUDIO_TRIAL_SCENARIO", 400);
                var converted = SimData.SpawnsFromTemplate(wave);
                routes = Arr(Get(converted, "routes")) ?? new List<object>();
                // JS 的 undefined 值在 JSON 里整条消失；C# 侧 null 键要先摘掉，spec 才逐字节相同。
                spawns = (Arr(Get(converted, "spawns")) ?? new List<object>())
                    .Select(s => (object)(s is Dictionary<string, object> sd ? WithoutNulls(sd) : s)).ToList();
                overrides = Get(wave, "overrides") as Dictionary<string, object>
                    ?? new Dictionary<string, object>(StringComparer.Ordinal);
            }
            else
            {
                const string key = "enemy_1007_slime";
                spawns = new List<object>
                {
                    D("time", 0.0, "enemyKey", key, "routeIndex", 0.0, "count", 1.0, "interval", 0.0, "pos", L(10.0, 6.0)),
                };
                overrides = D(key, D("stats", D("maxHp", 1000000.0, "atk", 0.0, "def", 0.0, "res", 0.0, "moveSpeed", 0.0)));
            }
            var spec = Spec.BuildBattleSpec(D(
                "fieldId", "studio-trial",
                "seed", request.ContainsKey("seed") ? seed : 1.0,
                "kind", "normal", "modeId", "mode_single_normal", "round", 1.0,
                "stageId", stageId, "timeLimit", seconds,
                "players", new List<object>
                {
                    D("playerId", "studio", "seat", 0.0, "side", "L", "colOffset", 0.0,
                        "units", units, "bonds", new Dictionary<string, object>(StringComparer.Ordinal)),
                },
                "routes", routes, "spawns", spawns, "enemyOverrides", overrides,
                "flags", D("dpInit", 99.0, "dpMax", 99.0)));
            return new Scene { Spec = spec, Stage = stage, Cap = seconds, Duel = duel };
        }

        // ---- 录一场（trialRunner.js recordBattle） ------------------------------------------------

        static Dictionary<string, object> RecordBattle(ContentSet set, Scene scene, CancellationToken ct,
            Dictionary<string, object> kits = null, List<object> installers = null)
        {
            var raw = set.Data;
            if (scene.Stage != null)
            {
                var stages = new Dictionary<string, object>(
                    Get(set.Data, "stages") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal),
                    StringComparer.Ordinal);
                stages[Str(Get(scene.Stage, "id"))] = scene.Stage;
                raw = new Dictionary<string, object>(set.Data, StringComparer.Ordinal) { ["stages"] = stages };
            }
            SimData.SetSimData(raw);
            OfficialBounds.InstallFromObject(set.Bounds);
            var spec = new Dictionary<string, object>(scene.Spec, StringComparer.Ordinal) { ["cs"] = set.Cs };
            // `installServerOperatorTraits(set.data)`：表必须在构造前给（C# 的 SetupUnit 在构造期跑；原版在 start() 才装载）。
            // vanilla 的官方数据没有 operatorTrait 记录，这张表为空 —— 与「装完再跑」等价。
            var opts = D("quiet", true, "recordEvents", true, "operatorTraits", OperatorTraits.TraitTable(raw));
            if (kits != null && kits.Count > 0) opts["kits"] = kits;
            if (installers != null && installers.Count > 0) opts["battleInstallers"] = installers;
            var battle = Spec.CreateBattleFromSpec(spec, new SimData.DataSource(raw), opts);
            if (scene.Duel) battle.autoFinish = false;
            var duelDamage = new Dictionary<int, double>();
            if (scene.Duel)
                battle.On("damaged", (ctxObj, _) =>
                {
                    if (ctxObj is DamagedCtx d && d.source != null && !ReferenceEquals(d.source, d.target))
                    {
                        int uid = d.source.id;
                        duelDamage[uid] = (duelDamage.TryGetValue(uid, out var n) ? n : 0) + d.amount;
                    }
                });
            battle.Start();
            var field = battle.FieldMeta();
            var frames = new List<object>();
            var events = new Dictionary<string, object>(StringComparer.Ordinal);
            long bytes = 0;
            void Capture()
            {
                var ev = battle.DrainEvents();
                foreach (var eRaw in ev)
                {
                    if (!(eRaw is List<object> tuple) || tuple.Count == 0) continue;
                    string key = Str(tuple[0]);
                    events[key] = (events.TryGetValue(key, out var n) ? Num(n) : 0) + 1;
                }
                var frame = D("snap", battle.SnapshotAll(), "ev", ev);
                bytes += Encoding.UTF8.GetByteCount(Wire.Stringify(frame));
                if (bytes > FrameBytes) throw new StudioError("PLUGIN_STUDIO_TRIAL_LIMIT", 413);
                frames.Add(frame);
            }
            Capture();
            var pair = battle.allyUnits.Take(2).ToList();
            if (scene.Duel) foreach (var u in pair) battle.SetAllyTarget(u);
            string winner = null;
            double capTicks = Math.Ceiling(scene.Cap * 30);
            for (int tick = 0; tick < capTicks && !battle.finished; tick++)
            {
                ct.ThrowIfCancellationRequested();
                battle.Step();
                if (scene.Duel)
                {
                    for (int i = 0; i < pair.Count; i++)
                    {
                        var u = pair[i];
                        var other = i == 0 ? (pair.Count > 1 ? pair[1] : null) : pair[0];
                        if (u != null && u.alive && other != null && other.alive && u.canAct && u.atkCd <= 0
                            && !(u.s.flags.TryGetValue("disarm", out var disarm) && disarm)
                            && !(u.profile != null && u.profile.noAttack))
                        {
                            u.skill?.OnAboutToAttack();
                            battle.ForceAttack(u, new List<Unit> { other });
                            u.atkCd = Math.Max(u.atkCd, u.s.interval);
                        }
                    }
                    if (pair.Any(u => u == null || !u.alive))
                    {
                        winner = pair.Count > 0 && pair[0] != null && pair[0].alive ? "left"
                            : pair.Count > 1 && pair[1] != null && pair[1].alive ? "right" : "draw";
                        battle.ForceEnd("forced");
                    }
                }
                if (tick % 3 == 2 || battle.finished) Capture();
            }
            if (!battle.finished) battle.ForceEnd("forced");
            Capture();

            var result = battle.Result();
            var units = new List<object>();
            double damage = 0;
            foreach (var u in battle.units)
            {
                if (u.kind != "op") continue;
                double dealt = scene.Duel
                    ? (duelDamage.TryGetValue(u.id, out var dd) ? dd : 0)
                    : u.stats.dmg;
                units.Add(D("id", (double)u.id, "defId", u.defId, "name", u.name,
                    "damage", dealt, "healing", u.stats.heal, "taken", u.stats.taken,
                    "kills", u.stats.kills, "attacks", u.stats.attacks));
                damage += dealt;
            }
            string reason = Str(Get(result, "reason"));
            string outcome;
            if (scene.Duel) outcome = winner ?? "draw";
            else if (reason == "cleared")
                outcome = Num(Get(result, "resolved")) == Num(Get(result, "killed")) ? "win" : "loss";
            else outcome = reason == "timeout" ? "timeout" : "loss";

            var rawStages = Get(raw, "stages") as Dictionary<string, object>;
            var stageOut = Get(rawStages, Str(Get(spec, "stageId")));
            var errors = new List<object>();
            foreach (var eRaw in battle.errors)
            {
                var e = Obj(eRaw);
                errors.Add(D("label", Get(e, "label"), "who", Get(e, "who"), "message", Get(e, "message")));
            }
            return D("cs", set.Cs, "spec", spec, "field", field, "frames", frames, "result", result,
                "events", events, "units", units, "damage", damage, "outcome", outcome,
                "stage", stageOut, "errors", errors);
        }

        // ---- fxReplay.js ------------------------------------------------------------------------

        /// <summary>`addFxReplay(result, registry, selected, data, files)`：把插件（含依赖）的 fx 覆盖与
        /// 画面用到的记录带上，草稿的上传图内联成 data URL。</summary>
        void ApplyFxReplay(Dictionary<string, object> result, string selected, PackIndex.PluginInfo plugin,
            ContentSet set, string draftDir, List<string> staged)
        {
            if (!(Get(result, "plugin") is Dictionary<string, object> pluginBattle)) return;
            var ids = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            void Visit(string id, int depth)
            {
                if (depth > 32 || !seen.Add(id)) return;
                var manifest = id == selected ? plugin?.Manifest : _registry?.Plugin(id)?.Manifest;
                var requires = Get(manifest, "requires") as Dictionary<string, object>;
                if (requires != null) foreach (var dep in requires.Keys) Visit(dep, depth + 1);
                ids.Add(id);
            }
            Visit(selected, 0);

            string RootOf(string id) => id == selected && draftDir != null ? draftDir : _files.Root(id);
            var fx = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var id in ids)
            {
                var preview = _preview.Preview(id, RootOf(id));
                foreach (var opRaw in Arr(Get(preview, "ops")) ?? new List<object>())
                {
                    var op = Obj(opRaw);
                    var at = Arr(Get(op, "at"));
                    if (at == null || at.Count == 0 || Str(at[0]) != "fx" || Get(op, "value") == null) continue;
                    fx[id] = Get(op, "value");
                }
            }
            // 草稿里暂存的翻页书 png 内联（最多 8 MiB；结果总上限 16 MiB）。
            long imageBytes = 0;
            var images = Obj(Get(Obj(Get(fx, selected)), "images"));
            if (images != null)
                foreach (var rel in new HashSet<string>(staged, StringComparer.Ordinal))
                {
                    if (!(Get(images, rel) is Dictionary<string, object> image)) continue;
                    string abs = Path.Combine(new[] { RootOf(selected) }.Concat(rel.Split('/')).ToArray());
                    var info = new FileInfo(abs);
                    imageBytes += info.Exists ? info.Length : 0;
                    if (imageBytes > 8L * 1024 * 1024)
                        throw new StudioError("PLUGIN_STUDIO_TRIAL_LIMIT", 413);
                    try
                    {
                        image["url"] = "data:image/png;base64," + Convert.ToBase64String(File.ReadAllBytes(abs));
                    }
                    catch (Exception) { /* 读不了就不内联（原版会抛，但这条只影响草稿图片） */ }
                }

            var infos = new List<object>();
            foreach (var uRaw in Arr(Get(Obj(Get(pluginBattle, "field")), "units")) ?? new List<object>())
                infos.Add(uRaw);
            foreach (var frameRaw in Arr(Get(pluginBattle, "frames")) ?? new List<object>())
                foreach (var evRaw in Arr(Get(Obj(frameRaw), "ev")) ?? new List<object>())
                {
                    var ev = Arr(evRaw);
                    if (ev != null && ev.Count > 1 && Str(ev[0]) == "spawn" && ev[1] is Dictionary<string, object> spawn)
                        infos.Add(spawn);
                }
            var records = D("chess", new Dictionary<string, object>(StringComparer.Ordinal),
                "enemies", new Dictionary<string, object>(StringComparer.Ordinal),
                "tokens", new Dictionary<string, object>(StringComparer.Ordinal),
                "backups", D("units", new Dictionary<string, object>(StringComparer.Ordinal)));
            foreach (var infoRaw in infos)
            {
                var info = Obj(infoRaw);
                if (info == null) continue;
                string file = Str(Get(info, "side")) == "enemy" ? "enemies"
                    : Str(Get(info, "kind")) == "token" ? "tokens" : "chess";
                string defId = Str(Get(info, "defId"));
                var table = Get(set.Data, file) as Dictionary<string, object>;
                if (defId != null && table != null && table.TryGetValue(defId, out var rec))
                    ((Dictionary<string, object>)records[file])[defId] = rec;
                var diy = Obj(Get(info, "diy"));
                string diyChar = Str(Get(diy, "charId"));
                var backupUnits = Get(Obj(Get(set.Data, "backups")), "units") as Dictionary<string, object>;
                Dictionary<string, object> backups = null;
                if (diyChar != null && backupUnits != null && backupUnits.TryGetValue(diyChar, out var recB))
                    backups = Obj(recB);
                if (diyChar != null && backups != null)
                    ((Dictionary<string, object>)Get(Obj(records["backups"]), "units"))[diyChar] = backups;
            }
            bool hasFx = fx.Count > 0
                || ((Dictionary<string, object>)records["chess"]).Values.Any(r => Get(Obj(r), "fx") != null)
                || ((Dictionary<string, object>)Get(Obj(records["backups"]), "units")).Values.Any(r => Get(Obj(r), "fx") != null);
            if (hasFx)
            {
                pluginBattle["fxAssets"] = fx;
                pluginBattle["renderRecords"] = records;
            }
        }

        // ---- issue 形状 -------------------------------------------------------------------------

        /// <summary>`trialChild.js issue(p)`：把一条发现包成试玩应答里的 issue。</summary>
        static Dictionary<string, object> IssueOfProblem(Dictionary<string, object> p)
        {
            p ??= new Dictionary<string, object>(StringComparer.Ordinal);
            string message = Get(p, "message") as string ?? Get(p, "zh") as string ?? Get(p, "text") as string ?? "";
            var parms = new Dictionary<string, object>(
                Get(p, "params") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal),
                StringComparer.Ordinal);
            string where = Get(p, "path") as string ?? Get(p, "file") as string ?? "";
            parms["where"] = where;
            parms["detail"] = message;
            var issue = D("level", "problem", "code", Get(p, "code") as string ?? "PLUGIN_INVALID", "text", message);
            if (Get(p, "file") is string file) issue["file"] = file;
            issue["params"] = parms;
            return issue;
        }

        static Dictionary<string, object> IssueOfDisabled(Dictionary<string, object> disabled)
        {
            var p = new Dictionary<string, object>(disabled, StringComparer.Ordinal);
            if (!p.ContainsKey("code")) p["code"] = "PLUGIN_SCRIPTS_DISABLED";
            return IssueOfProblem(p);
        }

        /// <summary>`issue({ code, params })`：错误路径没有 message / file。</summary>
        static Dictionary<string, object> IssueOfError(StudioError e)
        {
            string code = e.Code != null && e.Code.StartsWith("PLUGIN_", StringComparison.Ordinal)
                ? e.Code : "PLUGIN_STUDIO_TRIAL_FAILED";
            // `issue({ code, params })`：没有 path / file / message，所以 where 与 detail 一律是空串。
            var parms = new Dictionary<string, object>(e.Params, StringComparer.Ordinal)
            {
                ["where"] = "",
                ["detail"] = "",
            };
            return D("level", "problem", "code", code, "text", "", "params", parms);
        }
    }
}


