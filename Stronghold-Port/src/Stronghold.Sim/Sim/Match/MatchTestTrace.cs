// Stronghold.Sim / Match/MatchTestTrace.cs
//
// 逐行移植自原工程 server/match/testTrace.js 与 testReplay.js 的**可移植部分**：
//   * TEST_INPUT_METHODS / TEST_JOURNAL_CAP 常量；
//   * testSlice（切片步数预算：录像用工时、重放按日志里的步数停）；
//   * decodeTestTrace（把一次完整日志的重组 / 拒绝规则）。
// `installTestTrace`（改写调度器与 Match 方法）与 `replayTestMatch`（重建 Match）属于 JS 运行时管线，
// 端口侧由 Unity / 本地调度器直接提供等价能力，不再逐行照搬。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class MatchTestTrace
    {
        /// <summary>会被记进日志的输入方法。</summary>
        public static readonly string[] TEST_INPUT_METHODS =
        {
            "start", "handle", "setLoadout", "onDisconnect", "onReconnect", "onLeave", "setHost",
            "addSpectator", "removeSpectator", "requestSetupReroll", "cancelSetupReroll", "dispose",
            "externalReply",
        };

        /// <summary>一局的 [test-input] 日志行数（含分片与 capped 标记）。</summary>
        public const int TEST_JOURNAL_CAP = 4096;

        /// <summary>`testSlice(m)` 的读面（JS 的 `m.test` / `m._testSliceBudget` / `m._testSliceCount`）。</summary>
        public interface ITestSliceHost
        {
            bool Test { get; }
            int? SliceBudget { get; }
            int SliceCount { get; set; }
        }

        public sealed class Slice
        {
            readonly ITestSliceHost _m;
            internal Slice(ITestSliceHost m) { _m = m; }

            /// <summary>正在重放日志（有固定步数预算）。</summary>
            public bool Replaying => _m.SliceBudget != null;

            /// <summary>记一步（可一次记 n 步）。</summary>
            public void Note(int n = 1) => _m.SliceCount = (_m.SliceCount) + n;

            /// <summary>重放时到了预算就停。</summary>
            public bool Stop() => _m.SliceBudget != null && _m.SliceCount >= _m.SliceBudget.Value;

            /// <summary>录像：按工时刻；重放：按日志步数。</summary>
            public bool Wall(double elapsed, double budgetMs)
            {
                if (_m.SliceBudget != null) return _m.SliceCount >= _m.SliceBudget.Value;
                return !double.IsNaN(budgetMs) && !double.IsInfinity(budgetMs) && elapsed >= budgetMs;
            }
        }

        /// <summary>测试局的切片预算（非测试局返回 null）。</summary>
        public static Slice TestSlice(ITestSliceHost m)
            => m == null || !m.Test ? null : new Slice(m);

        /// <summary>日志重组的拒绝（JS 的 TypeError；消息逐字一致）。</summary>
        public sealed class JournalException : Exception
        {
            public JournalException(string message) : base(message) { }
        }

        /// <summary>把一次完整日志重组出来；缺片 / 乱序 / 超长分片都拒绝。</summary>
        public static List<object> DecodeTestTrace(IEnumerable<object> entries)
        {
            var outp = new List<object>();
            Dictionary<string, object> pending = null;
            foreach (var e in entries ?? Enumerable.Empty<object>())
            {
                var d = e as Dictionary<string, object>;
                if (d == null || (Json.Get(d, "kind") as string) != "chunk")
                {
                    if (pending != null) throw new JournalException("incomplete journal record");
                    outp.Add(e);
                    continue;
                }
                var partsV = Json.Get(d, "parts");
                var text = Json.Get(d, "text") as string;
                if (!(partsV is double parts) || !MatchBoard.IsInteger(parts) || parts < 1 || parts > 4096
                    || text == null || text.Length > 512)
                    throw new JournalException("invalid journal chunk");
                if (pending == null)
                    pending = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = Json.Get(d, "id"), ["parts"] = parts, ["next"] = 0.0, ["text"] = "",
                    };
                if (!Equals(Json.Get(d, "id"), pending["id"]) || Json.Num(Json.Get(d, "parts")) != Json.Num(pending["parts"])
                    || !(Json.Get(d, "part") is double partV) || !MatchBoard.IsInteger(partV)
                    || partV != Json.Num(pending["next"]))
                    throw new JournalException("out of order journal chunk");
                pending["text"] = (string)pending["text"] + text;
                pending["next"] = Json.Num(pending["next"]) + 1;
                if (Json.Num(pending["next"]) == Json.Num(pending["parts"]))
                {
                    outp.Add(Json.Parse((string)pending["text"]));
                    pending = null;
                }
            }
            if (pending != null) throw new JournalException("incomplete journal record");
            return outp;
        }
    }
}
