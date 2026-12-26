using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/largeAssets.js`：启动期「大型资源」（地图 / 场景那类大文件）完整性检查与补齐的**进程侧**。
    ///
    /// 判据与下载都在 `tools/large-assets.mjs`（认 `data/large-assets.json`，缺的从 `SP_CDN_BASE` 取回）。这一层只做：
    ///   * 起服之后**后台**把那个工具当子进程跑一遍（`--repair --json`），**不挡监听**：缺就补，不缺就是本地核对；
    ///   * 把 stdout 的 NDJSON 收成一份可读状态，给控制台与 `GET /assets-status.json` 用；
    ///   * stderr 的人话原样转进服务器控制台。
    ///
    /// 关掉：`SP_LARGE_ASSETS=off`（服务器与工具都认）。状态机：off → checking → ok / repairing / needs-attention /
    /// unavailable / failed。**永不阻塞、永不抛**。
    ///
    /// 另有「资源查看」面板的两件事：`--list --json` 的清单快照（5 秒缓存）与强制重下（单飞）。
    /// </summary>
    internal sealed class LargeAssets
    {
        public const string StatusPath = "/assets-status.json";
        public const string ListPath = "/assets-list.json";
        public const string RedownloadPath = "/assets-redownload.json";

        static readonly string[] OffValues = { "off", "0", "false", "no" };
        const double ListTtlMs = 5000;
        static readonly string[] ToolRel = { "tools", "large-assets.mjs" };

        sealed class State
        {
            public bool Enabled;
            public string Phase = "off";
            public string Mode;
            public string Target;
            public double? StartedAt;
            public double? FinishedAt;
            public string Base;
            public Dictionary<string, object> Totals;
            public Dictionary<string, object> Progress;
            public int Repaired;
            public int Failed;
            public string Note = "";
            public List<object> Recent = new List<object>();
            public List<object> Failures = new List<object>();
        }

        readonly string _root;
        readonly object _gate = new object();
        State _status = new State();
        Process _child;
        (Dictionary<string, object> Payload, double At)? _listCache;

        public LargeAssets(string appDir) => _root = Path.GetFullPath(appDir);

        // ---- 起服 / 停机 -------------------------------------------------------------------------

        /// <summary>`startLargeAssetsCheck`：起服之后调用一次，后台核对 + 补齐，立刻返回。</summary>
        public void Start()
        {
            lock (_gate)
            {
                if (_child != null) return;
                string offValue = (Environment.GetEnvironmentVariable("SP_LARGE_ASSETS") ?? "").Trim().ToLowerInvariant();
                bool off = OffValues.Contains(offValue);
                _status = new State
                {
                    Enabled = !off,
                    Phase = off ? "off" : "checking",
                    StartedAt = NowMs(),
                    Base = Environment.GetEnvironmentVariable("SP_CDN_BASE"),
                };
                if (off) return;
                Spawn(new[] { "--repair", "--json" }, "check", null);
            }
        }

        /// <summary>`stopLargeAssetsCheck`：优雅停机时把子进程收掉（下到一半的 `.part` 下次续传）。</summary>
        public void Stop()
        {
            Process child;
            lock (_gate) { child = _child; _child = null; }
            try { child?.Kill(true); } catch { /* 已经没了 */ }
        }

        // ---- 状态 ---------------------------------------------------------------------------------

        /// <summary>`largeAssetsStatus()`：一份冻结副本（`running` / `busy` / `listCached` + 末 8 条）。</summary>
        public Dictionary<string, object> Status()
        {
            lock (_gate)
            {
                var copy = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["enabled"] = _status.Enabled,
                    ["phase"] = _status.Phase,
                    ["mode"] = _status.Mode,
                    ["target"] = _status.Target,
                    ["startedAt"] = _status.StartedAt.HasValue ? (object)_status.StartedAt.Value : null,
                    ["finishedAt"] = _status.FinishedAt.HasValue ? (object)_status.FinishedAt.Value : null,
                    ["base"] = _status.Base,
                    ["totals"] = _status.Totals,
                    ["progress"] = _status.Progress,
                    ["repaired"] = (double)_status.Repaired,
                    ["failed"] = (double)_status.Failed,
                    ["note"] = _status.Note,
                    ["running"] = _child != null,
                    ["busy"] = _child != null,
                    ["listCached"] = _listCache.HasValue && NowMs() - _listCache.Value.At < ListTtlMs,
                    ["recent"] = _status.Recent.Skip(Math.Max(0, _status.Recent.Count - 8)).ToList(),
                    ["failures"] = _status.Failures.Skip(Math.Max(0, _status.Failures.Count - 8)).ToList(),
                };
                return copy;
            }
        }

        public bool Enabled { get { lock (_gate) return _status.Enabled; } }
        public bool Busy { get { lock (_gate) return _child != null; } }

        // ---- 清单快照（`--list --json`）----------------------------------------------------------

        /// <summary>`readResourceList`：5 秒内复用；否则跑一次 `--list --json`。失败记一行日志、回 null。</summary>
        public Dictionary<string, object> ReadResourceList(bool force = false)
        {
            lock (_gate)
            {
                if (!force && _listCache.HasValue && NowMs() - _listCache.Value.At < ListTtlMs) return _listCache.Value.Payload;
            }
            var payload = RunListTool();
            if (payload != null)
            {
                lock (_gate) { _listCache = (payload, NowMs()); }
            }
            return payload;
        }

        Dictionary<string, object> RunListTool()
        {
            string tool = Path.Combine(_root, Path.Combine(ToolRel));
            string stdout = "", stderr = "";
            int code = -1;
            try
            {
                var info = new ProcessStartInfo
                {
                    FileName = NodePath(),
                    WorkingDirectory = _root,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                };
                info.ArgumentList.Add(tool);
                info.ArgumentList.Add("--list");
                info.ArgumentList.Add("--json");
                using var process = Process.Start(info);
                if (process == null) throw new InvalidOperationException("the tool did not start");
                var outTask = process.StandardOutput.ReadToEndAsync();
                var errTask = process.StandardError.ReadToEndAsync();
                process.WaitForExit();
                stdout = outTask.GetAwaiter().GetResult();
                stderr = errTask.GetAwaiter().GetResult();
                code = process.ExitCode;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("[大资源] 清单读取失败：" + e.Message);
                return null;
            }
            Dictionary<string, object> list = null;
            foreach (var line in stdout.Split('\n'))
            {
                if (line.Trim().Length == 0) continue;
                try
                {
                    var ev = Stronghold.Sim.Json.Parse(line) as Dictionary<string, object>;
                    if (ev != null && ev.TryGetValue("type", out var type) && type is string t && t == "list") list = ev;
                }
                catch { /* 非 JSON 行忽略 */ }
            }
            if (list == null)
            {
                Console.Error.WriteLine("[大资源] 清单读取失败：" + (stderr.Trim().Length > 0 ? stderr.Trim() : "list exited " + code));
                return null;
            }
            return list;
        }

        // ---- 强制重下（单飞）----------------------------------------------------------------------

        /// <summary>`startRedownload`：`target` 只认 `all` / 组名 / `assets/...` 路径；忙 ⇒ false。</summary>
        public bool StartRedownload(string target = "all")
        {
            lock (_gate)
            {
                if (_child != null) return false;
                string raw = target ?? "all";
                string safe = System.Text.RegularExpressions.Regex.IsMatch(raw, "^(all|[A-Za-z0-9._-]+(/[A-Za-z0-9._-]+)*)$") ? raw : "all";
                _status = new State
                {
                    Enabled = true,
                    Phase = "checking",
                    StartedAt = NowMs(),
                    Base = Environment.GetEnvironmentVariable("SP_CDN_BASE") ?? _status.Base,
                };
                _listCache = null; // 重下会改盘上的东西：旧快照立刻作废
                Spawn(new[] { "--repair", "--json", "--force", "--only", safe }, "redownload", safe);
                return true;
            }
        }

        // ---- 子进程 -------------------------------------------------------------------------------

        void Spawn(string[] args, string mode, string target)
        {
            _status.Mode = mode;
            _status.Target = target;
            string tool = Path.Combine(_root, Path.Combine(ToolRel));
            try
            {
                var info = new ProcessStartInfo
                {
                    FileName = NodePath(),
                    WorkingDirectory = _root,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                };
                info.ArgumentList.Add(tool);
                foreach (var arg in args) info.ArgumentList.Add(arg);
                var process = new Process { StartInfo = info, EnableRaisingEvents = true };
                process.OutputDataReceived += (_, e) =>
                {
                    if (e.Data == null) return;
                    string line = e.Data.Trim();
                    if (line.Length == 0) return;
                    try
                    {
                        var ev = Stronghold.Sim.Json.Parse(line) as Dictionary<string, object>;
                        if (ev != null) Absorb(ev);
                    }
                    catch { /* 非 JSON 的行（工具的人话）不该出现在 stdout；忽略 */ }
                };
                process.ErrorDataReceived += (_, e) =>
                {
                    if (!string.IsNullOrWhiteSpace(e.Data)) Console.WriteLine(e.Data);
                };
                process.Exited += (_, __) =>
                {
                    lock (_gate)
                    {
                        if (ReferenceEquals(_child, process)) _child = null;
                        int? code = null;
                        try { code = process.ExitCode; } catch { }
                        if (_status.Phase == "checking") _status.Phase = code.GetValueOrDefault() != 0 ? "needs-attention" : "ok";
                        else if (code.GetValueOrDefault() != 0 && _status.Phase == "ok") _status.Phase = "needs-attention";
                        if (_status.Note.Length == 0) _status.Note = code.GetValueOrDefault() != 0 ? "exit " + code.Value : "";
                        _status.FinishedAt ??= NowMs();
                    }
                };
                process.Start();
                _child = process;
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
            }
            catch (Exception e)
            {
                _status.Phase = "failed";
                _status.Note = e.Message;
                _status.FinishedAt = NowMs();
            }
        }

        /// <summary>`absorb`：`tools/large-assets.mjs --json` 的一行事件。</summary>
        void Absorb(Dictionary<string, object> ev)
        {
            string type = ev.TryGetValue("type", out var rawType) && rawType is string t ? t : null;
            lock (_gate)
            {
                switch (type)
                {
                    case "snapshot":
                        _status.Note = Num(ev, "files").ToString("0") + " files";
                        break;
                    case "plan":
                    {
                        _status.Totals = Dict(ev, "totals");
                        double needBytes = _status.Totals != null && _status.Totals.TryGetValue("needBytes", out var rawNeed) && rawNeed is double n ? n : 0;
                        _status.Phase = _status.Totals != null && needBytes != 0 ? "repairing" : "ok";
                        if (_status.Phase == "ok") _status.FinishedAt = NowMs();
                        break;
                    }
                    case "start":
                        _status.Phase = "repairing";
                        _status.Progress = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["done"] = 0.0,
                            ["total"] = Num(ev, "total"),
                            ["receivedBytes"] = 0.0,
                            ["expectedBytes"] = Num(ev, "expectedBytes"),
                            ["bytesPerSec"] = 0.0,
                        };
                        if (ev.TryGetValue("base", out var rawBase) && rawBase is string baseText) _status.Base = baseText;
                        _status.Recent.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["rel"] = "", ["size"] = 0.0, ["status"] = "start",
                        });
                        break;
                    case "file":
                    {
                        string rel = Str(ev, "rel");
                        string fileStatus = Str(ev, "status");
                        _status.Recent.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["rel"] = rel,
                            ["size"] = Num(ev, "size"),
                            ["status"] = fileStatus,
                            ["sha"] = ev.TryGetValue("sha", out var rawSha) && rawSha is bool sha && sha,
                        });
                        if (fileStatus != "ok")
                        {
                            _status.Failures.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["rel"] = rel,
                                ["status"] = fileStatus,
                                ["error"] = Str(ev, "error") ?? "",
                            });
                        }
                        break;
                    }
                    case "progress":
                        _status.Progress = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["done"] = Num(ev, "done"),
                            ["total"] = Num(ev, "total"),
                            ["receivedBytes"] = Num(ev, "receivedBytes"),
                            ["expectedBytes"] = Num(ev, "expectedBytes"),
                            ["bytesPerSec"] = Num(ev, "bytesPerSec"),
                        };
                        break;
                    case "done":
                        _status.Repaired = (int)Num(ev, "repaired");
                        _status.Failed = (int)Num(ev, "failed");
                        _status.Phase = _status.Failed != 0 ? "needs-attention" : "ok";
                        _status.FinishedAt = NowMs();
                        break;
                    case "summary":
                    {
                        if (ev.ContainsKey("repaired")) _status.Repaired = (int)Num(ev, "repaired");
                        if (ev.ContainsKey("failed")) _status.Failed = (int)Num(ev, "failed");
                        var totals = Dict(ev, "totals");
                        if (totals != null) _status.Totals = totals;
                        bool shaOrLonger = totals != null
                            && (!(totals.TryGetValue("needBytes", out var rawNeed) && rawNeed is double need) || need == 0)
                            && ((totals.TryGetValue("sha", out var rawSha) && rawSha is double sha2 && sha2 != 0)
                                || (totals.TryGetValue("longer", out var rawLonger) && rawLonger is double longer && longer != 0));
                        _status.Phase = _status.Failed != 0 || shaOrLonger ? "needs-attention" : "ok";
                        _status.FinishedAt = NowMs();
                        break;
                    }
                    case "error":
                        _status.Phase = Str(ev, "code") == "MANIFEST_MISSING" ? "unavailable" : "failed";
                        _status.Note = Str(ev, "detail") ?? "";
                        _status.FinishedAt = NowMs();
                        break;
                }
            }
        }

        // ---- 小工具 -------------------------------------------------------------------------------

        /// <summary>`process.execPath` 的对应物：`SP_NODE` → 发行包自带的 `node/node.exe` → PATH 上的 node。</summary>
        string NodePath()
        {
            string custom = Environment.GetEnvironmentVariable("SP_NODE");
            if (!string.IsNullOrWhiteSpace(custom)) return custom;
            string root = Path.GetFullPath(_root);
            string parent = Path.GetDirectoryName(root);
            if (!string.IsNullOrEmpty(parent))
            {
                string bundled = Path.Combine(parent, "node", "node.exe");
                if (File.Exists(bundled)) return bundled;
            }
            return "node";
        }

        static double NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        static double Num(Dictionary<string, object> d, string key)
            => d.TryGetValue(key, out var raw) && raw is double value ? value : 0;

        static string Str(Dictionary<string, object> d, string key)
            => d.TryGetValue(key, out var raw) ? raw as string : null;

        static Dictionary<string, object> Dict(Dictionary<string, object> d, string key)
            => d.TryGetValue(key, out var raw) ? raw as Dictionary<string, object> : null;
    }
}
